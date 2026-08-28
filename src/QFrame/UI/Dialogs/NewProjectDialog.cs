using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using QFrame.Project;

namespace QFrame.UI
{
    public sealed class NewProjectDialog : DialogBase
    {
        public string ProjectName = "";
        public new string Location = "";
        public OutputKind OutputKind = OutputKind.Console;

        private readonly TextBox _name;
        private readonly TextBox _loc;
        private readonly ComboBox _kind;
        private readonly Label _error;

        public NewProjectDialog()
        {
            Text = "新建项目";
            ClientSize = new Size(544, 240);
            Label l1 = new Label();
            l1.Text = "项目名称:";
            l1.SetBounds(20, 24, 90, 22);
            _name = new TextBox();
            _name.SetBounds(116, 22, 320, 24);
            Label l2 = new Label();
            l2.Text = "位置:";
            l2.SetBounds(20, 60, 90, 22);
            _loc = new TextBox();
            _loc.SetBounds(116, 58, 320, 24);
            Button browse = new Button();
            browse.Text = "浏览...";
            browse.SetBounds(444, 57, 84, 26);
            browse.Click += delegate
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.Description = "选择项目存放位置";
                    if (fbd.ShowDialog(this) == DialogResult.OK)
                        _loc.Text = fbd.SelectedPath;
                }
            };
            Label l3 = new Label();
            l3.Text = "类型:";
            l3.SetBounds(20, 96, 90, 22);
            _kind = new ComboBox();
            _kind.DropDownStyle = ComboBoxStyle.DropDownList;
            _kind.Items.Add("控制台应用程序");
            _kind.Items.Add("Windows 窗体应用程序");
            _kind.Items.Add("类库");
            _kind.SelectedIndex = 0;
            _kind.SetBounds(116, 94, 320, 24);
            _error = new Label();
            _error.ForeColor = Color.FromArgb(200, 40, 40);
            _error.SetBounds(116, 126, 320, 22);
            Button ok = new Button();
            ok.Text = "创建";
            ok.SetBounds(238, 178, 96, 30);
            ok.Click += delegate { Create(); };
            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.SetBounds(344, 178, 96, 30);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { l1, _name, l2, _loc, browse, l3, _kind, _error, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void Create()
        {
            string name = _name.Text.Trim();
            string loc = _loc.Text.Trim();
            if (name.Length == 0)
            {
                _error.Text = "请输入项目名称。";
                return;
            }
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '.' && c != '-')
                {
                    _error.Text = "项目名称包含非法字符。";
                    return;
                }
            }
            if (loc.Length == 0 || !Directory.Exists(loc))
            {
                _error.Text = "位置无效，请选择存在的目录。";
                return;
            }
            string fullDir = Path.Combine(loc, name);
            if (Directory.Exists(fullDir) && Directory.GetFiles(fullDir).Length > 0)
            {
                _error.Text = "目标目录已存在且非空。";
                return;
            }
            ProjectName = name;
            Location = loc;
            switch (_kind.SelectedIndex)
            {
                case 1: OutputKind = OutputKind.Windows; break;
                case 2: OutputKind = OutputKind.Library; break;
                default: OutputKind = OutputKind.Console; break;
            }
            DialogResult = DialogResult.OK;
        }
    }
}