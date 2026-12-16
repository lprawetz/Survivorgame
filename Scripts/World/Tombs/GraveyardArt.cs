using Godot;
using System.Collections.Generic;
using SurvivorGame.Villages;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Boden des Heldenfriedhofs: dunkle, rechteckige Grabfläche mit ausfransendem Grasrand, ein Plattenweg
    /// vom Tor zur Krypta, ein Vorplatz vor dem Portal und Grabhügel vor jedem Grabstein. Exakte Palettenfarben,
    /// zwei Pixel je Texel, kein Dithering – Übergänge nur über einzelne Flecken.
    /// </summary>
    public static class GraveyardArt
    {
        private const int Texel = 2;

        private static readonly Color Soil    = new("332039");   // Neutral_2
        private static readonly Color SoilAlt = new("161F30");   // Kuehlgrau_1
        private static readonly Color Speck   = new("4E415B");   // Neutral_3
        private static readonly Color Deep    = new("1B051C");   // Neutral_1
        private static readonly Color Grass   = new("023728");   // Gras_1
        private static readonly Color GrassLt = new("03532F");   // Gras_2
        private static readonly Color Slab    = new("6A657D");   // Neutral_4
        private static readonly Color SlabDk  = new("4E415B");   // Neutral_3
        private static readonly Color Mound   = new("221810");   // Tiefbraun_1
        private static readonly Color MoundDk = new("1B051C");   // Neutral_1
        private static readonly Color MoundLt = new("5F3029");   // Erde_1

        /// <param name="half">Halbe Ausdehnung der Grabfläche (px).</param>
        /// <param name="crypt">Fußpunkt der Krypta (relativ zur Mitte).</param>
        /// <param name="graves">Fußpunkte der Grabsteine (relativ zur Mitte).</param>
        public static Sprite2D BuildGround(Vector2 half, Vector2 crypt, IReadOnlyList<Vector2> graves, uint seed)
        {
            Vector2 R = half + new Vector2(40f, 40f);
            int nx = Mathf.CeilToInt(R.X * 2f / Texel), ny = Mathf.CeilToInt(R.Y * 2f / Texel);
            var img = Image.CreateEmpty(nx, ny, false, Image.Format.Rgba8);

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
                        else if (h < 0.012f) c = Deep;
                        else if (d > edge - 20f && h > 0.93f) c = Grass;       // Gras kriecht herein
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
                        if (edgeDist < 6f && Noise(w.X * 0.1f, w.Y * 0.1f, seed + 11) < 0.45f) { img.SetPixel(x, y, c); continue; }
                        float slabTone = VillageArt.Hash(Mathf.FloorToInt(w.X / 34f), Mathf.FloorToInt(w.Y / 26f), seed + 13);
                        c = joint ? Soil : slabTone > 0.65f ? Slab : SlabDk;
                        if (!joint && h > 0.97f) c = Soil;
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
                    img.SetPixel(x, y, c);
                }

            return new Sprite2D
            {
                Texture       = ImageTexture.CreateFromImage(img),
                Centered      = false,
                Position      = -R,
                Scale         = new Vector2(Texel, Texel),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                ZIndex        = -8,
                ZAsRelative   = false,
            };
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
