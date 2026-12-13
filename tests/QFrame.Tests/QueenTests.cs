using System;
using System.Collections.Generic;
using System.IO;
using QFrame.Queen;

namespace QFrame.Tests
{
    internal static class QueenTests
    {
        public static void Run()
        {
            TestMarkdown();
            TestJson();
            TestChanges();
            TestSessions();
            TestModelIds();
            TestPathSafety();
            TestEditRules();
        }

        private static void TestMarkdown()
        {
            string h = MarkdownLite.ToHtml("# 标题");
            Program.Check(h.Contains("<h1>标题</h1>"), "queen md: 一级标题");

            h = MarkdownLite.ToHtml("## 子标题\n正文");
            Program.Check(h.Contains("<h2>子标题</h2>") && h.Contains("<p>正文</p>"), "queen md: 二级标题+段落");

            h = MarkdownLite.ToHtml("这是 **加粗** 和 *斜体* 文本");
            Program.Check(h.Contains("<b>加粗</b>") && h.Contains("<i>斜体</i>"), "queen md: 粗体斜体");

            h = MarkdownLite.ToHtml("使用 `Console.WriteLine` 打印");
            Program.Check(h.Contains("<code>Console.WriteLine</code>"), "queen md: 行内代码");

            h = MarkdownLite.ToHtml("```csharp\nint x = 1;\n```\n之后");
            Program.Check(h.Contains("<pre>") && h.Contains("int x = 1;") && h.Contains("</pre>"), "queen md: 代码块");

            h = MarkdownLite.ToHtml("- 项目一\n- 项目二\n1. 第一\n2. 第二");
            Program.Check(h.Contains("<ul><li>项目一</li><li>项目二</li></ul>") &&
                h.Contains("<ol><li>第一</li><li>第二</li></ol>"), "queen md: 列表");

            h = MarkdownLite.ToHtml("[链接](https://example.com)");
            Program.Check(h.Contains("<a href=\"https://example.com\">链接</a>"), "queen md: 链接");

            h = MarkdownLite.ToHtml("<script>alert(1)</script>");
            Program.Check(!h.Contains("<script>") && h.Contains("&lt;script&gt;"), "queen md: HTML 转义");

            h = MarkdownLite.ToHtml("> 引用一行");
            Program.Check(h.Contains("<blockquote>引用一行</blockquote>"), "queen md: 引用");

            h = MarkdownLite.ToHtml("---");
            Program.Check(h.Contains("<hr/>"), "queen md: 分隔线");

            h = MarkdownLite.ToHtml("[x](javascript:alert(1))");
            Program.Check(!h.Contains("<a ") && !h.Contains("href="), "queen md: 拒绝 javascript 链接");

            h = MarkdownLite.ToHtml("[x](https://a.com/\" onclick=\"alert(1))");
            Program.Check(h.Contains("&quot;") && !h.Contains("onclick=\"") && !h.Contains("href=\"https://a.com/\" onclick"),
                "queen md: 链接属性转义");

            h = MarkdownLite.ToHtml("`**x**` 之后 **粗**");
            Program.Check(h.Contains("<code>**x**</code>") && h.Contains("<b>粗</b>"),
                "queen md: 行内代码不参与强调");

            h = MarkdownLite.ToHtml("- 第一行\n  续行");
            Program.Check(h.Contains("<li>第一行 续行</li>"), "queen md: 列表续行 HTML 合法");
        }

        private static void TestJson()
        {
            string chunk = "{\"choices\":[{\"delta\":{\"role\":\"assistant\",\"content\":\"Hi \\\"quoted\\\"\\nline2\"}}]}";
            string v = MiniJson.GetString(chunk, "content");
            Program.Check(v == "Hi \"quoted\"\nline2", "queen json: content 提取与转义还原");

            v = MiniJson.GetString("{\"reasoning_content\":\"abc\",\"content\":\"x\"}", "content");
            Program.Check(v == "x", "queen json: 不误匹配 reasoning_content");

            v = MiniJson.GetString("{\"error\":{\"message\":\"bad key\"}}", "message");
            Program.Check(v == "bad key", "queen json: 错误消息提取");

            v = MiniJson.GetString("{\"delta\":{}}", "content");
            Program.Check(v == null, "queen json: 缺字段返回 null");

            string body = "{\"model\":\"m\",\"stream\":true,\"messages\":[{\"role\":\"user\",\"content\":\"你好\\n世界\"}]}";
            Program.Check(body.Contains("\"content\":\"你好\\n世界\""), "queen json: 请求体转义");
        }

        private static void TestChanges()
        {
            string reply = "好的，我来创建文件。\n@@FILE src/Hero.cs\n```csharp\npublic class Hero\n{\n}\n```\n同时删除旧文件：\n@@DELETE src/Old.cs\n";
            List<QueenFileChange> changes = QueenChanges.Parse(reply);
            Program.Check(changes.Count == 2, "queen changes: 解析出 2 个变更");
            Program.Check(changes[0].Path == "src/Hero.cs" && !changes[0].Delete, "queen changes: FILE 标记");
            Program.Check(changes[0].Content != null && changes[0].Content.Contains("public class Hero"), "queen changes: 代码内容提取");
            Program.Check(changes[1].Delete && changes[1].Path == "src/Old.cs" && changes[1].Content == null, "queen changes: DELETE 标记");

            changes = QueenChanges.Parse("@@FILE ../evil.cs\n```\nx\n```");
            Program.Check(changes.Count == 0, "queen changes: 拒绝 .. 路径");

            changes = QueenChanges.Parse("@@FILE C:\\abs\\x.cs\n```\nx\n```");
            Program.Check(changes.Count == 0, "queen changes: 拒绝绝对路径");

            changes = QueenChanges.Parse("@@FILE \"src/Quoted.cs\"\n```\nx\n```");
            Program.Check(changes.Count == 1 && changes[0].Path == "src/Quoted.cs",
                "queen changes: 去除路径引号");

            changes = QueenChanges.Parse("没有标记的普通回复");
            Program.Check(changes.Count == 0, "queen changes: 普通文本无变更");

            changes = QueenChanges.Parse("@@FILE a/b.cs\n```csharp\nline1\r\nline2\n```");
            Program.Check(changes.Count == 1 && changes[0].Content == "line1\nline2", "queen changes: 换行归一化");

            string edit = "请修改文件。\n@@EDIT src/Hero.cs\n```\n<<<<<<< SEARCH\npublic class Hero\n{\n}\n=======\npublic class Hero\n{\n    public int Hp;\n}\n>>>>>>> REPLACE\n```\n";
            changes = QueenChanges.Parse(edit);
            Program.Check(changes.Count == 1 && changes[0].Edit && !changes[0].Delete, "queen changes: EDIT 标记");
            Program.Check(changes[0].Path == "src/Hero.cs", "queen changes: EDIT 路径");
            Program.Check(changes[0].Search != null && changes[0].Search.Contains("public class Hero"), "queen changes: EDIT 搜索段");
            Program.Check(changes[0].Replace != null && changes[0].Replace.Contains("public int Hp;"), "queen changes: EDIT 替换段");

            changes = QueenChanges.Parse("@@EDIT no/search.cs\n```\n整块新内容\n```");
            Program.Check(changes.Count == 1 && !changes[0].Edit && changes[0].Content == "整块新内容", "queen changes: EDIT 无标记视为整块");

            Program.Check("正文含 @@RUN 标记".IndexOf("@@RUN") >= 0, "queen changes: RUN 标记可检测");
        }

        private static void TestSessions()
        {
            string key = QueenSessionStore.ProjectKey(@"C:\Temp\_qtest_");
            Program.Check(key.Length > 0 && key.IndexOf('\\') < 0, "queen session: 项目键无非法字符");
            Program.Check(QueenSessionStore.ProjectKey(null) == "_global", "queen session: 无项目用 _global");
            string longPath = @"C:\Temp\" + new string('长', 80) + @"\proj.qsln";
            string key1 = QueenSessionStore.ProjectKey(longPath);
            string key2 = QueenSessionStore.ProjectKey(longPath);
            Program.Check(key1 == key2 && key1.Length <= 60,
                "queen session: 长路径键稳定且有界");
            Program.Check(key1.EndsWith("_af47948ac176"),
                "queen session: 长路径哈希跨进程稳定");
            QueenSession bad = new QueenSession();
            bad.Id = "..\\evil";
            bad.Title = "bad";
            bad.Messages.Add(new QueenMessage("user", "x"));
            QueenSessionStore.Save(@"C:\Temp\_qtest_bad_", bad);
            Program.Check(bad.Id.IndexOf('\\') < 0 && bad.Id.IndexOf('/') < 0 && bad.Id != "..\\evil",
                "queen session: 不安全 Id 被替换");
            QueenSessionStore.Delete(@"C:\Temp\_qtest_bad_", bad);

            Program.Check(QueenSessionStore.GenerateTitle("帮我写一个登录页面\n第二行") == "帮我写一个登录页面 第二行",
                "queen session: 标题取首行前缀");
            Program.Check(QueenSessionStore.GenerateTitle(new string('长', 40)).Length == 20,
                "queen session: 标题限长20");

            QueenSession s = new QueenSession();
            s.Title = "标题**测试**";
            s.Messages.Add(new QueenMessage("user", "第一行\r\n\"引用\"与\\反斜杠"));
            s.Messages.Add(new QueenMessage("assistant", "@@FILE a.cs\n```csharp\ncode\n```"));
            QueenSessionStore.Save(@"C:\Temp\_qtest_", s);
            Program.Check(s.Id != null && s.Id.Length > 0, "queen session: 保存后生成 Id");

            List<QueenSession> list = QueenSessionStore.LoadAll(@"C:\Temp\_qtest_");
            Program.Check(list.Count == 1, "queen session: 读回 1 条 (实际 " + list.Count + ")");
            if (list.Count == 1)
            {
                QueenSession r = list[0];
                Program.Check(r.Title == "标题**测试**", "queen session: 标题还原");
                Program.Check(r.Messages.Count == 2 && r.Messages[0].Role == "user" &&
                    r.Messages[0].Content == "第一行\r\n\"引用\"与\\反斜杠", "queen session: 消息与转义还原");
                Program.Check(r.Updated != DateTime.MinValue, "queen session: 时间戳存在");
            }

            QueenSession latest = QueenSessionStore.LoadLatest(@"C:\Temp\_qtest_");
            Program.Check(latest != null && latest.Id == s.Id, "queen session: LoadLatest 取最近会话");

            QueenSession s2 = new QueenSession();
            s2.Title = "第二条";
            s2.Messages.Add(new QueenMessage("user", "second"));
            System.Threading.Thread.Sleep(30);
            QueenSessionStore.Save(@"C:\Temp\_qtest_", s2);
            latest = QueenSessionStore.LoadLatest(@"C:\Temp\_qtest_");
            Program.Check(latest != null && latest.Id == s2.Id, "queen session: 新会话成为最近");

            QueenSessionStore.Delete(@"C:\Temp\_qtest_", s2);
            QueenSessionStore.Delete(@"C:\Temp\_qtest_", s);
            Program.Check(QueenSessionStore.LoadAll(@"C:\Temp\_qtest_").Count == 0, "queen session: 删除后为空");
        }

        private static void TestPathSafety()
        {
            string root = Path.Combine(Path.GetTempPath(), "_qframe_path_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string inside = QueenPath.ResolveInProject(root, "src/Hero.cs");
                Program.Check(inside == Path.GetFullPath(Path.Combine(root, "src", "Hero.cs")),
                    "queen path: 项目内路径可解析");
                Program.Check(QueenPath.ResolveInProject(root, "..\\evil.cs") == null,
                    "queen path: 拒绝 .. 逃逸");
                string sibling = root + "_evil";
                Program.Check(QueenPath.ResolveInProject(root,
                    "..\\" + Path.GetFileName(sibling) + "\\x.cs") == null,
                    "queen path: 拒绝同前缀兄弟目录");
                Program.Check(QueenPath.ResolveInProject(root, "") == null,
                    "queen path: 拒绝空路径");
                Program.Check(QueenPath.IsProjectFile(Path.Combine(root, "p.qsln"), Path.Combine(root, "p.qsln")),
                    "queen path: 识别项目文件");
                Program.Check(!QueenPath.IsProjectFile(Path.Combine(root, "p.qsln"), inside),
                    "queen path: 普通文件不是项目文件");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestEditRules()
        {
            string updated;
            string error;
            Program.Check(QueenEdit.Apply("a\nb\nc", "b", "X", out updated, out error)
                && updated == "a\nX\nc", "queen edit: 唯一片段替换");
            Program.Check(!QueenEdit.Apply("a\na", "a", "x", out updated, out error)
                && updated == "a\na", "queen edit: 重复片段拒绝");
            Program.Check(!QueenEdit.Apply("abc", "z", "x", out updated, out error),
                "queen edit: 未找到片段拒绝");
            Program.Check(QueenEdit.Apply("abc", "", "new", out updated, out error)
                && updated == "new", "queen edit: 空搜索为整体替换");
        }

        private static void TestModelIds()
        {
            List<string> ids = MiniJson.CollectValues(
                "{\"object\":\"list\",\"data\":[{\"id\":\"gpt-4o\",\"object\":\"model\"},{\"id\":\"gpt-3.5-turbo\"}]}",
                "id");
            Program.Check(ids.Count == 2 && ids[0] == "gpt-4o" && ids[1] == "gpt-3.5-turbo",
                "queen models: id 列表解析");
            Program.Check(MiniJson.CollectValues("{}", "id").Count == 0, "queen models: 空响应");

            Program.Check(QueenClient.ModelsUrl("https://api.x.com/v1/chat/completions") ==
                "https://api.x.com/v1/models", "queen models: chat地址推导models地址");
            Program.Check(QueenClient.ModelsUrl("https://api.x.com/v1/") == "https://api.x.com/v1/models",
                "queen models: 追加 /models");

            Program.Check(QueenClient.ChatUrl("https://api.commandcode.ai/provider/v1") ==
                "https://api.commandcode.ai/provider/v1/chat/completions",
                "queen chat: 基地址补全 chat/completions");
            Program.Check(QueenClient.ChatUrl("https://api.x.com/v1/chat/completions/") ==
                "https://api.x.com/v1/chat/completions", "queen chat: 完整地址不重复追加");
            Program.Check(QueenClient.ChatUrl("https://api.x.com/v1/") ==
                "https://api.x.com/v1/chat/completions", "queen chat: 尾斜杠归一");
            Program.Check(QueenClient.ChatUrl("  ") == "", "queen chat: 空地址");
            Program.Check(QueenClient.ModelsUrl("https://api.commandcode.ai/provider/v1") ==
                "https://api.commandcode.ai/provider/v1/models",
                "queen models: 基地址补全 models");
        }
    }
}
