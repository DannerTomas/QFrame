using System;
using System.Collections.Generic;
using System.Drawing;

namespace QFrame.Editor
{
    public sealed class ColoredSpan
    {
        public int Start;
        public int Length;
        public Color Color;
    }

    public sealed class LineHighlight
    {
        public List<ColoredSpan> Spans = new List<ColoredSpan>();
        public ScanState StateAfter;
    }

    public sealed class CSharpHighlighter
    {
        private readonly HashSet<string> _typeNames = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<LineHighlight> _cache = new List<LineHighlight>();
        private readonly List<bool> _valid = new List<bool>();

        public CSharpHighlighter()
        {
        }

        public void SetTypeNames(ICollection<string> names)
        {
            _typeNames.Clear();
            for (int i = 0; i < commonBuiltin.Length; i++)
                _typeNames.Add(commonBuiltin[i]);
            if (names != null)
            {
                foreach (string n in names)
                    _typeNames.Add(n);
            }
        }

        private static readonly string[] commonBuiltin =
        {
            "System", "Console", "String", "Int32", "Int64", "Int16", "UInt32", "UInt64", "Double",
            "Single", "Decimal", "Boolean", "Byte", "SByte", "Char", "Object", "Math", "Environment",
            "Convert", "Random", "DateTime", "TimeSpan", "Guid", "Exception", "ApplicationException",
            "ArgumentException", "ArgumentNullException", "InvalidOperationException",
            "StringBuilder", "List", "Dictionary", "HashSet", "Queue", "Stack", "IEnumerable",
            "IEnumerator", "ICollection", "IDictionary", "IList", "Func", "Action", "Tuple",
            "Nullable", "File", "Directory", "Path", "Stream", "StreamReader", "StreamWriter",
            "FileStream", "MemoryStream", "Process", "Thread", "Task", "Encoding", "CultureInfo",
            "Regex", "Type", "Attribute", "Array", "ValueType", "Enum", "Delegate",
            "MessageBox", "Form", "Application", "Control", "Button", "TextBox", "Label", "ComboBox",
            "ListBox", "ListView", "TreeView", "TabControl", "Panel", "SplitContainer", "MenuStrip",
            "ToolStrip", "StatusStrip", "Timer", "DialogResult", "Font", "Color", "Point", "Size",
            "Rectangle", "Bitmap", "Graphics", "Pen", "Brush", "SolidBrush", "Image",
            "XmlDocument", "XmlNode", "XmlElement", "XDocument", "XElement", "XAttribute",
            "WebClient", "HttpWebRequest", "Uri", "NetworkStream", "TcpClient", "TcpListener",
            "Socket", "Debug", "Trace", "Stopwatch", "ConsoleColor",
            "ParameterizedThreadStart", "AppDomain", "Assembly", "MethodInfo", "TypeInfo",
            "StringSplitOptions", "StringComparison", "StringComparer", "BindingFlags",
            "ThreadStart", "SystemException", "OverflowException", "NullReferenceException",
            "FormatException", "DivideByZeroException", "NotImplementedException", "IOException",
            "FileNotFoundException", "DirectoryNotFoundException", "UnauthorizedAccessException",
            "SecurityException", "HttpListener", "ProcessStartInfo", "Component", "IConvertible",
            "IComparable", "IEquatable", "IServiceProvider", "Marshal", "Interlocked", "Volatile",
            "ThreadPool", "ManualResetEvent", "AutoResetEvent", "Monitor", "Mutex", "Semaphore",
            "ConcurrentDictionary", "ConcurrentQueue", "ConcurrentStack", "Lazy", "WeakReference"
        };

        public void SetProjectTypeNames(ICollection<string> names)
        {
            if (names == null) return;
            foreach (string n in names)
            {
                if (n.Length > 0) _typeNames.Add(n);
            }
        }

        public void Clear()
        {
            _cache.Clear();
            _valid.Clear();
        }

        public void InvalidateFrom(int line)
        {
            if (line < 0) line = 0;
            while (_valid.Count > line)
            {
                _valid.RemoveAt(_valid.Count - 1);
            }
            while (_cache.Count > line)
            {
                _cache.RemoveAt(_cache.Count - 1);
            }
        }

        public LineHighlight GetLineHighlight(int line, IList<string> sourceLines)
        {
            if (line < _valid.Count && _valid[line]) return _cache[line];
            if (_cache.Count <= line)
            {
                while (_cache.Count <= line)
                {
                    _cache.Add(null);
                    _valid.Add(false);
                }
            }
            ScanState state = new ScanState();
            if (line > 0)
            {
                int prev = line - 1;
                if (prev < _valid.Count && _valid[prev])
                {
                    state = CloneState(_cache[prev].StateAfter);
                }
                else
                {
                    for (int i = 0; i < line; i++)
                    {
                        LineHighlight h = EnsureLine(i, sourceLines, ref state);
                        if (h != null && h.StateAfter != null) state = CloneState(h.StateAfter);
                    }
                }
            }
            LineHighlight result = TokenizeLine(line, sourceLines, state);
            _cache[line] = result;
            _valid[line] = true;
            return result;
        }

        private LineHighlight EnsureLine(int i, IList<string> sourceLines, ref ScanState state)
        {
            if (i < _valid.Count && _valid[i]) return _cache[i];
            LineHighlight h = TokenizeLine(i, sourceLines, state);
            while (_cache.Count <= i)
            {
                _cache.Add(null);
                _valid.Add(false);
            }
            _cache[i] = h;
            _valid[i] = true;
            return h;
        }

        private static ScanState CloneState(ScanState s)
        {
            ScanState n = new ScanState();
            n.InBlockComment = s.InBlockComment;
            n.InVerbatimString = s.InVerbatimString;
            return n;
        }

        private LineHighlight TokenizeLine(int line, IList<string> sourceLines, ScanState state)
        {
            LineHighlight h = new LineHighlight();
            h.StateAfter = CloneState(state);
            string text = line < sourceLines.Count ? sourceLines[line] : "";
            List<LineToken> tokens = CSharpScanner.TokenizeLine(text, state);
            h.StateAfter = CloneState(state);
            foreach (LineToken t in tokens)
            {
                Color c;
                switch (t.Kind)
                {
                    case TokenKind.Keyword: c = Colors.KeywordColor; break;
                    case TokenKind.Comment: c = Colors.CommentColor; break;
                    case TokenKind.String: c = Colors.StringColor; break;
                    case TokenKind.Number: c = Colors.NumberColor; break;
                    case TokenKind.Preprocessor: c = Colors.PreprocessorColor; break;
                    case TokenKind.Operator: c = Colors.OperatorColor; break;
                    case TokenKind.Identifier:
                        c = _typeNames.Contains(t.Text) ? Colors.TypeColor : Colors.EditorFg;
                        break;
                    default: c = Colors.EditorFg; break;
                }
                ColoredSpan span = new ColoredSpan();
                span.Start = t.Start;
                span.Length = t.Length;
                span.Color = c;
                h.Spans.Add(span);
            }
            return h;
        }

        private UI.ThemeColors Colors
        {
            get { return UI.ThemeManager.Colors; }
        }
    }
}
