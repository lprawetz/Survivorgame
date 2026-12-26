using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Villages
{
    /// <summary>Ein Dorf-Sprite aus Assets/World/Village (Tools/WorldArt/Export-VillageSprites.ps1).</summary>
    public sealed class VillageDef
    {
        public string    Name, Kind, Style, Prop;
        public Texture2D Tex, Shadow;
        public Texture2D Fx;        // Leuchtmaske <Name>_fx.png, falls vorhanden (Legendäre Schmiede)
        public Vector2   Base, ShadowOffset;
        public float     Radius;
        public Vector2   Foot;      // Grundfläche (Häuser)
        public float     DoorX;     // Türversatz zur Hausmitte
        public readonly List<Vector2> Smoke = new();   // Kaminöffnungen relativ zum Fußpunkt
        public int       Frames = 1;                    // Bildfolge: alle Bilder nebeneinander in Tex
        public Rect2     FootRect;                      // Grundfläche am Boden relativ zum Fußpunkt (Lager)
        public readonly Dictionary<string, Vector2> Anchors = new();   // benannte Punkte relativ zum Fußpunkt (Bildschirm)
    }

    /// <summary>
    /// Grafik der Dörfer: lädt die Sprites, setzt Sprites und Schatten und malt den Boden (Platz, Wege,
    /// Gärten) als Textur im Baustil des Dorfes – in exakten Palettenfarben, zwei Pixel je Texel.
    /// </summary>
    public static class VillageArt
    {
        private const string Dir = "res://Assets/World/Village/";
        public const float SortLift = 40f;        // wie WorldArtLayer: Spieler-Ursprung liegt ~40 px über den Füßen
        public const float CollisionLift = 32f;   // Spieler-Körper sitzt 32 px über den Füßen

        private static Dictionary<string, VillageDef> _defs;
        private static ShaderMaterial _shadowMat;

        public static bool Available { get { Load(); return _defs.Count > 0; } }

        public static VillageDef Get(string name)
        {
            Load();
            return name != null && _defs.TryGetValue(name, out var d) ? d : null;
        }

        private static void Load()
        {
            _defs ??= LoadSet(Dir, "village.json");
        }

        /// <summary>
        /// Liest eine Sprite-Sammlung (village.json, camps.json …) samt PNGs aus <paramref name="dir"/>.
        /// Fehlt die Datei, ist die Sammlung leer.
        /// </summary>
        public static Dictionary<string, VillageDef> LoadSet(string dir, string jsonFile)
        {
            var defs = new Dictionary<string, VillageDef>();
            string json = dir + jsonFile;
            if (!FileAccess.FileExists(json)) return defs;
            var parsed = Json.ParseString(FileAccess.GetFileAsString(json));
            if (parsed.VariantType != Variant.Type.Array) return defs;
            foreach (Variant v in parsed.AsGodotArray())
            {
                var d = v.AsGodotDictionary();
                string name = d["name"].AsString();
                var def = new VillageDef
                {
                    Name   = name,
                    Kind   = d["kind"].AsString(),
                    Style  = d.ContainsKey("style") ? d["style"].AsString() : "",
                    Prop   = d.ContainsKey("prop") ? d["prop"].AsString() : "",
                    Tex    = LoadTexture(dir + name + ".png"),
                    Shadow = d["shadow"].AsBool() ? LoadTexture(dir + name + "_shadow.png") : null,
                    Fx     = ResourceLoader.Exists(dir + name + "_fx.png") || FileAccess.FileExists(dir + name + "_fx.png") ? LoadTexture(dir + name + "_fx.png") : null,
                    Base   = new Vector2(d["baseX"].AsSingle(), d["baseY"].AsSingle()),
                    ShadowOffset = new Vector2(d["shX"].AsSingle(), d["shY"].AsSingle()),
                    Radius = d.ContainsKey("radius") ? d["radius"].AsSingle() : 0f,
                    Foot   = d.ContainsKey("fw") ? new Vector2(d["fw"].AsSingle(), d["fd"].AsSingle()) : Vector2.Zero,
                    DoorX  = d.ContainsKey("doorX") ? d["doorX"].AsSingle() : 0f,
                    Frames = d.ContainsKey("frames") ? Mathf.Max(1, d["frames"].AsInt32()) : 1,
                };
                if (d.ContainsKey("smoke"))
                    foreach (var p in Points(d["smoke"].AsString())) def.Smoke.Add(p.Value);
                if (d.ContainsKey("anchors"))
                    foreach (var p in Points(d["anchors"].AsString())) def.Anchors[p.Key] = p.Value;
                if (d.ContainsKey("foot"))
                {
                    var f = d["foot"].AsString().Split(',');
                    if (f.Length == 4)
                        def.FootRect = new Rect2(f[0].ToFloat(), f[1].ToFloat(), f[2].ToFloat() - f[0].ToFloat(), f[3].ToFloat() - f[1].ToFloat());
                }
                if (def.Tex != null) defs[name] = def;
            }
            return defs;
        }

        /// <summary>"x,y;x,y" oder "name:x,y;…" → Punkte (ohne Namen mit fortlaufender Nummer).</summary>
        private static IEnumerable<KeyValuePair<string, Vector2>> Points(string s)
        {
            int i = 0;
            foreach (string part in s.Split(';', System.StringSplitOptions.RemoveEmptyEntries))
            {
                string key = (i++).ToString(), xy = part;
                int colon = part.IndexOf(':');
                if (colon >= 0) { key = part[..colon]; xy = part[(colon + 1)..]; }
                var p = xy.Split(',');
                if (p.Length == 2) yield return new(key, new Vector2(p[0].ToFloat(), p[1].ToFloat()));
            }
        }

        /// <summary>Importierte Textur, sonst direkt aus der PNG (falls der Editor sie noch nicht importiert hat).</summary>
        private static Texture2D LoadTexture(string path)
        {
            if (ResourceLoader.Exists(path)) return GD.Load<Texture2D>(path);
            var img = Image.LoadFromFile(ProjectSettings.GlobalizePath(path));
            return img == null || img.IsEmpty() ? null : ImageTexture.CreateFromImage(img);
        }

        public static ShaderMaterial ShadowMaterial
        {
            get
            {
                if (_shadowMat != null) return _shadowMat;
                _shadowMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/PaletteShadow.gdshader") };
                WorldArt.PaletteShadow.Apply(_shadowMat);
                return _shadowMat;
            }
        }

        /// <summary>Sprite mit Fußpunkt an <paramref name="ground"/> (y-sortiert wie die Figuren).</summary>
        public static Sprite2D MakeSprite(VillageDef def, Vector2 ground) => new()
        {
            Texture       = def.Tex,
            Hframes       = def.Frames,
            Centered      = false,
            Position      = ground - new Vector2(0f, SortLift),
            Offset        = new Vector2(-def.Base.X, -def.Base.Y + SortLift),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };

        /// <summary>Flach am Boden (Steg, Boot): ohne Sortier-Versatz.</summary>
        public static Sprite2D MakeFlat(VillageDef def, Vector2 ground) => new()
        {
            Texture       = def.Tex,
            Hframes       = def.Frames,
            Centered      = false,
            Position      = ground,
            Offset        = -def.Base,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };

        public static Sprite2D MakeShadow(VillageDef def, Vector2 ground) => def.Shadow == null ? null : new Sprite2D
        {
            Texture       = def.Shadow,
            Centered      = false,
            Position      = ground + def.ShadowOffset,
            Material      = ShadowMaterial,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };

        // ─── Boden ────────────────────────────────────────────────────────

        private const int Texel = 2;

        private struct GroundPalette
        {
            public Color Base, Dark, Light, Edge, Stone;
            public bool Cobble;
        }

        private static GroundPalette PaletteFor(VillageStyle s) => s switch
        {
            VillageStyle.Stein  => new GroundPalette { Base = new("9D8B7D"), Dark = new("4E415B"), Light = new("C9BCA7"), Edge = new("55543E"), Stone = new("6A657D"), Cobble = true },
            VillageStyle.Lehm   => new GroundPalette { Base = new("CFAB77"), Dark = new("BA8150"), Light = new("FCF3D9"), Edge = new("BA8150"), Stone = new("9D8B7D") },
            VillageStyle.Frost  => new GroundPalette { Base = new("B5D4DB"), Dark = new("96B8C3"), Light = new("D6EDEE"), Edge = new("7C97A3"), Stone = new("6A657D") },
            VillageStyle.Schilf => new GroundPalette { Base = new("55543E"), Dark = new("393929"), Light = new("737058"), Edge = new("393929"), Stone = new("9D8B7D") },
            _                   => new GroundPalette { Base = new("BA8150"), Dark = new("9F5F3A"), Light = new("CFAB77"), Edge = new("9F5F3A"), Stone = new("9D8B7D") },
        };

        /// <summary>
        /// Boden eines Dorfes: Platz, Wege und Gärten. Die Ränder franzen per Rauschen aus, in den Wegen
        /// liegen Kiesel und Fahrspuren. Ergebnis wird mit <see cref="Texel"/> skaliert gezeichnet.
        /// </summary>
        public static Sprite2D BuildGround(VillageLayout layout, VillageSite site)
        {
            float R = site.Radius + 90f;
            int n = Mathf.CeilToInt(R * 2f / Texel);
            var dist = new float[n * n];
            System.Array.Fill(dist, 1e9f);
            var pal = PaletteFor(site.Style);
            uint seed = (uint)site.Seed;

            // Platz
            Stamp(dist, n, R, Vector2.Zero, Vector2.Zero, layout.PlazaRadius);
            for (int i = 0; i < layout.Paths.Count; i++)
            {
                var p = layout.Paths[i];
                Stamp(dist, n, R, new Vector2(p.X, p.Y), new Vector2(p.Z, p.W), layout.PathWidths[i] * 0.5f);
            }

            var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
            float inner = site.Radius - 8f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Vector2 w = new(x * Texel - R + Texel * 0.5f, y * Texel - R + Texel * 0.5f);
                    float d = dist[y * n + x];
                    float edge = (Noise(w.X * 0.05f, w.Y * 0.05f, seed) - 0.5f) * 14f + (Noise(w.X * 0.2f, w.Y * 0.2f, seed + 7) - 0.5f) * 5f;
                    // außerhalb der Mauer laufen die Wege aus
                    if (w.Length() > inner) edge -= (w.Length() - inner) * 0.35f;
                    if (d > edge + 3f) continue;
                    Color c;
                    if (d > edge) c = pal.Edge;
                    else
                    {
                        float h = Hash(x, y, seed);
                        float mot = Noise(w.X * 0.08f, w.Y * 0.08f, seed + 3);
                        if (pal.Cobble)
                        {
                            // Kopfsteinpflaster: versetzte Reihen, Fugen dunkel
                            float row = Mathf.Floor(w.Y / 12f), fx = (w.X + row * 7f) / 14f - Mathf.Floor((w.X + row * 7f) / 14f), fy = w.Y / 12f - row;
                            c = fx < 0.14f || fy < 0.17f ? pal.Dark : Hash((int)Mathf.Floor((w.X + row * 7f) / 14f), (int)row, seed) > 0.55f ? pal.Base : pal.Stone;
                            if (c != pal.Dark && fx > 0.3f && fx < 0.6f && fy > 0.3f && fy < 0.55f && h > 0.6f) c = pal.Light;
                        }
                        else
                        {
                            c = mot > 0.62f ? pal.Dark : pal.Base;
                            if (h > 0.985f) c = pal.Stone;
                            else if (h > 0.965f) c = pal.Light;
                            else if (h < 0.025f) c = pal.Dark;
                        }
                    }
                    img.SetPixel(x, y, c);
                }

            // Gärten: Beete mit Pflanzenreihen, Rand aus Erde
            foreach (var g in layout.Gardens)
            {
                for (float gy = g.Position.Y; gy < g.End.Y; gy += Texel)
                    for (float gx = g.Position.X; gx < g.End.X; gx += Texel)
                    {
                        int tx = Mathf.FloorToInt((gx + R) / Texel), ty = Mathf.FloorToInt((gy + R) / Texel);
                        if (tx < 0 || ty < 0 || tx >= n || ty >= n) continue;
                        bool rim = gx - g.Position.X < 4 || g.End.X - gx < 4 || gy - g.Position.Y < 4 || g.End.Y - gy < 4;
                        float row = (gy - g.Position.Y) / 14f, fr = row - Mathf.Floor(row);
                        Color c = rim ? new Color("5F3029") : fr < 0.5f ? new Color("814530") : new Color("5F3029");
                        if (!rim && fr < 0.5f && Hash(tx, ty, seed + 11) > 0.55f)
                            c = Hash(tx / 3, ty, seed + 13) > 0.85f ? new Color("FE9730") : Hash(tx, ty, seed + 17) > 0.5f ? new Color("67940C") : new Color("428116");
                        img.SetPixel(tx, ty, c);
                    }
            }

            var spr = new Sprite2D
            {
                Texture       = ImageTexture.CreateFromImage(img),
                Centered      = false,
                Position      = new Vector2(-R, -R),
                Scale         = new Vector2(Texel, Texel),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                ZIndex        = -8,
                ZAsRelative   = false,
            };
            return spr;
        }

        /// <summary>
        /// Ausgetretener Boden eines Lagers: eine Ellipse (Halbachsen <paramref name="half"/>), deren Rand per
        /// Rauschen ausfranst, im Bodenton des Baustils. Mittelpunkt im Ursprung.
        /// </summary>
        public static Sprite2D BuildPatch(VillageStyle style, Vector2 half, uint seed)
        {
            var pal = PaletteFor(style);
            Vector2 R = half + new Vector2(24f, 24f);
            int nx = Mathf.CeilToInt(R.X * 2f / Texel), ny = Mathf.CeilToInt(R.Y * 2f / Texel);
            var img = Image.CreateEmpty(nx, ny, false, Image.Format.Rgba8);
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    Vector2 w = new(x * Texel - R.X + Texel * 0.5f, y * Texel - R.Y + Texel * 0.5f);
                    float e = new Vector2(w.X / half.X, w.Y / half.Y).Length();
                    float d = (e - 1f) * Mathf.Min(half.X, half.Y);    // < 0 innen, ungefähr in px
                    float edge = (Noise(w.X * 0.045f, w.Y * 0.045f, seed) - 0.5f) * 34f + (Noise(w.X * 0.2f, w.Y * 0.2f, seed + 7) - 0.5f) * 6f;
                    if (d > edge + 3f) continue;
                    // nach außen hin lichter: einzelne Flecken statt harter Kante
                    if (d > edge - 18f && Hash(x / 2, y / 2, seed + 5) < (d - edge + 18f) / 21f) continue;
                    Color c;
                    if (d > edge - 2f) c = pal.Edge;
                    else
                    {
                        float h = Hash(x, y, seed);
                        c = Noise(w.X * 0.08f, w.Y * 0.08f, seed + 3) > 0.62f ? pal.Dark : pal.Base;
                        if (h > 0.985f) c = pal.Stone;
                        else if (h > 0.965f) c = pal.Light;
                        else if (h < 0.025f) c = pal.Dark;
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

        /// <summary>Abstand zur Strecke a–b minus Halbbreite in den Puffer (nur im Umkreis der Strecke).</summary>
        private static void Stamp(float[] dist, int n, float R, Vector2 a, Vector2 b, float half)
        {
            float pad = half + 20f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.X, b.X) - pad + R) / Texel));
            int x1 = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.X, b.X) + pad + R) / Texel));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.Y, b.Y) - pad + R) / Texel));
            int y1 = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.Y, b.Y) + pad + R) / Texel));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 w = new(x * Texel - R + Texel * 0.5f, y * Texel - R + Texel * 0.5f);
                    float d = (a == b ? w.DistanceTo(a) : w.DistanceTo(Geometry2D.GetClosestPointToSegment(w, a, b))) - half;
                    int i = y * n + x;
                    if (d < dist[i]) dist[i] = d;
                }
        }

        public static float Hash(int x, int y, uint s)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + s * 1442695041u;
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        private static float Noise(float x, float y, uint s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            float a = Hash(xi, yi, s), b = Hash(xi + 1, yi, s), c = Hash(xi, yi + 1, s), d = Hash(xi + 1, yi + 1, s);
            float u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }
    }
}
