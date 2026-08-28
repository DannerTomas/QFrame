using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QFrame.UI
{
    public sealed class ReferenceDialog : DialogBase
    {
        private readonly CheckedListBox _list;
        public List<string> Selected = new List<string>();

        public ReferenceDialog()
        {
            Text = "添加程序集引用";
            ClientSize = new Size(360, 420);
            Label l1 = new Label();
            l1.Text = "选择要引用的 .NET Framework 程序集:";
            l1.SetBounds(20, 16, 320, 22);
            _list = new CheckedListBox();
            _list.CheckOnClick = true;
            _list.SetBounds(20, 44, 320, 300);
            string[] known =
            {
                "System", "System.Core", "System.Data", "System.Data.DataSetExtensions",
                "System.Drawing", "System.Windows.Forms", "System.Xml", "System.Xml.Linq",
                "System.Configuration", "System.Net", "System.Web", "System.Web.Extensions",
                "System.Design", "System.DirectoryServices", "System.Management",
                "System.Runtime.Serialization", "System.ServiceModel", "System.Transactions",
                "System.Numerics", "System.IO.Compression", "System.IO.Compression.FileSystem",
                "System.ComponentModel.DataAnnotations", "System.Windows.Forms.DataVisualization",
                "System.Xaml", "System.Windows", "System.ServiceProcess"
            };
            for (int i = 0; i < known.Length; i++)
                _list.Items.Add(known[i]);
            Button browse = new Button();
            browse.Text = "浏览 .dll...";
            browse.SetBounds(20, 360, 96, 30);
            browse.Click += delegate
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Title = "选择 .NET 程序集 (.dll)";
                    ofd.Filter = "程序集文件 (*.dll)|*.dll|所有文件 (*.*)|*.*";
                    ofd.Multiselect = true;
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        for (int i = 0; i < ofd.FileNames.Length; i++)
                        {
                            if (!_list.Items.Contains(ofd.FileNames[i]))
                                _list.Items.Add(ofd.FileNames[i], true);
                        }
                    }
                }
            };
            Button ok = new Button();
            ok.Text = "确定";
            ok.SetBounds(164, 360, 88, 30);
            ok.Click += delegate
            {
                for (int i = 0; i < _list.Items.Count; i++)
                {
                    if (_list.GetItemChecked(i))
                        Selected.Add(_list.Items[i].ToString());
                }
                DialogResult = DialogResult.OK;
            };
            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.SetBounds(260, 360, 88, 30);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { l1, _list, browse, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}