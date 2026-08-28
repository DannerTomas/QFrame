using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using QFrame.Editor;

namespace QFrame.UI
{
    public enum ThemeMode
    {
        Light,
        Dark,
        FollowSystem
    }

    public sealed class ThemeColors
    {
        public Color WindowBg;
        public Color WindowText;
        public Color PanelBg;
        public Color PanelText;
        public Color ControlBg;
        public Color ControlText;
        public Color Border;
        public Color SelectionBg;
        public Color SelectionText;
        public Color InputBg;
        public Color InputText;
        public Color TabActiveBg;
        public Color TabActiveText;
        public Color TabInactiveBg;
        public Color TabInactiveText;
        public Color MenuBg;
        public Color MenuText;
        public Color DisabledText;
        public Color LinkText;

        public Color EditorBg;
        public Color EditorFg;
        public Color EditorSelectionBg;
        public Color EditorCaret;
        public Color EditorCurrentLine;
        public Color GutterBg;
        public Color GutterFg;
        public Color KeywordColor;
        public Color CommentColor;
        public Color StringColor;
        public Color NumberColor;
        public Color TypeColor;
        public Color OperatorColor;
        public Color PreprocessorColor;
        public Color BreakpointColor;
        public Color DebugLineBg;
        public Color ErrorText;
        public Color WarningText;
        public Color DebugText;

        public Color CompletionBg;
        public Color CompletionFg;
        public Color CompletionSelBg;
        public Color CompletionSelText;
        public Color CompletionHint;
    }

    public static class ThemeManager
    {
        private static ThemeMode _mode = ThemeMode.FollowSystem;
        private static ThemeColors _colors = CreatePalette(true);

        public static event EventHandler Changed;

        public static ThemeMode Mode
        {
            get { return _mode; }
            set
            {
                if (_mode == value) return;
                _mode = value;
                ApplyMode();
            }
        }

        public static ThemeColors Colors
        {
            get { return _colors; }
        }

        public static bool IsDark
        {
            get { return _colors.EditorBg.R < 100 && _colors.EditorBg.G < 100 && _colors.EditorBg.B < 100; }
        }

        public static void ApplyMode()
        {
            bool dark;
            switch (_mode)
            {
                case ThemeMode.Dark: dark = true; break;
                case ThemeMode.Light: dark = false; break;
                default: dark = !SystemUsesLightTheme(); break;
            }
            _colors = CreatePalette(dark);
            if (Changed != null) Changed(null, EventArgs.Empty);
        }

        public static bool SystemUsesLightTheme()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("AppsUseLightTheme");
                        if (v is int) return (int)v != 0;
                    }
                }
            }
            catch
            {
            }
            return true;
        }

        public static void Apply(Control root)
        {
            ApplyToControl(root);
            ApplyChildren(root);
        }

        private static void ApplyChildren(Control root)
        {
            foreach (Control c in root.Controls)
            {
                if (c is QueenPanel) continue;
                ApplyToControl(c);
                ApplyChildren(c);
            }
        }

        private static void ApplyToControl(Control c)
        {
            ThemeColors t = _colors;
            if (c is TextEditor) return;
            if (c is QueenPanel)
            {
                ((QueenPanel)c).ApplyQueenTheme();
                return;
            }
            if (c is DialogBase)
            {
                c.BackColor = t.ControlBg;
                c.ForeColor = t.ControlText;
                return;
            }
            if (c is TextBox)
            {
                c.BackColor = t.InputBg;
                c.ForeColor = t.InputText;
            }
            else if (c is TreeView)
            {
                TreeView tv = (TreeView)c;
                tv.BackColor = t.PanelBg;
                tv.ForeColor = t.PanelText;
                tv.LineColor = t.Border;
            }
            else if (c is ListView)
            {
                ListView lv = (ListView)c;
                lv.BackColor = t.PanelBg;
                lv.ForeColor = t.PanelText;
            }
            else if (c is ListBox)
            {
                ListBox lb = (ListBox)c;
                lb.BackColor = t.InputBg;
                lb.ForeColor = t.InputText;
            }
            else if (c is RichTextBox)
            {
                c.BackColor = t.InputBg;
                c.ForeColor = t.InputText;
            }
            else if (c is ComboBox)
            {
                ComboBox cb = (ComboBox)c;
                cb.BackColor = t.InputBg;
                cb.ForeColor = t.InputText;
                cb.FlatStyle = FlatStyle.Flat;
            }
            else if (c is CheckBox)
            {
                CheckBox chk = (CheckBox)c;
                chk.BackColor = t.ControlBg;
                chk.ForeColor = t.ControlText;
            }
            else if (c is RadioButton)
            {
                RadioButton rb = (RadioButton)c;
                rb.BackColor = t.ControlBg;
                rb.ForeColor = t.ControlText;
            }
            else if (c is Button)
            {
                Button b = (Button)c;
                b.BackColor = t.ControlBg;
                b.ForeColor = t.ControlText;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = t.Border;
            }
            else if (c is TabControl)
            {
                TabControl tc = (TabControl)c;
                tc.BackColor = t.WindowBg;
            }
            else if (c is TabPage)
            {
                TabPage tp = (TabPage)c;
                tp.BackColor = t.WindowBg;
                tp.ForeColor = t.WindowText;
            }
            else if (c is GroupBox)
            {
                GroupBox gb = (GroupBox)c;
                gb.BackColor = t.ControlBg;
                gb.ForeColor = t.ControlText;
            }
            else if (c is Label)
            {
                c.BackColor = t.ControlBg;
                c.ForeColor = t.ControlText;
            }
            else if (c is Panel || c is SplitContainer || c is UserControl)
            {
                c.BackColor = t.WindowBg;
                c.ForeColor = t.WindowText;
            }
            else if (c is StatusStrip)
            {
                StatusStrip ss = (StatusStrip)c;
                ss.BackColor = t.ControlBg;
                ss.ForeColor = t.ControlText;
            }
            else if (c is MenuStrip || c is ToolStrip)
            {
                ToolStrip ts = (ToolStrip)c;
                ts.BackColor = t.MenuBg;
                ts.ForeColor = t.MenuText;
                foreach (ToolStripItem item in ts.Items)
                    ApplyToolStripItem(item, t);
            }
            else
            {
                c.BackColor = t.WindowBg;
                c.ForeColor = t.WindowText;
            }
        }

        private static void ApplyToolStripItem(ToolStripItem item, ThemeColors t)
        {
            item.BackColor = t.MenuBg;
            item.ForeColor = t.MenuText;
            if (item is ToolStripDropDownItem)
            {
                foreach (ToolStripItem sub in ((ToolStripDropDownItem)item).DropDownItems)
                    ApplyToolStripItem(sub, t);
            }
        }

        private static ThemeColors CreatePalette(bool dark)
        {
            ThemeColors t = new ThemeColors();
            if (dark)
            {
                Color window = Color.FromArgb(32, 32, 34);
                Color panel = Color.FromArgb(40, 40, 43);
                Color control = Color.FromArgb(52, 52, 56);
                Color text = Color.FromArgb(230, 230, 232);
                Color border = Color.FromArgb(80, 80, 84);

                t.WindowBg = window;
                t.WindowText = text;
                t.PanelBg = panel;
                t.PanelText = text;
                t.ControlBg = control;
                t.ControlText = text;
                t.Border = border;
                t.SelectionBg = Color.FromArgb(70, 90, 130);
                t.SelectionText = Color.White;
                t.InputBg = Color.FromArgb(28, 28, 30);
                t.InputText = text;
                t.TabActiveBg = Color.FromArgb(45, 45, 48);
                t.TabActiveText = Color.White;
                t.TabInactiveBg = panel;
                t.TabInactiveText = Color.FromArgb(160, 160, 165);
                t.MenuBg = control;
                t.MenuText = text;
                t.DisabledText = Color.FromArgb(110, 110, 115);
                t.LinkText = Color.FromArgb(100, 160, 255);

                t.EditorBg = Color.FromArgb(30, 30, 32);
                t.EditorFg = Color.FromArgb(220, 220, 222);
                t.EditorSelectionBg = Color.FromArgb(60, 80, 120);
                t.EditorCaret = Color.White;
                t.EditorCurrentLine = Color.FromArgb(40, 40, 44);
                t.GutterBg = Color.FromArgb(35, 35, 38);
                t.GutterFg = Color.FromArgb(130, 130, 135);
                t.KeywordColor = Color.FromArgb(86, 156, 214);
                t.CommentColor = Color.FromArgb(106, 153, 85);
                t.StringColor = Color.FromArgb(206, 145, 120);
                t.NumberColor = Color.FromArgb(181, 206, 168);
                t.TypeColor = Color.FromArgb(78, 201, 176);
                t.OperatorColor = Color.FromArgb(180, 180, 185);
                t.PreprocessorColor = Color.FromArgb(150, 150, 155);
                t.BreakpointColor = Color.FromArgb(230, 90, 90);
                t.DebugLineBg = Color.FromArgb(90, 78, 30);
                t.ErrorText = Color.FromArgb(255, 120, 120);
                t.WarningText = Color.FromArgb(240, 190, 90);
                t.DebugText = Color.FromArgb(120, 200, 130);

                t.CompletionBg = Color.FromArgb(42, 42, 46);
                t.CompletionFg = text;
                t.CompletionSelBg = Color.FromArgb(70, 90, 130);
                t.CompletionSelText = Color.White;
                t.CompletionHint = Color.FromArgb(150, 150, 155);
            }
            else
            {
                Color window = Color.FromArgb(240, 240, 242);
                Color panel = Color.FromArgb(248, 248, 250);
                Color control = Color.FromArgb(252, 252, 254);
                Color text = Color.FromArgb(30, 30, 32);

                t.WindowBg = window;
                t.WindowText = text;
                t.PanelBg = panel;
                t.PanelText = text;
                t.ControlBg = control;
                t.ControlText = text;
                t.Border = Color.FromArgb(190, 190, 196);
                t.SelectionBg = Color.FromArgb(0, 120, 215);
                t.SelectionText = Color.White;
                t.InputBg = Color.White;
                t.InputText = text;
                t.TabActiveBg = Color.White;
                t.TabActiveText = Color.FromArgb(0, 90, 160);
                t.TabInactiveBg = Color.FromArgb(226, 226, 230);
                t.TabInactiveText = Color.FromArgb(90, 90, 95);
                t.MenuBg = Color.FromArgb(250, 250, 252);
                t.MenuText = text;
                t.DisabledText = Color.FromArgb(160, 160, 165);
                t.LinkText = Color.FromArgb(0, 90, 190);

                t.EditorBg = Color.White;
                t.EditorFg = Color.FromArgb(30, 30, 32);
                t.EditorSelectionBg = Color.FromArgb(170, 205, 250);
                t.EditorCaret = Color.Black;
                t.EditorCurrentLine = Color.FromArgb(238, 242, 248);
                t.GutterBg = Color.FromArgb(243, 243, 245);
                t.GutterFg = Color.FromArgb(140, 140, 146);
                t.KeywordColor = Color.FromArgb(0, 0, 180);
                t.CommentColor = Color.FromArgb(0, 128, 0);
                t.StringColor = Color.FromArgb(163, 21, 21);
                t.NumberColor = Color.FromArgb(0, 0, 200);
                t.TypeColor = Color.FromArgb(43, 145, 175);
                t.OperatorColor = Color.FromArgb(80, 80, 85);
                t.PreprocessorColor = Color.FromArgb(128, 128, 130);
                t.BreakpointColor = Color.FromArgb(200, 40, 40);
                t.DebugLineBg = Color.FromArgb(255, 245, 180);
                t.ErrorText = Color.FromArgb(200, 20, 20);
                t.WarningText = Color.FromArgb(160, 110, 0);
                t.DebugText = Color.FromArgb(0, 128, 60);

                t.CompletionBg = Color.White;
                t.CompletionFg = text;
                t.CompletionSelBg = Color.FromArgb(0, 120, 215);
                t.CompletionSelText = Color.White;
                t.CompletionHint = Color.FromArgb(110, 110, 116);
            }
            return t;
        }
    }
}
