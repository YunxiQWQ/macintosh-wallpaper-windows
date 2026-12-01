using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace MacintoshWallpaper
{
    public class SceneAsset
    {
        public string Name;
        public int Width;
        public int Height;
        public byte[] Pixels; // 0 = white/bg, 255 = black/fg
    }

    public class SpriteAsset
    {
        public string Name;
        public int Width;
        public int Height;
        public List<byte[]> Frames; // bit0 = opaque, bit1 = black
    }

    public class CursorAsset
    {
        public string Name;
        public int HotX;
        public int HotY;
        public List<byte[]> Frames; // 16x16, bit0 = opaque, bit1 = black
    }

    public class GlyphInfo
    {
        public int Advance;
        public int Height;
        public byte[] Bitmap; // 0 or 1
    }

    public class FontAsset
    {
        public string Name;
        public Dictionary<char, GlyphInfo> Glyphs = new Dictionary<char, GlyphInfo>();
    }

    public class AssetBundle
    {
        public List<SceneAsset> Scenes = new List<SceneAsset>();
        public Dictionary<string, SceneAsset> SceneByName = new Dictionary<string, SceneAsset>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, SpriteAsset> Sprites = new Dictionary<string, SpriteAsset>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, CursorAsset> Cursors = new Dictionary<string, CursorAsset>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, FontAsset> Fonts = new Dictionary<string, FontAsset>(StringComparer.OrdinalIgnoreCase);

        public static AssetBundle Load()
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Macintosh.Bin");
            if (stream == null)
            {
                string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "macintosh.bin");
                if (!File.Exists(localPath))
                    localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "assets", "macintosh.bin");
                stream = File.OpenRead(localPath);
            }

            using (stream)
            using (BinaryReader br = new BinaryReader(stream))
            {
                byte[] magic = br.ReadBytes(8);
                if (magic.Length < 8 || magic[0] != 'M' || magic[1] != 'A' || magic[2] != 'C')
                    throw new InvalidDataException("Invalid macintosh.bin asset header.");

                AssetBundle bundle = new AssetBundle();

                int sceneCount = (int)br.ReadUInt32();
                for (int i = 0; i < sceneCount; i++)
                {
                    int nameLen = br.ReadUInt16();
                    int w = (int)br.ReadUInt32();
                    int h = (int)br.ReadUInt32();
                    string name = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                    int dataLen = (int)br.ReadUInt32();
                    byte[] packed = br.ReadBytes(dataLen);

                    byte[] unpacked = new byte[w * h];
                    int total = w * h;
                    for (int p = 0; p < total; p++)
                    {
                        bool bit = ((packed[p >> 3] >> (p & 7)) & 1) != 0;
                        unpacked[p] = bit ? (byte)255 : (byte)0;
                    }

                    SceneAsset sa = new SceneAsset { Name = name, Width = w, Height = h, Pixels = unpacked };
                    bundle.Scenes.Add(sa);
                    bundle.SceneByName[name] = sa;
                }

                int spriteCount = (int)br.ReadUInt32();
                for (int i = 0; i < spriteCount; i++)
                {
                    int nameLen = br.ReadUInt16();
                    int fw = (int)br.ReadUInt32();
                    int fh = (int)br.ReadUInt32();
                    int nf = (int)br.ReadUInt32();
                    string name = Encoding.UTF8.GetString(br.ReadBytes(nameLen));

                    SpriteAsset sp = new SpriteAsset
                    {
                        Name = name,
                        Width = fw,
                        Height = fh,
                        Frames = new List<byte[]>(nf)
                    };
                    for (int f = 0; f < nf; f++)
                        sp.Frames.Add(br.ReadBytes(fw * fh));

                    bundle.Sprites[name] = sp;
                }

                int cursorCount = (int)br.ReadUInt32();
                for (int i = 0; i < cursorCount; i++)
                {
                    int nameLen = br.ReadUInt16();
                    int hx = br.ReadInt16();
                    int hy = br.ReadInt16();
                    int nf = (int)br.ReadUInt32();
                    string name = Encoding.UTF8.GetString(br.ReadBytes(nameLen));

                    CursorAsset cur = new CursorAsset
                    {
                        Name = name,
                        HotX = hx,
                        HotY = hy,
                        Frames = new List<byte[]>(nf)
                    };
                    for (int f = 0; f < nf; f++)
                        cur.Frames.Add(br.ReadBytes(256));

                    bundle.Cursors[name] = cur;
                }

                int fontCount = (int)br.ReadUInt32();
                for (int i = 0; i < fontCount; i++)
                {
                    int nameLen = br.ReadUInt16();
                    int glyphCount = (int)br.ReadUInt32();
                    string name = Encoding.UTF8.GetString(br.ReadBytes(nameLen));

                    FontAsset font = new FontAsset { Name = name };
                    for (int g = 0; g < glyphCount; g++)
                    {
                        char ch = (char)br.ReadUInt16();
                        int gw = br.ReadByte();
                        int gh = br.ReadByte();
                        byte[] gbmp = br.ReadBytes(gw * gh);
                        font.Glyphs[ch] = new GlyphInfo { Advance = gw, Height = gh, Bitmap = gbmp };
                    }
                    bundle.Fonts[name] = font;
                }

                return bundle;
            }
        }
    }

    public unsafe class MacCanvas
    {
        public const int Width = 512;
        public const int Height = 342;
        public readonly byte[] Buffer = new byte[Width * Height];
        public ulong ContentHash = 1;

        public void RecomputeHash()
        {
            // Ultra-fast 64-bit FNV-1a over 21,888 ulongs (~6 microseconds, zero allocations)
            ulong h = 14695981039346656037UL;
            fixed (byte* ptr = Buffer)
            {
                ulong* u = (ulong*)ptr;
                int count = (Width * Height) >> 3;
                for (int i = 0; i < count; i++)
                {
                    h ^= u[i];
                    h *= 1099511628211UL;
                }
            }
            if (h == 0) h = 1;
            ContentHash = h;
        }

        public void CopyScene(SceneAsset scene)
        {
            Array.Copy(scene.Pixels, Buffer, Buffer.Length);
        }

        public void FillRect(int x, int y, int w, int h, bool black)
        {
            byte val = black ? (byte)255 : (byte)0;
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(Width, x + w);
            int y1 = Math.Min(Height, y + h);
            for (int py = y0; py < y1; py++)
            {
                int row = py * Width;
                for (int px = x0; px < x1; px++)
                    Buffer[row + px] = val;
            }
        }

        public void InvertRect(int x, int y, int w, int h)
        {
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(Width, x + w);
            int y1 = Math.Min(Height, y + h);
            for (int py = y0; py < y1; py++)
            {
                int row = py * Width;
                for (int px = x0; px < x1; px++)
                    Buffer[row + px] = Buffer[row + px] > 128 ? (byte)0 : (byte)255;
            }
        }

        public void DrawSprite(SpriteAsset sprite, int frameIndex, int dstX, int dstY, bool centered = false)
        {
            if (sprite == null || sprite.Frames.Count == 0) return;
            int idx = ((frameIndex % sprite.Frames.Count) + sprite.Frames.Count) % sprite.Frames.Count;
            byte[] frame = sprite.Frames[idx];
            int sw = sprite.Width;
            int sh = sprite.Height;
            int ox = centered ? dstX - sw / 2 : dstX;
            int oy = centered ? dstY - sh / 2 : dstY;

            for (int sy = 0; sy < sh; sy++)
            {
                int py = oy + sy;
                if (py < 0 || py >= Height) continue;
                int srow = sy * sw;
                int drow = py * Width;
                for (int sx = 0; sx < sw; sx++)
                {
                    int px = ox + sx;
                    if (px < 0 || px >= Width) continue;
                    byte code = frame[srow + sx];
                    if ((code & 1) != 0)
                    {
                        Buffer[drow + px] = (code & 2) != 0 ? (byte)255 : (byte)0;
                    }
                }
            }
        }

        public void DrawCursor(CursorAsset cursor, int frameIndex, float x, float y)
        {
            if (cursor == null || cursor.Frames.Count == 0) return;
            int idx = ((frameIndex % cursor.Frames.Count) + cursor.Frames.Count) % cursor.Frames.Count;
            byte[] frame = cursor.Frames[idx];
            int ox = (int)Math.Round(x) - cursor.HotX;
            int oy = (int)Math.Round(y) - cursor.HotY;

            for (int sy = 0; sy < 16; sy++)
            {
                int py = oy + sy;
                if (py < 0 || py >= Height) continue;
                int srow = sy * 16;
                int drow = py * Width;
                for (int sx = 0; sx < 16; sx++)
                {
                    int px = ox + sx;
                    if (px < 0 || px >= Width) continue;
                    byte code = frame[srow + sx];
                    if ((code & 1) != 0)
                        Buffer[drow + px] = (code & 2) != 0 ? (byte)255 : (byte)0;
                }
            }
        }

        public int MeasureText(FontAsset font, string text)
        {
            if (font == null || string.IsNullOrEmpty(text)) return 0;
            int w = 0;
            foreach (char c in text)
            {
                GlyphInfo g;
                if (font.Glyphs.TryGetValue(c, out g))
                    w += g.Advance;
                else
                    w += 4;
            }
            return w;
        }

        public void DrawText(FontAsset font, string text, int x, int y, bool centered = false)
        {
            if (font == null || string.IsNullOrEmpty(text)) return;
            int cx = centered ? x - MeasureText(font, text) / 2 : x;
            int cy = centered ? y - 6 : y;
            foreach (char c in text)
            {
                GlyphInfo g;
                if (!font.Glyphs.TryGetValue(c, out g))
                {
                    cx += 4;
                    continue;
                }
                for (int gy = 0; gy < g.Height; gy++)
                {
                    int py = cy + gy;
                    if (py < 0 || py >= Height) continue;
                    int grow = gy * g.Advance;
                    int drow = py * Width;
                    for (int gx = 0; gx < g.Advance; gx++)
                    {
                        int px = cx + gx;
                        if (px < 0 || px >= Width) continue;
                        if (g.Bitmap[grow + gx] != 0)
                            Buffer[drow + px] = 255;
                    }
                }
                cx += g.Advance;
            }
        }
    }
}
