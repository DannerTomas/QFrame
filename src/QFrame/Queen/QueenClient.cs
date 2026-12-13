using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using QFrame.UI;

namespace QFrame.Queen
{
    public sealed class QueenMessage
    {
        public string Role;
        public string Content;
        public QueenMessage() { }
        public QueenMessage(string role, string content)
        {
            Role = role;
            Content = content;
        }
    }

    public sealed class QueenClient
    {
        static QueenClient()
        {
            // build.ps1 compiles with csc.exe without a TargetFramework
            // attribute, so .NET Framework falls back to the legacy default
            // (Ssl3|Tls) instead of the OS defaults. Modern endpoints reject
            // that handshake with "未能创建 SSL/TLS 安全通道", so opt into
            // TLS 1.2 explicitly (keeps any stronger bit already enabled).
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        private HttpWebRequest _request;
        private volatile bool _cancelRequested;

        public bool IsBusy { get; private set; }

        public void Cancel()
        {
            _cancelRequested = true;
            try
            {
                HttpWebRequest r = _request;
                if (r != null) r.Abort();
            }
            catch
            {
            }
        }

        public bool ChatAsync(AppSettings settings, List<QueenMessage> history,
            Action<string> onDelta, Action onDone, Action<string> onError)
        {
            if (IsBusy) return false;
            IsBusy = true;
            _cancelRequested = false;
            string body = BuildBody(settings, history);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null;
                HttpWebRequest req = null;
                try
                {
                    // A cancel that lands before this worker starts must not
                    // fire a request at all.
                    if (!_cancelRequested)
                    {
                        req = (HttpWebRequest)WebRequest.Create(ChatUrl(settings.QueenApiUrl));
                        // Publish the request before any blocking I/O so
                        // Cancel() can always abort it.
                        _request = req;
                        req.Method = "POST";
                        req.ContentType = "application/json";
                        req.Timeout = 180000;
                        req.ReadWriteTimeout = 180000;
                        req.Headers.Add(HttpRequestHeader.Authorization, "Bearer " + settings.QueenApiKey);
                        byte[] payload = new UTF8Encoding(false).GetBytes(body);
                        req.ContentLength = payload.Length;
                        using (Stream rs = req.GetRequestStream())
                            rs.Write(payload, 0, payload.Length);
                        AbortIfCanceled();
                        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                        using (Stream stream = resp.GetResponseStream())
                        using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false)))
                        {
                            bool sse = (resp.ContentType != null &&
                                resp.ContentType.IndexOf("event-stream", StringComparison.OrdinalIgnoreCase) >= 0);
                            Action<string> sink = delegate(string delta)
                            {
                                if (!_cancelRequested && onDelta != null) onDelta(delta);
                            };
                            if (sse)
                                ReadSse(reader, sink);
                            else
                                ReadWhole(reader, sink);
                        }
                    }
                }
                catch (WebException ex)
                {
                    if (!_cancelRequested) error = DescribeWebException(ex);
                }
                catch (Exception ex)
                {
                    if (!_cancelRequested) error = ex.Message;
                }
                finally
                {
                    if (object.ReferenceEquals(_request, req)) _request = null;
                }
                IsBusy = false;
                if (error != null)
                {
                    if (onError != null) onError(error);
                }
                else
                {
                    if (onDone != null) onDone();
                }
            });
            return true;
        }

        private void AbortIfCanceled()
        {
            if (!_cancelRequested) return;
            HttpWebRequest r = _request;
            if (r == null) return;
            try { r.Abort(); } catch { }
        }

        private void ReadSse(StreamReader reader, Action<string> onDelta)
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (_cancelRequested) return;
                if (line.Length == 0 || line.StartsWith(":")) continue;
                if (!line.StartsWith("data:")) continue;
                string data = line.Substring(5).Trim();
                if (data == "[DONE]") return;
                if (data.Length == 0) continue;
                string err = MiniJson.GetString(data, "message");
                if (err != null && data.Contains("\"error\""))
                    throw new IOException(err);
                string delta = MiniJson.GetString(data, "content");
                if (delta != null && delta.Length > 0 && onDelta != null) onDelta(delta);
            }
        }

        private void ReadWhole(StreamReader reader, Action<string> onDelta)
        {
            string json = reader.ReadToEnd();
            if (_cancelRequested) return;
            if (json == null || json.Length == 0) return;
            string err = MiniJson.GetString(json, "message");
            if (err != null && json.Contains("\"error\""))
                throw new IOException(err);
            int choices = json.IndexOf("\"choices\"", StringComparison.Ordinal);
            string content = MiniJson.GetString(choices >= 0 ? json.Substring(choices) : json, "content");
            if (content != null && content.Length > 0 && onDelta != null) onDelta(content);
        }

        private static string DescribeWebException(WebException ex)
        {
            try
            {
                HttpWebResponse resp = ex.Response as HttpWebResponse;
                if (resp != null)
                {
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), new UTF8Encoding(false)))
                    {
                        string body = sr.ReadToEnd();
                        string msg = MiniJson.GetString(body, "message");
                        if (msg == null || msg.Length == 0) msg = body;
                        if (msg != null && msg.Length > 300) msg = msg.Substring(0, 300);
                        return "HTTP " + (int)resp.StatusCode + ": " + msg;
                    }
                }
            }
            catch
            {
            }
            return ex.Message;
        }

        public void ListModelsAsync(AppSettings settings,
            Action<List<string>> onLoaded, Action<string> onError)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null;
                List<string> models = null;
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ModelsUrl(settings.QueenApiUrl));
                    req.Method = "GET";
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 30000;
                    req.Headers.Add(HttpRequestHeader.Authorization, "Bearer " + settings.QueenApiKey);
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (StreamReader reader = new StreamReader(resp.GetResponseStream(), new UTF8Encoding(false)))
                    {
                        string json = reader.ReadToEnd();
                        models = MiniJson.CollectValues(json, "id");
                        models.Sort(StringComparer.OrdinalIgnoreCase);
                    }
                }
                catch (WebException ex)
                {
                    error = DescribeWebException(ex);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                if (error != null)
                {
                    if (onError != null) onError(error);
                }
                else
                {
                    if (onLoaded != null) onLoaded(models == null ? new List<string>() : models);
                }
            });
        }

        /// <summary>
        /// Normalizes the configured API address to the chat completions
        /// endpoint. Users may paste either the OpenAI-compatible base URL
        /// (e.g. https://host/provider/v1) or the full endpoint; only the
        /// base form gets /chat/completions appended.
        /// </summary>
        public static string ChatUrl(string apiUrl)
        {
            if (apiUrl == null) return "";
            string url = apiUrl.Trim().TrimEnd('/');
            if (url.Length == 0) return "";
            if (url.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
                return url;
            // Leave URLs carrying their own query string untouched.
            if (url.IndexOf('?') >= 0) return url;
            return url + "/chat/completions";
        }

        public static string ModelsUrl(string chatUrl)
        {
            if (chatUrl == null || chatUrl.Trim().Length == 0) return "";
            string url = chatUrl.Trim().TrimEnd('/');
            if (url.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
                return url.Substring(0, url.Length - "/chat/completions".Length) + "/models";
            return url + "/models";
        }

        public static string BuildBody(AppSettings settings, List<QueenMessage> history)
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.Append("{\"model\":").Append(JsonString(settings.QueenModel));
            sb.Append(",\"stream\":true,\"messages\":[");
            for (int i = 0; i < history.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"role\":").Append(JsonString(history[i].Role));
                sb.Append(",\"content\":").Append(JsonString(history[i].Content));
                sb.Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        public static string JsonString(string s)
        {
            if (s == null) return "\"\"";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
