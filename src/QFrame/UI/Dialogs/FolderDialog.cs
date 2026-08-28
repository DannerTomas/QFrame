using System;
using System.Drawing;
using System.Windows.Forms;

namespace QFrame.UI
{
    public sealed class FolderDialog : DialogBase
    {
        public string Value = "";

        private readonly ComboBox _folder;

        public FolderDialog(string title, string labelText, string[] folders)
        {
            Text = title;
            ClientSize = new Size(400, 150);
            Label l1 = new Label();
            l1.Text = labelText;
            l1.SetBounds(20, 28, 90, 22);
            _folder = new ComboBox();
            _folder.DropDownStyle = ComboBoxStyle.DropDown;
            _folder.Items.Add("(根目录)");
            for (int i = 0; i < folders.Length; i++)
                _folder.Items.Add(folders[i]);
            _folder.SelectedIndex = 0;
            _folder.SetBounds(116, 26, 264, 24);
            Button ok = new Button();
            ok.Text = "确定";
            ok.SetBounds(190, 90, 92, 28);
            ok.Click += delegate
            {
                string v = _folder.Text.Trim();
                if (v.Length == 0 || v == "(根目录)") v = "";
                Value = v.TrimStart('\\', '/').Replace('/', '\\');
                DialogResult = DialogResult.OK;
            };
            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.SetBounds(290, 90, 92, 28);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { l1, _folder, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _folder.Focus();
        }
    }
}