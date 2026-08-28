using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;
using QFrame.Compiler;
using QFrame.Project;
using QFrame.Queen;

namespace QFrame
{
    public sealed partial class MainForm : Form
    {
        private void ShowInExplorer(string path)
        {
            try
            {
                if (_project != null && !System.IO.Path.IsPathRooted(path))
                    path = _project.FullFileName(path);
                if (!System.IO.File.Exists(path) && !System.IO.Directory.Exists(path)) return;
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法打开资源管理器:\n" + ex.Message, "QFrame",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private string BuildQueenProjectInfo()
        {
            if (_project == null) return "（当前未打开项目）";
            StringBuilder sb = new StringBuilder(512);
            sb.Append("项目名称：").AppendLine(_project.Name);
            sb.Append("输出类型：").AppendLine(_project.HasMain ? "控制台应用" : "类库");
            sb.Append("根命名空间：").AppendLine(string.IsNullOrEmpty(_project.RootNamespace) ? "(未设置)" : _project.RootNamespace);
            sb.Append("源码文件 ").Append(_project.Files.Count).AppendLine(" 个：");
            foreach (string f in _project.Files)
                sb.AppendLine("- " + f);
            return sb.ToString();
        }

        private string BuildQueenCurrentFile()
        {
            OpenDoc doc = ActiveDoc;
            if (doc == null || doc.Editor == null) return "";
            string name = Path.GetFileName(doc.FileName);
            return "--- " + name + " ---\n" + doc.Editor.Text;
        }

        private void ReloadOpenedDocument(string fullPath)
        {
            OpenDoc doc = FindDoc(fullPath);
            if (doc == null || doc.Editor == null) return;
            try
            {
                doc.Editor.Text = File.ReadAllText(doc.FileName, Encoding.UTF8);
            }
            catch
            {
            }
            _docTabs.SelectedTab = doc.Page;
        }

        private void ApplyQueenChange(QueenFileChange fc)
        {
            if (fc == null || fc.Path == null || fc.Path.Length == 0) return;
            try
            {
                string full = Path.GetFullPath(Path.Combine(_project.ProjectDirectory, fc.Path.Replace('/', '\\')));
                if (!full.StartsWith(Path.GetFullPath(_project.ProjectDirectory), StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("路径越出项目目录，已拒绝：" + fc.Path, "Queen",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (fc.Delete)
                {
                    CloseDocFile(full);
                    if (File.Exists(full)) File.Delete(full);
                    _project.Files.Remove(_project.ToRelative(full));
                    RefreshExplorer();
                    AppendOutput("[Queen] 已删除文件: " + fc.Path);
                    return;
                }
                if (fc.Edit)
                {
                    ApplyQueenEdit(full, fc);
                    return;
                }
                string dir = Path.GetDirectoryName(full);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(full, fc.Content, new UTF8Encoding(false));
                string rel = _project.ToRelative(full);
                if (!_project.Files.Contains(rel))
                {
                    _project.Files.Add(rel);
                    _projectIndexDirty = true;
                }
                if (FindDoc(full) != null)
                    ReloadOpenedDocument(full);
                else
                    OpenDocument(full);
                RefreshExplorer();
                AppendOutput("[Queen] 已写入文件: " + rel + " (" + fc.Content.Length + " 字符)");
            }
            catch (Exception ex)
            {
                MessageBox.Show("应用 Queen 的修改失败:\n" + ex.Message, "Queen",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyQueenEdit(string full, QueenFileChange fc)
        {
            if (!File.Exists(full))
            {
                MessageBox.Show("无法编辑不存在的文件（请改用 @@FILE 创建）：" + fc.Path, "Queen",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string content = File.ReadAllText(full, Encoding.UTF8);
            string search = fc.Search ?? "";
            if (search.Length == 0)
            {
                File.WriteAllText(full, fc.Replace ?? "", new UTF8Encoding(false));
                AppendOutput("[Queen] 已整体替换文件: " + fc.Path);
            }
            else
            {
                int idx = content.IndexOf(search, StringComparison.Ordinal);
                if (idx < 0)
                {
                    MessageBox.Show("未在当前文件中找到要替换的内容，已跳过编辑：" + fc.Path, "Queen",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string updated = content.Substring(0, idx) + (fc.Replace ?? "")
                    + content.Substring(idx + search.Length);
                File.WriteAllText(full, updated, new UTF8Encoding(false));
                AppendOutput("[Queen] 已应用增量编辑: " + fc.Path);
            }
            if (FindDoc(full) != null)
                ReloadOpenedDocument(full);
            else
                OpenDocument(full);
            RefreshExplorer();
        }

        private void QueenRunAndReport(QueenRunMode mode)
        {
            try
            {
                if (_project == null)
                {
                    if (_queen != null) _queen.AppendRunResult("(未打开项目，无法编译运行。)");
                    return;
                }
                SaveAllDocuments();
                BuildResult r = BuildService.Build(_project, false);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("【编译结果】" + (r.Success ? "成功" : "失败") + "，共 " + r.Errors.Count + " 条。");
                for (int i = 0; i < r.Errors.Count; i++)
                {
                    ErrorItem e = r.Errors[i];
                    sb.AppendLine((e.IsError ? "错误" : "警告") + ": " + e.Message
                        + " (" + Path.GetFileName(e.File) + ":" + e.Line + ")");
                }
                if (!r.Success)
                {
                    if (_queen != null) _queen.AppendRunResult(sb.ToString());
                    return;
                }
                if (mode == QueenRunMode.Build)
                {
                    sb.AppendLine("（已按 @@BUILD 仅编译，未运行程序。）");
                    if (_queen != null) _queen.AppendRunResult(sb.ToString());
                    return;
                }
                if (_project.OutputType == OutputKind.Library)
                {
                    sb.AppendLine("（类库项目，无可执行输出，已跳过运行。）");
                    if (_queen != null) _queen.AppendRunResult(sb.ToString());
                    return;
                }
                string exe = _project.OutputAssemblyPath;
                if (!File.Exists(exe))
                {
                    sb.AppendLine("未找到生成的程序：" + exe);
                    if (_queen != null) _queen.AppendRunResult(sb.ToString());
                    return;
                }
                int code;
                string stdout, stderr;
                try
                {
                    code = RunCapture(exe, Path.GetDirectoryName(_project.Path), out stdout, out stderr, 20000);
                }
                catch (Exception ex)
                {
                    sb.AppendLine("运行失败：" + ex.Message);
                    if (_queen != null) _queen.AppendRunResult(sb.ToString());
                    return;
                }
                sb.AppendLine();
                string runLabel = (mode == QueenRunMode.Debug) ? "【调试运行 stdout】" : "【运行输出 stdout】";
                sb.AppendLine(runLabel);
                sb.AppendLine(string.IsNullOrEmpty(stdout) ? "(无)" : stdout);
                if (!string.IsNullOrEmpty(stderr))
                {
                    sb.AppendLine(mode == QueenRunMode.Debug ? "【异常/标准错误 stderr】" : "【标准错误 stderr】");
                    sb.AppendLine(stderr);
                }
                sb.AppendLine("退出码: " + code);
                if (mode == QueenRunMode.Debug && code != 0)
                    sb.AppendLine("（进程非正常退出，上方 stderr 通常包含异常类型、消息与调用栈，请据此定位运行时问题。）");
                if (_queen != null) _queen.AppendRunResult(sb.ToString());
            }
            catch (Exception ex)
            {
                try { if (_queen != null) _queen.AppendRunResult("编译/运行过程出错：" + ex.Message); } catch { }
            }
        }

        private static int RunCapture(string exe, string workDir, out string stdout, out string stderr, int timeoutMs)
        {
            stdout = "";
            stderr = "";
            using (Process p = new Process())
            {
                ProcessStartInfo si = new ProcessStartInfo();
                si.FileName = exe;
                si.UseShellExecute = false;
                si.CreateNoWindow = true;
                si.RedirectStandardOutput = true;
                si.RedirectStandardError = true;
                si.RedirectStandardInput = true;
                if (workDir != null && workDir.Length > 0)
                {
                    try { si.WorkingDirectory = workDir; } catch { }
                }
                p.StartInfo = si;
                StringBuilder outB = new StringBuilder();
                StringBuilder errB = new StringBuilder();
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data != null) outB.AppendLine(e.Data);
                };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data != null) errB.AppendLine(e.Data);
                };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    stdout = outB.ToString();
                    stderr = errB.ToString() + "\n[运行超时，已强制结束]";
                    return -1;
                }
                p.WaitForExit();
                stdout = outB.ToString();
                stderr = errB.ToString();
                return p.ExitCode;
            }
        }
    }
}
