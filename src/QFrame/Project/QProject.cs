using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace QFrame.Project
{
    public enum OutputKind
    {
        Console,
        Windows,
        Library
    }

    public sealed class QProject
    {
        public string Name = "";
        public string Path = "";
        public string AssemblyName = "";
        public string RootNamespace = "";
        public OutputKind OutputType = OutputKind.Console;
        public string StartupFile = "";
        public string TargetFramework = "v4.0";
        public List<string> Files = new List<string>();
        public List<string> References = new List<string>();
        public bool HasMain { get; set; }

        public static readonly string[] DefaultReferences =
        {
            "mscorlib", "System", "System.Core", "System.Data", "System.Drawing",
            "System.Windows.Forms", "System.Xml", "System.Xml.Linq", "System.Linq"
        };

        public QProject()
        {
            for (int i = 0; i < DefaultReferences.Length; i++)
                References.Add(DefaultReferences[i]);
        }

        public string ProjectFile
        {
            get { return Path; }
        }

        public string ProjectDirectory
        {
            get { return System.IO.Path.GetDirectoryName(Path) ?? ""; }
        }

        public string FullFileName(string file)
        {
            if (file == null) return "";
            if (System.IO.Path.IsPathRooted(file)) return file;
            return System.IO.Path.Combine(ProjectDirectory, file);
        }

        public string ToRelative(string fullPath)
        {
            if (fullPath == null || fullPath.Length == 0) return "";
            string dir = ProjectDirectory;
            if (dir.Length == 0) return fullPath;
            string full = System.IO.Path.GetFullPath(fullPath);
            string baseDir = System.IO.Path.GetFullPath(dir);
            if (full.Length <= baseDir.Length ||
                !string.Equals(full.Substring(0, baseDir.Length), baseDir, StringComparison.OrdinalIgnoreCase))
                return fullPath;
            string rel = full.Substring(baseDir.Length).TrimStart('\\', '/');
            return rel;
        }

        public string GetFileNameOnly(string file)
        {
            return System.IO.Path.GetFileName(file);
        }

        public string OutputDirectory
        {
            get { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path) ?? "", "bin", "Debug"); }
        }

        public string OutputAssemblyPath
        {
            get
            {
                string ext = OutputType == OutputKind.Library ? ".dll" : ".exe";
                string name = (AssemblyName.Length > 0 ? AssemblyName : Name) + ext;
                return System.IO.Path.Combine(OutputDirectory, name);
            }
        }

        public string DebugOutputAssemblyPath
        {
            get
            {
                string ext = OutputType == OutputKind.Library ? ".dbg.dll" : ".dbg.exe";
                string name = (AssemblyName.Length > 0 ? AssemblyName : Name) + ext;
                return System.IO.Path.Combine(OutputDirectory, name);
            }
        }

        public List<string> DiscoverFiles()
        {
            List<string> result = new List<string>();
            string dir = ProjectDirectory;
            if (dir.Length == 0 || !Directory.Exists(dir)) return result;
            ScanDirectoryForFiles(dir, "", result);
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        private void ScanDirectoryForFiles(string absDir, string relPrefix, List<string> result)
        {
            try
            {
                string[] files = Directory.GetFiles(absDir);
                for (int i = 0; i < files.Length; i++)
                {
                    string ext = System.IO.Path.GetExtension(files[i]);
                    if (ext != ".cs" && ext != ".txt") continue;
                    string rel = relPrefix.Length == 0
                        ? System.IO.Path.GetFileName(files[i])
                        : relPrefix + "\\" + System.IO.Path.GetFileName(files[i]);
                    result.Add(rel);
                }
                string[] dirs = Directory.GetDirectories(absDir);
                for (int i = 0; i < dirs.Length; i++)
                {
                    string name = System.IO.Path.GetFileName(dirs[i]);
                    if (name == "bin" || name == "obj") continue;
                    string rel = relPrefix.Length == 0 ? name : relPrefix + "\\" + name;
                    ScanDirectoryForFiles(dirs[i], rel, result);
                }
            }
            catch
            {
            }
        }

        public void SyncFiles()
        {
            Files = DiscoverFiles();
        }

        public string GetSourceForFile(string file)
        {
            string full = FullFileName(file);
            if (!File.Exists(full)) return "";
            try
            {
                return File.ReadAllText(full, Encoding.UTF8);
            }
            catch
            {
                return "";
            }
        }

        public void AddFile(string path)
        {
            if (path == null) return;
            string rel = path.Trim();
            if (rel.Length == 0) return;
            if (System.IO.Path.IsPathRooted(rel)) return;
            rel = rel.Replace('/', '\\').TrimStart('\\');
            if (rel.Length == 0) return;
            if (!Files.Contains(rel)) Files.Add(rel);
        }

        public void AddReference(string name)
        {
            if (!References.Contains(name)) References.Add(name);
        }

        public void RemoveFile(string name)
        {
            Files.Remove(name);
        }

        public void RemoveReference(string name)
        {
            References.Remove(name);
        }

        public void Save()
        {
            if (Path.Length == 0) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# QFrame Solution File (.qsln)");
            sb.AppendLine("FormatVersion=1.0");
            sb.AppendLine("Name=" + Name);
            sb.AppendLine("AssemblyName=" + AssemblyName);
            sb.AppendLine("Namespace=" + RootNamespace);
            sb.AppendLine("OutputType=" + OutputType.ToString());
            sb.AppendLine("StartupFile=" + StartupFile);
            sb.AppendLine("TargetFramework=" + TargetFramework);
            sb.AppendLine();
            sb.AppendLine("[References]");
            foreach (string r in References)
                sb.AppendLine(r);
            sb.AppendLine();
            sb.AppendLine("[Files]");
            foreach (string f in Files)
                sb.AppendLine(f);
            File.WriteAllText(Path, sb.ToString(), Encoding.UTF8);
        }

        public static QProject Load(string path)
        {
            QProject p = new QProject();
            p.Path = path;
            p.Name = System.IO.Path.GetFileNameWithoutExtension(path);
            p.AssemblyName = p.Name;
            p.RootNamespace = p.Name;
            p.StartupFile = "";
            p.References.Clear();
            string currentSection = "";
            bool hasReferences = false;
            if (File.Exists(path))
            {
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        currentSection = line.Substring(1, line.Length - 2);
                        continue;
                    }
                    if (currentSection == "References")
                    {
                        hasReferences = true;
                        p.References.Add(line);
                        continue;
                    }
                    if (currentSection == "Files")
                    {
                        if (line.Length > 0) p.Files.Add(line);
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "Name": p.Name = val; break;
                        case "AssemblyName": p.AssemblyName = val; break;
                        case "Namespace": p.RootNamespace = val; break;
                        case "OutputType":
                            try { p.OutputType = (OutputKind)Enum.Parse(typeof(OutputKind), val, true); }
                            catch { }
                            break;
                        case "StartupFile": p.StartupFile = val; break;
                        case "TargetFramework": p.TargetFramework = val; break;
                    }
                }
            }
            if (!hasReferences)
            {
                for (int i = 0; i < DefaultReferences.Length; i++)
                    p.References.Add(DefaultReferences[i]);
            }
            if (p.AssemblyName.Length == 0) p.AssemblyName = p.Name;
            if (p.RootNamespace.Length == 0) p.RootNamespace = p.Name;
            List<string> existing = new List<string>();
            foreach (string f in p.Files)
            {
                if (File.Exists(p.FullFileName(f))) existing.Add(f);
            }
            p.Files = existing;
            return p;
        }

        public static string CreateProjectDirectory(string name, string location)
        {
            string dir = System.IO.Path.Combine(location, name);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        public static string WriteTemplate(string dir, string name, OutputKind kind)
        {
            string csPath = System.IO.Path.Combine(dir, "Program.cs");
            StringBuilder sb = new StringBuilder();
            string ns = SanitizeNamespace(name);
            sb.AppendLine("using System;");
            if (kind == OutputKind.Windows)
                sb.AppendLine("using System.Windows.Forms;");
            sb.AppendLine();
            sb.AppendLine("namespace " + ns);
            sb.AppendLine("{");
            if (kind == OutputKind.Windows)
            {
                sb.AppendLine("    internal static class Program");
                sb.AppendLine("    {");
                sb.AppendLine("        [STAThread]");
                sb.AppendLine("        private static void Main()");
                sb.AppendLine("        {");
                sb.AppendLine("            Application.EnableVisualStyles();");
                sb.AppendLine("            Application.SetCompatibleTextRenderingDefault(false);");
                sb.AppendLine("            Application.Run(new MainForm());");
                sb.AppendLine("        }");
                sb.AppendLine("    }");
                sb.AppendLine();
                sb.AppendLine("    public sealed class MainForm : Form");
                sb.AppendLine("    {");
                sb.AppendLine("        public MainForm()");
                sb.AppendLine("        {");
                sb.AppendLine("            Text = \"" + name + "\";");
                sb.AppendLine("            Width = 640;");
                sb.AppendLine("            Height = 480;");
                sb.AppendLine("        }");
                sb.AppendLine("    }");
            }
            else if (kind == OutputKind.Library)
            {
                sb.AppendLine("    public static class " + ns + "Helper");
                sb.AppendLine("    {");
                sb.AppendLine("        public static int Add(int a, int b)");
                sb.AppendLine("        {");
                sb.AppendLine("            return a + b;");
                sb.AppendLine("        }");
                sb.AppendLine("    }");
            }
            else
            {
                sb.AppendLine("    internal static class Program");
                sb.AppendLine("    {");
                sb.AppendLine("        private static void Main(string[] args)");
                sb.AppendLine("        {");
                sb.AppendLine("            Console.WriteLine(\"Hello, QFrame!\");");
                sb.AppendLine("        }");
                sb.AppendLine("    }");
            }
            sb.AppendLine("}");
            File.WriteAllText(csPath, sb.ToString(), Encoding.UTF8);
            return csPath;
        }

        public static string SanitizeIdentifier(string name)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsLetterOrDigit(c) || c == '_')
                    sb.Append(c);
            }
            if (sb.Length == 0) sb.Append("App");
            if (char.IsDigit(sb[0])) sb.Insert(0, '_');
            return sb.ToString();
        }

        public static string GenerateClassSkeleton(string className, string namespaceName)
        {
            string cls = SanitizeIdentifier(className);
            if (cls.Length == 0) cls = "Class1";
            string ns = namespaceName == null ? "" : namespaceName.Trim().Trim('.');
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("using System;");
            sb.AppendLine();
            if (ns.Length > 0)
            {
                sb.AppendLine("namespace " + ns);
                sb.AppendLine("{");
                sb.AppendLine("    public class " + cls);
                sb.AppendLine("    {");
                sb.AppendLine("    }");
                sb.AppendLine("}");
            }
            else
            {
                sb.AppendLine("public class " + cls);
                sb.AppendLine("{");
                sb.AppendLine("}");
            }
            return sb.ToString();
        }

        public static string NamespaceForRelativeFile(string rootNamespace, string relativePath)
        {
            string dir = System.IO.Path.GetDirectoryName(relativePath);
            string ns = rootNamespace == null ? "" : rootNamespace.Trim();
            if (dir == null || dir.Length == 0) return ns;
            string[] parts = dir.Split('\\', '/');
            for (int i = 0; i < parts.Length; i++)
            {
                string seg = SanitizeIdentifier(parts[i]);
                if (seg.Length == 0) continue;
                ns = ns.Length == 0 ? seg : ns + "." + seg;
            }
            return ns;
        }

        private static string SanitizeNamespace(string name)
        {
            return SanitizeIdentifier(name);
        }
    }
}
