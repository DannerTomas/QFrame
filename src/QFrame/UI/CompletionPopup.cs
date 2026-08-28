using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QFrame.IntelliSense;

namespace QFrame.UI
{
    public sealed class CompletionPopup : Form
    {
        private sealed class NoFocusListBox : ListBox
        {
            public NoFocusListBox()
            {
                SetStyle(ControlStyles.Selectable, false);
            }
        }

        private readonly ListBox _list;
        private readonly Label _hint;
        private List<CompletionItem> _items = new List<CompletionItem>();
        private int _itemHeight = 20;
        private double _scale = 1.0;

        public event Action<CompletionItem> ItemAccepted;
        public event Action RequestFocusEditor;

        public CompletionPopup()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            _list = new NoFocusListBox();
            _list.Dock = DockStyle.Fill;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = _itemHeight;
            _list.IntegralHeight = false;
            _list.BorderStyle = BorderStyle.None;
            _list.TabStop = false;
            // The list must never take focus away from the editor; the NoFocusListBox
            // subclass disables selectability so focus stays on the code editor.
            _list.DrawItem += OnDrawItem;
            _list.SelectedIndexChanged += delegate { UpdateHint(); };
            _list.MouseDoubleClick += delegate { Accept(); };
            _list.MouseClick += delegate { if (RequestFocusEditor != null) RequestFocusEditor(); };
            _hint = new Label();
            _hint.Dock = DockStyle.Bottom;
            _hint.Height = 22;
            _hint.Padding = new Padding(4, 2, 4, 2);
            _hint.AutoEllipsis = true;
            Controls.Add(_list);
            Controls.Add(_hint);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Font = new Font("Segoe UI", 10f);
            _hint.Font = new Font("Consolas", 8.5f);
            ApplyTheme();
        }

        // Never activate when shown: the code editor keeps keyboard focus.
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // Owned by the main form (set in MainForm ctor) so it always
                // stays above it. WS_EX_NOACTIVATE keeps keyboard focus on the
                // editor; WS_EX_TOOLWINDOW hides it from the taskbar.
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        // Show without activating so the code editor never loses keyboard focus.
        private void ShowNoActivate()
        {
            if (!IsHandleCreated) CreateHandle();
            ShowWindowNoActivate(Handle, 4); // SW_SHOWNOACTIVATE
        }

        [DllImport("user32.dll", EntryPoint = "ShowWindow")]
        private static extern bool ShowWindowNoActivate(IntPtr hWnd, int nCmdShow);

        // Clicking the popup must not move focus away from the editor.
        protected override void WndProc(ref Message m)
        {
            const int WM_MOUSEACTIVATE = 0x0021;
            const int MA_NOACTIVATE = 0x0003;
            if (m.Msg == WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
        }

        public void ApplyTheme()
        {
            ThemeColors t = ThemeManager.Colors;
            BackColor = t.CompletionBg;
            ForeColor = t.CompletionFg;
            _list.BackColor = t.CompletionBg;
            _list.ForeColor = t.CompletionFg;
            _hint.BackColor = t.CompletionBg;
            _hint.ForeColor = t.CompletionHint;
        }

        public void ShowItems(Point screenPosition, int caretLineTopY, List<CompletionItem> items)
        {
            double scale = GetDpiScale();
            _scale = scale;
            _itemHeight = (int)Math.Round(20 * scale);
            _list.ItemHeight = _itemHeight;
            _hint.Height = (int)Math.Round(22 * scale);
            _items = items;
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = 0; i < items.Count; i++)
                _list.Items.Add(items[i]);
            _list.EndUpdate();
            if (items.Count == 0)
            {
                HidePopup();
                return;
            }
            _list.SelectedIndex = 0;
            Reposition(screenPosition, caretLineTopY);
            UpdateHint();
            if (!Visible) ShowNoActivate();
            BringToFront();
            // The popup never receives focus; make sure the editor keeps it so
            // typing and arrow-key navigation continue to work.
            if (RequestFocusEditor != null) RequestFocusEditor();
        }

        public void Reposition(Point screenPosition, int caretLineTopY)
        {
            double scale = GetDpiScale();
            _scale = scale;
            _itemHeight = (int)Math.Round(20 * scale);
            _list.ItemHeight = _itemHeight;
            _hint.Height = (int)Math.Round(22 * scale);
            int width = (int)Math.Round(320 * scale);
            int height = Math.Min((int)Math.Round((double)(_items.Count * _itemHeight + _hint.Height + 2)), (int)Math.Round(260 * scale));
            foreach (CompletionItem item in _items)
            {
                int w = TextRenderer.MeasureText(item.Display, Font).Width + (int)Math.Round(36 * scale);
                if (w > width) width = Math.Min(w, (int)Math.Round(520 * scale));
            }
            Screen screen = Screen.FromPoint(screenPosition);
            int x = screenPosition.X;
            int waTop = screen.WorkingArea.Top;
            int waBottom = screen.WorkingArea.Bottom;
            int gap = (int)Math.Round(2 * scale);
            // screenPosition is the BOTTOM edge of the caret's line: hug it.
            int y = screenPosition.Y + gap;
            if (y + height > waBottom)
            {
                // Flip above the caret line; its TOP edge is the ceiling so we
                // never cover the line being typed. If the anchor looks stale
                // (outside the working area), fall back to a clamped value.
                int top = caretLineTopY;
                if (top <= 0 || top >= screenPosition.Y || top > waBottom || top < waTop)
                    top = Math.Min(screenPosition.Y, waBottom);
                y = top - height - gap;
            }
            // Hard clamps: the popup must stay fully inside the working area
            // even when the editor reports stale/out-of-view coordinates.
            if (y + height > waBottom) y = waBottom - height;
            if (y < waTop) y = waTop;
            if (x + width > screen.WorkingArea.Right)
                x = screen.WorkingArea.Right - width;
            Bounds = new Rectangle(x, y, width, height);
        }

        private double GetDpiScale()
        {
            try
            {
                using (Graphics g = CreateGraphics())
                    return Math.Max(0.5, g.DpiY / 96.0);
            }
            catch
            {
                return 1.0;
            }
        }

        public void HidePopup()
        {
            if (Visible) Hide();
        }

        public void UpdateFilter(List<CompletionItem> items)
        {
            int prev = _list.SelectedIndex;
            _items = items;
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = 0; i < items.Count; i++)
                _list.Items.Add(items[i]);
            _list.EndUpdate();
            if (items.Count == 0)
            {
                HidePopup();
                return;
            }
            if (prev >= 0 && prev < items.Count) _list.SelectedIndex = prev;
            else _list.SelectedIndex = 0;
            UpdateHint();
        }

        public bool IsOpen { get { return Visible && _items.Count > 0; } }

        public bool HandleKeyDown(KeyEventArgs e)
        {
            Keys code = e.KeyCode;
            if (code == Keys.Up)
            {
                MoveSelection(-1);
                return true;
            }
            if (code == Keys.Down)
            {
                MoveSelection(1);
                return true;
            }
            if (code == Keys.PageUp)
            {
                MoveSelection(-10);
                return true;
            }
            if (code == Keys.PageDown)
            {
                MoveSelection(10);
                return true;
            }
            if (code == Keys.Home)
            {
                _list.SelectedIndex = 0;
                return true;
            }
            if (code == Keys.End)
            {
                if (_list.Items.Count > 0) _list.SelectedIndex = _list.Items.Count - 1;
                return true;
            }
            if (code == Keys.Tab || code == Keys.Enter)
            {
                Accept();
                return true;
            }
            if (code == Keys.Escape)
            {
                HidePopup();
                return true;
            }
            if (code == Keys.Left || code == Keys.Right)
            {
                HidePopup();
                return false;
            }
            return false;
        }

        private void MoveSelection(int delta)
        {
            if (_list.Items.Count == 0) return;
            int idx = _list.SelectedIndex + delta;
            if (idx < 0) idx = 0;
            if (idx >= _list.Items.Count) idx = _list.Items.Count - 1;
            _list.SelectedIndex = idx;
            _list.TopIndex = Math.Max(0, idx - 4);
        }

        private void Accept()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _items.Count)
            {
                HidePopup();
                return;
            }
            CompletionItem item = _items[_list.SelectedIndex];
            HidePopup();
            if (ItemAccepted != null) ItemAccepted(item);
        }

        private void UpdateHint()
        {
            if (_list.SelectedIndex >= 0 && _list.SelectedIndex < _items.Count)
                _hint.Text = _items[_list.SelectedIndex].Tooltip;
            else
                _hint.Text = "";
        }

        private void FocusEditor()
        {
            if (RequestFocusEditor != null) RequestFocusEditor();
        }

        private void OnDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            ThemeColors t = ThemeManager.Colors;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color bg = selected ? t.CompletionSelBg : t.CompletionBg;
            Color fg = selected ? t.CompletionSelText : t.CompletionFg;
            using (SolidBrush b = new SolidBrush(bg))
                e.Graphics.FillRectangle(b, e.Bounds);
            CompletionItem item = (CompletionItem)_list.Items[e.Index];
            Color marker = KindColor(item.Kind, t);
            int m = (int)Math.Round(4 * _scale);
            int ms = (int)Math.Round(8 * _scale);
            int my = (int)Math.Round(6 * _scale);
            int tx = (int)Math.Round(18 * _scale);
            using (SolidBrush b = new SolidBrush(marker))
                e.Graphics.FillRectangle(b, e.Bounds.X + m, e.Bounds.Y + my, ms, ms);
            using (SolidBrush b = new SolidBrush(fg))
                e.Graphics.DrawString(item.Display, Font, b, e.Bounds.X + tx, e.Bounds.Y + (int)Math.Round(_scale * 1.0));
        }

        private static Color KindColor(string kind, ThemeColors t)
        {
            switch (kind)
            {
                case "关键字": return Color.FromArgb(140, 120, 240);
                case "代码片段": return Color.FromArgb(90, 170, 90);
                case "类": return Color.FromArgb(78, 201, 176);
                case "结构": return Color.FromArgb(78, 201, 176);
                case "接口": return Color.FromArgb(100, 150, 220);
                case "枚举": return Color.FromArgb(220, 120, 160);
                case "委托": return Color.FromArgb(180, 130, 200);
                case "类型": return Color.FromArgb(78, 201, 176);
                case "局部变量": return Color.FromArgb(120, 160, 220);
                case "参数": return Color.FromArgb(120, 160, 220);
                case "字段": return Color.FromArgb(220, 160, 90);
                case "常量": return Color.FromArgb(220, 160, 90);
                case "属性": return Color.FromArgb(220, 160, 90);
                case "方法": return Color.FromArgb(180, 130, 200);
                case "事件": return Color.FromArgb(220, 160, 90);
                case "命名空间": return Color.FromArgb(140, 140, 145);
            }
            return Color.Gray;
        }
    }
}

