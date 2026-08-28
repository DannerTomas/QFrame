using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using QFrame.Project;

namespace QFrame.Tests
{
    internal static class ProjectTests
    {
        public static void Run()
        {
            string dir = Path.Combine(Path.GetTempPath(), "QFrameTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                RoundTrip(dir);
                Templates(dir);
                LoadMissingFile(dir);
                Skeleton(dir);
                Discovery(dir);
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void Skeleton(string dir)
        {
            string s = QProject.GenerateClassSkeleton("Person", "Demo.Models");
            Program.Check(s.Contains("using System;"), "skeleton: using present");
            Program.Check(s.Contains("namespace Demo.Models"), "skeleton: namespace");
            Program.Check(s.Contains("public class Person"), "skeleton: public class");
            Program.Check(s.Contains("class Person"), "skeleton: class name");

            string s2 = QProject.GenerateClassSkeleton("My-App", "Demo");
            Program.Check(s2.Contains("public class MyApp"), "skeleton: sanitized class name");

            Program.Check(QProject.NamespaceForRelativeFile("Demo", "Models\\Person.cs") == "Demo.Models",
                "skeleton: folder namespace");
            Program.Check(QProject.NamespaceForRelativeFile("Demo", "Person.cs") == "Demo",
                "skeleton: root namespace");
            Program.Check(QProject.NamespaceForRelativeFile("Demo", "Models\\Data\\Calc.cs") == "Demo.Models.Data",
                "skeleton: nested folder namespace");
        }

        private static void Discovery(string dir)
        {
            string pdir = Path.Combine(dir, "Disc");
            Directory.CreateDirectory(Path.Combine(pdir, "Models"));
            File.WriteAllText(Path.Combine(pdir, "Program.cs"), "", Encoding.UTF8);
            File.WriteAllText(Path.Combine(pdir, "Models", "Calc.cs"), "", Encoding.UTF8);
            File.WriteAllText(Path.Combine(pdir, "Models", "ReadMe.txt"), "x", Encoding.UTF8);
            Directory.CreateDirectory(Path.Combine(pdir, "bin"));
            File.WriteAllText(Path.Combine(pdir, "bin", "junk.cs"), "junk", Encoding.UTF8);

            QProject p = new QProject();
            p.Name = "Disc";
            p.Path = Path.Combine(pdir, "Disc.qsln");
            p.RootNamespace = "Disc";
            List<string> found = p.DiscoverFiles();
            Program.Check(found.Count == 3, "project: discover finds 3 files (got " + found.Count + ")");
            Program.Check(found.Contains("Program.cs"), "project: discover root file");
            Program.Check(found.Contains("Models\\Calc.cs"), "project: discover subfolder file");
            Program.Check(found.Contains("Models\\ReadMe.txt"), "project: discover txt file");
            Program.Check(!found.Contains("bin\\junk.cs"), "project: discover excludes bin");

            Program.Check(p.ToRelative(Path.Combine(pdir, "Models", "Calc.cs")) == "Models\\Calc.cs",
                "project: to relative");
            Program.Check(p.ToRelative(Path.Combine(pdir, "..", "Other.cs")) != "Models\\Calc.cs",
                "project: outside stays absolute");

            p.SyncFiles();
            Program.Check(p.Files.Count == 3, "project: sync files from disk");

            p.AddFile("Models\\Calc.cs");
            p.AddFile("Models/Calc.cs");
            Program.Check(p.Files.Count == 3, "project: add relative dedup");

            string full = p.FullFileName("Models\\Calc.cs");
            Program.Check(File.Exists(full), "project: full file name with folder");
        }

        private static void RoundTrip(string dir)
        {
            string projFile = Path.Combine(dir, "Demo.qsln");
            File.WriteAllText(Path.Combine(dir, "Program.cs"), "", Encoding.UTF8);
            File.WriteAllText(Path.Combine(dir, "Main.cs"), "", Encoding.UTF8);
            QProject p = new QProject();
            p.Name = "Demo";
            p.Path = projFile;
            p.AssemblyName = "DemoApp";
            p.RootNamespace = "Demo.Ns";
            p.OutputType = OutputKind.Windows;
            p.StartupFile = "Main.cs";
            p.Files.Add("Program.cs");
            p.Files.Add("Main.cs");
            p.References.Add("System.Web");
            p.Save();

            QProject q = QProject.Load(projFile);
            Program.Check(q.Name == "Demo", "project: name");
            Program.Check(q.AssemblyName == "DemoApp", "project: assembly name");
            Program.Check(q.RootNamespace == "Demo.Ns", "project: namespace");
            Program.Check(q.OutputType == OutputKind.Windows, "project: output type");
            Program.Check(q.StartupFile == "Main.cs", "project: startup file");
            Program.Check(q.Files.Count == 2, "project: files");
            Program.Check(q.References.Contains("System.Web"), "project: custom reference kept");
            Program.Check(q.References.Contains("mscorlib"), "project: default references merged");
            Program.Check(q.ProjectFile == projFile, "project: path");
        }

        private static void Templates(string dir)
        {
            string cs = QProject.WriteTemplate(dir, "HelloApp", OutputKind.Console);
            Program.Check(File.Exists(cs), "template: console file written");
            string text = File.ReadAllText(cs, Encoding.UTF8);
            Program.Check(text.Contains("namespace HelloApp"), "template: console namespace");
            Program.Check(text.Contains("Console.WriteLine"), "template: console main");

            string winCs = QProject.WriteTemplate(dir, "WinApp", OutputKind.Windows);
            string winText = File.ReadAllText(winCs, Encoding.UTF8);
            Program.Check(winText.Contains("System.Windows.Forms"), "template: windows using");
            Program.Check(winText.Contains("Application.Run"), "template: windows run");

            string libCs = QProject.WriteTemplate(dir, "LibApp", OutputKind.Library);
            string libText = File.ReadAllText(libCs, Encoding.UTF8);
            Program.Check(libText.Contains("Helper"), "template: library helper");

            QProject p = new QProject();
            p.Path = Path.Combine(dir, "T.qsln");
            Program.Check(p.References.Count >= 5, "project: default references");
            Program.Check(p.FullFileName("Program.cs") == Path.Combine(dir, "Program.cs"), "project: full file name");
            p.AddFile("A.cs");
            p.AddFile("A.cs");
            Program.Check(p.Files.Count == 1, "project: add file dedup");
        }

        private static void LoadMissingFile(string dir)
        {
            string projFile = Path.Combine(dir, "Missing.qsln");
            File.WriteAllText(projFile,
                "FormatVersion=1.0\nName=Missing\nAssemblyName=Missing\nNamespace=Missing\n" +
                "OutputType=Console\n\n[References]\nSystem\n\n[Files]\nGhost.cs\nGone.cs\n",
                Encoding.UTF8);
            QProject p = QProject.Load(projFile);
            Program.Check(p.Files.Count == 0, "project: missing files filtered out");
            Program.Check(p.References.Count == 1 && p.References[0] == "System", "project: explicit references only");
        }
    }
}