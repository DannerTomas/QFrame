using System;
using System.Drawing;
using System.Windows.Forms;
using QFrame.Project;

namespace QFrame.UI
{
    public sealed class ProjectPropertiesDialog : DialogBase
    {
        private readonly QProject _project;
        private readonly ComboBox _output;
        private readonly TextBox _asmName;
        private readonly TextBox _ns;
        private readonly ComboBox _startup;
        private readonly ListBox _refs;
        private readonly Button _removeRef;
        private readonly Button _addRef;

        public ProjectPropertiesDialog(QProject project)
        {
            _project = project;
            Text = "项目属性 - " + project.Name;
            ClientSize = new Size(520, 420);
            Label l1 = new Label();
            l1.Text = "输出类型:";
            l1.SetBounds(24, 26, 90, 22);
            _output = new ComboBox();
            _output.DropDownStyle = ComboBoxStyle.DropDownList;
            _output.Items.Add("控制台应用程序");
            _output.Items.Add("Windows 应用程序");
            _output.Items.Add("类库");
            _output.SelectedIndex = project.OutputType == OutputKind.Windows ? 1 :
                project.OutputType == OutputKind.Library ? 2 : 0;
            _output.SetBounds(120, 24, 200, 24);
            Label l2 = new Label();
            l2.Text = "程序集名称:";
            l2.SetBounds(24, 62, 90, 22);
            _asmName = new TextBox();
            _asmName.Text = project.AssemblyName;
            _asmName.SetBounds(120, 60, 200, 24);
            Label l3 = new Label();
            l3.Text = "默认命名空间:";
            l3.SetBounds(24, 98, 90, 22);
            _ns = new TextBox();
            _ns.Text = project.RootNamespace;
            _ns.SetBounds(120, 96, 200, 24);
            Label l4 = new Label();
            l4.Text = "启动文件:";
            l4.SetBounds(24, 134, 90, 22);
            _startup = new ComboBox();
            _startup.DropDownStyle = ComboBoxStyle.DropDownList;
            _startup.Items.Add("(自动检测)");
            for (int i = 0; i < project.Files.Count; i++)
                _startup.Items.Add(project.Files[i]);
            int si = 0;
            for (int i = 1; i < _startup.Items.Count; i++)
            {
                if (_startup.Items[i].ToString() == project.StartupFile) { si = i; break; }
            }
            _startup.SelectedIndex = si;
            _startup.SetBounds(120, 132, 200, 24);
            Label l5 = new Label();
            l5.Text = "引用:";
            l5.SetBounds(24, 170, 90, 22);
            _refs = new ListBox();
            _refs.SetBounds(120, 168, 240, 190);
            _refs.SelectedIndexChanged += delegate
            {
                _removeRef.Enabled = _refs.SelectedIndex >= 0;
            };
            for (int i = 0; i < project.References.Count; i++)
                _refs.Items.Add(project.References[i]);
            _addRef = new Button();
            _addRef.Text = "添加引用...";
            _addRef.SetBounds(374, 168, 130, 28);
            _addRef.Click += delegate { AddReference(); };
            _removeRef = new Button();
            _removeRef.Text = "移除引用";
            _removeRef.SetBounds(374, 204, 130, 28);
            _removeRef.Enabled = false;
            _removeRef.Click += delegate
            {
                if (_refs.SelectedIndex >= 0 && _refs.SelectedIndex < _refs.Items.Count)
                {
                    _refs.Items.RemoveAt(_refs.SelectedIndex);
                    if (_refs.Items.Count == 0) _removeRef.Enabled = false;
                }
            };
            Button ok = new Button();
            ok.Text = "确定";
            ok.SetBounds(316, 378, 96, 30);
            ok.Click += delegate { SaveAndClose(); };
            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.SetBounds(420, 378, 96, 30);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { l1, _output, l2, _asmName, l3, _ns, l4, _startup,
                l5, _refs, _addRef, _removeRef, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void AddReference()
        {
            using (ReferenceDialog dlg = new ReferenceDialog())
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    foreach (string r in dlg.Selected)
                    {
                        if (!_refs.Items.Contains(r))
                            _refs.Items.Add(r);
                    }
                }
            }
        }

        private void SaveAndClose()
        {
            _project.OutputType = _output.SelectedIndex == 1 ? OutputKind.Windows :
                _output.SelectedIndex == 2 ? OutputKind.Library : OutputKind.Console;
            _project.AssemblyName = _asmName.Text.Trim();
            _project.RootNamespace = _ns.Text.Trim();
            _project.StartupFile = _startup.SelectedIndex > 0 ? _startup.Text : "";
            _project.References.Clear();
            for (int i = 0; i < _refs.Items.Count; i++)
                _project.References.Add(_refs.Items[i].ToString());
            DialogResult = DialogResult.OK;
        }
    }
}