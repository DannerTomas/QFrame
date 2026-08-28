using System;
using System.IO;
using System.Text;

namespace QFrame
{
    internal static class ExceptionLog
    {
        public static string LogPath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QFrame");
                return Path.Combine(dir, "errors.log");
            }
        }

        public static void Write(string source, Exception ex)
        {
            try
            {
                string dir = Path.GetDirectoryName(LogPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "] " + source);
                if (ex != null)
                {
                    sb.AppendLine("Type: " + ex.GetType().FullName);
                    sb.AppendLine("Message: " + ex.Message);
                    if (ex.TargetSite != null) sb.AppendLine("Method: " + ex.TargetSite);
                    sb.AppendLine("Stack:");
                    sb.AppendLine(ex.StackTrace ?? "(null)");
                    Exception inner = ex.InnerException;
                    while (inner != null)
                    {
                        sb.AppendLine("--- Inner: " + inner.GetType().FullName + ": " + inner.Message);
                        sb.AppendLine(inner.StackTrace ?? "(null)");
                        inner = inner.InnerException;
                    }
                }
                else
                {
                    sb.AppendLine("(null exception)");
                }
                sb.AppendLine();
                File.AppendAllText(LogPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        public static string ReadLog()
        {
            try
            {
                if (File.Exists(LogPath))
                    return File.ReadAllText(LogPath, Encoding.UTF8);
            }
            catch
            {
            }
            return "";
        }
    }
}