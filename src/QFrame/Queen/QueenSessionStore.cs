using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace QFrame.Queen
{
    public sealed class QueenSession
    {
        public string Id = "";
        public string Title = "";
        public DateTime Updated = DateTime.MinValue;
        public List<QueenMessage> Messages = new List<QueenMessage>();

        public string Display
        {
            get
            {
                string t = (Title == null || Title.Length == 0) ? "未命名会话" : Title;
                return t + "  (" + Updated.ToString("MM-dd HH:mm") + ")";
            }
        }
    }

    public static class QueenSessionStore
    {
        private const string Magic = "QFRAME-SESSION-V1";

        public static string SessionsRoot
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "QFrame", "sessions");
            }
        }

        public static string ProjectKey(string projectPath)
        {
            if (projectPath == null || projectPath.Trim().Length == 0) return "_global";
            string lower = projectPath.ToLowerInvariant();
            StringBuilder sb = new StringBuilder();
            foreach (char c in lower)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else sb.Append('_');
            }
            string s = sb.ToString();
            // Long paths used to append string.GetHashCode(), which is not a
            // stable persistent identifier. Keep the readable prefix but use a
            // deterministic hash so sessions survive restarts and CLR updates.
            if (s.Length > 60) s = s.Substring(0, 40) + "_" + StableHash(lower);
            return s;
        }

        private static string StableHash(string s)
        {
            try
            {
                using (SHA1 sha = SHA1.Create())
                {
                    byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                    StringBuilder sb = new StringBuilder(12);
                    for (int i = 0; i < 6; i++) sb.Append(hash[i].ToString("x2"));
                    return sb.ToString();
                }
            }
            catch
            {
                // Hashing unavailable: fall back to a length-based suffix so the
                // key is at least stable and still bounded.
                return s.Length.ToString("x8");
            }
        }

        private static bool IsSafeId(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "." || id == "..") return false;
            if (id.IndexOf('\\') >= 0 || id.IndexOf('/') >= 0 || id.IndexOf(':') >= 0) return false;
            if (id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
            return true;
        }

        public static string GenerateTitle(string firstUserMessage)
        {
            if (firstUserMessage == null) return "新会话";
            string s = firstUserMessage.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (s.Length == 0) return "新会话";
            if (s.Length > 20) s = s.Substring(0, 20);
            return s;
        }

        public static void Save(string projectPath, QueenSession session)
        {
            try
            {
                string dir = Path.Combine(SessionsRoot, ProjectKey(projectPath));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                if (!IsSafeId(session.Id))
                    session.Id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-"
                        + Guid.NewGuid().ToString("N").Substring(0, 6);
                if (session.Messages == null)
                    session.Messages = new List<QueenMessage>();
                session.Updated = DateTime.Now;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine(Magic);
                sb.AppendLine("Title=" + Base64(session.Title));
                sb.AppendLine("Updated=" + session.Updated.Ticks);
                for (int i = 0; i < session.Messages.Count; i++)
                {
                    QueenMessage m = session.Messages[i];
                    if ("system".Equals(m.Role)) continue;
                    sb.AppendLine("Msg=" + m.Role);
                    sb.AppendLine(Base64(m.Content));
                }
                File.WriteAllText(Path.Combine(dir, session.Id + ".session"),
                    sb.ToString(), Encoding.UTF8);
            }
            catch
            {
            }
        }

        public static List<QueenSession> LoadAll(string projectPath)
        {
            List<QueenSession> list = new List<QueenSession>();
            try
            {
                string dir = Path.Combine(SessionsRoot, ProjectKey(projectPath));
                if (!Directory.Exists(dir)) return list;
                List<string> files = new List<string>(Directory.GetFiles(dir, "*.session"));
                files.Sort();
                files.Reverse();
                foreach (string f in files)
                {
                    QueenSession s = LoadFile(f);
                    if (s != null) list.Add(s);
                }
            }
            catch
            {
            }
            return list;
        }

        public static QueenSession LoadLatest(string projectPath)
        {
            List<QueenSession> all = LoadAll(projectPath);
            return all.Count > 0 ? all[0] : null;
        }

        public static void Delete(string projectPath, QueenSession session)
        {
            try
            {
                if (session == null || !IsSafeId(session.Id)) return;
                string f = Path.Combine(SessionsRoot, ProjectKey(projectPath), session.Id + ".session");
                if (File.Exists(f)) File.Delete(f);
            }
            catch
            {
            }
        }

        private static QueenSession LoadFile(string path)
        {
            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                if (lines.Length == 0 || lines[0] != Magic) return null;
                QueenSession s = new QueenSession();
                s.Id = Path.GetFileNameWithoutExtension(path);
                int i = 1;
                while (i < lines.Length)
                {
                    string line = lines[i];
                    if (line.StartsWith("Title="))
                    {
                        s.Title = UnBase64(line.Substring(6));
                        i++;
                    }
                    else if (line.StartsWith("Updated="))
                    {
                        long ticks;
                        if (long.TryParse(line.Substring(8), out ticks))
                            s.Updated = new DateTime(ticks);
                        i++;
                    }
                    else if (line.StartsWith("Msg="))
                    {
                        string role = line.Substring(4);
                        string content = "";
                        if (i + 1 < lines.Length)
                        {
                            content = UnBase64(lines[i + 1]);
                            i += 2;
                        }
                        else i++;
                        s.Messages.Add(new QueenMessage(role, content));
                    }
                    else i++;
                }
                if (s.Updated == DateTime.MinValue) s.Updated = File.GetLastWriteTime(path);
                return s;
            }
            catch
            {
                return null;
            }
        }

        private static string Base64(string s)
        {
            if (s == null) s = "";
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(s));
        }

        private static string UnBase64(string s)
        {
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(s));
            }
            catch
            {
                return "";
            }
        }
    }
}
