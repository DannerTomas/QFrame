using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace QFrame.IntelliSense
{
    public sealed class MemberInfo2
    {
        public string Name;
        public string Kind;      // Method, Property, Field, Event
        public string Signature;
        public Type ReturnType;
        public bool IsStatic;
        public int OverloadCount;
    }

    public static class ReflectionCache
    {
        private static readonly Dictionary<string, List<Type>> TypesByName =
            new Dictionary<string, List<Type>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, List<Type>> TypesByNamespace =
            new Dictionary<string, List<Type>>(StringComparer.Ordinal);
        private static readonly Dictionary<Type, List<MemberInfo2>> Members =
            new Dictionary<Type, List<MemberInfo2>>();
        private static readonly object Sync = new object();
        private static bool _loaded;

        private static readonly string[] Assemblies =
        {
            "mscorlib", "System", "System.Core", "System.Drawing", "System.Windows.Forms",
            "System.Xml", "System.Data", "System.Configuration"
        };

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            lock (Sync)
            {
                if (_loaded) return;
                for (int i = 0; i < Assemblies.Length; i++)
                {
                    try
                    {
                        Assembly asm = Assembly.Load(Assemblies[i]);
                        IndexAssembly(asm);
                    }
                    catch
                    {
                    }
                }
                _loaded = true;
            }
        }

        private static void IndexAssembly(Assembly asm)
        {
            Type[] types;
            try
            {
                types = asm.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types;
            }
            if (types == null) return;
            for (int i = 0; i < types.Length; i++)
            {
                Type t = types[i];
                if (t == null) continue;
                if (!t.IsPublic && !t.IsNestedPublic) continue;
                string name = t.Name;
                List<Type> list;
                if (!TypesByName.TryGetValue(name, out list))
                {
                    list = new List<Type>();
                    TypesByName[name] = list;
                }
                if (!list.Contains(t)) list.Add(t);
                if (t.Namespace != null)
                {
                    List<Type> ns;
                    if (!TypesByNamespace.TryGetValue(t.Namespace, out ns))
                    {
                        ns = new List<Type>();
                        TypesByNamespace[t.Namespace] = ns;
                    }
                    if (!ns.Contains(t)) ns.Add(t);
                }
            }
        }

        public static IEnumerable<Type> GetTypesByShortName(string name)
        {
            EnsureLoaded();
            List<Type> list;
            if (TypesByName.TryGetValue(name, out list)) return list;
            return new Type[0];
        }

        public static IEnumerable<Type> GetTypesInNamespace(string ns)
        {
            EnsureLoaded();
            List<Type> list;
            if (TypesByNamespace.TryGetValue(ns, out list)) return list;
            return new Type[0];
        }

        public static List<MemberInfo2> GetMembers(Type type)
        {
            if (type == null) return new List<MemberInfo2>();
            lock (Sync)
            {
                EnsureLoaded();
                List<MemberInfo2> cached;
                if (Members.TryGetValue(type, out cached)) return cached;
            }
            List<MemberInfo2> list2 = BuildMembers(type);
            lock (Sync)
            {
                Members[type] = list2;
            }
            return list2;
        }

        private static List<MemberInfo2> BuildMembers(Type type)
        {
            Dictionary<string, MemberInfo2> map = new Dictionary<string, MemberInfo2>(StringComparer.Ordinal);
            MemberInfo[] members = type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            for (int i = 0; i < members.Length; i++)
            {
                MemberInfo m = members[i];
                if (m is MethodInfo)
                {
                    MethodInfo mi = (MethodInfo)m;
                    if (mi.IsSpecialName) continue;
                    AddOrOverload(map, mi.Name, "方法", FormatMethod(mi), mi.ReturnType, mi.IsStatic);
                }
                else if (m is PropertyInfo)
                {
                    PropertyInfo pi = (PropertyInfo)m;
                    if (pi.GetIndexParameters().Length > 0) continue;
                    AddMember(map, pi.Name, "属性", pi.PropertyType, GetAccessors(pi));
                }
                else if (m is FieldInfo)
                {
                    FieldInfo fi = (FieldInfo)m;
                    string kind = fi.IsLiteral ? "常量" : "字段";
                    AddMember(map, fi.Name, kind, fi.FieldType, fi.IsStatic);
                }
                else if (m is EventInfo)
                {
                    EventInfo ei = (EventInfo)m;
                    AddMember(map, ei.Name, "事件", ei.EventHandlerType, GetEventAccessors(ei));
                }
            }
            List<MemberInfo2> result = new List<MemberInfo2>(map.Count);
            foreach (KeyValuePair<string, MemberInfo2> kv in map)
                result.Add(kv.Value);
            result.Sort(delegate(MemberInfo2 a, MemberInfo2 b)
            {
                return string.CompareOrdinal(a.Name, b.Name);
            });
            return result;
        }

        private static void AddMember(Dictionary<string, MemberInfo2> map, string name, string kind,
            Type returnType, bool isStatic)
        {
            MemberInfo2 m;
            if (map.TryGetValue(name, out m))
            {
                m.OverloadCount++;
                return;
            }
            m = new MemberInfo2();
            m.Name = name;
            m.Kind = kind;
            m.Signature = FormatMemberSignature(name, kind, returnType, isStatic);
            m.ReturnType = returnType;
            m.IsStatic = isStatic;
            m.OverloadCount = 1;
            map[name] = m;
        }

        private static void AddOrOverload(Dictionary<string, MemberInfo2> map, string name, string kind,
            string signature, Type returnType, bool isStatic)
        {
            MemberInfo2 m;
            if (map.TryGetValue(name, out m))
            {
                m.OverloadCount++;
                if (m.Signature.IndexOf('(') < 0)
                    m.Signature = signature;
                return;
            }
            m = new MemberInfo2();
            m.Name = name;
            m.Kind = kind;
            m.Signature = signature;
            m.ReturnType = returnType;
            m.IsStatic = isStatic;
            m.OverloadCount = 1;
            map[name] = m;
        }

        private static bool GetAccessors(PropertyInfo pi)
        {
            try
            {
                MethodInfo g = pi.GetGetMethod();
                MethodInfo s = pi.GetSetMethod();
                return (g != null && g.IsStatic) || (s != null && s.IsStatic);
            }
            catch
            {
                return false;
            }
        }

        private static bool GetEventAccessors(EventInfo ei)
        {
            try
            {
                MethodInfo a = ei.GetAddMethod();
                return a != null && a.IsStatic;
            }
            catch
            {
                return false;
            }
        }

        private static string FormatMethod(MethodInfo mi)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(TypeName(mi.ReturnType));
            sb.Append(' ');
            sb.Append(mi.Name);
            sb.Append('(');
            ParameterInfo[] ps = mi.GetParameters();
            for (int i = 0; i < ps.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(TypeName(ps[i].ParameterType));
                if (ps[i].Name != null)
                {
                    sb.Append(' ');
                    sb.Append(ps[i].Name);
                }
            }
            sb.Append(')');
            return sb.ToString();
        }

        private static string FormatMemberSignature(string name, string kind, Type returnType, bool isStatic)
        {
            StringBuilder sb = new StringBuilder();
            if (returnType != null)
            {
                sb.Append(TypeName(returnType));
                sb.Append(' ');
            }
            sb.Append(name);
            if (kind == "方法") sb.Append("()");
            return sb.ToString();
        }

        public static string TypeName(Type t)
        {
            if (t == null) return "";
            if (t == typeof(void)) return "void";
            if (t == typeof(string)) return "string";
            if (t == typeof(int)) return "int";
            if (t == typeof(long)) return "long";
            if (t == typeof(short)) return "short";
            if (t == typeof(byte)) return "byte";
            if (t == typeof(bool)) return "bool";
            if (t == typeof(double)) return "double";
            if (t == typeof(float)) return "float";
            if (t == typeof(decimal)) return "decimal";
            if (t == typeof(char)) return "char";
            if (t == typeof(object)) return "object";
            if (t == typeof(uint)) return "uint";
            if (t == typeof(ulong)) return "ulong";
            if (t == typeof(sbyte)) return "sbyte";
            if (t == typeof(ushort)) return "ushort";
            if (t.IsArray)
            {
                return TypeName(t.GetElementType()) + "[]";
            }
            if (t.IsGenericType)
            {
                Type def = t.GetGenericTypeDefinition();
                string baseName = def.Name;
                int tick = baseName.IndexOf('`');
                if (tick > 0) baseName = baseName.Substring(0, tick);
                StringBuilder sb = new StringBuilder();
                sb.Append(baseName);
                sb.Append('<');
                Type[] args = t.GetGenericArguments();
                for (int i = 0; i < args.Length; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(TypeName(args[i]));
                }
                sb.Append('>');
                return sb.ToString();
            }
            return t.Name;
        }

        public static Type ResolveBuiltin(string name)
        {
            switch (name)
            {
                case "string": return typeof(string);
                case "int": return typeof(int);
                case "long": return typeof(long);
                case "short": return typeof(short);
                case "byte": return typeof(byte);
                case "bool": return typeof(bool);
                case "double": return typeof(double);
                case "float": return typeof(float);
                case "decimal": return typeof(decimal);
                case "char": return typeof(char);
                case "object": return typeof(object);
                case "uint": return typeof(uint);
                case "ulong": return typeof(ulong);
                case "sbyte": return typeof(sbyte);
                case "ushort": return typeof(ushort);
                case "void": return typeof(void);
            }
            return null;
        }
    }
}