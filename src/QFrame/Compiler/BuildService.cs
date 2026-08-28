using System;
using System.Collections.Generic;
using System.CodeDom.Compiler;
using System.IO;
using System.Text;
using Microsoft.CSharp;
using QFrame.Project;

namespace QFrame.Compiler
{
    public sealed class ErrorItem
    {
        public string File = "";
        public int Line;
        public int Col;
        public string Code = "";
        public string Message = "";
        public bool IsError;

        public string DisplayText
        {
            get
            {
                string loc = File.Length > 0 ? System.IO.Path.GetFileName(File) + "(" + Line + "," + Col + ")" : "";
                return (loc.Length > 0 ? loc + ": " : "") + Message;
            }
        }
    }

    public sealed class BuildResult
    {
        public bool Success;
        public string OutputPath = "";
        public List<ErrorItem> Errors = new List<ErrorItem>();
    }

    public static class BuildService
    {
        public static string FrameworkDir
        {
            get
            {
                string dir = @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319";
                if (Directory.Exists(dir)) return dir;
                dir = @"C:\Windows\Microsoft.NET\Framework\v4.0.30319";
                if (Directory.Exists(dir)) return dir;
                return "";
            }
        }

        public static string ResolveReference(string name)
        {
            if (name.Length == 0) return "";
            if (name.StartsWith("mscorlib")) name = "mscorlib";
            string fw = FrameworkDir;
            if (fw.Length > 0)
            {
                string p = Path.Combine(fw, name + ".dll");
                if (File.Exists(p)) return p;
            }
            if (File.Exists(name)) return name;
            return "";
        }

        public static BuildResult Build(QProject project, bool forDebug)
        {
            BuildResult result = new BuildResult();
            CSharpCodeProvider provider = new CSharpCodeProvider();
            CompilerParameters cp = new CompilerParameters();
            string outDir = project.OutputDirectory;
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            string outputFile = forDebug ? project.DebugOutputAssemblyPath : project.OutputAssemblyPath;
            cp.OutputAssembly = outputFile;
            cp.GenerateExecutable = project.OutputType != OutputKind.Library;
            cp.TreatWarningsAsErrors = false;
            cp.WarningLevel = 4;
            List<string> missingRefs = new List<string>();
            foreach (string r in project.References)
            {
                string resolved = ResolveReference(r);
                if (resolved.Length > 0) cp.ReferencedAssemblies.Add(resolved);
                else if (!r.StartsWith("mscorlib")) missingRefs.Add(r);
            }
            string target = "exe";
            if (project.OutputType == OutputKind.Windows) target = "winexe";
            else if (project.OutputType == OutputKind.Library) target = "library";
            cp.CompilerOptions = "/target:" + target + " " + (forDebug ? "/optimize-" : "/optimize+");
            cp.IncludeDebugInformation = false;

            List<string> sourceFiles = new List<string>();
            List<SourceMap> maps = new List<SourceMap>();
            string tempBuildDir = Path.Combine(Path.GetTempPath(), "QFrameBuild_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempBuildDir);
            try
            {
                if (forDebug)
                {
                    int fileIndex = 0;
                    foreach (string file in project.Files)
                    {
                        string full = project.FullFileName(file);
                        string name = Path.GetFileName(full);
                        if (!File.Exists(full)) continue;
                        string tempFile = Path.Combine(tempBuildDir, "src_" + fileIndex + ".cs");
                        string source = File.ReadAllText(full, Encoding.UTF8);
                        Debugger.Instrumenter inst = new Debugger.Instrumenter();
                        Debugger.InstrumentationResult ir = inst.InstrumentFile(source, fileIndex);
                        File.WriteAllText(tempFile, ir.GetInstrumentedSource(0), Encoding.UTF8);
                        sourceFiles.Add(tempFile);
                        SourceMap sm = new SourceMap();
                        sm.FilePath = full;
                        sm.LineMap = ir.GetLineMap(0);
                        sm.PrefixOffsets = ir.GetPrefixOffsets(0);
                        maps.Add(sm);
                        fileIndex++;
                    }
                    string rtFile = Path.Combine(tempBuildDir, "qframe_runtime.cs");
                    File.WriteAllText(rtFile, Debugger.DebugRuntimeSource.Source, Encoding.UTF8);
                    sourceFiles.Add(rtFile);
                    SourceMap rtMap = new SourceMap();
                    rtMap.FilePath = "[QFrame.Debug.Runtime]";
                    rtMap.LineMap = null;
                    maps.Add(rtMap);
                }
                else
                {
                    int fileIndex = 0;
                    foreach (string file in project.Files)
                    {
                        string full = project.FullFileName(file);
                        if (!File.Exists(full)) continue;
                        string tempFile = Path.Combine(tempBuildDir, "src_" + fileIndex + ".cs");
                        File.WriteAllText(tempFile, File.ReadAllText(full, Encoding.UTF8), Encoding.UTF8);
                        sourceFiles.Add(tempFile);
                        SourceMap sm = new SourceMap();
                        sm.FilePath = full;
                        sm.LineMap = null;
                        maps.Add(sm);
                        fileIndex++;
                    }
                }

                foreach (string m in missingRefs)
                {
                    ErrorItem e = new ErrorItem();
                    e.File = "[项目]";
                    e.Message = "未能解析的程序集引用: " + m;
                    e.IsError = true;
                    result.Errors.Add(e);
                }

                CompilerResults cr = provider.CompileAssemblyFromFile(cp, sourceFiles.ToArray());
                bool hasErrors = cr.Errors.HasErrors;
                foreach (CompilerError ce in cr.Errors)
                {
                    ErrorItem item = new ErrorItem();
                    item.IsError = !ce.IsWarning;
                    item.Code = ce.ErrorNumber;
                    item.Message = ce.ErrorText;
                    if (ce.FileName != null && ce.FileName.Length > 0)
                    {
                        int idx = sourceFiles.IndexOf(ce.FileName);
                        SourceMap sm = idx >= 0 && idx < maps.Count ? maps[idx] : null;
                        if (sm != null)
                        {
                            item.File = sm.FilePath;
                            int origLine = ce.Line;
                            if (sm.LineMap != null && origLine > 0 && origLine <= sm.LineMap.Length)
                            {
                                origLine = sm.LineMap[origLine - 1];
                            }
                            item.Line = origLine;
                            item.Col = ce.Column;
                            if (sm.PrefixOffsets != null && ce.Line > 0 && ce.Line <= sm.PrefixOffsets.Length)
                            {
                                int off = sm.PrefixOffsets[ce.Line - 1];
                                if (off > 0) item.Col = Math.Max(1, ce.Column - off);
                            }
                        }
                        else
                        {
                            item.File = ce.FileName;
                            item.Line = ce.Line;
                            item.Col = ce.Column;
                        }
                    }
                    result.Errors.Add(item);
                }
                result.Success = !hasErrors;
                if (result.Success)
                {
                    result.OutputPath = outputFile;
                    CopyLocalReferences(project, outputFile);
                }
                else if (File.Exists(outputFile))
                {
                    try { File.Delete(outputFile); }
                    catch { }
                }
            }
            finally
            {
                try { Directory.Delete(tempBuildDir, true); }
                catch { }
            }
            return result;
        }

        private static void CopyLocalReferences(QProject project, string outputAssembly)
        {
            string outDir = Path.GetDirectoryName(outputAssembly);
            if (outDir == null || project == null) return;
            string fw = FrameworkDir;
            foreach (string r in project.References)
            {
                string resolved = ResolveReference(r);
                if (resolved.Length == 0) continue;
                if (fw.Length > 0 && Path.GetDirectoryName(resolved) == fw) continue;
                string dest = Path.Combine(outDir, Path.GetFileName(resolved));
                try
                {
                    if (string.Equals(Path.GetFullPath(resolved), Path.GetFullPath(dest),
                        StringComparison.OrdinalIgnoreCase)) continue;
                    File.Copy(resolved, dest, true);
                }
                catch { }
            }
        }
    }

    public sealed class SourceMap
    {
        public string FilePath = "";
        public int[] LineMap;
        public int[] PrefixOffsets;
    }
}