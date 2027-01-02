using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Terrain
{
    /// <summary>
    /// Schrägsicht (Docs/Gelaende_Zielbild.md): Alles über dem Boden wird um die Bodenhöhe an seinem
    /// Fußpunkt angehoben gezeichnet und vom Gelände davor verdeckt (Shaders/Lift.gdshaderinc). Spiellogik, Treffer und
    /// Kollision bleiben auf der flachen Ebene.
    ///
    /// Jedes Zeichenobjekt der Welt bekommt beim Eintritt in den Baum ein Material, das das kann: ohne eigenes Material
    /// WorldSprite (additiv: WorldSpriteAdd), Shader mit Lift.gdshaderinc behalten ihres. Dazu je Objekt:
    ///   lift_foot – vom Ursprung zum Fußpunkt der sortierten Einheit (Figur, Haus, Baum: Ursprung + 40 px)
    ///   lift_mode – 0 Objekt, 1 Figur (Silhouette, wenn verdeckt), 2 fliegt oder schwebende Schrift (nie verdeckt),
    ///               3 je Ecke (Flächen und Linien wie Fertigkeitszonen und Blitze, Schatten)
    /// Jeden Frame gehen die Spieler (Fußpunkt, Höhe, gezeichnete Mitte) an alle Materialien: Sichtkreise.
    /// </summary>
    public partial class Elevation : Node
    {
        public const float FootLift = 40f;        // Ursprung von Figuren und Objekten liegt ~40 px über dem Fuß
        public const float SeeRadius = 150f;      // Sichtkreis um jeden Spieler (px)

        private static Elevation _instance;
        private static ShaderMaterial _sprite, _spriteAdd;

        private TerrainMap _terrain;
        private Node _world;
        private Texture2DArray _terrainTex, _groundTex;
        private int _slots;
        private float _chunkPx;
        private readonly HashSet<ShaderMaterial> _materials = new();
        private readonly List<(CanvasItem Item, Node2D Anchor, Vector2 Off)> _moving = new();
        private readonly Queue<CanvasItem> _pending = new();

        /// <summary>Ist m das Material, das Elevation Objekten ohne eigenes gibt? (FigureReadability ersetzt es durch den Umriss.)</summary>
        public static bool IsDefault(Material m) => m != null && (m == _sprite || m == _spriteAdd);

        /// <summary>Läuft die Schrägsicht (nur in der Spielwelt, nicht in Proben und Werkzeugen)?</summary>
        public static bool Active => _instance != null;

        public void Setup(TerrainMap terrain, Texture2DArray terrainTex, Texture2DArray groundTex, int slots, float chunkPx, IEnumerable<ShaderMaterial> materials)
        {
            _terrain = terrain; _terrainTex = terrainTex; _groundTex = groundTex; _slots = slots; _chunkPx = chunkPx;
            foreach (var m in materials) Register(m);
        }

        public override void _EnterTree() { _instance = this; ProcessPriority = 100; }
        public override void _ExitTree() { if (_instance == this) _instance = null; GetTree().NodeAdded -= OnNodeAdded; }

        public override void _Ready()
        {
            _world = GameWorld.Instance;
            _sprite ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/WorldSprite.gdshader") };
            _spriteAdd ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/WorldSpriteAdd.gdshader") };
            Register(_sprite); Register(_spriteAdd);
            GetTree().NodeAdded += OnNodeAdded;
            Walk(_world);
        }

        private void Walk(Node n)
        {
            OnNodeAdded(n);
            foreach (Node c in n.GetChildren()) Walk(c);
        }

        /// <summary>Material mit Lift.gdshaderinc: feste Werte einmal setzen, danach jeden Frame die Spieler.</summary>
        public void Register(ShaderMaterial m)
        {
            if (m == null || !_materials.Add(m)) return;
            m.SetShaderParameter("terrain_tex", _terrainTex);
            m.SetShaderParameter("terrain_slots", _slots);
            m.SetShaderParameter("chunk_px", _chunkPx);
            m.SetShaderParameter("ground_tex", _groundTex);
            m.SetShaderParameter("lift_on", true);
        }

        private static bool Lifts(Shader s) => s != null && s.Code.Contains("Lift.gdshaderinc");

        private void OnNodeAdded(Node n)
        {
            if (n is not CanvasItem item || n.HasMeta("no_lift")) return;
            if (_world == null || !_world.IsAncestorOf(n)) return;
            if (item.GetCanvasLayerNode() != null) return;   // Oberfläche

            switch (item.Material)
            {
                case null:
                    if (!item.UseParentMaterial) item.Material = _sprite;
                    break;
                case CanvasItemMaterial cm:
                    item.Material = cm.BlendMode == CanvasItemMaterial.BlendModeEnum.Add ? _spriteAdd : _sprite;
                    break;
                case ShaderMaterial sm when Lifts(sm.Shader):
                    Register(sm);
                    break;
                default:
                    return;   // fremder Shader: bleibt flach
            }
            Configure(item);
            _pending.Enqueue(item);   // Lage erst nach _Ready sicher (Position wird oft nach AddChild gesetzt)
        }

        /// <summary>Instanzwerte: Fußpunkt der sortierten Einheit und Art der Verdeckung.</summary>
        private void Configure(CanvasItem item)
        {
            var anchor = AnchorOf(item);
            int mode; Vector2 foot = Vector2.Zero;
            if (anchor == null || IsArea(anchor)) mode = 3;
            else
            {
                mode = anchor switch
                {
                    Combat.EnemyBase e when e.Flying => 2,
                    Combat.FloatingText => 2,
                    _ when IsFigure(anchor) => 1,
                    _ => 0,
                };
                foot = anchor.GlobalPosition + new Vector2(0f, FootLift) - ((item as Node2D)?.GlobalPosition ?? anchor.GlobalPosition);
                if (item != anchor && item is Node2D) _moving.Add((item, anchor, foot));
                if (anchor is Combat.EnemyBase { Flying: true } && item is not Combat.GroundShade && !_flyers.Exists(f => f.Item == item))
                    _flyers.Add((item, anchor));
            }
            if (mode == 2 && item is Combat.GroundShade) mode = 0;   // Schatten der Flieger liegt am Boden
            item.SetInstanceShaderParameter("lift_mode", mode);
            item.SetInstanceShaderParameter("lift_foot", foot);
            // Godot verwirft Zeichnungen, deren ungehobenes Rechteck außerhalb des Bildes liegt – hoch oben wäre die Figur
            // dann verschwunden, obwohl der Shader sie ins Bild hebt. Deshalb ein Prüfrechteck (lokal), das nach oben um die
            // größte Höhe reicht; Flächen ohne Einheit bekommen ein sehr großes.
            var cull = mode == 3 ? new Rect2(-20000f, -21500f, 40000f, 41500f) : new Rect2(-1024f, -1024f - MaxLift, 2048f, 2048f + MaxLift);
            RenderingServer.CanvasItemSetCustomRect(item.GetCanvasItem(), true, cull);
        }

        private const float MaxLift = 1500f;   // über der größten Höhe (BasinWorld.CoreTop 1200 + Kuppen)

        /// <summary>Die sortierte Einheit, zu der ein Zeichenobjekt gehört: direktes Kind eines y-sortierten Knotens.</summary>
        private Node2D AnchorOf(CanvasItem item)
        {
            Node n = item;
            while (n != null && n != _world)
            {
                var parent = n.GetParent();
                if (parent is Node2D p2 && p2.YSortEnabled) return n as Node2D;
                n = parent;
            }
            return null;
        }

        private static bool IsFigure(Node n) => n is Player or Combat.EnemyBase or Combat.Projectile or Combat.Enemies.EnemyProjectile
            or Abilities.SkillProjectile or Combat.ItemDrop or Combat.MaterialDrop or Legendary.FragmentDrop or Abilities.SkillPickup
            or Tombs.LifeOrb or Abilities.SkillMinion or Combat.SpiritMinion or Abilities.SkillDecoy or Combat.Merchant;

        // Flächen und Linien: je Ecke angehoben, liegen auf dem Boden
        private static bool IsArea(Node n) => n is Abilities.SkillZone or Abilities.LightningArc or Combat.FireRing
            or Combat.Enemies.BlastEffect or Legendary.FoeTelegraph or Combat.AbilityEffect or Abilities.ElementFx or Abilities.BendingForm;

        public override void _Process(double delta)
        {
            // Neu hinzugekommene: Fußpunkt nach _Ready noch einmal genau
            for (int k = _pending.Count; k > 0; k--)
            {
                var item = _pending.Dequeue();
                if (!IsInstanceValid(item) || !item.IsInsideTree()) continue;
                for (int i = _moving.Count - 1; i >= 0; i--) if (_moving[i].Item == item) _moving.RemoveAt(i);
                if (item.Material is ShaderMaterial sm && Lifts(sm.Shader)) Register(sm);   // z. B. Umriss aus FigureReadability
                Configure(item);
            }
            // Bewegliche Teile (Waffen, Umlaufbahnen): Fußpunkt der Einheit nachführen
            for (int i = _moving.Count - 1; i >= 0; i--)
            {
                var (item, anchor, off) = _moving[i];
                if (!IsInstanceValid(item) || !IsInstanceValid(anchor) || !item.IsInsideTree()) { _moving[i] = _moving[^1]; _moving.RemoveAt(_moving.Count - 1); continue; }
                var now = anchor.GlobalPosition + new Vector2(0f, FootLift) - ((Node2D)item).GlobalPosition;
                if (now.DistanceSquaredTo(off) < 4f) continue;
                item.SetInstanceShaderParameter("lift_foot", now);
                _moving[i] = (item, anchor, now);
            }
            UpdateFlyers((float)delta);
            UpdatePlayers();
        }

        // Flieger halten Abstand zum Gelände: Die Flughöhe steigt sofort mit dem Boden, sinkt aber langsam (kein Sprung an
        // Felskanten). lift_air ist der Unterschied zur Bodenhöhe am Fußpunkt, die der Shader selbst liest.
        private readonly List<(CanvasItem Item, Node2D Anchor)> _flyers = new();
        private readonly Dictionary<Node2D, float> _flight = new();

        private void UpdateFlyers(float dt)
        {
            for (int i = _flyers.Count - 1; i >= 0; i--)
            {
                var (item, anchor) = _flyers[i];
                if (!IsInstanceValid(item) || !IsInstanceValid(anchor) || !item.IsInsideTree())
                {
                    _flyers.RemoveAt(i);
                    if (IsInstanceValid(anchor) == false) _flight.Remove(anchor);
                    continue;
                }
                float h = LiftAt(anchor.GlobalPosition);
                if (!_flight.TryGetValue(anchor, out float f)) f = h;
                f = Mathf.Max(h, Mathf.Lerp(f, h, 1f - Mathf.Exp(-dt * 1.2f)));
                _flight[anchor] = f;
                item.SetInstanceShaderParameter("lift_air", f - h);
            }
        }

        private readonly Vector4[] _seeFoot = new Vector4[4], _seeAt = new Vector4[4];

        private void UpdatePlayers()
        {
            System.Array.Clear(_seeFoot); System.Array.Clear(_seeAt);
            int i = 0;
            foreach (Node n in GetTree().GetNodesInGroup("player"))
            {
                if (n is not Player p || i >= 4 || !p.Visible) continue;
                var foot = p.GlobalPosition + new Vector2(0f, FootLift);
                float h = _terrain.HeightSmooth(foot);
                _seeFoot[i] = new Vector4(foot.X, foot.Y, h, 1f);
                _seeAt[i] = new Vector4(p.GlobalPosition.X, p.GlobalPosition.Y - h, SeeRadius, 0f);
                i++;
            }
            foreach (var m in _materials)
            {
                m.SetShaderParameter("see_foot", _seeFoot);
                m.SetShaderParameter("see_at", _seeAt);
            }
        }

        public const float UphillSlow = 0.2f;     // bergauf abseits der Wege höchstens so viel langsamer

        /// <summary>
        /// Tempo am Hang: bergauf abseits der Wege bis zu <see cref="UphillSlow"/> langsamer (volle Bremse bei der steilsten
        /// begehbaren Steigung), bergab und auf Wegen nicht. 1 ohne Schrägsicht.
        /// </summary>
        public static float SlopeFactor(Vector2 origin, Vector2 dir)
        {
            if (_instance == null || dir.LengthSquared() < 1f) return 1f;
            var t = _instance._terrain;
            var foot = origin + new Vector2(0f, FootLift);
            if (t.RoadDistance(foot) < TerrainMap.RoadFree) return 1f;
            var d = dir.Normalized() * 24f;
            float rise = (t.HeightSmooth(foot + d) - t.HeightSmooth(foot)) / 24f;
            return 1f - UphillSlow * TerrainMap.Smooth(0.05f, TerrainMap.Walkable, rise);
        }

        /// <summary>Hält eine Felswand hier ein Geschoss auf? (Ursprung auf Hüfthöhe, der Boden darunter liegt FootLift tiefer.)</summary>
        public static bool Blocks(Vector2 origin) => _instance != null && _instance._terrain.IsWall(origin + new Vector2(0f, FootLift));

        /// <summary>Höhe, um die ein Punkt der Spielebene angehoben gezeichnet wird (Kamera, Zielen). 0 ohne Schrägsicht.</summary>
        public static float LiftAt(Vector2 origin) => _instance == null ? 0f : _instance._terrain.HeightSmooth(origin + new Vector2(0f, FootLift));
    }
}
