using System;
using System.Collections.Generic;
using QFrame.IntelliSense;

namespace QFrame.Tests
{
    internal static class AnalyzerTests
    {
        public static void Run()
        {
            RoslynAnalyzer a = new RoslynAnalyzer();

            List<RoslynAnalyzer.CodeDiagnostic> diags =
                a.GetDiagnostics("t.cs", "class C { void M() { int x = ; } }");
            Program.Check(diags != null && diags.Count > 0,
                "analyzer: detects syntax error diagnostic (got " + (diags == null ? "null" : diags.Count.ToString()) + ")");
            bool hasError = diags != null && diags.Exists(d => d.IsError);
            Program.Check(hasError, "analyzer: reports at least one error severity");

            string memberText = "using System;\nclass C { void M() { Console. } }";
            CompletionResult comp = a.GetCompletions("t.cs", memberText, 1, 29);
            Program.Check(comp != null, "analyzer: completions returns a result");
            Program.Check(comp != null && comp.Items.Count > 0,
                "analyzer: member completion yields items (got " + (comp == null ? -1 : comp.Items.Count) + ")");
            bool hasWriteLine = comp != null && comp.Items.Exists(i => i.Display == "WriteLine");
            Program.Check(hasWriteLine, "analyzer: suggests Console.WriteLine for 'Console.'");

            // Cross-file project analysis: a type defined in another project file must resolve.
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "QFrameXProj_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                string fileB = System.IO.Path.Combine(dir, "Other.cs");
                string fileA = System.IO.Path.Combine(dir, "Main.cs");
                System.IO.File.WriteAllText(fileB, "namespace Lib { public class Widget { public void Activate() { } } }");
                System.IO.File.WriteAllText(fileA, "using Lib;\nclass Program { void Run() { Widget w = new Widget(); w.Activate(); } }");

                RoslynAnalyzer p = new RoslynAnalyzer();
                List<string> files = new List<string> { fileA, fileB };
                p.SetProject(files, new List<string>());

                // The cross-file type reference must NOT raise a "type or namespace not found" error.
                string aText = System.IO.File.ReadAllText(fileA);
                p.UpdateFile(fileA, aText);
                List<RoslynAnalyzer.CodeDiagnostic> pdiags = p.GetDiagnostics(fileA);
                bool falseMissing = pdiags.Exists(d => d.Message.IndexOf("Widget") >= 0 && d.Message.IndexOf("找不到") >= 0);
                Program.Check(!falseMissing, "analyzer: cross-file type resolves (no false 'Widget not found')");
                Program.Check(pdiags != null && pdiags.Count == 0,
                    "analyzer: cross-file project has no errors (got " + (pdiags == null ? "null" : pdiags.Count.ToString()) + ")");

                // Completion in fileA should suggest the project type Widget.
                string compText = "using Lib;\nclass Program { void Run() { Widget w = new W } }";
                p.UpdateFile(fileA, compText);
                CompletionResult pcomp = p.GetCompletions(fileA, 1, 41);
                bool hasWidget = pcomp != null && pcomp.Items.Exists(i => i.Display == "Widget");
                Program.Check(hasWidget, "analyzer: completion suggests cross-file type Widget");
            }
            finally
            {
                try { System.IO.Directory.Delete(dir, true); } catch { }
            }
        }

        public static void RunDuplicateCheck()
        {
            // Mirror the real flow: SetProject receives raw Path.Combine-style paths,
            // while UpdateFile receives a GetFullPath-normalized path. If those keys
            // ever differ, a file would be added twice and produce "already contains
            // a definition" / "already defines a member" errors.
            // Build a small synthetic but valid multi-file project.
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "QFrameDup_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                string programCs = System.IO.Path.Combine(dir, "Program.cs");
                string otherCs = System.IO.Path.Combine(dir, "Other.cs");
                System.IO.File.WriteAllText(programCs,
                    "using System;\nnamespace App { public class Program { public void Run() { Console.WriteLine(1); } } }");
                System.IO.File.WriteAllText(otherCs,
                    "namespace App { public class Other { public void Go() { } } }");

                RoslynAnalyzer a = new RoslynAnalyzer();
                List<string> files = new List<string>
                {
                    System.IO.Path.Combine(dir, "Program.cs"),
                    System.IO.Path.Combine(dir, "Other.cs")
                };
                a.SetProject(files, new List<string>());

                // Update via a differently-cased / GetFullPath-normalized path.
                string variant = System.IO.Path.GetFullPath(programCs).ToUpperInvariant();
                a.UpdateFile(variant,
                    "using System;\nnamespace App { public class Program { public void Run() { Console.WriteLine(1); } public void Run(int x) { } } }");

                var diags = a.GetDiagnostics(variant);
                bool dup = false;
                if (diags != null)
                {
                    foreach (var d in diags)
                    {
                        if (d.Message.IndexOf("already contains") >= 0 ||
                            d.Message.IndexOf("已经包含") >= 0 ||
                            d.Message.IndexOf("already defines") >= 0 ||
                            d.Message.IndexOf("已定义") >= 0)
                        {
                            dup = true;
                            break;
                        }
                    }
                }
                Program.Check(!dup, "analyzer: same file via alternate path is not duplicated");
            }
            finally
            {
                try { System.IO.Directory.Delete(dir, true); } catch { }
            }
        }
    }
}
