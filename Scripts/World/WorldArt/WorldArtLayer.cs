using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Core;

namespace SurvivorGame.WorldArt
{
    /// <summary>
    /// Weltgrafik im Stil der Stilprobe für alle Biome.
    ///
    ///   1. Boden    – ein Rechteck über dem sichtbaren Bereich mit Shader (Shaders/WorldGround.gdshader).
    ///                 Die Biome der geladenen Chunks stehen in einer kleinen Textur um die Kamera
    ///                 (1 Pixel je Kachel: R = Biom + 1, G = Wald, B = Wasser), Höhe und Wege in einem
    ///                 Texturstapel mit einer Lage je Chunk (Terrain.TerrainMap); der Shader malt daraus
    ///                 je Biom Boden, Halme, Blumen, Ufer mit Schaum, Lavaadern, Schnee usw. in exakten
    ///                 Palettenfarben und verschiebt die Biomgrenzen weich.
    ///   2. Objekte  – Sprites aus Assets/World/Objects (Tools/WorldArt/Export-WorldSprites.ps1), nach
    ///                 Gruppen (set) je Biom verteilt (BiomeObjects), je Chunk deterministisch aus dem Seed,
    ///                 y-sortiert mit den Figuren. Stämme, Pfosten, Felsen und Büsche haben Kollision
    ///                 (Ebene 6), nur Schilf nicht. Abseits der Wege steht deshalb viel im Weg. Steht ein Spieler hinter einem Baum, wird er durchsichtig.
    ///   3. Schatten – Schattenmasken auf einer Ebene über dem Boden; der Shader ersetzt jede Farbe
    ///                 darunter durch ihre nächstdunklere Palettenfarbe (Shaders/PaletteShadow.gdshader).
    /// </summary>
    public partial class WorldArtLayer : Node2D
    {
        private const string ObjectDir   = "res://Assets/World/Objects/";
        private const string GroundPath  = "res://Shaders/WorldGround.gdshader";
        private const string ShadowPath  = "res://Shaders/PaletteShadow.gdshader";
        private const string WindPath    = "res://Shaders/WindSway.gdshader";
        private const string ObjectPath  = "res://Shaders/WorldObject.gdshader";
        private const int    BiomeSize   = 128;  // Kacheln je Seite der Biomtextur (128 × 64 px = 8192 px)
        private const int    Recenter    = 16;   // ab so vielen Kacheln Abstand wird die Textur neu ausgerichtet
        private const float  SortLift    = 40f;  // Spieler-Ursprung liegt mittig im Sprite, die Füße ~40 px tiefer
        public const float   TreeScale   = 1.25f; // Bäume größer (Maßstab zu den Massiven)
        public  const uint   SolidLayer  = 1u << 5; // Physik-Ebene 6: Stämme und Felsen
        private const float  PlaceCell   = 72f;

        private sealed class ObjDef
        {
            public string Name, Kind, Set;
            public Texture2D Tex, Shadow;
            public Vector2 Base, ShadowOffset, Size;
            public float Radius;
        }

        private sealed class PlacedObj
        {
            public ObjDef   Def;
            public Sprite2D Sprite;
            public Vector2  Base;
        }

        private sealed class ChunkArt
        {
            public Node2D Objects, Shadows;
            public Node   Cliffs;   // Felswände (TerrainMap)
            public Node   Shore;    // Uferkante (WaterMap)
            public Node2D Flat;     // Brücken und Trittsteine, deren Mitte in diesem Chunk liegt
            public readonly List<Crossing> Crossings = new();

            public void DropCrossings()
            {
                Flat?.QueueFree();
                foreach (var c in Crossings) Crossing.Remove(c);
                Crossings.Clear();
            }
            public readonly List<PlacedObj> Trees = new();
        }

        private MapGenerator _map;
        private Terrain.TerrainMap _terrain;   // Höhe, Felswände, Wege
        private Texture2DArray _terrainTex;    // je Chunk eine Lage: R Höhe, G Wegnähe, B Fels, A 1 = Gelände
        private Texture2DArray _groundTex;     // dasselbe je Bodenpunkt (Shaders/Lift.gdshaderinc)
        private const int    TerrainSlots = 10;  // Lagen je Achse (mehr als gleichzeitig geladen sein können)
        private readonly bool[] _slotUsed = new bool[TerrainSlots * TerrainSlots];
        private Image        _flatLayer;
        private WaterMap     _water;    // Uferkante: Kollision, Stege

        /// <summary>Ufer der aktuellen Welt (null außerhalb der Runde).</summary>
        public static WaterMap Water { get; private set; }
        private Node2D       _entities, _objRoot, _shadowRoot, _ground;
        private ShaderMaterial _groundMat, _shadowMat, _windTree, _windBush, _stillMat;
        private ImageTexture _biomeTex;
        private byte[]       _biomeBuf;
        private Vector2I     _biomeOrigin = new(int.MinValue, int.MinValue);
        private bool         _biomeDirty = true;
        private float        _biomeTimer;

        private readonly List<ObjDef> _trees = new(), _bushes = new(), _rocks = new();
        private readonly Dictionary<string, List<ObjDef>> _sets = new();

        /// <summary>Objekte je Biom: Gruppe, Wahrscheinlichkeit je 72-px-Zelle, Platzbedarf (Radius).</summary>
        private static readonly Dictionary<BiomeType, (string Set, float P, float Rad)[]> BiomeObjects = new()
        {
            { BiomeType.Highland,        new[] { ("pine", 0.010f, 62f), ("bush", 0.10f, 30f), ("rock", 0.018f, 26f), ("boulder", 0.002f, 70f) } },
            { BiomeType.WetMeadow,       new[] { ("reeds", 0.12f, 26f), ("bush", 0.08f, 30f), ("swamptree", 0.006f, 62f), ("rock", 0.004f, 26f) } },
            { BiomeType.Island,          new[] { ("palm", 0.06f, 50f), ("bush", 0.03f, 30f), ("rock", 0.01f, 26f) } },
            { BiomeType.Swamp,           new[] { ("swamptree", 0.10f, 62f), ("deadtree", 0.035f, 50f), ("reeds", 0.14f, 26f) } },
            { BiomeType.Desert,          new[] { ("cactus", 0.035f, 34f), ("drybush", 0.03f, 30f), ("sandstone", 0.03f, 30f) } },
            { BiomeType.SemiDesert,      new[] { ("drybush", 0.08f, 30f), ("cactus", 0.015f, 34f), ("rock", 0.02f, 26f), ("sandstone", 0.02f, 30f) } },
            { BiomeType.IceWaste,        new[] { ("icerock", 0.03f, 30f), ("snowpine", 0.015f, 62f), ("crystal", 0.01f, 24f), ("snowbush", 0.02f, 30f) } },
            { BiomeType.FrozenWater,     new[] { ("icerock", 0.006f, 30f) } },
            { BiomeType.FrostCoast,      new[] { ("snowrock", 0.03f, 30f), ("icerock", 0.03f, 30f), ("snowbush", 0.02f, 30f), ("dryreeds", 0.02f, 26f) } },
            { BiomeType.GlacierShore,    new[] { ("icerock", 0.05f, 30f), ("crystal", 0.03f, 24f) } },
            { BiomeType.ColdSteppe,      new[] { ("snowpine", 0.025f, 62f), ("pine", 0.012f, 62f), ("dryreeds", 0.03f, 26f), ("drybush", 0.04f, 30f), ("snowrock", 0.02f, 30f) } },
            { BiomeType.Volcano,         new[] { ("basalt", 0.07f, 30f), ("chartree", 0.03f, 50f) } },
            { BiomeType.AshPlain,        new[] { ("ashrock", 0.04f, 28f), ("chartree", 0.03f, 50f), ("basalt", 0.01f, 30f) } },
            { BiomeType.AshSnowSlope,    new[] { ("ashrock", 0.03f, 28f), ("snowrock", 0.03f, 30f), ("chartree", 0.02f, 50f) } },
            { BiomeType.ScarredSlope,    new[] { ("chartree", 0.05f, 50f), ("basalt", 0.03f, 30f), ("drybush", 0.03f, 30f), ("ashrock", 0.02f, 28f) } },
            { BiomeType.DragonGraveyard, new[] { ("ribs", 0.015f, 95f), ("tusk", 0.02f, 40f), ("bonerock", 0.04f, 28f), ("drybush", 0.02f, 30f) } },
            { BiomeType.CooledLava,      new[] { ("basalt", 0.03f, 30f), ("ashrock", 0.02f, 28f) } },
            { BiomeType.HeroTomb,        new[] { ("monolith", 0.025f, 30f), ("rock", 0.01f, 26f) } },
        };

        // Gebirge nach Höhenstufe: Bergwald – Sträucher – Geröll (TerrainMap.TreeLine, ShrubLine)
        private static readonly (string Set, float P, float Rad)[][] MountainObjects =
        {
            new[] { ("pine", 0.13f, 62f), ("leaf", 0.05f, 62f), ("bush", 0.13f, 30f), ("rock", 0.02f, 26f) },
            new[] { ("pine", 0.02f, 62f), ("bush", 0.12f, 30f), ("drybush", 0.05f, 30f), ("rock", 0.05f, 26f) },
            new[] { ("rock", 0.12f, 26f), ("boulder", 0.02f, 70f), ("drybush", 0.02f, 30f) },
        };
        private static readonly (string Set, float P, float Rad)[][] IceMountainObjects =
        {
            new[] { ("snowpine", 0.13f, 62f), ("snowbush", 0.13f, 30f), ("snowrock", 0.03f, 30f) },
            new[] { ("snowpine", 0.03f, 62f), ("snowbush", 0.11f, 30f), ("snowrock", 0.06f, 30f), ("crystal", 0.01f, 24f) },
            new[] { ("snowrock", 0.11f, 30f), ("crystal", 0.04f, 24f), ("icerock", 0.02f, 30f) },
        };
        private readonly Dictionary<Vector2I, ChunkArt> _chunks = new();
        private readonly Dictionary<Sprite2D, float> _faded = new();
        private readonly HashSet<Sprite2D> _fadeNow = new();

        // Lichtungen (z. B. um Händler): keine Bäume, Waldboden wird dort zur Wiese
        public const float MerchantClearing = 240f;   // Händlerlager (MerchantCamp.Bounds)
        private readonly List<Vector3> _clearings = new(); // x, y, Radius

        public override void _Ready()
        {
            _map      = GameWorld.Instance?.Map;
            _entities = GameWorld.Instance?.Entities;
            if (_map != null) { _terrain = GameWorld.Instance.Terrain; _water = new WaterMap(_map); Water = _water; }
            if (_map == null || _entities == null || !LoadDefinitions())
            {
                GD.PushError("Weltgrafik: Karte oder Sprites (Assets/World/Objects) fehlen – die Welt bleibt ohne Boden und Ufer.");
                QueueFree();
                return;
            }

            // 1. Boden (unterste Ebene)
            _groundMat = new ShaderMaterial { Shader = GD.Load<Shader>(GroundPath) };
            _ground = new Node2D { Name = "Ground", ZIndex = -9, ZAsRelative = false, Material = _groundMat, TextureFilter = TextureFilterEnum.Nearest };
            _ground.SetMeta("no_lift", true);
            _ground.Draw += DrawGround;
            AddChild(_ground);
            _biomeBuf = new byte[BiomeSize * BiomeSize * 4];
            _biomeTex = ImageTexture.CreateFromImage(Image.CreateFromData(BiomeSize, BiomeSize, false, Image.Format.Rgba8, _biomeBuf));
            _groundMat.SetShaderParameter("biome_tex", _biomeTex);
            _groundMat.SetShaderParameter("biome_soft", _biomeTex);
            _groundMat.SetShaderParameter("biome_size", (float)BiomeSize);
            _groundMat.SetShaderParameter("tile_px", (float)_map.TileSizePx);
            _groundMat.SetShaderParameter("snow_line", 680f);

            _flatLayer = Image.CreateEmpty(Terrain.TerrainMap.Side, Terrain.TerrainMap.Side, false, Image.Format.Rgbaf);
            var layers = new Godot.Collections.Array<Image>();
            for (int i = 0; i < TerrainSlots * TerrainSlots; i++) layers.Add(_flatLayer);
            _terrainTex = new Texture2DArray();
            _terrainTex.CreateFromImages(layers);
            _groundTex = new Texture2DArray();
            _groundTex.CreateFromImages(layers);

            // 3. Schatten (über dem Boden, unter Dörfern und Figuren)
            _shadowMat = new ShaderMaterial { Shader = GD.Load<Shader>(ShadowPath) };
            PaletteShadow.Apply(_shadowMat);
            // Ebene −7: über dem Boden von Dörfern und Lagern (−8), damit der Schatten-Shader deren Boden
            // in der Bildschirmkopie sieht (die automatische Kopie entsteht beim ersten Schatten)
            _shadowRoot = new Node2D { Name = "Shadows", ZIndex = -7, ZAsRelative = false };

            // Wind: Kronen wiegen sich (Bäume stärker, Büsche leicht), Felsen bleiben ohne
            var wind = GD.Load<Shader>(WindPath);
            _windTree = new ShaderMaterial { Shader = wind };
            _windTree.SetShaderParameter("amplitude", 2.0f);
            _windTree.SetShaderParameter("stiff", 0.40f);
            _windBush = new ShaderMaterial { Shader = wind };
            _windBush.SetShaderParameter("amplitude", 1.0f);
            _windBush.SetShaderParameter("stiff", 0.15f);
            _windBush.SetShaderParameter("speed", 1.7f);
            _stillMat = new ShaderMaterial { Shader = GD.Load<Shader>(ObjectPath) };

            // Alle lesen das Gelände (Licht, Nebel in der Tiefe): Shaders/HeightFog.gdshaderinc
            foreach (var mat in TerrainMaterials)
            {
                mat.SetShaderParameter("terrain_tex", _terrainTex);
                mat.SetShaderParameter("terrain_slots", TerrainSlots);
                mat.SetShaderParameter("fog_reach", 1.7f);
                mat.SetShaderParameter("chunk_px", (float)(_map.ChunkSize * _map.TileSizePx));
            }
            AddChild(_shadowRoot);
            var elevation = new Terrain.Elevation { Name = "Elevation" };
            elevation.Setup(_terrain, _terrainTex, _groundTex, TerrainSlots, _map.ChunkSize * _map.TileSizePx, TerrainMaterials);
            AddChild(elevation);
            AddChild(new Terrain.Lookouts { Name = "Lookouts" });

            // 2. Objekte: in den y-sortierten Entities, damit Figuren davor und dahinter laufen
            _objRoot = new Node2D { Name = "WorldArtObjects", YSortEnabled = true };
            _entities.AddChild(_objRoot);

            _map.ChunkGenerated += OnChunkGenerated;
            _map.ChunkUnloaded  += OnChunkUnloaded;
            WaterMap.PassagesChanged += OnPassagesChanged;
            foreach (var c in new List<Vector2I>(_map.LoadedChunks)) BuildChunk(c);
            AddChild(new WaterGuard { Name = "WaterGuard" });   // wer doch im Wasser steht, kommt ans Ufer
            Callable.From(FreePlayers).CallDeferred();

            // Spieler und Gegner stoßen an Stämme, Felsen und Ufer (fliegende Gegner nicht)
            _entities.ChildEnteredTree += EnableSolidCollision;
            _entities.ChildEnteredTree += OnEntityAdded;
            foreach (Node n in _entities.GetChildren()) { EnableSolidCollision(n); OnEntityAdded(n); }
        }

        public override void _ExitTree()
        {
            if (_map != null) { _map.ChunkGenerated -= OnChunkGenerated; _map.ChunkUnloaded -= OnChunkUnloaded; }
            WaterMap.PassagesChanged -= OnPassagesChanged;
            if (Water == _water) Water = null;
            WaterMap.Reset();
            if (_entities != null && IsInstanceValid(_entities)) { _entities.ChildEnteredTree -= EnableSolidCollision; _entities.ChildEnteredTree -= OnEntityAdded; }
            if (_objRoot != null && IsInstanceValid(_objRoot)) _objRoot.QueueFree();
        }

        private static void EnableSolidCollision(Node n)
        {
            if (n is Player p) p.CollisionMask |= SolidLayer | WaterMap.Layer;
            else if (n is Combat.EnemyBase e && !e.Flying) e.CollisionMask |= SolidLayer | WaterMap.Layer;
        }

        /// <summary>Spielstände aus der Zeit vor dem neuen Gelände: Wer jetzt in einer Felswand stünde, rückt daneben.</summary>
        private void FreePlayers()
        {
            var foot = new Vector2(0f, SortLift);
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p) p.GlobalPosition = _terrain.NearestOpen(p.GlobalPosition + foot) - foot;
        }

        // ─── Lichtungen ───────────────────────────────────────────────────

        /// <summary>Ein Händler erscheint: um ihn herum bildet der Wald eine Lichtung.</summary>
        private void OnEntityAdded(Node n)
        {
            if (n is Combat.Merchant m)
                Callable.From(() => { if (IsInstanceValid(m)) AddClearing(m.GlobalPosition, MerchantClearing); }).CallDeferred();
        }

        private bool InClearing(Vector2 pos, float scale = 1f)
        {
            foreach (var c in _clearings)
            {
                float r = c.Z * scale;
                if (new Vector2(c.X, c.Y).DistanceSquaredTo(pos) < r * r) return true;
            }
            return false;
        }

        /// <summary>
        /// Lichtung anlegen: Betroffene Chunks werden neu aufgebaut (ohne Bäume im Kreis). Die alten
        /// Objekte blenden kurz aus, damit vor den Augen des Spielers nichts „wegploppt“.
        /// </summary>
        public void AddClearing(Vector2 center, float radius)
        {
            foreach (var c in _clearings)
                if (new Vector2(c.X, c.Y).DistanceSquaredTo(center) < 1f) return;
            _clearings.Add(new Vector3(center.X, center.Y, radius));
            _biomeDirty = true;
            _biomeTimer = 0f;

            float chunkPx = _map.ChunkSize * _map.TileSizePx;
            float reach = radius + 80f; // Kronen ragen über den Fußpunkt hinaus
            var c0 = new Vector2I(Mathf.FloorToInt((center.X - reach) / chunkPx), Mathf.FloorToInt((center.Y - reach) / chunkPx));
            var c1 = new Vector2I(Mathf.FloorToInt((center.X + reach) / chunkPx), Mathf.FloorToInt((center.Y + reach) / chunkPx));
            for (int cx = c0.X; cx <= c1.X; cx++)
                for (int cy = c0.Y; cy <= c1.Y; cy++)
                {
                    var chunk = new Vector2I(cx, cy);
                    if (!_chunks.TryGetValue(chunk, out var old)) continue;
                    foreach (var tr in old.Trees) _faded.Remove(tr.Sprite);
                    _chunks.Remove(chunk);
                    old.Shadows.QueueFree();
                    old.Cliffs?.QueueFree();
                    old.Shore?.QueueFree();
                    old.DropCrossings();
                    var solid = old.Objects.GetNodeOrNull("Solid");
                    if (solid != null) solid.QueueFree();
                    BuildChunk(chunk);
                    // Alte Kopie ausblenden: Die neue liegt in der Sortierung darüber (Unverändertes sieht gleich aus, Entferntes verschwindet weich)
                    var tween = old.Objects.CreateTween();
                    tween.TweenProperty(old.Objects, "modulate:a", 0f, 0.6f);
                    tween.TweenCallback(Callable.From(old.Objects.QueueFree));
                }
        }

        public override void _Process(double delta)
        {
            UpdateBiomeTexture((float)delta);
            _ground.QueueRedraw();
            _terrain.Prepare(VisibleWorldRect().GetCenter());
            UpdateCanopies((float)delta);
            UpdateFog();
        }

        private ShaderMaterial[] TerrainMaterials => new[] { _groundMat, _shadowMat, _windTree, _windBush, _stillMat };
        private float _fogEye = -1f;

        /// <summary>
        /// Dunst (Docs/Gelaende_Zielbild.md): immer leichter Dunst nach Entfernung zur Bildmitte, dazu Talnebel
        /// nur für das, was tiefer liegt als alle Spieler (Höhe des tiefsten). Gegner, Geschosse und Beute bleiben klar.
        /// </summary>
        private void UpdateFog()
        {
            float eye = float.MaxValue;
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && !p.IsDead) eye = Mathf.Min(eye, Terrain.Elevation.LiftAt(p.GlobalPosition));
            if (eye == float.MaxValue) eye = 0f;
            Vector2 center = GetViewport().GetCamera2D()?.GetScreenCenterPosition() ?? Vector2.Zero;
            // Gleitend nachziehen (Bildraten-unabhängig); nach einem Sprung (Fähre, Teleport) sofort
            float k = 1f - Mathf.Exp(-3f * (float)GetProcessDeltaTime());
            _fogEye = _fogEye < 0f || Mathf.Abs(eye - _fogEye) > 200f ? eye : Mathf.Lerp(_fogEye, eye, k);
            foreach (var mat in TerrainMaterials)
            {
                mat.SetShaderParameter("haze_on", true);
                mat.SetShaderParameter("haze_center", center);
                mat.SetShaderParameter("fog_eye", _fogEye);
                mat.SetShaderParameter("fog_strength", 1f);
            }
        }

        // ─── 1. Boden ─────────────────────────────────────────────────────

        private Rect2 VisibleWorldRect()
        {
            Transform2D inv = GetViewport().GetCanvasTransform().AffineInverse();
            return inv * GetViewportRect();
        }

        private void DrawGround() => _ground.DrawRect(VisibleWorldRect().Grow(64f), Colors.White);

        private void UpdateBiomeTexture(float dt)
        {
            Vector2 center = VisibleWorldRect().GetCenter();
            var ct = new Vector2I(Mathf.FloorToInt(center.X / _map.TileSizePx), Mathf.FloorToInt(center.Y / _map.TileSizePx));
            var wanted = ct - new Vector2I(BiomeSize / 2, BiomeSize / 2);
            bool moved = Mathf.Abs(wanted.X - _biomeOrigin.X) > Recenter || Mathf.Abs(wanted.Y - _biomeOrigin.Y) > Recenter;
            _biomeTimer -= dt;
            if (!moved && !(_biomeDirty && _biomeTimer <= 0f)) return;
            if (moved) _biomeOrigin = wanted;
            _biomeDirty = false;
            _biomeTimer = 0.2f;

            System.Array.Clear(_biomeBuf, 0, _biomeBuf.Length);
            int cs = _map.ChunkSize;
            int c0x = Mathf.FloorToInt((float)_biomeOrigin.X / cs), c0y = Mathf.FloorToInt((float)_biomeOrigin.Y / cs);
            int c1x = Mathf.FloorToInt((float)(_biomeOrigin.X + BiomeSize - 1) / cs), c1y = Mathf.FloorToInt((float)(_biomeOrigin.Y + BiomeSize - 1) / cs);
            for (int cx = c0x; cx <= c1x; cx++)
                for (int cy = c0y; cy <= c1y; cy++)
                {
                    var chunk = new Vector2I(cx, cy);
                    if (!_map.IsChunkLoaded(chunk)) continue;
                    byte[] data = _map.GetChunkBiomeData(chunk);
                    if (data == null) continue;
                    for (int ly = 0; ly < cs; ly++)
                    {
                        int ty = cy * cs + ly - _biomeOrigin.Y;
                        if (ty < 0 || ty >= BiomeSize) continue;
                        for (int lx = 0; lx < cs; lx++)
                        {
                            int tx = cx * cs + lx - _biomeOrigin.X;
                            if (tx < 0 || tx >= BiomeSize) continue;
                            var b = (BiomeType)data[ly * cs + lx];
                            // Bäche zeichnet der Shader als feine Linie (UploadTerrain), die Kachel bekommt den Boden daneben
                            if (b is BiomeType.Shallows or BiomeType.FrozenWater) b = _map.Basins.Ground(cx * cs + lx, cy * cs + ly);
                            if (b == BiomeType.Forest)
                            {
                                var mid = new Vector2(cx * cs + lx + 0.5f, cy * cs + ly + 0.5f) * _map.TileSizePx;
                                if (_terrain.InGlade(mid) || (_clearings.Count > 0 && InClearing(mid, 0.85f))) b = BiomeType.Meadow;
                            }
                            int i = (ty * BiomeSize + tx) * 4;
                            _biomeBuf[i] = (byte)((int)b + 1);                         // Biom (0 = nicht geladen)
                            if (b == BiomeType.Forest) _biomeBuf[i + 1] = 255;         // Waldanteil (weich)
                            if (b is BiomeType.Water or BiomeType.FrozenWater) _biomeBuf[i + 2] = 255; // Ufer
                            else if (b == BiomeType.Shallows) _biomeBuf[i + 2] = 60;
                            _biomeBuf[i + 3] = (byte)(b == BiomeType.Lava ? 255 : 0);  // Glut
                        }
                    }
                }
            _biomeTex.Update(Image.CreateFromData(BiomeSize, BiomeSize, false, Image.Format.Rgba8, _biomeBuf));
            _groundMat.SetShaderParameter("biome_origin", new Vector2(_biomeOrigin.X, _biomeOrigin.Y));
        }

        /// <summary>Höhe und Wege eines Chunks in seine Lage des Texturstapels schreiben.</summary>
        private void UploadTerrain(Vector2I chunk)
        {
            int slot = Mathf.PosMod(chunk.Y, TerrainSlots) * TerrainSlots + Mathf.PosMod(chunk.X, TerrainSlots);
            var t = _terrain.Get(chunk);
            const int side = Terrain.TerrainMap.Side; const float step = Terrain.TerrainMap.Step;
            // Bäche liegen am Bodenpunkt, bis zu South Texel südlich des Bildpunkts (größeres Feld lesen)
            const int bside = side + Terrain.TerrainMap.South + 8;
            var brook = _map.Basins.BrookField((Vector2)chunk * _map.ChunkSize * _map.TileSizePx - Vector2.One * step * 0.5f, step, bside);
            // Volle Genauigkeit: Aus der Höhe wird das Gefälle abgeleitet, halbe reicht dafür nicht (Schraffurmuster)
            var data = new float[side * side * 4];
            for (int i = 0; i < side * side; i++)
            {
                // Bach: Abstand zum Ufer, 0 = keiner in der Nähe (WorldGround.gdshader, brookAt)
                if (brook != null)
                {
                    int x = i % side, y = i / side;
                    int bi = Math.Min(bside - 1, y + Mathf.RoundToInt(t.Height[i] / step)) * bside + x;
                    data[i * 4 + 3] = 0.4f * (0.5f + 0.5f * brook[bi] / Generation.BasinMap.BrookReach);
                }
                data[i * 4]     = t.Height[i] / 1024f;
                data[i * 4 + 1] = 1f - t.Road[i] / Terrain.TerrainMap.RoadReach;
                data[i * 4 + 2] = t.Rock[i];
                data[i * 4 + 3] += 1f;
            }
            var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()).ToArray();
            _terrainTex.UpdateLayer(Image.CreateFromData(Terrain.TerrainMap.Side, Terrain.TerrainMap.Side, false, Image.Format.Rgbaf, bytes), slot);
            _slotUsed[slot] = true;

            // Dasselbe je Bodenpunkt: Licht, Fels, Wege und Bäche richten sich danach, Figuren werden um
            // diese Höhe angehoben (Shaders/Lift.gdshaderinc)
            var g = new float[side * side * 4];
            for (int i = 0; i < side * side; i++)
            {
                int x = i % side, y = i / side;
                g[i * 4]     = t.Ground[i] / 1024f;
                g[i * 4 + 1] = 1f - t.GroundRoad[i] / Terrain.TerrainMap.RoadReach;
                g[i * 4 + 2] = t.GroundRock[i];
                g[i * 4 + 3] = 1f + (brook != null ? 0.4f * (0.5f + 0.5f * brook[y * bside + x] / Generation.BasinMap.BrookReach) : 0f);
            }
            bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(g.AsSpan()).ToArray();
            _groundTex.UpdateLayer(Image.CreateFromData(side, side, false, Image.Format.Rgbaf, bytes), slot);
        }

        /// <summary>Bewuchs und Schatten ein-/ausblenden (Terrain.TerrainCheck, Bilder nur vom Boden).</summary>
        public static void ShowObjects(bool on)
        {
            var w = GameWorld.Instance.GetNode<WorldArtLayer>("WorldArt");
            w._objRoot.Visible = on; w._shadowRoot.Visible = on;
        }

        /// <summary>Stimmen die Lagen auf der Grafikkarte mit dem Gelände der geladenen Chunks überein? (Terrain.TerrainCheck)</summary>
        public static string CheckLayers()
        {
            var w = GameWorld.Instance.GetNode<WorldArtLayer>("WorldArt");
            int ok = 0; string bad = "";
            foreach (var c in w._chunks.Keys)
            {
                int slot = Mathf.PosMod(c.Y, TerrainSlots) * TerrainSlots + Mathf.PosMod(c.X, TerrainSlots);
                var img = w._terrainTex.GetLayerData(slot);
                var t = w._terrain.Get(c);
                float want = t.Height[65 * Terrain.TerrainMap.Side + 65], have = img.GetPixel(65, 65).R * 1024f;
                if (Mathf.Abs(want - have) < 6f) ok++; else bad += $" {c}:{want:0}/{have:0}";
            }
            return $"richtig={ok} falsch={bad}";
        }

        // ─── 2. Objekte ───────────────────────────────────────────────────

        private bool LoadDefinitions()
        {
            string jsonPath = ObjectDir + "objects.json";
            if (!FileAccess.FileExists(jsonPath)) return false;
            var parsed = Json.ParseString(FileAccess.GetFileAsString(jsonPath));
            if (parsed.VariantType != Variant.Type.Array) return false;

            foreach (Variant v in parsed.AsGodotArray())
            {
                var d = v.AsGodotDictionary();
                string name = d["name"].AsString();
                string kind = d["kind"].AsString();
                var def = new ObjDef
                {
                    Name   = name,
                    Kind   = kind,
                    Set    = d.ContainsKey("set") ? d["set"].AsString() : kind == "tree" ? "leaf" : kind,
                    Tex    = LoadTexture(ObjectDir + name + ".png"),
                    Shadow = d["shadow"].AsBool() ? LoadTexture(ObjectDir + name + "_shadow.png") : null,
                    Base   = new Vector2(d["baseX"].AsSingle(), d["baseY"].AsSingle()),
                    ShadowOffset = new Vector2(d["shX"].AsSingle(), d["shY"].AsSingle()),
                    Size   = new Vector2(d["w"].AsSingle(), d["h"].AsSingle()),
                    Radius = d["radius"].AsSingle(),
                };
                if (def.Tex == null) continue;
                if (!_sets.TryGetValue(def.Set, out var list)) _sets[def.Set] = list = new List<ObjDef>();
                list.Add(def);
                if (def.Set == "leaf") _trees.Add(def);
                else if (def.Set == "bush") _bushes.Add(def);
                else if (def.Set == "rock") _rocks.Add(def);
            }
            return _trees.Count > 0;
        }

        /// <summary>Importierte Textur, sonst direkt aus der PNG (falls der Editor sie noch nicht importiert hat).</summary>
        private static Texture2D LoadTexture(string path)
        {
            if (ResourceLoader.Exists(path)) return GD.Load<Texture2D>(path);
            var img = Image.LoadFromFile(ProjectSettings.GlobalizePath(path));
            return img == null || img.IsEmpty() ? null : ImageTexture.CreateFromImage(img);
        }

        /// <summary>Ein Steg kam hinzu oder fiel weg: Uferkante der betroffenen Chunks neu bauen.</summary>
        private void OnPassagesChanged(Rect2 rect)
        {
            float chunkPx = _map.ChunkSize * _map.TileSizePx;
            Rect2 r = rect.Grow(_map.TileSizePx * 2f);
            var c0 = new Vector2I(Mathf.FloorToInt(r.Position.X / chunkPx), Mathf.FloorToInt(r.Position.Y / chunkPx));
            var c1 = new Vector2I(Mathf.FloorToInt(r.End.X / chunkPx), Mathf.FloorToInt(r.End.Y / chunkPx));
            for (int cx = c0.X; cx <= c1.X; cx++)
                for (int cy = c0.Y; cy <= c1.Y; cy++)
                {
                    if (!_chunks.TryGetValue(new Vector2I(cx, cy), out var art)) continue;
                    art.Shore?.QueueFree();
                    art.Shore = _water.BuildBody(new Vector2I(cx, cy), Villages.VillageArt.CollisionLift);
                    if (art.Shore != null) AddChild(art.Shore);
                }
        }

        private void OnChunkGenerated(Vector2I chunk)
        {
            _biomeDirty = true;
            BuildChunk(chunk);
        }

        private void OnChunkUnloaded(Vector2I chunk)
        {
            _biomeDirty = true;
            if (!_chunks.TryGetValue(chunk, out var art)) return;
            foreach (var t in art.Trees) _faded.Remove(t.Sprite);
            art.Objects.QueueFree();
            art.Shadows.QueueFree();
            art.Cliffs?.QueueFree();
            art.Shore?.QueueFree();
            _chunks.Remove(chunk);
            art.DropCrossings();
        }

        private void BuildChunk(Vector2I chunk)
        {
            if (_chunks.ContainsKey(chunk)) return;
            byte[] data = _map.GetChunkBiomeData(chunk);
            if (data == null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();

            int cs = _map.ChunkSize;
            float tp = _map.TileSizePx, chunkPx = cs * tp;
            var rng = new RandomNumberGenerator
            {
                Seed = (ulong)(uint)((chunk.X * 73856093) ^ (chunk.Y * 19349663) ^ (_map.Seed * 83492791) ^ 0x2B7E15)
            };

            var art = new ChunkArt
            {
                Objects = new Node2D { Name = $"C{chunk.X}_{chunk.Y}", YSortEnabled = true },
                Shadows = new Node2D { Name = $"C{chunk.X}_{chunk.Y}" },
            };
            StaticBody2D body = null;
            var taken = new List<Vector3>(); // x, y, Radius
            var players = new List<Vector2>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Node2D p) players.Add(p.GlobalPosition);
            if (GameState.Instance?.SpawnPosition is Vector2 sp) players.Add(sp);

            UploadTerrain(chunk);
            var villages = Villages.VillageManager.Instance;
            var forges   = GameWorld.Instance?.Forges;
            var pois     = GameWorld.Instance?.Pois;
            var tombs    = GameWorld.Instance?.HeroTombs;
            int cells = (int)(chunkPx / PlaceCell);
            Vector2 origin = new Vector2(chunk.X, chunk.Y) * chunkPx;
            var crossings = _terrain.CrossingsNear(new Rect2(origin, new Vector2(chunkPx, chunkPx)).Grow(600f));

            for (int gy = 0; gy < cells; gy++)
                for (int gx = 0; gx < cells; gx++)
                {
                    // Zufallszahlen immer gleich viele ziehen → gleiche Verteilung bei jedem Laden
                    Vector2 pos = origin + new Vector2((gx + rng.Randf()) * PlaceCell, (gy + rng.Randf()) * PlaceCell);
                    float r = rng.Randf();
                    uint pick = rng.Randi();

                    var tile = new Vector2I(Mathf.FloorToInt(pos.X / tp), Mathf.FloorToInt(pos.Y / tp));
                    int lx = tile.X - chunk.X * cs, ly = tile.Y - chunk.Y * cs;
                    if (lx < 0 || ly < 0 || lx >= cs || ly >= cs) continue;
                    var here = (BiomeType)data[ly * cs + lx];

                    List<ObjDef> pool = null; float rad = 0f;
                    if (here is BiomeType.Meadow or BiomeType.Forest)
                    {
                        // Weiche Biomgewichte aus der Umgebung: Bäume dünnen am Waldrand aus, Büsche säumen ihn
                        int forestN = 0, meadowN = 0;
                        for (int dy = -2; dy <= 2; dy++)
                            for (int dx = -2; dx <= 2; dx++)
                            {
                                var b = _map.GetBiomeAtTile(tile + new Vector2I(dx, dy));
                                if (b == BiomeType.Forest) forestN++;
                                else if (b == BiomeType.Meadow) meadowN++;
                            }
                        float forest = forestN / 25f, meadow = meadowN / 25f, edge = 4f * forest * (1f - forest);
                        // Büsche stehen in Gruppen: mal dichter, mal offen
                        float clump = 1f + 1.1f * _terrain.Noise(pos.X / 420f, pos.Y / 420f, 61);
                        float pTree = forest * 0.24f + meadow * 0.004f;
                        float pBush = pTree + clump * (edge * 0.08f + meadow * 0.09f + forest * 0.30f);
                        float pRock = pBush + forest * 0.028f + meadow * 0.008f;
                        // Lichtungen: innen nur vereinzelt ein Busch, keine Bäume
                        if (here == BiomeType.Forest && _terrain.InGlade(pos, 30f)) { pTree = 0f; pBush = 0.02f; pRock = 0.025f; }

                        if (r < pTree)      { pool = _trees;  rad = 62f; }
                        else if (r < pBush) { pool = _bushes; rad = 30f; }
                        else if (r < pRock) { pool = _rocks;  rad = 26f; }
                        else continue;
                    }
                    else if (RulesFor(here, pos) is { } rules)
                    {
                        // Am Ufer nichts in den Sand stellen (außer Schilf)
                        float acc = 0f;
                        foreach (var rule in rules)
                        {
                            acc += rule.P;
                            if (r < acc) { _sets.TryGetValue(rule.Set, out pool); rad = rule.Rad; break; }
                        }
                        if (pool == null) continue;
                        if (pool[0].Set != "reeds" && NearWater(tile)) continue;
                        if (tombs != null && tombs.IsTombSite(pos, 1200f)) continue;   // ganze Grabinsel frei (Friedhof, Steg)
                    }
                    else continue;
                    if (pool == null || pool.Count == 0) continue;
                    // Nichts ins Wasser oder in die Lava stellen (die gezeichnete Uferlinie weicht von den Kacheln ab)
                    if (_water.Drawn(pos) is BiomeType.Water or BiomeType.Shallows or BiomeType.Lava) continue;
                    ObjDef def = pool[(int)(pick % (uint)pool.Count)];
                    float solid = SolidRadius(def);
                    if (_map.Basins.NearBrook(pos, solid + 14f)) continue;

                    // Wege bleiben auf voller Breite frei, an Felswänden wächst nichts
                    if (_terrain.RoadDistance(pos) < Terrain.RoadMap.HalfWidth + Mathf.Max(solid, 16f)) continue;
                    foreach (var c in crossings) if (c.DistanceTo(pos) < 60f + solid) { pool = null; break; }
                    if (pool == null) continue;
                    if (_terrain.IsWall(pos) || _terrain.IsWall(pos + new Vector2(0f, 24f)) || _terrain.IsWall(pos - new Vector2(0f, 24f))) continue;

                    // Frei halten: Spieler/Spawn, Dörfer, Legendäre Schmieden
                    bool blocked = false;
                    foreach (var p in players) if (p.DistanceSquaredTo(pos) < 200f * 200f) { blocked = true; break; }
                    if (blocked) continue;
                    if (villages != null && (villages.IsVillageSite(pos, 140f) || villages.IsPierSite(pos, 70f))) continue;
                    if (forges != null && forges.IsForgeSite(pos, 120f)) continue;
                    if (pois != null && pois.IsPoiSite(pos, 50f)) continue;
                    // Lichtung: innen frei, Büsche dürfen den Rand säumen
                    if (_clearings.Count > 0 && InClearing(pos, pool == _trees ? 1f : pool == _bushes ? 0.75f : 0.6f)) continue;

                    foreach (var q in taken)
                    {
                        float ddx = q.X - pos.X, ddy = (q.Y - pos.Y) * 1.4f, rr = rad + q.Z;
                        if (ddx * ddx + ddy * ddy < rr * rr * 0.8f) { blocked = true; break; }
                    }
                    if (blocked) continue;
                    taken.Add(new Vector3(pos.X, pos.Y, rad));

                    // Bäume sind etwa 25 % größer (Maßstab Figur 1 : Baum 4, Docs/Gelaende_Zielbild.md)
                    float grow = def.Kind == "tree" ? TreeScale : 1f;
                    var sprite = new Sprite2D
                    {
                        Texture       = def.Tex,
                        Centered      = false,
                        Position      = pos - new Vector2(0f, SortLift),
                        Scale         = new Vector2(grow, grow),
                        Offset        = new Vector2(-def.Base.X, -def.Base.Y + SortLift / grow), // nicht spiegeln: Licht kommt immer von oben links
                        TextureFilter = TextureFilterEnum.Nearest,
                        Material      = def.Kind == "tree" ? _windTree : def.Kind == "bush" ? _windBush : _stillMat,
                    };
                    art.Objects.AddChild(sprite);
                    if (def.Kind is "tree" or "post") art.Trees.Add(new PlacedObj { Def = def, Sprite = sprite, Base = pos });

                    if (def.Shadow != null)
                        art.Shadows.AddChild(new Sprite2D
                        {
                            Texture       = def.Shadow,
                            Centered      = false,
                            Position      = pos + def.ShadowOffset * grow,
                            Scale         = new Vector2(grow, grow),
                            Material      = _shadowMat,
                            TextureFilter = TextureFilterEnum.Nearest,
                        });

                    if (solid > 0f)
                    {
                        body ??= new StaticBody2D { Name = "Solid", CollisionLayer = SolidLayer, CollisionMask = 0 };
                        // Bäume und Pfosten: Kreis am Stammfuß; Felsen und Büsche: in der Mitte ihrer Grundfläche
                        float up = def.Kind == "rock" ? def.Radius * 0.35f : def.Kind == "bush" ? solid * 0.5f : 4f;
                        body.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = solid }, Position = pos - new Vector2(0f, up) });
                    }
                }

            art.Cliffs = _terrain.BuildBody(chunk, SolidLayer, Villages.VillageArt.CollisionLift);
            if (art.Cliffs != null) AddChild(art.Cliffs);
            // Brücken und Trittsteine vor der Uferkante, damit diese sie gleich ausspart
            foreach (var plan in crossings)
            {
                if (_map.WorldToChunk(plan.Mid) != chunk || Crossing.Resolve(_water, plan) is not { } c) continue;
                if (art.Flat == null) AddChild(art.Flat = new Node2D { Name = $"Crossings{chunk.X}_{chunk.Y}" });
                c.Build(art.Flat, art.Objects);
                Crossing.Add(c);
                art.Crossings.Add(c);
            }
            art.Shore = _water.BuildBody(chunk, Villages.VillageArt.CollisionLift);
            if (art.Shore != null) AddChild(art.Shore);

            if (body != null) art.Objects.AddChild(body);
            _objRoot.AddChild(art.Objects);
            _shadowRoot.AddChild(art.Shadows);
            _chunks[chunk] = art;
            BuildMs += watch.Elapsed.TotalMilliseconds; BuildCount++;
        }

        // Rechenzeiten (Terrain.TerrainCheck)
        public static double BuildMs { get; private set; }
        public static int BuildCount { get; private set; }

        /// <summary>Radius der Kollision: Büsche sind so breit wie ihr dichter Kern, Schilf lässt durch.</summary>
        private static float SolidRadius(ObjDef def) => def.Kind switch
        {
            "rock" => def.Radius * 0.75f,
            "bush" => def.Set is "reeds" or "dryreeds" ? 0f : def.Size.X * 0.15f,
            _      => def.Radius,
        };

        /// <summary>Was in diesem Biom wächst – im Gebirge nach Höhenstufe.</summary>
        private (string Set, float P, float Rad)[] RulesFor(BiomeType biome, Vector2 pos)
        {
            if (biome is not (BiomeType.Mountains or BiomeType.IceMountain)) return BiomeObjects.GetValueOrDefault(biome);
            float h = _terrain.Height(pos) + 25f * _terrain.Noise(pos.X / 300f, pos.Y / 300f, 62);
            int zone = h < Terrain.TerrainMap.TreeLine ? 0 : h < Terrain.TerrainMap.ShrubLine ? 1 : 2;
            return (biome == BiomeType.Mountains ? MountainObjects : IceMountainObjects)[zone];
        }

        /// <summary>Liegt Wasser in der Nähe (Uferstreifen bleibt frei)?</summary>
        private bool NearWater(Vector2I tile)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (_map.GetBiomeAtTile(tile + new Vector2I(dx, dy)) is BiomeType.Water) return true;
            return false;
        }

        // Steht ein Spieler hinter einem Baum, wird die Krone durchsichtig (weich ein- und ausgeblendet)
        private void UpdateCanopies(float dt)
        {
            _fadeNow.Clear();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
            {
                if (n is not Player pl) continue;
                Vector2 p = pl.GlobalPosition;
                Vector2I pc = _map.WorldToChunk(p);
                for (int cx = -1; cx <= 1; cx++)
                    for (int cy = -1; cy <= 1; cy++)
                    {
                        if (!_chunks.TryGetValue(pc + new Vector2I(cx, cy), out var art)) continue;
                        foreach (var t in art.Trees)
                        {
                            float dx = p.X - t.Base.X, dy = p.Y - t.Base.Y;
                            // Großzügiger Bereich (auch knapp neben und über der Krone), damit man im Wald den Überblick behält
                            if (Mathf.Abs(dx) < t.Def.Size.X * 0.5f + 14f && dy < -SortLift + 6f && dy > -t.Def.Base.Y * 1.1f - 12f)
                                _fadeNow.Add(t.Sprite);
                        }
                    }
            }

            foreach (var s in _fadeNow) if (!_faded.ContainsKey(s)) _faded[s] = 1f;
            var done = new List<Sprite2D>();
            foreach (var s in new List<Sprite2D>(_faded.Keys))
            {
                if (!IsInstanceValid(s)) { done.Add(s); continue; }
                float target = _fadeNow.Contains(s) ? 0.45f : 1f;
                float a = Mathf.MoveToward(_faded[s], target, dt * 3f);
                _faded[s] = a;
                s.Modulate = new Color(1f, 1f, 1f, a);
                if (a >= 1f && target >= 1f) done.Add(s);
            }
            foreach (var s in done) _faded.Remove(s);
        }
    }

    /// <summary>Paletten-Partner für den Schatten: jede Farbe → nächstdunklere Farbe ihrer Rampe.</summary>
    public static class PaletteShadow
    {
        // Farbe, Schattenfarbe (Palette B, 65 Farben)
        private static readonly string[] Pairs =
        {
            "1B051C:1B051C", "332039:1B051C", "4E415B:332039", "6A657D:4E415B", "9D8B7D:6A657D", "C9BCA7:9D8B7D", "FCF3D9:C9BCA7",
            "023728:161F30", "03532F:023728", "116E25:03532F", "428116:116E25", "67940C:428116", "9DB033:67940C", "CFD26C:9DB033",
            "393929:221810", "55543E:393929", "737058:55543E",
            "161F30:1B051C", "2E3E53:161F30", "50667A:2E3E53",
            "5F3029:221810", "814530:5F3029", "9F5F3A:814530", "BA8150:9F5F3A", "CFAB77:BA8150",
            "A85B05:814530", "CA7F08:A85B05", "E7A203:CA7F08", "FDCA3A:E7A203", "FFEC95:FDCA3A",
            "AD3202:8E0122", "CB5204:AD3202", "EA7105:CB5204", "FE9730:EA7105",
            "58081B:1B051C", "8E0122:58081B", "C50520:8E0122", "F90C17:C50520", "FF9FA2:F90C17",
            "BD776B:9F5F3A", "D79A85:BD776B", "EABCA2:D79A85", "F6DDC3:EABCA2",
            "1C1E5D:1B051C", "1F348D:1C1E5D", "1A51BD:1F348D", "2279DC:1A51BD", "45A2EC:2279DC", "86CAF4:45A2EC",
            "07697B:2E3E53", "03919D:07697B", "0DBBC0:03919D", "3DE2DD:0DBBC0", "A6F7EB:3DE2DD",
            "7C97A3:50667A", "96B8C3:7C97A3", "B5D4DB:96B8C3", "D6EDEE:B5D4DB",
            "250A3B:1B051C", "480B61:250A3B", "711883:480B61", "9B2F9D:711883", "C95BBA:9B2F9D", "EEA2D4:C95BBA",
            "221810:1B051C",
        };

        public static void Apply(ShaderMaterial mat)
        {
            var src = new Vector3[Pairs.Length];
            var dst = new Vector3[Pairs.Length];
            for (int i = 0; i < Pairs.Length; i++)
            {
                string[] p = Pairs[i].Split(':');
                Color a = new Color(p[0]), b = new Color(p[1]);
                src[i] = new Vector3(a.R, a.G, a.B);
                dst[i] = new Vector3(b.R, b.G, b.B);
            }
            mat.SetShaderParameter("pal_src", src);
            mat.SetShaderParameter("pal_dst", dst);
            mat.SetShaderParameter("pal_count", Pairs.Length);
        }
    }
}
