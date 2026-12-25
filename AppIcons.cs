using System.Drawing;
using System.Drawing.Drawing2D;

namespace GlobalBroadcastAutomation.Phase0
{
    internal static class AppIcons
    {
        public static readonly Image Play = Draw("play");
        public static readonly Image Pause = Draw("pause");
        public static readonly Image Prev = Draw("previous");
        public static readonly Image Next = Draw("next");
        public static readonly Image Folder = Draw("folder");
        public static readonly Image Refresh = Draw("refresh");
        public static readonly Image Bolt = Draw("bolt");

        private static Image Draw(string symbol)
        {
            Bitmap icon = new Bitmap(22, 22);
            using (Graphics g = Graphics.FromImage(icon))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                switch (symbol)
                {
                    case "folder":
                        g.FillRectangle(Brushes.Goldenrod, 2, 4, 8, 5);
                        g.FillRectangle(Brushes.Gold, 2, 7, 18, 12);
                        break;
                    case "refresh":
                        using (Pen pen = new Pen(Color.LimeGreen, 3))
                            g.DrawArc(pen, 4, 4, 14, 14, -45, 290);
                        g.FillPolygon(Brushes.LimeGreen, new[] {new Point(10, 1), new Point(10, 8), new Point(3, 5)});
                        break;
                    case "bolt":
                        g.FillPolygon(Brushes.Gold, new[] {new Point(14, 1), new Point(4, 13), new Point(10, 13), new Point(8, 21), new Point(18, 9), new Point(12, 9)});
                        break;
                    case "pause":
                        g.FillRectangle(Brushes.MidnightBlue, 5, 4, 4, 14);
                        g.FillRectangle(Brushes.MidnightBlue, 13, 4, 4, 14);
                        break;
                    default:
                        if (symbol == "previous") { g.TranslateTransform(22, 0); g.ScaleTransform(-1, 1); }
                        Brush color = symbol == "play" ? Brushes.MidnightBlue : Brushes.MediumPurple;
                        g.FillPolygon(color, new[] {new Point(4, 3), new Point(17, 11), new Point(4, 19)});
                        if (symbol != "play") g.FillRectangle(color, 17, 4, 2, 14);
                        break;
                }
            }
            return icon;
        }
    }
}
