using System;
using System.Collections.Generic;
using System.Text;
using QFrame.Editor;

namespace QFrame.Debugger
{
    public sealed partial class Instrumenter
    {
        private string BuildHook(int lineNumber, int depth, List<KeyValuePair<string, DeclInfo>> locals)
        {
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, DeclInfo> kv in locals)
            {
                DeclInfo d = kv.Value;
                if (!d.CaptureSafe) continue;
                sb.Append("QFrame.Debug.Runtime.Var(\"");
                sb.Append(d.Name);
                sb.Append("\",(object)(");
                sb.Append(d.Name);
                sb.Append("));");
                if (!d.HasInit && d.TypeName.Length > 0)
                {
                    string key = d.Line + ":" + d.InsertOffset;
                    if (!_capturedNames.Contains(key))
                    {
                        _capturedNames.Add(key);
                        InsertOp op = new InsertOp();
                        op.Line = d.Line;
                        int prefix = (_prefixOffsets != null && d.Line >= 0 && d.Line < _prefixOffsets.Length)
                            ? _prefixOffsets[d.Line] : 0;
                        op.Col = d.InsertOffset + prefix;
                        op.Text = " = default(" + d.TypeName + ")";
                        _rewrites.Add(op);
                    }
                }
            }
            sb.Append("QFrame.Debug.Runtime.Hook(");
            sb.Append(lineNumber);
            sb.Append(",");
            sb.Append(depth);
            sb.Append(",");
            sb.Append(_fileId);
            sb.Append(");");
            return sb.ToString();
        }

        private void InsertInline(int line, int col, string text)
        {
            string cur = _lines[line];
            if (col > cur.Length) col = cur.Length;
            _lines[line] = cur.Substring(0, col) + text + cur.Substring(col);
        }

        private void ApplyRewrites()
        {
            _rewrites.Sort(delegate(InsertOp a, InsertOp b)
            {
                if (a.Line != b.Line) return a.Line - b.Line;
                return b.Col - a.Col;
            });
            foreach (InsertOp op in _rewrites)
            {
                string cur = _lines[op.Line];
                int col = op.Col;
                if (op.AdjustByPrefix && op.Line >= 0 && op.Line < _prefixOffsets.Length)
                    col += _prefixOffsets[op.Line];
                if (col <= cur.Length)
                    _lines[op.Line] = cur.Insert(col, op.Text);
            }
        }

        private List<KeyValuePair<string, DeclInfo>> GetLocalsInScope()
        {
            Dictionary<string, DeclInfo> map = new Dictionary<string, DeclInfo>(StringComparer.Ordinal);
            List<string> order = new List<string>();
            for (int f = 0; f < _frames.Count; f++)
            {
                ScopeFrame frame = _frames[f];
                for (int i = 0; i < frame.Order.Count; i++)
                {
                    string name = frame.Order[i];
                    DeclInfo d = frame.Decls[name];
                    if (map.ContainsKey(name)) map[name] = d;
                    else
                    {
                        map[name] = d;
                        order.Add(name);
                    }
                }
            }
            List<KeyValuePair<string, DeclInfo>> result = new List<KeyValuePair<string, DeclInfo>>();
            for (int i = 0; i < order.Count; i++)
                result.Add(new KeyValuePair<string, DeclInfo>(order[i], map[order[i]]));
            return result;
        }
    }
}