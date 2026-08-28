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
        /// Read-only output console. While a run/debug target has its stdin
        /// redirected and alive, it becomes an input console too: typing feeds
        /// lines to the child process, paste is allowed (console-style raw
        /// write), Ctrl+C/V/A work. Otherwise everything stays read-only.
        /// </summary>
        private sealed class OutputTextBox : TextBox
        {
            private readonly ToolStripMenuItem _miCopy;
            private readonly ToolStripMenuItem _miPaste;
            private readonly ToolStripMenuItem _miSelectAll;
            private readonly ToolStripMenuItem _miClear;
            private int _mark = -1; // start index of the current input line

            public Func<bool> InputOpen;      // stdin alive?
            public Action<string> LineEntered; // user pressed Enter
            public Action<string> TextPasted;  // console-style pasted text

            public OutputTextBox()
            {
                Multiline = true;
                ReadOnly = true;
                ScrollBars = ScrollBars.Vertical;
                Dock = DockStyle.Fill;
                Font = new Font("Consolas", 9.5f);
                ShortcutsEnabled = true;

                _miCopy = new ToolStripMenuItem("复制");
                _miCopy.Click += delegate { CopySelection(); };
                _miPaste = new ToolStripMenuItem("粘贴");
                _miPaste.Click += delegate { PasteFromClipboard(); };
                _miSelectAll = new ToolStripMenuItem("全选");
                _miSelectAll.Click += delegate { SelectAll(); };
                _miClear = new ToolStripMenuItem("清空");
                _miClear.Click += delegate { ClearAll(); };

                ContextMenuStrip = new ContextMenuStrip();
                ContextMenuStrip.Items.AddRange(new ToolStripItem[]
                {
                    _miCopy, _miPaste, new ToolStripSeparator(), _miSelectAll, _miClear
                });
                ContextMenuStrip.Opening += delegate (object s, System.ComponentModel.CancelEventArgs e)
                {
                    SyncEditable();
                    bool hasClipboard = false;
                    try { hasClipboard = Clipboard.ContainsText(); } catch { }
                    _miCopy.Enabled = SelectionLength > 0;
                    // Paste is only allowed while the target process can read it.
                    _miPaste.Enabled = hasClipboard && Editable;
                    _miSelectAll.Enabled = TextLength > 0 && SelectionLength < TextLength;
                    _miClear.Enabled = TextLength > 0;
                };
            }

            private bool Editable
            {
                get { return InputOpen != null && InputOpen(); }
            }

            public void BeginInputSession()
            {
                _mark = -1;
                SyncEditable();
                SelectionStart = TextLength;
            }

            public void EndInputSession()
            {
                _mark = -1;
                ReadOnly = true;
            }

            /// <summary>Called after output is appended so the mark stays at the end.</summary>
            public void NotifyAppended()
            {
                if (_mark >= 0 && Editable) _mark = Math.Min(_mark, TextLength);
            }

            private void SyncEditable()
            {
                if (Editable)
                {
                    if (ReadOnly) ReadOnly = false;
                    if (_mark < 0 || _mark > TextLength) _mark = TextLength;
                    if (SelectionStart < _mark) SelectionStart = TextLength;
                }
                else if (!ReadOnly)
                {
                    ReadOnly = true;
                    _mark = -1;
                }
            }

            public void CopySelection()
            {
                if (SelectionLength > 0) Copy();
            }

            // Console-style paste: while the child reads stdin, paste echoes into
            // the box and is written to the stream as-is (newlines included).
            public void PasteFromClipboard()
            {
                string t = null;
                try { t = Clipboard.GetText(); } catch { }
                if (string.IsNullOrEmpty(t)) return;
                SyncEditable();
                if (!Editable) return;
                AppendText(t);
                _mark = TextLength;
                if (TextPasted != null) TextPasted(t);
            }

            public void ClearAll()
            {
                Clear();
                _mark = Editable ? 0 : -1;
            }

            private void SubmitLine()
            {
                if (_mark < 0 || _mark > TextLength) _mark = TextLength;
                string line = Text.Substring(_mark);
                AppendText(Environment.NewLine);
                _mark = TextLength;
                if (LineEntered != null) LineEntered(line);
            }

            protected override bool IsInputKey(Keys keyData)
            {
                if (keyData == Keys.Enter || keyData == Keys.Tab) return true;
                return base.IsInputKey(keyData);
            }

            protected override void OnKeyPress(KeyPressEventArgs e)
            {
                SyncEditable();
                if (!Editable) { e.Handled = true; return; }
                if (e.KeyChar == '\r')
                {
                    e.Handled = true;
                    SubmitLine();
                    return;
                }
                // Keep edits inside the current input region (after the mark).
                if (SelectionStart < _mark)
                {
                    SelectionStart = TextLength;
                    SelectionLength = 0;
                }
                else if (SelectionLength > 0 && SelectionStart < _mark + SelectionLength && SelectionStart <= _mark)
                {
                    SelectionStart = TextLength;
                    SelectionLength = 0;
                }
                if (char.IsControl(e.KeyChar))
                {
                    e.Handled = true;
                    return;
                }
                base.OnKeyPress(e);
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                SyncEditable();
                if (keyData == (Keys.Control | Keys.C)) { CopySelection(); return true; }
                if (keyData == (Keys.Control | Keys.V)) { if (Editable) PasteFromClipboard(); return true; }
                if (keyData == (Keys.Control | Keys.A)) { SelectAll(); return true; }
                if (keyData == Keys.Enter && Editable)
                {
                    SubmitLine();
                    return true;
                }
                if (keyData == Keys.Back && Editable)
                {
                    int s = SelectionStart;
                    int l = SelectionLength;
                    if (l > 0 && s < _mark)
                    {
                        SelectionStart = TextLength;
                        SelectionLength = 0;
                        return true;
                    }
                    if (l == 0 && s <= _mark) return true; // protect prior output
                }
                if ((keyData == Keys.Delete) && Editable)
                {
                    int s2 = SelectionStart;
                    int l2 = SelectionLength;
                    if (l2 > 0 && s2 < _mark)
                    {
                        SelectionStart = TextLength;
                        SelectionLength = 0;
                        return true;
                    }
                    if (l2 == 0 && s2 < _mark) return true;
                }
                return base.ProcessCmdKey(ref msg, keyData);
            }
        }

        private void ClearOutput()
        {
            if (_outputBox == null) return;
            try
            {
                if (_outputBox.InvokeRequired)
                {
                    _outputBox.BeginInvoke((MethodInvoker)(delegate { _outputBox.Clear(); }));
                }
                else
                {
                    _outputBox.Clear();
                }
            }
            catch
            {
            }
        }

        private void DoBuild(bool forDebug)
        {
            if (_project == null)
            {
                ShowMessage("请先打开或创建项目。");
                return;
            }
            if (_debugging) return;
            if (_building) return;
            _building = true;
            try
            {
                SaveAllDocuments();
                ClearOutput();
                AppendOutput("== " + (forDebug ? "调试生成" : "生成") + ": " +
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                BuildResult r = BuildService.Build(_project, forDebug);
                ShowErrors(r);
                _lastBuildOk = r.Success;
                if (r.Success)
                {
                    AppendOutput("生成成功: " + r.OutputPath);
                    _statusMsg.Text = "生成成功";
                }
                else
                {
                    AppendOutput("生成失败: 共 " + r.Errors.Count + " 个错误或警告");
                    _statusMsg.Text = "生成失败";
                }
            }
            finally
            {
                _building = false;
            }
        }

        private readonly object _diagLock = new object();
        private Dictionary<string, List<TextEditor.EditorDiagnostic>> _liveDiags =
            new Dictionary<string, List<TextEditor.EditorDiagnostic>>(StringComparer.OrdinalIgnoreCase);
        private List<ErrorItem> _buildErrors = new List<ErrorItem>();

        private void ShowErrors(BuildResult r)
        {
            _buildErrors = new List<ErrorItem>(r.Errors);
            bool any = false;
            for (int i = 0; i < r.Errors.Count; i++)
            {
                if (r.Errors[i].IsError) { any = true; break; }
            }
            RefreshErrorList();
            if (any) _bottomTabs.SelectedTab = _errorPage;
        }

        private void RefreshErrorList()
        {
            if (_errorList == null) return;
            try
            {
                _errorList.BeginUpdate();
                _errorList.Items.Clear();
                var liveSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                lock (_diagLock)
                {
                    foreach (var kvp in _liveDiags)
                    {
                        string file = kvp.Key;
                        for (int i = 0; i < kvp.Value.Count; i++)
                        {
                            TextEditor.EditorDiagnostic d = kvp.Value[i];
                            string rel = _project != null ? _project.ToRelative(file) : System.IO.Path.GetFileName(file);
                            string key = (rel ?? file) + "|" + d.Message;
                            liveSeen.Add(key);
                            AddErrorItem(rel, d.IsError, d.Message, d.Line + 1, d.Column + 1,
                                MakeLiveErrorItem(file, d));
                        }
                    }
                }
                for (int i = 0; i < _buildErrors.Count; i++)
                {
                    ErrorItem e = _buildErrors[i];
                    string rel = e.File != null ? System.IO.Path.GetFileName(e.File) : "";
                    string key = rel + "|" + e.Message;
                    if (liveSeen.Contains(key)) continue;
                    AddErrorItem(rel, e.IsError, e.Message, e.Line, e.Col, e);
                }
                _errorList.EndUpdate();
            }
            catch { }
        }

        private void AddErrorItem(string fileDisplay, bool isError, string message, int line, int col, object tag)
        {
            ListViewItem it = new ListViewItem(isError ? "错误" : "警告");
            it.SubItems.Add(message);
            it.SubItems.Add(fileDisplay);
            it.SubItems.Add(line.ToString());
            it.SubItems.Add(col.ToString());
            it.ForeColor = isError ? ThemeManager.Colors.ErrorText : ThemeManager.Colors.WarningText;
            it.Tag = tag;
            _errorList.Items.Add(it);
        }

        private ErrorItem MakeLiveErrorItem(string file, TextEditor.EditorDiagnostic d)
        {
            return new ErrorItem
            {
                File = file,
                Line = d.Line + 1,
                Col = d.Column + 1,
                IsError = d.IsError,
                Message = d.Message
            };
        }

        private void OnErrorDoubleClick(object sender, EventArgs e)
        {
            if (_errorList.SelectedItems.Count == 0) return;
            ErrorItem err = _errorList.SelectedItems[0].Tag as ErrorItem;
            if (err == null || err.File == null || err.File.Length == 0) return;
            OpenDoc doc = OpenDocument(err.File);
            if (doc == null) return;
            int line = Math.Max(0, err.Line - 1);
            int col = Math.Max(0, err.Col - 1);
            if (line >= doc.Editor.Core.LineCount) line = doc.Editor.Core.LineCount - 1;
            doc.Editor.Core.MoveCaret(line, Math.Min(col, doc.Editor.Core.GetLineLength(line)));
            doc.Editor.FocusCaret();
        }

        private void DoRun()
        {
            if (_project == null)
            {
                ShowMessage("请先打开或创建项目。");
                return;
            }
            if (_project.OutputType == OutputKind.Library)
            {
                ShowMessage("类库项目不能直接运行，可在其他项目中引用其生成的 .dll。");
                return;
            }
            if (_running || _debugging) return;
            ClearOutput();
            if (_settings.BuildOnRun || !File.Exists(_project.OutputAssemblyPath))
            {
                DoBuild(false);
                if (!_lastBuildOk) return;
            }
            if (!File.Exists(_project.OutputAssemblyPath))
            {
                ShowMessage("没有可运行的程序，请先生成。");
                return;
            }
            LaunchProcess(_project.OutputAssemblyPath, false);
        }

        private void LaunchProcess(string exePath, bool isDebug)
        {
            if (_process != null) StopProcess();
            _process = new Process();
            _process.StartInfo = BuildRunProcessStartInfo(exePath, _project.Path, isDebug, _pipeName);
            _process.EnableRaisingEvents = true;
            _process.OutputDataReceived += OnProcessOutput;
            _process.ErrorDataReceived += OnProcessError;
            _process.Exited += OnProcessExited;
            try
            {
                _process.Start();
                _process.BeginOutputReadLine();
                _process.BeginErrorReadLine();
                // The child's stdin stays open so the output console can feed it.
                try { _procStdin = _process.StandardInput; } catch { _procStdin = null; }
                _stdinOpen = _procStdin != null;
                ((OutputTextBox)_outputBox).BeginInputSession();
                _running = true;
                _statusMode.Text = isDebug ? "调试中" : "运行中";
                UpdateDebugUI();
            }
            catch (Exception ex)
            {
                CloseProcStdin();
                try { _process.Dispose(); } catch { }
                _process = null;
                _running = false;
                ShowMessage("无法启动程序: " + ex.Message);
                UpdateDebugUI();
            }
        }

        private System.IO.StreamWriter _procStdin;
        private bool _stdinOpen;

        /// <summary>True while a run/debug target can accept console input.</summary>
        private bool StdinAlive
        {
            get { return _stdinOpen && _procStdin != null && _process != null && _running; }
        }

        private void WriteProcLine(string line)
        {
            try
            {
                if (StdinAlive)
                {
                    _procStdin.WriteLine(line);
                    _procStdin.Flush();
                }
            }
            catch { }
        }

        private void WriteProcRaw(string text)
        {
            try
            {
                if (StdinAlive)
                {
                    _procStdin.Write(text);
                    _procStdin.Flush();
                }
            }
            catch { }
        }

        private void CloseProcStdin()
        {
            try { if (_procStdin != null) _procStdin.Close(); } catch { }
            _procStdin = null;
            _stdinOpen = false;
            OutputTextBox ob = _outputBox as OutputTextBox;
            if (ob != null) ob.EndInputSession();
        }

        internal static ProcessStartInfo BuildRunProcessStartInfo(string exePath, string projectPath, bool isDebug, string pipeName)
        {
            ProcessStartInfo si = new ProcessStartInfo();
            si.FileName = exePath;
            si.UseShellExecute = false;
            si.CreateNoWindow = true;
            si.RedirectStandardOutput = true;
            si.RedirectStandardError = true;
            si.RedirectStandardInput = true;
            try
            {
                si.WorkingDirectory = System.IO.Path.GetDirectoryName(projectPath);
            }
            catch
            {
            }
            if (isDebug && pipeName != null && pipeName.Length > 0)
                si.EnvironmentVariables["QFRAME_DEBUG_PIPE"] = pipeName;
            return si;
        }

        private void OnProcessOutput(object sender, DataReceivedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Data)) return;
            if (_outputBox.InvokeRequired)
            {
                try
                {
                    _outputBox.BeginInvoke((MethodInvoker)(delegate { AppendOutput(e.Data); }));
                }
                catch
                {
                }
            }
            else
            {
                AppendOutput(e.Data);
            }
        }

        private void OnProcessError(object sender, DataReceivedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Data)) return;
            if (_outputBox.InvokeRequired)
            {
                try
                {
                    _outputBox.BeginInvoke((MethodInvoker)(delegate { AppendOutput(e.Data); }));
                }
                catch
                {
                }
            }
            else
            {
                AppendOutput(e.Data);
            }
        }

        private void OnProcessExited(object sender, EventArgs e)
        {
            if (_outputBox.InvokeRequired)
            {
                try
                {
                    _outputBox.BeginInvoke((MethodInvoker)(delegate { HandleProcessExited(); }));
                    return;
                }
                catch
                {
                }
            }
            HandleProcessExited();
        }

        private void HandleProcessExited()
        {
            int code = 0;
            try
            {
                if (_process != null) code = _process.ExitCode;
            }
            catch
            {
            }
            CloseProcStdin();
            _process = null;
            _running = false;
            if (_debugging)
            {
                StopDebugging();
                AppendOutput("== 调试进程已退出，退出码 " + code + " ==");
            }
            else
            {
                AppendOutput("== 进程已退出，退出码 " + code + " ==");
                _statusMsg.Text = "程序已退出";
                _statusMode.Text = "";
            }
            UpdateDebugUI();
        }

        private void StopProcess()
        {
            if (_process == null) return;
            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill();
                    _process.WaitForExit(5000);
                }
            }
            catch
            {
            }
            try { _process.Dispose(); } catch { }
            _process = null;
            _running = false;
            CloseProcStdin();
        }

        private void AppendOutput(string text)
        {
            try
            {
                _outputBox.AppendText(text + Environment.NewLine);
                OutputTextBox ob = _outputBox as OutputTextBox;
                if (ob != null) ob.NotifyAppended();
            }
            catch
            {
            }
        }
    }
}