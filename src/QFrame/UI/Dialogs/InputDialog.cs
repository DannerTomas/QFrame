using System;
using System.Drawing;
using System.Windows.Forms;

namespace QFrame.UI
{
    public sealed class InputDialog : DialogBase
    {
        public string Value = "";

        private readonly TextBox _value;

        public InputDialog(string title, string labelText, string initial)
        {
            Text = title;
            ClientSize = new Size(400, 130);
            Label l1 = new Label();
            l1.Text = labelText;
            l1.SetBounds(20, 28, 90, 22);
            _value = new TextBox();
            _value.SetBounds(116, 26, 264, 24);
            _value.Text = initial;
            _value.SelectAll();
            Button ok = new Button();
            ok.Text = "确定";
            ok.SetBounds(190, 78, 92, 28);
            ok.Click += delegate
            {
                if (_value.Text.Trim().Length == 0) return;
                Value = _value.Text;
                DialogResult = DialogResult.OK;
            };
            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.SetBounds(290, 78, 92, 28);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { l1, _value, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _value.Focus();
        }
    }
}