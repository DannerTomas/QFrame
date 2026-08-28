using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using QFrame.Project;
using QFrame.UI;

namespace QFrame.Tests
{
    internal static class ScreenshotTests
    {
        public static void Run(string outPath)
        {
            string dir = Path.Combine(Path.GetTempPath(), "QFrameTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string source =
                    "using System;\n" +
                    "namespace Demo\n" +
                    "{\n" +
                    "    internal static class Program\n" +
                    "    {\n" +
                    "        private static void Main(string[] args)\n" +
                    "        {\n" +
                    "            Console.WriteLine(\"Hello, QFrame!\");\n" +
                    "            for (int i = 0; i < 3; i++)\n" +
                    "            {\n" +
                    "                Console.WriteLine(i);\n" +
                    "            }\n" +
                    "        }\n" +
                    "    }\n" +
                    "}\n";
                File.WriteAllText(Path.Combine(dir, "Program.cs"), source, Encoding.UTF8);
                Directory.CreateDirectory(Path.Combine(dir, "Models"));
                File.WriteAllText(Path.Combine(dir, "Models", "Calc.cs"),
                    "namespace Demo.Models\n{\n    public static class Calc\n    {\n    }\n}\n", Encoding.UTF8);
                QProject p = new QProject();
                p.Name = "Demo";
                p.Path = Path.Combine(dir, "Demo.qsln");
                p.AssemblyName = "Demo";
                p.RootNamespace = "Demo";
                p.OutputType = OutputKind.Console;
                p.Files.Add("Program.cs");
                p.Files.Add("Models\\Calc.cs");
                p.Save();

                ThemeMode original = ThemeManager.Mode;
                try
                {
                    ThemeManager.Mode = ThemeMode.Dark;
                    using (MainForm form = new MainForm())
                    {
                        form.OpenProjectFile(p.Path);
                        form.Size = new Size(1000, 700);
                        form.StartPosition = FormStartPosition.Manual;
                        form.Location = new Point(0, 0);
                        form.Show();
                        form.BringToFront();
                        for (int i = 0; i < 4; i++)
                        {
                            System.Windows.Forms.Application.DoEvents();
                            form.Refresh();
                        }
                        var fi = typeof(MainForm).GetField("_explorerSplit",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        if (fi != null)
                        {
                            System.Windows.Forms.SplitContainer sc = fi.GetValue(form) as System.Windows.Forms.SplitContainer;
                            if (sc != null)
                            {
                                double ratio = (double)sc.SplitterDistance / form.ClientSize.Width;
                                Program.Check(ratio >= 0.22 && ratio <= 0.28,
                                    "explorer: initial width is ~25% (got " + (ratio * 100).ToString("0.0") + "%)");
                            }
                        }
                        var treeField = typeof(MainForm).GetField("_explorer",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        var menuField = typeof(MainForm).GetMethod("BuildExplorerMenu",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        if (treeField != null && menuField != null)
                        {
                            System.Windows.Forms.TreeView tv = treeField.GetValue(form) as System.Windows.Forms.TreeView;
                            if (tv != null && tv.Nodes.Count > 0 && tv.Nodes[0].Nodes.Count > 0 && tv.Nodes[0].Nodes[0].Nodes.Count > 0)
                            {
                                System.Windows.Forms.TreeNode fileNode = tv.Nodes[0].Nodes[0].Nodes[0];
                                using (System.Windows.Forms.ContextMenuStrip cm = menuField.Invoke(form, new object[] { fileNode }) as System.Windows.Forms.ContextMenuStrip)
                                {
                                    bool hasOpen = false;
                                    bool hasRename = false;
                                    bool hasDelete = false;
                                    foreach (System.Windows.Forms.ToolStripItem it in cm.Items)
                                    {
                                        string t = it.Text;
                                        if (t.IndexOf("打开") >= 0) hasOpen = true;
                                        if (t.IndexOf("重命名") >= 0) hasRename = true;
                                        if (t.IndexOf("删除") >= 0) hasDelete = true;
                                    }
                                    Program.Check(hasOpen && hasRename && hasDelete,
                                        "explorer: file context menu has open/rename/delete");
                                }
                                System.Windows.Forms.TreeNode rootNode = tv.Nodes[0];
                                using (System.Windows.Forms.ContextMenuStrip cm = menuField.Invoke(form, new object[] { rootNode }) as System.Windows.Forms.ContextMenuStrip)
                                {
                                    bool hasProps = false;
                                    bool hasClose = false;
                                    foreach (System.Windows.Forms.ToolStripItem it in cm.Items)
                                    {
                                        if (it.Text.IndexOf("项目属性") >= 0) hasProps = true;
                                        if (it.Text.IndexOf("关闭项目") >= 0) hasClose = true;
                                    }
                                    Program.Check(hasProps && hasClose, "explorer: project context menu has props/close");
                                }
                                System.Windows.Forms.TreeNode refsNode = tv.Nodes[0].Nodes[1];
                                using (System.Windows.Forms.ContextMenuStrip cm = menuField.Invoke(form, new object[] { refsNode }) as System.Windows.Forms.ContextMenuStrip)
                                {
                                    bool hasAdd = false;
                                    foreach (System.Windows.Forms.ToolStripItem it in cm.Items)
                                    {
                                        if (it.Text.IndexOf("添加引用") >= 0) hasAdd = true;
                                    }
                                    Program.Check(hasAdd, "explorer: refs context menu has add reference");
                                }
                                if (tv.Nodes[0].Nodes[1].Nodes.Count > 0)
                                {
                                    System.Windows.Forms.TreeNode refNode = tv.Nodes[0].Nodes[1].Nodes[0];
                                    using (System.Windows.Forms.ContextMenuStrip cm = menuField.Invoke(form, new object[] { refNode }) as System.Windows.Forms.ContextMenuStrip)
                                    {
                                        bool hasRemove = false;
                                        foreach (System.Windows.Forms.ToolStripItem it in cm.Items)
                                        {
                                            if (it.Text.IndexOf("移除引用") >= 0) hasRemove = true;
                                        }
                                        Program.Check(hasRemove, "explorer: reference context menu has remove");
                                    }
                                }
                                if (tv.Nodes[0].Nodes[0].Nodes.Count > 1)
                                {
                                    System.Windows.Forms.TreeNode folderNode = tv.Nodes[0].Nodes[0].Nodes[1];
                                    string ftag = folderNode.Tag as string;
                                    if (ftag != null && ftag.StartsWith("DIR:"))
                                    {
                                        using (System.Windows.Forms.ContextMenuStrip cm = menuField.Invoke(form, new object[] { folderNode }) as System.Windows.Forms.ContextMenuStrip)
                                        {
                                            bool hasNewFile = false;
                                            bool hasNewFolder = false;
                                            foreach (System.Windows.Forms.ToolStripItem it in cm.Items)
                                            {
                                                if (it.Text.IndexOf("新建文件") >= 0) hasNewFile = true;
                                                if (it.Text.IndexOf("新建文件夹") >= 0) hasNewFolder = true;
                                            }
                                            Program.Check(hasNewFile && hasNewFolder,
                                                "explorer: folder context menu has new file/folder");
                                        }
                                        Program.Check(tv.ImageList != null && tv.ImageList.Images.Count >= 5,
                                            "explorer: icon list attached");
                                        if (tv.ImageList != null)
                                        {
                                            System.Windows.Forms.TreeNode rootFile = tv.Nodes[0].Nodes[0].Nodes[0];
                                            Program.Check(rootFile.ImageIndex != folderNode.ImageIndex,
                                                "explorer: file icon differs from folder icon");
                                            Program.Check(folderNode.ImageIndex == 0,
                                                "explorer: folder icon index");
                                            if (tv.Nodes[0].Nodes[1].Nodes.Count > 0)
                                            {
                                                System.Windows.Forms.TreeNode refNodeIcon = tv.Nodes[0].Nodes[1].Nodes[0];
                                                Program.Check(refNodeIcon.ImageIndex == 3,
                                                    "explorer: reference icon index");
                                            }
                                        }
                                        if (folderNode.Nodes.Count > 0)
                                        {
                                            System.Windows.Forms.TreeNode subFile = folderNode.Nodes[0];
                                            using (System.Windows.Forms.ContextMenuStrip cm = menuField.Invoke(form, new object[] { subFile }) as System.Windows.Forms.ContextMenuStrip)
                                            {
                                                bool hasMoveTo = false;
                                                bool hasMoveRoot = false;
                                                foreach (System.Windows.Forms.ToolStripItem it in cm.Items)
                                                {
                                                    if (it.Text.IndexOf("移动到文件夹") >= 0) hasMoveTo = true;
                                                    if (it.Text.IndexOf("移动到根目录") >= 0) hasMoveRoot = true;
                                                }
                                                Program.Check(hasMoveTo && hasMoveRoot,
                                                    "explorer: subfolder file has move to folder/root");
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        var docsField = typeof(MainForm).GetField("_docs",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        if (docsField != null)
                        {
                            var docs = docsField.GetValue(form) as System.Collections.IList;
                            if (docs != null && docs.Count > 0)
                            {
                                object doc = docs[0];
                                var editorProp = doc.GetType().GetField("Editor",
                                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                                if (editorProp != null)
                                {
                                    QFrame.Editor.TextEditor ed = editorProp.GetValue(doc) as QFrame.Editor.TextEditor;
                                    if (ed != null)
                                    {
                                        var editorMenuField = typeof(QFrame.Editor.TextEditor).GetField("_menu",
                                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                                        if (editorMenuField != null)
                                        {
                                            using (System.Windows.Forms.ContextMenuStrip cm = editorMenuField.GetValue(ed) as System.Windows.Forms.ContextMenuStrip)
                                            {
                                                bool hasUndo = false, hasCut = false, hasCopy = false, hasPaste = false;
                                                bool hasDelete = false, hasSelectAll = false, hasFind = false, hasBp = false;
                                                foreach (System.Windows.Forms.ToolStripItem it in cm.Items)
                                                {
                                                    string t = it.Text;
                                                    if (t.IndexOf("撤销") >= 0) hasUndo = true;
                                                    if (t.IndexOf("剪切") >= 0) hasCut = true;
                                                    if (t.IndexOf("复制") >= 0) hasCopy = true;
                                                    if (t.IndexOf("粘贴") >= 0) hasPaste = true;
                                                    if (t.IndexOf("删除") >= 0) hasDelete = true;
                                                    if (t.IndexOf("全选") >= 0) hasSelectAll = true;
                                                    if (t.IndexOf("查找") >= 0) hasFind = true;
                                                    if (t.IndexOf("断点") >= 0) hasBp = true;
                                                }
                                                Program.Check(hasUndo && hasCut && hasCopy && hasPaste &&
                                                    hasDelete && hasSelectAll && hasFind && hasBp,
                                                    "editor: context menu has all commands");
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        var toolbarField = typeof(MainForm).GetField("_toolbar",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        if (toolbarField != null)
                        {
                            System.Windows.Forms.ToolStrip ts = toolbarField.GetValue(form) as System.Windows.Forms.ToolStrip;
                            if (ts != null && ts.Items.Count > 0)
                            {
                                int withIcon = 0;
                                int withText = 0;
                                foreach (System.Windows.Forms.ToolStripItem it in ts.Items)
                                {
                                    System.Windows.Forms.ToolStripButton b = it as System.Windows.Forms.ToolStripButton;
                                    if (b == null) continue;
                                    withText++;
                                    if (b.DisplayStyle == System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText && b.Image != null)
                                        withIcon++;
                                }
                                Program.Check(withText >= 14, "toolbar: has all buttons (got " + withText + ")");
                                Program.Check(withText > 0 && withIcon == withText,
                                    "toolbar: every button has an icon (" + withIcon + "/" + withText + ")");
                            }
                        }
                        string[] listNames = { "_errorList", "_localsList", "_stackList" };
                        for (int li = 0; li < listNames.Length; li++)
                        {
                            var listField = typeof(MainForm).GetField(listNames[li],
                                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                            if (listField == null) continue;
                            System.Windows.Forms.ListView lv = listField.GetValue(form) as System.Windows.Forms.ListView;
                            if (lv == null || lv.ContextMenuStrip == null) continue;
                            bool hasCopy = false, hasCopyAll = false, hasSelectAll = false;
                            foreach (System.Windows.Forms.ToolStripItem it in lv.ContextMenuStrip.Items)
                            {
                                if (it.Text == "复制") hasCopy = true;
                                if (it.Text == "复制全部") hasCopyAll = true;
                                if (it.Text == "全选") hasSelectAll = true;
                            }
                            Program.Check(hasCopy && hasCopyAll && hasSelectAll,
                                "listmenu: " + listNames[li] + " has copy menu");
                        }
                        System.Windows.Forms.MenuStrip ms = form.MainMenuStrip;
                        if (ms != null && ms.Items.Count >= 6)
                        {
                            string[] texts = new string[ms.Items.Count];
                            for (int i = 0; i < ms.Items.Count; i++) texts[i] = ms.Items[i].Text;
                            Program.Check(texts[0] == "文件(&F)" && texts[1] == "编辑(&E)",
                                "menubar: file before edit (got " + texts[0] + "," + texts[1] + ")");
                            bool hasTools = false, hasSettings = false, hasHelp = false, hasAbout = false;
                            foreach (System.Windows.Forms.ToolStripItem it in ms.Items)
                            {
                                System.Windows.Forms.ToolStripMenuItem mi = it as System.Windows.Forms.ToolStripMenuItem;
                                if (mi == null) continue;
                                if (mi.Text.IndexOf("工具") >= 0)
                                {
                                    hasTools = true;
                                    foreach (System.Windows.Forms.ToolStripItem sub in mi.DropDownItems)
                                        if (sub.Text.IndexOf("程序设置") >= 0) hasSettings = true;
                                }
                                if (mi.Text.IndexOf("帮助") >= 0)
                                {
                                    hasHelp = true;
                                    foreach (System.Windows.Forms.ToolStripItem sub in mi.DropDownItems)
                                        if (sub.Text.IndexOf("关于") >= 0) hasAbout = true;
                                }
                            }
                            Program.Check(hasTools && hasSettings,
                                "menubar: tools menu has settings entry");
                            Program.Check(hasHelp && hasAbout,
                                "menubar: help menu has about entry");
                        }
                        if (ms != null)
                        {
                            System.Windows.Forms.ToolStrip ts2 = toolbarField != null
                                ? toolbarField.GetValue(form) as System.Windows.Forms.ToolStrip : null;
                            if (ts2 != null)
                            {
                                Program.Check(ms.Top < ts2.Top,
                                    "menubar: menu row above toolbar (menu.Top=" + ms.Top + " toolbar.Top=" + ts2.Top + ")");
                            }
                        }
                        Capture(form.Handle, outPath);
                        form.Close();
                    }
                }
                finally
                {
                    ThemeManager.Mode = original;
                }
                Program.Check(File.Exists(outPath) && new FileInfo(outPath).Length > 1000,
                    "screenshot: saved " + outPath);
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void Capture(IntPtr hwnd, string path)
        {
            NativeMethods.RECT rc;
            NativeMethods.GetWindowRect(hwnd, out rc);
            int w = rc.Right - rc.Left;
            int h = rc.Bottom - rc.Top;
            if (w <= 0 || h <= 0) w = 1000; if (h <= 0) h = 700;
            using (Bitmap bmp = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    NativeMethods.PrintWindow(hwnd, hdc, 0);
                    g.ReleaseHdc(hdc);
                }
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}