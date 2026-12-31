using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;
using SurvivorGame.Villages;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Boden des Heldenfriedhofs: rechteckige Grabfläche aus dunkler Erde mit Grasflecken und ausfransendem Grasrand, ein Plattenweg
    /// vom Tor zur Krypta, ein Vorplatz vor dem Portal und Grabhügel vor jedem Grabstein. Exakte Palettenfarben,
    /// zwei Pixel je Texel, kein Dithering – Übergänge nur über einzelne Flecken.
    /// </summary>
    public static class GraveyardArt
    {
        private const int Texel = 2;

        private static readonly Color Soil    = new("393929");   // Stein_1: erdiges Graubraun
        private static readonly Color SoilAlt = new("221810");   // Tiefbraun_1: feuchte, dunkle Erde
        private static readonly Color Speck   = new("55543E");   // Stein_2
        private static readonly Color Grass   = new("03532F");   // Gras_2
        private static readonly Color GrassLt = new("116E25");   // Gras_3
        private static readonly Color Slab    = new("737058");   // Stein_3
        private static readonly Color SlabDk  = new("55543E");   // Stein_2
        private static readonly Color Joint   = new("221810");   // Tiefbraun_1
        private static readonly Color Mound   = new("221810");   // Tiefbraun_1
        private static readonly Color MoundDk = new("1B051C");   // Neutral_1
        private static readonly Color MoundLt = new("5F3029");   // Erde_1

        /// <summary>Das Bild wird im Hintergrund gemalt (sonst stockt das Spiel rund 0,4 s) und erscheint kurz darauf.</summary>
        /// <param name="half">Halbe Ausdehnung der Grabfläche (px).</param>
        /// <param name="crypt">Fußpunkt der Krypta (relativ zur Mitte).</param>
        /// <param name="graves">Fußpunkte der Grabsteine (relativ zur Mitte).</param>
        public static Sprite2D BuildGround(Vector2 half, Vector2 crypt, IReadOnlyList<Vector2> graves, uint seed)
        {
            Vector2 R = half + new Vector2(40f, 40f);
            int nx = Mathf.CeilToInt(R.X * 2f / Texel), ny = Mathf.CeilToInt(R.Y * 2f / Texel);
            var sprite = new Sprite2D
            {
                Centered      = false,
                Position      = -R,
                Scale         = new Vector2(Texel, Texel),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                ZIndex        = -8,
                ZAsRelative   = false,
            };
            Task.Run(() =>
            {
                byte[] pixels = Paint(half, crypt, graves, seed, R, nx, ny);
                Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(sprite))
                        sprite.Texture = ImageTexture.CreateFromImage(Image.CreateFromData(nx, ny, false, Image.Format.Rgba8, pixels));
                }).CallDeferred();
            });
            return sprite;
        }

        private static byte[] Paint(Vector2 half, Vector2 crypt, IReadOnlyList<Vector2> graves, uint seed, Vector2 R, int nx, int ny)
        {
            var pixels = new byte[nx * ny * 4];
            void Put(int x, int y, Color c)
            {
                int i = (y * nx + x) * 4;
                pixels[i] = (byte)c.R8; pixels[i + 1] = (byte)c.G8; pixels[i + 2] = (byte)c.B8; pixels[i + 3] = (byte)c.A8;
            }

            Rect2 plaza = new(crypt.X - 190f, crypt.Y - 100f, 380f, 160f);
            float pathTop = crypt.Y + 40f, pathHalf = 34f;

            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    Vector2 w = new(x * Texel - R.X + Texel * 0.5f, y * Texel - R.Y + Texel * 0.5f);
                    // Abstand zum Rand des Rechtecks (< 0 innen), ausgefranst
                    float d = Mathf.Max(Mathf.Abs(w.X) - half.X, Mathf.Abs(w.Y) - half.Y);
                    float edge = (Noise(w.X * 0.05f, w.Y * 0.05f, seed) - 0.5f) * 26f + (Noise(w.X * 0.22f, w.Y * 0.22f, seed + 7) - 0.5f) * 6f;
                    if (d > edge + 10f) continue;

                    float h = VillageArt.Hash(x, y, seed);
                    Color c;
                    if (d > edge - 6f)
                    {
                        // Grasrand, nach außen nur noch einzelne Büschel
                        if (d > edge && h < (d - edge) / 10f) continue;
                        c = h > 0.7f ? GrassLt : Grass;
                    }
                    else
                    {
                        c = Noise(w.X * 0.03f, w.Y * 0.03f, seed + 3) > 0.78f ? SoilAlt : Soil;
                        if (h > 0.985f) c = Speck;
                        else if (h < 0.012f) c = SoilAlt;
                        // überwachsene Stellen, am Rand der Flecken nur einzelne Büschel
                        float moss = Noise(w.X * 0.014f, w.Y * 0.018f, seed + 5) * 0.7f + Noise(w.X * 0.06f, w.Y * 0.08f, seed + 9) * 0.3f;
                        if (moss > 0.56f + h * 0.06f) c = h > 0.75f ? GrassLt : Grass;
                        if (d > edge - 20f && h > 0.93f) c = Grass;       // Gras kriecht herein
                    }

                    // Plattenweg vom Tor zur Krypta und Vorplatz vor dem Portal
                    bool onPath  = Mathf.Abs(w.X) < pathHalf && w.Y > pathTop && w.Y < half.Y + 30f;
                    bool onPlaza = plaza.HasPoint(w);
                    if (onPath || onPlaza)
                    {
                        float jx = onPlaza ? Mathf.PosMod(w.X + 6f * Mathf.Floor(w.Y / 26f), 40f) : Mathf.PosMod(w.X + pathHalf, 34f);
                        float jy = Mathf.PosMod(w.Y + (onPlaza ? 0f : 9f * Mathf.Floor((w.X + pathHalf) / 34f)), 26f);
                        bool joint = jx < 2f || jy < 2f;
                        // abgetretene Kanten: einzelne Platten fehlen am Wegrand
                        float edgeDist = onPath && !onPlaza ? pathHalf - Mathf.Abs(w.X) : 99f;
                        if (edgeDist < 6f && Noise(w.X * 0.1f, w.Y * 0.1f, seed + 11) < 0.45f) { Put(x, y, c); continue; }
                        float slabTone = VillageArt.Hash(Mathf.FloorToInt(w.X / 34f), Mathf.FloorToInt(w.Y / 26f), seed + 13);
                        c = joint ? Joint : slabTone > 0.65f ? Slab : SlabDk;
                        if (!joint && h > 0.97f) c = Joint;
                    }

                    // Grabhügel vor den Steinen
                    foreach (var g in graves)
                    {
                        Vector2 m = w - (g + new Vector2(0, 20f));
                        float e = (m.X * m.X) / (13f * 13f) + (m.Y * m.Y) / (19f * 19f);
                        if (e > 1f) continue;
                        c = e > 0.78f ? MoundDk : (m.Y < -10f && e < 0.3f ? MoundLt : Mound);
                        break;
                    }
                    Put(x, y, c);
                }
            return pixels;
        }

        private static float Noise(float x, float y, uint s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            float a = VillageArt.Hash(xi, yi, s), b = VillageArt.Hash(xi + 1, yi, s), c = VillageArt.Hash(xi, yi + 1, s), d = VillageArt.Hash(xi + 1, yi + 1, s);
            float u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }
    }
}
