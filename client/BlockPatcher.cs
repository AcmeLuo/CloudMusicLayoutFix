using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace CloudMusicLayoutFix
{
    public class BlockInfo
    {
        public string Id { get; set; }
        public string Hash { get; set; }
        public string Code { get; set; }
    }

    public class SyncResult
    {
        public bool Success { get; set; }
        public int HttpStatus { get; set; }
        public long BytesSent { get; set; }
        public long BytesReceived { get; set; }
        public long RawResponseBytes { get; set; }
        public string EncodingUsed { get; set; }
        public string CloudVersion { get; set; }
        public List<string> UpdatedBlocks { get; set; }
        public List<string> PatchedBlocks { get; set; }
        public List<string> DeletedBlocks { get; set; }
        public string Message { get; set; }

        public SyncResult()
        {
            UpdatedBlocks = new List<string>();
            PatchedBlocks = new List<string>();
            DeletedBlocks = new List<string>();
            EncodingUsed = "none";
            Message = "";
        }
    }

    public static class BlockPatcher
    {
        private static readonly Regex BlockRegex = new Regex(
            @"/\*\s*@ppi-block:([a-zA-Z0-9_-]+)@([0-9a-fA-F]{8})\s*\*/\r?\n([\s\S]*?)\r?\n/\*\s*@ppi-end:\1\s*\*/",
            RegexOptions.Compiled
        );

        public static string NormalizeCode(string code)
        {
            if (code == null) return "";
            return code.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
        }

        public static string ComputeHash8(string code)
        {
            string norm = NormalizeCode(code);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(norm));
                StringBuilder sb = new StringBuilder(8);
                for (int i = 0; i < 4; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public static string EnsureLocalBundle()
        {
            string path = AppConfig.LocalBundlePath;
            string verFile = AppConfig.BundleExeVersionPath;
            string savedStamp = "";
            try
            {
                if (File.Exists(verFile)) savedStamp = File.ReadAllText(verFile, Encoding.UTF8).Trim();
            }
            catch
            {
            }

            string embedded = ReadEmbeddedDefaultBundle();
            string embeddedStamp = string.IsNullOrEmpty(embedded)
                ? AppConfig.Version
                : (AppConfig.Version + ":" + ComputeHash8(embedded));

            bool needEmbeddedRefresh = !File.Exists(path) || new FileInfo(path).Length < 50 || savedStamp != embeddedStamp;
            if (needEmbeddedRefresh && !string.IsNullOrEmpty(embedded))
            {
                WriteAtomic(path, embedded);
                try { File.WriteAllText(verFile, embeddedStamp, new UTF8Encoding(false)); } catch { }
            }
            return path;
        }

        public static void ResetLocalBundleFromEmbedded()
        {
            string embedded = ReadEmbeddedDefaultBundle();
            if (!string.IsNullOrEmpty(embedded))
            {
                string embeddedStamp = AppConfig.Version + ":" + ComputeHash8(embedded);
                WriteAtomic(AppConfig.LocalBundlePath, embedded);
                try { File.WriteAllText(AppConfig.BundleExeVersionPath, embeddedStamp, new UTF8Encoding(false)); } catch { }
            }
        }

        public static string ReadEmbeddedDefaultBundle()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(AppConfig.EmbeddedBundleResource))
            {
                if (s == null) return "";
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
        }

        public static string ReadLocalBundleText()
        {
            string path = EnsureLocalBundle();
            if (!File.Exists(path)) return "";
            return File.ReadAllText(path, Encoding.UTF8);
        }

        public static List<BlockInfo> ParseLocalBlocks(string bundleText)
        {
            List<BlockInfo> list = new List<BlockInfo>();
            if (string.IsNullOrEmpty(bundleText)) return list;

            MatchCollection matches = BlockRegex.Matches(bundleText);
            for (int i = 0; i < matches.Count; i++)
            {
                Match m = matches[i];
                string id = m.Groups[1].Value;
                string code = NormalizeCode(m.Groups[3].Value);
                string actualHash = ComputeHash8(code);
                BlockInfo info = new BlockInfo();
                info.Id = id;
                info.Hash = actualHash;
                info.Code = code;
                list.Add(info);
            }
            return list;
        }

        private static string ReplaceBlockInText(string bundleText, string blockId, string newHash, string newCode)
        {
            string normCode = NormalizeCode(newCode);
            string replacement = string.Format("/* @ppi-block:{0}@{1} */\n{2}\n/* @ppi-end:{0} */", blockId, newHash, normCode);
            Regex singleRe = new Regex(
                @"/\*\s*@ppi-block:" + Regex.Escape(blockId) + @"@[0-9a-fA-F]{8}\s*\*/\r?\n[\s\S]*?\r?\n/\*\s*@ppi-end:" + Regex.Escape(blockId) + @"\s*\*/"
            );
            if (singleRe.IsMatch(bundleText))
            {
                return singleRe.Replace(bundleText, replacement, 1);
            }
            if (bundleText.Length > 0 && !bundleText.EndsWith("\n"))
            {
                bundleText += "\n";
            }
            return bundleText + "\n" + replacement + "\n";
        }

        private static string RemoveBlockInText(string bundleText, string blockId)
        {
            Regex singleRe = new Regex(
                @"\r?\n?/\*\s*@ppi-block:" + Regex.Escape(blockId) + @"@[0-9a-fA-F]{8}\s*\*/\r?\n[\s\S]*?\r?\n/\*\s*@ppi-end:" + Regex.Escape(blockId) + @"\s*\*/\r?\n?"
            );
            return singleRe.Replace(bundleText, "\n");
        }

        private static string ApplyCompactOps(string oldCode, ArrayList ops)
        {
            string[] oldLines = NormalizeCode(oldCode).Split('\n');
            List<string> outLines = new List<string>();
            for (int i = 0; i < ops.Count; i++)
            {
                object item = ops[i];
                ArrayList pair = item as ArrayList;
                if (pair != null && pair.Count >= 2)
                {
                    int start = Convert.ToInt32(pair[0]);
                    int count = Convert.ToInt32(pair[1]);
                    if (start < 0 || start + count > oldLines.Length)
                    {
                        throw new InvalidDataException("Patch copy range out of bounds");
                    }
                    for (int j = 0; j < count; j++)
                    {
                        outLines.Add(oldLines[start + j]);
                    }
                }
                else
                {
                    outLines.Add(item == null ? "" : item.ToString());
                }
            }
            return string.Join("\n", outLines.ToArray());
        }

        private static void WriteAtomic(string targetPath, string content)
        {
            string tmpPath = targetPath + ".tmp";
            File.WriteAllText(tmpPath, content, new UTF8Encoding(false));
            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
            }
            File.Move(tmpPath, targetPath);
        }

        public static SyncResult SyncWithCloud(string endpointUrl, string ncmVersion, int vw, int vh, double dpr)
        {
            return SyncInternal(endpointUrl, ncmVersion, vw, vh, dpr, null, false);
        }

        private static SyncResult SyncInternal(string endpointUrl, string ncmVersion, int vw, int vh, double dpr, List<string> forceIds, bool isRetry)
        {
            SyncResult res = new SyncResult();
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;

                string bundleText = ReadLocalBundleText();
                List<BlockInfo> blocks = ParseLocalBlocks(bundleText);
                Dictionary<string, BlockInfo> blockMap = new Dictionary<string, BlockInfo>();
                Dictionary<string, string> hashMap = new Dictionary<string, string>();
                for (int i = 0; i < blocks.Count; i++)
                {
                    blockMap[blocks[i].Id] = blocks[i];
                    hashMap[blocks[i].Id] = blocks[i].Hash;
                }

                Dictionary<string, object> reqPayload = new Dictionary<string, object>();
                reqPayload["p"] = 1;
                reqPayload["ncm"] = ncmVersion ?? "";
                reqPayload["vw"] = vw;
                reqPayload["vh"] = vh;
                reqPayload["dpr"] = dpr;
                reqPayload["b"] = hashMap;
                if (forceIds != null && forceIds.Count > 0)
                {
                    reqPayload["force"] = forceIds;
                }

                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 4 * 1024 * 1024;
                string reqJson = ser.Serialize(reqPayload);
                byte[] reqBytes = Encoding.UTF8.GetBytes(reqJson);
                res.BytesSent = reqBytes.Length;

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(endpointUrl);
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Headers.Add("Accept-Encoding", "gzip");
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                req.ContentLength = reqBytes.Length;

                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(reqBytes, 0, reqBytes.Length);
                }

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    res.HttpStatus = (int)resp.StatusCode;
                    string enc = (resp.ContentEncoding ?? "").ToLowerInvariant();
                    res.EncodingUsed = string.IsNullOrEmpty(enc) ? "none" : enc;

                    if (resp.StatusCode == HttpStatusCode.NoContent)
                    {
                        res.Success = true;
                        res.BytesReceived = 0;
                        res.RawResponseBytes = 0;
                        res.Message = string.Format("已是最新 (HTTP 204, 下行 0 B, 上行 {0} B)", res.BytesSent);
                        return res;
                    }

                    byte[] wireBytes;
                    using (Stream rs = resp.GetResponseStream())
                    using (MemoryStream ms = new MemoryStream())
                    {
                        byte[] buf = new byte[4096];
                        int n;
                        while (rs != null && (n = rs.Read(buf, 0, buf.Length)) > 0)
                        {
                            ms.Write(buf, 0, n);
                        }
                        wireBytes = ms.ToArray();
                    }
                    res.BytesReceived = wireBytes.Length;

                    byte[] rawBytes = wireBytes;
                    if (enc.Contains("gzip"))
                    {
                        using (MemoryStream inMs = new MemoryStream(wireBytes))
                        using (GZipStream gz = new GZipStream(inMs, CompressionMode.Decompress))
                        using (MemoryStream outMs = new MemoryStream())
                        {
                            byte[] buf = new byte[4096];
                            int n;
                            while ((n = gz.Read(buf, 0, buf.Length)) > 0)
                            {
                                outMs.Write(buf, 0, n);
                            }
                            rawBytes = outMs.ToArray();
                        }
                    }
                    res.RawResponseBytes = rawBytes.Length;

                    string respJson = Encoding.UTF8.GetString(rawBytes);
                    Dictionary<string, object> parsed = ser.Deserialize<Dictionary<string, object>>(respJson);
                    if (parsed == null)
                    {
                        res.Success = false;
                        res.Message = "云端响应 JSON 为空";
                        return res;
                    }
                    if (parsed.ContainsKey("v") && parsed["v"] != null)
                    {
                        res.CloudVersion = parsed["v"].ToString();
                    }

                    ArrayList updates = parsed.ContainsKey("u") ? parsed["u"] as ArrayList : null;
                    if (updates == null || updates.Count == 0)
                    {
                        res.Success = true;
                        res.Message = string.Format("无需要更新的代码块 (下行 {0} B)", res.BytesReceived);
                        return res;
                    }

                    List<string> retryForce = new List<string>();
                    string workingBundle = bundleText;
                    bool modified = false;

                    for (int i = 0; i < updates.Count; i++)
                    {
                        Dictionary<string, object> u = updates[i] as Dictionary<string, object>;
                        if (u == null) continue;
                        string id = u.ContainsKey("id") ? Convert.ToString(u["id"]) : "";
                        string op = u.ContainsKey("op") ? Convert.ToString(u["op"]) : "";
                        string expectedHash = u.ContainsKey("h") ? Convert.ToString(u["h"]).ToLowerInvariant() : "";
                        if (string.IsNullOrEmpty(id)) continue;

                        if (op == "delete")
                        {
                            workingBundle = RemoveBlockInText(workingBundle, id);
                            res.DeletedBlocks.Add(id);
                            modified = true;
                        }
                        else if (op == "replace")
                        {
                            string newCode = u.ContainsKey("c") ? Convert.ToString(u["c"]) : "";
                            string actualHash = ComputeHash8(newCode);
                            if (!string.IsNullOrEmpty(expectedHash) && actualHash != expectedHash)
                            {
                                retryForce.Add(id);
                                continue;
                            }
                            workingBundle = ReplaceBlockInText(workingBundle, id, actualHash, newCode);
                            res.UpdatedBlocks.Add(id);
                            modified = true;
                        }
                        else if (op == "patch")
                        {
                            ArrayList ops = u.ContainsKey("ops") ? u["ops"] as ArrayList : null;
                            if (ops == null || !blockMap.ContainsKey(id))
                            {
                                retryForce.Add(id);
                                continue;
                            }
                            try
                            {
                                string patchedCode = ApplyCompactOps(blockMap[id].Code, ops);
                                string actualHash = ComputeHash8(patchedCode);
                                if (actualHash != expectedHash)
                                {
                                    retryForce.Add(id);
                                    continue;
                                }
                                workingBundle = ReplaceBlockInText(workingBundle, id, actualHash, patchedCode);
                                res.PatchedBlocks.Add(id);
                                modified = true;
                            }
                            catch
                            {
                                retryForce.Add(id);
                            }
                        }
                    }

                    if (modified)
                    {
                        WriteAtomic(AppConfig.LocalBundlePath, workingBundle);
                    }

                    if (retryForce.Count > 0 && !isRetry)
                    {
                        SyncResult retryRes = SyncInternal(endpointUrl, ncmVersion, vw, vh, dpr, retryForce, true);
                        retryRes.BytesSent += res.BytesSent;
                        retryRes.BytesReceived += res.BytesReceived;
                        retryRes.RawResponseBytes += res.RawResponseBytes;
                        retryRes.PatchedBlocks.InsertRange(0, res.PatchedBlocks);
                        retryRes.UpdatedBlocks.InsertRange(0, res.UpdatedBlocks);
                        retryRes.DeletedBlocks.InsertRange(0, res.DeletedBlocks);
                        return retryRes;
                    }

                    res.Success = (retryForce.Count == 0);
                    res.Message = string.Format(
                        "增量更新完成: patch={0}, replace={1}, delete={2} | 上行 {3} B, 下行 {4} B (原始 {5} B, {6})",
                        res.PatchedBlocks.Count,
                        res.UpdatedBlocks.Count,
                        res.DeletedBlocks.Count,
                        res.BytesSent,
                        res.BytesReceived,
                        res.RawResponseBytes,
                        res.EncodingUsed
                    );
                    return res;
                }
            }
            catch (WebException wex)
            {
                res.Success = false;
                res.Message = "云端同步失败: " + wex.Message;
                return res;
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.Message = "同步异常: " + ex.Message;
                return res;
            }
        }
    }
}
