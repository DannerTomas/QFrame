using System;
using QFrame.UI;

namespace QFrame.Tests
{
    internal static class ThemeTests
    {
        public static void Run()
        {
            TestExceptionLog();
            ThemeMode original = ThemeManager.Mode;
            try
            {
                ThemeManager.Mode = ThemeMode.Light;
                Program.Check(!ThemeManager.IsDark, "theme: light is not dark");
                Program.Check(ThemeManager.Colors.EditorBg == System.Drawing.Color.White, "theme: light editor bg");

                ThemeManager.Mode = ThemeMode.Dark;
                Program.Check(ThemeManager.IsDark, "theme: dark is dark");
                Program.Check(ThemeManager.Colors.EditorBg.R < 100, "theme: dark editor bg dark");
                Program.Check(ThemeManager.Colors.KeywordColor != System.Drawing.Color.Empty, "theme: keyword color set");
                Program.Check(ThemeManager.Colors.CompletionBg != System.Drawing.Color.Empty, "theme: completion color set");

                ThemeManager.Mode = ThemeMode.FollowSystem;
                bool sysDark = !ThemeManager.SystemUsesLightTheme();
                Program.Check(ThemeManager.IsDark == sysDark, "theme: follow system matches registry");
            }
            finally
            {
                ThemeManager.Mode = original;
            }
        }

        private static void TestExceptionLog()
        {
            try
            {
                string path = QFrame.ExceptionLog.LogPath;
                string old = QFrame.ExceptionLog.ReadLog();
                QFrame.ExceptionLog.Write("test", new InvalidOperationException("boom test"));
                string now = QFrame.ExceptionLog.ReadLog();
                Program.Check(now.Length > old.Length && now.IndexOf("boom test") >= 0 && now.IndexOf("Stack:") >= 0,
                    "exception log: written with stack trace");
                try { System.IO.File.Delete(path); } catch { }
            }
            catch
            {
                Program.Check(false, "exception log: write failed");
            }
        }
    }
}