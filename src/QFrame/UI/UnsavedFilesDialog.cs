using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QFrame.UI
{
    /// <summary>Result chosen in the batched "save changes" dialog.</summary>
    public enum UnsavedChoice
    {
        Save,    // save every listed (modified) file
        Discard, // discard every modification
        Cancel   // abort the close entirely
    }

    /// <summary>
    /// Lists every modified document at once (like Visual Studio) so the user
    /// can decide in a single dialog whether to save all, discard all, or abort.
    /// </summary>
    public sealed class UnsavedFilesDialog : DialogBase
    {
        public UnsavedChoice Choice { get; private set; }

        private readonly ListView _list;

        public UnsavedFilesDialog(List<string> filePaths)
        {
            Text = "保存更改";
            ClientSize = new Size(480, 320);

            Label hint = new Label();
            hint.Text = "以下文件已修改但尚未保存。\r\n单击“保存”保存全部，单击“不保存”丢弃全部更改，或单击“取消”放弃关闭。";
            hint.SetBounds(16, 14, ClientSize.Width - 32, 44);
            hint.UseMnemonic = false;

            _list = new ListView();
            _list.SetBounds(16, 64, ClientSize.Width - 32, 200);
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _list.MultiSelect = false;
            _list.Columns.Add("名称", 170);
            _list.Columns.Add("路径", _list.Width - 170 - 8);
            if (filePaths != null)
            {
                foreach (string fp in filePaths)
                {
                    string name = Path.GetFileName(fp);
                    string dir = Path.GetDirectoryName(fp) ?? "";
                    _list.Items.Add(new ListViewItem(new[] { name, dir }));
                }
            }

            int bw = 96, bh = 30, gap = 10;
            int by = ClientSize.Height - 16 - bh;
            int right = ClientSize.Width - 16;

            Button cancel = new Button();
            cancel.Text = "取消(&C)";
            cancel.SetBounds(right - bw, by, bw, bh);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Click += delegate { Choice = UnsavedChoice.Cancel; DialogResult = DialogResult.Cancel; };

            Button discard = new Button();
            discard.Text = "不保存(&N)";
            discard.SetBounds(cancel.Left - gap - bw, by, bw, bh);
            discard.Click += delegate { Choice = UnsavedChoice.Discard; DialogResult = DialogResult.OK; };

            Button save = new Button();
            save.Text = "保存(&S)";
            save.SetBounds(discard.Left - gap - bw, by, bw, bh);
            save.Click += delegate { Choice = UnsavedChoice.Save; DialogResult = DialogResult.OK; };

            Controls.AddRange(new Control[] { hint, _list, save, discard, cancel });
            AcceptButton = save;
            CancelButton = cancel;
        }
    }
}
