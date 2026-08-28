using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QFrame.UI
{
    public sealed class AboutDialog : DialogBase
    {
        private Panel _header;
        private Panel _info;
        private Label _appName;
        private Label _appVer;

        public AboutDialog()
        {
            Text = "关于 QFrame";
            ClientSize = new Size(400, 360);

            _header = new Panel();
            _header.SetBounds(0, 0, 400, 70);
            _header.BackColor = Color.FromArgb(42, 98, 168);
            _appName = new Label();
            _appName.Text = "QFrame 开发系统";
            _appName.Font = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold);
            _appName.ForeColor = Color.White;
            _appName.AutoSize = true;
            _appName.SetBounds(20, 14, 360, 28);
            _appVer = new Label();
            _appVer.Text = "版本 1.0.0";
            _appVer.ForeColor = Color.FromArgb(220, 232, 248);
            _appVer.AutoSize = true;
            _appVer.SetBounds(22, 44, 360, 20);
            _header.Controls.Add(_appName);
            _header.Controls.Add(_appVer);

            PictureBox iconBox = new PictureBox();
            iconBox.SetBounds(332, 11, 48, 48);
            iconBox.SizeMode = PictureBoxSizeMode.Zoom;
            try
            {
                using (Icon ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                {
                    if (ic != null) iconBox.Image = ic.ToBitmap();
                }
            }
            catch
            {
            }
            _header.Controls.Add(iconBox);

            string[] arch = new string[0];
            string[] rows = new string[]
            {
                "版本", "1.0.0",
                "作者", "FluidTeam",
                "框架版本", GetDotNetVersion(),
                "操作系统", GetOsName(),
                "系统体系结构", Environment.Is64BitOperatingSystem ? "64 位" : "32 位",
                "处理器", Environment.ProcessorCount + " 逻辑核心",
                "物理内存", GetTotalMemory(),
                "程序路径", System.IO.Path.GetDirectoryName(Application.ExecutablePath)
            };

            _info = new Panel();
            _info.SetBounds(20, 88, 360, 220);
            _info.BorderStyle = BorderStyle.FixedSingle;
            int y = 14;
            for (int i = 0; i < rows.Length; i += 2)
            {
                Label key = new Label();
                key.Text = rows[i];
                key.SetBounds(12, y, 96, 22);
                key.TextAlign = ContentAlignment.MiddleLeft;
                Label val = new Label();
                val.Text = rows[i + 1];
                val.SetBounds(112, y, 232, 22);
                val.TextAlign = ContentAlignment.MiddleLeft;
                val.AutoEllipsis = true;
                _info.Controls.Add(key);
                _info.Controls.Add(val);
                y += 26;
            }

            Button ok = new Button();
            ok.Text = "确定";
            ok.SetBounds(152, 322, 96, 30);
            ok.Click += delegate { DialogResult = DialogResult.OK; };

            Controls.Add(_header);
            Controls.Add(_info);
            Controls.Add(ok);
            AcceptButton = ok;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ThemeColors t = ThemeManager.Colors;
            _header.BackColor = Color.FromArgb(42, 98, 168);
            _appName.ForeColor = Color.White;
            _appVer.ForeColor = Color.FromArgb(220, 232, 248);
            foreach (Control c in _header.Controls) c.BackColor = Color.Transparent;
            _info.BackColor = t.ControlBg;
            foreach (Control c in _info.Controls) c.BackColor = Color.Transparent;
        }

        private static string GetDotNetVersion()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("Version");
                        if (v != null) return v.ToString();
                    }
                }
            }
            catch
            {
            }
            return "CLR " + Environment.Version.ToString();
        }

        private static string GetOsName()
        {
            string s = Environment.OSVersion.VersionString;
            s = s.Replace("Microsoft ", "").Replace("Windows", "Windows");
            int idx = s.IndexOf("Windows NT");
            string ver = idx >= 0 ? s.Substring(idx) : s;
            return ver;
        }

        private static string GetTotalMemory()
        {
            try
            {
                MEMORYSTATUSEX mem = new MEMORYSTATUSEX();
                mem.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref mem))
                {
                    double gb = (double)mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                    return gb.ToString("0.0") + " GB";
                }
            }
            catch
            {
            }
            return "未知";
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    }
}