using Godot;

namespace SurvivorGame
{
    /// <summary>
    /// Kanten der Gebirge (Gebirge, Eisgebirge): wo Fels den Weg versperrt und wo Rampen hinaufführen.
    ///
    /// Die Biomgrenze wird im Boden-Shader mit Rauschen verschoben. Dieselbe Verschiebung ist hier in C#
    /// nachgebaut (hash, vnoise, fbm, Warp – bei Änderungen in Shaders/WorldGround.gdshader mitziehen),
    /// damit die Kollision genau an der gezeichneten Kante sitzt. Gesperrt sind die Felswand unter der
    /// Südkante, ein schmaler Streifen an den Seiten und die Nordkante. Rampen liegen fest im Seed verteilt;
    /// der Shader bekommt sie über den Alphakanal der Biomtextur (WorldArtLayer).
    /// </summary>
    public sealed class CliffMap
    {
        public const float WallHeight = 52f;   // Felswand unter der Südkante (Shader: CLIFF_H 56, unten ausgefranst)
        private const float SideWidth = 16f;
        private const float RimWidth  = 20f;

        private const int   RampCell   = 10;    // Kacheln: je Zelle eine Rampenstelle …
        private const float RampRadius = 2.7f;  // … mit diesem Radius (Kanten darin sind begehbar)

        private readonly MapGenerator _map;
        private readonly float _tile;

        public CliffMap(MapGenerator map) { _map = map; _tile = map.TileSizePx; }

        public static bool IsHigh(BiomeType b) => b is BiomeType.Mountains or BiomeType.IceMountain;

        // Ausschnitt (Chunk + Rand), der beim Bauen einer Kollision vorab nachgeschlagen wird: Jeder Punkt prüft
        // bis zu 25 Nachbarstellen, einzeln über die Karte wäre das viel zu teuer
        private const int Border = 4;
        private bool[] _high, _ramp;
        private Vector2I _from;
        private int _side;

        private bool Cached(int x, int y, out int i)
        {
            int cx = x - _from.X, cy = y - _from.Y;
            i = cy * _side + cx;
            return _high != null && cx >= 0 && cy >= 0 && cx < _side && cy < _side;
        }

        private bool HighTile(int x, int y) => Cached(x, y, out int i) ? _high[i] : IsHigh(_map.GetBiomeAtTile(new Vector2I(x, y)));
        private bool HighAt(Vector2 q) => HighTile(Mathf.FloorToInt(q.X / _tile), Mathf.FloorToInt(q.Y / _tile));
        private bool RampAt(Vector2 q) => IsRamp(Mathf.FloorToInt(q.X / _tile), Mathf.FloorToInt(q.Y / _tile));

        // ─── Rampen ───────────────────────────────────────────────────────

        /// <summary>Ist eine Gebirgskante auf dieser Kachel eine Rampe?</summary>
        public bool IsRamp(int x, int y)
        {
            if (Cached(x, y, out int cached)) return _ramp[cached];
            int cx = Mathf.FloorToInt((float)x / RampCell), cy = Mathf.FloorToInt((float)y / RampCell);
            for (int i = cx - 1; i <= cx + 1; i++)
                for (int j = cy - 1; j <= cy + 1; j++)
                {
                    uint h = Mix(i, j);
                    float px = (i + (h & 0xFFFF) / 65536f) * RampCell, py = (j + (h >> 16) / 65536f) * RampCell;
                    float dx = x + 0.5f - px, dy = y + 0.5f - py;
                    if (dx * dx + dy * dy <= RampRadius * RampRadius) return true;
                }
            return false;
        }

        private uint Mix(int x, int y)
        {
            unchecked
            {
                uint h = (uint)_map.Seed ^ 0x9E3779B9u;
                h = (h ^ (uint)x) * 2654435761u; h ^= h >> 15;
                h = (h ^ (uint)y) * 2246822519u; h ^= h >> 13;
                h *= 3266489917u;
                return h ^ (h >> 16);
            }
        }

        /// <summary>Liegt hier eine Rampe an einer Gebirgskante (soll frei von Bäumen und Felsen bleiben)?</summary>
        public bool IsRampSite(Vector2 p)
        {
            int x = Mathf.FloorToInt(p.X / _tile), y = Mathf.FloorToInt(p.Y / _tile);
            return IsRamp(x, y) && Mixed(x, y, 2, 2);
        }

        /// <summary>Gibt es um diese Kachel sowohl hohe als auch tiefe Kacheln?</summary>
        private bool Mixed(int x, int y, int rx, int ry)
        {
            bool first = HighTile(x, y);
            for (int dy = -ry; dy <= ry; dy++)
                for (int dx = -rx; dx <= rx; dx++)
                    if (HighTile(x + dx, y + dy) != first) return true;
            return false;
        }

        // ─── Gesperrte Stellen ────────────────────────────────────────────

        /// <summary>Versperrt an diesem Bodenpunkt (Füße) eine Felskante den Weg?</summary>
        public bool IsSolid(Vector2 p)
        {
            // Die Grenze ist höchstens 42 px verschoben, die Wand 52 px hoch: 2 Kacheln Umkreis genügen
            return Mixed(Mathf.FloorToInt(p.X / _tile), Mathf.FloorToInt(p.Y / _tile), 1, 2) && Solid(p);
        }

        private bool Solid(Vector2 p)
        {
            Vector2 q = Warped(p);
            if (HighAt(q))
            {
                // Oben: die Nordkante als Felsrand
                for (float d = 4f; d <= RimWidth; d += 4f)
                    if (!HighAt(q - new Vector2(0f, d))) return !RampAt(q);
                return false;
            }
            for (float d = 4f; d <= WallHeight; d += 4f)
                if (HighAt(q - new Vector2(0f, d))) return !RampAt(q - new Vector2(0f, d));
            for (float d = 4f; d <= SideWidth; d += 4f)
            {
                if (HighAt(q - new Vector2(d, 0f))) return !RampAt(q - new Vector2(d, 0f));
                if (HighAt(q + new Vector2(d, 0f))) return !RampAt(q + new Vector2(d, 0f));
            }
            return false;
        }

        private const int Step = 16;   // px je Rasterzelle der Kollision
        private const int Block = 32;  // Rasterzellen je Teilstück

        /// <summary>Kollisionskörper der Felskanten eines Chunks oder null. Positionen sind Weltkoordinaten.</summary>
        public StaticBody2D BuildBody(Vector2I chunk, uint layer, float lift)
        {
            int cs = _map.ChunkSize, side = cs + 2 * Border;
            int tx = chunk.X * cs, ty = chunk.Y * cs;
            var from = new Vector2I(tx - Border, ty - Border);
            var high = new bool[side * side];
            int count = 0;
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                    if (high[y * side + x] = IsHigh(_map.GetBiomeAtTile(from + new Vector2I(x, y)))) count++;
            if (count == 0 || count == high.Length) return null;

            var ramp = new bool[side * side];
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                    ramp[y * side + x] = IsRamp(from.X + x, from.Y + y);
            _from = from; _side = side; _high = high; _ramp = ramp;
            try { return BuildCached(tx, ty, layer, lift); }
            finally { _high = _ramp = null; }
        }

        private StaticBody2D BuildCached(int tx, int ty, uint layer, float lift)
        {
            int cs = _map.ChunkSize;
            int perTile = Mathf.RoundToInt(_tile / Step);
            var near = new bool[cs * cs];   // Kacheln, an denen überhaupt eine Kante liegt
            for (int y = 0; y < cs; y++)
                for (int x = 0; x < cs; x++)
                    near[y * cs + x] = Mixed(tx + x, ty + y, 1, 2);

            StaticBody2D body = null;
            int cells = Mathf.RoundToInt(cs * _tile / Step);
            Vector2 origin = new Vector2(tx, ty) * _tile;
            for (int by = 0; by < cells; by += Block)
                for (int bx = 0; bx < cells; bx += Block)
                {
                    var bits = new Bitmap();
                    bits.Create(new Vector2I(Block, Block));
                    bool found = false;
                    for (int y = 0; y < Block; y++)
                        for (int x = 0; x < Block; x++)
                            if (near[(by + y) / perTile * cs + (bx + x) / perTile] && Solid(origin + new Vector2(bx + x + 0.5f, by + y + 0.5f) * Step)) { bits.SetBit(x, y, true); found = true; }
                    if (!found) continue;

                    body ??= new StaticBody2D { Name = "Cliffs", CollisionLayer = layer, CollisionMask = 0 };
                    Vector2 at = origin + new Vector2(bx, by) * Step - new Vector2(0f, lift);
                    // Rechtecke statt Bitmap-Polygonen: Die Triangulation scheitert an sich berührenden Umrissen
                    WaterMap.AddRects(body, bits, at);
                }
            return body;
        }

        // ─── Rauschen wie in WorldGround.gdshader ─────────────────────────

        /// <summary>Verschobene Position, an der der Shader das Biom eines Bodenpunkts nachschlägt.</summary>
        public static Vector2 Warped(Vector2 p)
        {
            p = p.Floor() + new Vector2(0.5f, 0.5f);
            const float sa = 0.9394f, sb = -0.3429f;
            float u = p.X * sa - p.Y * sb, v = p.X * sb + p.Y * sa;
            float wx = Fbm(u * 0.010f, v * 0.05f, 3) - 0.5f;
            float wy = Fbm(u * 0.010f + 31.7f, v * 0.05f + 31.7f, 3) - 0.5f;
            float fx = Fbm(u * 0.035f, v * 0.18f, 2) - 0.5f;
            float fy = Fbm(u * 0.035f + 7.3f, v * 0.18f + 7.3f, 2) - 0.5f;
            return new Vector2(p.X + wx * 70f + fx * 14f, p.Y + wy * 70f + fy * 14f);
        }

        private static float Fract(float v) => v - Mathf.Floor(v);

        private static float Hash(float x, float y)
        {
            x = Fract(x * 123.34f); y = Fract(y * 456.21f);
            float d = x * (x + 45.32f) + y * (y + 45.32f);
            return Fract((x + d) * (y + d));
        }

        private static float VNoise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1f, iy), ux),
                              Mathf.Lerp(Hash(ix, iy + 1f), Hash(ix + 1f, iy + 1f), ux), uy);
        }

        private static float Fbm(float x, float y, int octaves)
        {
            float v = 0f, a = 0.5f, n = 0f;
            for (int i = 0; i < octaves; i++)
            {
                v += VNoise(x, y) * a; n += a;
                x = x * 2.03f + 17.1f; y = y * 2.03f + 9.7f; a *= 0.5f;
            }
            return v / n;
        }
    }
}
