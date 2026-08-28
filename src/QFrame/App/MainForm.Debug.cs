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
        private void DoDebug()
        {
            if (_project == null)
            {
                ShowMessage("请先打开或创建项目。");
                return;
            }
            if (_project.OutputType == OutputKind.Library)
            {
                ShowMessage("类库项目不能直接调试，可在其他项目中引用其生成的 .dll。");
                return;
            }
            if (_debugging || _running) return;
            SaveAllDocuments();
            DoBuild(true);
            if (!_lastBuildOk) return;
            _pipeName = "QFrameDebug_" + Guid.NewGuid().ToString("N");
            _session = new DebugSession();
            _session.Hit += OnDebugHit;
            _session.Ready += OnDebugReady;
            _session.Disconnected += OnDebugDisconnected;
            _sessionReady = false;
            _session.Start(_pipeName);
            LaunchProcess(_project.DebugOutputAssemblyPath, true);
            _debugging = true;
            _debugPaused = false;
            SetEditingEnabled(false);
            AppendOutput("== 开始调试 ==");
            UpdateDebugUI();
        }

        private void OnDebugReady()
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((MethodInvoker)(delegate { OnDebugReady(); })); }
                catch { }
                return;
            }
            _sessionReady = true;
            if (_session == null) return;
            _session.SendBreakpoints(CollectBreakpoints());
        }

        private void OnDebugHit(int fileId, int line, int depth, DebugLocals locals)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((MethodInvoker)(delegate { OnDebugHit(fileId, line, depth, locals); })); }
                catch { }
                return;
            }
            HandleDebugHit(fileId, line, depth, locals);
        }

        private void OnDebugDisconnected()
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((MethodInvoker)(delegate { OnDebugDisconnected(); })); }
                catch { }
                return;
            }
            if (_session != null)
            {
                try { _session.Dispose(); } catch { }
                _session = null;
            }
            _sessionReady = false;
            _debugging = false;
            _debugPaused = false;
            SetEditingEnabled(true);
            for (int i = 0; i < _docs.Count; i++)
                _docs[i].Editor.ClearDebugState();
            _statusMode.Text = "";
            UpdateDebugUI();
            AppendOutput("== 调试会话已结束 ==");
        }

        private void HandleDebugHit(int fileId, int line, int depth, DebugLocals locals)
        {
            if (_project == null) return;
            if (fileId < 0 || fileId >= _project.Files.Count) return;
            _debugPaused = true;
            _sessionReady = true;
            _stackList.Items.Clear();
            ListViewItem si = new ListViewItem(depth.ToString());
            si.SubItems.Add(_project.Files[fileId] + ":" + line);
            _stackList.Items.Add(si);
            _localsList.Items.Clear();
            for (int i = 0; i < locals.Items.Count; i++)
            {
                KeyValuePair<string, string> kv = locals.Items[i];
                ListViewItem li = new ListViewItem(kv.Key);
                li.SubItems.Add(kv.Value);
                _localsList.Items.Add(li);
            }
            OpenDoc doc = OpenDocument(_project.FullFileName(_project.Files[fileId]));
            if (doc != null)
            {
                int zeroLine = line - 1;
                doc.Editor.DebugLine = zeroLine;
                _docTabs.SelectedTab = doc.Page;
                _statusMsg.Text = "命中断点: " + System.IO.Path.GetFileName(doc.FileName) + ":" + line;
            }
            _statusMode.Text = "已暂停";
            UpdateDebugUI();
        }

        private string[] CollectBreakpoints()
        {
            List<string> result = new List<string>();
            if (_project == null) return result.ToArray();
            for (int i = 0; i < _docs.Count; i++)
            {
                int fileId = _project.Files.IndexOf(_project.ToRelative(_docs[i].FileName));
                if (fileId < 0) continue;
                int[] bps = _docs[i].Editor.GetBreakpointArray();
                for (int b = 0; b < bps.Length; b++)
                    result.Add(fileId + ":" + (bps[b] + 1));
            }
            return result.ToArray();
        }

        private void ContinueDebug()
        {
            if (_session == null || !_sessionReady) return;
            _session.Continue(CollectBreakpoints());
            _debugPaused = false;
            _statusMode.Text = "调试中";
            UpdateDebugUI();
        }

        private void StepDebug(int mode)
        {
            if (_session == null || !_sessionReady) return;
            if (mode == 1) _session.StepOver(CollectBreakpoints());
            else if (mode == 2) _session.StepInto(CollectBreakpoints());
            else _session.StepOut(CollectBreakpoints());
            _debugPaused = false;
            _statusMode.Text = "调试中";
            UpdateDebugUI();
        }

        private void StopDebugging()
        {
            if (_session != null)
            {
                try { _session.Stop(); } catch { }
                try { _session.Dispose(); } catch { }
                _session = null;
            }
            _sessionReady = false;
            _debugging = false;
            _debugPaused = false;
            StopProcess();
            SetEditingEnabled(true);
            for (int i = 0; i < _docs.Count; i++)
                _docs[i].Editor.ClearDebugState();
            _localsList.Items.Clear();
            _stackList.Items.Clear();
            _statusMode.Text = "";
            UpdateDebugUI();
            AppendOutput("== 调试已停止 ==");
        }

        private void SetEditingEnabled(bool enabled)
        {
            for (int i = 0; i < _docs.Count; i++)
                _docs[i].Editor.AcceptingInput = enabled;
        }

        private void UpdateDebugUI()
        {
            bool hasProject = _project != null;
            bool hasDoc = ActiveEditor != null;
            bool busy = _running || _debugging;
            bool canStep = _debugging && _debugPaused;
            bool canRun = hasProject && _project.OutputType != OutputKind.Library;

            if (_miBuild != null)
            {
                _miBuild.Enabled = hasProject && !busy;
                _miRun.Enabled = canRun && !busy;
                _miStartDebug.Enabled = canRun && !busy;
                _miStopDebug.Enabled = busy;
                _miContinue.Enabled = canStep;
                _miStepOver.Enabled = canStep;
                _miStepInto.Enabled = canStep;
                _miStepOut.Enabled = canStep;
                _miToggleBreakpoint.Enabled = hasDoc && !busy;
                _miSave.Enabled = hasDoc;
                _miSaveAll.Enabled = _docs.Count > 0;
                _miUndo.Enabled = hasDoc;
                _miRedo.Enabled = hasDoc;
                _miCut.Enabled = hasDoc;
                _miCopy.Enabled = hasDoc;
                _miPaste.Enabled = hasDoc;
                _miSelectAll.Enabled = hasDoc;
                _miFind.Enabled = hasDoc;
                _miReplace.Enabled = hasDoc;
                _miCloseProject.Enabled = hasProject;
                _miNewFile.Enabled = hasProject;
                _miOpenFile.Enabled = true;
                _miProjectProps.Enabled = hasProject;
                _miAddReference.Enabled = hasProject;
            }
            if (_tbBuild != null)
            {
                _tbBuild.Enabled = hasProject && !busy;
                _tbRun.Enabled = canRun && !busy;
                _tbDebug.Enabled = canRun && !busy;
                _tbStop.Enabled = busy;
                _tbContinue.Enabled = canStep;
                _tbStepOver.Enabled = canStep;
                _tbStepInto.Enabled = canStep;
                _tbStepOut.Enabled = canStep;
                _tbSave.Enabled = hasDoc;
                _tbSaveAll.Enabled = _docs.Count > 0;
                _tbUndo.Enabled = hasDoc;
                _tbRedo.Enabled = hasDoc;
            }
            if (_miViewExplorer != null)
            {
                _miViewExplorer.Checked = !_explorerSplit.Panel1Collapsed;
                _miViewOutput.Checked = _bottomTabs.TabPages.Contains(_outputPage);
                _miViewErrors.Checked = _bottomTabs.TabPages.Contains(_errorPage);
                _miViewLocals.Checked = _bottomTabs.TabPages.Contains(_localsPage);
                _miViewStack.Checked = _bottomTabs.TabPages.Contains(_stackPage);
            }
        }
    }
}