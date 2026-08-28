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
        private void BuildMenus()
        {
            MenuStrip menu = new MenuStrip();
            menu.Dock = DockStyle.Top;

            ToolStripMenuItem file = new ToolStripMenuItem("文件(&F)");
            _miNewProject = new ToolStripMenuItem("新建项目...");
            _miNewProject.ShortcutKeys = Keys.Control | Keys.Shift | Keys.N;
            _miNewProject.Click += delegate { string p = NewProject(this); if (p != null) OpenProjectFile(p); };
            _miOpenProject = new ToolStripMenuItem("打开项目...");
            _miOpenProject.ShortcutKeys = Keys.Control | Keys.Shift | Keys.O;
            _miOpenProject.Click += delegate { string p = OpenProject(this); if (p != null) OpenProjectFile(p); };
            _miCloseProject = new ToolStripMenuItem("关闭项目");
            _miCloseProject.Click += delegate { CloseProject(); };
            file.DropDownItems.Add(_miNewProject);
            file.DropDownItems.Add(_miOpenProject);
            file.DropDownItems.Add(_miCloseProject);
            file.DropDownItems.Add(new ToolStripSeparator());
            _miNewFile = new ToolStripMenuItem("新建文件...");
            _miNewFile.ShortcutKeys = Keys.Control | Keys.N;
            _miNewFile.Click += delegate { NewFile(); };
            _miOpenFile = new ToolStripMenuItem("打开文件...");
            _miOpenFile.ShortcutKeys = Keys.Control | Keys.O;
            _miOpenFile.Click += delegate { OpenExternalFile(); };
            file.DropDownItems.Add(_miNewFile);
            file.DropDownItems.Add(_miOpenFile);
            file.DropDownItems.Add(new ToolStripSeparator());
            _miSave = new ToolStripMenuItem("保存");
            _miSave.ShortcutKeys = Keys.Control | Keys.S;
            _miSave.Click += delegate { SaveActive(); };
            _miSaveAll = new ToolStripMenuItem("全部保存");
            _miSaveAll.ShortcutKeys = Keys.Control | Keys.Shift | Keys.S;
            _miSaveAll.Click += delegate { SaveAllDocuments(); };
            file.DropDownItems.Add(_miSave);
            file.DropDownItems.Add(_miSaveAll);
            file.DropDownItems.Add(new ToolStripSeparator());
            _miRecent = new ToolStripMenuItem("最近的项目");
            file.DropDownItems.Add(_miRecent);
            file.DropDownItems.Add(new ToolStripSeparator());
            _miExit = new ToolStripMenuItem("退出");
            _miExit.Click += delegate { Close(); };
            file.DropDownItems.Add(_miExit);

            ToolStripMenuItem edit = new ToolStripMenuItem("编辑(&E)");
            _miUndo = new ToolStripMenuItem("撤销");
            _miUndo.ShortcutKeys = Keys.Control | Keys.Z;
            _miUndo.Click += delegate { ActiveEditorDo(delegate(TextEditor e) { e.Undo(); }); };
            _miRedo = new ToolStripMenuItem("重做");
            _miRedo.ShortcutKeys = Keys.Control | Keys.Y;
            _miRedo.Click += delegate { ActiveEditorDo(delegate(TextEditor e) { e.Redo(); }); };
            edit.DropDownItems.Add(_miUndo);
            edit.DropDownItems.Add(_miRedo);
            edit.DropDownItems.Add(new ToolStripSeparator());
            _miCut = new ToolStripMenuItem("剪切");
            _miCut.ShortcutKeys = Keys.Control | Keys.X;
            _miCut.Click += delegate { ActiveEditorDo(delegate(TextEditor e) { e.Cut(); }); };
            _miCopy = new ToolStripMenuItem("复制");
            _miCopy.ShortcutKeys = Keys.Control | Keys.C;
            _miCopy.Click += delegate { ActiveEditorDo(delegate(TextEditor e) { e.Copy(); }); };
            _miPaste = new ToolStripMenuItem("粘贴");
            _miPaste.ShortcutKeys = Keys.Control | Keys.V;
            _miPaste.Click += delegate { ActiveEditorDo(delegate(TextEditor e) { e.Paste(); }); };
            _miSelectAll = new ToolStripMenuItem("全选");
            _miSelectAll.ShortcutKeys = Keys.Control | Keys.A;
            _miSelectAll.Click += delegate { ActiveEditorDo(delegate(TextEditor e) { e.SelectAll(); }); };
            edit.DropDownItems.Add(_miCut);
            edit.DropDownItems.Add(_miCopy);
            edit.DropDownItems.Add(_miPaste);
            edit.DropDownItems.Add(_miSelectAll);
            edit.DropDownItems.Add(new ToolStripSeparator());
            _miFind = new ToolStripMenuItem("查找");
            _miFind.ShortcutKeys = Keys.Control | Keys.F;
            _miFind.Click += delegate { ShowFind(false); };
            _miReplace = new ToolStripMenuItem("替换");
            _miReplace.ShortcutKeys = Keys.Control | Keys.H;
            _miReplace.Click += delegate { ShowFind(true); };
            edit.DropDownItems.Add(_miFind);
            edit.DropDownItems.Add(_miReplace);

            ToolStripMenuItem project = new ToolStripMenuItem("项目(&P)");
            _miBuild = new ToolStripMenuItem("生成");
            _miBuild.ShortcutKeys = Keys.F6;
            _miBuild.Click += delegate { DoBuild(false); };
            _miRebuild = new ToolStripMenuItem("重新生成");
            _miRebuild.ShortcutKeys = Keys.Control | Keys.F6;
            _miRebuild.Click += delegate { DoBuild(false); };
            _miProjectProps = new ToolStripMenuItem("项目属性...");
            _miProjectProps.Click += delegate { ShowProjectProperties(); };
            _miAddReference = new ToolStripMenuItem("添加引用...");
            _miAddReference.Click += delegate { AddReference(); };
            project.DropDownItems.Add(_miBuild);
            project.DropDownItems.Add(_miRebuild);
            project.DropDownItems.Add(new ToolStripSeparator());
            project.DropDownItems.Add(_miProjectProps);
            project.DropDownItems.Add(_miAddReference);

            ToolStripMenuItem dbg = new ToolStripMenuItem("调试(&D)");
            _miRun = new ToolStripMenuItem("运行 (不调试)");
            _miRun.ShortcutKeys = Keys.Control | Keys.F5;
            _miRun.Click += delegate { DoRun(); };
            _miStartDebug = new ToolStripMenuItem("开始调试");
            _miStartDebug.ShortcutKeys = Keys.F5;
            _miStartDebug.Click += delegate { DoDebug(); };
            _miStopDebug = new ToolStripMenuItem("停止调试");
            _miStopDebug.ShortcutKeys = Keys.Shift | Keys.F5;
            _miStopDebug.Click += delegate { StopDebugging(); };
            _miContinue = new ToolStripMenuItem("继续");
            _miContinue.ShortcutKeys = Keys.F5;
            _miContinue.Click += delegate { ContinueDebug(); };
            _miStepOver = new ToolStripMenuItem("单步跳过");
            _miStepOver.ShortcutKeys = Keys.F10;
            _miStepOver.Click += delegate { StepDebug(1); };
            _miStepInto = new ToolStripMenuItem("单步进入");
            _miStepInto.ShortcutKeys = Keys.F11;
            _miStepInto.Click += delegate { StepDebug(2); };
            _miStepOut = new ToolStripMenuItem("单步跳出");
            _miStepOut.ShortcutKeys = Keys.Shift | Keys.F11;
            _miStepOut.Click += delegate { StepDebug(3); };
            _miToggleBreakpoint = new ToolStripMenuItem("切换断点");
            _miToggleBreakpoint.ShortcutKeys = Keys.F9;
            _miToggleBreakpoint.Click += delegate { ToggleBreakpointAtCaret(); };
            dbg.DropDownItems.Add(_miRun);
            dbg.DropDownItems.Add(_miStartDebug);
            dbg.DropDownItems.Add(_miStopDebug);
            dbg.DropDownItems.Add(_miContinue);
            dbg.DropDownItems.Add(new ToolStripSeparator());
            dbg.DropDownItems.Add(_miStepOver);
            dbg.DropDownItems.Add(_miStepInto);
            dbg.DropDownItems.Add(_miStepOut);
            dbg.DropDownItems.Add(new ToolStripSeparator());
            dbg.DropDownItems.Add(_miToggleBreakpoint);

            ToolStripMenuItem view = new ToolStripMenuItem("视图(&V)");
            _miViewExplorer = new ToolStripMenuItem("资源管理器");
            _miViewExplorer.Click += delegate
            {
                _explorerSplit.Panel1Collapsed = !_explorerSplit.Panel1Collapsed;
                _miViewExplorer.Checked = !_explorerSplit.Panel1Collapsed;
                SaveViewStateNow();
            };
            _miViewQueen = new ToolStripMenuItem("Queen 助手");
            _miViewQueen.Checked = true;
            _miViewQueen.Click += delegate
            {
                _rootSplit.Panel2Collapsed = !_rootSplit.Panel2Collapsed;
                _miViewQueen.Checked = !_rootSplit.Panel2Collapsed;
                SaveViewStateNow();
            };
            _miViewOutput = new ToolStripMenuItem("输出");
            _miViewOutput.Click += delegate
            {
                bool visible = !_bottomTabs.TabPages.Contains(_outputPage);
                ToggleBottomPage(_outputPage, visible);
                _miViewOutput.Checked = visible;
                SaveViewStateNow();
            };
            _miViewErrors = new ToolStripMenuItem("错误列表");
            _miViewErrors.Click += delegate
            {
                bool visible = !_bottomTabs.TabPages.Contains(_errorPage);
                ToggleBottomPage(_errorPage, visible);
                _miViewErrors.Checked = visible;
                SaveViewStateNow();
            };
            _miViewLocals = new ToolStripMenuItem("局部变量");
            _miViewLocals.Click += delegate
            {
                bool visible = !_bottomTabs.TabPages.Contains(_localsPage);
                ToggleBottomPage(_localsPage, visible);
                _miViewLocals.Checked = visible;
                SaveViewStateNow();
            };
            _miViewStack = new ToolStripMenuItem("调用堆栈");
            _miViewStack.Click += delegate
            {
                bool visible = !_bottomTabs.TabPages.Contains(_stackPage);
                ToggleBottomPage(_stackPage, visible);
                _miViewStack.Checked = visible;
                SaveViewStateNow();
            };
            view.DropDownItems.Add(_miViewExplorer);
            view.DropDownItems.Add(_miViewQueen);
            view.DropDownItems.Add(new ToolStripSeparator());
            view.DropDownItems.Add(_miViewOutput);
            view.DropDownItems.Add(_miViewErrors);
            view.DropDownItems.Add(_miViewLocals);
            view.DropDownItems.Add(_miViewStack);

            ToolStripMenuItem tools = new ToolStripMenuItem("工具(&T)");
            _miSettings = new ToolStripMenuItem("程序设置...");
            _miSettings.Click += delegate { ShowSettings(); };
            tools.DropDownItems.Add(_miSettings);

            ToolStripMenuItem help = new ToolStripMenuItem("帮助(&H)");
            _miAbout = new ToolStripMenuItem("关于 QFrame...");
            _miAbout.Click += delegate
            {
                using (AboutDialog dlg = new AboutDialog())
                    dlg.ShowDialog(this);
            };
            help.DropDownItems.Add(_miAbout);

            menu.Items.Add(file);
            menu.Items.Add(edit);
            menu.Items.Add(project);
            menu.Items.Add(dbg);
            menu.Items.Add(view);
            menu.Items.Add(tools);
            menu.Items.Add(help);
            MainMenuStrip = menu;
            Controls.Add(menu);
        }

        private void BuildToolbar()
        {
            _toolbar = new ToolStrip();
            _toolbar.Dock = DockStyle.Top;
            _toolbar.GripStyle = ToolStripGripStyle.Hidden;
            _toolbar.ImageScalingSize = new Size(16, 16);
            ToolStripButton tbNewFile = AddToolButton(_toolbar, "新建", "新建文件 (Ctrl+N)", "newfile", delegate { NewFile(); });
            ToolStripButton tbOpenFile = AddToolButton(_toolbar, "打开", "打开文件 (Ctrl+O)", "openfile", delegate { OpenExternalFile(); });
            _toolbar.Items.Add(new ToolStripSeparator());
            _tbSave = AddToolButton(_toolbar, "保存", "保存当前文件 (Ctrl+S)", "save", delegate { SaveActive(); });
            _tbSaveAll = AddToolButton(_toolbar, "全部保存", "保存所有文件 (Ctrl+Shift+S)", "saveall", delegate { SaveAllDocuments(); });
            _toolbar.Items.Add(new ToolStripSeparator());
            _tbBuild = AddToolButton(_toolbar, "生成", "生成项目 (F6)", "build", delegate { DoBuild(false); });
            _tbRun = AddToolButton(_toolbar, "运行", "运行 (Ctrl+F5)", "run", delegate { DoRun(); });
            _tbDebug = AddToolButton(_toolbar, "调试", "开始调试 (F5)", "debug", delegate { DoDebug(); });
            _tbStop = AddToolButton(_toolbar, "停止", "停止运行或调试 (Shift+F5)", "stop", delegate { StopDebugging(); });
            _tbContinue = AddToolButton(_toolbar, "继续", "继续执行 (F5)", "continue", delegate { ContinueDebug(); });
            _tbStepOver = AddToolButton(_toolbar, "单步跳过", "单步跳过 (F10)", "stepover", delegate { StepDebug(1); });
            _tbStepInto = AddToolButton(_toolbar, "单步进入", "单步进入 (F11)", "stepinto", delegate { StepDebug(2); });
            _tbStepOut = AddToolButton(_toolbar, "单步跳出", "单步跳出 (Shift+F11)", "stepout", delegate { StepDebug(3); });
            _toolbar.Items.Add(new ToolStripSeparator());
            _tbUndo = AddToolButton(_toolbar, "撤销", "撤销 (Ctrl+Z)", "undo", delegate { ActiveEditorDo(delegate(TextEditor e) { e.Undo(); }); });
            _tbRedo = AddToolButton(_toolbar, "重做", "重做 (Ctrl+Y)", "redo", delegate { ActiveEditorDo(delegate(TextEditor e) { e.Redo(); }); });
            Controls.Add(_toolbar);
        }

        private ToolStripButton AddToolButton(ToolStrip ts, string text, string tip, string iconKey, EventHandler click)
        {
            ToolStripButton b = new ToolStripButton();
            b.Text = text;
            b.ToolTipText = tip;
            b.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
            b.Image = _toolbarIcons.Images[iconKey];
            b.Click += click;
            ts.Items.Add(b);
            return b;
        }

        private void BuildToolbarIcons()
        {
            if (_toolbarIcons == null)
            {
                _toolbarIcons = new ImageList();
                _toolbarIcons.ColorDepth = ColorDepth.Depth32Bit;
                _toolbarIcons.ImageSize = new Size(16, 16);
                _toolbarIcons.TransparentColor = Color.Transparent;
            }
            else
            {
                _toolbarIcons.Images.Clear();
            }
            Color c = ThemeManager.Colors.ControlText;
            Color dim = ThemeManager.Colors.DisabledText;
            _toolbarIcons.Images.Add("save", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.4f))
                {
                    g.DrawRectangle(p, 3, 3, 10, 10);
                    g.DrawLine(p, 3, 3, 3, 7);
                    g.DrawLine(p, 13, 3, 13, 7);
                }
                using (Brush b = new SolidBrush(c))
                    g.FillRectangle(b, 5, 8, 6, 5);
            }));
            _toolbarIcons.Images.Add("saveall", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.2f))
                {
                    g.DrawRectangle(p, 2, 2, 6, 12);
                    g.DrawRectangle(p, 7, 2, 7, 12);
                }
                using (Brush b = new SolidBrush(c))
                    g.FillRectangle(b, 4, 8, 2, 5);
            }));
            _toolbarIcons.Images.Add("newfile", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.2f))
                {
                    g.DrawRectangle(p, 4, 1, 8, 14);
                    g.DrawLine(p, 4, 1, 9, 1);
                    g.DrawLine(p, 9, 1, 12, 4);
                    g.DrawLine(p, 12, 4, 12, 15);
                    g.DrawLine(p, 9, 1, 9, 4);
                    g.DrawLine(p, 9, 4, 12, 4);
                }
            }));
            _toolbarIcons.Images.Add("openfile", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.2f))
                {
                    g.DrawRectangle(p, 2, 5, 12, 9);
                    g.DrawLine(p, 2, 8, 14, 8);
                    g.DrawLine(p, 4, 2, 8, 2);
                    g.DrawLine(p, 8, 2, 9, 5);
                }
            }));
            _toolbarIcons.Images.Add("build", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.4f))
                {
                    g.DrawEllipse(p, 4, 4, 8, 8);
                    g.DrawEllipse(p, 6.5f, 6.5f, 3, 3);
                }
                using (Pen p = new Pen(c, 1.4f))
                {
                    g.DrawLine(p, 2, 10, 5, 10);
                    g.DrawLine(p, 11, 10, 14, 10);
                    g.DrawLine(p, 8, 2, 8, 5);
                    g.DrawLine(p, 8, 11, 8, 14);
                }
            }));
            _toolbarIcons.Images.Add("run", MakeIcon(16, delegate(Graphics g)
            {
                Point[] pts = { new Point(4, 2), new Point(14, 8), new Point(4, 14) };
                using (Brush b = new SolidBrush(c))
                    g.FillPolygon(b, pts);
            }));
            _toolbarIcons.Images.Add("debug", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.2f))
                {
                    g.DrawEllipse(p, 3, 5, 10, 8);
                    g.DrawLine(p, 6, 5, 6, 2);
                    g.DrawLine(p, 10, 5, 10, 2);
                }
                using (Brush b = new SolidBrush(c))
                {
                    g.FillEllipse(b, 3, 2, 3, 3);
                    g.FillEllipse(b, 10, 2, 3, 3);
                    g.FillRectangle(b, 6.5f, 8, 3, 1.5f);
                }
            }));
            _toolbarIcons.Images.Add("stop", MakeIcon(16, delegate(Graphics g)
            {
                using (Brush b = new SolidBrush(c))
                    g.FillRectangle(b, 3, 3, 10, 10);
            }));
            _toolbarIcons.Images.Add("continue", MakeIcon(16, delegate(Graphics g)
            {
                using (Brush b = new SolidBrush(c))
                {
                    g.FillRectangle(b, 3, 3, 2.5f, 10);
                    g.FillRectangle(b, 10.5f, 3, 2.5f, 10);
                }
            }));
            _toolbarIcons.Images.Add("stepover", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.4f))
                {
                    g.DrawLine(p, 4, 3, 4, 12);
                    g.DrawLine(p, 4, 8, 10, 8);
                }
                using (Brush b = new SolidBrush(c))
                    g.FillEllipse(b, 10.5f, 5.5f, 4, 4);
            }));
            _toolbarIcons.Images.Add("stepinto", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.4f))
                {
                    g.DrawLine(p, 4, 3, 4, 12);
                    g.DrawLine(p, 4, 8, 12, 8);
                }
                using (Brush b = new SolidBrush(c))
                    g.FillEllipse(b, 12.5f, 5.5f, 3, 3);
            }));
            _toolbarIcons.Images.Add("stepout", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.4f))
                {
                    g.DrawLine(p, 12, 3, 12, 12);
                    g.DrawLine(p, 4, 8, 12, 8);
                }
                using (Brush b = new SolidBrush(c))
                    g.FillEllipse(b, 1.5f, 5.5f, 3, 3);
            }));
            _toolbarIcons.Images.Add("undo", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.4f))
                {
                    g.DrawArc(p, 2, 3, 8, 8, 90, 200);
                    g.DrawLine(p, 5, 11, 2, 11);
                    g.DrawLine(p, 2, 11, 2, 8);
                }
            }));
            _toolbarIcons.Images.Add("redo", MakeIcon(16, delegate(Graphics g)
            {
                using (Pen p = new Pen(c, 1.4f))
                {
                    g.DrawArc(p, 6, 3, 8, 8, -110, 200);
                    g.DrawLine(p, 11, 11, 14, 11);
                    g.DrawLine(p, 14, 11, 14, 8);
                }
            }));
        }

        private Image MakeIcon(int size, Action<Graphics> draw)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                draw(g);
            }
            return bmp;
        }

        private ContextMenuStrip BuildListCopyMenu(ListView lv)
        {
            ContextMenuStrip cm = new ContextMenuStrip();
            ToolStripMenuItem copy = new ToolStripMenuItem("复制");
            copy.Click += delegate { CopyListView(lv, false); };
            ToolStripMenuItem copyAll = new ToolStripMenuItem("复制全部");
            copyAll.Click += delegate { CopyListView(lv, true); };
            ToolStripMenuItem selectAll = new ToolStripMenuItem("全选");
            selectAll.Click += delegate
            {
                lv.BeginUpdate();
                for (int i = 0; i < lv.Items.Count; i++)
                    lv.Items[i].Selected = true;
                lv.EndUpdate();
            };
            cm.Items.Add(copy);
            cm.Items.Add(copyAll);
            cm.Items.Add(new ToolStripSeparator());
            cm.Items.Add(selectAll);
            cm.Opening += delegate
            {
                copy.Enabled = lv.SelectedItems.Count > 0 || lv.Items.Count > 0;
                copyAll.Enabled = lv.Items.Count > 0;
                selectAll.Enabled = lv.Items.Count > 0;
                ApplyMenuTheme(cm);
            };
            ApplyMenuTheme(cm);
            UI.ThemeManager.Changed += delegate { ApplyMenuTheme(cm); };
            return cm;
        }

        private void CopyListView(ListView lv, bool all)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lv.Items.Count; i++)
            {
                ListViewItem it = lv.Items[i];
                if (!all && !it.Selected) continue;
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(it.Text);
                for (int c = 1; c < it.SubItems.Count; c++)
                {
                    sb.Append('\t');
                    sb.Append(it.SubItems[c].Text);
                }
            }
            if (sb.Length > 0)
            {
                try { Clipboard.SetText(sb.ToString()); }
                catch { }
            }
        }

        private void ApplyMenuTheme(ContextMenuStrip cm)
        {
            UI.ThemeColors t = UI.ThemeManager.Colors;
            cm.BackColor = t.MenuBg;
            cm.ForeColor = t.MenuText;
            foreach (ToolStripItem item in cm.Items)
            {
                item.BackColor = t.MenuBg;
                item.ForeColor = t.MenuText;
                ToolStripMenuItem mi = item as ToolStripMenuItem;
                if (mi != null && !mi.Enabled) mi.ForeColor = t.DisabledText;
            }
        }

        private void BuildStatusStrip()
        {
            _statusStrip = new StatusStrip();
            _statusCaret = new ToolStripStatusLabel();
            _statusCaret.Text = "";
            _statusMode = new ToolStripStatusLabel();
            _statusMode.Spring = true;
            _statusMode.TextAlign = ContentAlignment.MiddleLeft;
            _statusMode.Text = "";
            _statusMsg = new ToolStripStatusLabel();
            _statusMsg.Text = "";
            _statusStrip.Items.Add(_statusCaret);
            _statusStrip.Items.Add(_statusMode);
            _statusStrip.Items.Add(_statusMsg);
            Controls.Add(_statusStrip);
        }
    }
}
