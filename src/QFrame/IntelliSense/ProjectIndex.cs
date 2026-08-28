using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace QFrame.IntelliSense
{
    public sealed class ProjectTypeInfo
    {
        public string Name;
        public string NamespaceName;
        public string Kind;
        public bool IsStatic;
        public List<ProjectMemberInfo> Members = new List<ProjectMemberInfo>();
    }

    public sealed class ProjectMemberInfo
    {
        public string Name;
        public string Kind;
        public string TypeName;
        public bool IsStatic;
        public string Signature;
    }

    public sealed class ProjectIndex
    {
        public List<ProjectTypeInfo> Types = new List<ProjectTypeInfo>();
        private readonly Dictionary<string, ProjectTypeInfo> _byName =
            new Dictionary<string, ProjectTypeInfo>(StringComparer.Ordinal);

        public static ProjectIndex Build(IList<string> fullPaths, IDictionary<string, string> inMemory)
        {
            ProjectIndex idx = new ProjectIndex();
            if (fullPaths == null) return idx;
            for (int i = 0; i < fullPaths.Count; i++)
            {
                string path = fullPaths[i];
                string[] lines = null;
                if (inMemory != null)
                {
                    string text;
                    if (inMemory.TryGetValue(path, out text))
                    {
                        string[] split = text.Replace("\r\n", "\n").Split('\n');
                        if (split.Length > 0 && split[split.Length - 1].Length == 0)
                        {
                            string[] trimmed = new string[split.Length - 1];
                            Array.Copy(split, trimmed, split.Length - 1);
                            split = trimmed;
                        }
                        lines = split;
                    }
                }
                if (lines == null)
                {
                    try
                    {
                        lines = File.ReadAllLines(path, Encoding.UTF8);
                    }
                    catch
                    {
                        continue;
                    }
                }
                FileContext ctx = FileContextParser.Parse(lines, int.MaxValue);
                for (int t = 0; t < ctx.Types.Count; t++)
                {
                    TypeDecl td = ctx.Types[t];
                    ProjectTypeInfo pt = new ProjectTypeInfo();
                    pt.Name = td.Name;
                    pt.NamespaceName = td.NamespaceName;
                    pt.IsStatic = td.IsStatic;
                    pt.Kind = td.Kind == "interface" ? "接口" :
                        td.Kind == "struct" ? "结构" :
                        td.Kind == "enum" ? "枚举" : "类";
                    for (int mi = 0; mi < td.Members.Count; mi++)
                    {
                        MemberDecl md = td.Members[mi];
                        ProjectMemberInfo pm = new ProjectMemberInfo();
                        pm.Name = md.Name;
                        pm.Kind = md.Kind;
                        pm.TypeName = md.TypeName;
                        pm.IsStatic = md.IsStatic;
                        StringBuilder sig = new StringBuilder();
                        sig.Append(md.TypeName);
                        sig.Append(' ');
                        sig.Append(md.Name);
                        if (md.Kind == "方法")
                        {
                            sig.Append('(');
                            for (int pi = 0; pi < md.ParamNames.Count; pi++)
                            {
                                if (pi > 0) sig.Append(", ");
                                sig.Append(md.ParamTypes[pi]);
                                sig.Append(' ');
                                sig.Append(md.ParamNames[pi]);
                            }
                            sig.Append(')');
                        }
                        pm.Signature = sig.ToString();
                        pt.Members.Add(pm);
                    }
                    idx.Types.Add(pt);
                    if (!idx._byName.ContainsKey(pt.Name))
                        idx._byName.Add(pt.Name, pt);
                }
            }
            return idx;
        }

        public ProjectTypeInfo FindType(string name)
        {
            if (name == null) return null;
            ProjectTypeInfo t;
            if (_byName.TryGetValue(name, out t)) return t;
            string simple = name;
            int dot = simple.LastIndexOf('.');
            if (dot >= 0) simple = simple.Substring(dot + 1);
            if (_byName.TryGetValue(simple, out t)) return t;
            return null;
        }
    }
}