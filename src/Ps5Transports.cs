using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Web.Script.Serialization;

namespace PS5DebugToast
{
    internal sealed class ToastResult
    {
        public bool Ok;
        public int HttpStatus;
        public string Code;
        public string Err;
        public string RawBody;
        public string TransportUsed;
        public bool SupportsNativeIcon;
        public int LatencyMs;
        public string IconWarning;
    }

    internal sealed class ToastRequestOptions
    {
        public string Host;
        public string ConsoleName;
        public string Mode; // "auto", "elfldr", "tcp_notify", "ps5upload"
        public int ElfLoaderPort;
        public int TcpNotifyPort;
        public string EngineUrl;
        public bool AllowLanEngine;
        public string Title;
        public string Subtitle;
        public string IconUri;
    }

    internal static class ToastRouter
    {
        public static string ExtractConsoleHost(string comboText)
        {
            if (comboText == null)
            {
                return "";
            }
            string trimmed = comboText.Trim();
            int openIdx = trimmed.LastIndexOf('(');
            int closeIdx = trimmed.LastIndexOf(')');
            if (openIdx >= 0 && closeIdx > openIdx + 1)
            {
                string inside = trimmed.Substring(openIdx + 1, closeIdx - openIdx - 1).Trim();
                if (!string.IsNullOrEmpty(inside))
                {
                    return inside;
                }
            }
            return trimmed;
        }

        public static string ModeDisplayName(string mode)
        {
            string m = (mode ?? "auto").ToLowerInvariant();
            if (m == "elfldr") { return "Direct ELF :9021"; }
            if (m == "tcp_notify") { return "Notify :6969"; }
            if (m == "ps5upload") { return "PS5Upload Bridge"; }
            return "Auto (Smart)";
        }

        public static ToastResult Send(ToastRequestOptions opts)
        {
            if (opts == null)
            {
                throw new ArgumentNullException("opts");
            }

            string cleanHost, err;
            if (!SecurityGuard.ValidateConsoleHost(opts.Host, out cleanHost, out err))
            {
                throw new InvalidOperationException(err);
            }

            string expandedTitle = SecurityGuard.ExpandDynamicTokens(opts.Title ?? "", opts.ConsoleName, cleanHost);
            string expandedSub = SecurityGuard.ExpandDynamicTokens(opts.Subtitle ?? "", opts.ConsoleName, cleanHost);

            string cleanTitle = SecurityGuard.SanitizeText(expandedTitle, SecurityGuard.MaxTitleLength);
            if (string.IsNullOrEmpty(cleanTitle))
            {
                throw new InvalidOperationException("Title is required.");
            }
            string cleanSub = SecurityGuard.SanitizeText(expandedSub, SecurityGuard.MaxSubtitleLength);

            string cleanIcon;
            if (!SecurityGuard.ValidateIconUri(opts.IconUri, out cleanIcon, out err))
            {
                throw new InvalidOperationException(err);
            }

            int elfPort = opts.ElfLoaderPort > 0 ? opts.ElfLoaderPort : 9021;
            int notifyPort = opts.TcpNotifyPort > 0 ? opts.TcpNotifyPort : 6969;
            if (!SecurityGuard.ValidatePort(elfPort, out err)) { throw new InvalidOperationException(err); }
            if (!SecurityGuard.ValidatePort(notifyPort, out err)) { throw new InvalidOperationException(err); }

            string mode = (opts.Mode ?? "auto").ToLowerInvariant();
            if (mode == "elfldr")
            {
                return DirectElfTransport.SendToast(cleanHost, elfPort, cleanTitle, cleanSub, cleanIcon);
            }
            if (mode == "tcp_notify")
            {
                return DirectTcpNotifyTransport.SendToast(cleanHost, notifyPort, cleanTitle, cleanSub, cleanIcon);
            }
            if (mode == "ps5upload")
            {
                return Ps5UploadBridgeTransport.SendToast(opts.EngineUrl, opts.AllowLanEngine, cleanHost, cleanTitle, cleanSub, cleanIcon);
            }

            // AUTO cascade: :6969 -> :elfPort (9021) -> alt (9020) -> PS5Upload bridge
            List<string> attempts = new List<string>();
            int probeMs;

            // 1. Try persistent Notify TCP listener first (fastest: <10ms)
            if (Ps5LanDiscovery.TcpPortOpen(cleanHost, notifyPort, 300, out probeMs))
            {
                try
                {
                    ToastResult rNotify = DirectTcpNotifyTransport.SendToast(cleanHost, notifyPort, cleanTitle, cleanSub, cleanIcon);
                    if (rNotify.Ok)
                    {
                        return rNotify;
                    }
                    attempts.Add(string.Format("Notify:{0} ({1})", notifyPort, rNotify.Err));
                }
                catch (Exception ex)
                {
                    attempts.Add(string.Format("Notify:{0} ({1})", notifyPort, ex.Message));
                }
            }
            else
            {
                attempts.Add(string.Format("Notify:{0} closed", notifyPort));
            }

            // 2. Try Direct ELF Loader (primary port, typically 9021) — FULL native cxml:// icon support!
            if (Ps5LanDiscovery.TcpPortOpen(cleanHost, elfPort, 400, out probeMs))
            {
                try
                {
                    ToastResult rElf = DirectElfTransport.SendToast(cleanHost, elfPort, cleanTitle, cleanSub, cleanIcon);
                    if (rElf.Ok)
                    {
                        return rElf;
                    }
                    attempts.Add(string.Format("elfldr:{0} ({1})", elfPort, rElf.Err));
                }
                catch (Exception ex)
                {
                    attempts.Add(string.Format("elfldr:{0} ({1})", elfPort, ex.Message));
                }
            }
            else
            {
                attempts.Add(string.Format("elfldr:{0} closed", elfPort));
            }

            // 3. Try alternate ELF Loader port (9020 <-> 9021)
            int altPort = (elfPort == 9020) ? 9021 : 9020;
            if (Ps5LanDiscovery.TcpPortOpen(cleanHost, altPort, 350, out probeMs))
            {
                try
                {
                    ToastResult rAlt = DirectElfTransport.SendToast(cleanHost, altPort, cleanTitle, cleanSub, cleanIcon);
                    if (rAlt.Ok)
                    {
                        return rAlt;
                    }
                    attempts.Add(string.Format("elfldr:{0} ({1})", altPort, rAlt.Err));
                }
                catch (Exception ex)
                {
                    attempts.Add(string.Format("elfldr:{0} ({1})", altPort, ex.Message));
                }
            }

            // 4. Optional fallback: local PS5Upload engine bridge
            if (!string.IsNullOrEmpty(opts.EngineUrl))
            {
                try
                {
                    ToastResult rBridge = Ps5UploadBridgeTransport.SendToast(opts.EngineUrl, opts.AllowLanEngine, cleanHost, cleanTitle, cleanSub, cleanIcon);
                    if (rBridge.Ok)
                    {
                        return rBridge;
                    }
                    attempts.Add("PS5Upload (" + rBridge.Err + ")");
                }
                catch (Exception ex)
                {
                    attempts.Add("PS5Upload (" + ex.Message + ")");
                }
            }

            ToastResult fail = new ToastResult();
            fail.Ok = false;
            fail.TransportUsed = "Auto";
            fail.Err = "All transports failed: " + string.Join("; ", attempts.ToArray());
            return fail;
        }
    }

    internal static class DirectElfTransport
    {
        public static ToastResult SendToast(string host, int port, string title, string subtitle, string iconUri)
        {
            Stopwatch sw = Stopwatch.StartNew();
            byte[] elfBytes = Ps5ElfBuilder.BuildToastElf(title, subtitle, iconUri);

            ToastResult result = new ToastResult();
            result.TransportUsed = "ELF:" + port.ToString();
            result.SupportsNativeIcon = true;

            TcpClient client = new TcpClient();
            try
            {
                client.SendTimeout = 4000;
                client.ReceiveTimeout = 2500;
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(2500, false) || !client.Connected)
                {
                    sw.Stop();
                    result.LatencyMs = (int)sw.ElapsedMilliseconds;
                    result.Ok = false;
                    result.Err = string.Format("Could not connect to elfldr at {0}:{1}", host, port);
                    return result;
                }
                client.EndConnect(ar);

                using (NetworkStream stream = client.GetStream())
                {
                    stream.Write(elfBytes, 0, elfBytes.Length);
                    stream.Flush();
                    try
                    {
                        client.Client.Shutdown(SocketShutdown.Send);
                    }
                    catch
                    {
                        // Some loaders close immediately on write.
                    }

                    // Read optional JSON ACK from our ELF payload (or error text from elfldr)
                    string ack = "";
                    try
                    {
                        byte[] buf = new byte[512];
                        int read = stream.Read(buf, 0, buf.Length);
                        if (read > 0)
                        {
                            ack = SecurityGuard.SanitizeText(Encoding.UTF8.GetString(buf, 0, read), 200);
                        }
                    }
                    catch (IOException)
                    {
                        // Timeout reading ACK — elfldr commonly spawns detached or closes socket silently.
                    }
                    catch (SocketException)
                    {
                        // Same as above.
                    }

                    sw.Stop();
                    result.LatencyMs = (int)sw.ElapsedMilliseconds;
                    result.RawBody = ack;

                    if (!string.IsNullOrEmpty(ack) && ack.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        result.Ok = false;
                        result.Err = ack;
                    }
                    else
                    {
                        result.Ok = true;
                        result.HttpStatus = 200;
                    }
                }
            }
            catch (Exception ex)
            {
                sw.Stop();
                result.LatencyMs = (int)sw.ElapsedMilliseconds;
                result.Ok = false;
                result.Err = ex.Message;
            }
            finally
            {
                try { client.Close(); } catch { }
            }
            return result;
        }
    }

    internal static class DirectTcpNotifyTransport
    {
        public static ToastResult SendToast(string host, int port, string title, string subtitle, string iconUri)
        {
            Stopwatch sw = Stopwatch.StartNew();
            ToastResult result = new ToastResult();
            result.TransportUsed = "Notify:" + port.ToString();
            result.SupportsNativeIcon = true;

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["message"] = title;
            payload["subMessage"] = subtitle ?? "";
            if (!string.IsNullOrEmpty(iconUri))
            {
                payload["icon"] = iconUri;
            }

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string jsonLine = serializer.Serialize(payload) + "\n";
            byte[] data = Encoding.UTF8.GetBytes(jsonLine);

            TcpClient client = new TcpClient();
            try
            {
                client.SendTimeout = 3000;
                client.ReceiveTimeout = 2500;
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(2000, false) || !client.Connected)
                {
                    sw.Stop();
                    result.LatencyMs = (int)sw.ElapsedMilliseconds;
                    result.Ok = false;
                    result.Err = string.Format("Could not connect to Notify listener at {0}:{1}", host, port);
                    return result;
                }
                client.EndConnect(ar);

                using (NetworkStream stream = client.GetStream())
                {
                    stream.Write(data, 0, data.Length);
                    stream.Flush();

                    byte[] buf = new byte[512];
                    int read = 0;
                    try
                    {
                        read = stream.Read(buf, 0, buf.Length);
                    }
                    catch
                    {
                        // Ignore read timeout after send.
                    }

                    sw.Stop();
                    result.LatencyMs = (int)sw.ElapsedMilliseconds;
                    string reply = read > 0 ? Encoding.UTF8.GetString(buf, 0, read).Trim() : "";
                    result.RawBody = reply;

                    if (string.IsNullOrEmpty(reply))
                    {
                        result.Ok = true;
                        result.HttpStatus = 200;
                        if (!string.IsNullOrEmpty(iconUri))
                        {
                            result.SupportsNativeIcon = false;
                            result.IconWarning = "No icon ACK from :6969 listener (stock CustomPSNotify is text-only).";
                        }
                        return result;
                    }

                    try
                    {
                        Dictionary<string, object> d = serializer.Deserialize<Dictionary<string, object>>(reply);
                        if (d != null && d.ContainsKey("ok") && d["ok"] is bool)
                        {
                            result.Ok = (bool)d["ok"];
                            result.HttpStatus = result.Ok ? 200 : 500;
                            bool iconAck = d.ContainsKey("icon") && d["icon"] is bool && (bool)d["icon"];
                            if (!string.IsNullOrEmpty(iconUri) && !iconAck)
                            {
                                result.SupportsNativeIcon = false;
                                result.IconWarning = "Listener rendered text-only (use Direct ELF :9021 or ps5_toastd for native icons).";
                            }
                            if (!result.Ok && d.ContainsKey("err") && d["err"] != null)
                            {
                                result.Err = SecurityGuard.SanitizeText(Convert.ToString(d["err"]), 160);
                            }
                            return result;
                        }
                    }
                    catch
                    {
                        // Non-JSON response: treat as OK if not containing false/error.
                    }

                    result.Ok = reply.IndexOf("false", StringComparison.OrdinalIgnoreCase) < 0;
                    if (!result.Ok) { result.Err = reply; }
                }
            }
            catch (Exception ex)
            {
                sw.Stop();
                result.LatencyMs = (int)sw.ElapsedMilliseconds;
                result.Ok = false;
                result.Err = ex.Message;
            }
            finally
            {
                try { client.Close(); } catch { }
            }
            return result;
        }
    }

    internal static class Ps5UploadBridgeTransport
    {
        private const int DefaultTimeoutMs = 4500;

        public static string GetVersion(string engineUrl, bool allowNonLoopback, int timeoutMs)
        {
            string baseUrl, err;
            if (!SecurityGuard.ValidateEngineUrl(engineUrl, allowNonLoopback, out baseUrl, out err))
            {
                throw new InvalidOperationException(err);
            }
            string body = HttpGet(baseUrl + "/api/version", timeoutMs);
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> dict = serializer.Deserialize<Dictionary<string, object>>(body);
            if (dict != null && dict.ContainsKey("version") && dict["version"] != null)
            {
                return SecurityGuard.SanitizeText(Convert.ToString(dict["version"]), 32);
            }
            throw new InvalidDataException("Missing version field in /api/version response.");
        }

        public static List<SavedConsoleEntry> GetConsoles(string engineUrl, bool allowNonLoopback, int timeoutMs)
        {
            string baseUrl, err;
            if (!SecurityGuard.ValidateEngineUrl(engineUrl, allowNonLoopback, out baseUrl, out err))
            {
                throw new InvalidOperationException(err);
            }
            string body = HttpGet(baseUrl + "/api/consoles", timeoutMs);
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> dict = serializer.Deserialize<Dictionary<string, object>>(body);
            List<SavedConsoleEntry> list = new List<SavedConsoleEntry>();
            if (dict == null || !dict.ContainsKey("consoles") || dict["consoles"] == null)
            {
                return list;
            }
            IEnumerable items = dict["consoles"] as IEnumerable;
            if (items == null)
            {
                return list;
            }
            foreach (object item in items)
            {
                Dictionary<string, object> c = item as Dictionary<string, object>;
                if (c == null) { continue; }
                string rawHost = GetString(c, "host");
                if (string.IsNullOrEmpty(rawHost)) { rawHost = GetString(c, "address"); }
                string cleanHost, hostErr;
                if (!SecurityGuard.ValidateConsoleHost(rawHost, out cleanHost, out hostErr))
                {
                    continue;
                }
                list.Add(new SavedConsoleEntry(cleanHost, SecurityGuard.SanitizeText(GetString(c, "name"), 64), "ps5upload"));
            }
            return list;
        }

        public static string SerializeToastBody(string addr, string title, string subtitle, string icon)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["addr"] = addr;
            payload["title"] = title;
            payload["subtitle"] = string.IsNullOrEmpty(subtitle) ? null : subtitle;
            payload["icon"] = string.IsNullOrEmpty(icon) ? null : icon;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            return serializer.Serialize(payload);
        }

        public static ToastResult SendToast(string engineUrl, bool allowNonLoopback, string addr, string title, string subtitle, string icon)
        {
            Stopwatch sw = Stopwatch.StartNew();
            string baseUrl, err;
            if (!SecurityGuard.ValidateEngineUrl(engineUrl, allowNonLoopback, out baseUrl, out err))
            {
                throw new InvalidOperationException(err);
            }
            string cleanAddr;
            if (!SecurityGuard.ValidateConsoleHost(addr, out cleanAddr, out err))
            {
                throw new InvalidOperationException(err);
            }
            string cleanIcon;
            if (!SecurityGuard.ValidateIconUri(icon, out cleanIcon, out err))
            {
                throw new InvalidOperationException(err);
            }

            string json = SerializeToastBody(cleanAddr, title, subtitle, cleanIcon);
            byte[] data = Encoding.UTF8.GetBytes(json);

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(baseUrl + "/api/ps5/toast");
            req.Method = "POST";
            req.ContentType = "application/json; charset=utf-8";
            req.ContentLength = data.Length;
            req.Timeout = DefaultTimeoutMs;
            req.ReadWriteTimeout = DefaultTimeoutMs;
            req.AllowAutoRedirect = false;
            req.Proxy = null;

            ToastResult result = new ToastResult();
            result.TransportUsed = "PS5Upload";
            result.SupportsNativeIcon = false;
            if (!string.IsNullOrEmpty(cleanIcon))
            {
                result.IconWarning = "PS5Upload strips icon URIs (text-only). Use Direct ELF :9021 for native icons!";
            }

            try
            {
                using (Stream stream = req.GetRequestStream())
                {
                    stream.Write(data, 0, data.Length);
                }
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    result.HttpStatus = (int)resp.StatusCode;
                    result.RawBody = ReadResponseBodyBounded(resp);
                }
            }
            catch (WebException wex)
            {
                sw.Stop();
                result.LatencyMs = (int)sw.ElapsedMilliseconds;
                HttpWebResponse errResp = wex.Response as HttpWebResponse;
                if (errResp == null)
                {
                    throw;
                }
                using (errResp)
                {
                    result.HttpStatus = (int)errResp.StatusCode;
                    result.RawBody = ReadResponseBodyBounded(errResp);
                    result.Ok = false;
                    ParseToastAck(result);
                    if (string.IsNullOrEmpty(result.Err))
                    {
                        result.Err = SecurityGuard.SanitizeText(wex.Message, 200);
                    }
                    return result;
                }
            }

            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            ParseToastAck(result);
            if (!result.Ok && result.HttpStatus >= 200 && result.HttpStatus < 300 && string.IsNullOrEmpty(result.Err) && string.IsNullOrEmpty(result.RawBody))
            {
                result.Ok = true;
            }
            return result;
        }

        private static void ParseToastAck(ToastResult result)
        {
            if (string.IsNullOrEmpty(result.RawBody))
            {
                return;
            }
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Dictionary<string, object> dict = serializer.Deserialize<Dictionary<string, object>>(result.RawBody);
                if (dict == null) { return; }
                if (dict.ContainsKey("ok") && dict["ok"] is bool) { result.Ok = (bool)dict["ok"]; }
                if (dict.ContainsKey("code") && dict["code"] != null) { result.Code = SecurityGuard.SanitizeText(Convert.ToString(dict["code"]), 40); }
                if (dict.ContainsKey("err") && dict["err"] != null) { result.Err = SecurityGuard.SanitizeText(Convert.ToString(dict["err"]), 200); }
                if (string.IsNullOrEmpty(result.Err) && dict.ContainsKey("error") && dict["error"] != null) { result.Err = SecurityGuard.SanitizeText(Convert.ToString(dict["error"]), 200); }
            }
            catch
            {
                result.Err = SecurityGuard.SanitizeText(result.RawBody, 200);
            }
        }

        private static string HttpGet(string url, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = false;
            req.Proxy = null;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                return ReadResponseBodyBounded(resp);
            }
        }

        private static string ReadResponseBodyBounded(HttpWebResponse resp)
        {
            using (Stream stream = resp.GetResponseStream())
            {
                if (stream == null) { return ""; }
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[8192];
                    int total = 0;
                    int read;
                    while ((read = stream.Read(buf, 0, buf.Length)) > 0)
                    {
                        total += read;
                        if (total > SecurityGuard.MaxHttpResponseBytes)
                        {
                            throw new InvalidDataException("Engine response exceeded 1 MiB safety limit.");
                        }
                        ms.Write(buf, 0, read);
                    }
                    return Encoding.UTF8.GetString(ms.ToArray());
                }
            }
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            if (dict.ContainsKey(key) && dict[key] != null)
            {
                return Convert.ToString(dict[key]).Trim();
            }
            return "";
        }
    }
}
