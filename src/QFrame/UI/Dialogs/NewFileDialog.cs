using System;
using System.Drawing;
using System.Windows.Forms;

namespace QFrame.UI
{
    public sealed class NewFileDialog : DialogBase
    {
        public string FileName = "";
        public string Folder = "";
        public bool IsCSharp = true;

        private readonly TextBox _name;
        private readonly TextBox _folder;

        public NewFileDialog()
        {
            Text = "新建文件";
            ClientSize = new Size(400, 196);
            Label l1 = new Label();
            l1.Text = "文件名:";
            l1.SetBounds(20, 28, 80, 22);
            _name = new TextBox();
            _name.SetBounds(100, 26, 276, 24);
            Label l2 = new Label();
            l2.Text = "类型:";
            l2.SetBounds(20, 64, 80, 22);
            ComboBox kind = new ComboBox();
            kind.DropDownStyle = ComboBoxStyle.DropDownList;
            kind.Items.Add("C# 源文件 (.cs)");
            kind.Items.Add("文本文件 (.txt)");
            kind.SelectedIndex = 0;
            kind.SetBounds(100, 62, 276, 24);
            Label l3 = new Label();
            l3.Text = "文件夹:";
            l3.SetBounds(20, 100, 80, 22);
            _folder = new TextBox();
            _folder.SetBounds(100, 98, 276, 24);
            Button ok = new Button();
            ok.Text = "创建";
            ok.SetBounds(190, 148, 92, 28);
            ok.Click += delegate
            {
                string n = _name.Text.Trim();
                if (n.Length == 0) return;
                FileName = n;
                Folder = _folder.Text.Trim().TrimStart('\\', '/').Replace('/', '\\');
                IsCSharp = kind.SelectedIndex == 0;
                DialogResult = DialogResult.OK;
            };
            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.SetBounds(290, 148, 92, 28);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { l1, _name, l2, kind, l3, _folder, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        public void PresetFolder(string f)
        {
            if (f != null && f.Length > 0) _folder.Text = f;
        }
    }
}