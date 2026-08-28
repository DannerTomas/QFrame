using System;
using System.Drawing;
using System.Windows.Forms;

namespace QFrame.UI
{
    public class DialogBase : Form
    {
        public DialogBase()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9f);
            AutoScaleMode = AutoScaleMode.None;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ThemeManager.Apply(this);
            double s = GetDpiScale();
            if (Math.Abs(s - 1.0) > 0.01)
                Scale(new SizeF((float)s, (float)s));
        }

        private double GetDpiScale()
        {
            try
            {
                using (Graphics g = CreateGraphics())
                    return Math.Max(0.5, g.DpiY / 96.0);
            }
            catch
            {
                return 1.0;
            }
        }
    }
}