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
        private Point _lastTabMouse = new Point(-1000, -1000);

        private TextEditor ActiveEditor
        {
            get
            {
                OpenDoc doc = ActiveDoc;
                return doc == null ? null : doc.Editor;
            }
        }

        private OpenDoc ActiveDoc
        {
            get
            {
                if (_docTabs.SelectedTab == null) return null;
                for (int i = 0; i < _docs.Count; i++)
                {
                    if (_docs[i].Page == _docTabs.SelectedTab) return _docs[i];
                }
                return null;
            }
        }

        private void ActiveEditorDo(Action<TextEditor> action)
        {
            TextEditor e = ActiveEditor;
            if (e != null) action(e);
        }

        private void OnDocTabChanged(object sender, EventArgs e)
        {
            _completionPopup.HidePopup();
            UpdateStatusCaret();
            UpdateDebugUI();
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            ThemeManager.Apply(this);
            _completionPopup.ApplyTheme();
            if (_queen != null) _queen.ApplyQueenTheme();
            if (_explorer != null && _explorerIcons != null)
                _explorer.ImageList = BuildExplorerIcons();
            if (_toolbarIcons != null)
            {
                BuildToolbarIcons();
                _toolbar.Invalidate();
            }
            for (int i = 0; i < _docs.Count; i++)
                _docs[i].Editor.Invalidate();
        }

        private OpenDoc FindDoc(string fullPath)
        {
            if (fullPath == null) return null;
            string full = System.IO.Path.GetFullPath(fullPath);
            for (int i = 0; i < _docs.Count; i++)
            {
                if (string.Equals(_docs[i].FileName, full, StringComparison.OrdinalIgnoreCase))
                    return _docs[i];
            }
            return null;
        }

        private OpenDoc OpenDocument(string fullPath)
        {
            if (fullPath == null || fullPath.Length == 0) return null;
            OpenDoc existing = FindDoc(fullPath);
            if (existing != null)
            {
                _docTabs.SelectedTab = existing.Page;
                return existing;
            }
            if (!File.Exists(fullPath)) return null;
            TextEditor editor = CreateEditor();
            editor.Text = File.ReadAllText(fullPath, Encoding.UTF8);
            editor.FileName = System.IO.Path.GetFullPath(fullPath);
            TabPage page = new TabPage(System.IO.Path.GetFileName(fullPath));
            editor.Dock = DockStyle.Fill;
            page.Controls.Add(editor);
            _docTabs.TabPages.Add(page);
            OpenDoc doc = new OpenDoc();
            doc.FileName = System.IO.Path.GetFullPath(fullPath);
            doc.Editor = editor;
            doc.Page = page;
            _docs.Add(doc);
            _docTabs.SelectedTab = page;
            UpdateDebugUI();
            AnalyzeEditor(editor, doc.FileName);
            return doc;
        }

        private TextEditor CreateEditor()
        {
            TextEditor e = new TextEditor();
            e.TabSize = _settings.TabSize;
            e.AutoIndent = _settings.AutoIndent;
            e.ShowLineNumbers = _settings.ShowLineNumbers;
            e.SetFontFromSettings(_settings.FontName, _settings.FontSize);
            e.SetTypeNames(_projectTypeNames);
            e.BeforeKeyDown += OnEditorBeforeKeyDown;
            e.StatusChanged += OnEditorStatusChanged;
            e.ContentChanged += OnEditorContentChanged;
            e.RequestFind += delegate { ShowFind(false); };
            e.EditingBlocked += delegate { ShowMessage("调试进行中，无法编辑源代码。请先停止调试。"); };
            e.LostFocus += delegate { _completionPopup.HidePopup(); };
            return e;
        }

        private void OnEditorStatusChanged(object sender, EventArgs e)
        {
            TextEditor ste = (TextEditor)sender;
            UpdateStatusCaret();
            UpdateTabTitle(ste);
            if (_debugging || _settings == null || !_settings.AutoComplete) return;
            if (_completionPopup.IsOpen) return;
            if (ste.FileName == null || !System.IO.Path.GetExtension(ste.FileName)
                .Equals(".cs", StringComparison.OrdinalIgnoreCase)) return;
            if (ShouldAutoComplete(ste))
            {
                _completionTimer.Stop();
                _completionTimer.Start();
            }
        }

        private void OnEditorContentChanged(object sender, EventArgs e)
        {
            TextEditor ed = (TextEditor)sender;
            _projectIndexDirty = true;
            ScheduleRoslynAnalysis(ed, ed.FileName);
            if (_completionPopup.IsOpen)
            {
                ShowCompletion(false);
                return;
            }
            _completionTimer.Stop();
            _completionTimer.Start();
        }

        private void UpdateTabTitle(TextEditor editor)
        {
            for (int i = 0; i < _docs.Count; i++)
            {
                if (_docs[i].Editor != editor) continue;
                string title = System.IO.Path.GetFileName(_docs[i].FileName);
                if (editor.IsModified) title += " *";
                if (_docs[i].Page.Text != title) _docs[i].Page.Text = title;
                return;
            }
        }

        private void UpdateStatusCaret()
        {
            TextEditor e = ActiveEditor;
            if (e == null)
            {
                _statusCaret.Text = "";
                return;
            }
            _statusCaret.Text = "行 " + (e.CaretLine + 1) + ", 列 " + (e.CaretCol + 1);
        }

        private void OnEditorBeforeKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F9 && !e.Control && !e.Alt && !e.Shift)
            {
                ToggleBreakpointAtCaret();
                e.Handled = true;
                return;
            }
            if (e.Control && e.KeyCode == Keys.Space)
            {
                ShowCompletion(true);
                e.Handled = true;
                return;
            }
            if (_completionPopup.IsOpen && !e.Control && !e.Alt)
            {
                if (_completionPopup.HandleKeyDown(e))
                {
                    e.Handled = true;
                }
            }
        }

        private bool ConfirmSaveAll()
        {
            List<OpenDoc> dirty = new List<OpenDoc>();
            for (int i = 0; i < _docs.Count; i++)
            {
                if (_docs[i].Editor != null && _docs[i].Editor.IsModified)
                    dirty.Add(_docs[i]);
            }
            if (dirty.Count == 0) return true;

            List<string> paths = new List<string>();
            for (int i = 0; i < dirty.Count; i++) paths.Add(dirty[i].FileName);

            using (UnsavedFilesDialog dlg = new UnsavedFilesDialog(paths))
            {
                dlg.ShowDialog(this);
                if (dlg.Choice == UnsavedChoice.Cancel) return false;
                if (dlg.Choice == UnsavedChoice.Save)
                {
                    for (int i = 0; i < dirty.Count; i++) SaveDoc(dirty[i]);
                }
                // Discard: leave modifications unsaved; closing disposes them.
                return true;
            }
        }

        private void SaveAllDocuments()
        {
            for (int i = 0; i < _docs.Count; i++)
                SaveDoc(_docs[i]);
        }

        private void SaveActive()
        {
            OpenDoc doc = ActiveDoc;
            if (doc != null) SaveDoc(doc);
        }

        private void SaveDoc(OpenDoc doc)
        {
            if (doc == null) return;
            try
            {
                File.WriteAllText(doc.FileName, doc.Editor.Text, Encoding.UTF8);
                doc.Editor.MarkSaved();
                UpdateTabTitle(doc.Editor);
                _statusMsg.Text = "已保存 " + System.IO.Path.GetFileName(doc.FileName);
            }
            catch (Exception ex)
            {
                ShowMessage("保存失败: " + ex.Message);
            }
        }

        private void CloseAllDocuments()
        {
            while (_docs.Count > 0)
            {
                OpenDoc doc = _docs[_docs.Count - 1];
                _docs.RemoveAt(_docs.Count - 1);
                _docTabs.TabPages.Remove(doc.Page);
                doc.Editor.Dispose();
            }
        }

        private void CloseDocFile(string fullPath)
        {
            OpenDoc doc = FindDoc(fullPath);
            if (doc == null) return;
            _docs.Remove(doc);
            _docTabs.TabPages.Remove(doc.Page);
            lock (_diagLock) { _liveDiags.Remove(fullPath); }
            RefreshErrorList();
            doc.Editor.Dispose();
        }

        private void OnDocTabDrawItem(object sender, DrawItemEventArgs e)
        {
            TabControl tc = (TabControl)sender;
            TabPage page = tc.TabPages[e.Index];
            Rectangle r = tc.GetTabRect(e.Index);
            ThemeColors t = ThemeManager.Colors;
            bool selected = e.Index == tc.SelectedIndex;
            using (Brush bg = new SolidBrush(selected ? t.TabActiveBg : t.TabInactiveBg))
                e.Graphics.FillRectangle(bg, r);
            Rectangle textRect = new Rectangle(r.X + 4, r.Y + 3, Math.Max(4, r.Width - 24), r.Height - 6);
            TextRenderer.DrawText(e.Graphics, page.Text, Font, textRect,
                selected ? t.TabActiveText : t.TabInactiveText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Rectangle close = new Rectangle(r.Right - 18, r.Y + (r.Height - 14) / 2, 14, 14);
            if (close.Contains(_lastTabMouse))
            {
                using (Brush hb = new SolidBrush(t.SelectionBg))
                    e.Graphics.FillRectangle(hb, close);
            }
            using (Pen pen = new Pen(selected ? t.TabActiveText : t.TabInactiveText, 1.4f))
            {
                e.Graphics.DrawLine(pen, close.Left + 3, close.Top + 3, close.Right - 3, close.Bottom - 3);
                e.Graphics.DrawLine(pen, close.Left + 3, close.Bottom - 3, close.Right - 3, close.Top + 3);
            }
        }

        private void OnDocTabsMouseDown(object sender, MouseEventArgs e)
        {
            TabControl tc = (TabControl)sender;
            _lastTabMouse = e.Location;
            for (int i = 0; i < tc.TabPages.Count; i++)
            {
                Rectangle r = tc.GetTabRect(i);
                Rectangle close = new Rectangle(r.Right - 18, r.Y + (r.Height - 14) / 2, 14, 14);
                if (close.Contains(e.Location))
                {
                    CloseTab(i);
                    return;
                }
            }
            tc.Invalidate();
        }

        private void OnDocTabsMouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            TabControl tc = (TabControl)sender;
            for (int i = 0; i < tc.TabPages.Count; i++)
            {
                Rectangle r = tc.GetTabRect(i);
                Rectangle close = new Rectangle(r.Right - 18, r.Y + (r.Height - 14) / 2, 14, 14);
                if (close.Contains(e.Location)) return;
                if (r.Contains(e.Location))
                {
                    CloseTab(i);
                    return;
                }
            }
        }

        private void OnDocTabsMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            TabControl tc = (TabControl)sender;
            int index = -1;
            for (int i = 0; i < tc.TabPages.Count; i++)
            {
                if (tc.GetTabRect(i).Contains(e.Location)) { index = i; break; }
            }
            if (index < 0) return;
            ContextMenuStrip cm = new ContextMenuStrip();
            AddMenu(cm, "关闭", delegate { CloseTab(index); });
            AddMenu(cm, "关闭其他", delegate { CloseOtherTabs(index); });
            AddMenu(cm, "关闭全部", delegate { CloseAllTabs(); });
            cm.Items.Add(new ToolStripSeparator());
            OpenDoc doc = DocAtTab(index);
            if (doc != null)
            {
                AddMenu(cm, "保存", delegate { SaveDoc(doc); });
            }
            cm.Show(tc, e.Location);
        }

        private OpenDoc DocAtTab(int index)
        {
            if (index < 0 || index >= _docTabs.TabPages.Count) return null;
            TabPage page = _docTabs.TabPages[index];
            for (int i = 0; i < _docs.Count; i++)
            {
                if (_docs[i].Page == page) return _docs[i];
            }
            return null;
        }

        private void CloseTab(int index)
        {
            OpenDoc doc = DocAtTab(index);
            if (doc == null) return;
            if (doc.Editor.IsModified)
            {
                DialogResult r = MessageBox.Show(this,
                    "保存对 \"" + System.IO.Path.GetFileName(doc.FileName) + "\" 的更改?",
                    "QFrame", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.Yes) SaveDoc(doc);
            }
            _docs.Remove(doc);
            _docTabs.TabPages.Remove(doc.Page);
            doc.Editor.Dispose();
            UpdateDebugUI();
        }

        private void CloseOtherTabs(int keepIndex)
        {
            List<OpenDoc> keep = new List<OpenDoc>();
            for (int i = 0; i < _docs.Count; i++)
            {
                if (_docTabs.TabPages.IndexOf(_docs[i].Page) == keepIndex) keep.Add(_docs[i]);
            }
            for (int i = _docs.Count - 1; i >= 0; i--)
            {
                if (_docs[i].Editor.IsModified && !keep.Contains(_docs[i]))
                {
                    DialogResult r = MessageBox.Show(this,
                        "保存对 \"" + System.IO.Path.GetFileName(_docs[i].FileName) + "\" 的更改?",
                        "QFrame", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (r == DialogResult.Cancel) return;
                    if (r == DialogResult.Yes) SaveDoc(_docs[i]);
                }
            }
            for (int i = _docs.Count - 1; i >= 0; i--)
            {
                if (keep.Contains(_docs[i])) continue;
                _docTabs.TabPages.Remove(_docs[i].Page);
                _docs[i].Editor.Dispose();
                _docs.RemoveAt(i);
            }
            UpdateDebugUI();
        }

        private void CloseAllTabs()
        {
            for (int i = 0; i < _docs.Count; i++)
            {
                if (_docs[i].Editor.IsModified)
                {
                    DialogResult r = MessageBox.Show(this,
                        "保存对 \"" + System.IO.Path.GetFileName(_docs[i].FileName) + "\" 的更改?",
                        "QFrame", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (r == DialogResult.Cancel) return;
                    if (r == DialogResult.Yes) SaveDoc(_docs[i]);
                }
            }
            CloseAllDocuments();
            UpdateDebugUI();
        }
    }
}


