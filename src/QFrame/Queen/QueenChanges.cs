using System;
using System.Collections.Generic;
using System.Text;

namespace QFrame.Queen
{
    public enum QueenRunMode
    {
        Build,
        Run,
        Debug
    }

    public sealed class QueenFileChange
    {
        public bool Delete;
        public bool Edit;
        public string Path;
        public string Content;
        public string Search;
        public string Replace;
    }

    public static class QueenChanges
    {
        public static List<QueenFileChange> Parse(string reply)
        {
            List<QueenFileChange> changes = new List<QueenFileChange>();
            if (reply == null) return changes;
            string[] lines = reply.Replace("\r\n", "\n").Split('\n');
            const int StateNone = 0;
            const int StateAwaitFence = 1;
            const int StateCollecting = 2;
            int state = StateNone;
            QueenFileChange current = null;
            bool currentEdit = false;
            StringBuilder code = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.TrimStart();
                if (state == StateCollecting)
                {
                    if (trimmed.StartsWith("```"))
                    {
                        string block = NormalizeNewlines(code.ToString());
                        if (currentEdit)
                            ApplyEditBlock(current, block);
                        else
                            current.Content = block;
                        changes.Add(current);
                        current = null;
                        state = StateNone;
                    }
                    else code.Append(line).Append('\n');
                    continue;
                }
                if (state == StateAwaitFence)
                {
                    if (trimmed.StartsWith("```"))
                    {
                        code.Length = 0;
                        state = StateCollecting;
                    }
                    continue;
                }
                string path = ParseMarker(line, "@@FILE ");
                bool del = false;
                bool edit = false;
                if (path == null)
                {
                    path = ParseMarker(line, "@@DELETE ");
                    if (path != null) del = true;
                }
                if (path == null)
                {
                    path = ParseMarker(line, "@@EDIT ");
                    if (path != null) edit = true;
                }
                if (path == null) continue;
                QueenFileChange fc = new QueenFileChange();
                fc.Delete = del;
                fc.Edit = edit;
                fc.Path = path;
                if (del)
                {
                    changes.Add(fc);
                }
                else
                {
                    current = fc;
                    currentEdit = edit;
                    state = StateAwaitFence;
                }
            }
            if (state == StateCollecting && current != null)
            {
                string block = NormalizeNewlines(code.ToString());
                if (currentEdit) ApplyEditBlock(current, block);
                else
                    current.Content = block;
                changes.Add(current);
            }
            return changes;
        }

        private static void ApplyEditBlock(QueenFileChange fc, string block)
        {
            string search, replace;
            if (TryParseSearchReplace(block, out search, out replace))
            {
                fc.Search = search;
                fc.Replace = replace;
            }
            else
            {
                fc.Edit = false;
                fc.Content = block;
            }
        }

        private static bool TryParseSearchReplace(string block, out string search, out string replace)
        {
            search = null;
            replace = null;
            string[] lines = block.Replace("\r\n", "\n").Split('\n');
            int sLine = -1, mid = -1, eLine = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (sLine < 0 && t == "<<<<<<< SEARCH") sLine = i;
                else if (sLine >= 0 && mid < 0 && t == "=======") mid = i;
                else if (mid >= 0 && eLine < 0 && t == ">>>>>>> REPLACE") eLine = i;
            }
            if (sLine < 0 || mid < 0 || eLine < 0) return false;
            StringBuilder sb = new StringBuilder();
            for (int i = sLine + 1; i < mid; i++) { sb.Append(lines[i]); sb.Append('\n'); }
            search = NormalizeNewlines(sb.ToString());
            sb.Length = 0;
            for (int i = mid + 1; i < eLine; i++) { sb.Append(lines[i]); sb.Append('\n'); }
            replace = NormalizeNewlines(sb.ToString());
            return true;
        }

        private static string ParseMarker(string line, string marker)
        {
            string t = line.TrimStart();
            if (!t.StartsWith(marker)) return null;
            string path = t.Substring(marker.Length).Trim().Trim('`').Trim();
            if (path.Length >= 2 &&
                ((path[0] == '"' && path[path.Length - 1] == '"') ||
                 (path[0] == '\'' && path[path.Length - 1] == '\'')))
                path = path.Substring(1, path.Length - 2).Trim();
            if (path.Length == 0) return null;
            if (path.IndexOf("..") >= 0 || path.StartsWith("/") || path.IndexOf(':') >= 0) return null;
            return path.Replace('\\', '/');
        }

        private static string NormalizeNewlines(string s)
        {
            string r = s.Replace("\r\n", "\n").Replace('\r', '\n');
            if (r.EndsWith("\n")) r = r.Substring(0, r.Length - 1);
            return r;
        }
    }
}
