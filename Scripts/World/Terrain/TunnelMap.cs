using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Terrain
{
    /// <summary>
    /// Tunnel durch Massive (Docs/Gelaende_Zielbild.md). Garantie: Jedes ringsum von Massiven oder zu
    /// steilen Hängen eingeschlossene Tal bekommt einen Tunnel nach draußen – der kürzeste gerade Gang von seinem Rand
    /// durch den Fels. Kein Szenenwechsel: Der Gang ist begehbarer Boden auf Höhe des Talbodens (TerrainChunk.Floor),
    /// darüber bleibt der Berg stehen und wird gezeichnet; im Sichtkreis erscheint der dunkle Gang mit Fackelschein.
    ///
    /// Gesucht wird im groben Raster der Flussgebiete (256 px) je Block von <see cref="Block"/> Zellen mit Rand; ein Tal
    /// gehört dem Block, in dem seine erste Zelle liegt. Wasser zählt nicht als Einschluss (dafür gibt es Stege und Fähren).
    /// Dörfer in solchen Tälern sind versteckt: nur durch den Tunnel erreichbar.
    /// </summary>
    public sealed class TunnelMap
    {
        public const float HalfWidth = 52f;        // halbe Breite des Gangs (px)
        public const float PortalHeight = 110f;    // so hoch ist die Öffnung in der Felswand
        private const int Block = 32, Margin = 30, MaxLength = 28;   // Zellen
        private const int MinValley = 5, MaxValley = 700;             // Zellen eines eingeschlossenen Tals
        private const float Cell = 256f;

        public readonly struct Tunnel
        {
            public readonly Vector2 A, B;           // Enden am Boden (A im Tal)
            public readonly float HA, HB;           // Bodenhöhe an den Enden
            public Tunnel(Vector2 a, Vector2 b, float ha, float hb) { A = a; B = b; HA = ha; HB = hb; }
            public float FloorAt(float u) => Mathf.Lerp(HA, HB, Mathf.Clamp(u, 0f, 1f));
        }

        private readonly Generation.BasinMap _basins;
        private readonly Dictionary<Vector2I, List<Tunnel>> _blocks = new();

        public TunnelMap(Generation.BasinMap basins) => _basins = basins;

        /// <summary>Alle Tunnel, die einen Bereich berühren.</summary>
        public List<Tunnel> Near(Rect2 area)
        {
            var list = new List<Tunnel>();
            float span = Block * Cell;
            var grown = area.Grow(MaxLength * Cell + Block * Cell * 0.5f);
            for (int by = Mathf.FloorToInt(grown.Position.Y / span); by <= Mathf.FloorToInt(grown.End.Y / span); by++)
                for (int bx = Mathf.FloorToInt(grown.Position.X / span); bx <= Mathf.FloorToInt(grown.End.X / span); bx++)
                    foreach (var t in BlockTunnels(new Vector2I(bx, by)))
                    {
                        var r = new Rect2(t.A, Vector2.Zero).Expand(t.B).Grow(HalfWidth + 16f);
                        if (r.Intersects(area)) list.Add(t);
                    }
            return list;
        }

        private bool Blocked(int x, int y)
        {
            var g = _basins.Gains(x, y);
            if (g.X > 0f && g.X * _basins.World.CoreShape(x, y) > TerrainMap.CoreSolid) return true;
            float h = _basins.Height(x, y);
            return Mathf.Abs(_basins.Height(x + 1, y) - h) > 260f || Mathf.Abs(_basins.Height(x, y + 1) - h) > 260f
                || Mathf.Abs(_basins.Height(x - 1, y) - h) > 260f || Mathf.Abs(_basins.Height(x, y - 1) - h) > 260f;
        }

        private List<Tunnel> BlockTunnels(Vector2I block)
        {
            if (_blocks.TryGetValue(block, out var done)) return done;
            var result = new List<Tunnel>();
            int side = Block + 2 * Margin;
            var o = block * Block - new Vector2I(Margin, Margin);
            var blk = new bool[side * side];
            for (int i = 0; i < side * side; i++) { blk[i] = Blocked(o.X + i % side, o.Y + i / side); }

            // Zusammenhängende freie Flächen; eingeschlossen ist, was den Rand des Fensters nicht berührt
            var label = new int[side * side];
            var sizes = new List<int> { 0 };
            var edge = new List<bool> { false };
            var stack = new Stack<int>();
            for (int s = 0; s < side * side; s++)
            {
                if (blk[s] || label[s] != 0) continue;
                int id = sizes.Count, size = 0; bool touches = false;
                label[s] = id; stack.Push(s);
                while (stack.Count > 0)
                {
                    int i = stack.Pop(); size++;
                    int x = i % side, y = i / side;
                    if (x == 0 || y == 0 || x == side - 1 || y == side - 1) touches = true;
                    foreach (var (dx, dy) in Four)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= side || ny >= side) continue;
                        int j = ny * side + nx;
                        if (blk[j] || label[j] != 0) continue;
                        label[j] = id; stack.Push(j);
                    }
                }
                sizes.Add(size); edge.Add(touches);
            }

            var first = new Dictionary<int, int>();   // erste Zelle je Tal (gehört dem Block, in dem sie liegt)
            for (int i = 0; i < side * side; i++)
                if (label[i] != 0 && !first.ContainsKey(label[i])) first[label[i]] = i;

            foreach (var (id, start) in first)
            {
                int sx = start % side - Margin, sy = start / side - Margin;
                if (sx < 0 || sy < 0 || sx >= Block || sy >= Block) continue;
                if (edge[id]) continue;
                if (sizes[id] < MinValley || sizes[id] > MaxValley) continue;
                if (Best(label, blk, side, id, edge) is ({ } a, { } b))
                {
                    Vector2 pa = ((Vector2)(o + a) + new Vector2(0.5f, 0.5f)) * Cell, pb = ((Vector2)(o + b) + new Vector2(0.5f, 0.5f)) * Cell;
                    result.Add(new Tunnel(pa, pb, _basins.Height(o.X + a.X, o.Y + a.Y), _basins.Height(o.X + b.X, o.Y + b.Y)));
                }
            }
            if (_blocks.Count > 2000) _blocks.Clear();
            return _blocks[block] = result;
        }

        private static readonly (int, int)[] Four = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        /// <summary>Kürzester gerader Gang vom Rand des Tals durch den Fels zu einer Fläche, die nach draußen führt.</summary>
        private static (Vector2I?, Vector2I?) Best(int[] label, bool[] blk, int side, int id, List<bool> edge)
        {
            float best = float.MaxValue; Vector2I? ra = null, rb = null;
            for (int i = 0; i < side * side; i++)
            {
                if (label[i] != id) continue;
                int x = i % side, y = i / side;
                bool rim = false;
                foreach (var (dx, dy) in Four)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < side && ny < side && blk[ny * side + nx]) rim = true;
                }
                if (!rim) continue;
                for (int k = 0; k < 16; k++)
                {
                    var dir = Vector2.FromAngle(k * Mathf.Tau / 16f);
                    for (float s = 1f; s <= MaxLength; s += 0.5f)
                    {
                        var q = new Vector2(x + 0.5f, y + 0.5f) + dir * s;
                        int qx = Mathf.FloorToInt(q.X), qy = Mathf.FloorToInt(q.Y);
                        if (qx < 0 || qy < 0 || qx >= side || qy >= side) break;
                        int j = qy * side + qx;
                        if (blk[j]) continue;
                        if (label[j] == id) break;                 // zurück im eigenen Tal
                        if (edge[label[j]] && s < best) { best = s; ra = new Vector2I(x, y); rb = new Vector2I(qx, qy); }
                        break;
                    }
                }
            }
            return (ra, rb);
        }
    }
}
