using System;
using System.Collections.Generic;
using System.Text;

namespace QFrame.Queen
{
    public static class MarkdownLite
    {
        public static string ToHtml(string md)
        {
            if (md == null) return "";
            string[] lines = md.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            StringBuilder sb = new StringBuilder();
            bool inCode = false;
            string codeLang = "";
            List<string> codeLines = new List<string>();
            bool inUl = false;
            bool inOl = false;
            List<string> para = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (inCode)
                {
                    if (line.TrimStart().StartsWith("```"))
                    {
                        FlushCode(sb, codeLang, codeLines);
                        inCode = false;
                        codeLang = "";
                    }
                    else codeLines.Add(line);
                    continue;
                }
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("```"))
                {
                    CloseLists(sb, ref inUl, ref inOl);
                    FlushPara(sb, para);
                    inCode = true;
                    codeLang = trimmed.Substring(3).Trim();
                    continue;
                }
                int heading = HeadingLevel(trimmed);
                if (heading > 0)
                {
                    CloseLists(sb, ref inUl, ref inOl);
                    FlushPara(sb, para);
                    sb.Append("<h").Append(heading).Append(">")
                      .Append(Inline(trimmed.Substring(heading).Trim()))
                      .Append("</h").Append(heading).Append(">");
                    continue;
                }
                if (IsRule(trimmed))
                {
                    CloseLists(sb, ref inUl, ref inOl);
                    FlushPara(sb, para);
                    sb.Append("<hr/>");
                    continue;
                }
                int ulMarker = UlMarkerLen(trimmed);
                if (ulMarker > 0)
                {
                    FlushPara(sb, para);
                    if (inOl) { sb.Append("</ol>"); inOl = false; }
                    if (!inUl) { sb.Append("<ul>"); inUl = true; }
                    sb.Append("<li>").Append(Inline(trimmed.Substring(ulMarker))).Append("</li>");
                    continue;
                }
                int olMarker = OlMarkerLen(trimmed);
                if (olMarker > 0)
                {
                    FlushPara(sb, para);
                    if (inUl) { sb.Append("</ul>"); inUl = false; }
                    if (!inOl) { sb.Append("<ol>"); inOl = true; }
                    sb.Append("<li>").Append(Inline(trimmed.Substring(olMarker))).Append("</li>");
                    continue;
                }
                if (trimmed.StartsWith("&gt;") || trimmed.StartsWith(">"))
                {
                    CloseLists(sb, ref inUl, ref inOl);
                    FlushPara(sb, para);
                    string q = trimmed.StartsWith(">") ? trimmed.Substring(1).TrimStart() : trimmed;
                    sb.Append("<blockquote>").Append(Inline(q)).Append("</blockquote>");
                    continue;
                }
                if (trimmed.Length == 0)
                {
                    CloseLists(sb, ref inUl, ref inOl);
                    FlushPara(sb, para);
                    continue;
                }
                if (inUl || inOl)
                {
                    sb.Insert(sb.Length - 4, " " + Inline(line.Trim()));
                    continue;
                }
                para.Add(line);
            }
            if (inCode) FlushCode(sb, codeLang, codeLines);
            CloseLists(sb, ref inUl, ref inOl);
            FlushPara(sb, para);
            return sb.ToString();
        }

        private static void FlushCode(StringBuilder sb, string lang, List<string> lines)
        {
            sb.Append("<pre>");
            if (lang != null && lang.Length > 0)
                sb.Append("<span class=\"lang\">").Append(Escape(lang)).Append("</span>\n");
            foreach (string l in lines) sb.Append(Escape(l)).Append('\n');
            sb.Append("</pre>");
        }

        private static void FlushPara(StringBuilder sb, List<string> para)
        {
            if (para.Count == 0) return;
            sb.Append("<p>");
            for (int i = 0; i < para.Count; i++)
            {
                if (i > 0) sb.Append("<br/>");
                sb.Append(Inline(para[i]));
            }
            sb.Append("</p>");
            para.Clear();
        }

        private static void CloseLists(StringBuilder sb, ref bool ul, ref bool ol)
        {
            if (ul) { sb.Append("</ul>"); ul = false; }
            if (ol) { sb.Append("</ol>"); ol = false; }
        }

        private static int HeadingLevel(string s)
        {
            int n = 0;
            while (n < s.Length && s[n] == '#') n++;
            if (n >= 1 && n <= 6 && n < s.Length && s[n] == ' ') return n;
            return 0;
        }

        private static bool IsRule(string s)
        {
            if (s.Length < 3) return false;
            char c = s[0];
            if (c != '-' && c != '*' && c != '_') return false;
            for (int i = 0; i < s.Length; i++)
                if (s[i] != c && !char.IsWhiteSpace(s[i])) return false;
            return true;
        }

        private static int UlMarkerLen(string s)
        {
            if (s.Length >= 2 && (s[0] == '-' || s[0] == '*') && s[1] == ' ') return 2;
            return 0;
        }

        private static int OlMarkerLen(string s)
        {
            int d = 0;
            while (d < s.Length && s[d] >= '0' && s[d] <= '9') d++;
            if (d > 0 && d + 1 < s.Length && s[d] == '.' && s[d + 1] == ' ') return d + 2;
            return 0;
        }

        public static string Inline(string text)
        {
            string s = Escape(text);
            s = ReplaceCode(s);
            s = ReplaceBold(s);
            s = ReplaceItalic(s);
            s = ReplaceLinks(s);
            return s;
        }

        private static string ReplaceCode(string s)
        {
            StringBuilder sb = new StringBuilder();
            int i = 0;
            while (i < s.Length)
            {
                if (s[i] == '`')
                {
                    int end = s.IndexOf('`', i + 1);
                    if (end > i + 1)
                    {
                        sb.Append("<code>").Append(s.Substring(i + 1, end - i - 1)).Append("</code>");
                        i = end + 1;
                        continue;
                    }
                }
                sb.Append(s[i]);
                i++;
            }
            return sb.ToString();
        }

        private static string ReplaceBold(string s)
        {
            return ReplaceDelim(s, "**", "<b>", "</b>");
        }

        private static string ReplaceItalic(string s)
        {
            return ReplaceDelim(s, "*", "<i>", "</i>");
        }

        private static string ReplaceDelim(string s, string delim, string openTag, string closeTag)
        {
            StringBuilder sb = new StringBuilder();
            int pos = 0;
            while (true)
            {
                int open = s.IndexOf(delim, pos, StringComparison.Ordinal);
                if (open < 0) break;
                int close = s.IndexOf(delim, open + delim.Length, StringComparison.Ordinal);
                if (close < 0) break;
                if (close == open + delim.Length) { sb.Append(s, pos, close + delim.Length - pos); pos = close + delim.Length; continue; }
                sb.Append(s, pos, open - pos);
                sb.Append(openTag).Append(s, open + delim.Length, close - open - delim.Length).Append(closeTag);
                pos = close + delim.Length;
            }
            sb.Append(s, pos, s.Length - pos);
            return sb.ToString();
        }

        private static string ReplaceLinks(string s)
        {
            StringBuilder sb = new StringBuilder();
            int pos = 0;
            while (true)
            {
                int open = s.IndexOf('[', pos);
                if (open < 0) break;
                int mid = s.IndexOf("](", open + 1, StringComparison.Ordinal);
                int close = mid < 0 ? -1 : s.IndexOf(')', mid + 2);
                if (mid < 0 || close < 0) break;
                sb.Append(s, pos, open - pos);
                sb.Append("<a href=\"").Append(s, mid + 2, close - mid - 2).Append("\">")
                  .Append(s, open + 1, mid - open - 1).Append("</a>");
                pos = close + 1;
            }
            sb.Append(s, pos, s.Length - pos);
            return sb.ToString();
        }

        public static string Escape(string s)
        {
            if (s == null) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }
}
