using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using Microsoft.CSharp;
using QFrame.Compiler;
using QFrame.Debugger;

namespace QFrame.Tests
{
    internal static class InstrumenterTests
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
            "            int uninit;\n" +
            "            int sum = Add(a, b);\n" +
            "            Console.WriteLine(sum);\n" +
            "        }\n" +
            "    }\n" +
            "}\n";

        public static void Run()
        {
            Instrumenter inst = new Instrumenter();
            InstrumentationResult res = inst.InstrumentFile(Sample, 0);
            string output = res.GetInstrumentedSource(0);
            Program.Check(output.IndexOf("Runtime.Hook(") >= 0, "instrument: hooks inserted");
            Program.Check(output.IndexOf("Runtime.Var(\"a\"") >= 0, "instrument: var capture a");
            Program.Check(output.IndexOf("Runtime.Var(\"x\"") >= 0, "instrument: param capture x");
            Program.Check(output.IndexOf("Runtime.Push();") >= 0, "instrument: Push at method entry");
            Program.Check(output.IndexOf("Runtime.Pop();") >= 0, "instrument: Pop at method exit");
            Program.Check(output.IndexOf("int uninit = default(int)") >= 0, "instrument: default-init rewrite");
            Program.Check(res.GetLineMap(0) != null && res.GetLineMap(0).Length > 0, "instrument: line map");

            int hooks = CountOccurrences(output, "Runtime.Hook(");
            int pushes = CountOccurrences(output, "Runtime.Push();");
            int pops = CountOccurrences(output, "Runtime.Pop();");
            Program.Check(hooks >= 7, "instrument: hook count >= 7 (got " + hooks + ")");
            Program.Check(pushes == 2 && pops == 3, "instrument: push/pop balanced (got " + pushes + "/" + pops + ")");

            CompileCheck(output);
        }

        private static void CompileCheck(string instrumented)
        {
            CSharpCodeProvider provider = new CSharpCodeProvider();
            CompilerParameters cp = new CompilerParameters();
            cp.GenerateExecutable = true;
            cp.OutputAssembly = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "QFrameInst_" + Guid.NewGuid().ToString("N") + ".exe");
            cp.CompilerOptions = "/optimize-";
            cp.ReferencedAssemblies.Add(BuildService.ResolveReference("System"));
            cp.ReferencedAssemblies.Add(BuildService.ResolveReference("System.Core"));
            CompilerResults cr = provider.CompileAssemblyFromSource(cp, new string[] { DebugRuntimeSource.Source, instrumented });
            bool ok = !cr.Errors.HasErrors;
            if (!ok)
            {
                string first = cr.Errors.Count > 0 ? cr.Errors[0].ToString() : "";
                Program.Check(false, "instrument: compiled clean (" + first + ")");
            }
            else
            {
                Program.Check(true, "instrument: compiled clean");
                try { System.IO.File.Delete(cp.OutputAssembly); } catch { }
            }
        }

        private static int CountOccurrences(string s, string needle)
        {
            int count = 0;
            int idx = 0;
            while ((idx = s.IndexOf(needle, idx)) >= 0)
            {
                count++;
                idx += needle.Length;
            }
            return count;
        }
    }
}