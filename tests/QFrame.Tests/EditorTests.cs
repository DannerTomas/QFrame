using System;
using System.Collections.Generic;
using System.Windows.Forms;
using QFrame.Editor;

namespace QFrame.Tests
{
    internal static class EditorTests
    {
        public static void Run()
        {
            CoreBasics();
            CoreSelection();
            CoreFind();
            ScannerBasics();
            HighlighterBasics();
            CaretPositioning();
        }

        private static void CaretPositioning()
        {
            TextEditorCore core = new TextEditorCore();
            core.SetText("first line\nsecond line");
            core.MoveCaret(0, 10);
            core.InsertNewLine("");
            Program.Check(core.LineCount == 3, "caret: enter adds line");
            Program.Check(core.CaretLine == 1, "caret: enter lands on new line (got " + core.CaretLine + ")");
            Program.Check(core.CaretCol == 0, "caret: enter lands at col 0");

            TextEditorCore indent = new TextEditorCore();
            indent.SetText("    code\nnext");
            indent.MoveCaret(0, 9);
            indent.InsertNewLine("    ");
            Program.Check(indent.CaretLine == 1 && indent.CaretCol == 4,
                "caret: enter keeps auto-indent (line " + indent.CaretLine + " col " + indent.CaretCol + ")");

            TextEditorCore join = new TextEditorCore();
            join.SetText("alpha\nbeta");
            join.MoveCaret(1, 0);
            join.DeleteBackward();
            Program.Check(join.LineCount == 1 && join.GetLine(0) == "alphabeta",
                "caret: backspace joins lines text");
            Program.Check(join.CaretLine == 0 && join.CaretCol == 5,
                "caret: backspace join lands at join point (line " + join.CaretLine + " col " + join.CaretCol + ")");

            TextEditorCore del = new TextEditorCore();
            del.SetText("alpha\nbeta");
            del.MoveCaret(0, 5);
            del.DeleteForward();
            Program.Check(del.LineCount == 1 && del.GetLine(0) == "alphabeta",
                "caret: delete forward joins lines text");
            Program.Check(del.CaretLine == 0 && del.CaretCol == 5,
                "caret: delete forward stays at join point (line " + del.CaretLine + " col " + del.CaretCol + ")");

            TextEditorCore multi = new TextEditorCore();
            multi.SetText("");
            multi.InsertText("ab\ncd\nef");
            Program.Check(multi.LineCount == 3, "caret: multiline insert count");
            Program.Check(multi.CaretLine == 2 && multi.CaretCol == 2,
                "caret: multiline insert caret (line " + multi.CaretLine + " col " + multi.CaretCol + ")");
            multi.Undo();
            Program.Check(multi.LineCount == 1 && multi.CaretLine == 0 && multi.CaretCol == 0,
                "caret: undo multiline caret (line " + multi.CaretLine + " col " + multi.CaretCol + ")");
            multi.Redo();
            Program.Check(multi.CaretLine == 2 && multi.CaretCol == 2,
                "caret: redo multiline caret (line " + multi.CaretLine + " col " + multi.CaretCol + ")");

            TextEditorCore typing = new TextEditorCore();
            typing.SetText("zzz");
            typing.MoveCaret(0, 0);
            typing.InsertChar('a');
            typing.InsertChar('b');
            typing.InsertChar('c');
            Program.Check(typing.GetLine(0) == "abczzz", "caret: merged typing text");
            Program.Check(typing.CaretCol == 3, "caret: merged typing caret");
            typing.Undo();
            Program.Check(typing.GetLine(0) == "zzz" && typing.CaretCol == 0,
                "caret: undo merged typing (col " + typing.CaretCol + ")");
            typing.Redo();
            Program.Check(typing.GetLine(0) == "abczzz" && typing.CaretCol == 3,
                "caret: redo merged typing (col " + typing.CaretCol + ")");
        }

        private static void KeyInput()
        {
            // Input handling now lives in AvalonEdit; covered by the live UI, not unit tests.
        }

        private static void CoreBasics()
        {
            TextEditorCore core = new TextEditorCore();
            core.SetText("hello\nworld");
            Program.Check(core.LineCount == 2, "core: 2 lines after SetText");
            Program.Check(core.GetLine(1) == "world", "core: line text");
            core.MoveCaret(0, 5);
            core.InsertChar('!');
            Program.Check(core.GetLine(0) == "hello!", "core: InsertChar");
            core.InsertNewLine("");
            Program.Check(core.LineCount == 3 && core.GetLine(1) == "", "core: InsertNewLine");
            core.Undo();
            core.Undo();
            Program.Check(core.GetLine(0) == "hello", "core: undo x2");
            core.Redo();
            Program.Check(core.GetLine(0) == "hello!", "core: redo");
            core.SetText("abc");
            core.MoveCaret(0, 3);
            core.DeleteBackward();
            Program.Check(core.GetLine(0) == "ab", "core: DeleteBackward");
            core.MoveCaret(0, 0);
            core.DeleteForward();
            Program.Check(core.GetLine(0) == "b", "core: DeleteForward");

            TextEditorCore typing = new TextEditorCore();
            typing.SetText("");
            typing.MoveCaret(0, 0);
            typing.InsertChar('a');
            typing.InsertChar('b');
            typing.InsertChar('c');
            Program.Check(typing.GetLine(0) == "abc", "core: type multiple chars");
            Program.Check(typing.CaretCol == 3, "core: caret advances on typing");
            typing.DeleteBackward();
            Program.Check(typing.GetLine(0) == "ab" && typing.CaretCol == 2, "core: delete back advances caret");
            typing.Undo();
            Program.Check(typing.GetLine(0) == "abc", "core: undo after delete");
            typing.Undo();
            Program.Check(typing.GetLine(0) == "", "core: undo merged typing");
            typing.Redo();
            Program.Check(typing.GetLine(0) == "abc", "core: redo after merged typing");
            typing.Redo();
            Program.Check(typing.GetLine(0) == "ab", "core: redo delete");

            TextEditorCore paste = new TextEditorCore();
            paste.SetText("");
            paste.InsertText("ab\ncd");
            Program.Check(paste.LineCount == 2 && paste.GetLine(1) == "cd", "core: multiline InsertText");
            Program.Check(paste.CaretLine == 1 && paste.CaretCol == 2, "core: caret after multiline InsertText");
        }

        private static void CoreSelection()
        {
            TextEditorCore core = new TextEditorCore();
            core.SetText("one two three");
            core.SetSelection(0, 4, 0, 7);
            Program.Check(core.HasSelection, "core: selection active");
            Program.Check(core.GetSelectionText() == "two", "core: selection text");
            core.InsertText("X");
            Program.Check(core.GetLine(0) == "one X three", "core: insert replaces selection");
            core.SetText("a\nb\nc");
            core.SetSelection(0, 1, 2, 1);
            Program.Check(core.GetSelectionText() == "\nb\nc", "core: multi-line selection");
            core.SetText("one two three");
            core.SetSelection(0, 4, 0, 999);
            Program.Check(core.GetSelectionText() == "two three", "core: selection clamps end col");
            core.SetSelection(0, 999, 0, 3);
            Program.Check(core.GetSelectionText() == " two three", "core: selection clamps start col");
            core.SetText("ab\ncd\nef");
            core.SetSelection(0, 1, 2, 999);
            Program.Check(core.GetSelectionText() == "b\ncd\nef", "core: multi-line selection clamps");
            core.SetSelection(0, 0, 0, 999);
            core.InsertChar('X');
            Program.Check(core.GetLine(0) == "X", "core: typing replaces clamped selection");
            core.SetText("ab\ncd");
            core.SetSelection(0, 1, 1, 999);
            core.DeleteBackward();
            Program.Check(core.GetLine(0) == "a" && core.LineCount == 1, "core: delete back with clamped selection");
            core.SetText("hello");
            core.SetSelection(0, 2, 0, 999);
            Program.Check(core.GetSelectionText() == "llo", "core: selection text clamps");
        }

        private static void CoreFind()
        {
            TextEditorCore core = new TextEditorCore();
            core.SetText("ab\nabc\ncab");
            int pos = core.FindText("ab", 0, 0, false, true);
            Program.Check(pos == 0, "core: find first");
            pos = core.FindText("ab", 1, 0, false, true);
            Program.Check(pos == 1000000, "core: find line2");
            pos = core.FindText("ab", 2, 0, false, true);
            Program.Check(pos == 2000001, "core: find line3");
            pos = core.FindText("nope", 0, 0, false, true);
            Program.Check(pos < 0, "core: find missing");
            Program.Check(core.GetWordAt(0, 1) == "ab", "core: word at caret");
            core.SetText("  int  ");
            Program.Check(core.GetWordAt(0, 5) == "int", "core: word mid-line");
        }

        private static void ScannerBasics()
        {
            ScanState state = new ScanState();
            List<LineToken> toks = CSharpScanner.TokenizeLine("int x = 5; // comment", state);
            bool hasKeyword = false;
            bool hasNumber = false;
            bool hasComment = false;
            for (int i = 0; i < toks.Count; i++)
            {
                if (toks[i].Kind == TokenKind.Keyword && toks[i].Text == "int") hasKeyword = true;
                if (toks[i].Kind == TokenKind.Number && toks[i].Text == "5") hasNumber = true;
                if (toks[i].Kind == TokenKind.Comment) hasComment = true;
            }
            Program.Check(hasKeyword && hasNumber && hasComment, "scanner: keyword/number/comment");

            toks = CSharpScanner.TokenizeLine("string s = \"hi\";", state);
            bool hasString = false;
            for (int i = 0; i < toks.Count; i++)
                if (toks[i].Kind == TokenKind.String) hasString = true;
            Program.Check(hasString, "scanner: string literal");

            ScanState st2 = new ScanState();
            CSharpScanner.TokenizeLine("/* block", st2);
            Program.Check(st2.InBlockComment, "scanner: block comment state");
            List<LineToken> toks2 = CSharpScanner.TokenizeLine("end */ int x;", st2);
            Program.Check(!st2.InBlockComment, "scanner: block comment closed");
            bool hasEnd = false;
            for (int i = 0; i < toks2.Count; i++)
                if (toks2[i].Kind == TokenKind.Keyword && toks2[i].Text == "int") hasEnd = true;
            Program.Check(hasEnd, "scanner: text after block comment");
        }

        private static void HighlighterBasics()
        {
            CSharpHighlighter hl = new CSharpHighlighter();
            hl.SetTypeNames(new string[] { "Foo", "Bar" });
            List<string> lines = new List<string>();
            lines.Add("Foo f = new Foo();");
            lines.Add("int x = 5;");
            LineHighlight lh = hl.GetLineHighlight(0, lines);
            bool hasTypeColor = false;
            for (int i = 0; i < lh.Spans.Count; i++)
            {
                if (lh.Spans[i].Color == QFrame.UI.ThemeManager.Colors.TypeColor) hasTypeColor = true;
            }
            Program.Check(hasTypeColor, "highlighter: type name colored");
            LineHighlight lh2 = hl.GetLineHighlight(1, lines);
            bool hasKeyword = false;
            for (int i = 0; i < lh2.Spans.Count; i++)
            {
                if (lh2.Spans[i].Color == QFrame.UI.ThemeManager.Colors.KeywordColor) hasKeyword = true;
            }
            Program.Check(hasKeyword, "highlighter: keyword colored");
        }
    }
}