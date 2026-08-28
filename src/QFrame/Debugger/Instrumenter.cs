using System;
using System.Collections.Generic;
using System.Text;
using QFrame.Editor;

namespace QFrame.Debugger
{
    public sealed class InstrumentationResult
    {
        public List<string> InstrumentedSources = new List<string>();
        public List<int[]> LineMaps = new List<int[]>();
        public List<int[]> PrefixOffsets = new List<int[]>();

        public string GetInstrumentedSource(int index)
        {
            if (index < 0 || index >= InstrumentedSources.Count) return "";
            return InstrumentedSources[index];
        }

        public int[] GetLineMap(int index)
        {
            if (index < 0 || index >= LineMaps.Count) return null;
            return LineMaps[index];
        }

        public int[] GetPrefixOffsets(int index)
        {
            if (index < 0 || index >= PrefixOffsets.Count) return null;
            return PrefixOffsets[index];
        }
    }

    public sealed class DeclInfo
    {
        public string Name;
        public string TypeName;
        public int Line;
        public int InsertOffset;
        public bool HasInit;
        public bool CaptureSafe = true;
    }

    internal sealed class ScopeFrame
    {
        public bool IsMethodBody;
        public int DepthAfter;
        public Dictionary<string, DeclInfo> Decls = new Dictionary<string, DeclInfo>(StringComparer.Ordinal);
        public List<string> Order = new List<string>();
    }

    internal sealed class PendingGroup
    {
        public bool IsMethod;
        public List<DeclInfo> Decls = new List<DeclInfo>();
    }

    internal sealed class GroupContext
    {
        public bool IsCandidate;
        public string PrevToken;
        public List<LineToken> Tokens = new List<LineToken>();
    }

    internal sealed class InsertOp
    {
        public int Line;
        public int Col;
        public string Text;
        public bool AdjustByPrefix;
    }
    public sealed partial class Instrumenter
    {
        private List<string> _lines;
        private int[] _prefixOffsets;
        private List<ScopeFrame> _frames = new List<ScopeFrame>();
        private int _depth = 0;
        private int _parenDepth = 0;
        private bool _inMethod = false;
        private PendingGroup _pending = null;
        private Stack<GroupContext> _groups = new Stack<GroupContext>();
        private string _prevSigText = "";
        private List<InsertOp> _rewrites = new List<InsertOp>();
        private HashSet<string> _capturedNames = new HashSet<string>(StringComparer.Ordinal);

        private static readonly HashSet<string> TypeKeywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "bool", "byte", "char", "decimal", "double", "float", "int", "long", "object",
            "sbyte", "short", "string", "uint", "ulong", "ushort", "void", "var", "dynamic"
        };

        private int _fileId = 0;

        public InstrumentationResult InstrumentFile(string source)
        {
            return InstrumentFile(source, 0);
        }

        public InstrumentationResult InstrumentFile(string source, int fileId)
        {
            _fileId = fileId;
            InstrumentationResult result = new InstrumentationResult();
            string instrumented = Instrument(source);
            result.InstrumentedSources.Add(instrumented);
            int n = CountLines(instrumented);
            int[] lineMap = new int[n];
            for (int i = 0; i < n; i++) lineMap[i] = i + 1;
            result.LineMaps.Add(lineMap);
            int[] prefixes = new int[n];
            for (int i = 0; i < n && i < _prefixOffsets.Length; i++) prefixes[i] = _prefixOffsets[i];
            result.PrefixOffsets.Add(prefixes);
            return result;
        }

        private static int CountLines(string s)
        {
            int n = 1;
            for (int i = 0; i < s.Length; i++)
                if (s[i] == '\n') n++;
            return n;
        }

        public string Instrument(string source)
        {
            if (source == null) source = "";
            string normalized = source.Replace("\r\n", "\n").Replace('\r', '\n');
            _lines = new List<string>(normalized.Split('\n'));
            if (_lines.Count == 0) _lines.Add("");
            _prefixOffsets = new int[_lines.Count];
            _frames.Clear();
            _depth = 0;
            _parenDepth = 0;
            _inMethod = false;
            _pending = null;
            _groups.Clear();
            _prevSigText = "";
            _rewrites.Clear();
            _capturedNames.Clear();
            ScanState state = new ScanState();

            for (int i = 0; i < _lines.Count; i++)
            {
                string line = _lines[i];
                List<LineToken> tokens = CSharpScanner.TokenizeLine(line, state);
                List<LineToken> sig = GetSignificant(tokens);

                bool continueInParens = _parenDepth > 0;
                int depthAtLineStart = _depth;

                ProcessTokens(tokens, i);

                if (continueInParens) continue;
                if (!_inMethod) continue;
                if (sig.Count == 0) continue;
                if (_parenDepth > 0) continue;

                LineToken first = sig[0];
                if (first.Text == "#") continue;
                if (first.Text == "{") continue;

                LineToken last = sig[sig.Count - 1];
                if (last.Text != ";" && last.Text != "}") continue;

                int insertCol;
                if (first.Text == "case" || first.Text == "default")
                {
                    int colonIdx = FindSingleColon(sig);
                    insertCol = colonIdx >= 0 ? sig[colonIdx].Start + 1 : first.Start;
                }
                else if (first.Kind == TokenKind.Identifier && sig.Count >= 2 && sig[1].Text == ":")
                {
                    insertCol = sig[1].Start + 1;
                }
                else
                {
                    insertCol = first.Start;
                }

                List<KeyValuePair<string, DeclInfo>> locals = GetLocalsInScope();
                string hook = BuildHook(i + 1, depthAtLineStart, locals);
                InsertInline(i, insertCol, hook);
                _prefixOffsets[i] = hook.Length;

                if (first.Text == "return")
                {
                    InsertOp popOp = new InsertOp();
                    popOp.Line = i;
                    popOp.Col = insertCol;
                    popOp.Text = "QFrame.Debug.Runtime.Pop();";
                    popOp.AdjustByPrefix = true;
                    _rewrites.Add(popOp);
                }

                CheckStatementDeclarations(sig, i);
            }

            ApplyRewrites();

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _lines.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(_lines[i]);
            }
            return sb.ToString();
        }
    }
}