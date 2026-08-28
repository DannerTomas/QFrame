using System;
using System.Collections.Generic;

namespace QFrame.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failures;
        private static readonly List<string> _failuresList = new List<string>();

        [STAThread]
        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            if (args.Length > 0 && args[0] == "--screenshot")
            {
                string outPath = args.Length > 1 ? args[1] : @"C:\Tools\QFrame\bin\qframe_screenshot.png";
                ScreenshotTests.Run(outPath);
                return 0;
            }
            if (args.Length > 0 && args[0] == "--debug")
            {
                Run("调试端到端", DebugEndToEndTests.Run);
                Console.WriteLine("通过: " + _passed + ", 失败: " + _failures);
                return _failures;
            }
            if (args.Length > 0 && args[0] == "--steprepro")
            {
                Run("步进回归", StepReproTests.Run);
                Console.WriteLine("通过: " + _passed + ", 失败: " + _failures);
                return _failures;
            }
            Run("编辑器核心", EditorTests.Run);
            Run("Roslyn 分析", AnalyzerTests.Run);
            Run("Roslyn 重复文件", AnalyzerTests.RunDuplicateCheck);
            Run("跨文件补全", CompletionCrossFileTests.Run);
            Run("字符串字面量", StringLiteralTests.Run);
            Run("文本渲染", RenderDiag.Run);
            Run("项目文件", ProjectTests.Run);
            Run("源码插桩", InstrumenterTests.Run);
            Run("编译服务", BuildTests.Run);
            Run("调试端到端", DebugEndToEndTests.Run);
            Run("步进回归", StepReproTests.Run);
            Run("文件关联", FileAssociationTests.Run);
            Run("Queen", QueenTests.Run);
            Run("启动加载", SplashTests.Run);
            Run("主题", ThemeTests.Run);
            Run("高DPI", DpiTests.Run);
            Console.WriteLine();
            Console.WriteLine("通过: " + _passed + ", 失败: " + _failures);
            if (_failures > 0)
            {
                Console.WriteLine("失败详情:");
                foreach (string f in _failuresList)
                    Console.WriteLine("  " + f);
            }
            return _failures;
        }

        public static void Check(bool cond, string name)
        {
            if (cond)
            {
                _passed++;
                Console.WriteLine("  PASS " + name);
            }
            else
            {
                _failures++;
                _failuresList.Add(name);
                Console.WriteLine("  FAIL " + name);
            }
        }

        private static void Run(string suite, Action action)
        {
            Console.WriteLine("== " + suite + " ==");
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Check(false, suite + " 异常: " + ex.Message);
            }
        }
    }
}