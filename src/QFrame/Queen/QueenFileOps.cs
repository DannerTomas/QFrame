using System;
using System.IO;

namespace QFrame.Queen
{
    /// <summary>
    /// Path and edit helpers shared by the agent change applier. Kept free of
    /// UI dependencies so the safety rules can be unit-tested.
    /// </summary>
    public static class QueenPath
    {
        /// <summary>
        /// Resolves a project-relative agent path and returns the full path,
        /// or null when it is empty, invalid, or escapes the project root.
        /// The root itself and sibling directories sharing its prefix are
        /// rejected (e.g. C:\proj must not accept C:\proj-evil\x.cs).
        /// </summary>
        public static string ResolveInProject(string projectDirectory, string relativePath)
        {
            if (projectDirectory == null || relativePath == null) return null;
            string root = projectDirectory.Trim();
            string rel = relativePath.Trim();
            if (root.Length == 0 || rel.Length == 0) return null;
            try
            {
                root = Path.GetFullPath(root);
                string sep = Path.DirectorySeparatorChar.ToString();
                string rootBound = root.EndsWith(sep, StringComparison.Ordinal) ? root : root + sep;
                string full = Path.GetFullPath(Path.Combine(root,
                    rel.Replace('/', Path.DirectorySeparatorChar)));
                if (full.Length <= rootBound.Length) return null;
                if (!full.StartsWith(rootBound, StringComparison.OrdinalIgnoreCase)) return null;
                return full;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>True when fullPath is the project file itself.</summary>
        public static bool IsProjectFile(string projectFilePath, string fullPath)
        {
            if (projectFilePath == null || fullPath == null) return false;
            try
            {
                return string.Equals(Path.GetFullPath(projectFilePath),
                    Path.GetFullPath(fullPath), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    public static class QueenEdit
    {
        /// <summary>
        /// Applies a SEARCH/REPLACE edit. An empty search means whole-file
        /// replacement. The search text must occur exactly once; ambiguous
        /// matches are refused instead of silently editing the wrong spot.
        /// </summary>
        public static bool Apply(string content, string search, string replace,
            out string updated, out string error)
        {
            if (content == null) content = "";
            if (search == null) search = "";
            if (replace == null) replace = "";
            updated = content;
            error = null;
            if (search.Length == 0)
            {
                updated = replace;
                return true;
            }
            int idx = content.IndexOf(search, StringComparison.Ordinal);
            if (idx < 0)
            {
                error = "未找到要替换的内容";
                return false;
            }
            if (content.IndexOf(search, idx + search.Length, StringComparison.Ordinal) >= 0)
            {
                error = "要替换的内容在文件中出现多次，匹配不唯一";
                return false;
            }
            updated = content.Substring(0, idx) + replace
                + content.Substring(idx + search.Length);
            return true;
        }
    }
}
