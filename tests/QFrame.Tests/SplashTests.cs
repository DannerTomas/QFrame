using System;
using System.Threading;
using System.Windows.Forms;
using QFrame.UI;

namespace QFrame.Tests
{
    internal static class SplashTests
    {
        public static void Run()
        {
            SplashForm splash = null;
            Exception threadEx = null;
            Thread t = new Thread(() =>
            {
                try
                {
                    splash = new SplashForm();
                    Program.Check(splash.ProgressPercent == 0, "splash: 初始进度为 0");
                    Program.Check(splash.Width > 0 && splash.Height > 0, "splash: 窗口尺寸有效");
                    splash.Set(40, "正在加载…");
                    splash.Set(100, "就绪");
                    Program.Check(splash.ProgressPercent == 100, "splash: 进度可更新到 100");
                }
                catch (Exception ex)
                {
                    threadEx = ex;
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join(5000);
            Program.Check(threadEx == null, "splash: 构造与更新无异常" + (threadEx == null ? "" : " (" + threadEx.Message + ")"));
        }
    }
}
