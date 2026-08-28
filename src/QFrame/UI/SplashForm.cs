using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace QFrame.UI
{
    public interface ILoadProgress
    {
        void Set(int percent, string text);
    }

    public sealed class SplashForm : Form, ILoadProgress
    {
        private readonly PictureBox _logo;
        private readonly Label _title;
        private readonly Label _version;
        private readonly Label _status;
        private readonly ProgressBar _bar;
        public int ProgressPercent { get; private set; }

        public SplashForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(460, 280);
            Font = new Font("Microsoft YaHei UI", 9f);
            DoubleBuffered = true;

            bool dark = ThemeManager.IsDark;
            Color bg = ThemeManager.Colors.WindowBg;
            Color fg = ThemeManager.Colors.WindowText;
            Color dim = dark ? Color.FromArgb(150, 155, 165) : Color.FromArgb(110, 115, 125);
            BackColor = bg;
            ForeColor = fg;

            _logo = new PictureBox();
            _logo.Size = new Size(84, 84);
            _logo.SizeMode = PictureBoxSizeMode.Zoom;
            _logo.Image = BuildLogo();
            _logo.BackColor = Color.Transparent;
            Controls.Add(_logo);

            _title = new Label();
            _title.AutoSize = true;
            _title.Font = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold);
            _title.Text = "QFrame 开发系统";
            _title.BackColor = Color.Transparent;
            _title.ForeColor = fg;
            Controls.Add(_title);

            _version = new Label();
            _version.AutoSize = true;
            _version.ForeColor = dim;
            _version.Text = "版本 " + VersionString();
            _version.BackColor = Color.Transparent;
            Controls.Add(_version);

            _status = new Label();
            _status.AutoSize = false;
            _status.Dock = DockStyle.Bottom;
            _status.Height = 22;
            _status.Padding = new Padding(12, 0, 0, 0);
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.ForeColor = fg;
            _status.BackColor = Color.Transparent;
            _status.Text = "正在启动…";

            _bar = new ProgressBar();
            _bar.Dock = DockStyle.Bottom;
            _bar.Height = 3;
            _bar.Style = ProgressBarStyle.Blocks;
            _bar.Minimum = 0;
            _bar.Maximum = 100;
            _bar.Value = 0;

            Controls.Add(_bar);
            Controls.Add(_status);

            _logo.Location = new Point((Width - _logo.Width) / 2, 30);
            _title.Location = new Point((Width - _title.PreferredWidth) / 2, 130);
            _version.Location = new Point((Width - _version.PreferredWidth) / 2, 160);
        }

        private static string VersionString()
        {
            try { return Assembly.GetExecutingAssembly().GetName().Version.ToString(); }
            catch { return "1.0.0.0"; }
        }

        private static Image BuildLogo()
        {
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null) return icon.ToBitmap();
            }
            catch { }
            return BuildFallbackLogo(84);
        }

        private static Image BuildFallbackLogo(int size)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                int pad = (int)(size * 0.12);
                Rectangle rc = new Rectangle(pad, pad, size - pad * 2, size - pad * 2);
                using (var lg = new LinearGradientBrush(rc, Color.FromArgb(74, 144, 226), Color.FromArgb(40, 92, 168), 45f))
                    g.FillRoundedRectangle(rc, (int)(size * 0.18), lg);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString("Q", new Font("Microsoft YaHei UI", (int)(size * 0.5), FontStyle.Bold),
                        Brushes.White, rc, sf);
                }
            }
            return bmp;
        }

        public void Set(int percent, string text)
        {
            if (InvokeRequired)
            {
                try { Invoke((Action)(() => Set(percent, text))); } catch { }
                return;
            }
            try
            {
                if (percent < 0) percent = 0;
                if (percent > 100) percent = 100;
                ProgressPercent = percent;
                _bar.Value = percent;
                if (!string.IsNullOrEmpty(text)) _status.Text = text;
            }
            catch { }
        }
    }

    public static class GraphicsRoundRect
    {
        public static void FillRoundedRectangle(this Graphics g, Rectangle rc, int radius, Brush brush)
        {
            using (var path = RoundedRectPath(rc, radius))
                g.FillPath(brush, path);
        }

        private static GraphicsPath RoundedRectPath(Rectangle rc, int radius)
        {
            int d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(rc.X, rc.Y, d, d, 180, 90);
            p.AddArc(rc.X + rc.Width - d, rc.Y, d, d, 270, 90);
            p.AddArc(rc.X + rc.Width - d, rc.Y + rc.Height - d, d, d, 0, 90);
            p.AddArc(rc.X, rc.Y + rc.Height - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
