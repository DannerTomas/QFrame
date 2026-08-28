using System;
using System.Threading;
using System.Windows.Forms;
using QFrame.UI;

namespace QFrame
{
    internal static class Program
    {
        private const int PER_MONITOR_AWARE_V2 = -4;
        private const int PROCESS_SYSTEM_DPI_AWARE = 1;
        private const int PROCESS_PER_MONITOR_DPI_AWARE = 2;
        private const int PROCESS_DPI_UNAWARE = 0;

        [STAThread]
        private static void Main(string[] args)
        {
            ApplyDpiMode();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            FileAssociation.Register();

            ThemeManager.Mode = AppSettings.Load().Theme;

            SplashForm splash = new SplashForm();
            splash.Show();
            Application.DoEvents();

            MainForm form = null;
            Exception initError = null;
            try
            {
                MainForm.LoadReporter = splash;
                form = new MainForm();
                if (args.Length > 0 && args[0].Length > 0)
                    form.OpenProjectFile(args[0]);
            }
            catch (Exception ex)
            {
                initError = ex;
            }
            finally
            {
                MainForm.LoadReporter = null;
            }

            if (initError != null)
            {
                try { splash.Close(); } catch { }
                ExceptionLog.Write("StartupError", initError);
                MessageBox.Show("程序启动失败：\n" + initError.Message, "QFrame",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try { splash.Close(); } catch { }

            // No project on the command line: offer the Visual-Studio-style
            // start page (recent projects / new / open / continue) first.
            if (args.Length == 0 || args[0] == null || args[0].Length == 0)
            {
                string toOpen;
                if (RunStartPage(form, out toOpen))
                {
                    // Load AFTER the start-page loop is gone: loading while the
                    // page's message loop is alive mis-parents the Queen
                    // WebBrowser ActiveX to a top-level window at (0,0).
                    if (!string.IsNullOrEmpty(toOpen)) form.OpenProjectFile(toOpen);
                    if (!form.IsDisposed) Application.Run(form);
                }
                return;
            }

            form.WindowState = FormWindowState.Normal;
            form.StartPosition = FormStartPosition.WindowsDefaultLocation;
            Application.Run(form);
        }

        /// <summary>
        /// Shows the start page modelessly and reacts to the user's choice via
        /// events. Returns true when the IDE should be entered, with
        /// projectToOpen set to the .qsln path to load (or null to continue
        /// without a project). Closing the window (X) with no choice exits the
        /// program. The new/open dialogs are owned by the page so it stays
        /// visible behind them without flicker. The project is deliberately NOT
        /// loaded here — only its path is returned.
        /// </summary>
        private static bool RunStartPage(MainForm form, out string projectToOpen)
        {
            AppSettings boot = AppSettings.Load();
            bool proceed = false;
            string pending = null;
            using (StartPageForm page = new StartPageForm(boot))
            {
                page.Chosen += (c) =>
                {
                    if (c == StartChoice.Continue)
                    {
                        proceed = true;
                        page.Close();
                    }
                    else if (c == StartChoice.RecentProject
                        && !string.IsNullOrEmpty(page.SelectedProjectPath))
                    {
                        pending = page.SelectedProjectPath;
                        proceed = true;
                        page.Close();
                    }
                    else if (c == StartChoice.NewProject)
                    {
                        string p = form.NewProject(page);
                        if (p != null) { pending = p; proceed = true; page.Close(); }
                    }
                    else if (c == StartChoice.OpenProject)
                    {
                        string p = form.OpenProject(page);
                        if (p != null) { pending = p; proceed = true; page.Close(); }
                    }
                };
                // Closing the window (X) with no choice => exit the program.
                Application.Run(page);
            }
            projectToOpen = pending;
            return proceed;
        }

        private static void ApplyDpiMode()
        {
            try
            {
                int mode = AppSettings.Load().DpiMode;
                if (mode == 2)
                {
                    // 高DPI关闭：显式声明 Unaware，固定 100% 渲染。必须在任何窗口
                    // （尤其是 WPF/AvalonEdit）创建之前调用，否则感知会被改写。
                    NativeMethods.SetProcessDpiAwareness(PROCESS_DPI_UNAWARE);
                    return;
                }                if (mode == 1)
                {
                    NativeMethods.SetProcessDpiAwareness(PROCESS_SYSTEM_DPI_AWARE);
                    return;
                }
                if (!NativeMethods.SetProcessDpiAwarenessContext(new IntPtr(PER_MONITOR_AWARE_V2)))
                    NativeMethods.SetProcessDpiAwareness(PROCESS_PER_MONITOR_DPI_AWARE);
            }
            catch
            {
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            ExceptionLog.Write("ThreadException", e.Exception);
            MessageBox.Show(
                "程序遇到未处理的异常，详细信息已写入日志:\n" + ExceptionLog.LogPath + "\n\n" + e.Exception.Message,
                "QFrame 异常", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            ExceptionLog.Write("UnhandledException", e.ExceptionObject as Exception);
        }
    }
}
