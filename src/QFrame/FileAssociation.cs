using System;
using System.Windows.Forms;
using Microsoft.Win32;
using QFrame.UI;

namespace QFrame
{
    internal static class FileAssociation
    {
        private const string Extension = ".qsln";
        private const string ProgId = "QFrame.Solution";
        private const string FriendlyName = "QFrame 解决方案";

        public static string GetOpenCommand()
        {
            return "\"" + Application.ExecutablePath + "\" \"%1\"";
        }

        public static void Register()
        {
            try
            {
                RegisterAt(Registry.CurrentUser);
                return;
            }
            catch
            {
            }
            try
            {
                RegisterAt(Registry.LocalMachine);
            }
            catch
            {
            }
        }

        private static void RegisterAt(RegistryKey baseKey)
        {
            using (RegistryKey classes = baseKey.OpenSubKey("Software\\Classes", true))
            {
                if (classes == null) return;
                using (RegistryKey ext = classes.CreateSubKey(Extension))
                    ext.SetValue("", ProgId);
                using (RegistryKey prog = classes.CreateSubKey(ProgId))
                {
                    prog.SetValue("", FriendlyName);
                    prog.SetValue("FriendlyTypeName", FriendlyName);
                    using (RegistryKey icon = prog.CreateSubKey("DefaultIcon"))
                        icon.SetValue("", "\"" + Application.ExecutablePath + "\",0");
                    using (RegistryKey open = prog.CreateSubKey("shell\\open\\command"))
                        open.SetValue("", GetOpenCommand());
                }
            }
            try
            {
                NativeMethods.SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
            }
            catch
            {
            }
        }
    }
}
