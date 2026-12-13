using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using QFrame.Queen;

namespace QFrame.UI
{
    public sealed class QueenPanel : Panel
    {
        private readonly Label _title;
        private readonly Button _btnSettings;
        private readonly TabControl _tabs;
        private readonly TabPage _pgChat;
        private readonly TabPage _pgSessions;
        private readonly WebBrowser _chat;
        private readonly FlowLayoutPanel _applyBar;
        private readonly CheckBox _chkProject;
        private readonly CheckBox _chkCurrentFile;
        private readonly Panel _inputRow;
        private readonly Panel _inputGrip;
        private readonly TextBox _input;
        private readonly Button _btnSend;
        private readonly ListView _sessionGrid;
        private readonly Button _btnNewSession;
        private readonly Button _btnOpenSession;
        private readonly Button _btnDeleteSession;
        private readonly Timer _renderTimer;
        private readonly TextBox _runOutput;
        public Action<QueenRunMode> RunRequested;

        private const int MaxAutoContinue = 3;

        private readonly List<QueenMessage> _history = new List<QueenMessage>();
        private QueenClient _client = new QueenClient();
        private readonly StringBuilder _streamBuf = new StringBuilder();
        private readonly List<QueenFileChange> _pendingChanges = new List<QueenFileChange>();
        private readonly List<QueenSession> _sessions = new List<QueenSession>();
        private bool _streaming;
        private bool _stickBottom = true;
        private bool _chatReady;
        private int _restoreScrollTop = -1;
        private int _generation;
        private int _autoContinue;
        private double _scale = 1.0;
        private string _projectPath = "";
        private QueenSession _currentSession;
        private int _gripDragStartY;
        private int _gripDragStartH;

        public Func<string> ProjectInfoProvider;
        public Func<string> CurrentFileProvider;
        public Action<QueenFileChange> ChangeApplier;
        public Action BeforeRequest;
        public Action OpenSettingsHandler;

        public QueenPanel()
        {
            Dock = DockStyle.Fill;
            DoubleBuffered = true;
            _scale = GetScale();

            _title = new Label();
            _title.Text = "Queen · AI 助手";
            _title.AutoSize = false;
            _title.AutoEllipsis = true;
            _title.TextAlign = ContentAlignment.MiddleLeft;
            _title.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);

            _btnSettings = new Button();
            _btnSettings.Text = "设置";
            _btnSettings.Click += delegate
            {
                if (OpenSettingsHandler != null) OpenSettingsHandler();
            };

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = I(34);
            header.Controls.Add(_title);
            header.Controls.Add(_btnSettings);
            header.Resize += delegate { LayoutHeader(); };

            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;
            _pgChat = new TabPage("聊天");
            _pgSessions = new TabPage("会话管理");
            _tabs.TabPages.Add(_pgChat);
            _tabs.TabPages.Add(_pgSessions);

            _chat = new WebBrowser();
            _chat.Dock = DockStyle.Fill;
            _chat.ScriptErrorsSuppressed = true;
            _chat.AllowNavigation = true;
            _chat.Navigating += OnChatNavigating;
            _chat.DocumentCompleted += delegate
            {
                _chatReady = true;
                try
                {
                    // A full document reload starts at the top. Follow the
                    // newest content when the user was already at the bottom;
                    // otherwise put them back where they were.
                    if (_streaming) UpdateLiveDom(false);
                    if (_stickBottom)
                    {
                        ScrollChatToBottom();
                        _restoreScrollTop = -1;
                    }
                    else if (_restoreScrollTop >= 0)
                    {
                        int y = _restoreScrollTop;
                        _restoreScrollTop = -1;
                        _chat.Document.InvokeScript("__qfScrollTo", new object[] { y });
                    }
                }
                catch { }
            };

            _applyBar = new FlowLayoutPanel();
            _applyBar.Dock = DockStyle.Bottom;
            _applyBar.Height = 0;
            _applyBar.FlowDirection = FlowDirection.LeftToRight;
            _applyBar.WrapContents = false;

            _chkProject = new CheckBox();
            _chkProject.Text = "项目结构";
            _chkProject.AutoSize = true;
            _chkCurrentFile = new CheckBox();
            _chkCurrentFile.Text = "当前文件";
            _chkCurrentFile.AutoSize = true;

            Panel contextRow = new Panel();
            contextRow.Dock = DockStyle.Top;
            contextRow.Height = I(28);
            contextRow.Controls.Add(_chkProject);
            contextRow.Controls.Add(_chkCurrentFile);
            _chkProject.Location = new Point(I(8), I(4));
            _chkCurrentFile.Location = new Point(I(100), I(4));

            _input = new TextBox();
            _input.Multiline = true;
            _input.ScrollBars = ScrollBars.Vertical;
            _input.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    Send();
                }
            };

            _btnSend = new Button();
            _btnSend.Text = "发送";
            _btnSend.UseVisualStyleBackColor = false;
            _btnSend.FlatStyle = FlatStyle.Flat;
            _btnSend.Click += delegate
            {
                if (_streaming) Cancel();
                else Send();
            };

            _inputRow = new Panel();
            _inputRow.Dock = DockStyle.Bottom;
            _inputRow.Height = I(56);
            _inputRow.Controls.Add(_input);
            _inputRow.Controls.Add(_btnSend);
            _inputRow.Resize += delegate { LayoutInput(_inputRow); };
            LayoutInput(_inputRow);

            _runOutput = new TextBox();
            _runOutput.Multiline = true;
            _runOutput.ReadOnly = true;
            _runOutput.ScrollBars = ScrollBars.Vertical;
            _runOutput.Dock = DockStyle.Bottom;
            _runOutput.Height = 0;

            _inputGrip = new Panel();
            _inputGrip.Dock = DockStyle.Bottom;
            _inputGrip.Height = I(6);
            _inputGrip.Cursor = Cursors.HSplit;
            _inputGrip.MouseDown += delegate(object s, MouseEventArgs e)
            {
                _gripDragStartY = e.Y;
                _gripDragStartH = _inputRow.Height;
                _inputGrip.Capture = true;
            };
            _inputGrip.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_inputGrip.Capture)
                {
                    int dy = e.Y - _gripDragStartY;
                    int h = _gripDragStartH - dy;
                    if (h < I(36)) h = I(36);
                    if (h > I(280)) h = I(280);
                    _inputRow.Height = h;
                }
            };
            _inputGrip.MouseUp += delegate { _inputGrip.Capture = false; };

            _pgChat.Controls.Add(_chat);
            _pgChat.Controls.Add(_applyBar);
            _pgChat.Controls.Add(_runOutput);
            _pgChat.Controls.Add(_inputGrip);
            _pgChat.Controls.Add(_inputRow);
            _pgChat.Controls.Add(contextRow);

            _sessionGrid = new ListView();
            _sessionGrid.Dock = DockStyle.Fill;
            _sessionGrid.View = View.Details;
            _sessionGrid.FullRowSelect = true;
            _sessionGrid.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _sessionGrid.Columns.Add("标题", 150);
            _sessionGrid.Columns.Add("更新时间", 120);
            _sessionGrid.Columns.Add("消息", 48);
            _sessionGrid.DoubleClick += delegate { OpenSelectedSession(); };

            _btnNewSession = new Button();
            _btnNewSession.Text = "新会话";
            _btnNewSession.Click += delegate { NewConversation(); };
            _btnOpenSession = new Button();
            _btnOpenSession.Text = "打开";
            _btnOpenSession.Click += delegate { OpenSelectedSession(); };
            _btnDeleteSession = new Button();
            _btnDeleteSession.Text = "删除";
            _btnDeleteSession.Click += delegate { DeleteCurrentSession(); };

            Panel sessionBtnRow = new Panel();
            sessionBtnRow.Dock = DockStyle.Bottom;
            sessionBtnRow.Height = I(36);
            sessionBtnRow.Controls.Add(_btnNewSession);
            sessionBtnRow.Controls.Add(_btnOpenSession);
            sessionBtnRow.Controls.Add(_btnDeleteSession);
            _btnNewSession.SetBounds(I(8), I(4), I(92), I(26));
            _btnOpenSession.SetBounds(I(108), I(4), I(92), I(26));
            _btnDeleteSession.SetBounds(I(208), I(4), I(92), I(26));

            _pgSessions.Controls.Add(_sessionGrid);
            _pgSessions.Controls.Add(sessionBtnRow);

            _renderTimer = new Timer();
            _renderTimer.Interval = 300;
            _renderTimer.Tick += delegate
            {
                _renderTimer.Stop();
                if (_streaming) UpdateLiveChat(false);
                else Render();
            };

            Controls.Add(_tabs);
            Controls.Add(header);

            LoadContextOptions();
            _chkProject.CheckedChanged += delegate { PersistContextOptions(); };
            _chkCurrentFile.CheckedChanged += delegate { PersistContextOptions(); };

            ApplyQueenTheme();
            LoadForProject(null);
        }

        private void LoadContextOptions()
        {
            try
            {
                AppSettings s = AppSettings.Load();
                _chkProject.Checked = s.QueenIncludeProject;
                _chkCurrentFile.Checked = s.QueenIncludeCurrentFile;
            }
            catch
            {
                _chkProject.Checked = true;
                _chkCurrentFile.Checked = true;
            }
        }

        private void PersistContextOptions()
        {
            try
            {
                AppSettings s = AppSettings.Load();
                s.QueenIncludeProject = _chkProject.Checked;
                s.QueenIncludeCurrentFile = _chkCurrentFile.Checked;
                s.Save();
            }
            catch { }
        }

        private int I(int v)
        {
            return (int)Math.Round(v * _scale);
        }

        private double GetScale()
        {
            try
            {
                // Screen DC on purpose: CreateGraphics() here would force-create
                // this panel's HWND during the constructor (before the panel is
                // attached to the main form), which in turn made the WebBrowser
                // ActiveX create its inner windows without a proper ancestor
                // chain — leaving an orphaned Internet Explorer_Server window
                // at the screen origin when opened from the start page.
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    return Math.Max(0.5, g.DpiY / 96.0);
            }
            catch { return 1.0; }
        }

        private void LayoutHeader()
        {
            int w = _title.Parent != null ? _title.Parent.ClientSize.Width : 200;
            int bh = I(24);
            int by = Math.Max(0, (_title.Parent.ClientSize.Height - bh) / 2);
            int bw = I(68);
            _btnSettings.SetBounds(Math.Max(0, w - bw - I(6)), by, bw, bh);
            int tw = _btnSettings.Left - I(16);
            if (tw < I(48))
                _title.Visible = false;
            else
            {
                _title.Visible = true;
                _title.SetBounds(I(8), 0, tw, _title.Parent.ClientSize.Height);
            }
        }

        private void LayoutInput(Panel row)
        {
            int w = row.ClientSize.Width;
            int h = row.ClientSize.Height;
            _input.SetBounds(I(4), I(4), Math.Max(I(60), w - I(104)), h - I(8));
            _btnSend.SetBounds(Math.Max(I(70), w - I(94)), I(4), I(88), h - I(8));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!IsDisposed && IsHandleCreated)
                BeginInvoke(new Action(Render));
        }

        public void ApplyQueenTheme()
        {
            ThemeColors t = ThemeManager.Colors;
            BackColor = t.PanelBg;
            ForeColor = t.PanelText;
            if (_title.Parent != null) _title.Parent.BackColor = t.PanelBg;
            StyleButton(_btnSettings, t);
            _runOutput.BackColor = t.InputBg;
            _runOutput.ForeColor = t.InputText;
            _tabs.BackColor = t.PanelBg;
            _tabs.ForeColor = t.PanelText;
            _pgChat.BackColor = t.PanelBg;
            _pgSessions.BackColor = t.PanelBg;
            StyleButton(_btnNewSession, t);
            StyleButton(_btnOpenSession, t);
            StyleButton(_btnDeleteSession, t);
            _sessionGrid.BackColor = t.PanelBg;
            _sessionGrid.ForeColor = t.PanelText;
            _title.BackColor = t.PanelBg;
            _title.ForeColor = t.PanelText;
            _chkProject.BackColor = t.PanelBg;
            _chkProject.ForeColor = t.PanelText;
            _chkCurrentFile.BackColor = t.PanelBg;
            _chkCurrentFile.ForeColor = t.PanelText;
            foreach (Control c in _applyBar.Controls)
                StyleApplyBarButton((Button)c, t);
            _input.BackColor = t.InputBg;
            _input.ForeColor = t.InputText;
            _applyBar.BackColor = t.PanelBg;
            StyleSendButton(t);
            Render();
        }

        private static void StyleButton(Button b, ThemeColors t)
        {
            b.BackColor = t.ControlBg;
            b.ForeColor = t.ControlText;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = t.Border;
        }

        private void StyleSendButton(ThemeColors t)
        {
            if (_streaming)
            {
                _btnSend.BackColor = Color.FromArgb(170, 70, 60);
                _btnSend.ForeColor = Color.White;
            }
            else
            {
                _btnSend.BackColor = Color.FromArgb(42, 98, 168);
                _btnSend.ForeColor = Color.White;
            }
            _btnSend.FlatStyle = FlatStyle.Flat;
        }

        private void StyleApplyBarButton(Button b, ThemeColors t)
        {
            QueenFileChange fc = b.Tag as QueenFileChange;
            if (fc != null && fc.Delete)
            {
                b.BackColor = Color.FromArgb(150, 60, 60);
                b.ForeColor = Color.White;
            }
            else
            {
                b.BackColor = Color.FromArgb(42, 98, 168);
                b.ForeColor = Color.White;
            }
            b.FlatStyle = FlatStyle.Flat;
        }

        public bool IsBusy { get { return _streaming; } }

        private static bool HasApiSettings(AppSettings settings)
        {
            return settings != null
                && settings.QueenApiKey != null && settings.QueenApiKey.Trim().Length > 0
                && settings.QueenApiUrl != null && settings.QueenApiUrl.Trim().Length > 0;
        }

        private void Send()
        {
            if (_streaming) return;
            string text = _input.Text;
            if (text == null || text.Trim().Length == 0) return;
            AppSettings settings = AppSettings.Load();
            if (!HasApiSettings(settings))
            {
                MessageBox.Show("请先在 设置 → Queen 设置 中配置 API 地址与 API Key。",
                    "Queen", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (OpenSettingsHandler != null) OpenSettingsHandler();
                return;
            }
            _input.Clear();
            _autoContinue = 0;
            // Flush unsaved editors first: the model and the change applier
            // must see the same on-disk content the user is looking at.
            try { if (BeforeRequest != null) BeforeRequest(); } catch { }
            RebuildSystemPrompt(settings);
            _history.Add(new QueenMessage("user", text));
            StartStream(settings);
        }

        // Starts one model turn from the current history. Every request gets a
        // fresh client and generation id: an aborted/stale request can neither
        // block the next send nor write deltas into a new conversation.
        private void StartStream(AppSettings settings)
        {
            if (settings == null) return;
            _streamBuf.Length = 0;
            _streaming = true;
            _stickBottom = true;
            _restoreScrollTop = -1;
            SetBusy(true);
            _client.Cancel();
            int generation = ++_generation;
            QueenClient client = new QueenClient();
            _client = client;
            List<QueenMessage> snapshot = new List<QueenMessage>(_history);
            Render();
            bool started = client.ChatAsync(settings, snapshot,
                delegate(string delta)
                {
                    BeginInvoke(delegate
                    {
                        if (generation != _generation) return;
                        _streamBuf.Append(delta);
                        KickRender();
                    });
                },
                delegate
                {
                    BeginInvoke(delegate
                    {
                        if (generation != _generation) return;
                        _streaming = false;
                        SetBusy(false);
                        FinishStream();
                    });
                },
                delegate(string err)
                {
                    BeginInvoke(delegate
                    {
                        if (generation != _generation) return;
                        _streaming = false;
                        SetBusy(false);
                        ShowError(err);
                    });
                });
            if (!started && generation == _generation)
            {
                _streaming = false;
                SetBusy(false);
                ShowError("无法启动请求：上一个请求尚未结束。");
            }
        }

        private void BeginInvoke(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            base.BeginInvoke(action);
        }

        private void Cancel()
        {
            _client.Cancel();
        }

        private void SetBusy(bool busy)
        {
            _btnSend.Text = busy ? "停止" : "发送";
            _sessionGrid.Enabled = !busy;
            _btnNewSession.Enabled = !busy;
            _btnOpenSession.Enabled = !busy;
            _btnDeleteSession.Enabled = !busy;
            StyleSendButton(ThemeManager.Colors);
        }

        private void RebuildSystemPrompt(AppSettings settings)
        {
            string sys = BuildSystemPrompt(settings);
            if (_history.Count > 0 && _history[0].Role == "system")
                _history[0] = new QueenMessage("system", sys);
            else
                _history.Insert(0, new QueenMessage("system", sys));
        }

        private string BuildSystemPrompt(AppSettings settings)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("你是 QFrame IDE 内置的 AI 编程助手，代号 Queen。");
            b.AppendLine();
            b.AppendLine("【运行环境】");
            b.AppendLine("QFrame 是一个轻量级 C# 集成开发环境，其编译器遵循 C# 5.0 语言规范（对应 Roslyn 的 C# 5）。");
            b.AppendLine("目标框架为 .NET Framework 4.0（TargetFrameworkVersion v4.0）。");
            b.AppendLine("因此：禁止使用 C# 6 的插值字符串($\"...\")、nameof、表达式体成员、null 传播(?.)、");
            b.AppendLine("using static、异常过滤器(when)；禁止使用 C# 7+ 的元组、out 变量、模式匹配、本地函数等。");
            b.AppendLine("请始终生成与 C# 5.0 / .NET Framework 4.0 兼容的代码。");
            b.AppendLine();
            b.AppendLine("【项目信息】");
            if (_chkProject.Checked && ProjectInfoProvider != null)
                b.AppendLine(ProjectInfoProvider());
            else
                b.AppendLine("（未提供项目结构）");
            b.AppendLine();
            if (_chkCurrentFile.Checked && CurrentFileProvider != null)
            {
                b.AppendLine("【当前正在编辑的文件】");
                b.AppendLine(CurrentFileProvider());
                b.AppendLine();
            }
            b.AppendLine("【文件创建与修改的强制规则（最重要）】");
            b.AppendLine("1. 创建或修改文件时，先在单独一行写：@@FILE <相对路径>（例如 @@FILE Program.cs 或 @@FILE Models/User.cs）。");
            b.AppendLine("2. 紧接着在该行下方，用 Markdown 代码块（```）包裹文件的【完整内容】，并以 ``` 结束代码块。示例：");
            b.AppendLine("   @@FILE Program.cs");
            b.AppendLine("   ```csharp");
            b.AppendLine("   using System;");
            b.AppendLine("   class Program { static void Main() { } }");
            b.AppendLine("   ```");
            b.AppendLine("3. 删除文件时，单独写一行：@@DELETE <相对路径>。");
            b.AppendLine("4. 路径使用相对于项目根目录的斜杠路径；禁止使用 .. 、绝对路径或盘符(如 C:)。");
            b.AppendLine("5. 绝对禁止只给出普通代码块而不加 @@FILE 标记——那样文件不会被创建或修改，属于严重错误。");
            b.AppendLine("6. 新建文件请使用 .cs 扩展名；命名空间使用项目的根命名空间（见上方项目信息中的“根命名空间”）。");
            b.AppendLine("7. 对【已有文件】做局部修改时，优先使用增量编辑，避免重写整个大文件：");
            b.AppendLine("   单独写一行：@@EDIT <相对路径>，紧接一个 ``` 代码块，块内用如下格式给出要替换的片段：");
            b.AppendLine("   <<<<<<< SEARCH");
            b.AppendLine("   <当前文件中需要被替换的【原文片段】（必须与文件内容逐字符一致）>");
            b.AppendLine("   =======");
            b.AppendLine("   <替换后的新片段>");
            b.AppendLine("   >>>>>>> REPLACE");
            b.AppendLine("   说明：SEARCH 片段必须能在文件中唯一精确匹配；替换后会写入磁盘并刷新编辑器。");
            b.AppendLine("   若未给出 SEARCH/REPLACE 标记，则整块内容视为该文件的完整新内容（等价 @@FILE）。");
            b.AppendLine("8. 你可以主动编译/运行/调试当前项目以获取反馈，方法是在回复末尾单独写一行下列标记之一（可单独使用）：");
            b.AppendLine("   - @@BUILD ：仅编译项目，返回【编译错误/警告清单】（改动代码后建议先 @@BUILD 确认能通过编译）。");
            b.AppendLine("   - @@RUN   ：编译并运行程序，返回【标准输出 / 标准错误 / 退出码】。");
            b.AppendLine("   - @@DEBUG ：编译并运行程序，若程序崩溃/抛异常，返回【异常信息与调用栈 / 退出码】，便于定位运行时问题。");
            b.AppendLine("   说明：当你同时给出了文件变更（@@FILE/@@EDIT）与上述标记时，我会先自动应用你的变更，再编译运行，");
            b.AppendLine("   并把运行结果作为新的上下文回传给你，形成“修改→运行→再分析”的闭环，帮助你持续修复问题。");
            b.AppendLine();
            b.AppendLine("【回复要求】");
            b.AppendLine("用简体中文回复。先简要说明思路，再给出代码与必要的 @@FILE 块。");
            b.AppendLine("再次强调：任何文件创建/修改都必须在 ``` 代码块前用 @@FILE 标记路径，");
            b.AppendLine("只输出普通代码块而不带 @@FILE 标记将被视为错误，文件不会被应用。");
            return b.ToString();
        }

        private void KickRender()
        {
            if (!_renderTimer.Enabled)
                _renderTimer.Start();
        }

        private void FinishStream()
        {
            string raw = _streamBuf.ToString();
            if (raw.Length == 0)
            {
                // Canceled before the first token (or an empty response):
                // don't leave a blank assistant bubble in the conversation.
                _renderTimer.Stop();
                Render();
                return;
            }
            _history.Add(new QueenMessage("assistant", raw));
            SaveCurrentSession();
            _pendingChanges.Clear();
            _pendingChanges.AddRange(QueenChanges.Parse(raw));
            if (_pendingChanges.Count == 0)
            {
                _applyBar.Height = 0;
            }
            else
            {
                _applyBar.Controls.Clear();
                foreach (QueenFileChange fc in _pendingChanges)
                {
                    Button btn = new Button();
                    btn.AutoSize = true;
                    if (fc.Delete) btn.Text = "应用删除: " + fc.Path;
                    else if (fc.Edit) btn.Text = "应用编辑: " + fc.Path;
                    else btn.Text = "应用: " + fc.Path;
                    btn.Tag = fc;
                    btn.Click += delegate
                    {
                        if (ChangeApplier != null) ChangeApplier(fc);
                        btn.Enabled = false;
                        btn.Text = (fc.Delete ? "已删除: " : (fc.Edit ? "已编辑: " : "已应用: ")) + fc.Path;
                    };
                    _applyBar.Controls.Add(btn);
                    StyleApplyBarButton(btn, ThemeManager.Colors);
                }
                _applyBar.Height = I(40);
            }
            _renderTimer.Stop();
            UpdateLiveChat(true);
            // The apply bar may appear after the stream, shrinking the viewport.
            // Re-pin to the bottom once layout has settled if the user is there.
            if (_stickBottom) BeginInvoke(new Action(ScrollChatToBottom));

            QueenRunMode mode = QueenRunMode.Build;
            bool hasRun = false;
            if (raw.IndexOf("@@DEBUG") >= 0) { mode = QueenRunMode.Debug; hasRun = true; }
            else if (raw.IndexOf("@@RUN") >= 0) { mode = QueenRunMode.Run; hasRun = true; }
            else if (raw.IndexOf("@@BUILD") >= 0) { mode = QueenRunMode.Build; hasRun = true; }
            if (hasRun)
            {
                if (_pendingChanges.Count > 0)
                {
                    foreach (QueenFileChange fc in _pendingChanges)
                    {
                        try { if (ChangeApplier != null) ChangeApplier(fc); } catch { }
                    }
                    _pendingChanges.Clear();
                    _applyBar.Controls.Clear();
                    _applyBar.Height = 0;
                }
                TriggerRun(mode);
            }
            else
            {
                _autoContinue = 0;
            }
        }

        private void TriggerRun(QueenRunMode mode)
        {
            try
            {
                if (RunRequested != null) RunRequested(mode);
            }
            catch
            {
            }
        }

        public void AppendRunResult(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                _runOutput.Text = text;
                _runOutput.Height = I(120);
            }
            catch
            {
            }
            _history.Add(new QueenMessage("user", "[系统] 编译/运行结果：\n" + text));
            SaveCurrentSession();
            AppSettings settings = AppSettings.Load();
            if (!HasApiSettings(settings))
            {
                Render();
                return;
            }
            // Feed the result back to the model so @@BUILD/@@RUN/@@DEBUG form a
            // real loop, but stop after a few consecutive automatic turns to
            // avoid an unbounded run/answer cycle.
            if (_autoContinue >= MaxAutoContinue)
            {
                try
                {
                    _runOutput.AppendText("\r\n[Queen] 已连续自动运行 " + MaxAutoContinue
                        + " 次，已暂停自动反馈。请检查结果后手动继续。");
                }
                catch { }
                Render();
                return;
            }
            _autoContinue++;
            StartStream(settings);
        }

        private void ShowError(string err)
        {
            _renderTimer.Stop();
            string partial = _streamBuf.Length > 0 ? _streamBuf.ToString() : "";
            string msg = (partial.Length > 0 ? partial + "\n\n" : "")
                + "抱歉，请求出错：\n" + err;
            _history.Add(new QueenMessage("assistant", msg));
            SaveCurrentSession();
            Render();
        }

        public void LoadForProject(string projectPath)
        {
            _projectPath = projectPath ?? "";
            _client.Cancel();
            _generation++;
            _streaming = false;
            _autoContinue = 0;
            _chatReady = false;
            _stickBottom = true;
            _restoreScrollTop = -1;
            _history.RemoveAll(m => m.Role == "system" || m.Role == "assistant" || m.Role == "user");
            _streamBuf.Length = 0;
            _pendingChanges.Clear();
            _applyBar.Controls.Clear();
            _applyBar.Height = 0;
            SetBusy(false);
            LoadSessions();
            NewConversation();
        }

        public void OnProjectReloaded()
        {
            if (!string.IsNullOrEmpty(_projectPath))
                LoadForProject(_projectPath);
        }

        public void OnActiveDocumentChanged()
        {
            if (_chkCurrentFile.Checked && _history.Exists(m => m.Role == "system"))
            {
                RebuildSystemPrompt(AppSettings.Load());
                Render();
            }
        }

        private void NewConversation()
        {
            _client.Cancel();
            _generation++;
            _streaming = false;
            _autoContinue = 0;
            _stickBottom = true;
            _restoreScrollTop = -1;
            _currentSession = null;
            _history.Clear();
            _streamBuf.Length = 0;
            _pendingChanges.Clear();
            _applyBar.Controls.Clear();
            _applyBar.Height = 0;
            try { _runOutput.Height = 0; _runOutput.Text = ""; } catch { }
            SetBusy(false);
            Render();
            RefreshSessionList(null);
        }

        private void LoadSessions()
        {
            try
            {
                _sessions.Clear();
                _sessions.AddRange(QueenSessionStore.LoadAll(_projectPath));
                foreach (QueenSession s in _sessions)
                    if (s.Messages == null) s.Messages = new List<QueenMessage>();
            }
            catch
            {
                _sessions.Clear();
            }
            RefreshSessionList(null);
        }

        private void RefreshSessionList(string selectId)
        {
            _sessionGrid.Items.Clear();
            foreach (QueenSession s in _sessions)
            {
                ListViewItem item = new ListViewItem(string.IsNullOrEmpty(s.Title) ? "(未命名)" : s.Title);
                item.SubItems.Add(s.Updated == DateTime.MinValue ? "-" : s.Updated.ToLocalTime().ToString("MM-dd HH:mm"));
                item.SubItems.Add((s.Messages == null ? 0 : s.Messages.Count).ToString());
                item.Tag = s;
                _sessionGrid.Items.Add(item);
                if (s.Id == selectId)
                {
                    item.Selected = true;
                    try { _sessionGrid.EnsureVisible(item.Index); } catch { }
                }
            }
        }

        private void OpenSelectedSession()
        {
            if (_streaming) return;
            if (_sessionGrid.SelectedItems.Count == 0)
            {
                MessageBox.Show("请先选择要打开的会话。", "Queen",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            QueenSession sel = _sessionGrid.SelectedItems[0].Tag as QueenSession;
            if (sel == null) return;
            _currentSession = sel;
            _history.Clear();
            if (sel.Messages != null)
                _history.AddRange(sel.Messages);
            if (_history.Count > 0 && _history[0].Role == "system")
                _history.RemoveAt(0);
            _streamBuf.Length = 0;
            _pendingChanges.Clear();
            _applyBar.Controls.Clear();
            _applyBar.Height = 0;
            _autoContinue = 0;
            _stickBottom = true;
            _restoreScrollTop = -1;
            SetBusy(false);
            _tabs.SelectedTab = _pgChat;
            Render();
            RefreshSessionList(sel.Id);
        }

        private void DeleteCurrentSession()
        {
            if (_streaming) return;
            if (_sessionGrid.SelectedItems.Count == 0)
            {
                MessageBox.Show("请先选择要删除的会话。", "Queen",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            QueenSession sel = _sessionGrid.SelectedItems[0].Tag as QueenSession;
            if (sel == null) return;
            if (MessageBox.Show("确定删除会话 “" + (string.IsNullOrEmpty(sel.Title) ? "(未命名)" : sel.Title) + "” ？",
                "Queen", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try { QueenSessionStore.Delete(_projectPath, sel); } catch { }
            _sessions.Remove(sel);
            if (_currentSession == sel)
            {
                _currentSession = null;
                _history.Clear();
                _applyBar.Height = 0;
                Render();
            }
            RefreshSessionList(null);
        }

        private void SaveCurrentSession()
        {
            try
            {
                List<QueenMessage> conv = GetConversation();
                if (conv.Count == 0) return;
                if (_currentSession == null)
                {
                    _currentSession = new QueenSession();
                    _currentSession.Title = DeriveTitle(conv);
                }
                _currentSession.Messages = new List<QueenMessage>(conv);
                QueenSessionStore.Save(_projectPath, _currentSession);
                int idx = _sessions.FindIndex(s => s.Id == _currentSession.Id);
                if (idx < 0) _sessions.Insert(0, _currentSession);
                RefreshSessionList(_currentSession.Id);
            }
            catch { }
        }

        private List<QueenMessage> GetConversation()
        {
            List<QueenMessage> conv = new List<QueenMessage>();
            foreach (QueenMessage m in _history)
                if (m.Role == "user" || m.Role == "assistant")
                    conv.Add(m);
            return conv;
        }

        private string DeriveTitle(List<QueenMessage> conv)
        {
            foreach (QueenMessage m in conv)
            {
                if (m.Role == "user" && !string.IsNullOrWhiteSpace(m.Content))
                {
                    string t = m.Content.Trim().Replace("\r", " ").Replace("\n", " ");
                    if (t.Length > 24) t = t.Substring(0, 24) + "…";
                    return t;
                }
            }
            return "(未命名)";
        }

        private void Render()
        {
            try
            {
                // Never touch DocumentText before the chat control has a real
                // handle inside the shown form — setting it forces the ActiveX
                // to create its windows too early (see GetScale comment).
                if (!IsDisposed && IsHandleCreated && _chat != null && _chat.IsHandleCreated)
                {
                    // Remember whether the user was following the bottom, and
                    // where they were when not, so the reload can restore it.
                    _stickBottom = ReadPageStick();
                    if (_stickBottom) _restoreScrollTop = -1;
                    else if (_restoreScrollTop < 0) _restoreScrollTop = ReadPageScrollTop();
                    _chatReady = false;
                    _chat.DocumentText = BuildHtml();
                }
            }
            catch
            {
            }
        }

        private bool ReadPageStick()
        {
            try
            {
                if (_chat.Document != null)
                {
                    object o = _chat.Document.InvokeScript("__qfStickValue");
                    if (o is bool) return (bool)o;
                }
            }
            catch { }
            return _stickBottom;
        }

        private int ReadPageScrollTop()
        {
            try
            {
                if (_chat.Document != null)
                {
                    object o = _chat.Document.InvokeScript("__qfTopValue");
                    if (o != null) return Convert.ToInt32(o);
                }
            }
            catch { }
            return -1;
        }

        private void ScrollChatToBottom()
        {
            try
            {
                if (_chat.Document != null)
                    _chat.Document.InvokeScript("__qfScroll", new object[] { "1" });
            }
            catch { }
        }

        // Advances the streaming block in place. Reloading the whole document
        // on every delta resets the scrollbar to the top, so during a stream
        // only the live message body is rewritten.
        private bool UpdateLiveDom(bool finished)
        {
            try
            {
                if (_chat.Document == null) return false;
                string html = MarkdownLite.ToHtml(_streamBuf.ToString());
                object r = _chat.Document.InvokeScript("__qfUpdate",
                    new object[] { html, finished ? "1" : "0" });
                return r as string == "1";
            }
            catch { return false; }
        }

        private void UpdateLiveChat(bool finished)
        {
            if (_chatReady && UpdateLiveDom(finished))
            {
                _stickBottom = ReadPageStick();
                return;
            }
            // The live block is not available (document still loading or
            // rebuilt from history): fall back to a full render.
            Render();
        }

        private string BuildHtml()
        {
            bool dark = ThemeManager.IsDark;
            string bg = ToHex(ThemeManager.Colors.PanelBg);
            string fg = ToHex(ThemeManager.Colors.PanelText);
            string userBg = dark ? "#1f3a5f" : "#dce8fb";
            string aiBg = dark ? "#2a2f3a" : "#eef0f2";
            StringBuilder sb = new StringBuilder();
            sb.Append("<!doctype html><html><head><meta charset=\"utf-8\"><style>");
            sb.Append("html,body{margin:0;padding:0;background:" + bg + ";color:" + fg + ";}");
            sb.Append("body{font-family:'Microsoft YaHei UI','Segoe UI',sans-serif;font-size:13px;line-height:1.5;}");
            sb.Append("#wrap{padding:10px 12px;}");
            sb.Append(".msg{margin-bottom:12px;padding:8px 10px;border-radius:8px;white-space:pre-wrap;word-wrap:break-word;}");
            sb.Append(".user{background:" + userBg + ";}");
            sb.Append(".ai{background:" + aiBg + ";}");
            sb.Append("pre{background:rgba(127,127,127,0.18);border-radius:6px;padding:8px;overflow:auto;white-space:pre;}");
            sb.Append("code{font-family:Consolas,'Courier New',monospace;}");
            sb.Append("p{margin:0 0 8px;}p:last-child{margin-bottom:0;}");
            sb.Append("ul,ol{margin:4px 0 8px 18px;padding:0;}li{margin:0 0 2px;}");
            sb.Append("h1,h2,h3,h4,h5,h6{font-size:1.05em;margin:8px 0 4px;}");
            sb.Append("blockquote{margin:4px 0;padding-left:8px;border-left:3px solid rgba(127,127,127,0.45);}");
            sb.Append("a{color:#2a62a8;}");
            sb.Append("</style></head><body><div id=\"wrap\">");
            foreach (QueenMessage m in _history)
            {
                if (m.Role == "system") continue;
                string cls = m.Role == "user" ? "user" : "ai";
                string label = m.Role == "user" ? "你" : "Queen";
                string body = m.Role == "assistant"
                    ? MarkdownLite.ToHtml(m.Content)
                    : EscapeHtml(m.Content).Replace("\n", "<br/>");
                sb.Append("<div class=\"msg " + cls + "\"><b>" + label + "</b><br/>" + body + "</div>");
            }
            if (_history.Count == 0 || (_history.Count == 1 && _history[0].Role == "system"))
            {
                sb.Append("<div class=\"msg ai\">你好，我是 Queen，你的 AI 编程助手。");
                sb.Append("可以问我关于当前项目的任何问题，或让我创建/修改文件（会生成可一键应用的变更）。</div>");
            }
            if (_streaming)
            {
                string live = MarkdownLite.ToHtml(_streamBuf.ToString());
                sb.Append("<div class=\"msg ai\"><b>Queen</b><br/>");
                sb.Append("<div id=\"livebody\">" + live + "</div>");
                sb.Append("<span id=\"caret\">▍</span></div>");
            }
            sb.Append("</div>");
            // Sticky-bottom bookkeeping. In IE standards mode the scrolling
            // element is documentElement, not body; in quirks mode it is body.
            // Track both, and only follow new content while the user is
            // already parked at the bottom.
            sb.Append("<script>");
            sb.Append("var __qfStick=true;");
            sb.Append("function __qfMax(){var b=document.body,d=document.documentElement;");
            sb.Append("var m=(b&&b.scrollHeight)?b.scrollHeight-b.clientHeight:0;");
            sb.Append("var n=(d&&d.scrollHeight)?d.scrollHeight-d.clientHeight:0;");
            sb.Append("m=m>0?m:0;n=n>0?n:0;return n>m?n:m;}");
            sb.Append("function __qfTop(){var b=document.body,d=document.documentElement;");
            sb.Append("var y=(typeof window.pageYOffset=='number')?window.pageYOffset:0;");
            sb.Append("if(!y&&d)y=d.scrollTop;if(!y&&b)y=b.scrollTop;return y||0;}");
            sb.Append("function __qfOnScroll(){__qfStick=(__qfMax()-__qfTop())<=8;}");
            sb.Append("function __qfScroll(force){if(force)__qfStick=true;if(!__qfStick)return;");
            sb.Append("var y=__qfMax();window.scrollTo(0,y);");
            sb.Append("if(document.documentElement)document.documentElement.scrollTop=y;");
            sb.Append("if(document.body)document.body.scrollTop=y;}");
            sb.Append("function __qfScrollTo(y){window.scrollTo(0,y);");
            sb.Append("if(document.documentElement)document.documentElement.scrollTop=y;");
            sb.Append("if(document.body)document.body.scrollTop=y;__qfOnScroll();}");
            sb.Append("function __qfStickValue(){return __qfStick;}");
            sb.Append("function __qfTopValue(){return __qfTop();}");
            sb.Append("function __qfUpdate(html,finished){var el=document.getElementById('livebody');");
            sb.Append("if(!el)return '0';el.innerHTML=html;");
            sb.Append("var c=document.getElementById('caret');");
            sb.Append("if(c)c.style.display=(finished=='1')?'none':'';");
            sb.Append("__qfScroll(false);return '1';}");
            sb.Append("window.onscroll=__qfOnScroll;");
            sb.Append("</script>");
            sb.Append("</body></html>");
            return sb.ToString();
        }

        private void OnChatNavigating(object sender, WebBrowserNavigatingEventArgs e)
        {
            string url = e.Url != null ? e.Url.ToString() : "";
            if (url.StartsWith("http") || url.StartsWith("www") || url.StartsWith("file"))
            {
                e.Cancel = true;
                try { System.Diagnostics.Process.Start(url); } catch { }
            }
        }

        private static string EscapeHtml(string s)
        {
            if (s == null) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        private static string ToHex(Color c)
        {
            return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2");
        }
    }
}



