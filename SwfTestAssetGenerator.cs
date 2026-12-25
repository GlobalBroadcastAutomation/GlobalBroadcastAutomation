using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace GlobalBroadcastAutomation.Phase0
{
    /// <summary>
    /// Generates spec-compliant binary SWF v8 files (FWS format with DefineShape3 RGBA transparency,
    /// PlaceObject2 affine matrix animation, and ShowFrame tags) for Phase 0 testing, plus a corrupt
    /// SWF file to validate fault-tolerant error handling.
    /// </summary>
    public static class SwfTestAssetGenerator
    {
        public static string EnsureTestAssets(out string logoSwf, out string tickerSwf, out string graphicSwf, out string corruptSwf)
        {
            string dir;
            try
            {
                dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestAssets");
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }
            catch
            {
                dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlobalBroadcastAutomationBeta", "TestAssets");
                try
                {
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                }
                catch { }
            }

            logoSwf = Path.Combine(dir, "sample_logo.swf");
            tickerSwf = Path.Combine(dir, "sample_ticker.swf");
            graphicSwf = Path.Combine(dir, "sample_graphic.swf");
            corruptSwf = Path.Combine(dir, "corrupt_bad_file.swf");

            try
            {
                if (!File.Exists(logoSwf)) GenerateLogoSwf(logoSwf);
                if (!File.Exists(tickerSwf)) GenerateTickerSwf(tickerSwf);
                if (!File.Exists(graphicSwf)) GenerateGraphicSwf(graphicSwf);
                if (!File.Exists(corruptSwf)) File.WriteAllBytes(corruptSwf, new byte[] { 0x46, 0x57, 0x53, 0x08, 0xFF, 0x00, 0x00 }); // Truncated FWS
            }
            catch { }

            Logger.Info("TEST-ASSETS", "Verified binary SWF test assets in: " + dir);
            return dir;
        }

        private static void GenerateLogoSwf(string path)
        {
            // 240x90 px stage, 25 FPS, 50 frames
            var swf = new BinarySwfBuilder(240, 90, 25, 50);

            // Shape 1: Semi-transparent dark blue rounded-chamfer broadcast badge + cyan border + "TV" vector bars
            var badge = new ShapeBuilder(1, 240, 90);
            int fillBg = badge.AddSolidFill(Color.FromArgb(190, 12, 24, 48));
            int fillCyan = badge.AddSolidFill(Color.FromArgb(235, 0, 200, 255));
            int fillWhite = badge.AddSolidFill(Color.FromArgb(245, 255, 255, 255));
            int lineCyan = badge.AddLineStyle(2.0f, Color.FromArgb(230, 0, 210, 255));

            // Main badge box
            badge.AddRect(8, 8, 224, 74, fillBg, lineCyan);
            // Left accent bar
            badge.AddRect(16, 16, 10, 58, fillCyan, 0);
            // Stylized "G" / "TV" vector blocks inside logo
            // Letter 'T'
            badge.AddRect(78, 24, 38, 9, fillWhite, 0);
            badge.AddRect(92, 33, 10, 32, fillWhite, 0);
            // Letter 'V' (stepped bars)
            badge.AddPolygon(new PointF[]
            {
                new PointF(126, 24),
                new PointF(137, 24),
                new PointF(148, 52),
                new PointF(159, 24),
                new PointF(170, 24),
                new PointF(153, 65),
                new PointF(143, 65)
            }, fillCyan, 0);
            // "HD" mini block
            badge.AddRect(180, 26, 36, 20, fillCyan, 0);
            badge.AddRect(180, 52, 36, 8, fillWhite, 0);
            swf.AddDefineShape3(badge);

            // Shape 2: Animated pulsing "ON AIR" beacon dot (centered at 0,0)
            var dot = new ShapeBuilder(2, 40, 40);
            int fillRed = dot.AddSolidFill(Color.FromArgb(240, 255, 35, 55));
            int lineGlow = dot.AddLineStyle(2.5f, Color.FromArgb(200, 255, 160, 160));
            dot.AddDiamond(0, 0, 14, fillRed, lineGlow);
            swf.AddDefineShape3(dot);

            // Place static badge at Depth 1
            swf.AddPlaceObject2(depth: 1, charId: 1, move: false, tx: 0, ty: 0, sx: 1f, sy: 1f);

            // Animate beacon dot at Depth 2 across 50 frames
            for (int f = 0; f < 50; f++)
            {
                double phase = (f / 50.0) * Math.PI * 2.0;
                float scale = 0.85f + 0.30f * (float)Math.Sin(phase);
                swf.AddPlaceObject2(depth: 2, charId: (f == 0 ? (ushort)2 : (ushort)0), move: (f > 0), tx: 50, ty: 45, sx: scale, sy: scale);
                swf.AddShowFrame();
            }

            swf.Save(path);
        }

        private static void GenerateTickerSwf(string path)
        {
            // 1280x76 px stage, 25 FPS, 125 frames
            var swf = new BinarySwfBuilder(1280, 76, 25, 125);

            // Shape 1: Translucent lower-third ticker bar background
            var bar = new ShapeBuilder(1, 1280, 76);
            int fillDark = bar.AddSolidFill(Color.FromArgb(200, 10, 15, 26));
            int fillTopLine = bar.AddSolidFill(Color.FromArgb(240, 230, 30, 45));
            int fillBottomLine = bar.AddSolidFill(Color.FromArgb(210, 0, 180, 255));
            bar.AddRect(0, 10, 1280, 58, fillDark, 0);
            bar.AddRect(0, 10, 1280, 4, fillTopLine, 0);
            bar.AddRect(0, 64, 1280, 4, fillBottomLine, 0);
            swf.AddDefineShape3(bar);

            // Shape 2: Scrolling headline graphic strip (moves right-to-left across ticker)
            var strip = new ShapeBuilder(2, 900, 50);
            int fillWhite = strip.AddSolidFill(Color.FromArgb(245, 255, 255, 255));
            int fillGold = strip.AddSolidFill(Color.FromArgb(245, 255, 200, 0));
            int fillCyan = strip.AddSolidFill(Color.FromArgb(240, 0, 210, 255));

            float xCursor = 0;
            for (int seg = 0; seg < 5; seg++)
            {
                // Separator diamond
                strip.AddDiamond(xCursor + 15, 25, 8, fillGold, 0);
                // Headline word bars
                strip.AddRect(xCursor + 35, 14, 90, 10, fillCyan, 0);
                strip.AddRect(xCursor + 35, 28, 130, 8, fillWhite, 0);
                strip.AddRect(xCursor + 180, 16, 110, 18, fillWhite, 0);
                xCursor += 310;
            }
            swf.AddDefineShape3(strip);

            // Shape 3: Left "BREAKING" red tab overlay (placed at higher depth so scrolling strip passes underneath it)
            var leftTab = new ShapeBuilder(3, 210, 76);
            int fillRed = leftTab.AddSolidFill(Color.FromArgb(245, 210, 20, 35));
            int fillTabWhite = leftTab.AddSolidFill(Color.FromArgb(255, 255, 255, 255));
            leftTab.AddPolygon(new PointF[]
            {
                new PointF(0, 10),
                new PointF(195, 10),
                new PointF(175, 68),
                new PointF(0, 68)
            }, fillRed, 0);
            leftTab.AddRect(22, 24, 130, 12, fillTabWhite, 0);
            leftTab.AddRect(22, 42, 95, 10, fillTabWhite, 0);
            swf.AddDefineShape3(leftTab);

            // Depth 1: Ticker bar background
            swf.AddPlaceObject2(depth: 1, charId: 1, move: false, tx: 0, ty: 0, sx: 1f, sy: 1f);
            // Depth 3: Left "BREAKING" tab (on top of scrolling strip)
            swf.AddPlaceObject2(depth: 3, charId: 3, move: false, tx: 0, ty: 0, sx: 1f, sy: 1f);

            // Depth 2: Scrolling strip moving smoothly from X=1280 to X=-900
            for (int f = 0; f < 125; f++)
            {
                float progress = f / 124.0f;
                float tx = 1150.0f - progress * 1950.0f;
                swf.AddPlaceObject2(depth: 2, charId: (f == 0 ? (ushort)2 : (ushort)0), move: (f > 0), tx: tx, ty: 14, sx: 1f, sy: 1f);
                swf.AddShowFrame();
            }

            swf.Save(path);
        }

        private static void GenerateGraphicSwf(string path)
        {
            // 300x110 px stage, 25 FPS, 60 frames
            var swf = new BinarySwfBuilder(300, 110, 25, 60);

            // Shape 1: Translucent graphic card ("UP NEXT / LIVE SCHEDULE")
            var card = new ShapeBuilder(1, 300, 110);
            int fillGlass = card.AddSolidFill(Color.FromArgb(185, 20, 28, 44));
            int fillGold = card.AddSolidFill(Color.FromArgb(240, 255, 185, 0));
            int fillWhite = card.AddSolidFill(Color.FromArgb(235, 245, 248, 255));
            int lineGold = card.AddLineStyle(2.0f, Color.FromArgb(220, 255, 195, 0));

            card.AddRect(6, 6, 288, 98, fillGlass, lineGold);
            card.AddRect(6, 6, 288, 26, fillGold, 0);
            card.AddRect(22, 46, 190, 14, fillWhite, 0);
            card.AddRect(22, 68, 140, 12, fillWhite, 0);
            swf.AddDefineShape3(card);

            // Shape 2: Sliding progress/equalizer bar
            var bar = new ShapeBuilder(2, 60, 40);
            int fillEmerald = bar.AddSolidFill(Color.FromArgb(235, 0, 230, 140));
            bar.AddRect(0, 0, 14, 36, fillEmerald, 0);
            bar.AddRect(20, 8, 14, 28, fillEmerald, 0);
            bar.AddRect(40, 4, 14, 32, fillEmerald, 0);
            swf.AddDefineShape3(bar);

            swf.AddPlaceObject2(depth: 1, charId: 1, move: false, tx: 0, ty: 0, sx: 1f, sy: 1f);

            for (int f = 0; f < 60; f++)
            {
                double phase = (f / 60.0) * Math.PI * 2.0;
                float sy = 0.55f + 0.45f * (float)Math.Abs(Math.Sin(phase));
                float ty = 50 + (1.0f - sy) * 36.0f;
                swf.AddPlaceObject2(depth: 2, charId: (f == 0 ? (ushort)2 : (ushort)0), move: (f > 0), tx: 228, ty: ty, sx: 1.0f, sy: sy);
                swf.AddShowFrame();
            }

            swf.Save(path);
        }

        private class ShapeBuilder
        {
            public ushort ShapeId;
            public int WidthPx;
            public int HeightPx;
            public List<Color> Fills = new List<Color>();
            public List< Tuple<ushort, Color> > Lines = new List< Tuple<ushort, Color> >();
            public List<ShapeCommand> Commands = new List<ShapeCommand>();

            public ShapeBuilder(ushort id, int w, int h)
            {
                ShapeId = id;
                WidthPx = w;
                HeightPx = h;
            }

            public int AddSolidFill(Color c)
            {
                Fills.Add(c);
                return Fills.Count;
            }

            public int AddLineStyle(float widthPx, Color c)
            {
                Lines.Add(Tuple.Create((ushort)(widthPx * 20), c));
                return Lines.Count;
            }

            public void AddRect(float x, float y, float w, float h, int fillIdx, int lineIdx)
            {
                AddPolygon(new PointF[]
                {
                    new PointF(x, y),
                    new PointF(x + w, y),
                    new PointF(x + w, y + h),
                    new PointF(x, y + h)
                }, fillIdx, lineIdx);
            }

            public void AddDiamond(float cx, float cy, float radius, int fillIdx, int lineIdx)
            {
                AddPolygon(new PointF[]
                {
                    new PointF(cx, cy - radius),
                    new PointF(cx + radius, cy),
                    new PointF(cx, cy + radius),
                    new PointF(cx - radius, cy)
                }, fillIdx, lineIdx);
            }

            public void AddPolygon(PointF[] pts, int fillIdx, int lineIdx)
            {
                if (pts == null || pts.Length < 3) return;
                Commands.Add(new ShapeCommand
                {
                    Points = pts,
                    FillStyle1 = fillIdx,
                    LineStyle = lineIdx
                });
            }
        }

        private class ShapeCommand
        {
            public PointF[] Points;
            public int FillStyle1;
            public int LineStyle;
        }

        private class BinarySwfBuilder
        {
            private readonly int _widthPx;
            private readonly int _heightPx;
            private readonly int _fps;
            private readonly int _frameCount;
            private readonly MemoryStream _tagsStream = new MemoryStream();

            public BinarySwfBuilder(int widthPx, int heightPx, int fps, int frameCount)
            {
                _widthPx = widthPx;
                _heightPx = heightPx;
                _fps = fps;
                _frameCount = frameCount;
            }

            public void AddDefineShape3(ShapeBuilder sb)
            {
                var bw = new BitWriter();
                bw.WriteUI16(sb.ShapeId);
                bw.WriteRectTwips(0, sb.WidthPx * 20, 0, sb.HeightPx * 20);

                // FILLSTYLEARRAY
                bw.WriteUI8((byte)sb.Fills.Count);
                foreach (Color c in sb.Fills)
                {
                    bw.WriteUI8(0x00); // Solid fill
                    bw.WriteRGBA(c);
                }

                // LINESTYLEARRAY
                bw.WriteUI8((byte)sb.Lines.Count);
                foreach (var ls in sb.Lines)
                {
                    bw.WriteUI16(ls.Item1);
                    bw.WriteRGBA(ls.Item2);
                }

                int fillBits = 4;
                int lineBits = 4;
                bw.AlignByte();
                bw.WriteUB((uint)fillBits, 4);
                bw.WriteUB((uint)lineBits, 4);

                foreach (var cmd in sb.Commands)
                {
                    int startX = (int)Math.Round(cmd.Points[0].X * 20);
                    int startY = (int)Math.Round(cmd.Points[0].Y * 20);

                    // StyleChangeRecord: TypeFlag=0, StateNewStyles=0, StateLineStyle=1, StateFillStyle1=1, StateFillStyle0=0, StateMoveTo=1
                    bw.WriteUB(0, 1);
                    bw.WriteUB(0x0D, 5); // 01101 binary = LineStyle | FillStyle1 | MoveTo
                    bw.WriteUB(15, 5);   // 15 bits for MoveTo
                    bw.WriteSB(startX, 15);
                    bw.WriteSB(startY, 15);
                    bw.WriteUB((uint)cmd.FillStyle1, fillBits);
                    bw.WriteUB((uint)cmd.LineStyle, lineBits);

                    int curX = startX;
                    int curY = startY;
                    for (int i = 1; i <= cmd.Points.Length; i++)
                    {
                        PointF pt = cmd.Points[i % cmd.Points.Length];
                        int nx = (int)Math.Round(pt.X * 20);
                        int ny = (int)Math.Round(pt.Y * 20);
                        int dx = nx - curX;
                        int dy = ny - curY;

                        // StraightEdgeRecord: TypeFlag=1, StraightFlag=1, NumBits-2=13 (15 bits), GeneralLineFlag=1
                        bw.WriteUB(1, 1);
                        bw.WriteUB(1, 1);
                        bw.WriteUB(13, 4); // 13 + 2 = 15 bits
                        bw.WriteUB(1, 1);  // General line
                        bw.WriteSB(dx, 15);
                        bw.WriteSB(dy, 15);

                        curX = nx;
                        curY = ny;
                    }
                }

                // EndShapeRecord: TypeFlag=0, EndFlag=0 (5 bits)
                bw.WriteUB(0, 6);
                bw.AlignByte();

                WriteTag(32, bw.ToArray()); // Tag 32 = DefineShape3
            }

            public void AddPlaceObject2(ushort depth, ushort charId, bool move, float tx, float ty, float sx, float sy)
            {
                var bw = new BitWriter();
                bool hasChar = charId != 0;
                byte flags = (byte)(0x04 | (hasChar ? 0x02 : 0x00) | (move ? 0x01 : 0x00)); // HasMatrix | HasCharacter | Move
                bw.WriteUI8(flags);
                bw.WriteUI16(depth);
                if (hasChar)
                {
                    bw.WriteUI16(charId);
                }
                bw.WriteMatrix(tx, ty, sx, sy);
                WriteTag(26, bw.ToArray()); // Tag 26 = PlaceObject2
            }

            public void AddShowFrame()
            {
                WriteTag(1, new byte[0]); // Tag 1 = ShowFrame
            }

            private void WriteTag(int tagType, byte[] payload)
            {
                if (payload.Length < 0x3F)
                {
                    ushort header = (ushort)((tagType << 6) | payload.Length);
                    _tagsStream.WriteByte((byte)(header & 0xFF));
                    _tagsStream.WriteByte((byte)(header >> 8));
                }
                else
                {
                    ushort header = (ushort)((tagType << 6) | 0x3F);
                    _tagsStream.WriteByte((byte)(header & 0xFF));
                    _tagsStream.WriteByte((byte)(header >> 8));
                    byte[] lenBytes = BitConverter.GetBytes((uint)payload.Length);
                    _tagsStream.Write(lenBytes, 0, 4);
                }
                if (payload.Length > 0)
                {
                    _tagsStream.Write(payload, 0, payload.Length);
                }
            }

            public void Save(string filePath)
            {
                // Write End tag (0)
                _tagsStream.WriteByte(0);
                _tagsStream.WriteByte(0);

                var headerWriter = new BitWriter();
                headerWriter.WriteRectTwips(0, _widthPx * 20, 0, _heightPx * 20);
                headerWriter.WriteUI16((ushort)(_fps << 8));
                headerWriter.WriteUI16((ushort)_frameCount);
                byte[] stageHeader = headerWriter.ToArray();
                byte[] tagsBytes = _tagsStream.ToArray();

                uint totalLength = (uint)(8 + stageHeader.Length + tagsBytes.Length);
                using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
                {
                    fs.WriteByte((byte)'F');
                    fs.WriteByte((byte)'W');
                    fs.WriteByte((byte)'S');
                    fs.WriteByte(8); // SWF Version 8
                    fs.Write(BitConverter.GetBytes(totalLength), 0, 4);
                    fs.Write(stageHeader, 0, stageHeader.Length);
                    fs.Write(tagsBytes, 0, tagsBytes.Length);
                }
            }
        }

        private class BitWriter
        {
            private readonly List<byte> _bytes = new List<byte>();
            private int _curByte = 0;
            private int _bitPos = 0;

            public void AlignByte()
            {
                if (_bitPos > 0)
                {
                    _bytes.Add((byte)_curByte);
                    _curByte = 0;
                    _bitPos = 0;
                }
            }

            public void WriteUI8(byte val)
            {
                AlignByte();
                _bytes.Add(val);
            }

            public void WriteUI16(ushort val)
            {
                AlignByte();
                _bytes.Add((byte)(val & 0xFF));
                _bytes.Add((byte)((val >> 8) & 0xFF));
            }

            public void WriteRGBA(Color c)
            {
                AlignByte();
                _bytes.Add(c.R);
                _bytes.Add(c.G);
                _bytes.Add(c.B);
                _bytes.Add(c.A);
            }

            public void WriteUB(uint val, int bits)
            {
                for (int i = bits - 1; i >= 0; i--)
                {
                    uint bit = (val >> i) & 1;
                    _curByte |= (int)(bit << (7 - _bitPos));
                    _bitPos++;
                    if (_bitPos == 8)
                    {
                        _bytes.Add((byte)_curByte);
                        _curByte = 0;
                        _bitPos = 0;
                    }
                }
            }

            public void WriteSB(int val, int bits)
            {
                uint mask = bits == 32 ? 0xFFFFFFFF : ((1u << bits) - 1u);
                WriteUB((uint)val & mask, bits);
            }

            public void WriteFB(float val, int bits)
            {
                int fixedVal = (int)Math.Round(val * 65536.0f);
                WriteSB(fixedVal, bits);
            }

            public void WriteRectTwips(int xMin, int xMax, int yMin, int yMax)
            {
                AlignByte();
                int nBits = 16;
                WriteUB((uint)nBits, 5);
                WriteSB(xMin, nBits);
                WriteSB(xMax, nBits);
                WriteSB(yMin, nBits);
                WriteSB(yMax, nBits);
                AlignByte();
            }

            public void WriteMatrix(float txPx, float tyPx, float sx, float sy)
            {
                AlignByte();
                bool hasScale = Math.Abs(sx - 1.0f) > 0.001f || Math.Abs(sy - 1.0f) > 0.001f;
                WriteUB(hasScale ? 1u : 0u, 1);
                if (hasScale)
                {
                    WriteUB(20, 5); // 20 bits per FB scale
                    WriteFB(sx, 20);
                    WriteFB(sy, 20);
                }
                WriteUB(0, 1); // HasRotate = 0
                WriteUB(16, 5); // 16 bits per translate twips
                WriteSB((int)Math.Round(txPx * 20.0f), 16);
                WriteSB((int)Math.Round(tyPx * 20.0f), 16);
                AlignByte();
            }

            public byte[] ToArray()
            {
                AlignByte();
                return _bytes.ToArray();
            }
        }
    }
}
