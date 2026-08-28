using System;
using System.Collections.Generic;
using System.Text;

namespace QFrame.Queen
{
    public static class MiniJson
    {
        public static string GetString(string json, string field)
        {
            if (json == null || field == null) return null;
            int pos = 0;
            while (pos < json.Length)
            {
                int keyStart = json.IndexOf('"' + field + '"', pos, StringComparison.Ordinal);
                if (keyStart < 0) return null;
                int after = keyStart + field.Length + 2;
                int colon = SkipSpace(json, after);
                if (colon >= json.Length || json[colon] != ':')
                {
                    pos = keyStart + 1;
                    continue;
                }
                int vPos = SkipSpace(json, colon + 1);
                if (vPos >= json.Length || json[vPos] != '"')
                {
                    pos = keyStart + 1;
                    continue;
                }
                return ParseString(json, vPos);
            }
            return null;
        }

        public static List<string> CollectValues(string json, string field)
        {
            List<string> values = new List<string>();
            if (json == null || field == null) return values;
            int pos = 0;
            string needle = "\"" + field + "\"";
            while (pos < json.Length)
            {
                int keyStart = json.IndexOf(needle, pos, StringComparison.Ordinal);
                if (keyStart < 0) break;
                int after = keyStart + needle.Length;
                int colon = SkipSpace(json, after);
                if (colon < json.Length && json[colon] == ':')
                {
                    int vPos = SkipSpace(json, colon + 1);
                    if (vPos < json.Length && json[vPos] == '"')
                    {
                        string v = ParseString(json, vPos);
                        values.Add(v);
                        pos = vPos + 1;
                        continue;
                    }
                }
                pos = keyStart + 1;
            }
            return values;
        }

        private static int SkipSpace(string s, int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            return i;
        }

        private static string ParseString(string s, int start)
        {
            StringBuilder sb = new StringBuilder();
            int i = start + 1;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\\')
                {
                    if (i + 1 >= s.Length) break;
                    char e = s[i + 1];
                    if (e == '"' || e == '\\' || e == '/') sb.Append(e);
                    else if (e == 'n') sb.Append('\n');
                    else if (e == 't') sb.Append('\t');
                    else if (e == 'r') sb.Append('\r');
                    else if (e == 'b') sb.Append('\b');
                    else if (e == 'f') sb.Append('\f');
                    else if (e == 'u' && i + 5 < s.Length)
                    {
                        int code;
                        if (int.TryParse(s.Substring(i + 2, 4), System.Globalization.NumberStyles.HexNumber,
                            System.Globalization.CultureInfo.InvariantCulture, out code))
                        {
                            sb.Append((char)code);
                            i += 6;
                            continue;
                        }
                    }
                    i += 2;
                    continue;
                }
                if (c == '"') return sb.ToString();
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }
    }
}
