using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using QFrame.Compiler;
using QFrame.Debugger;
using QFrame.Editor;
using QFrame.IntelliSense;
using QFrame.Project;
using QFrame.Queen;
using QFrame.UI;

namespace QFrame
{
    public sealed partial class MainForm : Form
    {
        /// <summary>Closes the completion popup when the user clicks anywhere outside it.</summary>
        /// <remarks>
        /// A WinForms <see cref="IMessageFilter"/> is insufficient here: the code
        /// editor is WPF (AvalonEdit), whose mouse input is routed through the
        /// WPF Dispatcher and never reaches the WinForms message filter. A
        /// low-level mouse hook (WH_MOUSE_LL) sees every mouse button press
        /// regardless of which control / framework owns the target window.
        /// </remarks>
        /// <summary>Closes the completion popup when the user clicks outside it.</summary>
        /// <remarks>
        /// Two cooperating, non-system-wide mechanisms:
        ///  - A WinForms <see cref="IMessageFilter"/> catches clicks on WinForms
        ///    controls (toolbars, output pane, status bar, menus, …).
        ///  - A WPF class handler on UIElement.PreviewMouseDown catches clicks on
        ///    the WPF editor (AvalonEdit) and any other WPF content, whose mouse
        ///    messages never reach the WinForms message filter.
        /// A low-level (WH_MOUSE_LL) hook was deliberately avoided: its callback
        /// runs on the UI thread and, while that thread is busy, freezes the
        /// mouse system-wide — exactly the symptom we must not reintroduce.
        /// </remarks>
        private sealed class PopupDismissFilter : IMessageFilter
        {
            private readonly MainForm _owner;

            public PopupDismissFilter(MainForm owner) { _owner = owner; }

            public bool PreFilterMessage(ref Message m)
            {
                const int WM_LBUTTONDOWN = 0x0201;
                const int WM_RBUTTONDOWN = 0x0204;
                if (m.Msg != WM_LBUTTONDOWN && m.Msg != WM_RBUTTONDOWN) return false;
                CompletionPopup pop = _owner._completionPopup;
                if (pop == null || !pop.IsOpen) return false;
                try
                {
                    if (!pop.Bounds.Contains(Control.MousePosition))
                        pop.HidePopup();
                }
                catch { }
                return false; // never swallow the click
            }
        }

        private void OnWpfPreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            try
            {
                if (_completionPopup != null && _completionPopup.IsOpen)
                    _completionPopup.HidePopup();
            }
            catch { }
        }

        private PopupDismissFilter _popupDismissFilter;

        private sealed class OpenDoc
        {
            public string FileName;
            public TextEditor Editor;
            public TabPage Page;
        }

        private readonly AppSettings _settings = AppSettings.Load();
        private readonly List<OpenDoc> _docs = new List<OpenDoc>();
        private readonly CompletionPopup _completionPopup = new CompletionPopup();
        private readonly RoslynAnalyzer _roslyn = new RoslynAnalyzer();
        private Timer _analyzeTimer;
        private TextEditor _analyzeTarget;
        private string _analyzeFile = "";
        private CompletionResult _lastCompletionResult;
        private int _lastCompletionLine = -1;
        private int _lastCompletionCol = -1;
        private DateTime _completionSuppressUntil = DateTime.MinValue;
        private Timer _completionTimer;
        private QProject _project;
        private List<string> _projectTypeNames = new List<string>();
        private ProjectIndex _projectIndex;
        private bool _projectIndexDirty;
        private int _analyzerGen;
        private bool _analyzerBusy;
        private Timer _viewSaveTimer;
        private bool _viewReady;
        private bool _building;
        private bool _running;
        private bool _debugging;
        private bool _debugPaused;
        private bool _sessionReady;
        private bool _lastBuildOk;
        private Process _process;
        private DebugSession _session;
        private string _pipeName = "";

        private SplitContainer _explorerSplit;
        private SplitContainer _mainSplit;
        private SplitContainer _rootSplit;
        private QueenPanel _queen;
        internal static QFrame.UI.ILoadProgress LoadReporter = null;
        private TreeView _explorer;
        private ImageList _explorerIcons;
        private TabControl _docTabs;
        private TabControl _bottomTabs;
        private TextBox _outputBox;
        private ListView _errorList;
        private ListView _localsList;
        private ListView _stackList;
        private TabPage _outputPage;
        private TabPage _errorPage;
        private TabPage _localsPage;
        private TabPage _stackPage;
        private ToolStripStatusLabel _statusCaret;
        private ToolStripStatusLabel _statusMode;
        private ToolStripStatusLabel _statusMsg;

        private ToolStripMenuItem _miNewProject;
        private ToolStripMenuItem _miOpenProject;
        private ToolStripMenuItem _miCloseProject;
        private ToolStripMenuItem _miNewFile;
        private ToolStripMenuItem _miOpenFile;
        private ToolStripMenuItem _miSave;
        private ToolStripMenuItem _miSaveAll;
        private ToolStripMenuItem _miRecent;
        private ToolStripMenuItem _miExit;
        private ToolStripMenuItem _miUndo;
        private ToolStripMenuItem _miRedo;
        private ToolStripMenuItem _miCut;
        private ToolStripMenuItem _miCopy;
        private ToolStripMenuItem _miPaste;
        private ToolStripMenuItem _miSelectAll;
        private ToolStripMenuItem _miFind;
        private ToolStripMenuItem _miReplace;
        private ToolStripMenuItem _miBuild;
        private ToolStripMenuItem _miRebuild;
        private ToolStripMenuItem _miProjectProps;
        private ToolStripMenuItem _miAddReference;
        private ToolStripMenuItem _miRun;
        private ToolStripMenuItem _miStartDebug;
        private ToolStripMenuItem _miStopDebug;
        private ToolStripMenuItem _miContinue;
        private ToolStripMenuItem _miStepOver;
        private ToolStripMenuItem _miStepInto;
        private ToolStripMenuItem _miStepOut;
        private ToolStripMenuItem _miToggleBreakpoint;
        private ToolStripMenuItem _miViewExplorer;
        private ToolStripMenuItem _miViewQueen;
        private ToolStripMenuItem _miViewOutput;
        private ToolStripMenuItem _miViewErrors;
        private ToolStripMenuItem _miViewLocals;
        private ToolStripMenuItem _miViewStack;
        private ToolStripMenuItem _miSettings;
        private ToolStripMenuItem _miAbout;

        private ToolStripButton _tbSave;
        private ToolStripButton _tbSaveAll;
        private ToolStripButton _tbBuild;
        private ToolStripButton _tbRun;
        private ToolStripButton _tbDebug;
        private ToolStripButton _tbStop;
        private ToolStripButton _tbContinue;
        private ToolStripButton _tbStepOver;
        private ToolStripButton _tbStepInto;
        private ToolStripButton _tbStepOut;
        private ToolStripButton _tbUndo;
        private ToolStripButton _tbRedo;
        private ImageList _toolbarIcons;
        private StatusStrip _statusStrip;
        private ToolStrip _toolbar;

        private static void ReportLoad(int percent, string text)
        {
            if (LoadReporter != null)
            {
                try { LoadReporter.Set(percent, text); } catch { }
            }
            try { Application.DoEvents(); } catch { }
        }

        private void BringToForeground()
        {
            IntPtr hwnd = this.Handle;
            if (!this.Visible) return;
            try
            {
                // SW_RESTORE (9) would demote a maximized window back to
                // normal — only restore when actually minimized.
                if (NativeMethods.IsIconic(hwnd))
                    NativeMethods.ShowWindow(hwnd, 9);
                IntPtr fg = NativeMethods.GetForegroundWindow();
                uint fgThread = NativeMethods.GetWindowThreadProcessId(fg, IntPtr.Zero);
                uint curThread = NativeMethods.GetCurrentThreadId();
                bool attached = false;
                if (fgThread != 0 && fgThread != curThread)
                    attached = NativeMethods.AttachThreadInput(fgThread, curThread, true);
                NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE);
                NativeMethods.SetForegroundWindow(hwnd);
                NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_NOTOPMOST, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE);
                if (attached) NativeMethods.AttachThreadInput(fgThread, curThread, false);
            }
            catch { }
        }

        private static class NativeMethods
        {
            public const int SWP_NOMOVE = 0x0001;
            public const int SWP_NOSIZE = 0x0002;
            public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
            public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

            [DllImport("user32.dll")]
            public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
            [DllImport("user32.dll")]
            public static extern bool IsIconic(IntPtr hWnd);
            [DllImport("user32.dll")]
            public static extern IntPtr GetForegroundWindow();
            [DllImport("user32.dll")]
            public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);
            [DllImport("user32.dll")]
            public static extern uint GetCurrentThreadId();
            [DllImport("user32.dll")]
            public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
            [DllImport("user32.dll")]
            public static extern bool SetForegroundWindow(IntPtr hWnd);
            [DllImport("user32.dll")]
            public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        }

        public MainForm()
        {
            Text = "QFrame 开发系统";
            ClientSize = new Size(1150, 720);
            Font = new Font("Microsoft YaHei UI", 9f);
            MinimumSize = new Size(800, 500);
            ReportLoad(10, "正在初始化…");
            ThemeManager.Changed += OnThemeChanged;
            ThemeManager.Mode = _settings.Theme;
            BuildLayout();
            ReportLoad(45, "构建主界面…");
            BuildToolbarIcons();
            BuildToolbar();
            BuildMenus();
            BuildStatusStrip();
            ReportLoad(75, "加载菜单与工具栏…");
            _completionPopup.Owner = this;
            _completionPopup.ItemAccepted += OnPopupAccepted;
            _completionPopup.RequestFocusEditor += delegate
            {
                OpenDoc d = ActiveDoc;
                if (d != null && d.Editor != null) d.Editor.FocusCaret();
            };
            _completionTimer = new Timer();
            _completionTimer.Interval = 350;
            _completionTimer.Tick += delegate
            {
                _completionTimer.Stop(); // one-shot: prevents show/hide loops
                ShowCompletion(false);
            };
            // Dismiss the completion popup on a click anywhere outside it. Two
            // non-system-wide hooks cooperate: a WinForms message filter for
            // WinForms controls, and a WPF class handler for the WPF editor.
            _popupDismissFilter = new PopupDismissFilter(this);
            Application.AddMessageFilter(_popupDismissFilter);
            System.Windows.EventManager.RegisterClassHandler(
                typeof(System.Windows.UIElement),
                System.Windows.UIElement.PreviewMouseDownEvent,
                new System.Windows.Input.MouseButtonEventHandler(OnWpfPreviewMouseDown));
            _analyzeTimer = new Timer();
            _analyzeTimer.Interval = 600;
            _analyzeTimer.Tick += delegate { _analyzeTimer.Stop(); RunRoslynAnalysis(); };
            RefreshRecentMenu();
            ThemeManager.Apply(this);
            ReportLoad(95, "应用外观主题…");
            UpdateDebugUI();
            _statusMsg.Text = "就绪";
            ReportLoad(100, "就绪");
            ApplyWindowBounds();
            _viewSaveTimer = new Timer();
            _viewSaveTimer.Interval = 700;
            _viewSaveTimer.Tick += delegate
            {
                _viewSaveTimer.Stop();
                if (_viewReady) SaveViewStateNow();
            };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            BringToForeground();
            var fgTimer = new Timer();
            fgTimer.Interval = 500;
            fgTimer.Tick += delegate { fgTimer.Stop(); fgTimer.Dispose(); BringToForeground(); };
            fgTimer.Start();
            if (_explorerSplit != null && ClientSize.Width > 0)
                _explorerSplit.SplitterDistance = Math.Max(_explorerSplit.Panel1MinSize, ClientSize.Width / 4);
            if (_rootSplit != null && ClientSize.Width > 0)
            {
                try
                {
                    _rootSplit.Panel1MinSize = 300;
                    _rootSplit.Panel2MinSize = 220;
                    int max = _rootSplit.Width - _rootSplit.Panel2MinSize - _rootSplit.SplitterWidth;
                    int dist = Math.Min(max, Math.Max(_rootSplit.Panel1MinSize, ClientSize.Width * 3 / 4));
                    if (dist >= _rootSplit.Panel1MinSize && dist <= max) _rootSplit.SplitterDistance = dist;
                }
                catch
                {
                }
            }
            RestoreViewState();
        }

        /// <summary>Restores the persisted window placement before the form shows.</summary>
        private void ApplyWindowBounds()
        {
            try
            {
                if (_settings.WinW <= 0 || _settings.WinH <= 0) return;
                int x = _settings.WinX, y = _settings.WinY;
                System.Drawing.Rectangle vs = SystemInformation.VirtualScreen;
                if (x == int.MinValue || y == int.MinValue ||
                    x + _settings.WinW < vs.Left || x > vs.Right ||
                    y + _settings.WinH < vs.Top || y > vs.Bottom)
                {
                    // Saved position is off every monitor: keep default placement.
                    return;
                }
                StartPosition = FormStartPosition.Manual;
                Bounds = new Rectangle(x, y, _settings.WinW, _settings.WinH);
                // Restore the maximized state saved for this resolution. The
                // normal bounds above are retained so un-maximizing returns to
                // the saved windowed size.
                if (_settings.WinMaximized) WindowState = FormWindowState.Maximized;
            }
            catch
            {
            }
        }

        /// <summary>Applies saved splitter positions, panel visibility and tabs.</summary>
        private void RestoreViewState()
        {
            // Ratios are stored relative to the container extent so a layout
            // saved while maximized restores correctly at normal size and vice
            // versa. Legacy pixel values are used only when no ratio exists yet.
            ApplyRatio(_explorerSplit, _settings.SplitExplorerR, _settings.SplitExplorer, true);
            ApplyRatio(_rootSplit, _settings.SplitRootR, _settings.SplitRoot, true);
            ApplyRatio(_mainSplit, _settings.SplitMainR, _settings.SplitMain, false);

            ToggleBottomPage(_outputPage, _settings.ViewOutput);
            ToggleBottomPage(_errorPage, _settings.ViewErrors);
            ToggleBottomPage(_localsPage, _settings.ViewLocals);
            ToggleBottomPage(_stackPage, _settings.ViewStack);
            _miViewOutput.Checked = _settings.ViewOutput;
            _miViewErrors.Checked = _settings.ViewErrors;
            _miViewLocals.Checked = _settings.ViewLocals;
            _miViewStack.Checked = _settings.ViewStack;

            if (_explorerSplit != null)
            {
                _explorerSplit.Panel1Collapsed = !_settings.ViewExplorer;
                _miViewExplorer.Checked = _settings.ViewExplorer;
            }
            if (_rootSplit != null)
            {
                _rootSplit.Panel2Collapsed = !_settings.ViewQueen;
                _miViewQueen.Checked = _settings.ViewQueen;
            }

            if (_bottomTabs != null && _bottomTabs.TabPages.Contains(_outputPage))
            {
                string want = _settings.BottomTab ?? "";
                foreach (TabPage p in _bottomTabs.TabPages)
                {
                    if (p.Text == want) { _bottomTabs.SelectedTab = p; break; }
                }
            }
            if (_explorerSplit != null) _explorerSplit.SplitterMoved += delegate { DebounceSaveView(); };
            if (_rootSplit != null) _rootSplit.SplitterMoved += delegate { DebounceSaveView(); };
            if (_mainSplit != null) _mainSplit.SplitterMoved += delegate { DebounceSaveView(); };
            _viewReady = true;
        }

        private static void ApplyRatio(SplitContainer sc, double ratio, int legacyPixels, bool widthBased)
        {
            if (sc == null) return;
            try
            {
                // Horizontal splitters move vertically: the relevant extent is
                // the container HEIGHT, not its width.
                int ext = widthBased ? sc.Width : sc.Height;
                if (ext <= 0) return;
                int min = Math.Max(sc.Panel1MinSize, 0);
                int max = ext - sc.Panel2MinSize - sc.SplitterWidth;
                if (max <= min) return;

                int dist;
                if (ratio > 0 && ratio < 1)
                    dist = (int)Math.Round(ratio * ext);
                else if (legacyPixels > 0 && legacyPixels <= ext)
                    dist = legacyPixels; // plausible legacy value only
                else
                    return;

                dist = Math.Min(max, Math.Max(min, dist));
                if (dist >= sc.Panel1MinSize && dist <= max) sc.SplitterDistance = dist;
            }
            catch
            {
            }
        }

        private static double CaptureRatio(SplitContainer sc, bool widthBased)
        {
            try
            {
                if (sc == null || sc.IsDisposed) return -1;
                int ext = widthBased ? sc.Width : sc.Height;
                if (ext <= 0) return -1;
                double r = (double)sc.SplitterDistance / ext;
                if (r < 0.03 || r > 0.97) return -1; // degenerate, ignore
                return r;
            }
            catch
            {
                return -1;
            }
        }

        private void CaptureViewState()
        {
            try
            {
                if (WindowState == FormWindowState.Normal)
                {
                    _settings.WinX = Left;
                    _settings.WinY = Top;
                    _settings.WinW = Width;
                    _settings.WinH = Height;
                }
                _settings.WinMaximized = WindowState == FormWindowState.Maximized;
                if (_explorerSplit != null && !_explorerSplit.IsDisposed && !_explorerSplit.Panel1Collapsed)
                {
                    _settings.SplitExplorer = _explorerSplit.SplitterDistance;
                    _settings.SplitExplorerR = CaptureRatio(_explorerSplit, true);
                }
                if (_rootSplit != null && !_rootSplit.IsDisposed && !_rootSplit.Panel2Collapsed)
                {
                    _settings.SplitRoot = _rootSplit.SplitterDistance;
                    _settings.SplitRootR = CaptureRatio(_rootSplit, true);
                }
                if (_mainSplit != null && !_mainSplit.IsDisposed)
                {
                    _settings.SplitMain = _mainSplit.SplitterDistance;
                    _settings.SplitMainR = CaptureRatio(_mainSplit, false);
                }
                _settings.ViewExplorer = _explorerSplit == null || !_explorerSplit.Panel1Collapsed;
                _settings.ViewQueen = _rootSplit == null || !_rootSplit.Panel2Collapsed;
                _settings.ViewOutput = _bottomTabs.TabPages.Contains(_outputPage);
                _settings.ViewErrors = _bottomTabs.TabPages.Contains(_errorPage);
                _settings.ViewLocals = _bottomTabs.TabPages.Contains(_localsPage);
                _settings.ViewStack = _bottomTabs.TabPages.Contains(_stackPage);
                _settings.BottomTab = _settings.ViewOutput || _settings.ViewErrors ||
                                      _settings.ViewLocals || _settings.ViewStack
                    ? (_bottomTabs.SelectedTab != null ? _bottomTabs.SelectedTab.Text : "")
                    : "";
            }
            catch
            {
            }
        }

        private void SaveViewStateNow()
        {
            CaptureViewState();
            SaveSettings();
        }

        private void DebounceSaveView()
        {
            if (!_viewReady) return;
            if (_viewSaveTimer == null) return;
            _viewSaveTimer.Stop();
            _viewSaveTimer.Start();
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            DebounceSaveView();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            DebounceSaveView();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Prompt to save modified documents before the application exits.
            // If the user cancels, abort the close so nothing is lost.
            if (!ConfirmSaveAll())
                e.Cancel = true;
            else
                base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _viewSaveTimer.Stop();
            SaveViewStateNow();
            base.OnFormClosed(e);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            if (_explorerSplit != null && ClientSize.Width > 0)
                _explorerSplit.SplitterDistance = Math.Max(_explorerSplit.Panel1MinSize, ClientSize.Width / 4);
            _completionPopup.ApplyTheme();
        }

        public void OpenProjectFile(string path)
        {
            if (path == null || path.Length == 0) return;
            if (!File.Exists(path)) return;
            LoadProject(path);
        }

        private void BuildLayout()
        {
            _explorerSplit = new SplitContainer();
            _explorerSplit.Dock = DockStyle.Fill;
            _explorerSplit.Orientation = Orientation.Vertical;
            _explorerSplit.FixedPanel = FixedPanel.Panel1;
            _explorerSplit.Panel1MinSize = 120;

            Panel explorerPanel = new Panel();
            explorerPanel.Dock = DockStyle.Fill;
            _explorer = new TreeView();
            _explorer.Dock = DockStyle.Fill;
            _explorer.HideSelection = false;
            _explorer.ImageList = BuildExplorerIcons();
            _explorer.NodeMouseDoubleClick += OnExplorerDoubleClick;
            _explorer.NodeMouseClick += OnExplorerNodeMouseClick;
            explorerPanel.Controls.Add(_explorer);
            _explorerSplit.Panel1.Controls.Add(explorerPanel);

            _mainSplit = new SplitContainer();
            _mainSplit.Dock = DockStyle.Fill;
            _mainSplit.Orientation = Orientation.Horizontal;
            _mainSplit.SplitterDistance = 470;
            _mainSplit.Panel1MinSize = 120;

            _docTabs = new TabControl();
            _docTabs.Dock = DockStyle.Fill;
            _docTabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            _docTabs.SizeMode = TabSizeMode.Fixed;
            _docTabs.ItemSize = new Size(140, 26);
            _docTabs.DrawItem += OnDocTabDrawItem;
            _docTabs.MouseDown += OnDocTabsMouseDown;
            _docTabs.MouseDoubleClick += OnDocTabsMouseDoubleClick;
            _docTabs.MouseUp += OnDocTabsMouseUp;
            _docTabs.SelectedIndexChanged += OnDocTabChanged;
            _mainSplit.Panel1.Controls.Add(_docTabs);

            _bottomTabs = new TabControl();
            _bottomTabs.Dock = DockStyle.Fill;

            _outputPage = new TabPage("输出");
            _outputBox = new OutputTextBox();
            OutputTextBox outBox = (OutputTextBox)_outputBox;
            outBox.InputOpen = delegate { return StdinAlive; };
            outBox.LineEntered = delegate (string line) { WriteProcLine(line); };
            outBox.TextPasted = delegate (string text) { WriteProcRaw(text); };
            _outputPage.Controls.Add(_outputBox);

            _errorPage = new TabPage("错误列表");
            _errorList = new ListView();
            _errorList.Dock = DockStyle.Fill;
            _errorList.View = View.Details;
            _errorList.FullRowSelect = true;
            _errorList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _errorList.Columns.Add("类型", 60);
            _errorList.Columns.Add("描述", 480);
            _errorList.Columns.Add("文件", 140);
            _errorList.Columns.Add("行", 50);
            _errorList.Columns.Add("列", 50);
            _errorList.DoubleClick += OnErrorDoubleClick;
            _errorPage.Controls.Add(_errorList);
            _errorList.ContextMenuStrip = BuildListCopyMenu(_errorList);

            _localsPage = new TabPage("局部变量");
            _localsList = new ListView();
            _localsList.Dock = DockStyle.Fill;
            _localsList.View = View.Details;
            _localsList.FullRowSelect = true;
            _localsList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _localsList.Columns.Add("名称", 160);
            _localsList.Columns.Add("值", 340);
            _localsPage.Controls.Add(_localsList);
            _localsList.ContextMenuStrip = BuildListCopyMenu(_localsList);

            _stackPage = new TabPage("调用堆栈");
            _stackList = new ListView();
            _stackList.Dock = DockStyle.Fill;
            _stackList.View = View.Details;
            _stackList.FullRowSelect = true;
            _stackList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _stackList.Columns.Add("级别", 120);
            _stackList.Columns.Add("位置", 380);
            _stackPage.Controls.Add(_stackList);
            _stackList.ContextMenuStrip = BuildListCopyMenu(_stackList);

            _bottomTabs.TabPages.Add(_outputPage);
            _bottomTabs.TabPages.Add(_errorPage);
            _bottomTabs.TabPages.Add(_localsPage);
            _bottomTabs.TabPages.Add(_stackPage);
            _mainSplit.Panel2.Controls.Add(_bottomTabs);

            _explorerSplit.Panel2.Controls.Add(_mainSplit);

            _rootSplit = new SplitContainer();
            _rootSplit.Dock = DockStyle.Fill;
            _rootSplit.Orientation = Orientation.Vertical;
            _rootSplit.FixedPanel = FixedPanel.Panel2;
            _rootSplit.Panel1.Controls.Add(_explorerSplit);

            _queen = new QueenPanel();
            _queen.ProjectInfoProvider = BuildQueenProjectInfo;
            _queen.CurrentFileProvider = BuildQueenCurrentFile;
            _queen.ChangeApplier = ApplyQueenChange;
            _queen.BeforeRequest = delegate { SaveAllDocuments(); };
            _queen.OpenSettingsHandler = delegate { ShowSettings(); };
            _queen.RunRequested = delegate(QueenRunMode mode) { QueenRunAndReport(mode); };
            _rootSplit.Panel2.Controls.Add(_queen);
            Controls.Add(_rootSplit);
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_ACTIVATEAPP = 0x001C;
            if (m.Msg == WM_ACTIVATEAPP && m.WParam == IntPtr.Zero)
            {
                // The whole application lost foreground focus (e.g. the user
                // switched to another program). Dismiss the completion popup
                // and stop the completion timer so it cannot pop it back up.
                // Note: we must NOT use Form.Deactivate here, because focus
                // moving into the WPF/AvalonEdit editor also deactivates the
                // WinForms form and would wrongly close the popup while typing.
                _completionTimer.Stop();
                if (_completionPopup != null) _completionPopup.HidePopup();
            }
            base.WndProc(ref m);
        }
    }
}
