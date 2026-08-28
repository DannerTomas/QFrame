using System;
using System.Collections.Generic;
using System.Windows;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;

namespace QFrame.Editor
{
    /// <summary>
    /// Bridges the existing 0-based document API (used by MainForm / completion / debugger)
    /// onto AvalonEdit's 1-based WPF text model.
    /// </summary>
    public sealed class AvalonEditorCore
    {
        private readonly ICSharpCode.AvalonEdit.TextEditor _av;
        private bool _dirty;

        public AvalonEditorCore(ICSharpCode.AvalonEdit.TextEditor av)
        {
            _av = av;
        }

        public IList<string> Lines
        {
            get
            {
                var list = new List<string>(_av.Document.LineCount);
                for (int i = 1; i <= _av.Document.LineCount; i++)
                    list.Add(_av.Document.GetText(_av.Document.GetLineByNumber(i)));
                return list;
            }
        }

        public int LineCount { get { return _av.Document.LineCount; } }

        public int CaretLine
        {
            get { int l, c; GetCaret(out l, out c); return l; }
        }

        public int CaretCol
        {
            get { int l, c; GetCaret(out l, out c); return c; }
        }

        public bool HasSelection { get { return _av.TextArea.Selection.Length > 0; } }

        public bool IsDirty
        {
            get { return _dirty; }
            set { _dirty = value; }
        }

        public bool CanUndo { get { return _av.Document.UndoStack.CanUndo; } }
        public bool CanRedo { get { return _av.Document.UndoStack.CanRedo; } }

        private void GetCaret(out int line, out int col)
        {
            int offset = _av.TextArea.Caret.Offset;
            DocumentLine dl = _av.Document.GetLineByOffset(offset);
            line = dl.LineNumber - 1;
            col = offset - dl.Offset;
        }

        private void ClearSel()
        {
            _av.TextArea.Selection = Selection.Create(_av.TextArea, _av.TextArea.Caret.Offset, 0);
        }

        private int OffsetOf(int line, int col)
        {
            int ln = line + 1;
            if (ln < 1) ln = 1;
            if (ln > _av.Document.LineCount) ln = _av.Document.LineCount;
            DocumentLine dl = _av.Document.GetLineByNumber(ln);
            int c = Math.Max(0, Math.Min(col, dl.Length));
            return dl.Offset + c;
        }

        public string GetText()
        {
            return _av.Document.Text;
        }

        public void SetText(string text)
        {
            _av.Document.Text = text == null ? "" : text;
            _dirty = false;
        }

        public int GetLineLength(int line)
        {
            if (line < 0 || line >= _av.Document.LineCount) return 0;
            return _av.Document.GetLineByNumber(line + 1).Length;
        }

        public string GetLine(int line)
        {
            if (line < 0 || line >= _av.Document.LineCount) return "";
            return _av.Document.GetText(_av.Document.GetLineByNumber(line + 1));
        }

        public void MoveCaret(int line, int col)
        {
            int off = OffsetOf(line, col);
            _av.TextArea.Caret.Offset = off;
            ClearSel();
        }

        public void SetSelection(int startLine, int startCol, int endLine, int endCol)
        {
            int so = OffsetOf(startLine, startCol);
            int eo = OffsetOf(endLine, endCol);
            if (eo < so) { int t = so; so = eo; eo = t; }
            // Selection.Create takes (startOffset, endOffset), NOT (start, length).
            _av.TextArea.Selection = Selection.Create(_av.TextArea, so, eo);
            _av.TextArea.Caret.Offset = eo;
        }

        public void ClearSelection()
        {
            ClearSel();
        }

        public string GetSelectionText()
        {
            if (!HasSelection) return "";
            return _av.TextArea.Selection.GetText();
        }

        public string GetSelectedTextNormalized()
        {
            return GetSelectionText().Replace("\r\n", Environment.NewLine).Replace("\n", Environment.NewLine);
        }

        public void InsertText(string text)
        {
            if (text == null || text.Length == 0) return;
            if (_av.TextArea.Selection.Length > 0)
            {
                _av.TextArea.Selection.ReplaceSelectionWithText(text);
            }
            else
            {
                int off = _av.TextArea.Caret.Offset;
                _av.Document.Insert(off, text);
                _av.TextArea.Caret.Offset = off + text.Length;
            }
        }

        public void DeleteBackward()
        {
            if (HasSelection) { _av.TextArea.Selection.ReplaceSelectionWithText(""); return; }
            int off = _av.TextArea.Caret.Offset;
            if (off > 0) _av.Document.Remove(off - 1, 1);
        }

        public void DeleteForward()
        {
            if (HasSelection) { _av.TextArea.Selection.ReplaceSelectionWithText(""); return; }
            int off = _av.TextArea.Caret.Offset;
            if (off < _av.Document.TextLength) _av.Document.Remove(off, 1);
        }

        public void Undo() { _av.Document.UndoStack.Undo(); }
        public void Redo() { _av.Document.UndoStack.Redo(); }

        public int FindText(string needle, int fromLine, int fromCol, bool caseSensitive, bool forward)
        {
            if (needle == null || needle.Length == 0) return -1;
            StringComparison cmp = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int count = _av.Document.LineCount;
            if (forward)
            {
                for (int l = fromLine; l < count; l++)
                {
                    string s = _av.Document.GetText(_av.Document.GetLineByNumber(l + 1));
                    int start = (l == fromLine) ? fromCol : 0;
                    if (start > s.Length) continue;
                    int idx = s.IndexOf(needle, start, cmp);
                    if (idx >= 0) return l * 1000000 + idx;
                }
            }
            else
            {
                for (int l = fromLine; l >= 0; l--)
                {
                    string s = _av.Document.GetText(_av.Document.GetLineByNumber(l + 1));
                    int end = (l == fromLine) ? fromCol : s.Length;
                    int idx = s.LastIndexOf(needle, Math.Min(end, s.Length), cmp);
                    if (idx >= 0) return l * 1000000 + idx;
                }
            }
            return -1;
        }

        public string GetWordAt(int line, int col)
        {
            string s = GetLine(line);
            if (s.Length == 0) return "";
            int start = col;
            int end = col;
            while (start > 0 && (char.IsLetterOrDigit(s[start - 1]) || s[start - 1] == '_')) start--;
            while (end < s.Length && (char.IsLetterOrDigit(s[end]) || s[end] == '_')) end++;
            if (end <= start) return "";
            return s.Substring(start, end - start);
        }

        internal void MarkTextChanged()
        {
            _dirty = true;
        }
    }
}