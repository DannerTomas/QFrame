using System;
using System.Collections.Generic;
using System.Text;

namespace QFrame.Debugger
{
    public static class DebugRuntimeSource
    {
        public static string Source
        {
            get
            {
                return
"namespace QFrame.Debug\n" +
"{\n" +
"    public static class Runtime\n" +
"    {\n" +
"        private static bool _started;\n" +
"        private static bool _connected;\n" +
"        private static System.IO.Pipes.NamedPipeClientStream _pipe;\n" +
"        private static System.IO.StreamWriter _w;\n" +
"        private static System.IO.StreamReader _r;\n" +
"        private static int[] _breakpoints = new int[0];\n" +
"        private static int[] _breakpointFiles = new int[0];\n" +
"        private static int _stepMode;\n" +
"        private static int _stepDepth;\n" +
"        private static int _callDepth;\n" +
"        private static System.Text.StringBuilder _locals;\n" +
"\n" +
"        private static void Start()\n" +
"        {\n" +
"            if (_started) return;\n" +
"            _started = true;\n" +
"            try\n" +
"            {\n" +
"                string pipeName = System.Environment.GetEnvironmentVariable(\"QFRAME_DEBUG_PIPE\");\n" +
"                if (string.IsNullOrEmpty(pipeName)) return;\n" +
"                _pipe = new System.IO.Pipes.NamedPipeClientStream(\".\", pipeName, System.IO.Pipes.PipeDirection.InOut);\n" +
"                _pipe.Connect(20000);\n" +
"                _w = new System.IO.StreamWriter(_pipe);\n" +
"                _w.AutoFlush = true;\n" +
"                _r = new System.IO.StreamReader(_pipe);\n" +
"                _w.WriteLine(\"READY\");\n" +
"                _stepMode = 4;\n" +
"                _connected = true;\n" +
"            }\n" +
"            catch\n" +
"            {\n" +
"                _connected = false;\n" +
"            }\n" +
"        }\n" +
"\n" +
"        public static void Push()\n" +
"        {\n" +
"            _callDepth++;\n" +
"        }\n" +
"\n" +
"        public static void Pop()\n" +
"        {\n" +
"            _callDepth--;\n" +
"            if (_callDepth < 0) _callDepth = 0;\n" +
"        }\n" +
"\n" +
"        public static void Var(string name, object value)\n" +
"        {\n" +
"            if (!_started) Start();\n" +
"            if (!_connected) return;\n" +
"            if (_locals == null) _locals = new System.Text.StringBuilder();\n" +
"            if (_locals.Length > 0) _locals.Append('|');\n" +
"            _locals.Append(Encode(name));\n" +
"            _locals.Append('=');\n" +
"            _locals.Append(Encode(ValueToString(value)));\n" +
"        }\n" +
"\n" +
"        public static void Hook(int line, int depth, int fileId)\n" +
"        {\n" +
"            if (!_started) Start();\n" +
"            if (!_connected) return;\n" +
"            string locals = _locals == null ? \"\" : _locals.ToString();\n" +
"            _locals = null;\n" +
"            bool pause;\n" +
"            if (_stepMode == 2) pause = true;\n" +
"            else if (_stepMode == 4) pause = true;\n" +
"            else if (_stepMode == 1 && _callDepth <= _stepDepth) pause = true;\n" +
"            else if (_stepMode == 3 && _callDepth < _stepDepth) pause = true;\n" +
"            else pause = (_stepMode == 0) && HasBreakpoint(fileId, line);\n" +
"            if (!pause) return;\n" +
"            try\n" +
"            {\n" +
"                _w.WriteLine(\"HIT \" + fileId.ToString() + \" \" + line.ToString() + \" \" + _callDepth.ToString() + \" \" + locals);\n" +
"                string cmd = _r.ReadLine();\n" +
"                if (cmd == null) return;\n" +
"                HandleCommand(cmd, depth);\n" +
"            }\n" +
"            catch\n" +
"            {\n" +
"            }\n" +
"        }\n" +
"\n" +
"        private static void HandleCommand(string cmd, int currentDepth)\n" +
"        {\n" +
"            string name;\n" +
"            string bp = \"\";\n" +
"            int colon = cmd.IndexOf(':');\n" +
"            if (colon >= 0)\n" +
"            {\n" +
"                name = cmd.Substring(0, colon);\n" +
"                bp = cmd.Substring(colon + 1);\n" +
"            }\n" +
"            else name = cmd;\n" +
"            _breakpointFiles = ParseBreakpointFiles(bp);\n" +
"            _breakpoints = ParseBreakpoints(bp);\n" +
"            if (name == \"STEPOVER\") { _stepMode = 1; _stepDepth = _callDepth; }\n" +
"            else if (name == \"STEPINTO\") { _stepMode = 2; }\n" +
"            else if (name == \"STEPOUT\") { _stepMode = 3; _stepDepth = _callDepth; }\n" +
"            else if (name == \"STOP\") { _connected = false; try { _pipe.Close(); } catch { } }\n" +
"            else if (name == \"CONTINUE\") { _stepMode = 0; }\n" +
"            else if (name == \"BREAK\") { }\n" +
"        }\n" +
"\n" +
"        private static bool HasBreakpoint(int fileId, int line)\n" +
"        {\n" +
"            for (int i = 0; i < _breakpointFiles.Length; i++)\n" +
"                if (_breakpointFiles[i] == fileId && _breakpoints[i] == line) return true;\n" +
"            return false;\n" +
"        }\n" +
"\n" +
"        private static int[] ParseBreakpointFiles(string s)\n" +
"        {\n" +
"            if (string.IsNullOrEmpty(s)) return new int[0];\n" +
"            string[] items = s.Split(',');\n" +
"            int[] arr = new int[items.Length];\n" +
"            for (int i = 0; i < items.Length; i++)\n" +
"            {\n" +
"                string it = items[i];\n" +
"                int c = it.IndexOf(':');\n" +
"                if (c >= 0)\n" +
"                {\n" +
"                    int v;\n" +
"                    if (int.TryParse(it.Substring(0, c), out v)) arr[i] = v;\n" +
"                    else arr[i] = -1;\n" +
"                }\n" +
"                else arr[i] = -1;\n" +
"            }\n" +
"            return arr;\n" +
"        }\n" +
"\n" +
"        private static int[] ParseBreakpoints(string s)\n" +
"        {\n" +
"            if (string.IsNullOrEmpty(s)) return new int[0];\n" +
"            string[] items = s.Split(',');\n" +
"            int[] arr = new int[items.Length];\n" +
"            for (int i = 0; i < items.Length; i++)\n" +
"            {\n" +
"                string it = items[i];\n" +
"                int c = it.IndexOf(':');\n" +
"                if (c >= 0)\n" +
"                {\n" +
"                    int v;\n" +
"                    if (int.TryParse(it.Substring(c + 1), out v)) arr[i] = v;\n" +
"                    else arr[i] = -1;\n" +
"                }\n" +
"                else arr[i] = -1;\n" +
"            }\n" +
"            return arr;\n" +
"        }\n" +
"\n" +
"        private static string ValueToString(object o)\n" +
"        {\n" +
"            if (o == null) return \"<null>\";\n" +
"            try\n" +
"            {\n" +
"                string s = o.ToString();\n" +
"                if (s == null) return \"<null>\";\n" +
"                return s;\n" +
"            }\n" +
"            catch { return \"<error>\"; }\n" +
"        }\n" +
"\n" +
"        private static string Encode(string s)\n" +
"        {\n" +
"            if (s == null) s = \"\";\n" +
"            System.Text.StringBuilder sb = new System.Text.StringBuilder(s.Length + 8);\n" +
"            for (int i = 0; i < s.Length; i++)\n" +
"            {\n" +
"                char c = s[i];\n" +
"                if (c == '|') sb.Append(\"%7C\");\n" +
"                else if (c == '=') sb.Append(\"%3D\");\n" +
"                else if (c == '\\n') sb.Append(\"%0A\");\n" +
"                else if (c == '\\r') sb.Append(\"%0D\");\n" +
"                else if (c == '\\t') sb.Append(\"%09\");\n" +
"                else if (c == '%') sb.Append(\"%25\");\n" +
"                else sb.Append(c);\n" +
"            }\n" +
"            return sb.ToString();\n" +
"        }\n" +
"    }\n" +
"}\n";
            }
        }
    }
}