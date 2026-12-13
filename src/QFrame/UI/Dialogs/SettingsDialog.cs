using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QFrame.UI
{
    public sealed class SettingsDialog : DialogBase
    {
        private readonly AppSettings _settings;
        private readonly ComboBox _theme;
        private readonly ComboBox _font;
        private readonly NumericUpDown _size;
        private readonly NumericUpDown _tab;
        private readonly CheckBox _lineNumbers;
        private readonly CheckBox _autoIndent;
        private readonly CheckBox _autoComplete;
        private readonly CheckBox _buildOnRun;
        private readonly CheckBox _confirmExit;
        private readonly ComboBox _dpi;
        private readonly TextBox _apiUrl;
        private readonly TextBox _apiKey;
        private readonly ComboBox _model;
        private readonly Button _btnLoadModels;
        private readonly Label _loadStatus;

        public SettingsDialog(AppSettings settings)
        {
            _settings = settings;
            Text = "程序设置";
            ClientSize = new Size(480, 400);

            TabControl tabs = new TabControl();
            tabs.SetBounds(16, 12, 448, 336);
            TabPage pgGeneral = new TabPage("常规");
            TabPage pgAi = new TabPage("Queen 设置");
            tabs.TabPages.Add(pgGeneral);
            tabs.TabPages.Add(pgAi);

            Label l1 = new Label();
            l1.Text = "主题:";
            l1.SetBounds(12, 22, 90, 22);
            _theme = new ComboBox();
            _theme.DropDownStyle = ComboBoxStyle.DropDownList;
            _theme.Items.Add("浅色");
            _theme.Items.Add("深色");
            _theme.Items.Add("跟随系统");
            _theme.SelectedIndex = settings.Theme == ThemeMode.Dark ? 1 : settings.Theme == ThemeMode.Light ? 0 : 2;
            _theme.SetBounds(108, 20, 200, 24);
            _theme.SelectedIndexChanged += delegate
            {
                ThemeMode mode = ThemeMode.Light;
                if (_theme.SelectedIndex == 1) mode = ThemeMode.Dark;
                else if (_theme.SelectedIndex == 2) mode = ThemeMode.FollowSystem;
                ThemeManager.Mode = mode;
            };
            Label l2 = new Label();
            l2.Text = "编辑字体:";
            l2.SetBounds(12, 58, 90, 22);
            _font = new ComboBox();
            _font.DropDownStyle = ComboBoxStyle.DropDownList;
            List<string> mono = new List<string>();
            foreach (FontFamily ff in FontFamily.Families)
            {
                string name = ff.Name;
                if (name.IndexOf("Consolas", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Courier", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Mono", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name == "等线" || name == "宋体")
                {
                    mono.Add(name);
                }
            }
            _font.Items.AddRange(mono.ToArray());
            int sel = -1;
            for (int i = 0; i < mono.Count; i++)
                if (mono[i].Equals(settings.FontName, StringComparison.OrdinalIgnoreCase)) sel = i;
            if (sel < 0)
            {
                _font.Items.Insert(0, settings.FontName);
                sel = 0;
            }
            _font.SelectedIndex = sel;
            _font.SetBounds(108, 56, 200, 24);
            Label l3 = new Label();
            l3.Text = "字号:";
            l3.SetBounds(318, 58, 60, 22);
            _size = new NumericUpDown();
            _size.Minimum = 8;
            _size.Maximum = 36;
            _size.Value = (decimal)settings.FontSize;
            _size.SetBounds(374, 56, 62, 24);
            Label l4 = new Label();
            l4.Text = "Tab 宽度:";
            l4.SetBounds(12, 92, 90, 22);
            _tab = new NumericUpDown();
            _tab.Minimum = 1;
            _tab.Maximum = 16;
            _tab.Value = settings.TabSize;
            _tab.SetBounds(108, 90, 70, 24);
            _lineNumbers = new CheckBox();
            _lineNumbers.Text = "显示行号";
            _lineNumbers.Checked = settings.ShowLineNumbers;
            _lineNumbers.SetBounds(108, 122, 140, 24);
            _autoIndent = new CheckBox();
            _autoIndent.Text = "自动缩进";
            _autoIndent.Checked = settings.AutoIndent;
            _autoIndent.SetBounds(108, 148, 140, 24);
            _autoComplete = new CheckBox();
            _autoComplete.Text = "自动补全 (Intellisense)";
            _autoComplete.Checked = settings.AutoComplete;
            _autoComplete.SetBounds(108, 174, 220, 24);
            _buildOnRun = new CheckBox();
            _buildOnRun.Text = "运行前自动生成";
            _buildOnRun.Checked = settings.BuildOnRun;
            _buildOnRun.SetBounds(108, 200, 200, 24);
            _confirmExit = new CheckBox();
            _confirmExit.Text = "退出时确认保存";
            _confirmExit.Checked = settings.ConfirmExit;
            _confirmExit.SetBounds(108, 226, 200, 24);
            Label l5 = new Label();
            l5.Text = "高DPI支持:";
            l5.SetBounds(12, 258, 90, 22);
            _dpi = new ComboBox();
            _dpi.DropDownStyle = ComboBoxStyle.DropDownList;
            _dpi.Items.Add("跟随系统 (推荐)");
            _dpi.Items.Add("系统DPI");
            _dpi.Items.Add("关闭");
            _dpi.SelectedIndex = settings.DpiMode >= 0 && settings.DpiMode <= 2 ? settings.DpiMode : 0;
            _dpi.SetBounds(108, 256, 200, 24);
            pgGeneral.Controls.AddRange(new Control[] { l1, _theme, l2, _font, l3, _size,
                l4, _tab, _lineNumbers, _autoIndent, _autoComplete, _buildOnRun, _confirmExit,
                l5, _dpi });

            Label l6 = new Label();
            l6.Text = "API 地址:";
            l6.SetBounds(12, 26, 70, 22);
            _apiUrl = new TextBox();
            _apiUrl.Text = settings.QueenApiUrl;
            _apiUrl.SetBounds(88, 24, 272, 24);
            _btnLoadModels = new Button();
            _btnLoadModels.Text = "加载";
            _btnLoadModels.SetBounds(364, 23, 68, 26);
            _btnLoadModels.Click += delegate { LoadModels(); };
            _loadStatus = new Label();
            _loadStatus.Text = "";
            _loadStatus.ForeColor = Color.Gray;
            _loadStatus.SetBounds(88, 2, 340, 20);
            Label l7 = new Label();
            l7.Text = "API Key:";
            l7.SetBounds(12, 58, 70, 22);
            _apiKey = new TextBox();
            _apiKey.Text = settings.QueenApiKey;
            _apiKey.SetBounds(88, 56, 344, 24);
            Label l8 = new Label();
            l8.Text = "模型:";
            l8.SetBounds(12, 90, 70, 22);
            _model = new ComboBox();
            _model.DropDownStyle = ComboBoxStyle.DropDown;
            _model.Items.Add(settings.QueenModel);
            if (settings.QueenModel != null && settings.QueenModel.Length > 0)
                _model.SelectedIndex = 0;
            _model.SetBounds(88, 88, 200, 24);
            Label note = new Label();
            note.Text = "Queen 使用 OpenAI 兼容的 Chat Completions 接口。\r\n"
                + "API 地址可填 …/v1 等基地址（自动补全 /chat/completions）。\r\n"
                + "填写 Key 后点击\"加载\"可获取可用模型列表。";
            note.SetBounds(12, 126, 420, 60);
            pgAi.Controls.AddRange(new Control[] { l6, _apiUrl, _btnLoadModels, _loadStatus,
                l7, _apiKey, l8, _model, note });

            Button ok = new Button();
            ok.Text = "确定";
            ok.SetBounds(266, 358, 96, 30);
            ok.Click += delegate { SaveAndClose(); };
            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.SetBounds(368, 358, 96, 30);
            cancel.Click += delegate
            {
                ThemeManager.Mode = _settings.Theme;
                DialogResult = DialogResult.Cancel;
            };
            Controls.AddRange(new Control[] { tabs, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void LoadModels()
        {
            string url = _apiUrl.Text.Trim();
            string key = _apiKey.Text;
            if (url.Length == 0)
            {
                MessageBox.Show("请先填写 API 地址。", "Queen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            AppSettings tmp = new AppSettings();
            tmp.QueenApiUrl = url;
            tmp.QueenApiKey = key;
            Queen.QueenClient client = new Queen.QueenClient();
            _btnLoadModels.Enabled = false;
            _loadStatus.Text = "正在从 API 加载模型列表...";
            client.ListModelsAsync(tmp,
                delegate(List<string> models)
                {
                    if (IsDisposed) return;
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _btnLoadModels.Enabled = true;
                        string keep = _model.Text;
                        _model.Items.Clear();
                        for (int i = 0; i < models.Count; i++)
                            _model.Items.Add(models[i]);
                        int idx = _model.Items.IndexOf(keep);
                        if (idx >= 0) _model.SelectedIndex = idx;
                        else _model.Text = keep;
                        _loadStatus.Text = "已加载 " + models.Count + " 个模型";
                    });
                },
                delegate(string err)
                {
                    if (IsDisposed) return;
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _btnLoadModels.Enabled = true;
                        _loadStatus.Text = "";
                        MessageBox.Show("加载模型列表失败:\n" + err, "Queen",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    });
                });
        }

        private void SaveAndClose()
        {
            _settings.Theme = _theme.SelectedIndex == 1 ? ThemeMode.Dark :
                _theme.SelectedIndex == 2 ? ThemeMode.FollowSystem : ThemeMode.Light;
            _settings.FontName = _font.Text;
            _settings.FontSize = (float)_size.Value;
            _settings.TabSize = (int)_tab.Value;
            _settings.ShowLineNumbers = _lineNumbers.Checked;
            _settings.AutoIndent = _autoIndent.Checked;
            _settings.AutoComplete = _autoComplete.Checked;
            _settings.BuildOnRun = _buildOnRun.Checked;
            _settings.ConfirmExit = _confirmExit.Checked;
            _settings.DpiMode = _dpi.SelectedIndex >= 0 && _dpi.SelectedIndex <= 2 ? _dpi.SelectedIndex : 0;
            _settings.QueenApiUrl = _apiUrl.Text.Trim();
            _settings.QueenApiKey = _apiKey.Text;
            _settings.QueenModel = _model.Text.Trim();
            DialogResult = DialogResult.OK;
        }
    }
}
