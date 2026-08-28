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
    internal static class DebugEndToEndTests
    {
        private const string Sample =
            "using System;\n" +
            "namespace T\n" +
            "{\n" +
            "    internal static class Program\n" +
            "    {\n" +
            "        private static int Add(int x, int y)\n" +
            "        {\n" +
            "            int z = x + y;\n" +
            "            return z;\n" +
            "        }\n" +
            "        private static void Main()\n" +
            "        {\n" +
            "            int a = 1;\n" +
            "            int b = 2;\n" +
            "            int sum = Add(a, b);\n" +
            "            Console.WriteLine(sum);\n" +
            "        }\n" +
            "    }\n" +
            "}\n";

        private sealed class Hit
        {
            public int FileId;
            public int Line;
            public int Depth;
            public DebugLocals Locals;
        }

        private static DebugSession _session;
        private static readonly List<Hit> Hits = new List<Hit>();
        private static readonly object Sync = new object();
        private static ManualResetEvent _done;
        private static bool _readyFired;

        public static void Run()
        {
            string dir = Path.Combine(Path.GetTempPath(), "QFrameTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            Process proc = null;
            try
            {
                File.WriteAllText(Path.Combine(dir, "Program.cs"), Sample, Encoding.UTF8);
                QProject p = new QProject();
                p.Name = "DbgApp";
                p.Path = Path.Combine(dir, "DbgApp.qsln");
                p.AssemblyName = "DbgApp";
                p.RootNamespace = "DbgApp";
                p.OutputType = OutputKind.Console;
                p.Files.Add("Program.cs");

                BuildResult br = BuildService.Build(p, true);
                if (!br.Success)
                {
                    Program.Check(false, "debug: instrumented build success");
                    return;
                }

                string pipeName = "QFrameTest_" + Guid.NewGuid().ToString("N");
                _done = new ManualResetEvent(false);
                Hits.Clear();
                _readyFired = false;
                _session = new DebugSession();
                _session.Hit += OnHit;
                _session.Ready += OnReady;
                _session.Disconnected += OnDisconnected;
                _session.Start(pipeName);

                proc = Spawn(br.OutputPath, pipeName);
                bool finished = _done.WaitOne(30000);

                Program.Check(finished, "debug: session finished in time");
                Program.Check(Hits.Count == 5, "debug: expected 5 hits (got " + Hits.Count + ")");
                if (Hits.Count == 5)
                {
                    int[] expectedLines = { 12, 13, 14, 7, 15 };
                    bool linesOk = true;
                    for (int i = 0; i < 5; i++)
                    {
                        if (Hits[i].FileId != 0 || Hits[i].Line - 1 != expectedLines[i]) linesOk = false;
                    }
                    Program.Check(linesOk, "debug: hit order/lines correct");
                    Program.Check(GetLocal(Hits[1], "a") == "1", "debug: locals a=1 at breakpoint");
                    Program.Check(GetLocal(Hits[2], "b") == "2", "debug: locals b=2 at call line");
                    Program.Check(GetLocal(Hits[3], "x") == "1" && GetLocal(Hits[3], "y") == "2",
                        "debug: params x=1 y=2 in callee");
                    Program.Check(Hits[3].Depth == 2, "debug: callee depth 2");
                    Program.Check(GetLocal(Hits[4], "sum") == "3", "debug: locals sum=3 after return");
                }
                if (proc != null)
                {
                    try
                    {
                        if (!proc.HasExited) proc.WaitForExit(5000);
                        Program.Check(proc.HasExited, "debug: process exited");
                        if (proc.HasExited)
                            Program.Check(proc.ExitCode == 0, "debug: exit code 0");
                    }
                    catch
                    {
                    }
                }
            }
            finally
            {
                if (proc != null)
                {
                    try { if (!proc.HasExited) proc.Kill(); } catch { }
                    try { proc.Dispose(); } catch { }
                }
                if (_session != null)
                {
                    try { _session.Dispose(); } catch { }
                }
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static string GetLocal(Hit h, string name)
        {
            for (int i = 0; i < h.Locals.Items.Count; i++)
            {
                if (h.Locals.Items[i].Key == name) return h.Locals.Items[i].Value;
            }
            return null;
        }

        private static Process Spawn(string exe, string pipeName)
        {
            Process p = new Process();
            p.StartInfo.FileName = exe;
            p.StartInfo.UseShellExecute = false;
            p.StartInfo.CreateNoWindow = true;
            p.StartInfo.RedirectStandardOutput = true;
            p.StartInfo.RedirectStandardError = true;
            p.StartInfo.EnvironmentVariables["QFRAME_DEBUG_PIPE"] = pipeName;
            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data != null) Console.WriteLine("[child-out] " + e.Data);
            };
            p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data != null) Console.WriteLine("[child-err] " + e.Data);
            };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return p;
        }

        private static void OnReady()
        {
            lock (Sync)
            {
                if (_readyFired) return;
                _readyFired = true;
            }
        }

        private static void OnDisconnected()
        {
            try { _done.Set(); }
            catch { }
        }

        private static void OnHit(int fileId, int line, int depth, DebugLocals locals)
        {
            lock (Sync)
            {
                Hit h = new Hit();
                h.FileId = fileId;
                h.Line = line;
                h.Depth = depth;
                h.Locals = locals;
                Hits.Add(h);
                int idx = Hits.Count - 1;
                string[] bps = new string[] { "0:14" };
                try
                {
                    switch (idx)
                    {
                        case 0: _session.Continue(bps); break;
                        case 1: _session.StepInto(bps); break;
                        case 2: _session.StepInto(bps); break;
                        case 3: _session.StepOut(bps); break;
                        case 4: _session.Continue(bps); break;
                        default: _session.Continue(new string[0]); break;
                    }
                }
                catch
                {
                }
            }
        }
    }
}