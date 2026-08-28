using System;
using System.Collections.Generic;
using System.Text;
using QFrame.Editor;

namespace QFrame.IntelliSense
{
    public static class CompletionProvider
    {
        private static readonly string[] Keywords =
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char",
            "checked", "class", "const", "continue", "decimal", "default", "delegate", "do",
            "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
            "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int",
            "interface", "internal", "is", "lock", "long", "namespace", "new", "null",
            "object", "operator", "out", "override", "params", "private", "protected",
            "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof",
            "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
            "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using",
            "virtual", "void", "volatile", "while"
        };

        private static readonly string[][] Snippets =
        {
            new string[] { "for", "for (int i = 0; i < n; i++)\n{\n    \n}", "for 循环" },
            new string[] { "foreach", "foreach (var item in collection)\n{\n    \n}", "foreach 循环" },
            new string[] { "if", "if (condition)\n{\n    \n}", "if 语句" },
            new string[] { "while", "while (condition)\n{\n    \n}", "while 循环" },
            new string[] { "switch", "switch (value)\n{\n    case 1:\n        break;\n    default:\n        break;\n}", "switch 语句" },
            new string[] { "try", "try\n{\n    \n}\ncatch (Exception ex)\n{\n    \n}", "try-catch 语句" },
            new string[] { "class", "class MyClass\n{\n    \n}", "类声明" },
            new string[] { "main", "static void Main(string[] args)\n{\n    \n}", "Main 方法" },
            new string[] { "prop", "public int MyProperty { get; set; }", "属性声明" }
        };

        private static readonly string[] CommonNamespaces =
        {
            "System", "System.Collections.Generic", "System.IO", "System.Linq", "System.Text",
            "System.Threading", "System.Diagnostics", "System.Windows.Forms", "System.Drawing",
            "System.Data", "System.Xml", "System.Net", "System.Text.RegularExpressions",
            "System.Collections", "System.Globalization", "System.ComponentModel",
            "System.Security", "System.Reflection"
        };

        public static CompletionResult GetCompletions(IList<string> lines, int caretLine, int caretCol,
            bool force, FileContext ctx, ICollection<string> projectTypeNames)
        {
            return GetCompletions(lines, caretLine, caretCol, force, ctx, projectTypeNames, null);
        }

        public static CompletionResult GetCompletions(IList<string> lines, int caretLine, int caretCol,
            bool force, FileContext ctx, ICollection<string> projectTypeNames, ProjectIndex projectIndex)
        {
            CompletionResult result = new CompletionResult();
            string currentLine = caretLine < lines.Count ? lines[caretLine] : "";
            if (caretCol > currentLine.Length) caretCol = currentLine.Length;

            string before = currentLine.Substring(0, caretCol);
            int dot = before.LastIndexOf('.');
            if (dot >= 0)
            {
                string target = before.Substring(0, dot);
                string trigger = before.Substring(dot + 1);
                if (IsIdentifierText(trigger))
                {
                    string chain = ExtractChain(target);
                    if (chain.Length > 0)
                    {
                        MemberCompletion(chain, trigger, ctx, projectTypeNames, projectIndex, result);
                        if (result.Items.Count > 0)
                        {
                            result.ReplaceLine = caretLine;
                            result.ReplaceCol = dot + 1;
                            result.ReplaceLength = trigger.Length;
                            result.IsMemberCompletion = true;
                            return result;
                        }
                    }
                }
            }

            int wordStart = caretCol;
            while (wordStart > 0 && IsIdentifierChar(currentLine[wordStart - 1])) wordStart--;
            string word = currentLine.Substring(wordStart, caretCol - wordStart);
            if (word.Length == 0 && !force) return result;

            result.ReplaceLine = caretLine;
            result.ReplaceCol = wordStart;
            result.ReplaceLength = word.Length;
            WordCompletion(word, ctx, projectTypeNames, result);
            return result;
        }

        private static bool IsIdentifierText(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if (!IsIdentifierChar(s[i])) return false;
            return true;
        }

        private static bool IsIdentifierChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private static string ExtractChain(string before)
        {
            string s = before;
            int end = s.Length;
            while (end > 0 && char.IsWhiteSpace(s[end - 1])) end--;
            int start = end;
            while (start > 0 && IsIdentifierChar(s[start - 1])) start--;
            if (start == end) return "";
            string first = s.Substring(start, end - start);
            StringBuilder chain = new StringBuilder(first);
            int p = start;
            while (p > 0)
            {
                if (s[p - 1] != '.') break;
                int q = p - 1;
                while (q > 0 && char.IsWhiteSpace(s[q - 1])) q--;
                int r = q;
                while (r > 0 && IsIdentifierChar(s[r - 1])) r--;
                if (r == q) break;
                chain.Insert(0, '.');
                chain.Insert(0, s.Substring(r, q - r));
                p = r;
            }
            return chain.ToString();
        }

        private static void MemberCompletion(string chain, string trigger, FileContext ctx,
            ICollection<string> projectTypeNames, ProjectIndex projectIndex, CompletionResult result)
        {
            string[] parts = chain.Split('.');
            Type current = ResolveFirst(parts[0], ctx, projectTypeNames);
            if (current == null)
            {
                if (projectIndex != null && parts.Length == 1)
                {
                    ProjectTypeInfo pt = ResolveProjectFirst(parts[0], ctx, projectIndex);
                    if (pt != null)
                    {
                        AddProjectMembers(pt, trigger, result);
                        return;
                    }
                }
                return;
            }
            for (int i = 1; i < parts.Length; i++)
            {
                current = ResolveMemberType(current, parts[i]);
                if (current == null) return;
            }
            if (current == null) return;
            List<MemberInfo2> members = ReflectionCache.GetMembers(current);
            for (int i = 0; i < members.Count; i++)
            {
                MemberInfo2 m = members[i];
                if (trigger.Length > 0 && !m.Name.StartsWith(trigger, StringComparison.OrdinalIgnoreCase)) continue;
                if (m.Name.StartsWith("get_") || m.Name.StartsWith("set_")) continue;
                CompletionItem item = new CompletionItem();
                item.Display = m.Name;
                item.InsertText = m.Name;
                item.IsMember = true;
                item.Tooltip = m.Signature + (m.OverloadCount > 1 ? " (+" + (m.OverloadCount - 1) + " 个重载)" : "") +
                    (m.IsStatic ? "  [静态]" : "");
                if (m.Kind == "方法") item.Kind = "方法";
                else if (m.Kind == "属性") item.Kind = "属性";
                else if (m.Kind == "事件") item.Kind = "事件";
                else if (m.Kind == "常量") item.Kind = "常量";
                else item.Kind = "字段";
                result.Items.Add(item);
            }
            SortItems(result.Items);
        }

        private static ProjectTypeInfo ResolveProjectFirst(string name, FileContext ctx, ProjectIndex projectIndex)
        {
            if (projectIndex == null || name == null) return null;
            ProjectTypeInfo pt = projectIndex.FindType(name);
            if (pt != null) return pt;
            for (int i = 0; i < ctx.Locals.Count; i++)
            {
                if (ctx.Locals[i].Name == name)
                    return projectIndex.FindType(ctx.Locals[i].TypeName);
            }
            if (ctx.CurrentType != null)
            {
                for (int i = 0; i < ctx.CurrentType.Members.Count; i++)
                {
                    MemberDecl m = ctx.CurrentType.Members[i];
                    if (m.Name == name)
                        return projectIndex.FindType(m.TypeName);
                }
            }
            return null;
        }

        private static void AddProjectMembers(ProjectTypeInfo pt, string trigger, CompletionResult result)
        {
            for (int i = 0; i < pt.Members.Count; i++)
            {
                ProjectMemberInfo m = pt.Members[i];
                if (trigger.Length > 0 && !m.Name.StartsWith(trigger, StringComparison.OrdinalIgnoreCase)) continue;
                CompletionItem item = new CompletionItem();
                item.Display = m.Name;
                item.InsertText = m.Name;
                item.IsMember = true;
                item.Tooltip = m.Signature + (m.IsStatic ? "  [静态]" : "");
                if (m.Kind == "方法") item.Kind = "方法";
                else if (m.Kind == "属性") item.Kind = "属性";
                else if (m.Kind == "事件") item.Kind = "事件";
                else item.Kind = "字段";
                result.Items.Add(item);
            }
            SortItems(result.Items);
        }

        private static Type ResolveFirst(string name, FileContext ctx, ICollection<string> projectTypeNames)
        {
            Type builtin = ReflectionCache.ResolveBuiltin(name);
            if (builtin != null) return builtin;
            for (int i = 0; i < ctx.Locals.Count; i++)
            {
                if (ctx.Locals[i].Name == name)
                    return ResolveTypeName(ctx.Locals[i].TypeName, ctx);
            }
            if (ctx.CurrentType != null)
            {
                for (int i = 0; i < ctx.CurrentType.Members.Count; i++)
                {
                    MemberDecl m = ctx.CurrentType.Members[i];
                    if (m.Name == name)
                        return ResolveTypeName(m.TypeName, ctx);
                }
            }
            return ResolveTypeName(name, ctx);
        }

        private static Type ResolveMemberType(Type type, string memberName)
        {
            List<MemberInfo2> members = ReflectionCache.GetMembers(type);
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i].Name == memberName)
                    return members[i].ReturnType;
            }
            return null;
        }

        private static Type ResolveTypeName(string typeName, FileContext ctx)
        {
            if (typeName == null) return null;
            typeName = typeName.Trim();
            if (typeName.Length == 0) return null;
            Type builtin = ReflectionCache.ResolveBuiltin(typeName);
            if (builtin != null) return builtin;
            if (typeName.EndsWith("[]"))
            {
                Type elem = ResolveTypeName(typeName.Substring(0, typeName.Length - 2), ctx);
                return elem == null ? null : elem.MakeArrayType();
            }
            int generic = typeName.IndexOf('<');
            if (generic >= 0)
            {
                string baseName = typeName.Substring(0, generic);
                Type def = ResolveTypeName(baseName, ctx);
                if (def == null || !def.IsGenericTypeDefinition) return null;
                string argsText = typeName.Substring(generic + 1, typeName.Length - generic - 2);
                string[] argNames = argsText.Split(',');
                Type[] args = new Type[argNames.Length];
                for (int i = 0; i < argNames.Length; i++)
                {
                    args[i] = ResolveTypeName(argNames[i].Trim(), ctx);
                    if (args[i] == null) return null;
                }
                try
                {
                    return def.MakeGenericType(args);
                }
                catch
                {
                    return null;
                }
            }
            string simple = typeName;
            if (simple.IndexOf('.') >= 0)
                simple = simple.Substring(simple.LastIndexOf('.') + 1);
            IEnumerator<Type> matches = ReflectionCache.GetTypesByShortName(simple).GetEnumerator();
            if (matches.MoveNext()) return matches.Current;
            return null;
        }

        private static void WordCompletion(string word, FileContext ctx,
            ICollection<string> projectTypeNames, CompletionResult result)
        {
            for (int i = 0; i < Keywords.Length; i++)
            {
                if (word.Length > 0 && !Keywords[i].StartsWith(word, StringComparison.OrdinalIgnoreCase)) continue;
                CompletionItem item = new CompletionItem();
                item.Display = Keywords[i];
                item.InsertText = Keywords[i];
                item.Kind = "关键字";
                item.Tooltip = "C# 关键字";
                result.Items.Add(item);
            }
            for (int i = 0; i < Snippets.Length; i++)
            {
                string name = Snippets[i][0];
                if (word.Length > 0 && !name.StartsWith(word, StringComparison.OrdinalIgnoreCase)) continue;
                CompletionItem item = new CompletionItem();
                item.Display = name;
                item.InsertText = Snippets[i][1];
                item.Kind = "代码片段";
                item.Tooltip = Snippets[i][2];
                result.Items.Add(item);
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            List<string> namespaces = new List<string>();
            if (ctx.Usings.Count > 0)
            {
                for (int i = 0; i < ctx.Usings.Count; i++)
                {
                    string ns = ctx.Usings[i];
                    if (!namespaces.Contains(ns)) namespaces.Add(ns);
                    AddTypesFromNamespace(ns, word, seen, result);
                }
            }
            else
            {
                for (int i = 0; i < CommonNamespaces.Length; i++)
                    AddTypesFromNamespace(CommonNamespaces[i], word, seen, result);
            }
            if (ctx.CurrentNamespace != null && ctx.CurrentNamespace.Length > 0)
                AddTypesFromNamespace(ctx.CurrentNamespace, word, seen, result);

            if (projectTypeNames != null)
            {
                foreach (string tn in projectTypeNames)
                {
                    if (word.Length > 0 && !tn.StartsWith(word, StringComparison.OrdinalIgnoreCase)) continue;
                    if (seen.Contains(tn)) continue;
                    seen.Add(tn);
                    CompletionItem item = new CompletionItem();
                    item.Display = tn;
                    item.InsertText = tn;
                    item.Kind = "类型";
                    item.Tooltip = "项目中的类型";
                    result.Items.Add(item);
                }
            }

            for (int i = 0; i < ctx.Locals.Count; i++)
            {
                string n = ctx.Locals[i].Name;
                if (word.Length > 0 && !n.StartsWith(word, StringComparison.OrdinalIgnoreCase)) continue;
                if (seen.Contains(n)) continue;
                seen.Add(n);
                CompletionItem item = new CompletionItem();
                item.Display = n;
                item.InsertText = n;
                item.Kind = "局部变量";
                item.Tooltip = "变量 " + n + " : " + ctx.Locals[i].TypeName;
                result.Items.Add(item);
            }

            if (ctx.CurrentType != null)
            {
                for (int i = 0; i < ctx.CurrentType.Members.Count; i++)
                {
                    MemberDecl m = ctx.CurrentType.Members[i];
                    if (word.Length > 0 && !m.Name.StartsWith(word, StringComparison.OrdinalIgnoreCase)) continue;
                    if (seen.Contains(m.Name)) continue;
                    seen.Add(m.Name);
                    CompletionItem item = new CompletionItem();
                    item.Display = m.Name;
                    item.InsertText = m.Name;
                    item.Kind = m.Kind;
                    item.Tooltip = m.Kind + " " + m.Name + " : " + m.TypeName;
                    result.Items.Add(item);
                }
            }

            if (result.Items.Count > 200)
                result.Items.RemoveRange(200, result.Items.Count - 200);
            SortItems(result.Items);
        }

        private static void AddTypesFromNamespace(string ns, string word, HashSet<string> seen,
            CompletionResult result)
        {
            if (ns == null || ns.Length == 0) return;
            IEnumerator<Type> types = ReflectionCache.GetTypesInNamespace(ns).GetEnumerator();
            int count = 0;
            while (types.MoveNext())
            {
                Type t = types.Current;
                if (t == null || t.Name == null) continue;
                if (t.Name.IndexOf('`') >= 0) continue;
                if (seen.Contains(t.Name)) continue;
                if (word.Length > 0 && !t.Name.StartsWith(word, StringComparison.OrdinalIgnoreCase)) continue;
                seen.Add(t.Name);
                CompletionItem item = new CompletionItem();
                item.Display = t.Name;
                item.InsertText = t.Name;
                item.Tooltip = ns + "." + t.Name;
                if (t.IsInterface) item.Kind = "接口";
                else if (t.IsEnum) item.Kind = "枚举";
                else if (t.IsValueType && !t.IsPrimitive) item.Kind = "结构";
                else if (typeof(MulticastDelegate).IsAssignableFrom(t)) item.Kind = "委托";
                else item.Kind = "类";
                result.Items.Add(item);
                count++;
                if (count > 120) break;
            }
        }

        private static void SortItems(List<CompletionItem> items)
        {
            string[] order = { "关键字", "代码片段", "类", "结构", "接口", "枚举", "委托", "类型",
                "局部变量", "参数", "字段", "常量", "属性", "方法", "事件", "命名空间" };
            items.Sort(delegate(CompletionItem a, CompletionItem b)
            {
                int ka = Array.IndexOf(order, a.Kind);
                int kb = Array.IndexOf(order, b.Kind);
                if (ka < 0) ka = 99;
                if (kb < 0) kb = 99;
                if (ka != kb) return ka - kb;
                return string.CompareOrdinal(a.Display, b.Display);
            });
        }
    }
}