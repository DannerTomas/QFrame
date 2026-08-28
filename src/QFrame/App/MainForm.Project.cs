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
        /// <summary>
        /// Shows the new-project wizard and creates the project on disk.
        /// Returns the .qsln path, or null when cancelled. The project is NOT
        /// loaded here — callers open it via OpenProjectFile so that loading
        /// always happens outside modal/start-page message loops (loading
        /// inside the start-page loop mis-parents the Queen WebBrowser ActiveX
        /// to a top-level window at the screen origin).
        /// </summary>
        public string NewProject(Form owner)
        {
            IWin32Window parent = ResolveOwner(owner);
            using (NewProjectDialog dlg = new NewProjectDialog())
            {
                if (dlg.ShowDialog(parent) != DialogResult.OK) return null;
                string dir = QProject.CreateProjectDirectory(dlg.ProjectName, dlg.Location);
                string projFile = System.IO.Path.Combine(dir, dlg.ProjectName + ".qsln");
                QProject p = new QProject();
                p.Name = dlg.ProjectName;
                p.Path = projFile;
                p.AssemblyName = dlg.ProjectName;
                p.RootNamespace = dlg.ProjectName;
                p.OutputType = dlg.OutputKind;
                QProject.WriteTemplate(dir, dlg.ProjectName, dlg.OutputKind);
                p.Files.Add("Program.cs");
                p.StartupFile = "Program.cs";
                p.Save();
                return projFile;
            }
        }

        /// <summary>
        /// Shows the open-project dialog. Returns the chosen .qsln path, or null
        /// when cancelled. Loading is left to OpenProjectFile (see NewProject).
        /// </summary>
        public string OpenProject(Form owner)
        {
            IWin32Window parent = ResolveOwner(owner);
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "QFrame 项目 (*.qsln)|*.qsln|所有文件 (*.*)|*.*";
                ofd.Title = "打开项目";
                if (ofd.ShowDialog(parent) != DialogResult.OK) return null;
                return ofd.FileName;
            }
        }

        /// <summary>
        /// Picks a sensible dialog owner: the given window as long as its handle
        /// exists (even if currently hidden — ShowDialog hides it on return),
        /// else this form when visible, else null.
        /// </summary>
        private IWin32Window ResolveOwner(Form owner)
        {
            if (owner != null && owner.IsHandleCreated) return owner;
            if (Visible && IsHandleCreated) return this;
            return null;
        }

        private void LoadProject(string path)
        {
            if (_project != null) CloseProject();
            QProject p = QProject.Load(path);
            if (p.Files.Count == 0)
                ShowMessage("项目中没有任何可用的源文件。");
            _project = p;
            Text = "QFrame - " + p.Name;
            _statusMsg.Text = "项目: " + p.Name;
            _settings.AddRecentProject(path);
            SaveSettings();
            RefreshExplorer();
            CollectProjectTypeNames();
            RefreshRecentMenu();
            string first = p.StartupFile.Length > 0 ? p.StartupFile : (p.Files.Count > 0 ? p.Files[0] : "");
            if (first.Length > 0) OpenDocument(p.FullFileName(first));
            _queen.LoadForProject(path);
            UpdateDebugUI();
            // The heavy part (building the Roslyn workspace) runs on a worker
            // thread so the project opens instantly; completions fall back to
            // the local provider until parsing finishes.
            RefreshAnalyzerProject();
        }

        private void RefreshAnalyzerProject()
        {
            if (_project == null || _roslyn == null) return;
            var files = new List<string>();
            foreach (var f in _project.Files)
            {
                string full = _project.FullFileName(f);
                if (File.Exists(full)) files.Add(full);
            }
            var refs = new List<string>();
            foreach (var r in _project.References)
            {
                string resolved = BuildService.ResolveReference(r);
                if (resolved.Length > 0) refs.Add(resolved);
            }
            // Building the Roslyn workspace (and loading its assemblies the first
            // time) takes seconds; run it off the UI thread so opening a project
            // stays fast. Completion falls back to the local provider meanwhile.
            int gen = ++_analyzerGen;
            _analyzerBusy = true;
            System.Threading.Tasks.Task.Run(delegate
            {
                try { _roslyn.SetProject(files, refs); } catch { }
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        _analyzerBusy = false;
                        if (gen != _analyzerGen || IsDisposed) return;
                        AnalyzeAllOpenDocuments();
                    }));
                }
                catch { _analyzerBusy = false; }
            });
        }

        private void CloseProject()
        {
            if (_project == null) return;
            if (_debugging) StopDebugging();
            if (_running) StopProcess();
            if (_settings.ConfirmExit)
            {
                if (!ConfirmSaveAll()) return;
            }
            else
            {
                SaveAllDocuments();
            }
            CloseAllDocuments();
            _queen.LoadForProject(null);
            _project = null;
            _projectTypeNames.Clear();
            lock (_diagLock) { _liveDiags.Clear(); _buildErrors.Clear(); }
            RefreshErrorList();
            RefreshExplorer();
            RefreshRecentMenu();
            Text = "QFrame 开发系统";
            _statusMsg.Text = "就绪";
            UpdateDebugUI();
        }

        private void NewFile() { NewFile(""); }

        private void NewFile(string presetFolder)
        {
            if (_project == null)
            {
                ShowMessage("请先打开或创建项目。");
                return;
            }
            using (NewFileDialog dlg = new NewFileDialog())
            {
                dlg.PresetFolder(presetFolder);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string name = dlg.FileName.Trim();
                if (name.Length == 0) return;
                if (name.IndexOf('.') < 0)
                    name = name + (dlg.IsCSharp ? ".cs" : ".txt");
                name = System.IO.Path.GetFileName(name);
                string folder = dlg.Folder;
                string rel = folder.Length == 0 ? name : folder + "\\" + name;
                string full = _project.FullFileName(rel);
                if (File.Exists(full))
                {
                    ShowMessage("文件已存在: " + full);
                    return;
                }
                string parent = System.IO.Path.GetDirectoryName(full);
                try
                {
                    if (parent.Length > 0) Directory.CreateDirectory(parent);
                }
                catch (Exception ex)
                {
                    ShowMessage("创建文件夹失败: " + ex.Message);
                    return;
                }
                string content = "";
                if (dlg.IsCSharp)
                {
                    string cls = System.IO.Path.GetFileNameWithoutExtension(name);
                    string ns = QProject.NamespaceForRelativeFile(_project.RootNamespace, rel);
                    content = QProject.GenerateClassSkeleton(cls, ns);
                }
                try
                {
                    File.WriteAllText(full, content, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    ShowMessage("创建文件失败: " + ex.Message);
                    return;
                }
                _project.AddFile(rel);
                _project.Save();
                RefreshAnalyzerProject();
                RefreshExplorer();
                CollectProjectTypeNames();
                OpenDocument(full);
            }
        }

        private void OpenExternalFile()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "C# 源文件 (*.cs)|*.cs|文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*";
                ofd.Title = "打开文件";
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                OpenDocument(ofd.FileName);
            }
        }

        private void OnExplorerDoubleClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            string tag = e.Node.Tag as string;
            if (tag == null || tag.StartsWith("REF:") || tag.StartsWith("DIR:") ||
                tag == "__FILES__" || tag == "__REFS__") return;
            OpenDocument(tag);
        }

        private void OnExplorerNodeMouseClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            ContextMenuStrip cm = BuildExplorerMenu(e.Node);
            if (cm != null) cm.Show(_explorer, e.Location);
        }

        private ContextMenuStrip BuildExplorerMenu(TreeNode node)
        {
            if (node == null) return null;
            ContextMenuStrip cm = new ContextMenuStrip();
            string tag = node.Tag as string;
            if (tag == null)
            {
                AddMenu(cm, "新建文件...", delegate { NewFile(); });
                AddMenu(cm, "新建文件夹...", delegate { NewFolder(""); });
                AddMenu(cm, "添加文件...", delegate { OpenExternalFile(); });
                cm.Items.Add(new ToolStripSeparator());
                AddMenu(cm, "项目属性...", delegate { ShowProjectProperties(); });
                AddMenu(cm, "关闭项目", delegate { CloseProject(); });
            }
            else if (tag == "__FILES__")
            {
                AddMenu(cm, "新建文件...", delegate { NewFile(); });
                AddMenu(cm, "新建文件夹...", delegate { NewFolder(""); });
                AddMenu(cm, "添加文件...", delegate { OpenExternalFile(); });
            }
            else if (tag.StartsWith("DIR:"))
            {
                string relDir = tag.Substring(4);
                AddMenu(cm, "新建文件...", delegate { NewFile(relDir); });
                AddMenu(cm, "新建文件夹...", delegate { NewFolder(relDir); });
                cm.Items.Add(new ToolStripSeparator());
                AddMenu(cm, "在资源管理器中显示", delegate { ShowInExplorer(relDir); });
            }
            else if (tag == "__REFS__")
            {
                AddMenu(cm, "添加引用...", delegate { AddReference(); });
            }
            else if (tag.StartsWith("REF:"))
            {
                string name = tag.Substring(4);
                AddMenu(cm, "移除引用 " + name, delegate { RemoveReference(name); });
            }
            else
            {
                AddMenu(cm, "打开", delegate { OpenDocument(tag); });
                cm.Items.Add(new ToolStripSeparator());
                AddMenu(cm, "在资源管理器中显示", delegate { ShowInExplorer(tag); });
                cm.Items.Add(new ToolStripSeparator());
                AddMenu(cm, "移动到文件夹...", delegate { MoveExplorerFile(tag); });
                if (_project != null && System.IO.Path.GetDirectoryName(_project.ToRelative(tag)).Length > 0)
                    AddMenu(cm, "移动到根目录", delegate { MoveFileToRoot(tag); });
                AddMenu(cm, "重命名...", delegate { RenameExplorerFile(tag); });
                AddMenu(cm, "删除文件", delegate { DeleteProjectFile(tag); });
            }
            return cm;
        }

        private void AddMenu(ContextMenuStrip cm, string text, EventHandler handler)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Click += handler;
            cm.Items.Add(item);
        }

        private void RenameExplorerFile(string fullPath)
        {
            string oldName = System.IO.Path.GetFileName(fullPath);
            using (InputDialog dlg = new InputDialog("重命名文件", "新文件名:", oldName))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string newName = dlg.Value.Trim();
                if (newName.Length == 0 || newName == oldName) return;
                if (newName.IndexOf('.') < 0) newName += ".cs";
                string dir = System.IO.Path.GetDirectoryName(fullPath);
                string newPath = System.IO.Path.Combine(dir, newName);
                if (File.Exists(newPath))
                {
                    ShowMessage("文件已存在: " + newPath);
                    return;
                }
                try
                {
                    File.Move(fullPath, newPath);
                }
                catch (Exception ex)
                {
                    ShowMessage("重命名失败: " + ex.Message);
                    return;
                }
                if (_project != null)
                {
                    string rel = _project.ToRelative(fullPath);
                    string dirRel = System.IO.Path.GetDirectoryName(rel);
                    string newRel = (dirRel == null || dirRel.Length == 0) ? newName : dirRel + "\\" + newName;
                    _project.Files.Remove(rel);
                    _project.Files.Add(newRel);
                    if (_project.StartupFile == rel) _project.StartupFile = newRel;
                    _project.Save();
                }
                OpenDoc doc = FindDoc(fullPath);
                if (doc != null)
                {
                    doc.FileName = newPath;
                    doc.Editor.FileName = System.IO.Path.GetFullPath(newPath);
                    UpdateTabTitle(doc.Editor);
                }
                RefreshExplorer();
            }
        }

        private void DeleteProjectFile(string fullPath)
        {
            DialogResult r = MessageBox.Show(this, "删除文件 \"" + System.IO.Path.GetFileName(fullPath) + "\"?\n此操作无法撤销。",
                "QFrame", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;
            try
            {
                if (File.Exists(fullPath)) File.Delete(fullPath);
            }
            catch (Exception ex)
            {
                ShowMessage("删除失败: " + ex.Message);
                return;
            }
            if (_project != null)
            {
                _project.RemoveFile(_project.ToRelative(fullPath));
                _project.Save();
                RefreshAnalyzerProject();
            }
            CloseDocFile(fullPath);
            RefreshExplorer();
        }

        private void RemoveReference(string name)
        {
            DialogResult r = MessageBox.Show(this, "移除引用 \"" + name + "\"?",
                "QFrame", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;
            _project.RemoveReference(name);
            _project.Save();
            RefreshAnalyzerProject();
            RefreshExplorer();
        }

        private void ReloadProject()
        {
            if (_project == null) return;
            string path = _project.Path;
            if (!File.Exists(path))
            {
                ShowMessage("项目文件不存在: " + path);
                return;
            }
            CloseProject();
            LoadProject(path);
        }

        private void RebuildProjectIndex()
        {
            _projectIndexDirty = false;
            if (_project == null)
            {
                _projectIndex = null;
                return;
            }
            List<string> paths = new List<string>();
            Dictionary<string, string> memory = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _project.Files.Count; i++)
            {
                string full = _project.FullFileName(_project.Files[i]);
                paths.Add(full);
                OpenDoc doc = FindDoc(full);
                if (doc != null && doc.Editor.IsModified)
                    memory[full] = doc.Editor.Text;
            }
            _projectIndex = ProjectIndex.Build(paths, memory);
        }

        private const int ExplorerIconFolder = 0;
        private const int ExplorerIconCode = 1;
        private const int ExplorerIconText = 2;
        private const int ExplorerIconRef = 3;
        private const int ExplorerIconProject = 4;

        private ImageList BuildExplorerIcons()
        {
            ImageList old = _explorerIcons;
            ImageList list = new ImageList();
            list.ImageSize = new Size(16, 16);
            list.ColorDepth = ColorDepth.Depth32Bit;
            list.TransparentColor = Color.Transparent;
            list.Images.Add(DrawIconFolder());
            list.Images.Add(DrawIconFile(Color.FromArgb(66, 133, 244), "C"));
            list.Images.Add(DrawIconFile(Color.FromArgb(87, 187, 138), "T"));
            list.Images.Add(DrawIconRef());
            list.Images.Add(DrawIconProject());
            if (old != null)
            {
                for (int i = 0; i < old.Images.Count; i++)
                {
                    Image im = old.Images[i];
                    if (im != null) im.Dispose();
                }
                old.Dispose();
            }
            _explorerIcons = list;
            return list;
        }

        private static Image DrawIconFolder()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color body = ThemeManager.IsDark
                    ? Color.FromArgb(255, 196, 168, 92) : Color.FromArgb(255, 222, 190, 108);
                Color edge = ThemeManager.IsDark
                    ? Color.FromArgb(255, 236, 212, 140) : Color.FromArgb(255, 150, 112, 42);
                using (SolidBrush br = new SolidBrush(body))
                using (Pen p = new Pen(edge))
                {
                    g.FillRectangle(br, 2, 6, 12, 8);
                    g.DrawRectangle(p, 2, 6, 12, 8);
                    g.FillRectangle(br, 2, 4, 6, 3);
                    g.DrawLine(p, 2, 4, 8, 4);
                }
            }
            return bmp;
        }

        private static Image DrawIconFile(Color accent, string glyph)
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color paper = ThemeManager.IsDark
                    ? Color.FromArgb(255, 62, 62, 62) : Color.FromArgb(255, 250, 250, 250);
                Color edge = ThemeManager.IsDark
                    ? Color.FromArgb(255, 150, 150, 150) : Color.FromArgb(255, 120, 120, 120);
                using (SolidBrush paperBr = new SolidBrush(paper))
                using (SolidBrush barBr = new SolidBrush(accent))
                using (Pen p = new Pen(edge))
                {
                    g.FillRectangle(paperBr, 3, 2, 10, 12);
                    g.FillRectangle(barBr, 3, 2, 2, 12);
                    Point[] fold = { new Point(13, 2), new Point(13, 5), new Point(10, 5) };
                    g.FillPolygon(barBr, fold);
                    g.DrawRectangle(p, 3, 2, 10, 12);
                }
                using (SolidBrush gBr = new SolidBrush(ThemeManager.IsDark ? Color.White : Color.Black))
                using (Font f = new Font("Arial", 6f, FontStyle.Bold))
                {
                    if (glyph != null && glyph.Length > 0)
                        g.DrawString(glyph, f, gBr, 6.5f, 6f);
                }
            }
            return bmp;
        }

        private static Image DrawIconRef()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color accent = Color.FromArgb(168, 124, 222);
                using (SolidBrush br = new SolidBrush(accent))
                using (Pen p = new Pen(Color.FromArgb(110, 80, 160)))
                {
                    g.FillRectangle(br, 4, 3, 9, 9);
                    g.DrawRectangle(p, 4, 3, 9, 9);
                    using (SolidBrush inner = new SolidBrush(Color.White))
                        g.FillRectangle(inner, 7, 9, 3, 3);
                }
            }
            return bmp;
        }

        private static Image DrawIconProject()
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color accent = Color.FromArgb(90, 170, 230);
                using (SolidBrush br = new SolidBrush(accent))
                using (Pen p = new Pen(Color.FromArgb(50, 110, 170)))
                {
                    g.FillRectangle(br, 2, 4, 12, 9);
                    g.DrawRectangle(p, 2, 4, 12, 9);
                    using (SolidBrush title = new SolidBrush(Color.White))
                        g.FillRectangle(title, 3, 5, 10, 2);
                }
            }
            return bmp;
        }

        private void RefreshExplorer()
        {
            _explorer.BeginUpdate();
            _explorer.Nodes.Clear();
            if (_project != null)
            {
                _project.SyncFiles();
                _project.Save();
                TreeNode root = new TreeNode(_project.Name + " (" + System.IO.Path.GetFileName(_project.Path) + ")");
                root.ImageIndex = ExplorerIconProject;
                root.SelectedImageIndex = ExplorerIconProject;
                TreeNode filesNode = new TreeNode("源文件");
                filesNode.Tag = "__FILES__";
                filesNode.ImageIndex = ExplorerIconFolder;
                filesNode.SelectedImageIndex = ExplorerIconFolder;
                BuildExplorerDir(filesNode, _project.ProjectDirectory, "");
                root.Nodes.Add(filesNode);
                TreeNode refsNode = new TreeNode("引用");
                refsNode.Tag = "__REFS__";
                refsNode.ImageIndex = ExplorerIconRef;
                refsNode.SelectedImageIndex = ExplorerIconRef;
                for (int i = 0; i < _project.References.Count; i++)
                {
                    TreeNode rn = new TreeNode(_project.References[i]);
                    rn.Tag = "REF:" + _project.References[i];
                    rn.ImageIndex = ExplorerIconRef;
                    rn.SelectedImageIndex = ExplorerIconRef;
                    refsNode.Nodes.Add(rn);
                }
                root.Nodes.Add(refsNode);
                _explorer.Nodes.Add(root);
                root.Expand();
                filesNode.Expand();
            }
            _explorer.EndUpdate();
        }

        private void BuildExplorerDir(TreeNode parent, string absDir, string relPrefix)
        {
            string[] files;
            string[] dirs;
            try
            {
                files = Directory.GetFiles(absDir);
                dirs = Directory.GetDirectories(absDir);
            }
            catch
            {
                return;
            }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                string ext = System.IO.Path.GetExtension(files[i]);
                if (ext != ".cs" && ext != ".txt") continue;
                string rel = relPrefix.Length == 0
                    ? System.IO.Path.GetFileName(files[i])
                    : relPrefix + "\\" + System.IO.Path.GetFileName(files[i]);
                TreeNode n = new TreeNode(System.IO.Path.GetFileName(files[i]));
                n.Tag = _project.FullFileName(rel);
                n.ImageIndex = ext == ".cs" ? ExplorerIconCode : ExplorerIconText;
                n.SelectedImageIndex = n.ImageIndex;
                parent.Nodes.Add(n);
            }
            for (int i = 0; i < dirs.Length; i++)
            {
                string dname = System.IO.Path.GetFileName(dirs[i]);
                if (dname == "bin" || dname == "obj") continue;
                string rel = relPrefix.Length == 0 ? dname : relPrefix + "\\" + dname;
                TreeNode dn = new TreeNode(dname);
                dn.Tag = "DIR:" + rel;
                dn.ImageIndex = ExplorerIconFolder;
                dn.SelectedImageIndex = ExplorerIconFolder;
                parent.Nodes.Add(dn);
                BuildExplorerDir(dn, dirs[i], rel);
                if (dn.Nodes.Count > 0) dn.Expand();
            }
        }

        private void NewFolder(string parentRel)
        {
            if (_project == null) return;
            using (InputDialog dlg = new InputDialog("新建文件夹", "文件夹名:", ""))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string name = dlg.Value.Trim().TrimStart('\\', '/').Replace('/', '\\');
                if (name.Length == 0) return;
                string rel = parentRel.Length == 0 ? name : parentRel + "\\" + name;
                string full = _project.FullFileName(rel);
                if (Directory.Exists(full))
                {
                    ShowMessage("文件夹已存在: " + full);
                    return;
                }
                try
                {
                    Directory.CreateDirectory(full);
                }
                catch (Exception ex)
                {
                    ShowMessage("创建文件夹失败: " + ex.Message);
                    return;
                }
                _project.SyncFiles();
                _project.Save();
                RefreshExplorer();
            }
        }

        private void MoveExplorerFile(string fullPath)
        {
            if (_project == null) return;
            using (FolderDialog dlg = new FolderDialog("移动文件", "目标文件夹:", GetProjectFolders()))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                MoveFileTo(fullPath, dlg.Value);
            }
        }

        private void MoveFileToRoot(string fullPath)
        {
            if (_project == null) return;
            MoveFileTo(fullPath, "");
        }

        private bool MoveFileTo(string fullPath, string targetRel)
        {
            string fileName = System.IO.Path.GetFileName(fullPath);
            string curRel = _project.ToRelative(fullPath);
            string newRel = targetRel.Length == 0 ? fileName : targetRel + "\\" + fileName;
            if (string.Equals(curRel, newRel, StringComparison.OrdinalIgnoreCase)) return false;
            string newFull = _project.FullFileName(newRel);
            if (File.Exists(newFull))
            {
                ShowMessage("目标文件已存在: " + newFull);
                return false;
            }
            string parent = System.IO.Path.GetDirectoryName(newFull);
            try
            {
                if (parent.Length > 0) Directory.CreateDirectory(parent);
                File.Move(fullPath, newFull);
            }
            catch (Exception ex)
            {
                ShowMessage("移动失败: " + ex.Message);
                return false;
            }
            if (_project.StartupFile == curRel) _project.StartupFile = newRel;
            OpenDoc doc = FindDoc(fullPath);
            if (doc != null)
            {
                doc.FileName = System.IO.Path.GetFullPath(newFull);
                doc.Editor.FileName = doc.FileName;
                UpdateTabTitle(doc.Editor);
            }
            _project.SyncFiles();
            _project.Save();
            RefreshExplorer();
            CollectProjectTypeNames();
            return true;
        }

        private string[] GetProjectFolders()
        {
            List<string> dirs = new List<string>();
            CollectProjectFolders(_project.ProjectDirectory, "", dirs);
            dirs.Sort(StringComparer.OrdinalIgnoreCase);
            return dirs.ToArray();
        }

        private void CollectProjectFolders(string absDir, string relPrefix, List<string> dirs)
        {
            string[] sub;
            try
            {
                sub = Directory.GetDirectories(absDir);
            }
            catch
            {
                return;
            }
            Array.Sort(sub, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < sub.Length; i++)
            {
                string dname = System.IO.Path.GetFileName(sub[i]);
                if (dname == "bin" || dname == "obj") continue;
                string rel = relPrefix.Length == 0 ? dname : relPrefix + "\\" + dname;
                dirs.Add(rel);
                CollectProjectFolders(sub[i], rel, dirs);
            }
        }

        private void CollectProjectTypeNames()
        {
            List<string> names = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            if (_project != null)
            {
                for (int i = 0; i < _project.Files.Count; i++)
                {
                    string full = _project.FullFileName(_project.Files[i]);
                    if (!File.Exists(full)) continue;
                    string[] lines;
                    try
                    {
                        lines = File.ReadAllLines(full, Encoding.UTF8);
                    }
                    catch
                    {
                        continue;
                    }
                    ScanState state = new ScanState();
                    for (int li = 0; li < lines.Length; li++)
                    {
                        List<LineToken> toks = CSharpScanner.TokenizeLine(lines[li], state);
                        for (int j = 0; j < toks.Count; j++)
                        {
                            LineToken t = toks[j];
                            if (t.Kind != TokenKind.Keyword) continue;
                            if (t.Text != "class" && t.Text != "struct" &&
                                t.Text != "interface" && t.Text != "enum") continue;
                            int k = j + 1;
                            while (k < toks.Count && toks[k].Kind == TokenKind.Whitespace) k++;
                            if (k >= toks.Count) break;
                            if (toks[k].Kind == TokenKind.Identifier && !seen.Contains(toks[k].Text))
                            {
                                seen.Add(toks[k].Text);
                                names.Add(toks[k].Text);
                            }
                        }
                    }
                }
            }
            names.Sort(StringComparer.Ordinal);
            _projectTypeNames = names;
            for (int i = 0; i < _docs.Count; i++)
                _docs[i].Editor.SetTypeNames(names);
            RebuildProjectIndex();
        }

        private void ShowProjectProperties()
        {
            if (_project == null) return;
            using (ProjectPropertiesDialog dlg = new ProjectPropertiesDialog(_project))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                _project.Save();
                RefreshExplorer();
                CollectProjectTypeNames();
                RefreshRecentMenu();
            }
        }

        private void AddReference()
        {
            if (_project == null) return;
            using (ReferenceDialog dlg = new ReferenceDialog())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (dlg.Selected.Count == 0) return;
                for (int i = 0; i < dlg.Selected.Count; i++)
                    _project.AddReference(dlg.Selected[i]);
                _project.Save();
                RefreshAnalyzerProject();
                RefreshExplorer();
            }
        }
    }
}
