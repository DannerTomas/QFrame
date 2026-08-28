using System;
using System.Drawing;
using System.Windows.Forms;
using QFrame.UI;

namespace QFrame.Tests
{
    internal static class DpiTests
    {
        public static void Run()
        {
            ThemeMode original = ThemeManager.Mode;
            try
            {
                ThemeManager.Mode = ThemeMode.Dark;
                TestFindDialog();
                TestNewProjectDialog();
                TestSettingsDialog();
                TestProjectPropertiesDialog();
                TestAboutDialog();
                TestCompletionPopupLayout();
            }
            finally
            {
                ThemeManager.Mode = original;
            }
        }

        private static double Scale()
        {
            using (Form probe = new Form())
            {
                probe.CreateControl();
                using (Graphics g = probe.CreateGraphics())
                    return Math.Max(0.5, g.DpiY / 96.0);
            }
        }

        private static void ShowDialog(Form dlg)
        {
            dlg.StartPosition = FormStartPosition.Manual;
            dlg.Location = new Point(0, 0);
            dlg.Show();
            for (int i = 0; i < 4; i++)
                Application.DoEvents();
        }

        private static void TestFindDialog()
        {
            double s = Scale();
            using (FindReplaceDialog dlg = new FindReplaceDialog(false, "", null))
            {
                ShowDialog(dlg);
                double expW = Math.Round(420 * s);
                Program.Check(Math.Abs(dlg.ClientSize.Width - expW) <= 8,
                    "dpi: find dialog width scaled " + dlg.ClientSize.Width + " ~ " + expW);
                double expFont = 9.0;
                Program.Check(Math.Abs(dlg.Font.Size - expFont) <= 0.5,
                    "dpi: find dialog font stays pt-based " + dlg.Font.Size.ToString("0.00") + " ~ " + expFont.ToString("0.00"));
                Label l1 = FirstControl<Label>(dlg);
                if (l1 != null)
                {
                    double expLh = Math.Round(22 * s);
                    Program.Check(Math.Abs(l1.Height - expLh) <= 6,
                        "dpi: find label height scaled " + l1.Height + " ~ " + expLh);
                }
                else
                {
                    Program.Check(false, "dpi: find label found");
                }
                TextBox tb = FirstControl<TextBox>(dlg);
                if (tb != null)
                {
                    double expY = Math.Round(24 * s);
                    Program.Check(Math.Abs(tb.Top - expY) <= 8,
                        "dpi: find textbox position scaled " + tb.Top + " ~ " + expY);
                    Program.Check(tb.Height >= tb.Font.Height + 4,
                        "dpi: find textbox fits its font " + tb.Height + " >= " + (tb.Font.Height + 4));
                }
                else
                {
                    Program.Check(false, "dpi: find textbox found");
                }
                Program.Check(AllInside(dlg), "dpi: find dialog all controls inside window");
                dlg.Close();
            }
        }

        private static void TestNewProjectDialog()
        {
            double s = Scale();
            using (NewProjectDialog dlg = new NewProjectDialog())
            {
                ShowDialog(dlg);
                double expW = Math.Round(544 * s);
                Program.Check(Math.Abs(dlg.ClientSize.Width - expW) <= 8,
                    "dpi: newproject width scaled " + dlg.ClientSize.Width + " ~ " + expW);
                TextBox tb = FirstControl<TextBox>(dlg);
                if (tb != null)
                {
                    double expY = Math.Round(22 * s);
                    Program.Check(Math.Abs(tb.Top - expY) <= 8,
                        "dpi: newproject textbox position scaled " + tb.Top + " ~ " + expY);
                }
                else
                {
                    Program.Check(false, "dpi: newproject textbox found");
                }
                Program.Check(AllInside(dlg), "dpi: newproject dialog all controls inside window");
                dlg.Close();
            }
        }

        private static void TestSettingsDialog()
        {
            double s = Scale();
            using (SettingsDialog dlg = new SettingsDialog(new AppSettings()))
            {
                ShowDialog(dlg);
                double expW = Math.Round(480 * s);
                double expH = Math.Round(400 * s);
                Program.Check(Math.Abs(dlg.ClientSize.Width - expW) <= 8 &&
                    Math.Abs(dlg.ClientSize.Height - expH) <= 8,
                    "dpi: settings size scaled " + dlg.ClientSize.Width + "x" + dlg.ClientSize.Height +
                    " ~ " + expW + "x" + expH);
                ComboBox cb = FirstControl<ComboBox>(dlg);
                if (cb != null)
                {
                    double expY = Math.Round(24 * s);
                    Program.Check(Math.Abs(cb.Top - expY) <= 8,
                        "dpi: settings combobox position scaled " + cb.Top + " ~ " + expY);
                }
                Program.Check(AllInside(dlg), "dpi: settings dialog all controls inside window");
                dlg.Close();
            }
        }

        private static void TestProjectPropertiesDialog()
        {
            double s = Scale();
            QFrame.Project.QProject p = new QFrame.Project.QProject();
            p.Name = "P";
            p.AssemblyName = "P";
            p.RootNamespace = "P";
            using (ProjectPropertiesDialog dlg = new ProjectPropertiesDialog(p))
            {
                ShowDialog(dlg);
                double expW = Math.Round(520 * s);
                Program.Check(Math.Abs(dlg.ClientSize.Width - expW) <= 8,
                    "dpi: props width scaled " + dlg.ClientSize.Width + " ~ " + expW);
                Program.Check(AllInside(dlg), "dpi: props dialog all controls inside window");
                dlg.Close();
            }
        }

        private static void TestAboutDialog()
        {
            double s = Scale();
            using (AboutDialog dlg = new AboutDialog())
            {
                ShowDialog(dlg);
                double expW = Math.Round(400 * s);
                Program.Check(Math.Abs(dlg.ClientSize.Width - expW) <= 8,
                    "dpi: about width scaled " + dlg.ClientSize.Width + " ~ " + expW);
                Program.Check(AllInside(dlg), "dpi: about dialog all controls inside window");
                dlg.Close();
            }
        }

        private static void TestCompletionPopupLayout()
        {
            double s = Scale();
            using (CompletionPopup popup = new CompletionPopup())
            {
                popup.Location = new Point(0, 0);
                System.Collections.Generic.List<QFrame.IntelliSense.CompletionItem> items =
                    new System.Collections.Generic.List<QFrame.IntelliSense.CompletionItem>();
                items.Add(new QFrame.IntelliSense.CompletionItem { Display = "Console", Kind = "类型", Tooltip = "System" });
                items.Add(new QFrame.IntelliSense.CompletionItem { Display = "WriteLine", Kind = "方法", Tooltip = "输出一行" });
                popup.ShowItems(new Point(100, 100), 100, items);
                for (int i = 0; i < 4; i++)
                    Application.DoEvents();
                double expItem = Math.Round(20 * s);
                double expHint = Math.Round(22 * s);
                Program.Check(Math.Abs(popup.ClientSize.Height - Math.Round(2 * expItem + expHint + 2)) <= 8,
                    "dpi: popup height scaled " + popup.ClientSize.Height);
                foreach (Control c in popup.Controls)
                {
                    ListBox lb = c as ListBox;
                    if (lb != null)
                    {
                        Program.Check(Math.Abs(lb.ItemHeight - expItem) <= 4,
                            "dpi: popup item height scaled " + lb.ItemHeight + " ~ " + expItem);
                    }
                }
                popup.Hide();
            }
        }

        private static bool AllInside(Form f)
        {
            int cw = f.ClientSize.Width;
            int ch = f.ClientSize.Height;
            foreach (Control c in f.Controls)
            {
                if (c.Right > cw + 1 || c.Bottom > ch + 1 || c.Left < -1 || c.Top < -1)
                    return false;
            }
            return true;
        }

        private static T FirstControl<T>(Control parent) where T : Control
        {
            foreach (Control c in parent.Controls)
            {
                if (c is T) return (T)c;
            }
            return null;
        }
    }
}