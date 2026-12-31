using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Warhammer40kMod.Common.Chapters;

internal static partial class BroodArt
{
    // Razorback. The forebody is a hollow skull with an exposed feeding
    // arc. Each shell overlaps the section aft of it. The unlit edge of a
    // plate is part of its shape, so the silhouette reads in daytime too.
    private const int HullWidth = 288, HullHeight = 84;
    private static Texture2D _hull, _lanterns;

    internal static void ReleaseHull()
    {
        var hull = _hull;
        var lights = _lanterns;
        _hull = _lanterns = null;
        if (hull != null || lights != null)
            Main.QueueMainThreadAction(() => { hull?.Dispose(); lights?.Dispose(); });
    }

    // The two small pixel layers are painted once on the draw thread. No
    // SpriteBatch state changes, per-frame texture creation, or disk cache.
    private sealed class Shell
    {
        private readonly Color[] _skin = new Color[HullWidth * HullHeight];
        private readonly Color[] _light = new Color[HullWidth * HullHeight];
        private readonly Color _rim = new(239, 207, 171), _horn = new(191, 147, 139),
            _cut = new(125, 78, 105), _shade = new(69, 37, 81), _black = new(23, 12, 39),
            _shell = new(73, 32, 96), _plum = new(119, 54, 131), _edge = new(176, 84, 144),
            _organ = new(138, 29, 85), _vein = new(214, 65, 130);

        private void Span(Color c, int x, int y, int width)
        {
            if ((uint)y >= HullHeight || width <= 0) return;
            int end = Math.Min(HullWidth, x + width);
            for (int xx = Math.Max(0, x); xx < end; xx++)
            {
                int i = y * HullWidth + xx;
                _skin[i] = c;
                _light[i] = Color.Transparent;
            }
        }

        // Fill two-sided, possibly concave plates on the logical pixel grid.
        private void P(Color color, params int[] xy)
        {
            int top = HullHeight, bot = -1;
            for (int i = 1; i < xy.Length; i += 2)
            {
                top = Math.Min(top, xy[i]);
                bot = Math.Max(bot, xy[i]);
            }
            Span<float> hits = stackalloc float[xy.Length / 2];
            for (int y = top; y < bot; y++)
            {
                int count = 0;
                for (int i = 0, j = xy.Length - 2; i < xy.Length; j = i, i += 2)
                {
                    int a = xy[i + 1], z = xy[j + 1];
                    if ((a <= y) == (z <= y)) continue;
                    float x = xy[i] + (xy[j] - xy[i]) * ((y + .5f - a) / (z - a));
                    int at = count++;
                    while (at > 0 && hits[at - 1] > x) { hits[at] = hits[at - 1]; at--; }
                    hits[at] = x;
                }
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int x = (int)MathF.Round(hits[i]);
                    Span(color, x, y, (int)MathF.Round(hits[i+1]) - x);
                }
            }
        }

        private void Glow(int x, int y, int width, Color tint)
        {
            Span(_vein, x, y, width);
            for (int u = x; u < x + width; u++) _light[y * HullWidth + u] = tint;
        }

        // Curved, backswept dorsal blades in three steps of shell, bone and rim.
        private void Spine(int x, int y, int w, int height)
        {
            int t = y - height, e = x + w;
            P(_black, x,y, x+6,t+9, x+w/2,t+3, e,t, e-9,t+6, e-16,t+14, e-19,y, e-18,y+5, x-3,y+6);
            P(_cut, x+2,y, x+7,t+10, x+w/2,t+5, e-6,t+2, e-19,t+13, e-21,y, x+4,y+2);
            P(_horn, x+3,y-2, x+8,t+10, x+w/2,t+5, e-6,t+2, x+16,t+12, x+11,y-5);
            P(_rim, x+6,t+14, x+9,t+9, x+w/2,t+5, e-8,t+3, x+17,t+9);
        }

        private void Plate(int x, int y, int w, int height)
        {
            int e = x + w, b = y + height, m = x + w/2;
            P(_black, x-4,b+6, x,y+11, x+9,y+4, m,y, e-6,y+3, e+4,y+9, e-3,y+9,
                e+6,y+16, e-1,y+15, e+3,b+3, m+1,b-3, x+7,b+1);
            P(_cut, x-1,b+2, x+2,y+12, x+10,y+6, m,y+2, e-7,y+4, e,y+8, e-9,y+7, e+1,y+14,
                e-6,y+13, e,b, m,b-5, x+10,b-2);
            P(_horn, x+1,b-1, x+4,y+11, x+11,y+6, m,y+2, e-7,y+4, e-1,y+8, m+4,y+7,
                m+10,y+11, m+1,y+10, x+16,b-7, x+9,b-5);
            P(_rim, x+3,y+15, x+9,y+7, m,y+2, e-7,y+4, m+3,y+4, x+14,y+8);
            P(_shade, x+4,b-2, x+10,b-8, m,b-11, m+8,b-9, m,b-7, x+13,b-6);
            P(_black, x+10,b-4, x+16,b-9, m+3,b-9, m-3,b-6);
            P(_shell, e-13,y+12, e-7,y+14, e-1,b, e-10,b-4);
            Span(_rim, x+7, y+12, 2);
            Span(_shade, m-1, y+6, 2);
            Span(_cut, m-4, y+8, 2);
        }

        private void Gill(int x, int y, int length)
        {
            int b = y + length;
            P(_black, x,y, x+14,y-1, x+10,y+6, x+11,b-4, x+16,b+3, x+7,b, x+1,b-6, x-2,y+4);
            P(_shell, x+1,y+1, x+10,y+1, x+7,y+6, x+9,b-3, x+12,b, x+4,b-5);
            P(_plum, x+1,y+2, x+6,y+2, x+4,y+7, x+7,b-4, x+3,b-7);
            P(_organ, x+9,y+6, x+15,y+2, x+13,b-6, x+12,b-4, x+10,b-7);
            Span(_edge, x+3, y+3, 2);
            Glow(x+11, y+6, 2, new Color(217, 50, 123));
            Glow(x+11, y+7, 1, new Color(255, 133, 164));
        }

        private void PaintBody()
        {
            // Long forked caudal hook. Its negative space keeps the fleet
            // facing the same way as the smaller escorts.
            P(_black, 184,27, 224,23, 242,29, 257,28, 267,17, 281,12, 287,12, 275,19,
                271,27, 260,37, 273,35, 285,29, 282,36, 267,45, 259,46, 272,53, 281,61,
                268,57, 252,54, 239,48, 220,46, 190,58);
            P(_shell, 206,31, 240,32, 256,30, 269,19, 279,15, 271,21, 267,29, 254,39, 273,37,
                282,33, 266,43, 250,44, 271,55, 251,51, 239,45, 218,43, 196,50);
            P(_plum, 227,34, 249,32, 259,30, 270,20, 275,18, 262,31, 249,37, 237,36);
            P(_edge, 253,40, 272,37, 280,34, 270,40);
            P(_cut, 231,43, 251,46, 262,51, 249,49);
            P(_black, 29,38, 51,21, 86,14, 132,14, 181,18, 223,27, 234,44, 209,51,
                188,53, 162,62, 144,65, 112,66, 80,63, 57,53, 32,53);
            P(_shell, 33,39, 67,24, 123,22, 180,25, 212,32, 225,41, 205,47, 182,48,
                158,56, 145,61, 112,63, 85,59, 56,48);
            P(_organ, 52,38, 123,27, 185,36, 214,40, 174,48, 132,60, 91,58, 76,51);
            // Far row of blades.
            Spine(49,32,39,24);
            Spine(85,24,47,24);
            Spine(129,23,50,22);
            Spine(167,26,46,21);
            Spine(198,32,42,19);
            for (int j=0; j<12; j++)
            {
                int x = 56 + 14*j;
                int y = 42 - (int)(.002f * (x-118) * (x-118));
                Gill(x,y,19 - Math.Abs(j-5));
            }
            Plate(206,23,42,17);
            Plate(177,19,46,20);
            Plate(146,14,48,24);
            Plate(114,10,51,27);
            Plate(81,12,51,27);
            Plate(52,17,48,24);
            // The brightest vent is centered on the descending spore column.
            P(_black, 123,50, 130,44, 144,42, 156,46, 161,52, 155,62, 146,68, 137,68, 127,63);
            P(_plum, 126,51, 132,46, 145,44, 155,48, 158,53, 152,60, 145,65, 137,65, 130,60);
            P(_black, 130,51, 141,47, 150,48, 156,53, 146,63, 137,62, 131,58);
            P(_organ, 133,52, 142,48, 150,50, 153,54, 145,61, 138,60);
            for (int i=0;i<7;i++)
                Glow(137+Math.Abs(3-i), 51+i, 12-2*Math.Abs(3-i), i==3 ? BoneBright : new Color(249,74,133));
            P(_horn, 124,45, 128,43, 129,53, 135,63, 126,57);
            P(_rim, 125,46, 127,45, 128,56, 126,52);
            P(_horn, 155,46, 161,43, 160,54, 151,64, 156,54);
        }

        private void PaintSkull()
        {
            // Hooks, low jaw, recurve and the dark gap between the jaws.
            P(_black, 14,45, 26,35, 65,31, 81,38, 83,54, 74,60, 61,61, 48,72, 35,76, 22,75,
                15,70, 10,59, 21,65, 29,65, 42,56, 29,50, 19,54, 10,57, 5,57);
            P(_organ, 28,47, 51,40, 73,44, 66,53, 43,68, 30,71, 19,67, 30,67, 50,54);
            P(_shade, 12,62, 21,69, 38,68, 53,56, 61,57, 47,70, 31,75, 20,73);
            P(_horn, 15,66, 23,71, 39,69, 51,61, 45,68, 32,73, 22,73);
            P(_rim, 21,71, 31,72, 39,70, 32,73, 24,73);
            for (int i=0; i<7; i++)
            {
                int x = 14 + i*5, y = 51 - (i < 4 ? i : 6-i);
                int tip = y + (i%3==0 ? 10 : 6);
                P(_cut, x,y, x+5,y-1, x+3,tip-3, x+5,tip+2, x+1,tip-2);
                P(_rim, x,y, x+3,y, x+2,tip-2);
            }
            for (int i=0; i<5; i++)
            {
                int x = 22 + 5*i, y = 68 - i*i/3;
                P(_horn, x,y, x+1,y-7+(i%2)*2, x+4,y-1);
            }
            // Mask, nasal spur and blade-shaped eye sockets.
            P(_black, 0,56, 9,36, 19,28, 27,16, 40,9, 35,21, 58,18, 83,24, 76,39,
                61,44, 56,55, 57,65, 46,57, 39,49, 26,48, 9,54, 4,60);
            P(_cut, 3,53, 12,36, 22,28, 28,17, 37,12, 31,23, 52,21, 73,26, 59,39,
                52,53, 54,61, 45,52, 40,47, 26,46, 10,52, 5,56);
            P(_horn, 4,52, 14,34, 23,28, 30,17, 34,15, 29,25, 50,21, 62,24, 46,31, 34,39,
                18,44, 10,50, 13,42);
            P(_rim, 6,49, 13,35, 23,28, 29,18, 33,16, 26,28, 32,27, 20,33, 11,42);
            P(_rim, 27,28, 39,23, 50,22, 39,26, 29,32);
            P(_black, 8,48, 12,43, 12,47, 10,50);
            P(_black, 17,44, 26,35, 38,31, 47,31, 41,40, 29,43);
            P(_organ, 22,41, 29,35, 41,33, 36,39);
            Glow(26,38,7, new Color(255,144,40));
            Glow(28,37,9, new Color(251,201,79));
            Glow(31,36,6, new Color(255,233,159));
            Span(_black,32,36,2);
            Span(_black,32,37,2);
            Span(_black,32,38,2);
            P(_shade, 42,43, 52,32, 67,27, 53,40, 49,51, 53,57);
            // Lateral raking spurs with large gaps between them.
            P(_black, 46,46, 57,28, 69,21, 96,16, 82,24, 75,32, 70,43, 66,53, 69,67, 62,63, 54,52);
            P(_cut, 49,45, 59,29, 70,22, 88,18, 73,31, 67,42, 64,53, 67,63, 59,57);
            P(_horn, 51,44, 60,29, 71,22, 85,19, 67,32, 60,46, 61,53, 65,61, 58,54);
            P(_rim, 52,43, 60,29, 71,22, 82,20, 68,27, 58,38);
            P(_shade, 54,44, 59,38, 58,46, 61,53);
            for (int j=0;j<3;j++)
            {
                int x=70+j*6, y=39-j;
                P(_black, x,y+4, x+6,y, x+4,y+8, x+1,y+11);
                Glow(x+2,y+5,2,BioPulse);
            }
        }

        // Upsample on the logical grid once. Even when the sky pass is
        // bilinear the outermost pixels retain the shape of the ink line.
        private Texture2D Texture(Color[] pixels)
        {
            const int scale = 3, stride = HullWidth * scale;
            var tex = new Texture2D(Main.instance.GraphicsDevice, stride, HullHeight * scale);
            var big = new Color[stride * HullHeight * scale];
            for (int y=0; y<HullHeight*scale; y++)
                for (int x=0; x<stride; x++)
                    big[y*stride+x] = pixels[(y/scale)*HullWidth+x/scale];
            tex.SetData(big);
            return tex;
        }

        internal void Build()
        {
            PaintBody();
            PaintSkull();
            _hull = Texture(_skin);
            _lanterns = Texture(_light);
        }
    }

    private static Vector2 DrawBioMothership(SpriteBatch b, int w, int h, in ChapterScene s,
        float presence, float threat, bool reduced, float flash)
    {
        if (_hull == null || _hull.IsDisposed || _lanterns == null || _lanterns.IsDisposed)
        {
            ReleaseHull();
            new Shell().Build();
        }
        float t = s.Age;
        float breath = MathF.Sin(t * .026f);
        float unit = Math.Clamp(MathF.Min(w * .79f / HullWidth, h * .392f / HullHeight), 1.9f, 7f);
        float attack = s.Phase == Act.Duel ? Smooth(Clamp01(s.Tick / 78f)) : 0;
        float entry = 1f - Clamp01(presence);
        float drift = Math.Clamp((s.Center.X - Main.screenPosition.X - w * .5f) * .05f, -45, 45);
        float x = Snap2(w * .536f - HullWidth * unit * .5f + MathF.Sin(t * .006f)*12 + drift + w * .32f * entry);
        float y = Snap2(h * (.018f - .47f * entry - .096f * attack) + 5*breath);
        float density = Clamp01(presence * 1.6f) * s.Fade;
        float k = density * (1f - .35f * attack);
        float surge = s.Phase == Act.Descent ? Math.Max(0, 1 - Math.Abs(s.Tick - 216) / 146f) : 0;
        var tint = Color.Lerp(new Color(235,205,235), new Color(165,124,173), attack);
        var rect = new Rectangle((int)x,(int)y,(int)(unit * HullWidth),(int)(unit * HullHeight));
        if (rect.Bottom < -75 || k < .02f) return default;
        // Connect every tail segment to the previous one. The filament bends
        // travel from root to tip, with a second wave following its wake.
        int arms = reduced ? 5 : 9;
        for (int i=0; i<arms; i++)
        {
            int strand = reduced ? i * 2 : i;
            float sx = x + unit * (69 + 21 * strand);
            float sy = y + unit * (strand < 3 ? 50 : strand < 6 ? 46 : 37);
            float length = unit * (strand is 2 or 5 ? 36 : 23 + (strand*5 % 12));
            int count = reduced ? 10 : 16;
            float phase = t * .029f + strand * 2.37f;
            for (int pass=0; pass<2; pass++)
            {
                var last = new Vector2(sx,sy);
                for (int j=1; j<=count; j++)
                {
                    float q = j / (float)count;
                    float curve = MathF.Sin(phase - q * 6.3f) * q;
                    var next = new Vector2(Snap2(sx + unit * (q*q*(strand % 3 == 0 ? 21 : 13) + 6.5f*curve)),
                        Snap2(sy + length * q + unit * q * MathF.Cos(phase*.65f - 5*q)*3));
                    float radius = Math.Max(1, MathF.Round(unit * (1-q) * (strand%3 == 0 ? 3.3f : 2.2f)));
                    Color color = pass == 0 ? Ink : j==count-2 ? SporeHot : j%4 == 1 ? ChitinMid : ChitinDeep;
                    if (pass == 0) radius += unit*.74f;
                    if (pass == 0 || j < count)
                    {
                        Vector2 d = next - last;
                        b.Draw(TextureAssets.MagicPixel.Value, (last + next) * .5f, new Rectangle(0,0,1,1), color * k,
                            d.ToRotation(), new Vector2(.5f,.5f),
                            new Vector2(d.Length() + radius, radius * 2), SpriteEffects.None, 0);
                        // Centering on each segment keeps the stroke continuous.
                    }
                    last = next;
                }
            }
        }
        b.Draw(_hull,rect,tint*k);
        float pulse = .41f + .23f * MathF.Sin(t * (.054f + threat * .026f)) + .30f*threat + .53f*surge;
        b.Draw(_lanterns,rect, Color.White * (k * Clamp01(pulse) * (.5f + flash*.5f)));
        // Same slot as the seven glowing scanlines in Shell.PaintBody.
        return new Vector2(rect.X + rect.Width * 143f / HullWidth, rect.Y + rect.Height * 54f / HullHeight);
    }
}
