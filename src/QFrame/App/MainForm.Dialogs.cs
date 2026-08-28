using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;
using QFrame.Compiler;
using QFrame.Debugger;
using QFrame.Editor;
using QFrame.IntelliSense;
using QFrame.Project;
using QFrame.UI;

namespace QFrame
{
    public sealed partial class MainForm : Form
    {
        private void ShowFind(bool replaceMode)
        {
            TextEditor e = ActiveEditor;
            if (e == null) return;
            string initial = "";
            if (e.HasSelection) initial = e.Core.GetSelectedTextNormalized();
            using (FindReplaceDialog dlg = new FindReplaceDialog(replaceMode, initial,
                delegate(string find, string rep, bool cs, bool all)
                {
                    TextEditor ed = ActiveEditor;
                    if (ed == null) return;
                    if (find.Length == 0) return;
                    if (all)
                    {
                        int n = ed.ReplaceAll(find, rep, cs);
                        _statusMsg.Text = "已替换 " + n + " 处";
                    }
                    else if (replaceMode)
                    {
                        int n = ed.ReplaceNext(find, rep, cs);
                        if (n < 0) _statusMsg.Text = "未找到 \"" + find + "\"";
                    }
                    else
                    {
                        int n = ed.FindNext(find, cs);
                        if (n < 0) _statusMsg.Text = "未找到 \"" + find + "\"";
                    }
                }))
            {
                dlg.ShowDialog(this);
            }
        }

        private void ShowSettings()
        {
            int oldDpi = _settings.DpiMode;
            using (SettingsDialog dlg = new SettingsDialog(_settings))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                SaveSettings();
                for (int i = 0; i < _docs.Count; i++)
                    _docs[i].Editor.SetFontFromSettings(_settings.FontName, _settings.FontSize);
                if (_settings.DpiMode != oldDpi)
                    ShowMessage("高DPI支持设置将在下次启动 QFrame 时生效。");
            }
        }

        private void ToggleBottomPage(TabPage page, bool visible)
        {
            if (visible)
            {
                if (!_bottomTabs.TabPages.Contains(page))
                {
                    _bottomTabs.TabPages.Add(page);
                    _bottomTabs.SelectedTab = page;
                }
            }
            else
            {
                _bottomTabs.TabPages.Remove(page);
            }
            UpdateDebugUI();
        }

        private void RefreshRecentMenu()
        {
            if (_miRecent == null) return;
            _miRecent.DropDownItems.Clear();
            if (_settings.RecentProjects.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem("(无)");
                none.Enabled = false;
                _miRecent.DropDownItems.Add(none);
                return;
            }
            for (int i = 0; i < _settings.RecentProjects.Count; i++)
            {
                string path = _settings.RecentProjects[i];
                ToolStripMenuItem item = new ToolStripMenuItem(path);
                item.Click += delegate
                {
                    if (File.Exists(path)) LoadProject(path);
                    else ShowMessage("项目文件不存在: " + path);
                };
                _miRecent.DropDownItems.Add(item);
            }
        }

        private void SaveSettings()
        {
            _settings.Save();
        }

        private void ShowMessage(string text)
        {
            MessageBox.Show(this, text, "QFrame", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}