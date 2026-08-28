using System;
using System.Drawing;
using System.Windows.Forms;

namespace QFrame.UI
{
    public sealed class FindReplaceDialog : DialogBase
    {
        private readonly TextBox _find;
        private readonly TextBox _replace;
        private readonly CheckBox _case;
        private readonly Action<string, string, bool, bool> _action;

        public FindReplaceDialog(bool replaceMode, string initial, Action<string, string, bool, bool> action)
        {
            _action = action;
            Text = replaceMode ? "查找和替换" : "查找";
            ClientSize = new Size(420, replaceMode ? 200 : 150);
            Label l1 = new Label();
            l1.Text = "查找内容:";
            l1.SetBounds(20, 26, 80, 22);
            _find = new TextBox();
            _find.Text = initial;
            _find.SetBounds(104, 24, 290, 24);
            _case = new CheckBox();
            _case.Text = "区分大小写";
            _case.SetBounds(104, 56, 140, 22);
            Button next = new Button();
            next.Text = "查找下一个";
            next.SetBounds(104, 84, 110, 28);
            next.Click += delegate { Invoke(false); };
            Button close = new Button();
            close.Text = "关闭";
            close.SetBounds(298, 84, 96, 28);
            close.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(l1);
            Controls.Add(_find);
            Controls.Add(_case);
            Controls.Add(next);
            Controls.Add(close);
            if (replaceMode)
            {
                Label l2 = new Label();
                l2.Text = "替换为:";
                l2.SetBounds(20, 110, 80, 22);
                _replace = new TextBox();
                _replace.SetBounds(104, 108, 290, 24);
                Button rep = new Button();
                rep.Text = "替换";
                rep.SetBounds(104, 140, 110, 28);
                rep.Click += delegate { Invoke(false); };
                Button repAll = new Button();
                repAll.Text = "全部替换";
                repAll.SetBounds(220, 140, 110, 28);
                repAll.Click += delegate
                {
                    if (_action != null)
                        _action(_find.Text, _replace.Text, _case.Checked, true);
                };
                Controls.Add(l2);
                Controls.Add(_replace);
                Controls.Add(rep);
                Controls.Add(repAll);
            }
            else
            {
                _replace = null;
            }
            AcceptButton = next;
            CancelButton = close;
            Shown += delegate
            {
                _find.Focus();
                _find.SelectAll();
            };
        }

        private void Invoke(bool replace)
        {
            if (_action != null)
                _action(_find.Text, _replace != null ? _replace.Text : "", _case.Checked, replace);
        }
    }
}