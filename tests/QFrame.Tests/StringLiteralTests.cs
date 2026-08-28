using System.Collections.Generic;
using QFrame.IntelliSense;

namespace QFrame.Tests
{
    internal static class StringLiteralTests
    {
        public static void Run()
        {
            // Regular string: inside vs outside.
            //            0123456789012345678
            Check("s = \"hello world\";", 8, true,  "inside regular string");
            Check("s = \"hello world\";", 4, false, "before opening quote");
            Check("s = \"hello world\";", 17, false,"after closing quote");

            // Escaped quote must not close the string.
            //            0         1
            //            012345678901234567890
            Check("p = \"say \\\"hi\\\" now\";", 13, true, "escaped quote does not close");

            // Char literal.
            Check("g = 'x';", 5, true, "inside char literal");
            //             0123456789012
            Check("h = '\\'' + q;", 7, true, "escaped quote in char literal");

            // Verbatim string spanning lines: caret on the second line.
            List<string> verb = new List<string>();
            verb.Add("s = @\"first");
            verb.Add("second line here\";");
            Program.Check(StringLiteralScan.IsCaretInside(verb, 1, 7),
                "strlit: caret inside multi-line verbatim string");
            Program.Check(!StringLiteralScan.IsCaretInside(verb, 1, verb[1].Length),
                "strlit: caret after verbatim closing quote is outside");

            // Comments are not strings.
            Check("// he said \"hi", 12, false, "quotes inside line comment ignored");

            // Comment detection.
            List<string> ln = new List<string>();
            ln.Add("int a; // todo: fix");
            Program.Check(StringLiteralScan.IsCaretInsideComment(ln, 0, 14),
                "comment: caret in line comment");
            Program.Check(!StringLiteralScan.IsCaretInsideComment(ln, 0, 3),
                "comment: caret in code before line comment");

            List<string> blk = new List<string>();
            blk.Add("/* open \" quote");
            blk.Add("still comment*/ int x;");
            Program.Check(StringLiteralScan.IsCaretInsideComment(blk, 0, 10),
                "comment: caret inside block comment line 1");
            Program.Check(StringLiteralScan.IsCaretInsideComment(blk, 1, 4),
                "comment: block comment continues on next line");
            Program.Check(!StringLiteralScan.IsCaretInsideComment(blk, 1, 19),
                "comment: code after block comment closes");
            Program.Check(!StringLiteralScan.IsCaretInside(blk, 1, 4),
                "strlit: quotes inside block comment are not a string");
        }

        private static void Check(string line, int col, bool expected, string name)
        {
            List<string> lines = new List<string>();
            lines.Add(line);
            bool got = StringLiteralScan.IsCaretInside(lines, 0, col);
            Program.Check(got == expected,
                "strlit: " + name + " (expected " + expected + ", got " + got + ")");
        }
    }
}
