using System;
using System.Collections.Generic;
using QFrame.IntelliSense;

namespace QFrame.Tests
{
    internal static class CompletionCrossFileTests
    {
        private const string UtilsSource =
            "using System;\n" +
            "namespace Helpers\n" +
            "{\n" +
            "    public static class Utils\n" +
            "    {\n" +
            "        public static int Add(int a, int b)\n" +
            "        {\n" +
            "            return a + b;\n" +
            "        }\n" +
            "        public static void DoWork()\n" +
            "        {\n" +
            "        }\n" +
            "        public static int Count = 0;\n" +
            "    }\n" +
            "}\n";

        private const string OtherSource =
            "using System;\n" +
            "namespace Helpers\n" +
            "{\n" +
            "    public class Counter\n" +
            "    {\n" +
            "        public int Value;\n" +
            "        public void Increment()\n" +
            "        {\n" +
            "            Value++;\n" +
            "        }\n" +
            "        public static string Name = \"x\";\n" +
            "    }\n" +
            "}\n";

        public static void Run()
        {
            ProjectIndex idx = ProjectIndex.Build(
                new string[] { "Utils.cs", "Other.cs" },
                new Dictionary<string, string>
                {
                    { "Utils.cs", UtilsSource },
                    { "Other.cs", OtherSource }
                });

            ProjectTypeInfo utils = idx.FindType("Utils");
            Program.Check(utils != null && utils.IsStatic && utils.Kind == "类",
                "index: static class Utils found");
            Program.Check(utils != null && utils.Members.Count == 3,
                "index: Utils has 3 members (got " + (utils == null ? 0 : utils.Members.Count) + ")");
            Program.Check(utils != null && utils.Members[0].Name == "Add" &&
                utils.Members[0].IsStatic && utils.Members[0].Signature == "int Add(int a, int b)",
                "index: Add signature parsed");
            ProjectTypeInfo counter = idx.FindType("Helpers.Counter");
            Program.Check(counter != null && !counter.IsStatic && counter.Kind == "类",
                "index: qualified name Counter found");

            TestStaticMemberCompletion(idx);
            TestInstanceMemberCompletion(idx);
            TestInMemoryEdit(idx);
        }

        private static void TestStaticMemberCompletion(ProjectIndex idx)
        {
            string[] lines =
            {
                "using System;",
                "using Helpers;",
                "namespace App",
                "{",
                "    internal static class Program",
                "    {",
                "        private static void Main()",
                "        {",
                "            Utils.",
                "        }",
                "    }",
                "}"
            };
            FileContext ctx = FileContextParser.Parse(lines, 8);
            CompletionResult res = CompletionProvider.GetCompletions(lines, 8, lines[8].Length, false, ctx, null, idx);
            bool hasAdd = false;
            bool hasDoWork = false;
            bool hasCount = false;
            for (int i = 0; i < res.Items.Count; i++)
            {
                if (res.Items[i].Display == "Add" && res.Items[i].IsMember && res.Items[i].Kind == "方法")
                    hasAdd = true;
                if (res.Items[i].Display == "DoWork" && res.Items[i].Kind == "方法") hasDoWork = true;
                if (res.Items[i].Display == "Count" && res.Items[i].Kind == "字段") hasCount = true;
            }
            Program.Check(res.IsMemberCompletion && hasAdd && hasDoWork && hasCount,
                "cross-file: Utils. shows Add/DoWork/Count");
            for (int i = 0; i < res.Items.Count; i++)
            {
                if (res.Items[i].Display == "Add")
                    Program.Check(res.Items[i].Tooltip.IndexOf("int Add(int a, int b)") >= 0,
                        "cross-file: Add tooltip has signature");
            }
        }

        private static void TestInstanceMemberCompletion(ProjectIndex idx)
        {
            string[] lines =
            {
                "using System;",
                "using Helpers;",
                "namespace App",
                "{",
                "    internal static class Program",
                "    {",
                "        private static void Main()",
                "        {",
                "            Counter c = new Counter();",
                "            c.",
                "        }",
                "    }",
                "}"
            };
            FileContext ctx = FileContextParser.Parse(lines, 9);
            CompletionResult res = CompletionProvider.GetCompletions(lines, 9, lines[9].Length, false, ctx, null, idx);
            bool hasIncrement = false;
            bool hasValue = false;
            bool hasName = false;
            for (int i = 0; i < res.Items.Count; i++)
            {
                if (res.Items[i].Display == "Increment" && res.Items[i].Kind == "方法") hasIncrement = true;
                if (res.Items[i].Display == "Value" && res.Items[i].Kind == "字段") hasValue = true;
                if (res.Items[i].Display == "Name" && res.Items[i].Kind == "字段") hasName = true;
            }
            Program.Check(hasIncrement && hasValue && hasName,
                "cross-file: c. (local var type Counter) shows members");
        }

        private static void TestInMemoryEdit(ProjectIndex idx)
        {
            string[] lines =
            {
                "using System;",
                "namespace Helpers",
                "{",
                "    public static class Utils",
                "    {",
                "        public static void NewMethod()",
                "        {",
                "        }",
                "    }",
                "}",
                "using Helpers;",
                "namespace App",
                "{",
                "    internal static class Program",
                "    {",
                "        private static void Main()",
                "        {",
                "            Utils.",
                "        }",
                "    }",
                "}"
            };
            ProjectIndex updated = ProjectIndex.Build(
                new string[] { "Utils.cs", "Other.cs" },
                new Dictionary<string, string>
                {
                    { "Utils.cs", "using System;\nnamespace Helpers\n{\n    public static class Utils\n    {\n        public static void NewMethod()\n        {\n        }\n    }\n}\n" },
                    { "Other.cs", OtherSource }
                });
            FileContext ctx = FileContextParser.Parse(lines, 17);
            CompletionResult res = CompletionProvider.GetCompletions(lines, 17, lines[17].Length, false, ctx, null, updated);
            bool hasNew = false;
            for (int i = 0; i < res.Items.Count; i++)
            {
                if (res.Items[i].Display == "NewMethod") hasNew = true;
            }
            Program.Check(hasNew, "cross-file: in-memory edited file indexed");
        }
    }
}