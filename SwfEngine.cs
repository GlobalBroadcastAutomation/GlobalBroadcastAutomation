using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GlobalBroadcastAutomation.Phase0
{
    public enum OverlayPositionPreset
    {
        TopLeft,
        TopCenter,
        TopRight,
        CenterLeft,
        Center,
        CenterRight,
        BottomLeft,
        BottomCenter,
        BottomRight,
        Custom
    }

    public class SwfRuntimeReport
    {
        public bool IsFlashActiveXRegistered { get; set; }
        public string ActiveXOcxPath { get; set; }
        public string ActiveXVersion { get; set; }
        public bool HasKillswitchRisk { get; set; }
        public string ActiveEngineName { get; set; }
        public string RedistributionNotes { get; set; }
    }

    public static class SwfRuntimeVerifier
    {
        public static SwfRuntimeReport InspectSystem()
        {
            var report = new SwfRuntimeReport
            {
                IsFlashActiveXRegistered = false,
                ActiveXOcxPath = "Not Found",
                ActiveXVersion = "N/A",
                HasKillswitchRisk = false,
                ActiveEngineName = "Managed Native SWF Vector/Timeline Engine (Fallback Active)",
                RedistributionNotes =
                    "Adobe Flash Player ActiveX (Flash.ocx) public redistribution ended Dec 2020. " +
                    "Windows 10 (KB4577586+) and Windows 11 removed inbox Flash.ocx. " +
                    "On Windows 7 broadcast PCs with pre-installed Flash.ocx (<= v32.0.0.371 or CleanFlash), " +
                    "COM ActiveX can be used directly; otherwise Managed Native SWF Engine renders timeline/vector/bitmap SWFs license-free."
            };

            try
            {
                string[] regPaths = new[]
                {
                    @"SOFTWARE\Classes\CLSID\{D27CDB6E-AE6D-11cf-96B8-444553540000}\InprocServer32",
                    @"SOFTWARE\WOW6432Node\Classes\CLSID\{D27CDB6E-AE6D-11cf-96B8-444553540000}\InprocServer32"
                };

                foreach (string path in regPaths)
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(path))
                    {
                        if (key != null)
                        {
                            object val = key.GetValue(null);
                            if (val != null)
                            {
                                string ocxPath = val.ToString().Trim('"');
                                if (File.Exists(ocxPath))
                                {
                                    report.IsFlashActiveXRegistered = true;
                                    report.ActiveXOcxPath = ocxPath;
                                    var fvi = System.Diagnostics.FileVersionInfo.GetVersionInfo(ocxPath);
                                    report.ActiveXVersion = fvi.FileVersion ?? "Unknown";
                                    if (fvi.FileMajorPart == 32 && fvi.FileBuildPart >= 387)
                                    {
                                        report.HasKillswitchRisk = true;
                                    }
                                    break;
                                }
                            }
                        }
                    }
                }

                // Also check local application directory for Reg-Free COM Flash.ocx
                string localOcx = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Flash.ocx");
                if (!report.IsFlashActiveXRegistered && File.Exists(localOcx))
                {
                    report.ActiveXOcxPath = localOcx + " (Local App Folder)";
                    var fvi = System.Diagnostics.FileVersionInfo.GetVersionInfo(localOcx);
                    report.ActiveXVersion = fvi.FileVersion ?? "Unknown";
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("SWF-RUNTIME", "Error probing Flash ActiveX registry: " + ex.Message);
            }

            Logger.Info("SWF-RUNTIME", string.Format(
                "Flash.ocx Registered: {0} | Path: {1} | Version: {2} | Killswitch Risk: {3}",
                report.IsFlashActiveXRegistered, report.ActiveXOcxPath, report.ActiveXVersion, report.HasKillswitchRisk));
            Logger.Info("SWF-RUNTIME", "Active Renderer: " + report.ActiveEngineName);

            return report;
        }
    }

    public class SwfBitReader
    {
        private readonly byte[] _data;
        private int _bytePos;
        private int _bitPos; // 0..7 within current byte (MSB first)

        public SwfBitReader(byte[] data, int startOffset = 0)
        {
            _data = data;
            _bytePos = startOffset;
            _bitPos = 0;
        }

        public int BytePosition
        {
            get { return _bitPos == 0 ? _bytePos : _bytePos + 1; }
            set
            {
                _bytePos = value;
                _bitPos = 0;
            }
        }

        public int BytesRemaining
        {
            get { return _data.Length - BytePosition; }
        }

        public int BitsRemaining
        {
            get { return (_data.Length - _bytePos) * 8 - _bitPos; }
        }

        public void AlignByte()
        {
            if (_bitPos != 0)
            {
                _bitPos = 0;
                _bytePos++;
            }
        }

        public byte ReadUI8()
        {
            AlignByte();
            if (_bytePos >= _data.Length) return 0;
            return _data[_bytePos++];
        }

        public ushort ReadUI16()
        {
            AlignByte();
            if (_bytePos + 1 >= _data.Length) return 0;
            ushort val = (ushort)(_data[_bytePos] | (_data[_bytePos + 1] << 8));
            _bytePos += 2;
            return val;
        }

        public short ReadSI16()
        {
            return (short)ReadUI16();
        }

        public uint ReadUI32()
        {
            AlignByte();
            if (_bytePos + 3 >= _data.Length) return 0;
            uint val = (uint)(_data[_bytePos]
                | (_data[_bytePos + 1] << 8)
                | (_data[_bytePos + 2] << 16)
                | (_data[_bytePos + 3] << 24));
            _bytePos += 4;
            return val;
        }

        public byte[] ReadBytes(int count)
        {
            AlignByte();
            if (count <= 0 || _bytePos >= _data.Length) return new byte[0];
            int actual = Math.Min(count, _data.Length - _bytePos);
            byte[] buf = new byte[actual];
            Buffer.BlockCopy(_data, _bytePos, buf, 0, actual);
            _bytePos += actual;
            return buf;
        }

        public string ReadString()
        {
            AlignByte();
            var bytes = new List<byte>();
            while (_bytePos < _data.Length)
            {
                byte b = _data[_bytePos++];
                if (b == 0) break;
                bytes.Add(b);
            }
            return System.Text.Encoding.UTF8.GetString(bytes.ToArray());
        }

        public uint ReadUB(int bits)
        {
            if (bits == 0) return 0;
            uint result = 0;
            for (int i = 0; i < bits; i++)
            {
                if (_bytePos >= _data.Length) break;
                int bit = (_data[_bytePos] >> (7 - _bitPos)) & 1;
                result = (result << 1) | (uint)bit;
                _bitPos++;
                if (_bitPos == 8)
                {
                    _bitPos = 0;
                    _bytePos++;
                }
            }
            return result;
        }

        public int ReadSB(int bits)
        {
            if (bits == 0) return 0;
            uint u = ReadUB(bits);
            int signBit = 1 << (bits - 1);
            if ((u & signBit) != 0)
            {
                int mask = -1 << bits;
                return (int)u | mask;
            }
            return (int)u;
        }

        public float ReadFB(int bits)
        {
            int raw = ReadSB(bits);
            return raw / 65536.0f;
        }

        public RectangleF ReadRectTwips()
        {
            AlignByte();
            int nBits = (int)ReadUB(5);
            int xMin = ReadSB(nBits);
            int xMax = ReadSB(nBits);
            int yMin = ReadSB(nBits);
            int yMax = ReadSB(nBits);
            AlignByte();
            return new RectangleF(
                xMin / 20.0f,
                yMin / 20.0f,
                (xMax - xMin) / 20.0f,
                (yMax - yMin) / 20.0f);
        }

        public Color ReadRGB()
        {
            byte r = ReadUI8();
            byte g = ReadUI8();
            byte b = ReadUI8();
            return Color.FromArgb(255, r, g, b);
        }

        public Color ReadRGBA()
        {
            byte r = ReadUI8();
            byte g = ReadUI8();
            byte b = ReadUI8();
            byte a = ReadUI8();
            return Color.FromArgb(a, r, g, b);
        }

        public SwfMatrix ReadMatrix()
        {
            AlignByte();
            var m = new SwfMatrix();
            bool hasScale = ReadUB(1) == 1;
            if (hasScale)
            {
                int nScaleBits = (int)ReadUB(5);
                m.ScaleX = ReadFB(nScaleBits);
                m.ScaleY = ReadFB(nScaleBits);
            }
            bool hasRotate = ReadUB(1) == 1;
            if (hasRotate)
            {
                int nRotateBits = (int)ReadUB(5);
                m.RotateSkew0 = ReadFB(nRotateBits);
                m.RotateSkew1 = ReadFB(nRotateBits);
            }
            int nTranslateBits = (int)ReadUB(5);
            m.TranslateX = ReadSB(nTranslateBits) / 20.0f;
            m.TranslateY = ReadSB(nTranslateBits) / 20.0f;
            AlignByte();
            return m;
        }

        public SwfColorTransform ReadCxform(bool withAlpha)
        {
            AlignByte();
            var cx = new SwfColorTransform();
            bool hasAddTerms = ReadUB(1) == 1;
            bool hasMultTerms = ReadUB(1) == 1;
            int nBits = (int)ReadUB(4);
            if (hasMultTerms)
            {
                cx.RedMult = ReadSB(nBits) / 256.0f;
                cx.GreenMult = ReadSB(nBits) / 256.0f;
                cx.BlueMult = ReadSB(nBits) / 256.0f;
                if (withAlpha) cx.AlphaMult = ReadSB(nBits) / 256.0f;
            }
            if (hasAddTerms)
            {
                cx.RedAdd = ReadSB(nBits);
                cx.GreenAdd = ReadSB(nBits);
                cx.BlueAdd = ReadSB(nBits);
                if (withAlpha) cx.AlphaAdd = ReadSB(nBits);
            }
            AlignByte();
            return cx;
        }
    }

    public class SwfMatrix
    {
        public float ScaleX = 1.0f;
        public float ScaleY = 1.0f;
        public float RotateSkew0 = 0.0f;
        public float RotateSkew1 = 0.0f;
        public float TranslateX = 0.0f;
        public float TranslateY = 0.0f;

        public SwfMatrix Clone()
        {
            return (SwfMatrix)MemberwiseClone();
        }
    }

    public class SwfColorTransform
    {
        public float RedMult = 1.0f;
        public float GreenMult = 1.0f;
        public float BlueMult = 1.0f;
        public float AlphaMult = 1.0f;
        public int RedAdd = 0;
        public int GreenAdd = 0;
        public int BlueAdd = 0;
        public int AlphaAdd = 0;

        public SwfColorTransform Clone()
        {
            return (SwfColorTransform)MemberwiseClone();
        }

        public SwfColorTransform Combine(SwfColorTransform child)
        {
            if (child == null) return Clone();
            return new SwfColorTransform
            {
                RedMult = RedMult * child.RedMult,
                GreenMult = GreenMult * child.GreenMult,
                BlueMult = BlueMult * child.BlueMult,
                AlphaMult = AlphaMult * child.AlphaMult,
                RedAdd = (int)(RedMult * child.RedAdd) + RedAdd,
                GreenAdd = (int)(GreenMult * child.GreenAdd) + GreenAdd,
                BlueAdd = (int)(BlueMult * child.BlueAdd) + BlueAdd,
                AlphaAdd = (int)(AlphaMult * child.AlphaAdd) + AlphaAdd
            };
        }

        public Color Apply(Color c, float extraOpacity = 1.0f)
        {
            int r = Math.Max(0, Math.Min(255, (int)(c.R * RedMult) + RedAdd));
            int g = Math.Max(0, Math.Min(255, (int)(c.G * GreenMult) + GreenAdd));
            int b = Math.Max(0, Math.Min(255, (int)(c.B * BlueMult) + BlueAdd));
            int a = Math.Max(0, Math.Min(255, (int)((c.A * AlphaMult + AlphaAdd) * extraOpacity)));
            return Color.FromArgb(a, r, g, b);
        }
    }

    public class SwfFillStyle
    {
        public byte Type;
        public Color SolidColor = Color.Transparent;
        public ushort BitmapId;
        public SwfMatrix BitmapMatrix;
    }

    public class SwfLineStyle
    {
        public float WidthPx;
        public Color Color = Color.Transparent;
    }

    public class SwfDrawElement
    {
        public GraphicsPath Path;
        public SwfFillStyle Fill;
        public SwfLineStyle Line;
    }

    public interface ISwfCharacter
    {
        ushort CharacterId { get; }
    }

    public class SwfShapeCharacter : ISwfCharacter
    {
        public ushort CharacterId { get; set; }
        public RectangleF Bounds { get; set; }
        private readonly List<SwfDrawElement> _elements = new List<SwfDrawElement>();
        public List<SwfDrawElement> Elements { get { return _elements; } }
    }

    public class SwfBitmapCharacter : ISwfCharacter
    {
        public ushort CharacterId { get; set; }
        public Bitmap Image { get; set; }
    }

    public class SwfSpriteCharacter : ISwfCharacter
    {
        public ushort CharacterId { get; set; }
        public int FrameCount { get; set; }
        private readonly List<List<SwfDisplayItem>> _frames = new List<List<SwfDisplayItem>>();
        public List<List<SwfDisplayItem>> Frames { get { return _frames; } }
    }

    public class SwfFontCharacter : ISwfCharacter
    {
        public ushort CharacterId { get; set; }
        public string FontName { get; set; }
        public float EmSquareSize { get; set; }
        private readonly List<GraphicsPath> _glyphs = new List<GraphicsPath>();
        public List<GraphicsPath> Glyphs { get { return _glyphs; } }
    }

    public struct SwfGlyphEntry
    {
        public int GlyphIndex;
        public int AdvanceTwips;
    }

    public class SwfTextRecord
    {
        public ushort FontId;
        public Color TextColor = Color.White;
        public bool HasXOffset;
        public bool HasYOffset;
        public float XOffsetPx;
        public float YOffsetPx;
        public float TextHeightTwips;
        private readonly List<SwfGlyphEntry> _glyphs = new List<SwfGlyphEntry>();
        public List<SwfGlyphEntry> Glyphs { get { return _glyphs; } }
    }

    public class SwfTextCharacter : ISwfCharacter
    {
        public ushort CharacterId { get; set; }
        public RectangleF Bounds { get; set; }
        public SwfMatrix TextMatrix { get; set; }
        private readonly List<SwfTextRecord> _records = new List<SwfTextRecord>();
        public List<SwfTextRecord> Records { get { return _records; } }
    }

    public class SwfDisplayItem
    {
        public ushort Depth;
        public ushort CharacterId;
        public ushort ClipDepth;
        public SwfMatrix Matrix = new SwfMatrix();
        public SwfColorTransform ColorTransform = new SwfColorTransform();

        public SwfDisplayItem Clone()
        {
            return new SwfDisplayItem
            {
                Depth = Depth,
                CharacterId = CharacterId,
                ClipDepth = ClipDepth,
                Matrix = Matrix.Clone(),
                ColorTransform = ColorTransform.Clone()
            };
        }
    }

    public class ManagedSwfDocument : IDisposable
    {
        public string FilePath { get; private set; }
        public byte SwfVersion { get; private set; }
        public RectangleF StageBounds { get; private set; }
        public float FrameRate { get; private set; }
        public int DeclaredFrameCount { get; private set; }
        public bool HasActionScript { get; private set; }
        private readonly Dictionary<ushort, ISwfCharacter> _dictionary = new Dictionary<ushort, ISwfCharacter>();
        public Dictionary<ushort, ISwfCharacter> Dictionary { get { return _dictionary; } }
        private readonly List<List<SwfDisplayItem>> _frames = new List<List<SwfDisplayItem>>();
        public List<List<SwfDisplayItem>> Frames { get { return _frames; } }

        public int TotalFrames { get { return _frames.Count; } }

        public static ManagedSwfDocument Load(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("SWF file does not exist: " + filePath);
            }

            byte[] raw = File.ReadAllBytes(filePath);
            if (raw.Length < 12)
            {
                throw new InvalidDataException("File is too small to be a valid SWF (< 12 bytes).");
            }

            string sig = System.Text.Encoding.ASCII.GetString(raw, 0, 3);
            if (sig != "FWS" && sig != "CWS" && sig != "ZWS")
            {
                throw new InvalidDataException("Invalid SWF header signature '" + sig + "' (expected FWS, CWS, or ZWS).");
            }

            if (sig == "ZWS")
            {
                throw new NotSupportedException("LZMA-compressed SWF (ZWS) requires external decoder; use FWS or CWS SWF.");
            }

            byte version = raw[3];
            uint uncompressedLen = BitConverter.ToUInt32(raw, 4);
            if (uncompressedLen < 12 || uncompressedLen > 200 * 1024 * 1024)
            {
                throw new InvalidDataException("Corrupt SWF uncompressed length header: " + uncompressedLen);
            }

            byte[] body;
            if (sig == "CWS")
            {
                if (raw.Length < 10)
                    throw new InvalidDataException("Truncated CWS compressed stream.");
                // Skip 8-byte SWF header + 2-byte zlib header (0x78 0x9C / etc.)
                using (var ms = new MemoryStream(raw, 10, raw.Length - 10))
                using (var deflate = new DeflateStream(ms, CompressionMode.Decompress))
                using (var outMs = new MemoryStream())
                {
                    Buffer.BlockCopy(raw, 0, new byte[8], 0, 8);
                    outMs.Write(raw, 0, 8);
                    deflate.CopyTo(outMs);
                    body = outMs.ToArray();
                }
            }
            else
            {
                body = raw;
            }

            var reader = new SwfBitReader(body, 8);
            RectangleF stageRect = reader.ReadRectTwips();
            if (stageRect.Width <= 0 || stageRect.Height <= 0)
            {
                throw new InvalidDataException("SWF stage dimensions are invalid: " + stageRect);
            }

            ushort fpsFixed = reader.ReadUI16();
            float fps = fpsFixed / 256.0f;
            if (fps <= 0.5f || fps > 120.0f) fps = 25.0f;

            ushort frameCount = reader.ReadUI16();

            var doc = new ManagedSwfDocument
            {
                FilePath = filePath,
                SwfVersion = version,
                StageBounds = stageRect,
                FrameRate = fps,
                DeclaredFrameCount = frameCount
            };

            doc.ParseTimelineTags(reader, doc.Frames);

            if (doc.Frames.Count == 0)
            {
                throw new InvalidDataException("SWF contained no renderable frames.");
            }

            return doc;
        }

        private void ParseTimelineTags(SwfBitReader reader, List<List<SwfDisplayItem>> targetFrames)
        {
            var activeDisplayList = new SortedDictionary<ushort, SwfDisplayItem>();

            while (reader.BytesRemaining >= 2)
            {
                ushort tagCodeAndLen = reader.ReadUI16();
                int tagType = tagCodeAndLen >> 6;
                int tagLen = tagCodeAndLen & 0x3F;
                if (tagLen == 0x3F)
                {
                    tagLen = (int)reader.ReadUI32();
                }

                if (tagType == 0) // End tag
                {
                    break;
                }

                int nextTagPos = reader.BytePosition + tagLen;
                if (nextTagPos > reader.BytePosition + reader.BytesRemaining)
                {
                    throw new InvalidDataException(string.Format("Truncated SWF tag {0} (declared {1} bytes, {2} available).",
                        tagType, tagLen, reader.BytesRemaining));
                }

                byte[] tagBytes = reader.ReadBytes(tagLen);
                var tagReader = new SwfBitReader(tagBytes, 0);

                switch (tagType)
                {
                    case 1: // ShowFrame
                        var frameSnapshot = new List<SwfDisplayItem>(activeDisplayList.Count);
                        foreach (var kv in activeDisplayList)
                        {
                            frameSnapshot.Add(kv.Value.Clone());
                        }
                        targetFrames.Add(frameSnapshot);
                        break;

                    case 2:  // DefineShape
                    case 22: // DefineShape2
                    case 32: // DefineShape3
                    case 83: // DefineShape4
                        var shape = ParseDefineShape(tagType, tagReader);
                        if (shape != null)
                        {
                            Dictionary[shape.CharacterId] = shape;
                        }
                        break;

                    case 10: // DefineFont
                    case 48: // DefineFont2
                    case 75: // DefineFont3
                        var font = ParseDefineFont(tagType, tagBytes);
                        if (font != null)
                        {
                            Dictionary[font.CharacterId] = font;
                        }
                        break;

                    case 11: // DefineText
                    case 33: // DefineText2
                        var txt = ParseDefineText(tagType, tagReader);
                        if (txt != null)
                        {
                            Dictionary[txt.CharacterId] = txt;
                        }
                        break;

                    case 20: // DefineBitsLossless
                    case 36: // DefineBitsLossless2
                        var bmp = ParseDefineBitsLossless(tagType, tagReader);
                        if (bmp != null)
                        {
                            Dictionary[bmp.CharacterId] = bmp;
                        }
                        break;

                    case 21: // DefineBitsJPEG2
                    case 35: // DefineBitsJPEG3
                        var jpegBmp = ParseDefineBitsJpeg(tagType, tagReader);
                        if (jpegBmp != null)
                        {
                            Dictionary[jpegBmp.CharacterId] = jpegBmp;
                        }
                        break;

                    case 39: // DefineSprite
                        ushort spriteId = tagReader.ReadUI16();
                        ushort spriteFrameCount = tagReader.ReadUI16();
                        var sprite = new SwfSpriteCharacter
                        {
                            CharacterId = spriteId,
                            FrameCount = spriteFrameCount
                        };
                        ParseTimelineTags(tagReader, sprite.Frames);
                        Dictionary[spriteId] = sprite;
                        break;

                    case 4: // PlaceObject
                        ParsePlaceObject1(tagReader, activeDisplayList);
                        break;

                    case 26: // PlaceObject2
                    case 70: // PlaceObject3
                        ParsePlaceObject2Or3(tagType, tagReader, activeDisplayList);
                        break;

                    case 5: // RemoveObject
                        ushort remCharId = tagReader.ReadUI16();
                        ushort remDepth1 = tagReader.ReadUI16();
                        activeDisplayList.Remove(remDepth1);
                        break;

                    case 28: // RemoveObject2
                        ushort remDepth2 = tagReader.ReadUI16();
                        activeDisplayList.Remove(remDepth2);
                        break;

                    case 12: // DoAction
                    case 59: // DoInitAction
                    case 82: // DoABC
                        HasActionScript = true;
                        break;
                }

                reader.BytePosition = nextTagPos;
            }
        }

        private void ParsePlaceObject1(SwfBitReader r, SortedDictionary<ushort, SwfDisplayItem> displayList)
        {
            ushort charId = r.ReadUI16();
            ushort depth = r.ReadUI16();
            SwfMatrix matrix = r.ReadMatrix();
            SwfColorTransform cx = r.BytesRemaining > 0 ? r.ReadCxform(false) : new SwfColorTransform();
            displayList[depth] = new SwfDisplayItem
            {
                Depth = depth,
                CharacterId = charId,
                Matrix = matrix,
                ColorTransform = cx
            };
        }

        private void ParsePlaceObject2Or3(int tagType, SwfBitReader r, SortedDictionary<ushort, SwfDisplayItem> displayList)
        {
            byte flags1 = r.ReadUI8();
            bool hasClipActions = (flags1 & 0x80) != 0;
            bool hasClipDepth = (flags1 & 0x40) != 0;
            bool hasName = (flags1 & 0x20) != 0;
            bool hasRatio = (flags1 & 0x10) != 0;
            bool hasColorTransform = (flags1 & 0x08) != 0;
            bool hasMatrix = (flags1 & 0x04) != 0;
            bool hasCharacter = (flags1 & 0x02) != 0;
            bool move = (flags1 & 0x01) != 0;

            bool hasClassName = false;
            bool hasImage = false;
            if (tagType == 70)
            {
                byte flags2 = r.ReadUI8();
                hasImage = (flags2 & 0x10) != 0;
                hasClassName = (flags2 & 0x08) != 0;
            }

            ushort depth = r.ReadUI16();
            if (hasClassName || (hasImage && hasCharacter))
            {
                r.ReadString();
            }

            ushort charId = 0;
            if (hasCharacter)
            {
                charId = r.ReadUI16();
            }

            SwfMatrix matrix = null;
            if (hasMatrix)
            {
                matrix = r.ReadMatrix();
            }

            SwfColorTransform cx = null;
            if (hasColorTransform)
            {
                cx = r.ReadCxform(true);
            }

            if (hasRatio) r.ReadUI16();
            if (hasName) r.ReadString();
            ushort clipDepth = 0;
            if (hasClipDepth) clipDepth = r.ReadUI16();

            SwfDisplayItem existing;
            if (move && displayList.TryGetValue(depth, out existing))
            {
                var updated = existing.Clone();
                if (hasCharacter) updated.CharacterId = charId;
                if (hasMatrix) updated.Matrix = matrix;
                if (hasColorTransform) updated.ColorTransform = cx;
                if (hasClipDepth) updated.ClipDepth = clipDepth;
                displayList[depth] = updated;
            }
            else
            {
                var item = new SwfDisplayItem
                {
                    Depth = depth,
                    CharacterId = charId,
                    ClipDepth = clipDepth,
                    Matrix = matrix ?? new SwfMatrix(),
                    ColorTransform = cx ?? new SwfColorTransform()
                };
                displayList[depth] = item;
            }
        }

        private struct SwfRawEdge
        {
            public int X0;
            public int Y0;
            public int CX;
            public int CY;
            public int X1;
            public int Y1;
            public bool IsCurved;

            public SwfRawEdge Reversed()
            {
                return new SwfRawEdge
                {
                    X0 = X1,
                    Y0 = Y1,
                    CX = CX,
                    CY = CY,
                    X1 = X0,
                    Y1 = Y0,
                    IsCurved = IsCurved
                };
            }
        }

        private static SwfRawEdge ReadRawEdge(SwfBitReader r, ref int curX, ref int curY)
        {
            uint straightFlag = r.ReadUB(1);
            if (straightFlag == 1) // StraightEdgeRecord
            {
                int numBits = (int)r.ReadUB(4) + 2;
                uint generalLineFlag = r.ReadUB(1);
                int dx = 0;
                int dy = 0;
                if (generalLineFlag == 1)
                {
                    dx = r.ReadSB(numBits);
                    dy = r.ReadSB(numBits);
                }
                else
                {
                    uint vertFlag = r.ReadUB(1);
                    if (vertFlag == 0)
                        dx = r.ReadSB(numBits);
                    else
                        dy = r.ReadSB(numBits);
                }

                int nextX = curX + dx;
                int nextY = curY + dy;
                var edge = new SwfRawEdge
                {
                    X0 = curX,
                    Y0 = curY,
                    CX = (curX + nextX) / 2,
                    CY = (curY + nextY) / 2,
                    X1 = nextX,
                    Y1 = nextY,
                    IsCurved = false
                };
                curX = nextX;
                curY = nextY;
                return edge;
            }
            else // CurvedEdgeRecord (Quadratic Bezier)
            {
                int numBits = (int)r.ReadUB(4) + 2;
                int controlDx = r.ReadSB(numBits);
                int controlDy = r.ReadSB(numBits);
                int anchorDx = r.ReadSB(numBits);
                int anchorDy = r.ReadSB(numBits);

                int cx = curX + controlDx;
                int cy = curY + controlDy;
                int nextX = cx + anchorDx;
                int nextY = cy + anchorDy;
                var edge = new SwfRawEdge
                {
                    X0 = curX,
                    Y0 = curY,
                    CX = cx,
                    CY = cy,
                    X1 = nextX,
                    Y1 = nextY,
                    IsCurved = true
                };
                curX = nextX;
                curY = nextY;
                return edge;
            }
        }

        private static long PackTwipPoint(int x, int y)
        {
            return (((long)x) << 32) | ((uint)y);
        }

        private static void AppendEdgeToGraphicsPath(GraphicsPath path, SwfRawEdge e)
        {
            float x0 = e.X0 / 20.0f;
            float y0 = e.Y0 / 20.0f;
            float x1 = e.X1 / 20.0f;
            float y1 = e.Y1 / 20.0f;

            if (!e.IsCurved)
            {
                path.AddLine(x0, y0, x1, y1);
            }
            else
            {
                float cx = e.CX / 20.0f;
                float cy = e.CY / 20.0f;
                float c1x = x0 + (2.0f / 3.0f) * (cx - x0);
                float c1y = y0 + (2.0f / 3.0f) * (cy - y0);
                float c2x = x1 + (2.0f / 3.0f) * (cx - x1);
                float c2y = y1 + (2.0f / 3.0f) * (cy - y1);
                path.AddBezier(x0, y0, c1x, c1y, c2x, c2y, x1, y1);
            }
        }

        private sealed class StitchedContour
        {
            public List<SwfRawEdge> Edges = new List<SwfRawEdge>();
            public List<PointF> SamplePolygon = new List<PointF>();
            public RectangleF Bounds;
            public double SignedArea;
            public bool IsClosed;
        }

        private static StitchedContour BuildContourMetadata(List<SwfRawEdge> chain, bool isClosed)
        {
            var sc = new StitchedContour { Edges = chain, IsClosed = isClosed };
            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;

            for (int i = 0; i < chain.Count; i++)
            {
                SwfRawEdge e = chain[i];
                var p0 = new PointF(e.X0, e.Y0);
                sc.SamplePolygon.Add(p0);
                if (p0.X < minX) minX = p0.X;
                if (p0.Y < minY) minY = p0.Y;
                if (p0.X > maxX) maxX = p0.X;
                if (p0.Y > maxY) maxY = p0.Y;

                if (e.IsCurved)
                {
                    float mx = 0.25f * e.X0 + 0.5f * e.CX + 0.25f * e.X1;
                    float my = 0.25f * e.Y0 + 0.5f * e.CY + 0.25f * e.Y1;
                    sc.SamplePolygon.Add(new PointF(mx, my));
                    if (mx < minX) minX = mx;
                    if (my < minY) minY = my;
                    if (mx > maxX) maxX = mx;
                    if (my > maxY) maxY = my;
                }
            }

            if (chain.Count > 0)
            {
                SwfRawEdge last = chain[chain.Count - 1];
                if (!isClosed)
                {
                    sc.SamplePolygon.Add(new PointF(last.X1, last.Y1));
                }
                if (last.X1 < minX) minX = last.X1;
                if (last.Y1 < minY) minY = last.Y1;
                if (last.X1 > maxX) maxX = last.X1;
                if (last.Y1 > maxY) maxY = last.Y1;
            }

            sc.Bounds = (minX <= maxX && minY <= maxY)
                ? new RectangleF(minX, minY, maxX - minX, maxY - minY)
                : RectangleF.Empty;

            double area2 = 0.0;
            int n = sc.SamplePolygon.Count;
            for (int i = 0; i < n; i++)
            {
                PointF a = sc.SamplePolygon[i];
                PointF b = sc.SamplePolygon[(i + 1) % n];
                area2 += (double)a.X * b.Y - (double)b.X * a.Y;
            }
            sc.SignedArea = area2 * 0.5;
            return sc;
        }

        private static bool IsPointInsidePolygon(PointF pt, List<PointF> poly)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                PointF pi = poly[i];
                PointF pj = poly[j];
                if (((pi.Y > pt.Y) != (pj.Y > pt.Y)) &&
                    (pt.X < (pj.X - pi.X) * (pt.Y - pi.Y) / ((pj.Y - pi.Y) + 1e-6f) + pi.X))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static void ReverseEdgeChainInPlace(List<SwfRawEdge> edges)
        {
            edges.Reverse();
            for (int i = 0; i < edges.Count; i++)
            {
                edges[i] = edges[i].Reversed();
            }
        }

        private static GraphicsPath BuildStitchedFillPath(List<SwfRawEdge> rawEdges)
        {
            if (rawEdges == null || rawEdges.Count == 0) return null;

            var startMap = new Dictionary<long, List<int>>(rawEdges.Count);
            for (int i = 0; i < rawEdges.Count; i++)
            {
                long key = PackTwipPoint(rawEdges[i].X0, rawEdges[i].Y0);
                List<int> bucket;
                if (!startMap.TryGetValue(key, out bucket))
                {
                    bucket = new List<int>(2);
                    startMap[key] = bucket;
                }
                bucket.Add(i);
            }

            bool[] used = new bool[rawEdges.Count];
            var contours = new List<StitchedContour>();

            for (int i = 0; i < rawEdges.Count; i++)
            {
                if (used[i]) continue;
                used[i] = true;

                var chain = new List<SwfRawEdge>();
                chain.Add(rawEdges[i]);

                int headX = rawEdges[i].X0;
                int headY = rawEdges[i].Y0;
                int tailX = rawEdges[i].X1;
                int tailY = rawEdges[i].Y1;
                int lastIdx = i;

                while (tailX != headX || tailY != headY)
                {
                    int foundIdx = -1;
                    // Prefer the immediately following edge in stream order if it connects directly
                    int seqNext = lastIdx + 1;
                    if (seqNext < rawEdges.Count && !used[seqNext] &&
                        rawEdges[seqNext].X0 == tailX && rawEdges[seqNext].Y0 == tailY)
                    {
                        foundIdx = seqNext;
                    }

                    if (foundIdx < 0)
                    {
                        long tailKey = PackTwipPoint(tailX, tailY);
                        List<int> candidates;
                        if (startMap.TryGetValue(tailKey, out candidates))
                        {
                            for (int c = 0; c < candidates.Count; c++)
                            {
                                int cand = candidates[c];
                                if (!used[cand])
                                {
                                    foundIdx = cand;
                                    break;
                                }
                            }
                        }
                    }

                    if (foundIdx < 0)
                    {
                        // Check 2-twip tolerance for authoring rounding
                        int bestDist = 3;
                        for (int k = 0; k < rawEdges.Count; k++)
                        {
                            if (used[k]) continue;
                            int dist = Math.Abs(rawEdges[k].X0 - tailX) + Math.Abs(rawEdges[k].Y0 - tailY);
                            if (dist < bestDist)
                            {
                                bestDist = dist;
                                foundIdx = k;
                            }
                        }
                    }

                    if (foundIdx >= 0)
                    {
                        used[foundIdx] = true;
                        lastIdx = foundIdx;
                        SwfRawEdge nextEdge = rawEdges[foundIdx];
                        chain.Add(nextEdge);
                        tailX = nextEdge.X1;
                        tailY = nextEdge.Y1;
                    }
                    else
                    {
                        break;
                    }
                }

                bool isClosed = (Math.Abs(tailX - headX) + Math.Abs(tailY - headY)) <= 4;
                contours.Add(BuildContourMetadata(chain, isClosed));
            }

            // Enforce consistent winding direction for outer contours (+area) vs inner holes/counters (-area)
            // so FillMode.Winding preserves overlapping cursive Urdu strokes while cleanly cutting out inner holes.
            if (contours.Count > 1)
            {
                for (int i = 0; i < contours.Count; i++)
                {
                    StitchedContour ci = contours[i];
                    if (ci.SamplePolygon.Count < 3 || Math.Abs(ci.SignedArea) < 1e-2) continue;

                    PointF testPt = ci.SamplePolygon[0];
                    int enclosingCount = 0;
                    double absAreaI = Math.Abs(ci.SignedArea);

                    for (int j = 0; j < contours.Count; j++)
                    {
                        if (i == j) continue;
                        StitchedContour cj = contours[j];
                        if (cj.SamplePolygon.Count < 3) continue;
                        double absAreaJ = Math.Abs(cj.SignedArea);
                        if (absAreaJ <= absAreaI * 1.02) continue;

                        if (cj.Bounds.Contains(ci.Bounds) || cj.Bounds.Contains(testPt))
                        {
                            if (IsPointInsidePolygon(testPt, cj.SamplePolygon))
                            {
                                enclosingCount++;
                            }
                        }
                    }

                    bool shouldBePositive = (enclosingCount % 2) == 0;
                    bool isPositive = ci.SignedArea > 0;
                    if (shouldBePositive != isPositive)
                    {
                        ReverseEdgeChainInPlace(ci.Edges);
                        ci.SignedArea = -ci.SignedArea;
                    }
                }
            }

            var path = new GraphicsPath(contours.Count > 1 ? FillMode.Winding : FillMode.Alternate);
            for (int c = 0; c < contours.Count; c++)
            {
                StitchedContour sc = contours[c];
                if (sc.Edges.Count == 0) continue;
                path.StartFigure();
                for (int e = 0; e < sc.Edges.Count; e++)
                {
                    AppendEdgeToGraphicsPath(path, sc.Edges[e]);
                }
                if (sc.IsClosed || sc.Edges.Count >= 2)
                {
                    path.CloseFigure();
                }
            }
            return path;
        }

        private static GraphicsPath BuildLinePath(List<SwfRawEdge> lineEdges)
        {
            if (lineEdges == null || lineEdges.Count == 0) return null;
            var path = new GraphicsPath(FillMode.Alternate);
            int prevX = int.MinValue;
            int prevY = int.MinValue;

            for (int i = 0; i < lineEdges.Count; i++)
            {
                SwfRawEdge e = lineEdges[i];
                if (i == 0 || e.X0 != prevX || e.Y0 != prevY)
                {
                    path.StartFigure();
                }
                AppendEdgeToGraphicsPath(path, e);
                prevX = e.X1;
                prevY = e.Y1;
            }
            return path;
        }

        private static void FlushStyleGroup(
            SwfShapeCharacter shape,
            List<SwfFillStyle> fillStyles,
            List<SwfLineStyle> lineStyles,
            Dictionary<int, List<SwfRawEdge>> fillEdgesByIndex,
            Dictionary<int, List<SwfRawEdge>> lineEdgesByIndex)
        {
            if (fillEdgesByIndex.Count > 0)
            {
                for (int f = 1; f <= fillStyles.Count; f++)
                {
                    List<SwfRawEdge> fEdges;
                    if (fillEdgesByIndex.TryGetValue(f, out fEdges) && fEdges.Count > 0)
                    {
                        GraphicsPath fp = BuildStitchedFillPath(fEdges);
                        if (fp != null && fp.PointCount > 0)
                        {
                            shape.Elements.Add(new SwfDrawElement
                            {
                                Path = fp,
                                Fill = fillStyles[f - 1],
                                Line = null
                            });
                        }
                    }
                }
                fillEdgesByIndex.Clear();
            }

            if (lineEdgesByIndex.Count > 0)
            {
                for (int l = 1; l <= lineStyles.Count; l++)
                {
                    List<SwfRawEdge> lEdges;
                    if (lineEdgesByIndex.TryGetValue(l, out lEdges) && lEdges.Count > 0)
                    {
                        GraphicsPath lp = BuildLinePath(lEdges);
                        if (lp != null && lp.PointCount > 0)
                        {
                            shape.Elements.Add(new SwfDrawElement
                            {
                                Path = lp,
                                Fill = null,
                                Line = lineStyles[l - 1]
                            });
                        }
                    }
                }
                lineEdgesByIndex.Clear();
            }
        }

        private SwfShapeCharacter ParseDefineShape(int tagType, SwfBitReader r)
        {
            ushort shapeId = r.ReadUI16();
            RectangleF bounds = r.ReadRectTwips();
            if (tagType == 83)
            {
                r.ReadRectTwips(); // EdgeBounds
                r.ReadUI8();       // Flags
            }

            var shape = new SwfShapeCharacter
            {
                CharacterId = shapeId,
                Bounds = bounds
            };

            List<SwfFillStyle> fillStyles = ReadFillStyleArray(tagType, r);
            List<SwfLineStyle> lineStyles = ReadLineStyleArray(tagType, r);

            r.AlignByte();
            int numFillBits = (int)r.ReadUB(4);
            int numLineBits = (int)r.ReadUB(4);

            int curX = 0;
            int curY = 0;
            int activeFill0 = 0;
            int activeFill1 = 0;
            int activeLine = 0;

            var fillEdgesByIndex = new Dictionary<int, List<SwfRawEdge>>();
            var lineEdgesByIndex = new Dictionary<int, List<SwfRawEdge>>();

            while (r.BitsRemaining >= 6)
            {
                uint typeFlag = r.ReadUB(1);
                if (typeFlag == 0) // Non-edge record
                {
                    uint flags = r.ReadUB(5);
                    if (flags == 0) // EndShapeRecord
                    {
                        FlushStyleGroup(shape, fillStyles, lineStyles, fillEdgesByIndex, lineEdgesByIndex);
                        break;
                    }

                    bool stateNewStyles = (flags & 0x10) != 0;
                    bool stateLineStyle = (flags & 0x08) != 0;
                    bool stateFillStyle1 = (flags & 0x04) != 0;
                    bool stateFillStyle0 = (flags & 0x02) != 0;
                    bool stateMoveTo = (flags & 0x01) != 0;

                    if (stateMoveTo)
                    {
                        int moveBits = (int)r.ReadUB(5);
                        curX = r.ReadSB(moveBits);
                        curY = r.ReadSB(moveBits);
                    }
                    if (stateFillStyle0)
                    {
                        activeFill0 = (int)r.ReadUB(numFillBits);
                    }
                    if (stateFillStyle1)
                    {
                        activeFill1 = (int)r.ReadUB(numFillBits);
                    }
                    if (stateLineStyle)
                    {
                        activeLine = (int)r.ReadUB(numLineBits);
                    }
                    if (stateNewStyles)
                    {
                        // StateNewStyles defines a new independent paint layer in SWF; always flush prior style group first
                        FlushStyleGroup(shape, fillStyles, lineStyles, fillEdgesByIndex, lineEdgesByIndex);
                        fillStyles = ReadFillStyleArray(tagType, r);
                        lineStyles = ReadLineStyleArray(tagType, r);
                        r.AlignByte();
                        numFillBits = (int)r.ReadUB(4);
                        numLineBits = (int)r.ReadUB(4);
                    }
                }
                else // Edge record
                {
                    SwfRawEdge edge = ReadRawEdge(r, ref curX, ref curY);

                    if (activeFill0 > 0 || activeFill1 > 0)
                    {
                        // If both sides of the edge reference the exact same fill index, it is an internal seam edge
                        if (activeFill0 != activeFill1)
                        {
                            if (activeFill0 > 0 && activeFill0 <= fillStyles.Count)
                            {
                                List<SwfRawEdge> list0;
                                if (!fillEdgesByIndex.TryGetValue(activeFill0, out list0))
                                {
                                    list0 = new List<SwfRawEdge>();
                                    fillEdgesByIndex[activeFill0] = list0;
                                }
                                list0.Add(edge);
                            }
                            if (activeFill1 > 0 && activeFill1 <= fillStyles.Count)
                            {
                                List<SwfRawEdge> list1;
                                if (!fillEdgesByIndex.TryGetValue(activeFill1, out list1))
                                {
                                    list1 = new List<SwfRawEdge>();
                                    fillEdgesByIndex[activeFill1] = list1;
                                }
                                list1.Add(edge.Reversed());
                            }
                        }
                    }

                    if (activeLine > 0 && activeLine <= lineStyles.Count)
                    {
                        List<SwfRawEdge> lList;
                        if (!lineEdgesByIndex.TryGetValue(activeLine, out lList))
                        {
                            lList = new List<SwfRawEdge>();
                            lineEdgesByIndex[activeLine] = lList;
                        }
                        lList.Add(edge);
                    }
                }
            }

            FlushStyleGroup(shape, fillStyles, lineStyles, fillEdgesByIndex, lineEdgesByIndex);
            return shape;
        }

        private SwfFontCharacter ParseDefineFont(int tagType, byte[] tagBytes)
        {
            try
            {
                var r = new SwfBitReader(tagBytes, 0);
                ushort fontId = r.ReadUI16();
                var font = new SwfFontCharacter
                {
                    CharacterId = fontId,
                    FontName = "SwfFont_" + fontId,
                    EmSquareSize = (tagType == 75) ? 20480.0f : 1024.0f
                };

                if (tagType == 10) // DefineFont
                {
                    if (r.BytesRemaining < 2) return font;
                    int offsetTableStart = r.BytePosition;
                    ushort firstOffset = r.ReadUI16();
                    int numGlyphs = firstOffset / 2;
                    if (numGlyphs <= 0 || numGlyphs > 16384) return font;

                    uint[] offsets = new uint[numGlyphs];
                    offsets[0] = firstOffset;
                    for (int i = 1; i < numGlyphs; i++)
                    {
                        offsets[i] = r.ReadUI16();
                    }

                    for (int i = 0; i < numGlyphs; i++)
                    {
                        int gStart = offsetTableStart + (int)offsets[i];
                        int gEnd = (i + 1 < numGlyphs) ? (offsetTableStart + (int)offsets[i + 1]) : tagBytes.Length;
                        font.Glyphs.Add(ParseGlyphShape(tagBytes, gStart, gEnd));
                    }
                }
                else // DefineFont2 (48) or DefineFont3 (75)
                {
                    byte flags = r.ReadUI8();
                    bool wideOffsets = (flags & 0x08) != 0;
                    r.ReadUI8(); // LanguageCode
                    byte nameLen = r.ReadUI8();
                    byte[] nameBytes = r.ReadBytes(nameLen);
                    font.FontName = System.Text.Encoding.UTF8.GetString(nameBytes).TrimEnd('\0');

                    ushort numGlyphs = r.ReadUI16();
                    if (numGlyphs == 0) return font;

                    int offsetTableStart = r.BytePosition;
                    uint[] offsets = new uint[numGlyphs];
                    for (int i = 0; i < numGlyphs; i++)
                    {
                        offsets[i] = wideOffsets ? r.ReadUI32() : r.ReadUI16();
                    }
                    uint codeTableOffset = wideOffsets ? r.ReadUI32() : r.ReadUI16();

                    for (int i = 0; i < numGlyphs; i++)
                    {
                        int gStart = offsetTableStart + (int)offsets[i];
                        int gEnd = (i + 1 < numGlyphs)
                            ? (offsetTableStart + (int)offsets[i + 1])
                            : (offsetTableStart + (int)codeTableOffset);
                        if (gEnd > tagBytes.Length || gEnd <= gStart) gEnd = tagBytes.Length;
                        font.Glyphs.Add(ParseGlyphShape(tagBytes, gStart, gEnd));
                    }
                }

                return font;
            }
            catch
            {
                return null;
            }
        }

        private static GraphicsPath ParseGlyphShape(byte[] tagBytes, int startOffset, int endOffset)
        {
            if (startOffset < 0 || startOffset >= tagBytes.Length || endOffset <= startOffset)
            {
                return new GraphicsPath(FillMode.Alternate);
            }

            int len = Math.Min(endOffset, tagBytes.Length) - startOffset;
            byte[] slice = new byte[len];
            Buffer.BlockCopy(tagBytes, startOffset, slice, 0, len);

            var r = new SwfBitReader(slice, 0);
            int numFillBits = (int)r.ReadUB(4);
            int numLineBits = (int)r.ReadUB(4);
            int curX = 0;
            int curY = 0;
            int activeFill0 = 1;
            int activeFill1 = 0;
            var glyphEdges = new List<SwfRawEdge>();

            while (r.BitsRemaining >= 6)
            {
                uint typeFlag = r.ReadUB(1);
                if (typeFlag == 0)
                {
                    uint flags = r.ReadUB(5);
                    if (flags == 0) break;

                    bool stateNewStyles = (flags & 0x10) != 0;
                    bool stateLineStyle = (flags & 0x08) != 0;
                    bool stateFillStyle1 = (flags & 0x04) != 0;
                    bool stateFillStyle0 = (flags & 0x02) != 0;
                    bool stateMoveTo = (flags & 0x01) != 0;

                    if (stateMoveTo)
                    {
                        int moveBits = (int)r.ReadUB(5);
                        curX = r.ReadSB(moveBits);
                        curY = r.ReadSB(moveBits);
                    }
                    if (stateFillStyle0) activeFill0 = (int)r.ReadUB(numFillBits);
                    if (stateFillStyle1) activeFill1 = (int)r.ReadUB(numFillBits);
                    if (stateLineStyle) r.ReadUB(numLineBits);
                    if (stateNewStyles) break;
                }
                else
                {
                    SwfRawEdge e = ReadRawEdge(r, ref curX, ref curY);
                    if (activeFill0 != activeFill1)
                    {
                        if (activeFill0 > 0) glyphEdges.Add(e);
                        else if (activeFill1 > 0) glyphEdges.Add(e.Reversed());
                    }
                    else if (activeFill0 > 0)
                    {
                        glyphEdges.Add(e);
                    }
                }
            }

            GraphicsPath built = BuildStitchedFillPath(glyphEdges);
            return built ?? new GraphicsPath(FillMode.Alternate);
        }

        private SwfTextCharacter ParseDefineText(int tagType, SwfBitReader r)
        {
            try
            {
                ushort textId = r.ReadUI16();
                RectangleF bounds = r.ReadRectTwips();
                SwfMatrix textMatrix = r.ReadMatrix();
                byte glyphBits = r.ReadUI8();
                byte advanceBits = r.ReadUI8();

                var textChar = new SwfTextCharacter
                {
                    CharacterId = textId,
                    Bounds = bounds,
                    TextMatrix = textMatrix
                };

                ushort currentFontId = 0;
                Color currentColor = Color.White;
                float currentHeightTwips = 240.0f;

                while (r.BytesRemaining > 0)
                {
                    r.AlignByte();
                    byte flags = r.ReadUI8();
                    if (flags == 0) break;

                    bool hasFont = (flags & 0x08) != 0;
                    bool hasColor = (flags & 0x04) != 0;
                    bool hasYOffset = (flags & 0x02) != 0;
                    bool hasXOffset = (flags & 0x01) != 0;

                    if (hasFont)
                    {
                        currentFontId = r.ReadUI16();
                    }
                    if (hasColor)
                    {
                        currentColor = (tagType == 33) ? r.ReadRGBA() : r.ReadRGB();
                    }

                    float xOffPx = 0.0f;
                    float yOffPx = 0.0f;
                    if (hasXOffset)
                    {
                        xOffPx = r.ReadSI16() / 20.0f;
                    }
                    if (hasYOffset)
                    {
                        yOffPx = r.ReadSI16() / 20.0f;
                    }
                    if (hasFont)
                    {
                        currentHeightTwips = r.ReadUI16();
                    }

                    byte glyphCount = r.ReadUI8();
                    var rec = new SwfTextRecord
                    {
                        FontId = currentFontId,
                        TextColor = currentColor,
                        HasXOffset = hasXOffset,
                        HasYOffset = hasYOffset,
                        XOffsetPx = xOffPx,
                        YOffsetPx = yOffPx,
                        TextHeightTwips = currentHeightTwips
                    };

                    for (int i = 0; i < glyphCount; i++)
                    {
                        int gIdx = (int)r.ReadUB(glyphBits);
                        int gAdv = r.ReadSB(advanceBits);
                        rec.Glyphs.Add(new SwfGlyphEntry
                        {
                            GlyphIndex = gIdx,
                            AdvanceTwips = gAdv
                        });
                    }
                    r.AlignByte();
                    textChar.Records.Add(rec);
                }

                return textChar;
            }
            catch
            {
                return null;
            }
        }

        private List<SwfFillStyle> ReadFillStyleArray(int tagType, SwfBitReader r)
        {
            r.AlignByte();
            int count = r.ReadUI8();
            if (count == 0xFF && tagType >= 22)
            {
                count = r.ReadUI16();
            }

            bool hasAlpha = (tagType >= 32);
            var list = new List<SwfFillStyle>(count);
            for (int i = 0; i < count; i++)
            {
                byte type = r.ReadUI8();
                var fs = new SwfFillStyle { Type = type };
                if (type == 0x00) // Solid fill
                {
                    fs.SolidColor = hasAlpha ? r.ReadRGBA() : r.ReadRGB();
                }
                else if (type == 0x10 || type == 0x12 || type == 0x13) // Gradient
                {
                    r.ReadMatrix();
                    r.AlignByte();
                    byte gradFlags = r.ReadUI8();
                    int numRecords = gradFlags & 0x0F;
                    Color firstColor = Color.White;
                    for (int g = 0; g < numRecords; g++)
                    {
                        r.ReadUI8(); // Ratio
                        Color gc = hasAlpha ? r.ReadRGBA() : r.ReadRGB();
                        if (g == 0) firstColor = gc;
                    }
                    if (type == 0x13) r.ReadUI16(); // FocalPoint
                    fs.SolidColor = firstColor;
                }
                else if (type >= 0x40 && type <= 0x43) // Bitmap fill
                {
                    fs.BitmapId = r.ReadUI16();
                    fs.BitmapMatrix = r.ReadMatrix();
                }
                list.Add(fs);
            }
            return list;
        }

        private List<SwfLineStyle> ReadLineStyleArray(int tagType, SwfBitReader r)
        {
            r.AlignByte();
            int count = r.ReadUI8();
            if (count == 0xFF && tagType >= 22)
            {
                count = r.ReadUI16();
            }

            bool hasAlpha = (tagType >= 32);
            var list = new List<SwfLineStyle>(count);
            for (int i = 0; i < count; i++)
            {
                ushort widthTwips = r.ReadUI16();
                Color c = Color.White;
                if (tagType == 83) // LINESTYLE2
                {
                    ushort flags = r.ReadUI16();
                    bool hasFillFlag = (flags & 0x0008) != 0;
                    int joinStyle = (flags >> 4) & 0x03;
                    if (joinStyle == 2) r.ReadUI16(); // MiterLimitFactor
                    if (!hasFillFlag)
                    {
                        c = r.ReadRGBA();
                    }
                    else
                    {
                        ReadFillStyleArray(tagType, r);
                    }
                }
                else
                {
                    c = hasAlpha ? r.ReadRGBA() : r.ReadRGB();
                }

                list.Add(new SwfLineStyle
                {
                    WidthPx = Math.Max(1.0f, widthTwips / 20.0f),
                    Color = c
                });
            }
            return list;
        }

        private SwfBitmapCharacter ParseDefineBitsLossless(int tagType, SwfBitReader r)
        {
            ushort charId = r.ReadUI16();
            byte format = r.ReadUI8();
            ushort width = r.ReadUI16();
            ushort height = r.ReadUI16();
            if (width == 0 || height == 0 || width > 8192 || height > 8192) return null;

            int colorTableSize = 0;
            if (format == 3)
            {
                colorTableSize = r.ReadUI8() + 1;
            }

            byte[] compressed = r.ReadBytes(r.BytesRemaining);
            if (compressed.Length < 3) return null;

            byte[] rawPixels;
            try
            {
                using (var ms = new MemoryStream(compressed, 2, compressed.Length - 2))
                using (var deflate = new DeflateStream(ms, CompressionMode.Decompress))
                using (var outMs = new MemoryStream())
                {
                    deflate.CopyTo(outMs);
                    rawPixels = outMs.ToArray();
                }
            }
            catch
            {
                return null;
            }

            bool hasAlpha = (tagType == 36);
            var bmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            var rect = new Rectangle(0, 0, width, height);
            BitmapData bdata = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int[] argbOut = new int[width * height];
                if (format == 5 && rawPixels.Length >= width * height * 4)
                {
                    int idx = 0;
                    int total = width * height;
                    for (int p = 0; p < total; p++)
                    {
                        byte a = hasAlpha ? rawPixels[idx] : (byte)255;
                        byte red = rawPixels[idx + 1];
                        byte green = rawPixels[idx + 2];
                        byte blue = rawPixels[idx + 3];
                        if (hasAlpha && red > a) red = a;
                        if (hasAlpha && green > a) green = a;
                        if (hasAlpha && blue > a) blue = a;
                        argbOut[p] = (a << 24) | (red << 16) | (green << 8) | blue;
                        idx += 4;
                    }
                }
                else if (format == 3)
                {
                    int entryBytes = hasAlpha ? 4 : 3;
                    int tableBytes = colorTableSize * entryBytes;
                    if (rawPixels.Length >= tableBytes)
                    {
                        int[] palette = new int[colorTableSize];
                        for (int c = 0; c < colorTableSize; c++)
                        {
                            int bOff = c * entryBytes;
                            byte red = rawPixels[bOff];
                            byte green = rawPixels[bOff + 1];
                            byte blue = rawPixels[bOff + 2];
                            byte a = hasAlpha ? rawPixels[bOff + 3] : (byte)255;
                            if (hasAlpha && red > a) red = a;
                            if (hasAlpha && green > a) green = a;
                            if (hasAlpha && blue > a) blue = a;
                            palette[c] = (a << 24) | (red << 16) | (green << 8) | blue;
                        }

                        int rowStride = (width + 3) & ~3;
                        for (int y = 0; y < height; y++)
                        {
                            int srcRow = tableBytes + y * rowStride;
                            int dstRow = y * width;
                            for (int x = 0; x < width; x++)
                            {
                                if (srcRow + x < rawPixels.Length)
                                {
                                    byte palIdx = rawPixels[srcRow + x];
                                    if (palIdx < colorTableSize)
                                    {
                                        argbOut[dstRow + x] = palette[palIdx];
                                    }
                                }
                            }
                        }
                    }
                }
                else if (format == 4)
                {
                    int rowStride = ((width * 2) + 3) & ~3;
                    for (int y = 0; y < height; y++)
                    {
                        int srcRow = y * rowStride;
                        int dstRow = y * width;
                        for (int x = 0; x < width; x++)
                        {
                            int off = srcRow + x * 2;
                            if (off + 1 < rawPixels.Length)
                            {
                                int pix15 = (rawPixels[off] << 8) | rawPixels[off + 1];
                                int red = ((pix15 >> 10) & 0x1F) * 255 / 31;
                                int green = ((pix15 >> 5) & 0x1F) * 255 / 31;
                                int blue = (pix15 & 0x1F) * 255 / 31;
                                argbOut[dstRow + x] = (255 << 24) | (red << 16) | (green << 8) | blue;
                            }
                        }
                    }
                }

                Marshal.Copy(argbOut, 0, bdata.Scan0, argbOut.Length);
            }
            finally
            {
                bmp.UnlockBits(bdata);
            }
            return new SwfBitmapCharacter { CharacterId = charId, Image = bmp };
        }

        private SwfBitmapCharacter ParseDefineBitsJpeg(int tagType, SwfBitReader r)
        {
            try
            {
                ushort charId = r.ReadUI16();
                byte[] jpegBytes;
                byte[] alphaCompressed = null;

                if (tagType == 35) // DefineBitsJPEG3 has UI32 AlphaDataOffset
                {
                    uint alphaOffset = r.ReadUI32();
                    if (alphaOffset == 0 || alphaOffset > (uint)r.BytesRemaining) return null;
                    jpegBytes = r.ReadBytes((int)alphaOffset);
                    alphaCompressed = r.ReadBytes(r.BytesRemaining);
                }
                else
                {
                    jpegBytes = r.ReadBytes(r.BytesRemaining);
                }

                // Clean SWF split JPEG streams: remove any internal/leading 0xFF 0xD9 0xFF 0xD8 boundary
                byte[] cleanJpeg = SanitizeSwfJpegStream(jpegBytes);
                if (cleanJpeg.Length < 4) return null;

                using (var ms = new MemoryStream(cleanJpeg))
                using (var decoded = Image.FromStream(ms))
                {
                    if (decoded.Width <= 0 || decoded.Height <= 0) return null;
                    var bmp = new Bitmap(decoded.Width, decoded.Height, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.DrawImage(decoded, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    }

                    if (alphaCompressed != null && alphaCompressed.Length > 2)
                    {
                        try
                        {
                            using (var ams = new MemoryStream(alphaCompressed, 2, alphaCompressed.Length - 2))
                            using (var deflate = new DeflateStream(ams, CompressionMode.Decompress))
                            using (var outAlpha = new MemoryStream())
                            {
                                deflate.CopyTo(outAlpha);
                                byte[] alphas = outAlpha.ToArray();
                                int total = bmp.Width * bmp.Height;
                                if (alphas.Length >= total)
                                {
                                    var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
                                    BitmapData bdata = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                                    try
                                    {
                                        int[] pixels = new int[total];
                                        Marshal.Copy(bdata.Scan0, pixels, 0, total);
                                        for (int i = 0; i < total; i++)
                                        {
                                            pixels[i] = (pixels[i] & 0x00FFFFFF) | (alphas[i] << 24);
                                        }
                                        Marshal.Copy(pixels, 0, bdata.Scan0, total);
                                    }
                                    finally
                                    {
                                        bmp.UnlockBits(bdata);
                                    }
                                }
                            }
                        }
                        catch
                        {
                            // Keep opaque JPEG if alpha plane decompression fails
                        }
                    }

                    return new SwfBitmapCharacter { CharacterId = charId, Image = bmp };
                }
            }
            catch
            {
                return null;
            }
        }

        private static byte[] SanitizeSwfJpegStream(byte[] raw)
        {
            if (raw == null || raw.Length < 4) return new byte[0];
            using (var ms = new MemoryStream(raw.Length))
            {
                int i = 0;
                while (i < raw.Length)
                {
                    if (i + 3 < raw.Length &&
                        raw[i] == 0xFF && raw[i + 1] == 0xD9 &&
                        raw[i + 2] == 0xFF && raw[i + 3] == 0xD8)
                    {
                        i += 4;
                        continue;
                    }
                    if (i + 3 < raw.Length &&
                        raw[i] == 0xFF && raw[i + 1] == 0xD8 &&
                        raw[i + 2] == 0xFF && raw[i + 3] == 0xD9)
                    {
                        i += 4;
                        continue;
                    }
                    ms.WriteByte(raw[i]);
                    i++;
                }
                return ms.ToArray();
            }
        }

        public static bool IsFiniteMatrix(SwfMatrix m)
        {
            if (m == null) return false;
            if (float.IsNaN(m.ScaleX) || float.IsInfinity(m.ScaleX)) return false;
            if (float.IsNaN(m.ScaleY) || float.IsInfinity(m.ScaleY)) return false;
            if (float.IsNaN(m.RotateSkew0) || float.IsInfinity(m.RotateSkew0)) return false;
            if (float.IsNaN(m.RotateSkew1) || float.IsInfinity(m.RotateSkew1)) return false;
            if (float.IsNaN(m.TranslateX) || float.IsInfinity(m.TranslateX)) return false;
            if (float.IsNaN(m.TranslateY) || float.IsInfinity(m.TranslateY)) return false;

            float det = m.ScaleX * m.ScaleY - m.RotateSkew0 * m.RotateSkew1;
            return Math.Abs(det) >= 1e-5f;
        }

        public void RenderFrame(Graphics g, int frameIndex, RectangleF destRect, float opacity, int tickCount)
        {
            if (g == null || Frames.Count == 0 || opacity <= 0.01f) return;
            if (destRect.Width <= 0.5f || destRect.Height <= 0.5f) return;
            if (StageBounds.Width <= 0.5f || StageBounds.Height <= 0.5f) return;

            int idx = ((frameIndex % Frames.Count) + Frames.Count) % Frames.Count;
            List<SwfDisplayItem> items = Frames[idx];

            float scaleX = destRect.Width / StageBounds.Width;
            float scaleY = destRect.Height / StageBounds.Height;
            if (scaleX <= 1e-4f || scaleY <= 1e-4f || float.IsNaN(scaleX) || float.IsNaN(scaleY) || float.IsInfinity(scaleX) || float.IsInfinity(scaleY))
            {
                return;
            }

            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(destRect.X - StageBounds.X * scaleX, destRect.Y - StageBounds.Y * scaleY);
                g.ScaleTransform(scaleX, scaleY);

                RenderDisplayList(g, items, opacity, tickCount, null);
            }
            finally
            {
                g.Restore(state);
            }
        }

        private GraphicsPath BuildClipPath(ISwfCharacter ch, SwfMatrix itemMatrix, int tickCount)
        {
            if (ch == null || !IsFiniteMatrix(itemMatrix)) return null;
            var result = new GraphicsPath(FillMode.Alternate);

            var shape = ch as SwfShapeCharacter;
            if (shape != null)
            {
                foreach (var el in shape.Elements)
                {
                    if (el.Path != null && el.Path.PointCount > 0)
                    {
                        result.AddPath(el.Path, false);
                    }
                }
            }
            else if (ch is SwfSpriteCharacter)
            {
                var sp = (SwfSpriteCharacter)ch;
                if (sp.Frames.Count > 0)
                {
                    int sFrame = tickCount % sp.Frames.Count;
                    foreach (var sub in sp.Frames[sFrame])
                    {
                        ISwfCharacter subCh;
                        if (Dictionary.TryGetValue(sub.CharacterId, out subCh))
                        {
                            using (GraphicsPath subPath = BuildClipPath(subCh, sub.Matrix, tickCount))
                            {
                                if (subPath != null && subPath.PointCount > 0)
                                {
                                    result.AddPath(subPath, false);
                                }
                            }
                        }
                    }
                }
            }

            if (result.PointCount > 0)
            {
                using (var mat = new Matrix(
                    itemMatrix.ScaleX,
                    itemMatrix.RotateSkew0,
                    itemMatrix.RotateSkew1,
                    itemMatrix.ScaleY,
                    itemMatrix.TranslateX,
                    itemMatrix.TranslateY))
                {
                    result.Transform(mat);
                }
            }
            return result;
        }

        private static void DrawBitmapWithColorTransform(
            Graphics g,
            Bitmap bmp,
            RectangleF destRect,
            SwfColorTransform cx,
            float opacity)
        {
            if (bmp == null || destRect.Width <= 0.05f || destRect.Height <= 0.05f) return;

            if (cx == null)
            {
                g.DrawImage(bmp, destRect.X, destRect.Y, destRect.Width, destRect.Height);
                return;
            }

            float am = cx.AlphaMult * opacity;
            float aa = (cx.AlphaAdd / 255.0f) * opacity;
            if (am + aa <= 0.005f) return;

            bool isIdentityColor =
                Math.Abs(cx.RedMult - 1.0f) < 0.005f &&
                Math.Abs(cx.GreenMult - 1.0f) < 0.005f &&
                Math.Abs(cx.BlueMult - 1.0f) < 0.005f &&
                Math.Abs(am - 1.0f) < 0.005f &&
                cx.RedAdd == 0 && cx.GreenAdd == 0 && cx.BlueAdd == 0 && cx.AlphaAdd == 0;

            if (isIdentityColor)
            {
                g.DrawImage(bmp, destRect.X, destRect.Y, destRect.Width, destRect.Height);
                return;
            }

            var cm = new ColorMatrix(new float[][]
            {
                new float[] { cx.RedMult, 0, 0, 0, 0 },
                new float[] { 0, cx.GreenMult, 0, 0, 0 },
                new float[] { 0, 0, cx.BlueMult, 0, 0 },
                new float[] { 0, 0, 0, Math.Max(0.0f, Math.Min(1.0f, am)), 0 },
                new float[] { cx.RedAdd / 255.0f, cx.GreenAdd / 255.0f, cx.BlueAdd / 255.0f, aa, 1.0f }
            });

            using (var ia = new ImageAttributes())
            {
                ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                PointF[] destPts = new PointF[]
                {
                    new PointF(destRect.X, destRect.Y),
                    new PointF(destRect.X + destRect.Width, destRect.Y),
                    new PointF(destRect.X, destRect.Y + destRect.Height)
                };
                g.DrawImage(bmp, destPts, new RectangleF(0, 0, bmp.Width, bmp.Height), GraphicsUnit.Pixel, ia);
            }
        }

        private void RenderDisplayList(
            Graphics g,
            List<SwfDisplayItem> items,
            float opacity,
            int tickCount,
            SwfColorTransform parentCx)
        {
            GraphicsState activeClipState = null;
            ushort activeClipDepth = 0;

            try
            {
                foreach (var item in items)
                {
                    if (activeClipState != null && item.Depth > activeClipDepth)
                    {
                        g.Restore(activeClipState);
                        activeClipState = null;
                        activeClipDepth = 0;
                    }

                    ISwfCharacter ch;
                    if (!Dictionary.TryGetValue(item.CharacterId, out ch)) continue;

                    // Skip degenerate/zero-scale keyframes (e.g. ScaleX == 0 or ScaleY == 0 during 3D spin / tween)
                    // which produce non-invertible matrices that cause GDI+ MultiplyTransform to throw ArgumentException.
                    if (!IsFiniteMatrix(item.Matrix))
                    {
                        continue;
                    }

                    if (item.ClipDepth > 0)
                    {
                        if (activeClipState != null)
                        {
                            g.Restore(activeClipState);
                            activeClipState = null;
                        }
                        using (GraphicsPath clipPath = BuildClipPath(ch, item.Matrix, tickCount))
                        {
                            if (clipPath != null && clipPath.PointCount > 0)
                            {
                                activeClipState = g.Save();
                                activeClipDepth = item.ClipDepth;
                                g.SetClip(clipPath, CombineMode.Intersect);
                            }
                        }
                        continue;
                    }

                    SwfColorTransform effectiveCx = parentCx != null
                        ? parentCx.Combine(item.ColorTransform)
                        : item.ColorTransform;

                    GraphicsState itemState = g.Save();
                    try
                    {
                        using (var mat = new Matrix(
                            item.Matrix.ScaleX,
                            item.Matrix.RotateSkew0,
                            item.Matrix.RotateSkew1,
                            item.Matrix.ScaleY,
                            item.Matrix.TranslateX,
                            item.Matrix.TranslateY))
                        {
                            if (!mat.IsInvertible)
                            {
                                continue;
                            }
                            g.MultiplyTransform(mat, MatrixOrder.Prepend);
                        }

                        var shape = ch as SwfShapeCharacter;
                        if (shape != null)
                        {
                            foreach (var el in shape.Elements)
                            {
                                if (el.Path == null || el.Path.PointCount == 0) continue;

                                if (el.Fill != null)
                                {
                                    if (el.Fill.Type == 0x00 || el.Fill.Type == 0x10 || el.Fill.Type == 0x12 || el.Fill.Type == 0x13)
                                    {
                                        Color c = effectiveCx.Apply(el.Fill.SolidColor, opacity);
                                        if (c.A > 0)
                                        {
                                            using (var brush = new SolidBrush(c))
                                            {
                                                g.FillPath(brush, el.Path);
                                            }
                                        }
                                    }
                                    else if (el.Fill.BitmapId != 0)
                                    {
                                        ISwfCharacter bmpChar;
                                        if (Dictionary.TryGetValue(el.Fill.BitmapId, out bmpChar) && bmpChar is SwfBitmapCharacter)
                                        {
                                            var b = ((SwfBitmapCharacter)bmpChar).Image;
                                            if (b != null && b.Width > 0 && b.Height > 0)
                                            {
                                                GraphicsState bmpState = g.Save();
                                                try
                                                {
                                                    g.SetClip(el.Path, CombineMode.Intersect);
                                                    SwfMatrix bm = el.Fill.BitmapMatrix;
                                                    if (bm != null)
                                                    {
                                                        float bSx = bm.ScaleX / 20.0f;
                                                        float bSk0 = bm.RotateSkew0 / 20.0f;
                                                        float bSk1 = bm.RotateSkew1 / 20.0f;
                                                        float bSy = bm.ScaleY / 20.0f;
                                                        float bDet = bSx * bSy - bSk0 * bSk1;
                                                        if (!float.IsNaN(bDet) && !float.IsInfinity(bDet) && Math.Abs(bDet) >= 1e-6f)
                                                        {
                                                            // Handle 1D scanline Clipped/Repeating Bitmap Fills (e.g. Wx1 or 1xH strips)
                                                            // where SWF clamps edge pixels across the entire polygon bounds
                                                            if (b.Height == 1 && Math.Abs(bSk0) < 1e-4f && Math.Abs(bSk1) < 1e-4f && bSx > 0)
                                                            {
                                                                RectangleF pb = el.Path.GetBounds();
                                                                var stripRect = new RectangleF(
                                                                    bm.TranslateX,
                                                                    pb.Y - 0.5f,
                                                                    b.Width * bSx,
                                                                    Math.Max(1.0f, pb.Height + 1.0f));
                                                                DrawBitmapWithColorTransform(g, b, stripRect, effectiveCx, opacity);
                                                            }
                                                            else if (b.Width == 1 && Math.Abs(bSk0) < 1e-4f && Math.Abs(bSk1) < 1e-4f && bSy > 0)
                                                            {
                                                                RectangleF pb = el.Path.GetBounds();
                                                                var stripRect = new RectangleF(
                                                                    pb.X - 0.5f,
                                                                    bm.TranslateY,
                                                                    Math.Max(1.0f, pb.Width + 1.0f),
                                                                    b.Height * bSy);
                                                                DrawBitmapWithColorTransform(g, b, stripRect, effectiveCx, opacity);
                                                            }
                                                            else
                                                            {
                                                                using (var bMat = new Matrix(bSx, bSk0, bSk1, bSy, bm.TranslateX, bm.TranslateY))
                                                                {
                                                                    if (bMat.IsInvertible)
                                                                    {
                                                                        g.MultiplyTransform(bMat, MatrixOrder.Prepend);
                                                                        DrawBitmapWithColorTransform(g, b, new RectangleF(0, 0, b.Width, b.Height), effectiveCx, opacity);
                                                                    }
                                                                }
                                                            }
                                                        }
                                                    }
                                                    else if (shape.Bounds.Width > 0.1f && shape.Bounds.Height > 0.1f)
                                                    {
                                                        DrawBitmapWithColorTransform(g, b, shape.Bounds, effectiveCx, opacity);
                                                    }
                                                }
                                                finally
                                                {
                                                    g.Restore(bmpState);
                                                }
                                            }
                                        }
                                    }
                                }

                                if (el.Line != null && el.Line.WidthPx > 0.0f && !float.IsNaN(el.Line.WidthPx))
                                {
                                    Color lc = effectiveCx.Apply(el.Line.Color, opacity);
                                    if (lc.A > 0)
                                    {
                                        using (var pen = new Pen(lc, el.Line.WidthPx))
                                        {
                                            pen.LineJoin = LineJoin.Round;
                                            pen.StartCap = LineCap.Round;
                                            pen.EndCap = LineCap.Round;
                                            g.DrawPath(pen, el.Path);
                                        }
                                    }
                                }
                            }
                        }
                        else if (ch is SwfTextCharacter)
                        {
                            var textChar = (SwfTextCharacter)ch;
                            GraphicsState textState = g.Save();
                            try
                            {
                                if (textChar.TextMatrix != null && IsFiniteMatrix(textChar.TextMatrix))
                                {
                                    using (var tMat = new Matrix(
                                        textChar.TextMatrix.ScaleX,
                                        textChar.TextMatrix.RotateSkew0,
                                        textChar.TextMatrix.RotateSkew1,
                                        textChar.TextMatrix.ScaleY,
                                        textChar.TextMatrix.TranslateX,
                                        textChar.TextMatrix.TranslateY))
                                    {
                                        if (tMat.IsInvertible)
                                        {
                                            g.MultiplyTransform(tMat, MatrixOrder.Prepend);
                                        }
                                    }
                                }

                                float penX = 0.0f;
                                float penY = 0.0f;
                                foreach (var rec in textChar.Records)
                                {
                                    if (rec.HasXOffset) penX = rec.XOffsetPx;
                                    if (rec.HasYOffset) penY = rec.YOffsetPx;

                                    ISwfCharacter fontObj;
                                    SwfFontCharacter font = null;
                                    if (Dictionary.TryGetValue(rec.FontId, out fontObj))
                                    {
                                        font = fontObj as SwfFontCharacter;
                                    }

                                    Color tc = effectiveCx.Apply(rec.TextColor, opacity);
                                    float glyphScale = (font != null && font.EmSquareSize > 0.1f)
                                        ? (rec.TextHeightTwips / font.EmSquareSize)
                                        : 0.0f;

                                    if (font != null && tc.A > 0 && glyphScale > 1e-4f)
                                    {
                                        using (var brush = new SolidBrush(tc))
                                        {
                                            foreach (var ge in rec.Glyphs)
                                            {
                                                if (ge.GlyphIndex >= 0 && ge.GlyphIndex < font.Glyphs.Count)
                                                {
                                                    GraphicsPath gp = font.Glyphs[ge.GlyphIndex];
                                                    if (gp != null && gp.PointCount > 0)
                                                    {
                                                        GraphicsState gState = g.Save();
                                                        try
                                                        {
                                                            g.TranslateTransform(penX, penY);
                                                            g.ScaleTransform(glyphScale, glyphScale);
                                                            g.FillPath(brush, gp);
                                                        }
                                                        finally
                                                        {
                                                            g.Restore(gState);
                                                        }
                                                    }
                                                }
                                                penX += ge.AdvanceTwips / 20.0f;
                                            }
                                        }
                                    }
                                    else
                                    {
                                        foreach (var ge in rec.Glyphs)
                                        {
                                            penX += ge.AdvanceTwips / 20.0f;
                                        }
                                    }
                                }
                            }
                            finally
                            {
                                g.Restore(textState);
                            }
                        }
                        else if (ch is SwfSpriteCharacter)
                        {
                            var sprite = (SwfSpriteCharacter)ch;
                            if (sprite.Frames.Count > 0)
                            {
                                int sFrame = tickCount % sprite.Frames.Count;
                                RenderDisplayList(g, sprite.Frames[sFrame], opacity, tickCount, effectiveCx);
                            }
                        }
                        else if (ch is SwfBitmapCharacter)
                        {
                            var bmpChar = (SwfBitmapCharacter)ch;
                            if (bmpChar.Image != null)
                            {
                                DrawBitmapWithColorTransform(
                                    g,
                                    bmpChar.Image,
                                    new RectangleF(0, 0, bmpChar.Image.Width, bmpChar.Image.Height),
                                    effectiveCx,
                                    opacity);
                            }
                        }
                    }
                    finally
                    {
                        g.Restore(itemState);
                    }
                }
            }
            finally
            {
                if (activeClipState != null)
                {
                    g.Restore(activeClipState);
                }
            }
        }

        public void Dispose()
        {
            foreach (var kv in Dictionary)
            {
                var shape = kv.Value as SwfShapeCharacter;
                if (shape != null)
                {
                    foreach (var el in shape.Elements)
                    {
                        if (el.Path != null) el.Path.Dispose();
                    }
                }
                var font = kv.Value as SwfFontCharacter;
                if (font != null)
                {
                    foreach (var gp in font.Glyphs)
                    {
                        if (gp != null) gp.Dispose();
                    }
                }
                var bmp = kv.Value as SwfBitmapCharacter;
                if (bmp != null && bmp.Image != null)
                {
                    bmp.Image.Dispose();
                }
            }
            Dictionary.Clear();
            Frames.Clear();
        }
    }

    public class SwfOverlaySlot : IDisposable
    {
        public const float MinScalePercent = 5.0f;
        public const float MaxScalePercent = 500.0f;

        public string SlotName { get; private set; }
        public bool Enabled { get; set; }
        public OverlayPositionPreset Preset { get; set; }
        public int CustomX { get; set; }
        public int CustomY { get; set; }
        public float ScalePercent { get; set; }
        public float OpacityPercent { get; set; }
        public bool PreserveAspectRatio { get; set; }
        public bool ClampToCanvas { get; set; }
        public bool Loop { get; set; }

        public event EventHandler AnimationCompleted;
        public int StaticHoldSeconds { get; set; }
        public bool AutoAdvanceEnabled { get; set; }

        private DateTime _loadTimeUtc = DateTime.UtcNow;
        private bool _completedFiredForCurrentItem;

        public ManagedSwfDocument Document { get; private set; }
        public RectangleF ActualRenderRect { get; private set; }
        public bool IsOutOfBounds { get; private set; }
        public string BoundsWarning { get; private set; }
        public int CurrentFrame { get; private set; }
        public int TickCounter { get; private set; }
        public string LastError { get; private set; }
        public bool IsFaulted { get; private set; }
        public int TotalRenderErrors { get; private set; }
        public bool IsCustomRenderSlot { get; set; }
        public float CustomBaseWidth { get; set; }
        public float CustomBaseHeight { get; set; }
        public bool IsLoaded { get { return Document != null || IsCustomRenderSlot; } }

        public void Unload()
        {
            lock (_sync)
            {
                if (Document != null)
                {
                    try { Document.Dispose(); } catch { }
                    Document = null;
                }
                CurrentFrame = 0;
                TickCounter = 0;
                _completedFiredForCurrentItem = false;
                ActualRenderRect = RectangleF.Empty;
                IsOutOfBounds = false;
                BoundsWarning = null;
                LastError = null;
                IsFaulted = false;
                _consecutiveFrameErrors = 0;
            }
            Logger.Info("SWF-" + SlotName.ToUpperInvariant(), "Slot unloaded: document cleared and disposed.");
        }

        private int _consecutiveFrameErrors;
        private bool _loggedOutOfBoundsForCurrentPosition;
        private readonly object _sync = new object();

        public SwfOverlaySlot(string slotName, OverlayPositionPreset defaultPreset)
        {
            SlotName = slotName;
            Preset = defaultPreset;
            Enabled = true;
            ScalePercent = 100.0f;
            OpacityPercent = 100.0f;
            PreserveAspectRatio = true;
            ClampToCanvas = false;
            Loop = true;
            StaticHoldSeconds = 10;
            AutoAdvanceEnabled = true;
        }

        public static float ValidateScalePercent(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return 100.0f;
            }
            return Math.Max(MinScalePercent, Math.Min(MaxScalePercent, value));
        }

        public void SetCustomPosition(int x, int y)
        {
            lock (_sync)
            {
                if (CustomX != x || CustomY != y || Preset != OverlayPositionPreset.Custom)
                {
                    CustomX = x;
                    CustomY = y;
                    Preset = OverlayPositionPreset.Custom;
                    _loggedOutOfBoundsForCurrentPosition = false;
                }
                UpdateActualRenderRectLocked(1920, 1080);
            }
        }

        public void SetCustomPositionAndScale(int x, int y, float scalePercent, int canvasWidth, int canvasHeight)
        {
            lock (_sync)
            {
                CustomX = x;
                CustomY = y;
                ScalePercent = ValidateScalePercent((float)Math.Round(scalePercent, 1));
                Preset = OverlayPositionPreset.Custom;
                _loggedOutOfBoundsForCurrentPosition = false;
                UpdateActualRenderRectLocked(canvasWidth, canvasHeight);
            }
        }

        public void UpdateActualRenderRect(int canvasWidth, int canvasHeight)
        {
            lock (_sync)
            {
                UpdateActualRenderRectLocked(canvasWidth, canvasHeight);
            }
        }

        public int TickerHeightCanvasPx
        {
            get { return _tickerHeightCanvasPx; }
            set { _tickerHeightCanvasPx = Math.Max(20, value); }
        }
        private int _tickerHeightCanvasPx = 100;

        public bool IsTickerSlot
        {
            get { return string.Equals(SlotName, "Ticker", StringComparison.OrdinalIgnoreCase); }
        }

        private void UpdateActualRenderRectLocked(int canvasWidth, int canvasHeight)
        {
            if (canvasWidth <= 0) canvasWidth = 1920;
            if (canvasHeight <= 0) canvasHeight = 1080;

            if (IsTickerSlot)
            {
                int tickerH = Math.Min(canvasHeight, TickerHeightCanvasPx);
                CustomX = 0;
                CustomY = Math.Max(0, canvasHeight - tickerH);
                ActualRenderRect = new RectangleF(0, CustomY, canvasWidth, tickerH);
                return;
            }

            ScalePercent = ValidateScalePercent(ScalePercent);
            float scale = ScalePercent / 100.0f;
            float stageW = CustomBaseWidth > 0 ? CustomBaseWidth : (Document != null ? Math.Max(1.0f, Document.StageBounds.Width) : 200.0f);
            float stageH = CustomBaseHeight > 0 ? CustomBaseHeight : (Document != null ? Math.Max(1.0f, Document.StageBounds.Height) : 100.0f);
            float maxAllowedW = canvasWidth * (MaxScalePercent / 100.0f);
            float maxAllowedH = canvasHeight * (MaxScalePercent / 100.0f);
            float drawW = Math.Max(1.0f, Math.Min(maxAllowedW, stageW * scale));
            float drawH = Math.Max(1.0f, Math.Min(maxAllowedH, stageH * scale));
            PointF pos = CalculatePosition(Preset, canvasWidth, canvasHeight, drawW, drawH, CustomX, CustomY);
            if (Preset != OverlayPositionPreset.Custom)
            {
                CustomX = (int)Math.Round(pos.X);
                CustomY = (int)Math.Round(pos.Y);
            }
            ActualRenderRect = new RectangleF(pos.X, pos.Y, drawW, drawH);
        }

        public Point GetPresetPixelPosition(OverlayPositionPreset preset, int canvasWidth, int canvasHeight)
        {
            lock (_sync)
            {
                float scale = ValidateScalePercent(ScalePercent) / 100.0f;
                float stageW = Document != null ? Document.StageBounds.Width : 200.0f;
                float stageH = Document != null ? Document.StageBounds.Height : 100.0f;
                float drawW = stageW * scale;
                float drawH = stageH * scale;
                PointF pt = CalculatePosition(preset, canvasWidth, canvasHeight, drawW, drawH, CustomX, CustomY);
                return new Point((int)Math.Round(pt.X), (int)Math.Round(pt.Y));
            }
        }

        public float ComputeFitToWidthScalePercent(int canvasWidth)
        {
            lock (_sync)
            {
                if (Document == null || Document.StageBounds.Width <= 1.0f || canvasWidth <= 0)
                {
                    return 100.0f;
                }
                float raw = (canvasWidth / Document.StageBounds.Width) * 100.0f;
                return ValidateScalePercent((float)Math.Round(raw, 1));
            }
        }

        public float ComputeFitToHeightScalePercent(int canvasHeight)
        {
            lock (_sync)
            {
                if (Document == null || Document.StageBounds.Height <= 1.0f || canvasHeight <= 0)
                {
                    return 100.0f;
                }
                float raw = (canvasHeight / Document.StageBounds.Height) * 100.0f;
                return ValidateScalePercent((float)Math.Round(raw, 1));
            }
        }

        public void ApplySensibleInitialScaleAndPosition(int canvasWidth, int canvasHeight)
        {
            lock (_sync)
            {
                if (Document == null || canvasWidth <= 0 || canvasHeight <= 0) return;

                if (IsTickerSlot)
                {
                    int tickerH = Math.Min(canvasHeight, TickerHeightCanvasPx);
                    Preset = OverlayPositionPreset.BottomCenter;
                    ScalePercent = 100.0f;
                    CustomX = 0;
                    CustomY = Math.Max(0, canvasHeight - tickerH);
                    ActualRenderRect = new RectangleF(0, CustomY, canvasWidth, tickerH);
                    _loggedOutOfBoundsForCurrentPosition = false;
                    return;
                }

                float stageW = Math.Max(1.0f, Document.StageBounds.Width);
                float stageH = Math.Max(1.0f, Document.StageBounds.Height);
                float chosenScale = 100.0f;

                if (string.Equals(SlotName, "Graphic", StringComparison.OrdinalIgnoreCase))
                {
                    // Keep corner/banner graphic <= 16% of canvas height by default
                    float maxGfxHeight = canvasHeight * 0.16f;
                    if (stageH > maxGfxHeight)
                    {
                        chosenScale = (maxGfxHeight / stageH) * 100.0f;
                    }
                }
                else if (string.Equals(SlotName, "Logo", StringComparison.OrdinalIgnoreCase))
                {
                    // Keep channel bug logo ~8% to 12% of canvas height
                    float maxLogoHeight = canvasHeight * 0.12f;
                    float minLogoHeight = canvasHeight * 0.08f;
                    if (stageH > maxLogoHeight)
                    {
                        chosenScale = (maxLogoHeight / stageH) * 100.0f;
                    }
                    else if (stageH < minLogoHeight)
                    {
                        chosenScale = (minLogoHeight / stageH) * 100.0f;
                    }
                }

                ScalePercent = ValidateScalePercent((float)Math.Round(chosenScale, 1));
                float scale = ScalePercent / 100.0f;
                float drawW = stageW * scale;
                float drawH = stageH * scale;
                PointF pos = CalculatePosition(Preset, canvasWidth, canvasHeight, drawW, drawH, CustomX, CustomY);
                CustomX = (int)Math.Round(pos.X);
                CustomY = (int)Math.Round(pos.Y);
                ActualRenderRect = new RectangleF(pos.X, pos.Y, drawW, drawH);
                _loggedOutOfBoundsForCurrentPosition = false;
            }
        }

        public bool LoadSwfSafe(string filePath)
        {
            try
            {
                Logger.Info("SWF-" + SlotName.ToUpperInvariant(), "Loading SWF asset: " + filePath);
                var doc = ManagedSwfDocument.Load(filePath);

                lock (_sync)
                {
                    if (Document != null)
                    {
                        Document.Dispose();
                    }
                    Document = doc;
                    CurrentFrame = 0;
                    TickCounter = 0;
                    _completedFiredForCurrentItem = false;
                    _loadTimeUtc = DateTime.UtcNow;
                    LastError = null;
                    IsFaulted = false;
                    _consecutiveFrameErrors = 0;
                    _loggedOutOfBoundsForCurrentPosition = false;
                }

                Logger.Info("SWF-" + SlotName.ToUpperInvariant(), string.Format(
                    "Loaded successfully: Version={0}, Stage={1}x{2}px, FPS={3:F1}, Frames={4}, Characters={5}",
                    doc.SwfVersion, (int)doc.StageBounds.Width, (int)doc.StageBounds.Height,
                    doc.FrameRate, doc.TotalFrames, doc.Dictionary.Count));

                if (doc.HasActionScript)
                {
                    Logger.Warn("SWF-" + SlotName.ToUpperInvariant(),
                        "SWF contains ActionScript tags (DoAction/DoABC). Timeline/DisplayList vector animations are active.");
                }

                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                Logger.Error("SWF-" + SlotName.ToUpperInvariant(),
                    "Failed to load SWF '" + filePath + "'. Keeping previous state / continuing safely.", ex);
                return false;
            }
        }

        public void AdvanceAndRender(Graphics g, int canvasWidth, int canvasHeight)
        {
            AdvanceAndRender(g, canvasWidth, canvasHeight, null);
        }

        public void AdvanceAndRender(Graphics g, int canvasWidth, int canvasHeight, RectangleF? clipRegion)
        {
            lock (_sync)
            {
                if (!Enabled || IsFaulted || Document == null || Document.TotalFrames == 0) return;
                if (canvasWidth <= 0 || canvasHeight <= 0) return;

                try
                {
                    float opacity = Math.Max(0.0f, Math.Min(1.0f, OpacityPercent / 100.0f));
                    RectangleF destRect;

                    if (IsTickerSlot)
                    {
                        int tickerH = Math.Min(canvasHeight, TickerHeightCanvasPx);
                        CustomX = 0;
                        CustomY = Math.Max(0, canvasHeight - tickerH);
                        ScalePercent = 100.0f;
                        IsOutOfBounds = false;
                        BoundsWarning = null;
                        destRect = new RectangleF(0, CustomY, canvasWidth, tickerH);
                        ActualRenderRect = destRect;
                    }
                    else
                    {
                        ScalePercent = ValidateScalePercent(ScalePercent);
                        float scale = ScalePercent / 100.0f;

                        // Preserve aspect ratio and guard against unreasonable dimensions
                        float maxAllowedW = canvasWidth * (MaxScalePercent / 100.0f);
                        float maxAllowedH = canvasHeight * (MaxScalePercent / 100.0f);
                        float drawW = Math.Max(1.0f, Math.Min(maxAllowedW, Document.StageBounds.Width * scale));
                        float drawH = Math.Max(1.0f, Math.Min(maxAllowedH, Document.StageBounds.Height * scale));

                        PointF pos = CalculatePosition(Preset, canvasWidth, canvasHeight, drawW, drawH, CustomX, CustomY);
                        float renderX = pos.X;
                        float renderY = pos.Y;

                        if (Preset != OverlayPositionPreset.Custom)
                        {
                            CustomX = (int)Math.Round(pos.X);
                            CustomY = (int)Math.Round(pos.Y);
                        }
                        else
                        {
                            renderX = CustomX;
                            renderY = CustomY;
                        }

                        // Prevent overflow outside the main broadcast frame
                        renderX = Math.Max(0.0f, Math.Min(Math.Max(0.0f, canvasWidth - drawW), renderX));
                        renderY = Math.Max(0.0f, Math.Min(Math.Max(0.0f, canvasHeight - drawH), renderY));
                        IsOutOfBounds = false;
                        BoundsWarning = null;

                        destRect = new RectangleF(renderX, renderY, drawW, drawH);
                        ActualRenderRect = destRect;
                    }

                    RectangleF effectiveClip = clipRegion.HasValue && clipRegion.Value.Width > 0 && clipRegion.Value.Height > 0
                        ? RectangleF.Intersect(new RectangleF(0, 0, canvasWidth, canvasHeight), clipRegion.Value)
                        : new RectangleF(0, 0, canvasWidth, canvasHeight);

                    GraphicsState clipState = g.Save();
                    try
                    {
                        g.SetClip(effectiveClip, CombineMode.Intersect);
                        Document.RenderFrame(g, CurrentFrame, destRect, opacity, TickCounter);
                    }
                    finally
                    {
                        g.Restore(clipState);
                    }
                    _consecutiveFrameErrors = 0;

                    TickCounter++;
                    if (Document.TotalFrames > 1)
                    {
                        if (CurrentFrame + 1 < Document.TotalFrames)
                        {
                            CurrentFrame++;
                        }
                        else
                        {
                            if (AutoAdvanceEnabled && !_completedFiredForCurrentItem)
                            {
                                _completedFiredForCurrentItem = true;
                                RaiseAnimationCompletedSafe();
                            }

                            if (Loop)
                            {
                                CurrentFrame = 0;
                            }
                        }
                    }
                    else
                    {
                        // Fallback for single-frame SWFs or static banners (TotalFrames <= 1)
                        if (AutoAdvanceEnabled && !_completedFiredForCurrentItem)
                        {
                            if ((DateTime.UtcNow - _loadTimeUtc).TotalSeconds >= StaticHoldSeconds)
                            {
                                _completedFiredForCurrentItem = true;
                                Logger.Info("SWF-" + SlotName.ToUpperInvariant(),
                                    string.Format("Single-frame static SWF '{0}' completed hold duration of {1}s; advancing to next file.",
                                    Document.FilePath, StaticHoldSeconds));
                                RaiseAnimationCompletedSafe();
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    TotalRenderErrors++;
                    _consecutiveFrameErrors++;
                    LastError = ex.Message;

                    Logger.Error("SWF-" + SlotName.ToUpperInvariant(), string.Format(
                        "Runtime rendering error in '{0}' at Frame={1}/{2} (Tick={3}, Preset={4}, Pos=({5},{6}), Scale={7:F1}%, Opacity={8}%, ConsecutiveErrors={9})",
                        Document != null ? Document.FilePath : "null",
                        CurrentFrame,
                        Document != null ? Document.TotalFrames : 0,
                        TickCounter,
                        Preset,
                        CustomX,
                        CustomY,
                        ScalePercent,
                        OpacityPercent,
                        _consecutiveFrameErrors), ex);

                    // Advance past the problematic frame rather than freezing on it
                    TickCounter++;
                    if (Document != null && Document.TotalFrames > 0)
                    {
                        CurrentFrame = (CurrentFrame + 1) % Document.TotalFrames;
                    }

                    // Only trip per-document fault breaker after 10 consecutive frame failures,
                    // without modifying the operator's Enabled flag so loading a new SWF always works.
                    if (_consecutiveFrameErrors >= 10)
                    {
                        IsFaulted = true;
                        Logger.Error("SWF-" + SlotName.ToUpperInvariant(),
                            "Document exceeded 10 consecutive frame failures; marking current document faulted until a new SWF is loaded.");
                    }
                }
            }
        }

        private static PointF CalculatePosition(
            OverlayPositionPreset preset,
            int canvasW,
            int canvasH,
            float itemW,
            float itemH,
            int customX,
            int customY)
        {
            const float margin = 24.0f;
            float reservedBandH = Math.Max(80.0f, (float)Math.Round(canvasH * (120.0f / 1080.0f)));
            switch (preset)
            {
                case OverlayPositionPreset.TopLeft:
                    return new PointF(margin, margin);
                case OverlayPositionPreset.TopCenter:
                    return new PointF((canvasW - itemW) / 2.0f, margin);
                case OverlayPositionPreset.TopRight:
                    return new PointF(canvasW - itemW - margin, margin);
                case OverlayPositionPreset.CenterLeft:
                    return new PointF(margin, (canvasH - itemH) / 2.0f);
                case OverlayPositionPreset.Center:
                    return new PointF((canvasW - itemW) / 2.0f, (canvasH - itemH) / 2.0f);
                case OverlayPositionPreset.CenterRight:
                    return new PointF(canvasW - itemW - margin, (canvasH - itemH) / 2.0f);
                case OverlayPositionPreset.BottomLeft:
                    return new PointF(margin, canvasH - reservedBandH - itemH - 16.0f);
                case OverlayPositionPreset.BottomCenter:
                    return new PointF((canvasW - itemW) / 2.0f, (canvasH - reservedBandH) + Math.Max(0.0f, (reservedBandH - itemH) / 2.0f));
                case OverlayPositionPreset.BottomRight:
                    return new PointF(canvasW - itemW - margin, canvasH - reservedBandH - itemH - 16.0f);
                case OverlayPositionPreset.Custom:
                default:
                    return new PointF(customX, customY);
            }
        }

        private void RaiseAnimationCompletedSafe()
        {
            var handler = AnimationCompleted;
            if (handler != null)
            {
                try
                {
                    handler(this, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    Logger.Error("SWF-" + SlotName.ToUpperInvariant(), "Error in AnimationCompleted event: " + ex.Message, ex);
                }
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (Document != null)
                {
                    Document.Dispose();
                    Document = null;
                }
            }
        }
    }
}
