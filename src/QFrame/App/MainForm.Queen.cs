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
                // Setting Text raises TextChanged and marks the buffer dirty;
                // the reloaded content matches disk, so clear that flag.
                doc.Editor.MarkSaved();
                UpdateTabTitle(doc.Editor);
            }
            catch
            {
            }
            _docTabs.SelectedTab = doc.Page;
        }

        private void ApplyQueenChange(QueenFileChange fc)
        {
            if (fc == null || fc.Path == null || fc.Path.Length == 0) return;
            if (_project == null)
            {
                MessageBox.Show("当前未打开项目，无法应用 Queen 的修改。", "Queen",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                string full = QueenPath.ResolveInProject(_project.ProjectDirectory, fc.Path);
                if (full == null)
                {
                    MessageBox.Show("路径越出项目目录，已拒绝：" + fc.Path, "Queen",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (QueenPath.IsProjectFile(_project.Path, full))
                {
                    MessageBox.Show("不允许 Queen 修改项目文件本身：" + fc.Path, "Queen",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (fc.Delete)
                {
                    CloseDocFile(full);
                    if (File.Exists(full)) File.Delete(full);
                    _project.RemoveFile(_project.ToRelative(full));
                    RefreshExplorer();
                    AppendOutput("[Queen] 已删除文件: " + fc.Path);
                    AfterQueenFilesChanged();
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
                _project.AddFile(rel);
                if (FindDoc(full) != null)
                    ReloadOpenedDocument(full);
                else
                    OpenDocument(full);
                RefreshExplorer();
                AppendOutput("[Queen] 已写入文件: " + rel + " (" + fc.Content.Length + " 字符)");
                AfterQueenFilesChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show("应用 Queen 的修改失败:\n" + ex.Message, "Queen",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private bool _queenAnalyzerRefreshPending;

        // Persist agent file changes and refresh both the fast project index
        // and the Roslyn workspace, so new/removed files are visible to
        // completion/diagnostics immediately and survive a project reload.
        // Refreshes are coalesced: a turn may apply many files in one loop,
        // and starting a Roslyn workspace rebuild per file would run several
        // SetProject calls concurrently on the same analyzer.
        private void AfterQueenFilesChanged()
        {
            if (_project == null) return;
            _projectIndexDirty = true;
            try { _project.Save(); } catch { }
            if (_queenAnalyzerRefreshPending) return;
            _queenAnalyzerRefreshPending = true;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    _queenAnalyzerRefreshPending = false;
                    if (IsDisposed) return;
                    RefreshAnalyzerProject();
                }));
            }
            catch
            {
                _queenAnalyzerRefreshPending = false;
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
            string updated;
            string error;
            if (!QueenEdit.Apply(content, search, fc.Replace ?? "", out updated, out error))
            {
                MessageBox.Show(error + "，已跳过编辑：" + fc.Path, "Queen",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            File.WriteAllText(full, updated, new UTF8Encoding(false));
            AppendOutput(search.Length == 0
                ? "[Queen] 已整体替换文件: " + fc.Path
                : "[Queen] 已应用增量编辑: " + fc.Path);
            if (FindDoc(full) != null)
                ReloadOpenedDocument(full);
            else
                OpenDocument(full);
            _project.AddFile(_project.ToRelative(full));
            RefreshExplorer();
            AfterQueenFilesChanged();
        }

        private const int MaxRunCaptureChars = 512 * 1024;

        private static void AppendCapped(StringBuilder sb, string line)
        {
            if (sb.Length >= MaxRunCaptureChars) return;
            if (line.Length + 2 > MaxRunCaptureChars - sb.Length)
            {
                sb.AppendLine("[输出过长，已截断]");
                return;
            }
            sb.AppendLine(line);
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
                    if (e.Data != null) AppendCapped(outB, e.Data);
                };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data != null) AppendCapped(errB, e.Data);
                };
                p.Start();
                // Non-interactive agent run: close stdin so Console.ReadLine()
                // and friends see EOF instead of blocking until the timeout.
                try { p.StandardInput.Close(); } catch { }
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    try { p.WaitForExit(2000); } catch { }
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
