using System;
using System.Drawing;
using System.Windows.Forms;
using QFrame.Editor;
using QFrame.UI;

namespace QFrame.Tests
{
    internal static class RenderDiag
    {
        public static void Run()
        {
            ThemeManager.Mode = ThemeMode.Light;
            Font font = new Font("Consolas", 12f);
            using (Bitmap bmp = new Bitmap(400, 120))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                }
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    int defaultCharW = DrawPerToken(g, font, StringFormat.GenericDefault, 0);
                    int typoCharW = DrawPerToken(g, font, StringFormat.GenericTypographic, 60);
                    int defaultGap = Analyze(bmp, 0, 55, "render: default format", defaultCharW);
                    int typoGap = Analyze(bmp, 60, 115, "render: typographic format", typoCharW);
                    Program.Check(defaultGap > 25, "render: default format shows wide gap (" + defaultGap + "px)");
                    Program.Check(typoGap >= (int)(0.5 * typoCharW) && typoGap <= (int)(1.5 * typoCharW),
                        "render: typographic gap is one space (" + typoGap + "px)");
                    Program.Check(defaultGap > typoGap * 2,
                        "render: default gap much wider than typographic (" + defaultGap + " vs " + typoGap + ")");
                }
            }
        }

        private static int DrawPerToken(Graphics g, Font font, StringFormat fmt, int y)
        {
            string[] spans = { "using", " ", "System", ";" };
            int[] cols = { 0, 5, 6, 12 };
            int charW = (int)Math.Round(g.MeasureString("M", font, 0, fmt).Width);
            for (int i = 0; i < spans.Length; i++)
            {
                int x = cols[i] * charW;
                g.DrawString(spans[i], font, Brushes.Black, (float)x, (float)y, fmt);
            }
            return charW;
        }

        private static int Analyze(Bitmap bmp, int yTop, int yBot, string label, int charW)
        {
            int[] cols = { 0, 5, 6, 12 };
            int usingRight = -1;
            int sysLeft = -1;
            for (int x = 0; x < bmp.Width; x++)
            {
                bool ink = false;
                for (int y = yTop; y <= yBot; y++)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (c.R < 128 || c.G < 128 || c.B < 128) { ink = true; break; }
                }
                if (!ink) continue;
                int spanIdx = -1;
                for (int s = 0; s < 4; s++)
                {
                    int sl = cols[s] * charW;
                    int se = (s == 3 ? 13 : (s == 2 ? 12 : (s == 1 ? 6 : 5))) * charW;
                    if (x >= sl && x < se) { spanIdx = s; break; }
                }
                if (spanIdx == 0) usingRight = x;
                else if (spanIdx == 2 && sysLeft < 0) sysLeft = x;
            }
            int gap = (usingRight >= 0 && sysLeft >= 0) ? sysLeft - usingRight - 1 : -1;
            Console.WriteLine(label + " gap=" + gap + "px");
            return gap;
        }
    }
}