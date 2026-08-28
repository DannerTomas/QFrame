using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using QFrame.Compiler;
using QFrame.Project;

namespace QFrame.Tests
{
    internal static class BuildTests
    {
        public static void Run()
        {
            string dir = Path.Combine(Path.GetTempPath(), "QFrameTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                BuildAndRun(dir);
                ErrorMapping(dir);
                LibraryBuild(dir);
                SubFolderBuild(dir);
                LaunchConfig();
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void LaunchConfig()
        {
            ProcessStartInfo si = QFrame.MainForm.BuildRunProcessStartInfo(
                "app.exe", @"C:\proj\Demo.qsln", false, "");
            Program.Check(si.CreateNoWindow, "run: console window suppressed (no black flash)");
            Program.Check(!si.UseShellExecute, "run: uses redirection");
            Program.Check(si.RedirectStandardOutput && si.RedirectStandardError, "run: stdout+stderr redirected");
            Program.Check(si.RedirectStandardInput, "run: stdin redirected so console input/paste can reach the child");
            ProcessStartInfo dbg = QFrame.MainForm.BuildRunProcessStartInfo(
                "app.exe", @"C:\proj\Demo.qsln", true, "QFrameDebug_test");
            Program.Check(dbg.EnvironmentVariables["QFRAME_DEBUG_PIPE"] == "QFrameDebug_test", "run: debug pipe env set");
        }

        private static QProject MakeProject(string dir, string source, string name)
        {
            File.WriteAllText(Path.Combine(dir, "Program.cs"), source, Encoding.UTF8);
            QProject p = new QProject();
            p.Name = name;
            p.Path = Path.Combine(dir, name + ".qsln");
            p.AssemblyName = name;
            p.RootNamespace = name;
            p.OutputType = OutputKind.Console;
            p.Files.Add("Program.cs");
            return p;
        }

        private static void BuildAndRun(string dir)
        {
            string source =
                "using System;\n" +
                "namespace T\n" +
                "{\n" +
                "    internal static class Program\n" +
                "    {\n" +
                "        private static void Main(string[] args)\n" +
                "        {\n" +
                "            Console.WriteLine(\"Hello, QFrame!\");\n" +
                "        }\n" +
                "    }\n" +
                "}\n";
            QProject p = MakeProject(dir, source, "RunApp");
            BuildResult r = BuildService.Build(p, false);
            Program.Check(r.Success, "build: release success");
            if (r.Success)
            {
                Program.Check(File.Exists(r.OutputPath), "build: output exists");
                string output = RunAndCapture(r.OutputPath, dir);
                Program.Check(output.Contains("Hello, QFrame!"), "build: program output correct");
            }

            BuildResult r2 = BuildService.Build(p, true);
            Program.Check(r2.Success, "build: debug (instrumented) success");
            if (r2.Success)
            {
                string output = RunAndCapture(r2.OutputPath, dir);
                Program.Check(output.Contains("Hello, QFrame!"), "build: debug program output correct");
            }
        }

        private static void ErrorMapping(string dir)
        {
            string source =
                "using System;\n" +
                "namespace T\n" +
                "{\n" +
                "    internal static class Program\n" +
                "    {\n" +
                "        private static void Main()\n" +
                "        {\n" +
                "            int x = ;\n" +
                "        }\n" +
                "    }\n" +
                "}\n";
            QProject p = MakeProject(dir, source, "ErrApp");
            BuildResult r = BuildService.Build(p, false);
            Program.Check(!r.Success, "build: error detected");
            bool mapped = false;
            for (int i = 0; i < r.Errors.Count; i++)
            {
                ErrorItem e = r.Errors[i];
                if (e.IsError && e.Line == 8)
                {
                    mapped = true;
                    break;
                }
            }
            Program.Check(mapped, "build: error mapped to source line 8");

            BuildResult rd = BuildService.Build(p, true);
            bool mappedDbg = false;
            for (int i = 0; i < rd.Errors.Count; i++)
            {
                ErrorItem e = rd.Errors[i];
                if (e.IsError && e.Line == 8)
                {
                    mappedDbg = true;
                    break;
                }
            }
            Program.Check(mappedDbg, "build: debug error mapped to source line 8");
        }

        private static void LibraryBuild(string dir)
        {
            string libSource =
                "using System;\n" +
                "namespace MathLib\n" +
                "{\n" +
                "    public static class Calc\n" +
                "    {\n" +
                "        public static int Add(int a, int b)\n" +
                "        {\n" +
                "            return a + b;\n" +
                "        }\n" +
                "        public static string Greeting()\n" +
                "        {\n" +
                "            return \"Hello from lib!\";\n" +
                "        }\n" +
                "    }\n" +
                "}\n";
            File.WriteAllText(Path.Combine(dir, "Calc.cs"), libSource, Encoding.UTF8);
            QProject lib = new QProject();
            lib.Name = "MathLib";
            lib.Path = Path.Combine(dir, "MathLib.qsln");
            lib.AssemblyName = "MathLib";
            lib.RootNamespace = "MathLib";
            lib.OutputType = OutputKind.Library;
            lib.Files.Add("Calc.cs");
            lib.Save();

            BuildResult r = BuildService.Build(lib, false);
            Program.Check(r.Success, "dll: library release build success");
            Program.Check(r.Success && r.OutputPath.EndsWith(".dll"),
                "dll: output is .dll (got " + r.OutputPath + ")");
            Program.Check(r.Success && File.Exists(r.OutputPath),
                "dll: dll file exists");

            BuildResult rd = BuildService.Build(lib, true);
            Program.Check(rd.Success, "dll: library debug build success");
            Program.Check(rd.Success && rd.OutputPath.EndsWith(".dbg.dll"),
                "dll: debug output is .dbg.dll");

            string appSource =
                "using System;\n" +
                "using MathLib;\n" +
                "namespace App\n" +
                "{\n" +
                "    internal static class Program\n" +
                "    {\n" +
                "        private static void Main()\n" +
                "        {\n" +
                "            Console.WriteLine(Calc.Add(20, 22));\n" +
                "            Console.WriteLine(Calc.Greeting());\n" +
                "        }\n" +
                "    }\n" +
                "}\n";
            File.WriteAllText(Path.Combine(dir, "App.cs"), appSource, Encoding.UTF8);
            QProject app = new QProject();
            app.Name = "App";
            app.Path = Path.Combine(dir, "App.qsln");
            app.AssemblyName = "App";
            app.RootNamespace = "App";
            app.OutputType = OutputKind.Console;
            app.Files.Add("App.cs");
            app.AddReference(r.OutputPath);
            app.Save();

            BuildResult ra = BuildService.Build(app, false);
            Program.Check(ra.Success, "dll: app referencing dll builds");
            if (ra.Success)
            {
                string output = RunAndCapture(ra.OutputPath, dir);
                Program.Check(output.Contains("42") && output.Contains("Hello from lib!"),
                    "dll: app using dll runs correctly (got " + output.Trim() + ")");
            }
        }

        private static void SubFolderBuild(string dir)
        {
            Directory.CreateDirectory(Path.Combine(dir, "Models"));
            File.WriteAllText(Path.Combine(dir, "Models", "Calc.cs"),
                "using System;\nnamespace T.Models\n{\n    public static class Calc\n    {\n" +
                "        public static int Twice(int x)\n        {\n            return x * 2;\n        }\n    }\n}\n",
                Encoding.UTF8);
            File.WriteAllText(Path.Combine(dir, "Program.cs"),
                "using System;\nusing T.Models;\nnamespace T\n{\n    internal static class Program\n    {\n" +
                "        private static void Main()\n        {\n            Console.WriteLine(Calc.Twice(21));\n        }\n    }\n}\n",
                Encoding.UTF8);
            QProject p = new QProject();
            p.Name = "SubApp";
            p.Path = Path.Combine(dir, "SubApp.qsln");
            p.AssemblyName = "SubApp";
            p.RootNamespace = "T";
            p.OutputType = OutputKind.Console;
            p.Files.Add("Program.cs");
            p.Files.Add("Models\\Calc.cs");
            p.Save();

            BuildResult r = BuildService.Build(p, false);
            Program.Check(r.Success, "subfolder: build with subfolder file succeeds");
            if (r.Success)
            {
                string output = RunAndCapture(r.OutputPath, dir);
                Program.Check(output.Contains("42"), "subfolder: program output correct (got " + output.Trim() + ")");
            }

            BuildResult rd = BuildService.Build(p, true);
            Program.Check(rd.Success, "subfolder: debug build with subfolder file succeeds");
        }

        private static string RunAndCapture(string exe, string workDir)
        {
            try
            {
                Process p = new Process();
                p.StartInfo.FileName = exe;
                p.StartInfo.UseShellExecute = false;
                p.StartInfo.CreateNoWindow = true;
                p.StartInfo.WorkingDirectory = workDir;
                p.StartInfo.RedirectStandardOutput = true;
                p.StartInfo.RedirectStandardError = true;
                p.Start();
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit(15000);
                return stdout + stderr;
            }
            catch (Exception ex)
            {
                return "RUN-FAILED: " + ex.Message;
            }
        }
    }
}