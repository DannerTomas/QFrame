using System;
using System.Windows.Forms;
using QFrame;
using QFrame.Tests;

namespace QFrame.Tests
{
    internal static class FileAssociationTests
    {
        public static void Run()
        {
            Program.Check(FileAssociation.GetOpenCommand().StartsWith("\""), "文件关联: 打开命令以引号开头");
            Program.Check(FileAssociation.GetOpenCommand().EndsWith("\" \"%1\""), "文件关联: 打开命令以 \"%1\" 结尾");
            Program.Check(FileAssociation.GetOpenCommand().Contains(Application.ExecutablePath), "文件关联: 打开命令包含可执行文件路径");
        }
    }
}
