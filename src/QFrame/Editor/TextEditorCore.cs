using System;
using System.Collections.Generic;
using System.Text;

namespace QFrame.Editor
{
    public sealed class EditOp
    {
        public int Line;
        public int Col;
        public string Removed;
        public string Inserted;
        public bool IsSimpleInsert;
    }

    public sealed class TextEditorCore
    {
        private readonly List<string> _lines = new List<string>();
        private readonly List<EditOp> _undo = new List<EditOp>();
        private readonly List<EditOp> _redo = new List<EditOp>();
        private int _caretLine;
        private int _caretCol;
        private int _anchorLine = -1;
        private int _anchorCol = -1;

        public event EventHandler ContentChanged;
        public event EventHandler CaretChanged;

        public TextEditorCore()
        {
            _lines.Add("");
        }

        public IList<string> Lines { get { return _lines; } }

        public int LineCount { get { return _lines.Count; } }

        public string this[int line]
        {
            get { return _lines[line]; }
        }

        public int CaretLine { get { return _caretLine; } }
        public int CaretCol { get { return _caretCol; } }

        public bool HasSelection
        {
            get { return _anchorLine >= 0; }
        }

        public bool IsDirty { get; set; }

        public bool CanUndo { get { return _undo.Count > 0; } }
        public bool CanRedo { get { return _redo.Count > 0; } }

        public void SetText(string text)
        {
            _lines.Clear();
            if (text == null) text = "";
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] parts = normalized.Split('\n');
            for (int i = 0; i < parts.Length; i++)
                _lines.Add(parts[i]);
            if (_lines.Count == 0) _lines.Add("");
            _caretLine = 0;
            _caretCol = 0;
            _anchorLine = -1;
            _undo.Clear();
            _redo.Clear();
            IsDirty = false;
            FireContentChanged();
            FireCaretChanged();
        }

        public string GetText()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _lines.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(_lines[i]);
            }
            return sb.ToString();
        }

        public int GetLineLength(int line)
        {
            if (line < 0) return 0;
            if (line >= _lines.Count) return 0;
            return _lines[line].Length;
        }

        public void MoveCaret(int line, int col)
        {
            line = Math.Max(0, Math.Min(_lines.Count - 1, line));
            int maxCol = _lines[line].Length;
            col = Math.Max(0, Math.Min(maxCol, col));
            _caretLine = line;
            _caretCol = col;
            _anchorLine = -1;
            FireCaretChanged();
        }

        public void MoveCaretKeepSelection(int line, int col)
        {
            if (_anchorLine < 0)
            {
                _anchorLine = _caretLine;
                _anchorCol = _caretCol;
            }
            line = Math.Max(0, Math.Min(_lines.Count - 1, line));
            col = Math.Max(0, Math.Min(_lines[line].Length, col));
            _caretLine = line;
            _caretCol = col;
            FireCaretChanged();
        }

        public void SetSelection(int startLine, int startCol, int endLine, int endCol)
        {
            startLine = Math.Max(0, Math.Min(_lines.Count - 1, startLine));
            endLine = Math.Max(0, Math.Min(_lines.Count - 1, endLine));
            startCol = Math.Max(0, Math.Min(_lines[startLine].Length, startCol));
            endCol = Math.Max(0, Math.Min(_lines[endLine].Length, endCol));
            _caretLine = endLine;
            _caretCol = endCol;
            _anchorLine = startLine;
            _anchorCol = startCol;
            FireCaretChanged();
        }

        public void ClearSelection()
        {
            _anchorLine = -1;
            FireCaretChanged();
        }

        public int SelectionStartLine { get { return _anchorLine < 0 ? _caretLine : Math.Min(_anchorLine, _caretLine); } }
        public int SelectionStartCol
        {
            get
            {
                if (_anchorLine < 0) return _caretCol;
                if (_anchorLine < _caretLine) return _anchorCol;
                if (_anchorLine > _caretLine) return _caretCol;
                return Math.Min(_anchorCol, _caretCol);
            }
        }
        public int SelectionEndLine { get { return _anchorLine < 0 ? _caretLine : Math.Max(_anchorLine, _caretLine); } }
        public int SelectionEndCol
        {
            get
            {
                if (_anchorLine < 0) return _caretCol;
                if (_anchorLine > _caretLine) return _anchorCol;
                if (_anchorLine < _caretLine) return _caretCol;
                return Math.Max(_anchorCol, _caretCol);
            }
        }

        public string GetSelectionText()
        {
            if (!HasSelection) return "";
            int sl = SelectionStartLine, sc = SelectionStartCol;
            int el = SelectionEndLine, ec = SelectionEndCol;
            return GetTextBetween(sl, sc, el, ec);
        }

        public string GetSelectedTextNormalized()
        {
            return GetSelectionText().Replace("\n", Environment.NewLine);
        }

        public void InsertChar(char ch)
        {
            if (HasSelection) DeleteSelection();
            EditOp op = new EditOp();
            op.Line = _caretLine;
            op.Col = _caretCol;
            op.Inserted = ch.ToString();
            op.IsSimpleInsert = true;
            if (_undo.Count > 0)
            {
                EditOp last = _undo[_undo.Count - 1];
                if (last.IsSimpleInsert && (last.Removed == null || last.Removed.Length == 0) &&
                    last.Line == op.Line && last.Col + last.Inserted.Length == op.Col)
                {
                    last.Inserted += ch;
                    InsertIntoLines(op.Line, op.Col, op.Inserted);
                    _redo.Clear();
                    IsDirty = true;
                    MoveCaret(op.Line, op.Col + 1);
                    FireContentChanged();
                    return;
                }
            }
            ApplyOp(op, true);
            MoveCaret(op.Line, op.Col + 1);
        }

        public void InsertText(string text)
        {
            if (text == null || text.Length == 0) return;
            if (HasSelection) DeleteSelection();
            EditOp op = new EditOp();
            op.Line = _caretLine;
            op.Col = _caretCol;
            op.Inserted = text.Replace("\r\n", "\n").Replace('\r', '\n');
            op.IsSimpleInsert = text.IndexOf('\r') < 0 && text.IndexOf('\n') < 0;
            ApplyOp(op, true);
            string[] parts = op.Inserted.Split('\n');
            if (parts.Length == 1) MoveCaret(op.Line, op.Col + parts[0].Length);
            else MoveCaret(op.Line + parts.Length - 1, parts[parts.Length - 1].Length);
        }

        public void DeleteBackward()
        {
            if (HasSelection)
            {
                DeleteSelection();
                return;
            }
            int lineLen = _lines[_caretLine].Length;
            int col = _caretCol > lineLen ? lineLen : _caretCol;
            if (col == 0)
            {
                if (_caretLine == 0) return;
                int prevLen = _lines[_caretLine - 1].Length;
                EditOp op = new EditOp();
                op.Line = _caretLine - 1;
                op.Col = prevLen;
                op.Removed = "\n";
                ApplyOp(op, true);
                MoveCaret(op.Line, op.Col);
            }
            else
            {
                EditOp op = new EditOp();
                op.Line = _caretLine;
                op.Col = col - 1;
                op.Removed = _lines[_caretLine].Substring(col - 1, 1);
                ApplyOp(op, true);
                MoveCaret(op.Line, op.Col);
            }
        }

        public void DeleteForward()
        {
            if (HasSelection)
            {
                DeleteSelection();
                return;
            }
            if (_caretCol < _lines[_caretLine].Length)
            {
                EditOp op = new EditOp();
                op.Line = _caretLine;
                op.Col = _caretCol;
                op.Removed = _lines[_caretLine].Substring(_caretCol, 1);
                ApplyOp(op, true);
                MoveCaret(op.Line, op.Col);
            }
            else if (_caretLine < _lines.Count - 1)
            {
                EditOp op = new EditOp();
                op.Line = _caretLine;
                op.Col = _caretCol;
                op.Removed = "\n";
                ApplyOp(op, true);
                MoveCaret(op.Line, op.Col);
            }
        }

        public void InsertNewLine(string autoIndent)
        {
            if (HasSelection) DeleteSelection();
            EditOp op = new EditOp();
            op.Line = _caretLine;
            op.Col = _caretCol;
            op.Inserted = "\n" + autoIndent;
            op.IsSimpleInsert = false;
            ApplyOp(op, true);
            MoveCaret(op.Line + 1, autoIndent.Length);
        }

        public void Undo()
        {
            if (_undo.Count == 0) return;
            EditOp op = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            RemoveFromLines(op.Line, op.Col, op.Inserted);
            InsertIntoLines(op.Line, op.Col, op.Removed);
            _redo.Add(op);
            MoveCaret(op.Line, op.Col);
            FireContentChanged();
        }

        public void Redo()
        {
            if (_redo.Count == 0) return;
            EditOp op = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            RemoveFromLines(op.Line, op.Col, op.Removed);
            InsertIntoLines(op.Line, op.Col, op.Inserted);
            _undo.Add(op);
            if (op.Inserted != null && op.Inserted.IndexOf('\n') >= 0)
            {
                string[] parts = op.Inserted.Split('\n');
                MoveCaret(op.Line + parts.Length - 1, parts[parts.Length - 1].Length);
            }
            else
            {
                int len = op.Inserted == null ? 0 : op.Inserted.Length;
                MoveCaret(op.Line, op.Col + len);
            }
            FireContentChanged();
        }

        public int FindText(string needle, int fromLine, int fromCol, bool caseSensitive, bool forward)
        {
            StringComparison cmp = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int startLine = fromLine;
            int startCol = fromCol;
            if (!forward)
            {
                return FindBackward(needle, startLine, startCol, cmp);
            }
            for (int l = startLine; l < _lines.Count; l++)
            {
                string line = _lines[l];
                int searchFrom = (l == startLine) ? startCol : 0;
                if (searchFrom > line.Length) continue;
                int idx = line.IndexOf(needle, searchFrom, cmp);
                if (idx >= 0) return l * 1000000 + idx;
            }
            return -1;
        }

        private int FindBackward(string needle, int startLine, int startCol, StringComparison cmp)
        {
            for (int l = startLine; l >= 0; l--)
            {
                string line = _lines[l];
                int searchTo = (l == startLine) ? startCol : line.Length;
                int idx = line.LastIndexOf(needle, Math.Min(searchTo, line.Length), cmp);
                if (idx >= 0) return l * 1000000 + idx;
            }
            return -1;
        }

        public string GetWordAt(int line, int col)
        {
            if (line < 0 || line >= _lines.Count) return "";
            string s = _lines[line];
            if (s.Length == 0) return "";
            int start = col;
            int end = col;
            while (start > 0 && (char.IsLetterOrDigit(s[start - 1]) || s[start - 1] == '_')) start--;
            while (end < s.Length && (char.IsLetterOrDigit(s[end]) || s[end] == '_')) end++;
            if (end <= start) return "";
            return s.Substring(start, end - start);
        }

        public string GetLine(int line)
        {
            if (line < 0 || line >= _lines.Count) return "";
            return _lines[line];
        }

        public int FindLineStart(int line)
        {
            if (line < 0) return 0;
            int off = 0;
            for (int i = 0; i < line && i < _lines.Count; i++)
                off += _lines[i].Length + 1;
            return off;
        }

        private void DeleteSelection()
        {
            int sl = SelectionStartLine, sc = SelectionStartCol;
            int el = SelectionEndLine, ec = SelectionEndCol;
            EditOp op = new EditOp();
            op.Line = sl;
            op.Col = sc;
            op.Removed = GetTextBetween(sl, sc, el, ec);
            op.IsSimpleInsert = false;
            _caretLine = sl;
            _caretCol = sc;
            _anchorLine = -1;
            ApplyOp(op, true);
        }

        private string GetTextBetween(int sl, int sc, int el, int ec)
        {
            if (sl < 0) sl = 0;
            if (el >= _lines.Count) el = _lines.Count - 1;
            if (el < 0) return "";
            if (sc < 0) sc = 0;
            if (ec < 0) ec = 0;
            if (sc > _lines[sl].Length) sc = _lines[sl].Length;
            if (ec > _lines[el].Length) ec = _lines[el].Length;
            if (sc > ec && sl == el) sc = ec;
            if (sl == el) return _lines[sl].Substring(sc, ec - sc);
            StringBuilder sb = new StringBuilder();
            sb.Append(_lines[sl].Substring(sc));
            for (int l = sl + 1; l < el; l++)
            {
                sb.Append('\n');
                sb.Append(_lines[l]);
            }
            sb.Append('\n');
            sb.Append(_lines[el].Substring(0, ec));
            return sb.ToString();
        }

        private void ApplyOp(EditOp op, bool pushUndo)
        {
            RemoveFromLines(op.Line, op.Col, op.Removed);
            InsertIntoLines(op.Line, op.Col, op.Inserted);
            if (pushUndo)
            {
                _undo.Add(op);
                _redo.Clear();
            }
            IsDirty = true;
            FireContentChanged();
        }

        private void RemoveFromLines(int line, int col, string text)
        {
            if (text == null || text.Length == 0) return;
            string lineText = _lines[line];
            if (text.IndexOf('\n') < 0)
            {
                _lines[line] = lineText.Remove(col, text.Length);
                return;
            }
            string[] parts = text.Split('\n');
            int lastLen = parts[parts.Length - 1].Length;
            string newLine = lineText.Substring(0, col) + _lines[line + parts.Length - 1].Substring(lastLen);
            _lines.RemoveRange(line, parts.Length);
            _lines.Insert(line, newLine);
        }

        private void InsertIntoLines(int line, int col, string text)
        {
            if (text == null || text.Length == 0) return;
            if (text.IndexOf('\n') < 0)
            {
                _lines[line] = _lines[line].Insert(col, text);
                return;
            }
            string[] parts = text.Split('\n');
            string head = _lines[line].Substring(0, col);
            string tail = _lines[line].Substring(col);
            _lines.RemoveAt(line);
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (i == 0) part = head + part;
                if (i == parts.Length - 1) part = part + tail;
                _lines.Insert(line + i, part);
            }
        }

        private void FireContentChanged()
        {
            if (ContentChanged != null) ContentChanged(this, EventArgs.Empty);
        }

        private void FireCaretChanged()
        {
            if (CaretChanged != null) CaretChanged(this, EventArgs.Empty);
        }
    }
}
