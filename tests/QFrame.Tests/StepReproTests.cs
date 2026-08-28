using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using QFrame.Compiler;
using QFrame.Debugger;
using QFrame.Project;

namespace QFrame.Tests
{
    internal static class StepReproTests
    {
        private const string Sample =
            "using System;\n" +
            "namespace T\n" +
            "{\n" +
            "    internal static class Program\n" +
            "    {\n" +
            "        private static void Main()\n" +
            "        {\n" +
            "            int a = 1;\n" +
            "            int b = 2;\n" +
            "            int c = a + b;\n" +
            "            Console.WriteLine(c);\n" +
            "        }\n" +
            "    }\n" +
            "}\n";

        public static void Run()
        {
            string dir = Path.Combine(Path.GetTempPath(), "QFrameStep_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            Process proc = null;
            DebugSession session = null;
            try
            {
                File.WriteAllText(Path.Combine(dir, "Program.cs"), Sample, Encoding.UTF8);
                QProject p = new QProject();
                p.Name = "StepApp";
                p.Path = Path.Combine(dir, "StepApp.qsln");
                p.AssemblyName = "StepApp";
                p.RootNamespace = "StepApp";
                p.OutputType = OutputKind.Console;
                p.Files.Add("Program.cs");

                BuildResult br = BuildService.Build(p, true);
                if (!br.Success)
                {
                    Program.Check(false, "step: instrumented build success");
                    return;
                }

                string pipeName = "QFrameStep_" + Guid.NewGuid().ToString("N");
                List<string> hits = new List<string>();
                ManualResetEvent hitEvent = new ManualResetEvent(false);
                ManualResetEvent doneEvent = new ManualResetEvent(false);
                session = new DebugSession();
                session.Hit += delegate(int fileId, int line, int depth, DebugLocals locals)
                {
                    lock (hits)
                    {
                        hits.Add(fileId + ":" + line);
                        hitEvent.Set();
                    }
                };
                session.Disconnected += delegate { doneEvent.Set(); };
                session.Start(pipeName);

                proc = new Process();
                proc.StartInfo.FileName = br.OutputPath;
                proc.StartInfo.UseShellExecute = false;
                proc.StartInfo.CreateNoWindow = true;
                proc.StartInfo.RedirectStandardOutput = true;
                proc.StartInfo.RedirectStandardError = true;
                proc.StartInfo.EnvironmentVariables["QFRAME_DEBUG_PIPE"] = pipeName;
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                int steps = 0;
                bool done = false;
                while (!done && steps < 20)
                {
                    bool got = hitEvent.WaitOne(15000);
                    if (!got)
                    {
                        Program.Check(false, "step: no hit within 15s (stuck at step " + steps + ")");
                        return;
                    }
                    hitEvent.Reset();
                    string cur;
                    lock (hits) { cur = hits[hits.Count - 1]; }
                    steps++;
                    string[] bps = new string[] { "0:15" };
                    session.StepOver(bps);
                    if (cur == "0:11")
                    {
                        done = true;
                    }
                }

                if (done)
                {
                    bool exited = proc.WaitForExit(15000);
                    Program.Check(exited, "step: process exited after last step");
                    Program.Check(doneEvent.WaitOne(5000), "step: disconnect fired");
                    Program.Check(steps == 4, "step: expected 4 steps (got " + steps + ")");
                    Program.Check(hits.Count == 4, "step: expected 4 hits (got " + hits.Count + ")");
                }
                else
                {
                    Program.Check(false, "step: did not reach last line");
                }
            }
            finally
            {
                if (proc != null)
                {
                    try { if (!proc.HasExited) proc.Kill(); } catch { }
                    try { proc.Dispose(); } catch { }
                }
                if (session != null)
                {
                    try { session.Dispose(); } catch { }
                }
                try { Directory.Delete(dir, true); } catch { }
            }
        }
    }
}