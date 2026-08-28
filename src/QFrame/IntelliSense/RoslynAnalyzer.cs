using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Recommendations;
using Microsoft.CodeAnalysis.Text;

namespace QFrame.IntelliSense
{
    /// <summary>
    /// Real-time C# analysis backed by Roslyn: live diagnostics + semantic completion.
    /// The analyzer holds a whole-project workspace so that cross-file symbols resolve.
    /// All public methods are synchronous wrappers and never throw into the caller.
    /// </summary>
    public sealed class RoslynAnalyzer
    {
        public sealed class CodeDiagnostic
        {
            public int Line;       // 0-based
            public int Column;     // 0-based character index on the line
            public int Length;
            public bool IsError;
            public string Message;
            public string Code = "";
        }

        private readonly object _lock = new object();
        private readonly string[] _defaultUsings;
        private readonly List<MetadataReference> _baseReferences;
        private AdhocWorkspace _workspace;
        private ProjectId _projectId;
        private readonly Dictionary<string, DocumentId> _docIds =
            new Dictionary<string, DocumentId>(StringComparer.OrdinalIgnoreCase);

        public RoslynAnalyzer()
        {
            _defaultUsings = new[]
            {
                "System", "System.Collections.Generic", "System.Linq", "System.Text",
                "System.Threading", "System.Threading.Tasks", "System.IO", "System.Collections",
                "System.Drawing", "System.Windows.Forms", "System.Diagnostics",
                "QFrame", "QFrame.Editor", "QFrame.App", "QFrame.Compiler",
                "QFrame.UI", "QFrame.Project", "QFrame.IntelliSense", "QFrame.Debugger"
            };
            _baseReferences = LoadBaseReferences();
        }

        private static List<MetadataReference> LoadBaseReferences()
        {
            var refs = new List<MetadataReference>();
            string rt = RuntimeEnvironment.GetRuntimeDirectory();
            string[] fx =
            {
                "mscorlib.dll", "System.dll", "System.Core.dll", "System.Xml.dll", "System.Xml.Linq.dll",
                "System.Data.dll", "System.Drawing.dll", "System.Windows.Forms.dll", "System.Configuration.dll",
                "System.Runtime.Serialization.dll", "System.IO.Compression.dll", "System.Net.Http.dll",
                "System.Numerics.dll"
            };
            foreach (string f in fx)
            {
                string p = Path.Combine(rt, f);
                if (File.Exists(p)) refs.Add(MetadataReference.CreateFromFile(p));
            }
            try
            {
                string self = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(self) && File.Exists(self))
                    refs.Add(MetadataReference.CreateFromFile(self));
            }
            catch { }
            return refs;
        }

        /// <summary>
        /// Configure the analyzer for a whole project: every source file becomes a document
        /// in a single Roslyn project, and every reference becomes a metadata reference.
        /// </summary>
        public void SetProject(IEnumerable<string> filePaths, IEnumerable<string> referencePaths)
        {
            try
            {
                lock (_lock)
                {
                    var refs = BuildReferences(referencePaths);
                    BuildWorkspace(filePaths, refs);
                }
            }
            catch { }
        }

        private List<MetadataReference> BuildReferences(IEnumerable<string> referencePaths)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<MetadataReference>();
            foreach (var r in _baseReferences) { if (set.Add(r.Display ?? "")) list.Add(r); }
            if (referencePaths != null)
            {
                foreach (string p in referencePaths)
                {
                    if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue;
                    if (set.Add(p)) list.Add(MetadataReference.CreateFromFile(p));
                }
            }
            return list;
        }

        private void BuildWorkspace(IEnumerable<string> filePaths, List<MetadataReference> refs)
        {
            var ws = new AdhocWorkspace();
            _docIds.Clear();
            var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
            var compOptions = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                usings: _defaultUsings);
            var projId = ProjectId.CreateNewId();
            var projInfo = ProjectInfo.Create(projId, VersionStamp.Default, "QFrameProject",
                "QFrameProject", LanguageNames.CSharp,
                parseOptions: parseOptions, compilationOptions: compOptions,
                metadataReferences: refs);
            var solution = ws.CurrentSolution.AddProject(projInfo);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (filePaths != null)
            {
                foreach (var fp in filePaths)
                {
                    if (fp == null) continue;
                    if (!fp.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue;
                    string norm = Path.GetFullPath(fp);
                    if (!seen.Add(norm)) continue; // skip the same physical file listed twice
                    var text = SafeRead(norm);
                    var docId = DocumentId.CreateNewId(projId);
                    solution = solution.AddDocument(docId, Path.GetFileName(norm), SourceText.From(text));
                    solution = solution.WithDocumentFilePath(docId, norm);
                    _docIds[norm] = docId;
                }
            }
            ws.TryApplyChanges(solution);
            _workspace = ws;
            _projectId = projId;
        }

        private static string SafeRead(string fp)
        {
            try { return File.ReadAllText(fp); }
            catch { return ""; }
        }

        /// <summary>
        /// Push the latest text of a single file into the project workspace (creating the
        /// document if it is not yet tracked). Other files keep their on-disk contents.
        /// </summary>
        public void UpdateFile(string filePath, string text)
        {
            if (filePath == null) return;
            filePath = Path.GetFullPath(filePath);
            try
            {
                lock (_lock)
                {
                    if (_workspace == null)
                    {
                        BuildWorkspace(new[] { filePath }, BuildReferences(null));
                    }
                    DocumentId id;
                    if (_docIds.TryGetValue(filePath, out id))
                    {
                        var sol = _workspace.CurrentSolution.WithDocumentText(
                            id, SourceText.From(text ?? ""), PreservationMode.PreserveValue);
                        _workspace.TryApplyChanges(sol);
                    }
                    else
                    {
                        // The physical file may already be a tracked document under a
                        // different dictionary key. Never create a second document for
                        // the same file (that would duplicate type/member definitions).
                        id = FindDocumentByPath(filePath);
                        if (id != null)
                        {
                            var sol = _workspace.CurrentSolution.WithDocumentText(
                                id, SourceText.From(text ?? ""), PreservationMode.PreserveValue);
                            _workspace.TryApplyChanges(sol);
                            _docIds[filePath] = id;
                        }
                        else
                        {
                            var newId = DocumentId.CreateNewId(_projectId);
                            var sol = _workspace.CurrentSolution.AddDocument(newId,
                                Path.GetFileName(filePath), SourceText.From(text ?? ""));
                            sol = sol.WithDocumentFilePath(newId, filePath);
                            _workspace.TryApplyChanges(sol);
                            _docIds[filePath] = newId;
                        }
                    }
                }
            }
            catch { }
        }

        public void Update(string fileName, string text)
        {
            UpdateFile(fileName, text);
        }

        private DocumentId FindDocumentByPath(string normalizedPath)
        {
            try
            {
                foreach (var proj in _workspace.CurrentSolution.Projects)
                {
                    foreach (var doc in proj.Documents)
                    {
                        if (doc.FilePath != null &&
                            string.Equals(Path.GetFullPath(doc.FilePath), normalizedPath,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            return doc.Id;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public List<CodeDiagnostic> GetDiagnostics(string filePath)
        {
            var result = new List<CodeDiagnostic>();
            if (filePath != null) filePath = Path.GetFullPath(filePath);
            try
            {
                Document doc;
                DocumentId id;
                lock (_lock)
                {
                    if (_workspace == null || !_docIds.TryGetValue(filePath, out id)) return result;
                    doc = _workspace.CurrentSolution.GetDocument(id);
                }
                if (doc == null) return result;
                var compilation = doc.Project.GetCompilationAsync().GetAwaiter().GetResult();
                var tree = doc.GetSyntaxTreeAsync().GetAwaiter().GetResult();
                foreach (var d in compilation.GetDiagnostics())
                {
                    if (d.Severity == DiagnosticSeverity.Hidden) continue;
                    if (!d.Location.IsInSource) continue;
                    if (d.Location.SourceTree != tree) continue;
                    var span = d.Location.GetLineSpan();
                    if (!span.IsValid) continue;
                    var start = span.StartLinePosition;
                    result.Add(new CodeDiagnostic
                    {
                        Line = start.Line,
                        Column = start.Character,
                        Length = Math.Max(1, d.Location.SourceSpan.Length),
                        IsError = d.Severity == DiagnosticSeverity.Error,
                        Message = d.GetMessage(),
                        Code = d.Id
                    });
                }
            }
            catch { }
            return result;
        }

        public List<CodeDiagnostic> GetDiagnostics(string fileName, string text)
        {
            UpdateFile(fileName, text);
            return GetDiagnostics(fileName);
        }

        public CompletionResult GetCompletions(string filePath, int caretLine, int caretCol)
        {
            if (filePath != null) filePath = Path.GetFullPath(filePath);
            try
            {
                Document doc;
                DocumentId id;
                lock (_lock)
                {
                    if (_workspace == null || !_docIds.TryGetValue(filePath, out id)) return null;
                    doc = _workspace.CurrentSolution.GetDocument(id);
                }
                if (doc == null) return null;
                var model = doc.GetSemanticModelAsync().GetAwaiter().GetResult();
                var tree = doc.GetSyntaxTreeAsync().GetAwaiter().GetResult();
                var srcText = doc.GetTextAsync().GetAwaiter().GetResult();
                int pos = OffsetFor(srcText, caretLine, caretCol);

                int rline, rcol, rlen;
                ComputeReplaceRange(srcText, tree, pos, out rline, out rcol, out rlen);

                var symbols = Recommender.GetRecommendedSymbolsAtPositionAsync(
                    doc, pos).GetAwaiter().GetResult();

                var seen = new HashSet<string>();
                var result = new CompletionResult
                {
                    ReplaceLine = rline,
                    ReplaceCol = rcol,
                    ReplaceLength = rlen
                };
                foreach (var sym in symbols)
                {
                    if (sym.Name.Length == 0 || sym.Name[0] == '<') continue;
                    string kind = KindOf(sym);
                    string key = sym.Name + "|" + kind;
                    if (!seen.Add(key)) continue;
                    result.Items.Add(new CompletionItem
                    {
                        Display = sym.Name,
                        InsertText = sym.Name,
                        Kind = kind,
                        Tooltip = sym.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
                    });
                }
                return result;
            }
            catch
            {
                return null;
            }
        }

        public CompletionResult GetCompletions(string fileName, string text, int caretLine, int caretCol)
        {
            UpdateFile(fileName, text);
            return GetCompletions(fileName, caretLine, caretCol);
        }

        private static int OffsetFor(SourceText text, int line, int col)
        {
            if (line < 0 || line >= text.Lines.Count) return Math.Max(0, text.Length);
            var lineStart = text.Lines[line].Start;
            int max = text.Lines[line].End;
            int off = lineStart + col;
            return off > max ? max : (off < lineStart ? lineStart : off);
        }

        private static void ComputeReplaceRange(SourceText text, SyntaxTree tree, int pos,
            out int line, out int col, out int len)
        {
            line = 0; col = 0; len = 0;
            try
            {
                var root = tree.GetRoot();
                var token = root.FindToken(pos, false);
                int start, end;
                if (token.IsKind(SyntaxKind.IdentifierToken) && pos >= token.Span.Start && pos <= token.Span.End)
                {
                    start = token.Span.Start; end = pos;
                }
                else
                {
                    var prev = token.GetPreviousToken();
                    if (prev.IsKind(SyntaxKind.IdentifierToken) && prev.Span.End == pos)
                    {
                        start = prev.Span.Start; end = pos;
                    }
                    else if (prev.IsKind(SyntaxKind.DotToken) && prev.Span.End == pos)
                    {
                        start = pos; end = pos;
                    }
                    else
                    {
                        start = pos; end = pos;
                    }
                }
                var sp = text.Lines.GetLinePosition(start);
                line = sp.Line; col = sp.Character; len = end - start;
            }
            catch { }
        }

        private static string KindOf(ISymbol sym)
        {
            switch (sym.Kind)
            {
                case SymbolKind.Namespace: return "命名空间";
                case SymbolKind.NamedType:
                    var nt = (INamedTypeSymbol)sym;
                    switch (nt.TypeKind)
                    {
                        case TypeKind.Class: return "类";
                        case TypeKind.Struct: return "结构";
                        case TypeKind.Interface: return "接口";
                        case TypeKind.Enum: return "枚举";
                        case TypeKind.Delegate: return "委托";
                        default: return "类型";
                    }
                case SymbolKind.Method: return "方法";
                case SymbolKind.Property: return "属性";
                case SymbolKind.Field: return "字段";
                case SymbolKind.Event: return "事件";
                case SymbolKind.Local: return "局部变量";
                case SymbolKind.Parameter: return "参数";
                case SymbolKind.TypeParameter: return "类型";
                default: return "符号";
            }
        }
    }
}
