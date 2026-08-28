using System;
using System.Collections.Generic;
using System.Text;
using QFrame.Editor;

namespace QFrame.IntelliSense
{
    public sealed class CompletionItem
    {
        public string Display;
        public string InsertText;
        public string Kind;
        public string Tooltip;
        public bool IsMember;
    }

    public sealed class CompletionResult
    {
        public int ReplaceLine;
        public int ReplaceCol;
        public int ReplaceLength;
        public List<CompletionItem> Items = new List<CompletionItem>();
        public bool IsMemberCompletion;
    }

    public sealed class TypeDecl
    {
        public string Name;
        public string Kind;
        public int BodyDepth;
        public string NamespaceName;
        public bool IsStatic;
        public List<MemberDecl> Members = new List<MemberDecl>();
    }

    public sealed class MemberDecl
    {
        public string Name;
        public string TypeName;
        public string Kind;
        public bool IsStatic;
        public List<string> ParamNames = new List<string>();
        public List<string> ParamTypes = new List<string>();
        public int BodyDepth;
        public int Line;
    }

    public sealed class LocalDecl
    {
        public string Name;
        public string TypeName;
    }

    public sealed class FileContext
    {
        public List<string> Usings = new List<string>();
        public string CurrentNamespace = "";
        public List<TypeDecl> Types = new List<TypeDecl>();
        public TypeDecl CurrentType = null;
        public MemberDecl CurrentMethod = null;
        public List<LocalDecl> Locals = new List<LocalDecl>();
    }

    public static class FileContextParser
    {
        private static readonly HashSet<string> Modifiers = new HashSet<string>(StringComparer.Ordinal)
        {
            "public", "private", "protected", "internal", "static", "const", "readonly",
            "virtual", "override", "abstract", "sealed", "new", "partial", "async", "unsafe",
            "extern", "volatile", "event", "ref", "out", "in"
        };

        private static readonly HashSet<string> TypeKeywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "bool", "byte", "char", "decimal", "double", "float", "int", "long", "object",
            "sbyte", "short", "string", "uint", "ulong", "ushort", "void", "var", "dynamic"
        };

        public static FileContext Parse(IList<string> lines, int caretLine)
        {
            FileContext ctx = new FileContext();
            int depth = 0;
            TypeDecl currentType = null;
            MemberDecl currentMethod = null;
            int methodBodyDepth = -1;
            bool inMethod = false;
            bool waitingForBody = false;
            ScanState state = new ScanState();

            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                List<LineToken> tokens = CSharpScanner.TokenizeLine(line, state);
                List<LineToken> sig = GetSignificant(tokens);
                int depthBefore = depth;
                bool caretOnThisLine = (i == caretLine);

                if (sig.Count > 0)
                {
                    LineToken first = sig[0];
                    if (first.Kind == TokenKind.Keyword && first.Text == "using")
                    {
                        if (sig[sig.Count - 1].Text == ";" && sig.Count >= 3)
                        {
                            StringBuilder sb = new StringBuilder();
                            for (int k = 1; k < sig.Count - 1; k++)
                            {
                                if (k > 1 && sig[k].Text != ".") sb.Append(' ');
                                sb.Append(sig[k].Text);
                            }
                            if (sb.Length > 0) ctx.Usings.Add(sb.ToString());
                        }
                    }
                    else if (first.Kind == TokenKind.Keyword && first.Text == "namespace")
                    {
                        StringBuilder nsb = new StringBuilder();
                        for (int k = 1; k < sig.Count && sig[k].Text != "{"; k++)
                        {
                            if (sig[k].Text == ".") nsb.Append('.');
                            else if (sig[k].Kind == TokenKind.Identifier) nsb.Append(sig[k].Text);
                        }
                        ctx.CurrentNamespace = nsb.ToString();
                    }
                    else if (!inMethod && currentType == null && depthBefore <= 1)
                    {
                        for (int k = 0; k < sig.Count; k++)
                        {
                            if (sig[k].Kind == TokenKind.Keyword &&
                                (sig[k].Text == "class" || sig[k].Text == "struct" ||
                                 sig[k].Text == "interface" || sig[k].Text == "enum"))
                            {
                                if (k + 1 < sig.Count && sig[k + 1].Kind == TokenKind.Identifier)
                                {
                                    TypeDecl t = new TypeDecl();
                                    t.Name = sig[k + 1].Text;
                                    t.Kind = sig[k].Text;
                                    t.NamespaceName = ctx.CurrentNamespace;
                                    t.BodyDepth = depthBefore + 1;
                                    for (int mi = 0; mi < k; mi++)
                                    {
                                        if (sig[mi].Kind == TokenKind.Keyword && sig[mi].Text == "static")
                                        {
                                            t.IsStatic = true;
                                            break;
                                        }
                                    }
                                    ctx.Types.Add(t);
                                    currentType = t;
                                }
                                break;
                            }
                        }
                    }
                    if (!inMethod && currentType != null && depthBefore == currentType.BodyDepth &&
                        !waitingForBody)
                    {
                        MemberDecl m = ParseMember(sig);
                        if (m != null)
                        {
                            m.Line = i;
                            currentType.Members.Add(m);
                            if (m.Kind == "方法")
                            {
                                currentMethod = m;
                                waitingForBody = true;
                                for (int pi = 0; pi < m.ParamNames.Count; pi++)
                                {
                                    LocalDecl p = new LocalDecl();
                                    p.Name = m.ParamNames[pi];
                                    p.TypeName = m.ParamTypes[pi];
                                    ctx.Locals.Add(p);
                                }
                            }
                        }
                    }
                    if (inMethod && currentMethod != null && depthBefore == methodBodyDepth &&
                        i > currentMethod.Line && i <= caretLine)
                    {
                        string typeName;
                        int nameIdx;
                        if (ScanTypePath(sig, 0, out typeName, out nameIdx) &&
                            nameIdx < sig.Count && sig[nameIdx].Kind == TokenKind.Identifier)
                        {
                            bool dup = false;
                            for (int li = 0; li < ctx.Locals.Count; li++)
                            {
                                if (ctx.Locals[li].Name == sig[nameIdx].Text) { dup = true; break; }
                            }
                            if (!dup)
                            {
                                LocalDecl l = new LocalDecl();
                                l.Name = sig[nameIdx].Text;
                                l.TypeName = typeName;
                                ctx.Locals.Add(l);
                            }
                        }
                    }
                }

                for (int k = 0; k < sig.Count; k++)
                {
                    LineToken t = sig[k];
                    if (t.Text == "{")
                    {
                        depth++;
                        if (waitingForBody && !inMethod)
                        {
                            inMethod = true;
                            waitingForBody = false;
                            methodBodyDepth = depth;
                            if (currentMethod != null) currentMethod.BodyDepth = depth;
                        }
                    }
                    else if (t.Text == "}")
                    {
                        depth--;
                        if (currentType != null && depth < currentType.BodyDepth)
                        {
                            currentType = null;
                        }
                        if (inMethod && depth < methodBodyDepth)
                        {
                            inMethod = false;
                            currentMethod = null;
                        }
                    }
                }

                if (caretOnThisLine)
                {
                    ctx.CurrentType = currentType;
                    ctx.CurrentMethod = currentMethod;
                    break;
                }
            }

            if (ctx.CurrentType != null && ctx.CurrentType.Members != null)
            {
                ctx.CurrentType.Members.Sort(delegate(MemberDecl a, MemberDecl b)
                {
                    return a.Line - b.Line;
                });
            }
            return ctx;
        }

        private static List<LocalDecl> ParseLocals(List<LineToken> sig, MemberDecl method,
            List<string> paramNames, List<string> paramTypes)
        {
            return new List<LocalDecl>();
        }

        private static MemberDecl ParseMember(List<LineToken> sig)
        {
            if (sig.Count < 3) return null;
            int p = 0;
            while (p < sig.Count && sig[p].Kind == TokenKind.Keyword && Modifiers.Contains(sig[p].Text))
                p++;
            if (p >= sig.Count) return null;
            string typeName;
            int nameIdx;
            if (!ScanTypePath(sig, p, out typeName, out nameIdx)) return null;
            if (nameIdx >= sig.Count || sig[nameIdx].Kind != TokenKind.Identifier) return null;
            MemberDecl m = new MemberDecl();
            m.Name = sig[nameIdx].Text;
            m.TypeName = typeName;
            for (int mi = 0; mi < p; mi++)
            {
                if (sig[mi].Kind == TokenKind.Keyword && sig[mi].Text == "static")
                {
                    m.IsStatic = true;
                    break;
                }
            }
            if (nameIdx + 1 >= sig.Count) return null;
            string term = sig[nameIdx + 1].Text;
            if (term == "(")
            {
                m.Kind = "方法";
                List<List<LineToken>> segs = SplitByComma(sig, nameIdx + 2);
                foreach (List<LineToken> seg in segs)
                {
                    string pt;
                    int pn;
                    if (ScanTypePath(seg, 0, out pt, out pn) && pn < seg.Count &&
                        seg[pn].Kind == TokenKind.Identifier)
                    {
                        m.ParamTypes.Add(pt);
                        m.ParamNames.Add(seg[pn].Text);
                    }
                }
            }
            else if (term == ";")
            {
                m.Kind = "字段";
            }
            else if (term == "=")
            {
                m.Kind = "字段";
            }
            else if (term == "{")
            {
                m.Kind = "属性";
            }
            else
            {
                return null;
            }
            return m;
        }

        private static List<List<LineToken>> SplitByComma(List<LineToken> tokens, int start)
        {
            List<List<LineToken>> segs = new List<List<LineToken>>();
            List<LineToken> cur = new List<LineToken>();
            int depth = 0;
            for (int i = start; i < tokens.Count; i++)
            {
                string tt = tokens[i].Text;
                if (tt == "(" || tt == "<" || tt == "[" || tt == "{") depth++;
                else if (tt == ")" || tt == ">" || tt == "]" || tt == "}")
                {
                    depth--;
                    if (depth < 0) break;
                    if (tt == ")") break;
                }
                else if (tt == "," && depth == 0)
                {
                    segs.Add(cur);
                    cur = new List<LineToken>();
                    continue;
                }
                cur.Add(tokens[i]);
            }
            if (cur.Count > 0) segs.Add(cur);
            return segs;
        }

        private static bool ScanTypePath(List<LineToken> seg, int start, out string typeName, out int nameIdx)
        {
            typeName = "";
            nameIdx = start;
            if (start >= seg.Count) return false;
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
            typeName = sb.ToString();
            nameIdx = p;
            return true;
        }

        private static bool IsTypeStart(LineToken t)
        {
            if (t.Kind == TokenKind.Identifier)
            {
                for (int i = 0; i < t.Text.Length; i++)
                    if (char.IsUpper(t.Text[i])) return true;
                return false;
            }
            if (t.Kind == TokenKind.Keyword)
                return TypeKeywords.Contains(t.Text);
            return false;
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
    }
}