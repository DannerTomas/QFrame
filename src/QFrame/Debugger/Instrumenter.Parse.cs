using System;
using System.Collections.Generic;
using System.Text;
using QFrame.Editor;

namespace QFrame.Debugger
{
    public sealed partial class Instrumenter
    {
        private void ProcessTokens(List<LineToken> tokens, int lineIndex)
        {
            for (int i = 0; i < tokens.Count; i++)
            {
                LineToken t = tokens[i];
                if (!IsSignificant(t)) continue;

                bool pushedForToken = false;
                if (_pending != null)
                {
                    if (t.Text == "{")
                    {
                        PushFrame(_pending.Decls, _pending.IsMethod);
                        pushedForToken = true;
                        if (_pending.IsMethod)
                        {
                            InsertOp op = new InsertOp();
                            op.Line = lineIndex;
                            op.Col = t.Start + 1;
                            op.Text = "QFrame.Debug.Runtime.Push();";
                            op.AdjustByPrefix = true;
                            _rewrites.Add(op);
                        }
                    }
                    _pending = null;
                }

                if (t.Text == "{")
                {
                    if (!pushedForToken) PushFrame(null, false);
                    _depth++;
                }
                else if (t.Text == "}")
                {
                    _depth--;
                    while (_frames.Count > 0 && _frames[_frames.Count - 1].DepthAfter > _depth)
                    {
                        ScopeFrame popped = _frames[_frames.Count - 1];
                        _frames.RemoveAt(_frames.Count - 1);
                        if (popped.IsMethodBody)
                        {
                            _inMethod = false;
                            InsertOp op = new InsertOp();
                            op.Line = lineIndex;
                            op.Col = t.Start;
                            op.Text = "QFrame.Debug.Runtime.Pop();";
                            op.AdjustByPrefix = true;
                            _rewrites.Add(op);
                        }
                    }
                }
                else if (t.Text == "(")
                {
                    _parenDepth++;
                    GroupContext g = new GroupContext();
                    g.IsCandidate = _prevSigText != "." && _prevSigText != "new";
                    g.PrevToken = _prevSigText;
                    _groups.Push(g);
                }
                else if (t.Text == ")")
                {
                    _parenDepth--;
                    if (_groups.Count > 0)
                    {
                        GroupContext g = _groups.Pop();
                        if (g.IsCandidate)
                        {
                            List<DeclInfo> decls = ParseGroupDecls(g.Tokens, g.PrevToken);
                            PendingGroup pg = new PendingGroup();
                            pg.IsMethod = IsMethodGroup(g.PrevToken);
                            pg.Decls = decls;
                            _pending = pg;
                        }
                    }
                }
                else if (_groups.Count > 0)
                {
                    _groups.Peek().Tokens.Add(t);
                }

                _prevSigText = t.Text;
            }
        }

        private static bool IsMethodGroup(string prev)
        {
            if (prev == null || prev.Length == 0) return false;
            if (CSharpScanner.IsKeyword(prev)) return false;
            return prev != "." && prev != "new";
        }

        private void PushFrame(List<DeclInfo> decls, bool isMethod)
        {
            ScopeFrame frame = new ScopeFrame();
            frame.DepthAfter = _depth + 1;
            frame.IsMethodBody = isMethod;
            if (decls != null)
            {
                foreach (DeclInfo d in decls)
                {
                    if (d == null || d.Name == null || d.Name.Length == 0) continue;
                    if (!frame.Decls.ContainsKey(d.Name))
                    {
                        frame.Decls[d.Name] = d;
                        frame.Order.Add(d.Name);
                    }
                }
            }
            _frames.Add(frame);
            if (isMethod) _inMethod = true;
        }

        private void CheckStatementDeclarations(List<LineToken> sig, int lineIndex)
        {
            if (_frames.Count == 0) return;
            List<DeclInfo> decls = ParseStatementDecls(sig);
            if (decls.Count == 0) return;
            ScopeFrame frame = _frames[_frames.Count - 1];
            foreach (DeclInfo d in decls)
            {
                d.Line = lineIndex;
                if (!frame.Decls.ContainsKey(d.Name))
                {
                    frame.Decls[d.Name] = d;
                    frame.Order.Add(d.Name);
                }
            }
        }

        private static List<DeclInfo> ParseGroupDecls(List<LineToken> tokens, string prevToken)
        {
            List<DeclInfo> result = new List<DeclInfo>();
            if (tokens.Count == 0) return result;
            if (tokens[0].Text == "out" || tokens[0].Text == "ref" || tokens[0].Text == "in") return result;
            List<List<LineToken>> segments = SplitBySemi(tokens);
            foreach (List<LineToken> seg in segments)
            {
                if (seg.Count == 0) continue;
                if (seg[0].Text == "out" || seg[0].Text == "ref") continue;
                ParseSegment(seg, true, 0, result);
            }
            return result;
        }

        private static List<DeclInfo> ParseStatementDecls(List<LineToken> sig)
        {
            List<DeclInfo> result = new List<DeclInfo>();
            if (sig.Count == 0) return result;
            List<List<LineToken>> segments = SplitBySemi(sig);
            if (segments.Count == 0) return result;
            ParseSegment(segments[0], false, 0, result);
            return result;
        }

        private static void ParseSegment(List<LineToken> seg, bool forcedInit, int lineIndex, List<DeclInfo> result)
        {
            string carryType = null;
            int p = 0;
            while (p < seg.Count)
            {
                if (carryType != null)
                {
                    if (seg[p].Kind != TokenKind.Identifier) { carryType = null; continue; }
                    DeclInfo d = new DeclInfo();
                    d.Name = seg[p].Text;
                    d.TypeName = carryType;
                    d.HasInit = forcedInit;
                    d.Line = lineIndex;
                    d.InsertOffset = seg[p].Start + seg[p].Length;
                    int q = HandleInitTail(seg, p + 1, forcedInit, d);
                    result.Add(d);
                    if (q < seg.Count && seg[q].Text == ",") { p = q + 1; }
                    else break;
                }
                else
                {
                    string typeName;
                    int nameIdx;
                    if (!ScanTypePath(seg, p, out typeName, out nameIdx)) return;
                    if (nameIdx >= seg.Count || seg[nameIdx].Kind != TokenKind.Identifier) return;
                    DeclInfo d = new DeclInfo();
                    d.Name = seg[nameIdx].Text;
                    d.TypeName = typeName;
                    d.HasInit = forcedInit;
                    d.Line = lineIndex;
                    d.InsertOffset = seg[nameIdx].Start + seg[nameIdx].Length;
                    int q = HandleInitTail(seg, nameIdx + 1, forcedInit, d);
                    result.Add(d);
                    if (q < seg.Count && seg[q].Text == ",")
                    {
                        carryType = typeName;
                        p = q + 1;
                    }
                    else break;
                }
            }
        }

        private static int HandleInitTail(List<LineToken> seg, int p, bool forcedInit, DeclInfo d)
        {
            if (p < seg.Count && seg[p].Text == "=")
            {
                d.HasInit = true;
                return ConsumeUntilCommaSemi(seg, p + 1);
            }
            if (p < seg.Count && seg[p].Text == "in")
            {
                d.HasInit = true;
                return p + 1;
            }
            return p;
        }

        private static int ConsumeUntilCommaSemi(List<LineToken> seg, int p)
        {
            int depth = 0;
            while (p < seg.Count)
            {
                string tt = seg[p].Text;
                if (tt == "(" || tt == "[" || tt == "{" || tt == "<") depth++;
                else if (tt == ")" || tt == "]" || tt == "}" || tt == ">")
                {
                    depth--;
                    if (depth < 0) depth = 0;
                }
                else if (depth == 0 && (tt == "," || tt == ";")) return p;
                p++;
            }
            return p;
        }

        private static bool ScanTypePath(List<LineToken> seg, int start, out string typeName, out int nameIdx)
        {
            typeName = "";
            nameIdx = start;
            LineToken first = seg[start];
            if (!IsTypeStart(first)) return false;
            StringBuilder sb = new StringBuilder();
            int p = start;
            sb.Append(first.Text);
            p++;
            while (p + 1 < seg.Count && seg[p].Text == "." && seg[p + 1].Kind == TokenKind.Identifier)
            {
                sb.Append('.');
                sb.Append(seg[p + 1].Text);
                p += 2;
            }
            if (p < seg.Count && seg[p].Text == "<")
            {
                int q = p + 1;
                int depth = 1;
                while (q < seg.Count && depth > 0)
                {
                    if (seg[q].Text == "<") depth++;
                    else if (seg[q].Text == ">") depth--;
                    q++;
                }
                if (depth != 0) return false;
                for (int t = p; t < q; t++)
                    sb.Append(seg[t].Text);
                p = q;
            }
            while (p + 1 < seg.Count && seg[p].Text == "[" && seg[p + 1].Text == "]")
            {
                sb.Append("[]");
                p += 2;
            }
            if (p < seg.Count && seg[p].Text == "?")
            {
                sb.Append("?");
                p++;
            }
            if (p >= seg.Count) return false;
            if (seg[p].Kind != TokenKind.Identifier) return false;
            if (p + 1 < seg.Count)
            {
                string after = seg[p + 1].Text;
                if (after != "," && after != ";" && after != "=" && after != "in" &&
                    after != ")" && after != ">")
                    return false;
            }
            typeName = sb.ToString();
            nameIdx = p;
            return true;
        }

        private static bool IsTypeStart(LineToken t)
        {
            if (t.Kind == TokenKind.Identifier) return HasUpper(t.Text);
            if (t.Kind == TokenKind.Keyword)
                return TypeKeywords.Contains(t.Text);
            return false;
        }

        private static bool HasUpper(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if (char.IsUpper(s[i])) return true;
            return false;
        }

        private static List<List<LineToken>> SplitBySemi(List<LineToken> tokens)
        {
            List<List<LineToken>> segments = new List<List<LineToken>>();
            List<LineToken> cur = new List<LineToken>();
            int depth = 0;
            for (int i = 0; i < tokens.Count; i++)
            {
                string tt = tokens[i].Text;
                if (tt == "(" || tt == "[" || tt == "{" || tt == "<") depth++;
                else if (tt == ")" || tt == "]" || tt == "}" || tt == ">")
                {
                    depth--;
                    if (depth < 0) depth = 0;
                }
                if (depth == 0 && (tt == ";" || tt == ","))
                {
                    segments.Add(cur);
                    cur = new List<LineToken>();
                }
                else
                {
                    cur.Add(tokens[i]);
                }
            }
            if (cur.Count > 0) segments.Add(cur);
            return segments;
        }

        private static List<LineToken> GetSignificant(List<LineToken> tokens)
        {
            List<LineToken> sig = new List<LineToken>();
            for (int i = 0; i < tokens.Count; i++)
            {
                LineToken t = tokens[i];
                if (t.Kind == TokenKind.Whitespace) continue;
                if (t.Kind == TokenKind.Comment) continue;
                if (t.Kind == TokenKind.Preprocessor) continue;
                sig.Add(t);
            }
            return sig;
        }

        private static bool IsSignificant(LineToken t)
        {
            return t.Kind != TokenKind.Whitespace && t.Kind != TokenKind.Comment && t.Kind != TokenKind.Preprocessor;
        }

        private static int FindSingleColon(List<LineToken> sig)
        {
            int count = 0;
            int idx = -1;
            int depth = 0;
            for (int i = 0; i < sig.Count; i++)
            {
                string tt = sig[i].Text;
                if (tt == "(" || tt == "[" || tt == "{" || tt == "<") depth++;
                else if (tt == ")" || tt == "]" || tt == "}" || tt == ">")
                {
                    depth--;
                    if (depth < 0) depth = 0;
                }
                else if (tt == ":" && depth == 0)
                {
                    count++;
                    idx = i;
                }
            }
            if (count == 1) return idx;
            return -1;
        }
    }
}