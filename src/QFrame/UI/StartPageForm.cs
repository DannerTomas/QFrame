using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QFrame.UI
{
    /// <summary>
    /// Visual-Studio-style start page shown when QFrame launches without a
    /// project argument. Offers recent projects, new/open project and a
    /// "continue without project" escape hatch.
    /// </summary>
    public enum StartChoice
    {
        NewProject,
        OpenProject,
        RecentProject,
        Continue
    }

    /// <summary>
    /// Visual-Studio-style start page shown when QFrame launches without a
    /// project argument. Offers recent projects, new/open project and a
    /// "continue without project" escape hatch.
    /// </summary>
    public sealed class StartPageForm : Form
    {
        /// <summary>Recent project the user picked, or null.</summary>
        public string SelectedProjectPath;

        /// <summary>Raised when the user picks an action (tile / recent item / ...).</summary>
        public event Action<StartChoice> Chosen;

        private void Raise(StartChoice c)
        {
            Action<StartChoice> h = Chosen;
            if (h != null) h(c);
        }

        private readonly AppSettings _settings;
        private readonly ListBox _list;
        private double _scale = 1.0;

        public StartPageForm(AppSettings settings)
        {
            _settings = settings;
            Text = "QFrame";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            // Centered manually in OnLoad — FormStartPosition.CenterScreen
            // mispositions the window under high-DPI scaling.
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;

            using (Graphics g = CreateGraphics())
                _scale = Math.Max(1.0, g.DpiY / 96.0);
            int s = (int)Math.Round(_scale);
            ClientSize = new Size(680 * s, 440 * s);

            // ---- Left brand panel -------------------------------------------------
            Panel brand = new Panel();
            brand.Dock = DockStyle.Left;
            brand.Width = 216 * s;
            brand.BackColor = Color.FromArgb(38, 79, 138);

            Label title = new Label();
            title.Text = "QFrame";
            title.ForeColor = Color.White;
            title.Font = new Font("Microsoft YaHei UI", 22f, FontStyle.Bold);
            title.AutoSize = true;
            title.BackColor = Color.Transparent;
            title.Location = new Point(20 * s, 26 * s);
            brand.Controls.Add(title);

            string ver = VersionText();
            Label sub = new Label();
            sub.Text = ver.Length == 0 ? "开 发 系 统" : ("开 发 系 统\n版本 " + ver);
            sub.ForeColor = Color.FromArgb(205, 220, 240);
            sub.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            sub.AutoSize = true;
            sub.BackColor = Color.Transparent;
            sub.Location = new Point(22 * s, 84 * s);
            brand.Controls.Add(sub);

            int y = sub.Location.Y + sub.PreferredHeight + (int)Math.Round(28 * _scale);
            foreach (string cap in new string[] { "新建项目…", "打开项目…", "继续（无项目）" })
            {
                EventHandler click;
                if (cap.StartsWith("新建")) click = delegate { Raise(StartChoice.NewProject); };
                else if (cap.StartsWith("打开")) click = delegate { Raise(StartChoice.OpenProject); };
                else click = delegate { Raise(StartChoice.Continue); };
                Button b = MakeTile(cap, click);
                b.Location = new Point((int)Math.Round(18 * _scale), y);
                b.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                brand.Controls.Add(b);
                y += b.Height + (int)Math.Round(10 * _scale);
            }
            Controls.Add(brand);

            // ---- Right: recent projects ------------------------------------------
            Panel right = new Panel();
            right.Dock = DockStyle.Fill;
            right.BackColor = ThemeManager.Colors.EditorBg;
            right.Padding = new Padding(18 * s, 16 * s, 18 * s, 12 * s);
            Controls.Add(right);
            right.BringToFront();

            Label head = new Label();
            head.Text = "最近打开的项目";
            head.ForeColor = ThemeManager.Colors.EditorFg;
            head.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            head.Dock = DockStyle.Top;
            head.Height = 30 * s;
            right.Controls.Add(head);

            Label hint = new Label();
            hint.Text = "单击打开 · Delete 从列表移除";
            hint.ForeColor = ThemeManager.Colors.CompletionHint;
            hint.Dock = DockStyle.Bottom;
            hint.Height = 24 * s;
            right.Controls.Add(hint);

            _list = new ListBox();
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.IntegralHeight = false;
            _list.BorderStyle = BorderStyle.None;
            _list.ItemHeight = (int)Math.Round(46 * _scale);
            _list.BackColor = ThemeManager.Colors.EditorBg;
            _list.ForeColor = ThemeManager.Colors.EditorFg;
            _list.Dock = DockStyle.Fill;
            _list.DrawItem += OnDrawItem;
            _list.DoubleClick += delegate { OpenSelected(); };
            _list.KeyDown += delegate (object snd, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Delete) RemoveSelected();
                else if (e.KeyCode == Keys.Enter) { e.Handled = true; OpenSelected(); }
            };
            ContextMenuStrip cm = new ContextMenuStrip();
            cm.Items.Add("打开", null, delegate { OpenSelected(); });
            cm.Items.Add("从列表中移除", null, delegate { RemoveSelected(); });
            _list.ContextMenuStrip = cm;
            right.Controls.Add(_list);
            _list.BringToFront();

            ReloadRecents();
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(
                wa.Left + Math.Max(0, (wa.Width - Width) / 2),
                wa.Top + Math.Max(0, (wa.Height - Height) / 2));
        }

        private static string VersionText()
        {
            try
            {
                string v = Application.ProductVersion;
                if (!string.IsNullOrEmpty(v))
                {
                    v = v.Split('+')[0];
                    // A binary built without version info reports 0.0.0.0; hide it.
                    if (v == "0.0.0.0" || v == "0.0") return "";
                    string[] parts = v.Split('.');
                    return parts.Length > 3 ? string.Join(".", parts, 0, 3) : v;
                }
            }
            catch { }
            return "";
        }

        private Button MakeTile(string text, EventHandler onClick)
        {
            Button b = new Button();
            b.Text = text;
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(52, 100, 170);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(66, 120, 195);
            b.BackColor = Color.FromArgb(46, 92, 158);
            b.ForeColor = Color.White;
            b.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            int s = (int)Math.Round(_scale);
            b.Size = new Size((int)Math.Round(180 * _scale), (int)Math.Round(42 * _scale));
            b.Click += onClick;
            return b;
        }

        private void ReloadRecents()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (string p in _settings.RecentProjects)
            {
                if (!string.IsNullOrEmpty(p)) _list.Items.Add(p);
            }
            _list.EndUpdate();
        }

        private void OnDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            string path = (string)_list.Items[e.Index];
            Graphics g = e.Graphics;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            ThemeColors t = ThemeManager.Colors;
            using (SolidBrush bg = new SolidBrush(sel ? t.CompletionSelBg : t.EditorBg))
                g.FillRectangle(bg, e.Bounds);
            string name = Path.GetFileNameWithoutExtension(path);
            string dir = Path.GetDirectoryName(path) ?? "";
            int pad = (int)Math.Round(8 * _scale);
            using (SolidBrush fg = new SolidBrush(sel ? t.CompletionSelText : t.EditorFg))
                g.DrawString(name, new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold), fg,
                    e.Bounds.X + pad, e.Bounds.Y + pad / 2);
            // Directory line: keep readable on the bright selection background.
            Color dirColor = sel ? Color.FromArgb(224, 234, 248) : t.CompletionHint;
            using (SolidBrush dim = new SolidBrush(dirColor))
                g.DrawString(dir, new Font("Microsoft YaHei UI", 8f), dim,
                    e.Bounds.X + pad, e.Bounds.Y + e.Bounds.Height - (int)Math.Round(18 * _scale));
        }

        private void OpenSelected()
        {
            if (_list.SelectedIndex < 0) return;
            string path = (string)_list.Items[_list.SelectedIndex];
            if (!File.Exists(path))
            {
                MessageBox.Show(this, "项目文件不存在，已从列表中移除：\n" + path, "QFrame",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                RemoveAt(_list.SelectedIndex);
                return;
            }
            SelectedProjectPath = path;
            Raise(StartChoice.RecentProject);
        }

        private void RemoveSelected()
        {
            if (_list.SelectedIndex >= 0) RemoveAt(_list.SelectedIndex);
        }

        private void RemoveAt(int index)
        {
            if (index < 0 || index >= _settings.RecentProjects.Count)
            {
                // List may contain filtered entries; map by value instead.
                if (index < 0 || index >= _list.Items.Count) return;
                _settings.RecentProjects.Remove((string)_list.Items[index]);
            }
            else
            {
                _settings.RecentProjects.RemoveAt(index);
            }
            try { _settings.Save(); } catch { }
            ReloadRecents();
            if (_list.Items.Count > 0) _list.SelectedIndex = Math.Max(0, Math.Min(index, _list.Items.Count - 1));
        }
    }
}
