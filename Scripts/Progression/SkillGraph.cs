using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Progression
{
    public enum TreePointKind { Start, Small, Notable, Keystone }

    /// <summary>
    /// Ein Punkt im Netz. Jeder Punkt wird einmal gelernt und gibt einen Rang seiner Gruppe
    /// (<see cref="SkillNode"/> aus dem Katalog). Eine Gruppe mit 5 Rängen ist also eine Kette
    /// aus 5 Punkten; der letzte ist ein größerer „Kernpunkt“.
    /// </summary>
    public class TreePoint
    {
        public string        Id;
        public SkillNode     Group;      // null beim Startpunkt
        public TreePointKind Kind;
        public int           Branch;     // 0 = Wurzeln, 1–3 = Äste
        public Vector2       Position;
        public readonly List<TreePoint> Links = new();

        public string Name => Kind == TreePointKind.Start ? "Ursprung" : Group.Name;
    }

    /// <summary>
    /// Skilltree als vernetzter Graph (Path-of-Exile-Stil), erzeugt aus <see cref="SkillTreeCatalog"/>.
    ///
    /// Regeln:
    ///   • Gelernt werden kann ein Punkt, der mit dem Ursprung oder einem gelernten Punkt verbunden ist.
    ///   • Kosten: steigen je Gruppe – der n-te Punkt einer Gruppe kostet <c>BaseCost × n</c>, egal in
    ///     welcher Reihenfolge. Damit kostet ein voller Baum genauso viel wie vorher (~810).
    ///   • Kernpunkte und Schlusssteine kosten zusätzlich Elementessenz (<see cref="Essence"/>).
    ///   • Nur ein Schlussstein pro Charakter.
    ///
    /// Aufbau (Weltkoordinaten in Pixeln, Ursprung in der Mitte):
    ///   • Innerer Ring: Fokus, Zähigkeit, Goldader (15 Punkte). Der Ursprung ist mit drei Ringpunkten
    ///     verbunden, von dort führen die drei Äste nach außen (oben, rechts unten, links unten).
    ///   • Ast: zwei Ketten Stufe 1 → zwei Ketten Stufe 2 → eine Kette Stufe 3 → Schlussstein.
    ///   • Brücken zwischen den Ästen: Wanderer, Sammler, Glückspilz verbinden die Stufe-2-Ketten
    ///     benachbarter Äste – so entstehen Rundwege durchs Netz.
    /// </summary>
    public class SkillGraph
    {
        public string       CharacterId;
        public SkillTreeDef Tree;
        public TreePoint    Start;
        public readonly List<TreePoint> Nodes = new();
        private readonly Dictionary<string, TreePoint> _byId = new();

        private static readonly Dictionary<string, SkillGraph> _cache = new();

        public static SkillGraph For(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return null;
            if (_cache.TryGetValue(characterId, out var g)) return g;
            var tree = SkillTreeCatalog.For(characterId);
            if (tree == null) return null;
            g = Build(tree);
            _cache[characterId] = g;
            return g;
        }

        public TreePoint Find(string id) => id != null && _byId.TryGetValue(id, out var n) ? n : null;

        public static float BranchAngle(int branch) => Mathf.DegToRad(-90f + 120f * (branch - 1));

        // ─── Regeln ───────────────────────────────────────────────────────

        /// <summary>Gruppen-ID → Anzahl gelernter Punkte (= Rang für <see cref="SkillTreeBonuses"/>).</summary>
        public Dictionary<string, int> RanksFrom(IEnumerable<string> learned)
        {
            var ranks = new Dictionary<string, int>();
            if (learned == null) return ranks;
            foreach (var id in learned)
                if (Find(id) is { Group: { } grp })
                    ranks[grp.Id] = (ranks.TryGetValue(grp.Id, out int r) ? r : 0) + 1;
            return ranks;
        }

        public int CountInGroup(SkillNode group, ICollection<string> learned)
        {
            int n = 0;
            foreach (var id in learned)
                if (Find(id)?.Group == group) n++;
            return n;
        }

        /// <summary>Preis, wenn dieser Punkt als nächster seiner Gruppe gelernt wird.</summary>
        public int CostOf(TreePoint node, ICollection<string> learned) =>
            node.Group == null ? 0 : node.Group.CostOfRank(CountInGroup(node.Group, learned) + 1);

        public int Spent(ICollection<string> learned)
        {
            int sum = 0;
            foreach (var (groupId, count) in RanksFrom(learned))
                if (Tree.Find(groupId) is { } g) sum += g.CostUpTo(count);
            return sum;
        }

        public int FullCost => SkillTreeCatalog.FullCost(Tree);

        /// <summary>Elementessenz für diesen Punkt (Kernpunkte und Schlusssteine), sonst 0.</summary>
        public static int EssenceCostOf(TreePoint node) => node?.Kind switch
        {
            TreePointKind.Notable  => Essence.NotableCost,
            TreePointKind.Keystone => Essence.KeystoneCost,
            _                      => 0,
        };

        public bool IsLearned(TreePoint node, ICollection<string> learned) =>
            node.Kind == TreePointKind.Start || learned.Contains(node.Id);

        /// <summary>Mit dem Ursprung oder einem gelernten Punkt verbunden?</summary>
        public bool IsReachable(TreePoint node, ICollection<string> learned)
        {
            foreach (var l in node.Links)
                if (IsLearned(l, learned)) return true;
            return false;
        }

        public TreePoint LearnedKeystone(ICollection<string> learned)
        {
            foreach (var id in learned)
                if (Find(id) is { Kind: TreePointKind.Keystone } k) return k;
            return null;
        }

        /// <returns>null = darf gelernt werden, sonst der Grund.</returns>
        public string CanLearn(TreePoint node, ICollection<string> learned, int memories, int essence)
        {
            if (node == null) return "Unbekannter Punkt";
            if (IsLearned(node, learned)) return node.Kind == TreePointKind.Start ? "Hier beginnt der Baum" : "Bereits gelernt";
            if (!IsReachable(node, learned)) return "Nicht verbunden – erst einen benachbarten Punkt lernen";
            if (node.Kind == TreePointKind.Keystone && LearnedKeystone(learned) is { } other)
                return $"Nur ein Schlussstein möglich (aktiv: {other.Name})";
            int cost = CostOf(node, learned);
            if (memories < cost) return $"Zu wenig Erinnerungen ({memories}/{cost})";
            int ess = EssenceCostOf(node);
            if (essence < ess) return $"Zu wenig {Essence.Name(CharacterId)} ({essence}/{ess}) – Ritual am Schrein im Dorf";
            return null;
        }

        // ─── Aufbau ───────────────────────────────────────────────────────

        private const float RingRadius = 190f;

        private static Vector2 Polar(float radius, float angle) => Vector2.FromAngle(angle) * radius;

        private TreePoint Add(SkillNode group, int index, int branch, Vector2 pos)
        {
            var kind = group.IsKeystone ? TreePointKind.Keystone
                     : index == group.MaxRank ? TreePointKind.Notable
                     : TreePointKind.Small;
            var n = new TreePoint { Id = $"{group.Id}#{index}", Group = group, Kind = kind, Branch = branch, Position = pos };
            Nodes.Add(n);
            _byId[n.Id] = n;
            return n;
        }

        private static void Link(TreePoint a, TreePoint b)
        {
            if (a == null || b == null || a == b || a.Links.Contains(b)) return;
            a.Links.Add(b);
            b.Links.Add(a);
        }

        /// <summary>Kette einer Gruppe radial nach außen; Punkte untereinander verbunden.</summary>
        private List<TreePoint> Chain(SkillNode group, int branch, float angle, float r0, float step)
        {
            var list = new List<TreePoint>();
            for (int i = 1; i <= group.MaxRank; i++)
            {
                var n = Add(group, i, branch, Polar(r0 + step * (i - 1), angle));
                if (list.Count > 0) Link(list[^1], n);
                list.Add(n);
            }
            return list;
        }

        private static SkillGraph Build(SkillTreeDef tree)
        {
            var g = new SkillGraph { CharacterId = tree.CharacterId, Tree = tree };
            g.Start = new TreePoint { Id = "start", Kind = TreePointKind.Start, Branch = 0, Position = Vector2.Zero };
            g.Nodes.Add(g.Start);
            g._byId[g.Start.Id] = g.Start;

            // ── Innerer Ring aus drei Wurzel-Gruppen ──
            var ringGroups = new[] { tree.Find("st_fokus"), tree.Find("st_zaeh"), tree.Find("st_goldader") };
            var ring = new List<TreePoint>();
            int ringCount = 0;
            foreach (var grp in ringGroups) if (grp != null) ringCount += grp.MaxRank;
            int idx = 0;
            foreach (var grp in ringGroups)
            {
                if (grp == null) continue;
                for (int i = 1; i <= grp.MaxRank; i++, idx++)
                    ring.Add(g.Add(grp, i, 0, Polar(RingRadius, BranchAngle(1) + Mathf.Tau * idx / ringCount)));
            }
            for (int i = 0; i < ring.Count; i++) Link(ring[i], ring[(i + 1) % ring.Count]);

            // ── Ausweich-Kette (Leichtfuß → Nachhall): hängt unten am Ring, zwischen den unteren Ästen ──
            {
                TreePoint prev = null; float bestD = float.MaxValue;
                Vector2 down = Polar(RingRadius, Mathf.Pi / 2f);
                foreach (var n in ring) { float d = n.Position.DistanceSquaredTo(down); if (d < bestD) { bestD = d; prev = n; } }
                float r = RingRadius + 70f;
                foreach (var grp in new[] { tree.Find("st_leichtfuss"), tree.Find("st_nachhall") })
                {
                    if (grp == null || prev == null) continue;
                    for (int i = 1; i <= grp.MaxRank; i++, r += 58f)
                    {
                        var n = g.Add(grp, i, 0, Polar(r, Mathf.Pi / 2f));
                        Link(prev, n);
                        prev = n;
                    }
                }
            }

            // Ringpunkt in Richtung jedes Astes = Eingang
            TreePoint Entry(int branch)
            {
                TreePoint best = null; float bestD = float.MaxValue;
                Vector2 dir = Polar(RingRadius, BranchAngle(branch));
                foreach (var n in ring) { float d = n.Position.DistanceSquaredTo(dir); if (d < bestD) { bestD = d; best = n; } }
                return best;
            }

            // ── Drei Äste ──
            var extra = new List<(TreePoint, TreePoint)>();   // Querwege je Element, gesetzt nach der Verformung
            var tier2Left  = new TreePoint[4];
            var tier2Right = new TreePoint[4];
            for (int b = 1; b <= 3; b++)
            {
                float a = BranchAngle(b);
                var t1 = tree.Nodes.FindAll(n => n.Branch == b && n.Tier == 1);
                var t2 = tree.Nodes.FindAll(n => n.Branch == b && n.Tier == 2);
                var t3 = tree.Nodes.FindAll(n => n.Branch == b && n.Tier == 3);
                var ks = tree.Nodes.Find(n => n.Branch == b && n.IsKeystone);

                var entry = Entry(b);
                Link(g.Start, entry);

                var arch = ArchFor(tree.CharacterId);
                float Spread1 = arch.Spread1, Spread2 = arch.Spread2;   // Winkelversatz der Seitenketten
                var c1L = t1.Count > 0 ? g.Chain(t1[0], b, a - Spread1, 330f, 58f) : null;
                var c1R = t1.Count > 1 ? g.Chain(t1[1], b, a + Spread1, 330f, 58f) : null;
                if (c1L != null) Link(entry, c1L[0]);
                if (c1R != null) Link(entry, c1R[0]);
                if (c1L != null && c1R != null) Link(c1L[^1], c1R[^1]);

                var c2L = t2.Count > 0 ? g.Chain(t2[0], b, a - Spread2, 680f, 64f) : null;
                var c2R = t2.Count > 1 ? g.Chain(t2[1], b, a + Spread2, 680f, 64f) : null;
                if (c2L != null) Link(c1L?[^1] ?? entry, c2L[0]);
                if (c2R != null) Link(c1R?[^1] ?? entry, c2R[0]);
                tier2Left[b]  = c2L?[^1];
                tier2Right[b] = c2R?[^1];

                var c3 = t3.Count > 0 ? g.Chain(t3[0], b, a, 920f, 64f) : null;
                if (c3 != null)
                {
                    Link(c2L?[^1], c3[0]);
                    Link(c2R?[^1], c3[0]);
                }

                TreePoint k = null;
                if (ks != null)
                {
                    float r = c3 != null ? c3[^1].Position.Length() + arch.KeystoneGap : 1100f;
                    k = g.Add(ks, 1, b, Polar(r, a + arch.KeystoneTurn));
                    Link(c3?[^1] ?? c2L?[^1], k);
                }

                // Eigene Querwege je Element (laufen neben den Ketten, kreuzen keine Linie)
                switch (arch.Extra)
                {
                    case ArchExtra.Tongues:   // Feuer: drei Flammenzungen laufen im Glutkern zusammen
                        if (c3 != null) { extra.Add((c2L?[^1], c3[^1])); extra.Add((c2R?[^1], c3[^1])); }
                        break;
                    case ArchExtra.Ladder:    // Erde: Sprossen zwischen den Seitenketten
                        if (c1L != null && c1R != null) extra.Add((c1L[0], c1R[0]));
                        if (c2L != null && c2R != null) extra.Add((c2L[c2L.Count / 2], c2R[c2R.Count / 2]));
                        break;
                    case ArchExtra.Eddy:      // Wasser: die linke Kette strömt an der Stufe 3 vorbei bis zu ihrem Ende
                        if (c3 != null) extra.Add((c2L?[^1], c3[^1]));
                        break;
                    case ArchExtra.Gust:      // Wind: Böe von der rechten Kette direkt zum Schlussstein
                        if (k != null) extra.Add((c2R?[^1], k));
                        break;
                    case ArchExtra.Roots:     // Tod: Schlussstein hängt an zwei Wurzeln
                        if (k != null) extra.Add((c2L?[^1], k));
                        break;
                }
            }

            // ── Brücken zwischen benachbarten Ästen ──
            var bridges = new[] { tree.Find("st_wanderer"), tree.Find("st_sammler"), tree.Find("st_glueck") };
            for (int b = 1; b <= 3; b++)
            {
                var grp = bridges[b - 1];
                if (grp == null) continue;
                int next = b % 3 + 1;
                var from = tier2Right[b];
                var to   = tier2Left[next];
                if (from == null || to == null) continue;
                float a0 = from.Position.Angle();
                float a1 = a0 + Mathf.Wrap(to.Position.Angle() - a0, 0f, Mathf.Tau);
                float r  = (from.Position.Length() + to.Position.Length()) / 2f + 40f;
                TreePoint prev = from;
                for (int i = 1; i <= grp.MaxRank; i++)
                {
                    float t = i / (float)(grp.MaxRank + 1);
                    var n = g.Add(grp, i, 0, Polar(r, Mathf.Lerp(a0, a1, t)));
                    Link(prev, n);
                    prev = n;
                }
                Link(prev, to);
            }

            // ── Netzform je Charakter: alle Punkte werden gemeinsam verformt (Ids und Verbindungen bleiben) ──
            foreach (var n in g.Nodes) n.Position = g.Warp(n.Position);

            // Querwege nur, wenn sie in der fertigen Form keine Verbindung kreuzen
            foreach (var (a, b) in extra)
                if (a != null && b != null && !CrossesAny(g, a.Position, b.Position)) Link(a, b);
            return g;
        }

        // ─── Astarchitektur je Element ───────────────────────────────────

        private static bool CrossesAny(SkillGraph g, Vector2 a, Vector2 b)
        {
            foreach (var n in g.Nodes)
                foreach (var m in n.Links)
                {
                    Vector2 c = n.Position, d = m.Position;
                    if (c == a || c == b || d == a || d == b) continue;
                    if (Geometry2D.SegmentIntersectsSegment(a, b, c, d).VariantType != Variant.Type.Nil) return true;
                }
            return false;
        }

        private enum ArchExtra { None, Tongues, Ladder, Eddy, Gust, Roots }

        private readonly record struct Arch(float Spread1, float Spread2, float KeystoneGap, float KeystoneTurn, ArchExtra Extra);

        /// <summary>
        /// Wie die Äste gebaut sind: Fächerung der Seitenketten, Abstand und Seitenversatz des Schlusssteins,
        /// zusätzliche Querwege. Die Punkte und Ids bleiben gleich – Spielstände passen weiter.
        ///   Feuer – weit auflodernd, Schlussstein ganz außen, drei Wege in die Spitze
        ///   Erde  – parallele Wände mit Sprossen, Schlussstein dicht am Ast
        ///   Wasser – Schlussstein zur Seite getrieben, Strudel zurück in den Ast
        ///   Wind  – Schlussstein im Drehsinn versetzt, Böe als Abkürzung
        ///   Tod   – enge Äste, Schlussstein hängt seitlich an zwei Wurzeln
        /// </summary>
        private static Arch ArchFor(string characterId) => characterId switch
        {
            "Esmeralda" => new Arch(0.18f, 0.40f, 240f,  0f,    ArchExtra.Tongues),
            "Rusk"      => new Arch(0.27f, 0.27f, 110f,  0f,    ArchExtra.Ladder),
            "Thalira"   => new Arch(0.23f, 0.33f, 170f,  0.26f, ArchExtra.Eddy),
            "Vehyr"     => new Arch(0.21f, 0.36f, 180f,  0.34f, ArchExtra.Gust),
            "Morvaine"  => new Arch(0.20f, 0.30f, 130f, -0.24f, ArchExtra.Roots),
            _           => new Arch(0.23f, 0.33f, 160f,  0f,    ArchExtra.None),
        };

        // ─── Netzform je Charakter ───────────────────────────────────────

        /// <summary>
        /// Verformt eine Position des Grundnetzes in die Form des Charakters (stetig, die Reihenfolge
        /// der Punkte nach außen bleibt erhalten, es entstehen also keine Überschneidungen):
        ///   Esmeralda – Flamme: Äste züngeln, der obere Ast lodert lang nach oben
        ///   Rusk      – Fels: kantiges Quadrat auf einem groben Raster
        ///   Thalira   – Welle: Äste schlängeln sich wie Strömungen
        ///   Vehyr     – Wirbel: das ganze Netz dreht sich nach außen zur Spirale
        ///   Morvaine  – Grab: Äste hängen nach unten wie Wurzeln, der Stamm sinkt ab
        /// Auch für Zierringe und Astnamen in der Ansicht genutzt.
        /// </summary>
        public Vector2 Warp(Vector2 p)
        {
            float r = p.Length();
            if (r < 1f) return p;
            float a = p.Angle();
            switch (CharacterId)
            {
                case "Esmeralda":
                {
                    a += 0.16f * Mathf.Sin(r / 140f + a * 2f);
                    var q = Polar(r, a);
                    if (q.Y < 0f) q.Y *= 1f + 0.18f * Mathf.Min(1f, r / 900f); // nach oben gestreckt
                    return q;
                }
                case "Rusk":
                {
                    Vector2 d = Vector2.FromAngle(a);
                    float sq = r / Mathf.Max(Mathf.Abs(d.X), Mathf.Abs(d.Y)) * 0.86f;
                    Vector2 q = d * Mathf.Lerp(r, sq, Mathf.Min(1f, r / 400f));
                    return (q / 24f).Round() * 24f;                                // grobes Raster
                }
                case "Thalira":
                    return Polar(r, a + 0.2f * Mathf.Sin(r / 95f));
                case "Vehyr":
                    return Polar(r, a + r / 1000f);
                case "Morvaine":
                {
                    var q = Polar(r, a + Mathf.Pi);                                // Äste nach unten
                    q.Y += r * 0.07f;
                    return q;
                }
                default:
                    return p;
            }
        }

        /// <summary>Lage des Astnamens im Hintergrund (folgt der Netzform).</summary>
        public Vector2 BranchLabelPosition(int branch) => Warp(Polar(1420f, BranchAngle(branch)));
    }
}
