using System;
using System.Collections.Generic;

namespace QFrame.IntelliSense
{
    /// <summary>
    /// Lexical scanner that reports whether a caret position sits inside a
    /// string literal ("...", @"...", $"..."), a char literal ('...'), or a
    /// comment (// or /* *&#47;). Verbatim strings and block comments survive
    /// line breaks.
    /// </summary>
    public static class StringLiteralScan
    {
        public static void Scan(IList<string> lines, int caretLine, int caretCol,
            out bool inStringOrChar, out bool inComment)
        {
            inStringOrChar = false;
            inComment = false;
            if (lines == null) return;
            int count = lines.Count;
            if (caretLine < 0 || caretLine >= count) return;
            bool inString = false, inChar = false, inVerbatim = false, inBlockComment = false;
            bool lineComment = false;
            for (int li = 0; li <= caretLine; li++)
            {
                string s = lines[li] ?? "";
                int end = (li == caretLine) ? Math.Min(caretCol, s.Length) : s.Length;
                for (int i = 0; i < end; i++)
                {
                    char c = s[i];
                    if (inBlockComment)
                    {
                        if (c == '*' && i + 1 < end && s[i + 1] == '/') { inBlockComment = false; i++; }
                        continue;
                    }
                    if (inVerbatim)
                    {
                        if (c == '"')
                        {
                            if (i + 1 < end && s[i + 1] == '"') i++; // "" escape
                            else inVerbatim = false;
                        }
                        continue;
                    }
                    if (inString)
                    {
                        if (c == '\\') { i++; continue; }
                        if (c == '"') inString = false;
                        continue;
                    }
                    if (inChar)
                    {
                        if (c == '\\') { i++; continue; }
                        if (c == '\'') inChar = false;
                        continue;
                    }
                    if (c == '/' && i + 1 < end)
                    {
                        if (s[i + 1] == '/') { lineComment = true; break; }
                        if (s[i + 1] == '*') { inBlockComment = true; i++; continue; }
                    }
                    if (c == '@' && i + 1 < end && s[i + 1] == '"') { inVerbatim = true; i++; continue; }
                    // Interpolated strings: the $ prefix is ignored and the
                    // following quote opens a normal string scan (conservative).
                    if (c == '"') { inString = true; continue; }
                    if (c == '\'') { inChar = true; continue; }
                }
                if (li < caretLine)
                {
                    // Only verbatim strings and block comments survive a newline.
                    inString = false;
                    inChar = false;
                    lineComment = false;
                }
            }
            inStringOrChar = inString || inChar || inVerbatim;
            inComment = inBlockComment || lineComment;
        }

        public static bool IsCaretInside(IList<string> lines, int caretLine, int caretCol)
        {
            bool lit, cmt;
            Scan(lines, caretLine, caretCol, out lit, out cmt);
            return lit;
        }

        public static bool IsCaretInsideComment(IList<string> lines, int caretLine, int caretCol)
        {
            bool lit, cmt;
            Scan(lines, caretLine, caretCol, out lit, out cmt);
            return cmt;
        }
    }
}
