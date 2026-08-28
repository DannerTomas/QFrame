using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Indentation.CSharp;
using ICSharpCode.AvalonEdit.Rendering;

namespace QFrame.Editor
{
    public sealed class TextEditor : Control
    {
        private readonly ICSharpCode.AvalonEdit.TextEditor _av;
        private readonly AvalonEditorCore _bridge;
        private readonly ElementHost _host;
        private readonly HashSet<int> _breakpoints = new HashSet<int>();
        private readonly ContextMenuStrip _menu;
        private readonly BreakpointMargin _bpMargin;
        private readonly DebugLineRenderer _debugRenderer;
        private readonly DiagnosticRenderer _diagRenderer;
        private List<EditorDiagnostic> _diags = new List<EditorDiagnostic>();
        private bool _acceptingInput = true;
        private int _debugLine = -1;
        private int _tabSize = 4;
        private bool _autoIndent = true;
        private bool _showLineNumbers = true;

        public event EventHandler StatusChanged;
        public event EventHandler BreakpointToggled;
        public event EventHandler RequestFind;
        public event EventHandler EditingBlocked;
        public event EventHandler<System.Windows.Forms.KeyEventArgs> BeforeKeyDown;
        public event EventHandler ContentChanged;

        public TextEditor()
        {
            _av = new ICSharpCode.AvalonEdit.TextEditor();
            _av.ShowLineNumbers = true;
            try { _av.SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("C#"); } catch { }
            _av.Options.IndentationSize = 4;
            _av.Options.ShowTabs = true;
            try { _av.TextArea.IndentationStrategy = new CSharpIndentationStrategy(_av.Options); } catch { }
            try { _av.FontFamily = new System.Windows.Media.FontFamily("Consolas"); } catch { }
            _av.FontSize = 13;

            _bpMargin = new BreakpointMargin(this);
            _av.TextArea.LeftMargins.Insert(0, _bpMargin);
            _debugRenderer = new DebugLineRenderer(this);
            _av.TextArea.TextView.BackgroundRenderers.Add(_debugRenderer);
            _diagRenderer = new DiagnosticRenderer(this);
            _av.TextArea.TextView.BackgroundRenderers.Add(_diagRenderer);
            _av.MouseHover += OnAvMouseHover;

            _bridge = new AvalonEditorCore(_av);

            _host = new ElementHost();
            _host.Dock = DockStyle.Fill;
            _host.Child = _av;
            Controls.Add(_host);

            _menu = BuildContextMenu();
            _host.ContextMenuStrip = _menu;
            ApplyMenuTheme();
            UI.ThemeManager.Changed += delegate { ApplyMenuTheme(); ApplyTheme(); };
            ApplyTheme();

            _av.TextChanged += delegate
            {
                _bridge.MarkTextChanged();
                OnContentChanged();
                OnStatusChanged();
            };
            _av.TextArea.Caret.PositionChanged += delegate { OnStatusChanged(); };
            _av.TextArea.SelectionChanged += delegate { OnStatusChanged(); };
            _av.TextArea.PreviewKeyDown += OnAvPreviewKeyDown;

            TabStop = true;
        }

        private void OnAvPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            Keys k = (Keys)KeyInterop.VirtualKeyFromKey(e.Key);
            var mods = System.Windows.Input.Keyboard.Modifiers;
            if ((mods & System.Windows.Input.ModifierKeys.Control) != 0) k |= Keys.Control;
            if ((mods & System.Windows.Input.ModifierKeys.Shift) != 0) k |= Keys.Shift;
            if ((mods & System.Windows.Input.ModifierKeys.Alt) != 0) k |= Keys.Alt;
            System.Windows.Forms.KeyEventArgs ke = new System.Windows.Forms.KeyEventArgs(k);
            if (BeforeKeyDown != null) BeforeKeyDown(this, ke);
            if (ke.Handled) e.Handled = true;
            if (!_acceptingInput)
            {
                if (EditingBlocked != null) EditingBlocked(this, EventArgs.Empty);
                e.Handled = true;
            }
        }

        private void OnContentChanged() { if (ContentChanged != null) ContentChanged(this, EventArgs.Empty); }
        private void OnStatusChanged() { if (StatusChanged != null) StatusChanged(this, EventArgs.Empty); }
        internal void RaiseBreakpointToggled()
        {
            if (BreakpointToggled != null) BreakpointToggled(this, EventArgs.Empty);
            if (_bpMargin != null) _bpMargin.InvalidateVisual();
        }

        public AvalonEditorCore Core { get { return _bridge; } }

        public bool AcceptingInput
        {
            get { return _acceptingInput; }
            set { _acceptingInput = value; _av.IsReadOnly = !value; }
        }

        public bool IsModified { get { return _bridge.IsDirty; } }

        public void MarkSaved() { _bridge.IsDirty = false; }

        public new string Text
        {
            get { return _bridge.GetText(); }
            set { _bridge.SetText(value); }
        }

        public string FileName = "";

        public int CaretLine { get { return _bridge.CaretLine; } }
        public int CaretCol { get { return _bridge.CaretCol; } }
        public bool HasSelection { get { return _bridge.HasSelection; } }

        public System.Drawing.Point GetCaretScreenPosition()
        {
            TextView tv = _av.TextArea.TextView;
            try { tv.UpdateLayout(); } catch { }
            System.Windows.Point p = tv.GetVisualPosition(_av.TextArea.Caret.Position, VisualYPosition.LineBottom);
            // GetVisualPosition is document-space; convert to viewport-space by
            // removing the scroll offset BEFORE mapping to screen pixels.
            System.Windows.Vector so = tv.ScrollOffset;
            p = new System.Windows.Point(p.X - so.X, p.Y - so.Y);
            System.Windows.Point wpf = tv.PointToScreen(p);
            return new System.Drawing.Point((int)wpf.X, (int)wpf.Y);
        }

        /// <summary>
        /// True when the user is actually working in THIS editor (WinForms or
        /// hosted-WPF keyboard focus). Used to stop the completion machinery
        /// from stealing focus back while the user types in other panes.
        /// </summary>
        public bool HasInputFocus
        {
            get
            {
                if (ContainsFocus) return true;
                try { return _av != null && _av.TextArea.IsKeyboardFocusWithin; }
                catch { return false; }
            }
        }

        /// <summary>
        /// Screen Y of the caret line's TOP edge; used to flip the completion
        /// popup above the caret line without covering it.
        /// </summary>
        public int GetCaretLineTopScreenY()
        {
            try
            {
                TextView tv = _av.TextArea.TextView;
                tv.UpdateLayout();
                System.Windows.Point p = tv.GetVisualPosition(_av.TextArea.Caret.Position, VisualYPosition.LineTop);
                System.Windows.Vector so = tv.ScrollOffset;
                p = new System.Windows.Point(p.X - so.X, p.Y - so.Y);
                System.Windows.Point wpf = tv.PointToScreen(p);
                return (int)wpf.Y;
            }
            catch { return -1; }
        }

        public int TabSize
        {
            get { return _tabSize; }
            set { _tabSize = value; if (_av != null) _av.Options.IndentationSize = Math.Max(1, value); }
        }

        public bool AutoIndent
        {
            get { return _autoIndent; }
            set { _autoIndent = value; }
        }

        public bool ShowLineNumbers
        {
            get { return _showLineNumbers; }
            set { _showLineNumbers = value; if (_av != null) _av.ShowLineNumbers = value; }
        }

        public Font EditorFont
        {
            get { return base.Font; }
            set
            {
                if (value == null) return;
                base.Font = value;
                try
                {
                    _av.FontFamily = new System.Windows.Media.FontFamily(value.Name);
                    _av.FontSize = value.SizeInPoints * 96.0 / 72.0;
                }
                catch { }
            }
        }

        public IEnumerable<int> Breakpoints { get { return _breakpoints; } }

        public bool ToggleBreakpoint(int line)
        {
            bool on;
            if (_breakpoints.Contains(line)) { _breakpoints.Remove(line); on = false; }
            else { _breakpoints.Add(line); on = true; }
            if (_bpMargin != null) _bpMargin.InvalidateVisual();
            return on;
        }

        public void SetBreakpoint(int line, bool on)
        {
            if (on) _breakpoints.Add(line); else _breakpoints.Remove(line);
            if (_bpMargin != null) _bpMargin.InvalidateVisual();
        }

        public void ClearBreakpoints()
        {
            _breakpoints.Clear();
            if (_bpMargin != null) _bpMargin.InvalidateVisual();
        }

        public int[] GetBreakpointArray()
        {
            int[] arr = new int[_breakpoints.Count];
            _breakpoints.CopyTo(arr);
            return arr;
        }

        public int DebugLine
        {
            get { return _debugLine; }
            set
            {
                _debugLine = value;
                if (_av != null) _av.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
            }
        }

        public void ClearDebugState()
        {
            _debugLine = -1;
            if (_av != null) _av.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
        }

        public void SetTypeNames(ICollection<string> names) { }
        public void RefreshHighlight() { }

        public void ScrollToLine(int line)
        {
            if (_av != null) _av.ScrollToLine(line + 1);
        }

        public void FocusCaret()
        {
            if (_bridge.HasSelection) _bridge.ClearSelection();
            if (_host != null) _host.Focus();
            _av.Focus();
        }

        public void Cut()
        {
            if (_bridge.HasSelection)
            {
                System.Windows.Forms.Clipboard.SetText(_bridge.GetSelectedTextNormalized());
                _bridge.DeleteBackward();
            }
        }

        public void Copy()
        {
            if (_bridge.HasSelection)
                System.Windows.Forms.Clipboard.SetText(_bridge.GetSelectedTextNormalized());
        }

        public void Paste()
        {
            if (System.Windows.Forms.Clipboard.ContainsText())
                _bridge.InsertText(System.Windows.Forms.Clipboard.GetText());
        }

        public void SelectAll()
        {
            _bridge.SetSelection(0, 0, _bridge.LineCount - 1, _bridge.GetLineLength(_bridge.LineCount - 1));
        }

        public void Delete()
        {
            if (_bridge.HasSelection) _bridge.DeleteBackward();
            else _bridge.DeleteForward();
        }

        public void Undo() { _bridge.Undo(); }
        public void Redo() { _bridge.Redo(); }

        public bool CanUndo { get { return _bridge.CanUndo; } }
        public bool CanRedo { get { return _bridge.CanRedo; } }

        public int FindNext(string needle, bool caseSensitive)
        {
            if (needle.Length == 0) return -1;
            int pos = _bridge.FindText(needle, _bridge.CaretLine, _bridge.CaretCol, caseSensitive, true);
            if (pos < 0) pos = _bridge.FindText(needle, 0, 0, caseSensitive, true);
            if (pos < 0) return -1;
            int line = pos / 1000000;
            int col = pos % 1000000;
            _bridge.SetSelection(line, col, line, col + needle.Length);
            ScrollToLine(line);
            Focus();
            return pos;
        }

        public int ReplaceNext(string needle, string replacement, bool caseSensitive)
        {
            if (_bridge.HasSelection && _bridge.GetSelectionText().Length == needle.Length &&
                string.Compare(_bridge.GetSelectionText(), needle, caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase) == 0)
            {
                _bridge.InsertText(replacement);
                return 1;
            }
            if (FindNext(needle, caseSensitive) >= 0) return 0;
            return -1;
        }

        public int ReplaceAll(string needle, string replacement, bool caseSensitive)
        {
            int count = 0;
            if (needle.Length == 0) return 0;
            _bridge.SetSelection(0, 0, 0, 0);
            StringComparison cmp = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int line = 0;
            int col = 0;
            while (line < _bridge.LineCount)
            {
                int idx = _bridge.GetLine(line).IndexOf(needle, col, cmp);
                if (idx >= 0)
                {
                    _bridge.SetSelection(line, idx, line, idx + needle.Length);
                    _bridge.InsertText(replacement);
                    count++;
                    col = idx + replacement.Length;
                }
                else
                {
                    line++;
                    col = 0;
                }
            }
            return count;
        }

        public void SetFontFromSettings(string fontName, float size)
        {
            try
            {
                Font f = new Font(fontName, size);
                EditorFont = f;
            }
            catch { }
        }

        private ContextMenuStrip BuildContextMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem miUndo = new ToolStripMenuItem("撤销");
            miUndo.Click += delegate { Undo(); };
            ToolStripMenuItem miRedo = new ToolStripMenuItem("重做");
            miRedo.Click += delegate { Redo(); };
            ToolStripMenuItem miCut = new ToolStripMenuItem("剪切");
            miCut.Click += delegate { Cut(); };
            ToolStripMenuItem miCopy = new ToolStripMenuItem("复制");
            miCopy.Click += delegate { Copy(); };
            ToolStripMenuItem miPaste = new ToolStripMenuItem("粘贴");
            miPaste.Click += delegate { Paste(); };
            ToolStripMenuItem miDelete = new ToolStripMenuItem("删除");
            miDelete.Click += delegate { Delete(); };
            m.Items.Add(miUndo);
            m.Items.Add(miRedo);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(miCut);
            m.Items.Add(miCopy);
            m.Items.Add(miPaste);
            m.Items.Add(miDelete);
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem selectAll = new ToolStripMenuItem("全选");
            selectAll.Click += delegate { SelectAll(); };
            m.Items.Add(selectAll);
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem find = new ToolStripMenuItem("查找...");
            find.Click += delegate { if (RequestFind != null) RequestFind(this, EventArgs.Empty); };
            m.Items.Add(find);
            ToolStripMenuItem bp = new ToolStripMenuItem("切换断点");
            bp.Click += delegate
            {
                ToggleBreakpoint(_bridge.CaretLine);
                RaiseBreakpointToggled();
            };
            m.Items.Add(bp);
            m.Opening += delegate
            {
                miUndo.Enabled = CanUndo;
                miRedo.Enabled = CanRedo;
                miCut.Enabled = _bridge.HasSelection;
                miCopy.Enabled = _bridge.HasSelection;
                miDelete.Enabled = _bridge.HasSelection;
                miPaste.Enabled = System.Windows.Forms.Clipboard.ContainsText();
                ApplyMenuTheme();
            };
            return m;
        }

        private void ApplyMenuTheme()
        {
            UI.ThemeColors t = UI.ThemeManager.Colors;
            _menu.BackColor = t.MenuBg;
            _menu.ForeColor = t.MenuText;
            foreach (ToolStripItem item in _menu.Items)
            {
                item.BackColor = t.MenuBg;
                item.ForeColor = t.MenuText;
                ToolStripMenuItem mi = item as ToolStripMenuItem;
                if (mi != null && !mi.Enabled) mi.ForeColor = t.DisabledText;
            }
        }

        private static System.Windows.Media.Color ToMedia(System.Drawing.Color c)
        {
            return System.Windows.Media.Color.FromArgb(c.A, c.R, c.G, c.B);
        }

        private void ApplyTheme()
        {
            if (_av == null) return;
            UI.ThemeColors t = UI.ThemeManager.Colors;
            _av.Background = new SolidColorBrush(ToMedia(t.EditorBg));
            _av.Foreground = new SolidColorBrush(ToMedia(t.EditorFg));
        }

        private sealed class BreakpointMargin : AbstractMargin
        {
            private readonly TextEditor _owner;
            public BreakpointMargin(TextEditor owner) { _owner = owner; }

            protected override System.Windows.Size MeasureOverride(System.Windows.Size available)
            {
                return new System.Windows.Size(14, available.Height);
            }

            protected override void OnMouseDown(MouseButtonEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.ChangedButton == MouseButton.Left)
                {
                    double y = e.GetPosition(this).Y;
                    DocumentLine dl = _owner._av.TextArea.TextView.GetDocumentLineByVisualTop(y);
                    if (dl != null)
                    {
                        _owner.ToggleBreakpoint(dl.LineNumber - 1);
                        _owner.RaiseBreakpointToggled();
                    }
                }
            }

            protected override void OnRender(DrawingContext dc)
            {
                base.OnRender(dc);
                TextView tv = _owner._av.TextArea.TextView;
                foreach (int line in _owner._breakpoints)
                {
                    double y = tv.GetVisualTopByDocumentLine(line + 1) - tv.VerticalOffset;
                    double cy = y + tv.DefaultLineHeight / 2.0;
                    dc.DrawEllipse(System.Windows.Media.Brushes.Crimson, new System.Windows.Media.Pen(System.Windows.Media.Brushes.DarkRed, 1), new System.Windows.Point(7, cy), 5, 5);
                }
            }
        }

        public sealed class EditorDiagnostic
        {
            public int Line;       // 0-based
            public int Column;     // 0-based character index
            public int Length;
            public bool IsError;
            public string Message;
        }

        public void SetDiagnostics(List<EditorDiagnostic> diags)
        {
            _diags = diags ?? new List<EditorDiagnostic>();
            try { _av.TextArea.TextView.InvalidateLayer(KnownLayer.Background); } catch { }
        }

        private void OnAvMouseHover(object sender, System.Windows.Input.MouseEventArgs e)
        {
            try
            {
                TextView tv = _av.TextArea.TextView;
                System.Windows.Point pt = e.GetPosition(tv);
                TextViewPosition? tvp = tv.GetPosition(pt);
                if (tvp == null) return;
                int offset = tv.Document.GetOffset(tvp.Value.Line, tvp.Value.Column);
                string msg = FindDiagnosticAt(offset);
                if (msg != null) { _av.ToolTip = msg; e.Handled = true; }
                else _av.ToolTip = null;
            }
            catch { }
        }

        private string FindDiagnosticAt(int offset)
        {
            DocumentLine dl = _av.Document.GetLineByOffset(offset);
            int lineIdx = dl.LineNumber - 1;
            int col = offset - dl.Offset;
            for (int i = 0; i < _diags.Count; i++)
            {
                EditorDiagnostic d = _diags[i];
                if (d.Line != lineIdx) continue;
                if (col >= d.Column && col <= d.Column + d.Length)
                    return d.Message;
            }
            return null;
        }

        private sealed class DiagnosticRenderer : IBackgroundRenderer
        {
            private readonly TextEditor _owner;
            public DiagnosticRenderer(TextEditor owner) { _owner = owner; }
            public KnownLayer Layer { get { return KnownLayer.Background; } }

            public void Draw(TextView textView, DrawingContext dc)
            {
                var diags = _owner._diags;
                if (diags == null || diags.Count == 0) return;
                foreach (var d in diags)
                {
                    if (d.Line < 0 || d.Line >= textView.Document.LineCount) continue;
                    DocumentLine dl = textView.Document.GetLineByNumber(d.Line + 1);
                    int lineStart = dl.Offset;
                    int startOff = lineStart + Math.Min(d.Column, dl.Length);
                    int endOff = lineStart + Math.Min(d.Column + d.Length, dl.Length);
                    if (startOff > endOff) continue;
                    var seg = new TextSegment { StartOffset = startOff, EndOffset = endOff };
                    var builder = new ICSharpCode.AvalonEdit.Rendering.BackgroundGeometryBuilder();
                    builder.AddSegment(textView, seg);
                    var geo = builder.CreateGeometry();
                    if (geo == null) continue;
                    var r = geo.Bounds;
                    if (r.Width <= 0) continue;
                    System.Windows.Media.Color c = d.IsError ? Colors.Red : Colors.Orange;
                    DrawSquiggle(dc, r, c);
                }
            }

            private static void DrawSquiggle(DrawingContext dc, Rect r, System.Windows.Media.Color c)
            {
                double y = r.Bottom - 1.5;
                var fig = new PathFigure();
                fig.StartPoint = new System.Windows.Point(r.Left, y);
                double x = r.Left;
                bool up = true;
                while (x < r.Right)
                {
                    double nx = Math.Min(x + 3, r.Right);
                    fig.Segments.Add(new LineSegment(new System.Windows.Point(nx, up ? y - 2 : y + 2), true));
                    x = nx; up = !up;
                }
                var geo = new PathGeometry();
                geo.Figures.Add(fig);
                dc.DrawGeometry(null, new System.Windows.Media.Pen(new SolidColorBrush(c), 1), geo);
            }
        }

        private sealed class DebugLineRenderer : IBackgroundRenderer
        {
            private readonly TextEditor _owner;
            public DebugLineRenderer(TextEditor owner) { _owner = owner; }
            public KnownLayer Layer { get { return KnownLayer.Background; } }
            public void Draw(TextView textView, DrawingContext dc)
            {
                int line = _owner._debugLine;
                if (line < 0 || line >= textView.Document.LineCount) return;
                double y = textView.GetVisualTopByDocumentLine(line + 1) - textView.VerticalOffset;
                double h = textView.DefaultLineHeight;
                Rect r = new Rect(0, y, textView.ActualWidth, h);
                dc.DrawRectangle(new SolidColorBrush(System.Windows.Media.Color.FromArgb(70, 255, 230, 0)), null, r);
            }
        }
    }
}