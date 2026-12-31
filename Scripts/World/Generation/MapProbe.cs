using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace SurvivorGame.Generation
{
    /// <summary>
    /// Kartenprobe der neuen Weltgenerierung (Scenes/Probe/MapProbe.tscn, mit F6 starten). Ändert nichts am Spiel.
    /// Ziehen = verschieben, Mausrad = Zoom, 1–4 = Biome, Höhe, Wasser, heutige Welt, R = neuer Seed, Pos1 = Start.
    ///
    ///   -- --check=7,21,99            Regeln, Rechenzeit und Speicher ohne Bild prüfen
    ///   -- --maps=Ordner --seeds=7,21 Karten als PNG speichern
    /// </summary>
    public partial class MapProbe : Node2D
    {
        private enum Layer { Biome, Height, Water, Today }

        private const int Tile = 64, Scale2 = 2;                  // Zellen je Kartenstück, Bildpunkte je Zelle
        private const int KeepBasins = 30, KeepTiles = 700;

        /// <summary>Hält die nahen Flussgebiete; jedes wird genau einmal berechnet, auch wenn mehrere Threads fragen.</summary>
        private sealed class Store
        {
            public readonly BasinWorld World;
            private readonly Dictionary<Vector2I, (Lazy<Basin> Basin, long Used)> _all = new();
            private long _clock;
            public Store(int seed) => World = new BasinWorld(seed);
            public int Loaded { get { lock (_all) return _all.Count; } }

            public Basin Get(Vector2I id)
            {
                Lazy<Basin> lazy;
                lock (_all)
                {
                    lazy = _all.TryGetValue(id, out var e) ? e.Basin : new Lazy<Basin>(() => new Basin(World, id));
                    _all[id] = (lazy, ++_clock);
                    if (_all.Count > KeepBasins) _all.Remove(_all.MinBy(p => p.Value.Used).Key);
                }
                return lazy.Value;
            }
        }

        private Store _store;
        private MapGenerator _old;
        private Layer _layer;
        private int _run;
        private Vector2 _center;
        private float _zoom = 1f;
        private readonly Dictionary<(Layer, Vector2I), Texture2D> _tiles = new();
        private readonly HashSet<(Layer, Vector2I)> _busy = new();
        private readonly ConcurrentQueue<(int Run, Layer Layer, Vector2I At, Image Image)> _ready = new();
        private Label _info;

        public override void _Ready()
        {
            var args = OS.GetCmdlineUserArgs().Where(a => a.Contains('=')).ToDictionary(a => a.Split('=')[0], a => a[(a.IndexOf('=') + 1)..]);
            if (args.TryGetValue("--check", out var list))
            {
                bool ok = true;
                foreach (var s in list.Split(',')) ok &= Check(int.Parse(s));
                GD.Print(ok ? "KARTENPROBE ok" : "KARTENPROBE FEHLER");
                GetTree().Quit(ok ? 0 : 1);
                return;
            }
            if (args.TryGetValue("--maps", out var dir))
            {
                foreach (var s in args.GetValueOrDefault("--seeds", "7").Split(',')) SaveMaps(int.Parse(s), dir);
                GetTree().Quit();
                return;
            }

            RenderingServer.SetDefaultClearColor(new Color("#14181f"));
            TextureFilter = TextureFilterEnum.Linear;
            var ui = new CanvasLayer();
            _info = new Label { Position = new Vector2(16f, 12f) };
            _info.AddThemeColorOverride("font_outline_color", Colors.Black);
            _info.AddThemeConstantOverride("outline_size", 6);
            ui.AddChild(_info);
            AddChild(ui);
            Start(7);
        }

        private void Start(int seed)
        {
            _run++;
            _store = new Store(seed);
            _old?.QueueFree();
            _old = Today(seed);
            _tiles.Clear(); _busy.Clear();
            QueueRedraw();
        }

        /// <summary>Generator des Hauptspiels, nur für den Vergleich.</summary>
        private MapGenerator Today(int seed)
        {
            var map = new MapGenerator { WorldSeed = seed, Generation = 3, Visible = false };
            AddChild(map);
            map.SetProcess(false);
            return map;
        }

        // ─── Ansicht ──────────────────────────────────────────────────────

        public override void _UnhandledInput(InputEvent e)
        {
            if (e is InputEventMouseMotion m && (m.ButtonMask & MouseButtonMask.Left) != 0) _center -= m.Relative / (_zoom * Scale2);
            else if (e is InputEventMouseButton { Pressed: true } b && b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                var off = GetGlobalMousePosition() - GetViewportRect().Size * 0.5f;
                var under = _center + off / (_zoom * Scale2);
                _zoom = Mathf.Clamp(_zoom * (((InputEventMouseButton)e).ButtonIndex == MouseButton.WheelUp ? 1.2f : 1f / 1.2f), 0.35f, 6f);
                _center = under - off / (_zoom * Scale2);
            }
            else if (e is InputEventKey { Pressed: true, Echo: false } k)
            {
                if (k.Keycode is >= Key.Key1 and <= Key.Key4) _layer = (Layer)(k.Keycode - Key.Key1);
                else if (k.Keycode == Key.R) Start((int)(GD.Randi() % 100000));
                else if (k.Keycode == Key.Home) _center = Vector2.Zero;
                else return;
            }
            else return;
            QueueRedraw();
        }

        public override void _Process(double delta)
        {
            while (_ready.TryDequeue(out var t))
            {
                if (t.Run != _run) continue;
                _busy.Remove((t.Layer, t.At));
                _tiles[(t.Layer, t.At)] = ImageTexture.CreateFromImage(t.Image);
                QueueRedraw();
            }
            if (_info == null) return;
            var cell = _center + (GetGlobalMousePosition() - GetViewportRect().Size * 0.5f) / (_zoom * Scale2);
            var s = _store.World.At(Mathf.FloorToInt(cell.X), Mathf.FloorToInt(cell.Y));
            string layer = _layer switch { Layer.Biome => "Biome", Layer.Height => "Höhe", Layer.Water => "Wasser und Niederschlag", _ => "heutige Welt" };
            _info.Text = $"Seed {_store.World.Seed} · {layer} · Maus: Kachel ({cell.X * 4:0}, {cell.Y * 4:0}), Rohhöhe {s.Height:0}, Regen {s.Rain:0.00}, Wärme {s.Heat:0.00}{(s.Range > 0.3f ? s.Plateau > 0.5f ? ", Hochebene" : ", großer Gebirgszug" : "")}\n" +
                         "Ziehen: verschieben · Mausrad: Zoom · 1 Biome · 2 Höhe · 3 Wasser · 4 heutige Welt · R: neuer Seed · Pos1: Start" +
                         (_busy.Count > 0 ? $"\nBerechne … ({_busy.Count})" : "");
        }

        public override void _Draw()
        {
            if (_store == null) return;
            var size = GetViewportRect().Size;
            float px = _zoom * Scale2 * Tile;
            var half = size / (2f * _zoom * Scale2);
            int x0 = Mathf.FloorToInt((_center.X - half.X) / Tile), x1 = Mathf.FloorToInt((_center.X + half.X) / Tile);
            int y0 = Mathf.FloorToInt((_center.Y - half.Y) / Tile), y1 = Mathf.FloorToInt((_center.Y + half.Y) / Tile);
            if (_tiles.Count > KeepTiles)
                foreach (var key in _tiles.Keys.Where(k => k.Item1 != _layer || k.Item2.X < x0 - 4 || k.Item2.X > x1 + 4 || k.Item2.Y < y0 - 4 || k.Item2.Y > y1 + 4).ToList())
                    _tiles.Remove(key);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var key = (_layer, new Vector2I(x, y));
                    if (_tiles.TryGetValue(key, out var tex))
                        DrawTextureRect(tex, new Rect2((new Vector2(x, y) * Tile - _center) * _zoom * Scale2 + size * 0.5f, new Vector2(px + 0.5f, px + 0.5f)), false);
                    else if (_busy.Add(key))
                    {
                        var (run, layer, store, old) = (_run, _layer, _store, _old);
                        if (layer == Layer.Today) _ready.Enqueue((run, layer, key.Item2, Paint(store, old, layer, key.Item2 * Tile, Tile, Scale2)));
                        else Task.Run(() => _ready.Enqueue((run, layer, key.Item2, Paint(store, old, layer, key.Item2 * Tile, Tile, Scale2))));
                    }
                }
            // Startpunkt
            DrawArc(size * 0.5f - _center * _zoom * Scale2, 7f, 0f, Mathf.Tau, 24, Colors.White, 2f, true);
        }

        // ─── Farben ───────────────────────────────────────────────────────

        private static readonly Color[] Colors8 = MakeColors();
        private static Color[] MakeColors()
        {
            var c = new Color[Enum.GetValues<BiomeType>().Length];
            void Set(BiomeType b, string hex) => c[(int)b] = new Color(hex);
            Set(BiomeType.Water, "#3b7fa6"); Set(BiomeType.FrozenWater, "#a9cfe4"); Set(BiomeType.Swamp, "#4c5c3a");
            Set(BiomeType.Meadow, "#86b062"); Set(BiomeType.Forest, "#4b7f45"); Set(BiomeType.Mountains, "#94897a");
            Set(BiomeType.Desert, "#e3c67c"); Set(BiomeType.IceWaste, "#e8eff7"); Set(BiomeType.IceMountain, "#9fb4cb");
            Set(BiomeType.Volcano, "#4d3d3d"); Set(BiomeType.SemiDesert, "#bdb56b"); Set(BiomeType.Highland, "#a5ac70");
            Set(BiomeType.WetMeadow, "#6d9a6c"); Set(BiomeType.FrostCoast, "#c6dcea"); Set(BiomeType.AshPlain, "#7a706a");
            Set(BiomeType.AshSnowSlope, "#8f9099"); Set(BiomeType.GlacierShore, "#cfeaf2"); Set(BiomeType.ScarredSlope, "#80524a");
            Set(BiomeType.ColdSteppe, "#b3bda6"); Set(BiomeType.Island, "#c9cf7e"); Set(BiomeType.DragonGraveyard, "#d8d2bd");
            Set(BiomeType.HeroTomb, "#5fd6d6");
            return c;
        }

        private static readonly (float At, Color Color)[] Heights =
        {
            (0f, new Color("#4f8a5b")), (20f, new Color("#7fae6a")), (75f, new Color("#c3cc86")), (150f, new Color("#d9b872")),
            (300f, new Color("#a97950")), (500f, new Color("#8a6a62")), (800f, new Color("#f4f4f4")),
        };

        private static Color HeightColor(float h)
        {
            for (int i = 1; i < Heights.Length; i++)
                if (h < Heights[i].At) return Heights[i - 1].Color.Lerp(Heights[i].Color, Mathf.Clamp((h - Heights[i - 1].At) / (Heights[i].At - Heights[i - 1].At), 0f, 1f));
            return Heights[^1].Color;
        }

        /// <summary>Malt ein quadratisches Stück der Karte (from und size in Zellen, scale Bildpunkte je Zelle).</summary>
        private static Image Paint(Store store, MapGenerator old, Layer layer, Vector2I from, int size, int scale)
        {
            int side = size * scale;
            var data = new byte[side * side * 3];
            void Put(int px, int py, Color c)
            {
                int o = (py * side + px) * 3;
                data[o] = (byte)Mathf.Clamp(c.R * 255f, 0f, 255f); data[o + 1] = (byte)Mathf.Clamp(c.G * 255f, 0f, 255f); data[o + 2] = (byte)Mathf.Clamp(c.B * 255f, 0f, 255f);
            }

            if (layer == Layer.Today)
            {
                int t = BasinWorld.CellTiles / scale;
                for (int py = 0; py < side; py++)
                    for (int px = 0; px < side; px++)
                        Put(px, py, Colors8[(int)old.NaturalBiome((from.X * scale + px) * t, (from.Y * scale + py) * t)]);
                return Image.CreateFromData(side, side, false, Image.Format.Rgb8, data);
            }

            // Zellen mit Rand einlesen
            int n = size + 3;
            var h = new float[n * n]; var biome = new byte[n * n]; var water = new WaterKind[n * n]; var down = new byte[n * n]; var lava = new LavaKind[n * n];
            Basin near = null;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int cx = from.X + x - 1, cy = from.Y + y - 1, i = 0;
                    if (near == null || !near.Has(cx, cy, out i))
                    {
                        near = store.Get(store.World.OwnerAt(cx, cy, out _, out _));
                        if (!near.Has(cx, cy, out i)) continue;
                    }
                    int at = y * n + x;
                    h[at] = near.Height[i]; biome[at] = near.Biome[i]; water[at] = near.Water[i]; down[at] = near.Down[i]; lava[at] = near.Lava[i];
                }
            for (int py = 0; py < side; py++)
                for (int px = 0; px < side; px++)
                {
                    int x = 1 + px / scale, y = 1 + py / scale, i = y * n + x;
                    Color c;
                    bool open = water[i] is WaterKind.Sea or WaterKind.Lake;
                    if (open)
                    {
                        c = Colors8[biome[i]];
                        if (water[i] == WaterKind.Sea) c = c.Darkened(Mathf.Clamp(-h[i] / 160f, 0f, 0.35f));
                    }
                    else
                    {
                        c = layer switch
                        {
                            Layer.Biome => Colors8[biome[i]],
                            Layer.Height => HeightColor(h[i]),
                            _ => new Color("#d9cfa8").Lerp(new Color("#4f9a63"), Mathf.Clamp(store.World.At(from.X + x - 1, from.Y + y - 1).Rain, 0f, 1f)),
                        };
                        if (layer == Layer.Biome && biome[i] == (byte)BiomeType.Mountains) c = c.Lerp(new Color("#f3f3f1"), BasinWorld.Smooth(520f, 640f, h[i]));
                        // Licht von links oben
                        float light = (h[i + 1] + h[i + n] - h[i - 1] - h[i - n]) * 0.011f;
                        c = light > 0f ? c.Lightened(Mathf.Min(0.35f, light * 0.6f)) : c.Darkened(Mathf.Min(0.5f, -light * 0.8f));
                    }
                    if (lava[i] != LavaKind.None && layer != Layer.Height)
                    {
                        float spot = (store.World.Mix(from.X * scale + px, from.Y * scale + py, 61) & 0xFF) / 255f;
                        c = lava[i] == LavaKind.Molten ? new Color("#ff7a1f").Lerp(new Color("#ffc23d"), spot) : new Color("#0f0c0e").Lerp(new Color("#6e4a42"), spot * spot);
                    }
                    Put(px, py, c);
                }
            // Läufe als Linien von Zelle zu Zelle, Flüsse breiter
            int[] dx = { 1, 0, -1, 0, 1, -1, -1, 1 }, dy = { 0, 1, 0, -1, 1, 1, -1, -1 };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    if (water[i] is not (WaterKind.Stream or WaterKind.River) || down[i] == 255) continue;
                    bool river = water[i] == WaterKind.River;
                    var c = new Color(river ? "#2f6f9b" : "#5d9fc0");
                    int nx = x + dx[down[i]], ny = y + dy[down[i]];
                    var a = Bend(store.World, from, x, y); var b = Bend(store.World, from, nx, ny);
                    for (int k = 0; k <= 2 * scale; k++)
                    {
                        var at = a.Lerp(b, k / (2f * scale)) * scale;
                        int px = Mathf.FloorToInt(at.X), py = Mathf.FloorToInt(at.Y);
                        int r = river ? Math.Max(1, scale / 3) : Math.Max(0, scale / 6);
                        for (int v = 0; v <= r; v++)
                            for (int u = 0; u <= r; u++)
                                if (px + u >= 0 && py + v >= 0 && px + u < side && py + v < side) Put(px + u, py + v, c);
                    }
                }
            return Image.CreateFromData(side, side, false, Image.Format.Rgb8, data);
        }

        /// <summary>Wasserläufe gehen nicht genau durch die Zellmitten, das nimmt ihnen das Raster.</summary>
        private static Vector2 Bend(BasinWorld w, Vector2I from, int x, int y)
        {
            uint h = w.Mix(from.X + x, from.Y + y, 60);
            return new Vector2(x - 1 + 0.2f + 0.6f * ((h & 0xFFFF) / 65536f), y - 1 + 0.2f + 0.6f * ((h >> 16) / 65536f));
        }

        // ─── Bilder und Prüfung ───────────────────────────────────────────

        private void SaveMaps(int seed, string dir)
        {
            var store = new Store(seed);
            var old = Today(seed);
            DirAccess.MakeDirRecursiveAbsolute(dir);
            foreach (var layer in Enum.GetValues<Layer>())
                Paint(store, old, layer, new Vector2I(-640, -640), 1280, 1).SavePng($"{dir}/seed{seed}_{layer}.png");
            Paint(store, old, Layer.Biome, new Vector2I(-120, -120), 240, 5).SavePng($"{dir}/seed{seed}_Start.png");
            Paint(store, old, Layer.Height, new Vector2I(-120, -120), 240, 5).SavePng($"{dir}/seed{seed}_StartHoehe.png");
            // Nahaufnahmen: zwei Vulkane und zwei Oasen in Startnähe
            var found = Enumerable.Range(0, 25).Select(i => store.Get(new Vector2I(i % 5 - 2, i / 5 - 2))).ToList();
            foreach (var (name, spots) in new[] { ("Vulkan", found.SelectMany(b => b.Vents)), ("Oase", found.SelectMany(b => b.Oases)) })
            {
                int k = 0;
                foreach (var at in spots.OrderBy(p => p.LengthSquared()).Where((_, i) => i % 4 == 0).Take(2))
                    Paint(store, old, Layer.Biome, at - new Vector2I(50, 50), 100, 7).SavePng($"{dir}/seed{seed}_{name}{++k}.png");
            }
            old.QueueFree();
        }

        private bool Check(int seed)
        {
            var world = new BasinWorld(seed);
            var watch = new Stopwatch();
            var basins = new Dictionary<Vector2I, Basin>();
            double max = 0, sum = 0; long bytes = 0;
            const int timed = 9;                                          // einzeln gemessen, der Rest parallel
            new Basin(world, new Vector2I(9, 9));                         // Anlauf der Laufzeit nicht mitmessen
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    watch.Restart();
                    var b = basins[new Vector2I(x, y)] = new Basin(world, new Vector2I(x, y));
                    double ms = watch.Elapsed.TotalMilliseconds;
                    sum += ms; max = Math.Max(max, ms); bytes = Math.Max(bytes, b.Bytes);
                }

            var ring = new ConcurrentDictionary<Vector2I, Basin>();
            Parallel.For(0, 25, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
            {
                var id = new Vector2I(i % 5 - 2, i / 5 - 2);
                if (Math.Max(Math.Abs(id.X), Math.Abs(id.Y)) == 2) ring[id] = new Basin(world, id);
            });
            foreach (var (id, b) in ring) { basins[id] = b; bytes = Math.Max(bytes, b.Bytes); }

            // Gleiches Ergebnis in anderer Reihenfolge und parallel
            int differ = 0;
            Parallel.ForEach(basins.Reverse(), new ParallelOptions { MaxDegreeOfParallelism = 6 }, p => { if (new Basin(new BasinWorld(seed), p.Key).Hash() != p.Value.Hash()) System.Threading.Interlocked.Increment(ref differ); });

            int holes = 0, jumps = 0, cut = 0, uphill = 0, lost = 0, orphans = 0, edgeWater = 0, highSwamp = 0, clash = 0;
            float jumpEdge = 0f; long borders = 0;
            var land = new Dictionary<BiomeType, long>(); var kinds = new long[5]; long cells = 0, high = 0;
            int wild = 0, vents = 0, oases = 0, steam = 0; long molten = 0, solid = 0; long range = 0, flat = 0, dryCells = 0, dryRuns = 0; float top = 0f, first = float.MaxValue; var longest = 0;
            foreach (var b in basins.Values)
            {
                orphans += b.Orphans; vents += b.Vents.Count; oases += b.Oases.Count;
                for (int i = 0; i < b.Mine.Length; i++)
                {
                    if (!b.Mine[i]) continue;
                    cells++; kinds[(int)b.Water[i]]++;
                    var biome = (BiomeType)b.Biome[i];
                    land[biome] = land.GetValueOrDefault(biome) + 1;
                    if (b.Lava[i] == LavaKind.Molten) molten++; else if (b.Lava[i] == LavaKind.Solid) solid++;
                    if (b.Lava[i] != LavaKind.None && b.Water[i] != WaterKind.None) steam++;
                    if (b.Height[i] > 400f) high++;
                    top = MathF.Max(top, b.Height[i]);
                    bool harsh = biome is BiomeType.IceWaste or BiomeType.IceMountain or BiomeType.FrozenWater or BiomeType.Volcano or BiomeType.AshPlain or BiomeType.ScarredSlope or BiomeType.FrostCoast;
                    var at0 = !harsh && i % 5 != 0 ? default : world.At(b.Origin.X + i % b.W, b.Origin.Y + i / b.W);
                    if (at0.Range > 0.5f)
                    {
                        if (i % 5 == 0) { range += 5; if (at0.Plateau > 0.5f) flat += 5; }
                        first = MathF.Min(first, new Vector2(b.Origin.X + i % b.W, b.Origin.Y + i / b.W).Length() * 4f);
                    }
                    if (harsh && at0.Range <= 0f)
                    {
                        // Am Fuß dürfen kleine Flecken im Nachbarn aufgegangen sein
                        int wx = b.Origin.X + i % b.W, wy = b.Origin.Y + i / b.W;
                        if (world.RangeMask(wx - 6, wy, out _) + world.RangeMask(wx + 6, wy, out _) + world.RangeMask(wx, wy - 6, out _) + world.RangeMask(wx, wy + 6, out _) <= 0f) wild++;
                    }
                    if (at0.Heat > 0.30f && at0.Range <= 0f && b.Water[i] < WaterKind.Lake) { dryCells++; if (b.Water[i] != WaterKind.None) dryRuns++; }
                    if (biome == BiomeType.Swamp && b.Height[i] > BasinWorld.TreeLine) highSwamp++;
                    int n = b.Next(i);
                    bool runs = b.Water[i] is WaterKind.Stream or WaterKind.River;
                    if (runs && n >= 0 && b.Height[n] > b.Height[i] + 0.01f) uphill++;
                    if (b.Water[i] == WaterKind.Stream)
                    {
                        int at = i, len = 0;
                        while (at >= 0 && b.Water[at] != WaterKind.Sea && len < 5000) { at = b.Next(at); len++; }
                        if (at < 0 || len >= 5000) lost++;
                        longest = Math.Max(longest, len);
                    }
                    // Nachbarn über die Gebietsgrenze
                    int cx = b.Origin.X + i % b.W, cy = b.Origin.Y + i / b.W;
                    foreach (var (ox, oy) in new[] { (1, 0), (0, 1) })
                    {
                        byte other; float oh;
                        if (b.Has(cx + ox, cy + oy, out int j)) { other = b.Biome[j]; oh = b.Height[j]; }
                        else
                        {
                            if (!basins.TryGetValue(world.OwnerAt(cx + ox, cy + oy, out _, out _), out var o)) continue;
                            if (!o.Has(cx + ox, cy + oy, out j)) { holes++; continue; }
                            other = o.Biome[j]; oh = o.Height[j];
                            float raw = MathF.Abs(world.At(cx, cy).Height - world.At(cx + ox, cy + oy).Height);
                            float extra = MathF.Abs(oh - b.Height[i]) - raw; borders++;
                            if (extra > 25f && jumps++ < 3) GD.Print($"  Höhensprung {extra:0} an Kachel ({cx * 4}, {cy * 4}): {b.Water[i]}/{o.Water[j]}, Höhe {b.Height[i]:0}/{oh:0}, roh {world.At(cx, cy).Height:0}/{world.At(cx + ox, cy + oy).Height:0}");
                            jumpEdge = MathF.Max(jumpEdge, extra);
                            if (b.Water[i] != WaterKind.None || o.Water[j] != WaterKind.None) { edgeWater++; if ((b.Water[i] >= WaterKind.Lake || o.Water[j] >= WaterKind.Lake) && cut++ < 4) GD.Print($"  Gewässer abgeschnitten: Kachel ({cx * 4}, {cy * 4}) {b.Water[i]}/{o.Water[j]}, Höhe {b.Height[i]:0}/{oh:0}"); }
                        }
                        if (Clash(biome, (BiomeType)other)) clash++;
                    }
                }
            }
            float P(long v) => 100f * v / cells;
            GD.Print($"\nSEED {seed}: {basins.Count} Gebiete, {cells} Zellen");
            GD.Print($"  Zeit je Gebiet: Mittel {sum / timed:0} ms, höchstens {max:0} ms · Daten höchstens {bytes / 1048576f:0.00} MB");
            GD.Print($"  Abweichung bei Neuberechnung: {differ} · Wasser bergauf: {uphill} · Läufe ohne Ziel: {lost} (Reststücke {orphans}) · längster Weg zum Meer {longest * 4} Kacheln");
            GD.Print($"  Grenzen: {borders} Zellpaare, Lücken {holes}, zusätzlicher Höhensprung höchstens {jumpEdge:0.0}, abgeschnittene Gewässer {cut}, Bach an der Grenze {edgeWater - cut}");
            GD.Print($"  Meer {P(kinds[4]):0.0} % · Seen {P(kinds[3]):0.0} % · Flüsse {P(kinds[2]):0.00} % · Läufe {P(kinds[1]):0.00} % · über 400 hoch {P(high):0.0} %");
            GD.Print("  " + string.Join(" · ", land.OrderByDescending(p => p.Value).Select(p => $"{BiomeCatalog.GetDisplayName(p.Key)} {P(p.Value):0.0}")));
            GD.Print($"  Sumpf im Gebirge: {highSwamp} · verbotene Nachbarn (Wüste–Eis, Wüste–Sumpf, Vulkan–Sumpf): {clash}");
            GD.Print($"  Große Gebirgszüge {P(range):0.0} %, davon Hochebene {100f * flat / Math.Max(1, range):0} % · höchster Punkt {top:0} · nächster vom Start {first:0} Kacheln");
            GD.Print($"  Eis oder Vulkan außerhalb davon: {wild} · Wasserläufe in der Wüste {100f * dryRuns / Math.Max(1, dryCells):0.00} % der Fläche");
            GD.Print($"  Lava: {vents} Krater, glühend {molten} und erstarrt {solid} Zellen, davon im Wasser {steam} · Oasen {oases}");
            var (oldPatches, newPatches) = Patches(seed, basins, world);
            GD.Print($"  Ruhe – Biomflecken je 1000×1000 Kacheln: heute {oldPatches:0}, neu {newPatches:0}");
            return differ == 0 && uphill == 0 && lost == 0 && highSwamp == 0 && wild == 0 && steam == 0 && clash == 0 && cut == 0 && jumpEdge < 25f && holes == 0;
        }

        private static bool Clash(BiomeType a, BiomeType b)
        {
            static bool Pair(BiomeType a, BiomeType b) =>
                (a is BiomeType.Desert && b is BiomeType.IceWaste or BiomeType.IceMountain or BiomeType.FrostCoast or BiomeType.Swamp) ||
                (a is BiomeType.Volcano && b is BiomeType.Swamp or BiomeType.IceWaste);
            return Pair(a, b) || Pair(b, a);
        }

        /// <summary>Zusammenhängende Biomflecken im selben Ausschnitt, heute und neu (gleiches Raster).</summary>
        private (float Old, float New) Patches(int seed, Dictionary<Vector2I, Basin> basins, BasinWorld world)
        {
            const int n = 1000;                                           // Zellen = 4000 Kacheln
            var old = Today(seed);
            var a = new byte[n * n]; var b = new byte[n * n];
            Basin near = null;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int cx = x - n / 2, cy = y - n / 2, i = 0;
                    a[y * n + x] = (byte)old.NaturalBiome(cx * 4, cy * 4);
                    if (near == null || !near.Has(cx, cy, out i))
                    {
                        var id = world.OwnerAt(cx, cy, out _, out _);
                        if (!basins.TryGetValue(id, out near)) near = basins[id] = new Basin(world, id);
                        near.Has(cx, cy, out i);
                    }
                    b[y * n + x] = near.Biome[i];
                }
            old.QueueFree();
            static float Count(byte[] m)
            {
                var seen = new bool[n * n]; var stack = new Stack<int>(); int count = 0;
                for (int s = 0; s < n * n; s++)
                {
                    if (seen[s]) continue;
                    count++; seen[s] = true; stack.Push(s);
                    while (stack.TryPop(out int i))
                    {
                        int x = i % n, y = i / n;
                        void Go(int q) { if (!seen[q] && m[q] == m[i]) { seen[q] = true; stack.Push(q); } }
                        if (x > 0) Go(i - 1); if (x < n - 1) Go(i + 1); if (y > 0) Go(i - n); if (y < n - 1) Go(i + n);
                    }
                }
                return count / 16f;
            }
            return (Count(a), Count(b));
        }
    }
}
