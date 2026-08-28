using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace QFrame.UI
{
    public sealed class AppSettings
    {
        public ThemeMode Theme = ThemeMode.FollowSystem;
        public string FontName = "Consolas";
        public float FontSize = 12f;
        public int TabSize = 4;
        public bool ShowLineNumbers = true;
        public bool AutoIndent = true;
        public bool AutoComplete = true;
        public bool BuildOnRun = true;
        public bool ConfirmExit = true;
        public int DpiMode = 0;
        public List<string> RecentProjects = new List<string>();
        public string QueenApiUrl = "https://api.openai.com/v1/chat/completions";
        public string QueenApiKey = "";
        public string QueenModel = "gpt-4o-mini";
        public bool QueenIncludeProject = true;
        public bool QueenIncludeCurrentFile = true;

        // Persisted view state (window layout). These fields hold the ACTIVE
        // layout (the one being shown / edited). On save they are written under
        // a per-screen-resolution key so each resolution keeps its own layout;
        // on load the matching-resolution block overrides the defaults.
        public int WinX = int.MinValue;
        public int WinY = int.MinValue;
        public int WinW = 0;
        public int WinH = 0;
        public bool WinMaximized = false;
        public int SplitExplorer = -1; // legacy absolute pixels, kept for downgrade compat
        public int SplitRoot = -1;
        public int SplitMain = -1;
        // Splitter position as a fraction of the container extent (0.05..0.95).
        // Ratios survive window-size/maximized changes; the legacy pixel values
        // above are only written for downgrade compatibility.
        public double SplitExplorerR = -1;
        public double SplitRootR = -1;
        public double SplitMainR = -1;
        // The screen resolution (e.g. "1920x1080") under which the layout block
        // was last saved. Used on startup to pick the matching layout block.
        public string SavedResolution = "";
        public bool ViewExplorer = true;
        public bool ViewQueen = true;
        public bool ViewOutput = true;
        public bool ViewErrors = true;
        public bool ViewLocals = true;
        public bool ViewStack = true;
        public string BottomTab = "";

        public string SettingsPath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QFrame");
                return Path.Combine(dir, "settings.ini");
            }
        }

        // ---- resolution helpers -------------------------------------------

        private static string PrimaryResKey()
        {
            try
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                if (wa.Width > 0 && wa.Height > 0) return wa.Width + "x" + wa.Height;
            }
            catch { }
            return "0x0";
        }

        private static string ResKeyForRect(int x, int y, int w, int h)
        {
            try
            {
                if (w > 0 && h > 0 && x != int.MinValue)
                {
                    Screen s = Screen.FromPoint(new Point(x + w / 2, y + h / 2));
                    if (s != null)
                    {
                        Rectangle wa = s.WorkingArea;
                        if (wa.Width > 0 && wa.Height > 0) return wa.Width + "x" + wa.Height;
                    }
                }
            }
            catch { }
            return PrimaryResKey();
        }

        private string ResolveResolution(ICollection<string> available)
        {
            string r = ResKeyForRect(WinX, WinY, WinW, WinH);
            if (available.Contains(r)) return r;
            string p = PrimaryResKey();
            if (p != r && available.Contains(p)) return p;
            return null;
        }

        // ---- persistence ---------------------------------------------------

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(SettingsPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Theme=" + Theme.ToString());
                sb.AppendLine("FontName=" + FontName);
                sb.AppendLine("FontSize=" + FontSize.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TabSize=" + TabSize);
                sb.AppendLine("ShowLineNumbers=" + (ShowLineNumbers ? "1" : "0"));
                sb.AppendLine("AutoIndent=" + (AutoIndent ? "1" : "0"));
                sb.AppendLine("AutoComplete=" + (AutoComplete ? "1" : "0"));
                sb.AppendLine("BuildOnRun=" + (BuildOnRun ? "1" : "0"));
                sb.AppendLine("ConfirmExit=" + (ConfirmExit ? "1" : "0"));
                sb.AppendLine("DpiMode=" + DpiMode);
                sb.AppendLine("QueenApiUrl=" + (QueenApiUrl == null ? "" : QueenApiUrl));
                sb.AppendLine("QueenApiKey=" + (QueenApiKey == null ? "" : QueenApiKey));
                sb.AppendLine("QueenModel=" + (QueenModel == null ? "" : QueenModel));
                sb.AppendLine("QueenIncludeProject=" + (QueenIncludeProject ? "1" : "0"));
                sb.AppendLine("QueenIncludeCurrentFile=" + (QueenIncludeCurrentFile ? "1" : "0"));
                // View state is stored per screen resolution so each resolution
                // keeps its own window layout. The resolution is derived from the
                // screen that currently holds the window.
                string res = ResKeyForRect(WinX, WinY, WinW, WinH);
                SavedResolution = res;
                sb.AppendLine("SavedResolution=" + res);
                AppendViewState(sb, "@" + res);
                foreach (string rp in RecentProjects)
                {
                    sb.AppendLine("Recent=" + rp);
                }
                File.WriteAllText(SettingsPath, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
            }
        }

        private void AppendViewState(StringBuilder sb, string suffix)
        {
            sb.AppendLine("WinX" + suffix + "=" + WinX);
            sb.AppendLine("WinY" + suffix + "=" + WinY);
            sb.AppendLine("WinW" + suffix + "=" + WinW);
            sb.AppendLine("WinH" + suffix + "=" + WinH);
            sb.AppendLine("WinMaximized" + suffix + "=" + (WinMaximized ? "1" : "0"));
            sb.AppendLine("SplitExplorer" + suffix + "=" + SplitExplorer);
            sb.AppendLine("SplitRoot" + suffix + "=" + SplitRoot);
            sb.AppendLine("SplitMain" + suffix + "=" + SplitMain);
            sb.AppendLine("SplitExplorerR" + suffix + "=" + SplitExplorerR.ToString("0.####", CultureInfo.InvariantCulture));
            sb.AppendLine("SplitRootR" + suffix + "=" + SplitRootR.ToString("0.####", CultureInfo.InvariantCulture));
            sb.AppendLine("SplitMainR" + suffix + "=" + SplitMainR.ToString("0.####", CultureInfo.InvariantCulture));
            sb.AppendLine("ViewExplorer" + suffix + "=" + (ViewExplorer ? "1" : "0"));
            sb.AppendLine("ViewQueen" + suffix + "=" + (ViewQueen ? "1" : "0"));
            sb.AppendLine("ViewOutput" + suffix + "=" + (ViewOutput ? "1" : "0"));
            sb.AppendLine("ViewErrors" + suffix + "=" + (ViewErrors ? "1" : "0"));
            sb.AppendLine("ViewLocals" + suffix + "=" + (ViewLocals ? "1" : "0"));
            sb.AppendLine("ViewStack" + suffix + "=" + (ViewStack ? "1" : "0"));
            sb.AppendLine("BottomTab" + suffix + "=" + (BottomTab == null ? "" : BottomTab));
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            // Per-resolution view-state blocks: resolution string -> (key, value) list.
            Dictionary<string, List<KeyValuePair<string, string>>> resBlocks =
                new Dictionary<string, List<KeyValuePair<string, string>>>();
            try
            {
                if (File.Exists(s.SettingsPath))
                {
                    foreach (string raw in File.ReadAllLines(s.SettingsPath, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim();
                        string val = line.Substring(eq + 1).Trim();
                        int at = key.IndexOf('@');
                        if (at > 0)
                        {
                            string baseKey = key.Substring(0, at);
                            string resKey = key.Substring(at + 1);
                            if (!resBlocks.ContainsKey(resKey))
                                resBlocks[resKey] = new List<KeyValuePair<string, string>>();
                            resBlocks[resKey].Add(new KeyValuePair<string, string>(baseKey, val));
                        }
                        else
                        {
                            s.SetViewValue(key, val);
                        }
                    }
                    // Apply the layout block saved for the last-used resolution.
                    // Fall back to the current screen's resolution if that block
                    // is missing (e.g. first run on a new resolution).
                    string res = s.SavedResolution;
                    if (string.IsNullOrEmpty(res) || !resBlocks.ContainsKey(res))
                        res = s.ResolveResolution(resBlocks.Keys);
                    List<KeyValuePair<string, string>> list;
                    if (!string.IsNullOrEmpty(res) && resBlocks.TryGetValue(res, out list))
                    {
                        foreach (var kv in list) s.SetViewValue(kv.Key, kv.Value);
                    }
                }
            }
            catch
            {
            }
            return s;
        }

        private void SetViewValue(string key, string val)
        {
            switch (key)
            {
                case "Theme":
                    try { Theme = (ThemeMode)Enum.Parse(typeof(ThemeMode), val, true); }
                    catch { }
                    break;
                case "FontName":
                    if (val.Length > 0) FontName = val;
                    break;
                case "FontSize":
                    float fs;
                    if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out fs) && fs >= 6f && fs <= 40f) FontSize = fs;
                    break;
                case "TabSize":
                    int ts;
                    if (int.TryParse(val, out ts) && ts >= 1 && ts <= 16) TabSize = ts;
                    break;
                case "ShowLineNumbers": ShowLineNumbers = val == "1"; break;
                case "AutoIndent": AutoIndent = val == "1"; break;
                case "AutoComplete": AutoComplete = val == "1"; break;
                case "BuildOnRun": BuildOnRun = val == "1"; break;
                case "ConfirmExit": ConfirmExit = val == "1"; break;
                case "DpiMode":
                    int dm;
                    if (int.TryParse(val, out dm) && dm >= 0 && dm <= 2) DpiMode = dm;
                    break;
                case "QueenApiUrl": QueenApiUrl = val; break;
                case "QueenApiKey": QueenApiKey = val; break;
                case "QueenModel": QueenModel = val; break;
                case "QueenIncludeProject": QueenIncludeProject = val == "1"; break;
                case "QueenIncludeCurrentFile": QueenIncludeCurrentFile = val == "1"; break;
                case "WinX":
                    int wx; if (int.TryParse(val, out wx)) WinX = wx; break;
                case "WinY":
                    int wy; if (int.TryParse(val, out wy)) WinY = wy; break;
                case "WinW":
                    int ww; if (int.TryParse(val, out ww) && ww >= 200 && ww <= 10000) WinW = ww; break;
                case "WinH":
                    int wh; if (int.TryParse(val, out wh) && wh >= 150 && wh <= 10000) WinH = wh; break;
                case "WinMaximized": WinMaximized = val == "1"; break;
                case "SavedResolution": SavedResolution = val; break;
                case "SplitExplorer":
                    int se; if (int.TryParse(val, out se) && se >= 0) SplitExplorer = se; break;
                case "SplitRoot":
                    int sr; if (int.TryParse(val, out sr) && sr >= 0) SplitRoot = sr; break;
                case "SplitMain":
                    int sm; if (int.TryParse(val, out sm) && sm >= 0) SplitMain = sm; break;
                case "SplitExplorerR":
                    double ser; if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out ser) && ser > 0 && ser < 1) SplitExplorerR = ser; break;
                case "SplitRootR":
                    double srr; if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out srr) && srr > 0 && srr < 1) SplitRootR = srr; break;
                case "SplitMainR":
                    double smr; if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out smr) && smr > 0 && smr < 1) SplitMainR = smr; break;
                case "ViewExplorer": ViewExplorer = val == "1"; break;
                case "ViewQueen": ViewQueen = val == "1"; break;
                case "ViewOutput": ViewOutput = val == "1"; break;
                case "ViewErrors": ViewErrors = val == "1"; break;
                case "ViewLocals": ViewLocals = val == "1"; break;
                case "ViewStack": ViewStack = val == "1"; break;
                case "BottomTab": BottomTab = val; break;
                case "Recent":
                    if (File.Exists(val) && !RecentProjects.Contains(val)) RecentProjects.Add(val);
                    break;
            }
        }

        public void AddRecentProject(string path)
        {
            RecentProjects.Remove(path);
            RecentProjects.Insert(0, path);
            if (RecentProjects.Count > 10) RecentProjects.RemoveAt(10);
        }
    }
}
