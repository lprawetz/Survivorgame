using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace SurvivorGame.Terrain
{
    /// <summary>
    /// Prüfmodus für das Gelände der echten Spielwelt. Nur mit Kommandozeile, z. B.:
    ///   Godot --headless --path . res://Scenes/World/GameWorld.tscn -- --terrain-check --seed=7
    ///   Godot --path . res://Scenes/World/GameWorld.tscn -- --terrain-check --seed=7 --shots=C:/Ziel
    /// Misst je Biom, wie viel Fläche eine Figur betreten kann, läuft die Wege zwischen den Dörfern ab, misst die
    /// Rechenzeit je Chunk und macht auf Wunsch Bilder. Achtung: Der Start einer Runde löscht einen offenen
    /// Spielstand – deshalb mit umgebogenem Benutzerordner (Umgebungsvariable APPDATA) aufrufen.
    /// </summary>
    public partial class TerrainCheck : Node
    {
        private const float Body = 14f;      // Radius der Figuren
        private const int   Res = 16;         // px je Messpunkt

        private static string Arg(string name)
        {
            foreach (var a in OS.GetCmdlineUserArgs())
                if (a == "--" + name) return "";
                else if (a.StartsWith("--" + name + "=")) return a[(name.Length + 3)..];
            return null;
        }

        public static bool Active => Arg("terrain-check") != null;

        /// <summary>Vor dem Aufbau der Welt: Seed setzen.</summary>
        public static void Prepare(Node world)
        {
            if (int.TryParse(Arg("seed"), out int seed)) world.GetNodeOrNull<Core.SaveSystem>("/root/SaveSystem")?.SetWorldSeed(seed);
        }

        public override void _Ready() => Run();

        private async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

        private async void Run()
        {
            try { await Check(); }
            catch (Exception e) { GD.PrintErr("CHECK FEHLER ", e); GetTree().Quit(1); }
        }

        private MapGenerator _map;
        private TerrainMap _terrain;

        private async Task Check()
        {
            var world = GameWorld.Instance;
            await Frames(5);
            _map = world.Map; _terrain = world.Terrain;
            foreach (var t in new[] { "EnemySpawner", "MerchantSpawner", "RoundManager" }) world.GetNode(t).ProcessMode = ProcessModeEnum.Disabled;
            var player = (Player)GetTree().GetFirstNodeInGroup("player");
            player.SetPhysicsProcess(false);
            float cellPx = Villages.VillageManager.Instance.CellTiles * _map.TileSizePx;

            // ─── Einzelzeiten der Vorbereitung (unberührte Gegend) ───
            {
                var parts = new List<string>();
                void Time(string what, int n, Action<int> run)
                {
                    double sum = 0, max = 0;
                    for (int i = 0; i < n; i++) { var w = Stopwatch.StartNew(); run(i); double ms = w.Elapsed.TotalMilliseconds; sum += ms; max = Math.Max(max, ms); }
                    parts.Add($"{what} Ø {sum / n:0.0} max {max:0}");
                }
                Time("Dorf", 30, i => Villages.VillageManager.Instance.SiteAt(new Vector2I(-4 + i % 6, -4 + i / 6)));
                Time("Weg", 1, i => _terrain.Roads.RoutesNear(new Rect2(-3f * cellPx, -3f * cellPx, 10f, 10f)).ToList());
                Time("Schmiede", 12, i => world.Forges.SiteAt(new Vector2I(3 + i % 4, i / 4)));
                Time("Horte", 12, i => world.Legendary.LairInCell(new Vector2I(6 + i % 4, i / 4)));
                Time("Orte", 12, i => world.Pois.CollectSites(new Rect2(30000f + i * 3000f, 0f, 3000f, 3000f), new List<Vector3>()));
                GD.Print("ZEIT Vorbereitung (ms): " + string.Join(", ", parts));
            }

            // ─── Wege und Berge in der Umgebung suchen ───
            var watch = Stopwatch.StartNew();
            var routes = _terrain.Roads.RoutesNear(new Rect2(-2.4f * cellPx, -2.4f * cellPx, 4.8f * cellPx, 4.8f * cellPx)).ToList();
            float high = 0f, len = 0f, worst = 0f;
            foreach (var r in routes)
                for (int i = 1; i < r.Length; i++)
                {
                    float d = r[i].DistanceTo(r[i - 1]); len += d;
                    high = Mathf.Max(high, _terrain.BaseHeight(r[i]));
                    worst = Mathf.Max(worst, Mathf.Abs(_terrain.BaseHeight(r[i]) - _terrain.BaseHeight(r[i - 1])) / Mathf.Max(d, 1f));
                }
            int sites = 0;
            for (int x = -3; x <= 2; x++) for (int y = -3; y <= 2; y++) if (Villages.VillageManager.Instance.SiteAt(new Vector2I(x, y)) != null) sites++;
            // Wie geschwungen sind Wege im Gebirge? Länge je Stück von 2000 px geteilt durch die Luftlinie
            var bends = new List<float>();
            foreach (var r in routes)
            {
                Vector2 from = r[0]; float run = 0f;
                for (int i = 1; i < r.Length; i++)
                {
                    run += r[i].DistanceTo(r[i - 1]);
                    if (run < 2000f) continue;
                    if (_terrain.BaseHeight(r[i]) > 110f) bends.Add(run / r[i].DistanceTo(from));
                    from = r[i]; run = 0f;
                }
            }
            GD.Print($"WEGE im Gebirge: {bends.Count} Stücke, Umweg im Mittel {(bends.Count == 0 ? 0f : 100f * (bends.Average() - 1f)):0}%, Brücken {_terrain.Roads.BridgesNear(new Rect2(-2.4f * cellPx, -2.4f * cellPx, 4.8f * cellPx, 4.8f * cellPx)).Count}");
            GD.Print($"WEGE seed={_map.Seed} doerfer={sites} wege={routes.Count} laenge={len / 1000f:0}k hoechster={high:0} steilste={worst:0.00} suche={watch.ElapsedMilliseconds}ms");

            var shoreLairs = new List<Vector2>();
            if (Arg("places") != null) { CheckPlaces(world); shoreLairs = CheckLairs(world); }

            var forges = new List<Vector2>();
            watch.Restart();
            float far = 40000f;
            world.Forges.CollectSites(new Rect2(-far, -far, 2 * far, 2 * far), forges);
            GD.Print($"SCHMIEDEN {forges.Count} im Umkreis von {far / 64f:0} Kacheln: " + string.Join(" ", forges.Select(f => $"({f.X:0},{f.Y:0}) h={_terrain.BaseHeight(f):0}")) + $" {watch.ElapsedMilliseconds}ms");

            // Neue Welt: Schmieden gibt es erst in den großen Gebirgszügen, also dort suchen
            if (Arg("ranges") != null)
                foreach (var r in NearRanges(3))
                {
                    watch.Restart();
                    var found = new List<Vector2>();
                    var box = new Rect2(r.A, Vector2.Zero).Expand(r.B).Grow(r.Width + 60f);
                    world.Forges.CollectSites(new Rect2(box.Position * 256f, box.Size * 256f), found);
                    GD.Print($"SCHMIEDEN im {(r.Fire ? "vulkanischen" : "vereisten")} Zug, Entfernung {((r.A + r.B) * 2f).Length():0} Kacheln, Länge {r.A.DistanceTo(r.B) * 4f:0}: {found.Count} "
                             + string.Join(" ", found.Select(f => $"({f.X:0},{f.Y:0}) h={_terrain.BaseHeight(f):0} {_map.GetBiomeAt(f)}")) + $" {watch.ElapsedMilliseconds}ms");
                    forges.AddRange(found);
                }

            // Messorte: Gebirge, Wald und Wiese, möglichst mitten im Biom
            var spots = new List<(string Name, Vector2 Pos)>();
            BasinSpots(spots);
            for (int i = 0; i < Math.Min(2, shoreLairs.Count); i++) spots.Add(($"Uferhort{i}", shoreLairs[i]));
            if (Arg("places") != null)   // Fährdorf: Dorf und Anleger
                foreach (var g in world.HeroTombs.Places.OrderBy(g => g.Position.Length()).Take(1))
                {
                    spots.Add(("Faehrdorf", g.Route.Village.Position)); spots.Add(("Anleger", g.Route.VillageDock));
                }
            // Tunnel: Eingang im Tal und Mitte des Gangs
            {
                var tunnels = _terrain.Tunnels.Near(new Rect2(-120000f, -120000f, 240000f, 240000f)).OrderBy(t => t.A.Length()).ToList();
                GD.Print($"TUNNEL {tunnels.Count} im Umkreis 120000");
                for (int i = 0; i < Math.Min(2, tunnels.Count); i++)
                {
                    var t = tunnels[i];
                    GD.Print($"TUNNEL {i}: {t.A.Round()} h={t.HA:0} → {t.B.Round()} h={t.HB:0}, Länge {t.A.DistanceTo(t.B):0}");
                    spots.Add(($"Tunnel{i}a", t.A + (t.A - t.B).Normalized() * 120f));
                    spots.Add(($"Tunnel{i}m", (t.A + t.B) * 0.5f));
                }
            }
            if (Arg("crossings") != null) await CheckCrossings(player, spots);
            foreach (var f in forges.Take(int.TryParse(Arg("forges"), out int many) ? many : 2)) spots.Add(($"Schmiede{forges.IndexOf(f)}", f));
            // je Weg der höchste Punkt
            int ri = 0;
            foreach (var r in routes.OrderByDescending(r => r.Max(p => _terrain.BaseHeight(p))).Take(3)) spots.Add(($"Weg{ri++}", r.MaxBy(p => _terrain.BaseHeight(p))));
            // Furten: wo ein Weg durch einen Bach oder die seichte Stelle eines Flusses führt
            int ford = 0;
            foreach (var r in routes.OrderBy(r => r.Min(p => p.Length())))
                for (int i = 1; i < r.Length && ford < 5; i++)
                    if (_map.GetBiomeAt(r[i]) == BiomeType.Shallows && _map.GetBiomeAt(r[i - 1]) != BiomeType.Shallows && spots.All(s => s.Pos.DistanceTo(r[i]) > 1500f))
                        spots.Add(($"Wegfurt{ford++}", r[i] + new Vector2(130f, 0f)));
            // --punkte=x,y;x,y: eigene Messorte (Punkt0, Punkt1 …), etwa für Bilder an einer bestimmten Stelle
            if (Arg("punkte") is { } own)
                foreach (var (part, k) in own.Split(';').Select((s, k) => (s.Split(','), k)))
                    spots.Add(($"Punkt{k}", new Vector2(float.Parse(part[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(part[1], System.Globalization.CultureInfo.InvariantCulture))));
            // --only=Name,Name: nur Orte, deren Name so beginnt
            if (Arg("only") is { } only) spots.RemoveAll(s => !only.Split(',').Any(s.Name.StartsWith));
            foreach (var x in spots) GD.Print($"ORT {x.Name} ({x.Pos.X:0},{x.Pos.Y:0}) h={_terrain.BaseHeight(x.Pos):0}");

            var share = new SortedDictionary<string, (int Free, int Reach, int All)>();
            string shots = Arg("shots");
            foreach (var (name, pos) in spots)
            {
                await Visit(player, pos);
                if (name.StartsWith("Punkt"))   // eigene Orte liegen oft weit draußen: Bodenbild und Gelände brauchen länger
                {
                    await ToSignal(GetTree().CreateTimer(5.0), SceneTreeTimer.SignalName.Timeout);
                    CollectShapes(pos, 2300f);
                }
                Measure(pos, share);
                if (name.StartsWith("Schmiede")) GD.Print($"ZUGANG {name}: {(ReachesEdge(pos) ? "ja" : "NEIN")}");
                if (shots != null) GD.Print("LAGEN " + WorldArt.WorldArtLayer.CheckLayers());
                if (shots != null) await Shot(shots, $"{_map.Seed}_{name}");
            }
            // nächstes Heldengrab, soweit bei den Besuchen gefunden
            if (shots != null && world.HeroTombs.Places.OrderBy(g => g.Position.Length()).FirstOrDefault() is { } grave)
            {
                await Visit(player, grave.Position + new Vector2(0f, 120f));
                await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
                await Shot(shots, $"{_map.Seed}_Grab");
            }
            foreach (var (k, v) in share)
                if (v.All > 4000) GD.Print($"BEGEHBAR {k,-28} frei={100f * v.Free / v.All:0.0}% erreichbar={100f * v.Reach / v.All:0.0}% n={v.All}");

            // ─── Schmiede aus der Nähe: Ablauf der Animation und Schmiede-Effekt ───
            if (Arg("forge") is { } forgeDir && forges.Count > 0)
            {
                await Visit(player, forges[0] + new Vector2(0f, 75f));
                foreach (var layer in GetTree().Root.FindChildren("*", "CanvasLayer", true, false)) ((CanvasLayer)layer).Visible = false;
                var cam = GetViewport().GetCamera2D();
                cam.ProcessMode = ProcessModeEnum.Disabled;
                cam.Zoom = new Vector2(1.7f, 1.7f); cam.GlobalPosition = forges[0] - new Vector2(0f, 60f); cam.ResetSmoothing();
                async Task Series(string name, int count, double gap)
                {
                    for (int i = 0; i < count; i++)
                    {
                        await ToSignal(GetTree().CreateTimer(gap), SceneTreeTimer.SignalName.Timeout);
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        GetViewport().GetTexture().GetImage().SavePng($"{forgeDir}/{name}_{i:00}.png");
                    }
                }
                await Series("ruhe", 12, 0.18);
                cam.Zoom = Vector2.One; cam.GlobalPosition = forges[0] - new Vector2(0f, 60f);
                await Series("spielansicht", 2, 0.3);
                player.GlobalPosition += new Vector2(0f, 420f);
                await Series("schlafend", 2, 1.2);
                player.GlobalPosition -= new Vector2(0f, 420f);
                ((Forge.LegendaryForge)GetTree().GetFirstNodeInGroup("legendary_forge")).Celebrate(new Color("4FA4F7"));
                await Series("schmieden", 12, 0.18);
                GD.Print($"SCHMIEDE Bilder fertig fps={Engine.GetFramesPerSecond():0}");
                cam.ProcessMode = ProcessModeEnum.Inherit;
            }

            // ─── Laufzeit: geradeaus rennen, Bildzeiten messen ───
            if (Arg("ride") != null)
            {
                await Visit(player, spots[0].Pos);
                await Frames(120);
                var times = new List<double>();
                var born = new List<string>();      // was im Bild des Aussetzers entstanden ist
                GetTree().NodeAdded += n => { if (n.GetScript().VariantType != Variant.Type.Nil) born.Add(n.GetType().Name); };
                float pace = float.TryParse(Arg("ride"), out float v) ? v : 9f;      // px je Bild, 9 = gut doppelte Laufgeschwindigkeit
                int late = _map.Basins.Store.Late;
                for (int i = 0; i < 900; i++)
                {
                    player.GlobalPosition += Vector2.FromAngle(0.6f) * pace;
                    double terrain = _terrain.ComputeMs, build = WorldArt.WorldArtLayer.BuildMs, prep = _terrain.PrepareMs;
                    born.Clear();
                    var gc = GC.GetTotalPauseDuration(); int gen2 = GC.CollectionCount(2);
                    watch.Restart(); await Frames(1); times.Add(watch.Elapsed.TotalMilliseconds);
                    if (times[^1] > 40) GD.Print($"RUCKLER {times[^1]:0} ms bei {player.GlobalPosition}: Gelände {_terrain.ComputeMs - terrain:0}, Bewuchs samt Gelände {WorldArt.WorldArtLayer.BuildMs - build:0}, Vorausrechnen {_terrain.PrepareMs - prep:0}, Speicherbereinigung {(GC.GetTotalPauseDuration() - gc).TotalMilliseconds:0} (Stufe 2: {GC.CollectionCount(2) - gen2}), Skripte je Bild {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0}, Physik {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0}, neu: {string.Join(" ", born.GroupBy(x => x).Select(g => $"{g.Count()}x{g.Key}"))}");
                }
                times.Sort();
                GD.Print($"FAHRT Strecke {900 * pace / 64f:0} Kacheln, Flussgebiete zu spät fertig: {_map.Basins.Store.Late - late}, geladen {_map.Basins.Store.Loaded}");
                GD.Print($"FAHRT Bildzeit ms: Mitte {times[450]:0.0}, 95% {times[855]:0.0}, 99% {times[891]:0.0}, längste {string.Join(" ", times.TakeLast(6).Select(t => t.ToString("0")))}");
            }

            // ─── Kommen Gegner durch das Dickicht zur Figur? ───
            if (Arg("fight") != null)
                foreach (var spot in spots.Where(s => s.Name is "Gebirge0" or "Gebirge1" or "Wald0" or "Wiese1" or "Schmiede0" || s.Name.StartsWith("Stones-") || s.Name.StartsWith("Rough-") || s.Name.StartsWith("Bridge-")))
                {
                    Vector2 at = spot.Name == "Schmiede0" ? spot.Pos + new Vector2(0f, 60f) : spot.Pos;
                    await Visit(player, at);
                    await ToSignal(GetTree().CreateTimer(2.0), SceneTreeTimer.SignalName.Timeout);   // Wegfeld aufbauen lassen
                    var foes = new List<Combat.EnemyBase>();
                    for (int i = 0; i < 24; i++)
                    {
                        Vector2 p = player.GlobalPosition + Vector2.FromAngle(Mathf.Tau * i / 24f) * 850f;
                        if (world.Spawner.SpawnBiomeEnemy(Combat.NavField.Instance.ReachableNear(p), e => { e.Hunting = true; e.MovementSpeed = 120f; }) is { } e && !e.Stationary) foes.Add(e);
                    }
                    var near = new HashSet<Combat.EnemyBase>(); int spawned = foes.Count;
                    var before = new Dictionary<Combat.EnemyBase, Vector2>();
                    for (int tick = 0; tick < 130; tick++)
                    {
                        if (tick == 100) foreach (var e in foes) if (IsInstanceValid(e)) before[e] = e.GlobalPosition;
                        await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
                        player.Heal(99999f);
                        GetTree().Paused = false;   // Level-ups würden den Test anhalten
                        if (player.IsDead) { GD.Print("GEGNER Figur tot"); break; }
                        foreach (var e in foes) if (!IsInstanceValid(e) || e.IsQueuedForDeletion() || e.GlobalPosition.DistanceTo(player.GlobalPosition) < 330f) near.Add(e);
                    }
                    var late = foes.Where(e => !near.Contains(e))
                        .Select(e => $"{(before.TryGetValue(e, out var b) && b.DistanceTo(e.GlobalPosition) < 25f ? "HAENGT " : "")}{e.SceneFilePath.GetFile().GetBaseName()}@{(e.GlobalPosition - player.GlobalPosition).Round()}");
                    GD.Print($"GEGNER {spot.Name}{(Villages.VillageManager.Instance.IsVillageSite(at, 0f) ? " (im Dorf)" : "")}: {near.Count}/{spawned} angekommen; unterwegs: {string.Join(" ", late)}");
                    foreach (var e in foes.Where(e => !near.Contains(e) && IsInstanceValid(e) && before.TryGetValue(e, out var b) && b.DistanceTo(e.GlobalPosition) < 25f).Take(3))
                    {
                        bool nav = Combat.NavField.Instance.TryDirection(player, e.GlobalPosition, out Vector2 dir);
                        var hits = new List<string>();
                        for (int i = 0; i < e.GetSlideCollisionCount(); i++) { var c = e.GetSlideCollision(i); hits.Add($"{((Node)c.GetCollider()).Name} {c.GetNormal():0.0}"); }
                        GD.Print($"GEGNER hängt {(e.GlobalPosition - player.GlobalPosition).Round()}: will {e.Velocity:0}, Wegfeld {(nav ? dir.ToString("0.0") : "keins")}, stößt an {string.Join(" | ", hits)}, im Dorfkreis {Villages.VillageManager.Instance.IsVillageSite(e.GlobalPosition, 40f)}");
                    }
                    foreach (Node n in GetTree().GetNodesInGroup("enemy")) n.QueueFree();
                }

            // ─── Alle Wege ablaufen ───
            int bad = 0, steps = 0;
            if (Arg("walk") != null)
                foreach (var r in routes)
                {
                    Vector2 last = Vector2.Inf;
                    for (int i = 1; i < r.Length; i++)
                        for (float t = 0f; t < 1f; t += 24f / Mathf.Max(24f, r[i].DistanceTo(r[i - 1])))
                        {
                            var p = r[i - 1].Lerp(r[i], t);
                            if (last == Vector2.Inf || p.DistanceTo(last) > 1500f) { last = p; await Visit(player, p); }
                            steps++;
                            if (_circles.Any(c => new Vector2(c.X, c.Y).DistanceTo(p) < c.Z + Body) || InRect(p)) { if (bad++ < 12) GD.Print($"BLOCKIERT ({p.X:0},{p.Y:0}) {_map.GetBiomeAt(p)} wand={_terrain.IsWall(p)} wasser={WorldArt.WorldArtLayer.Water?.IsWater(p)}"); }
                        }
                }
            if (steps > 0) GD.Print($"ABGELAUFEN punkte={steps} blockiert={bad}");
            GD.Print($"ZEIT je Chunk: Gelände Ø {_terrain.ComputeMs / Math.Max(1, _terrain.ComputeCount):0.0} ms, längster {_terrain.ComputeMax:0} ms, n={_terrain.ComputeCount}; Bewuchs Ø {WorldArt.WorldArtLayer.BuildMs / Math.Max(1, WorldArt.WorldArtLayer.BuildCount):0.0} ms");
            GetTree().Quit();
        }

        private Vector2? _fireMid;

        /// <summary>
        /// --crossings: Brücken rund um den Start, Trittsteine und Steinbrücken im nächsten vulkanischen Gebirgszug. Jede geprüfte wird
        /// mit dem Körper der Figur in beiden Richtungen überquert. --crossings=Zahl: so viele je Art.
        /// </summary>
        private async Task CheckCrossings(Player player, List<(string Name, Vector2 Pos)> spots)
        {
            var watch = Stopwatch.StartNew();
            int many = int.TryParse(Arg("crossings"), out int c) ? c : 10;
            var plans = _terrain.CrossingsNear(new Rect2(-20000f, -20000f, 40000f, 40000f));
            int roads = plans.Count;
            if (_fireMid is { } mid) _map.Basins.Crossings(new Rect2(mid, Vector2.Zero).Grow(26000f), plans);
            GD.Print($"UEBERGAENGE geplant: {roads} um den Start, {plans.Count - roads} im vulkanischen Gebirgszug; {watch.ElapsedMilliseconds}ms");
            {
                // Wie kommen die Wege über Flüsse, und welche Nachbardörfer haben keinen?
                float cellPx = Villages.VillageManager.Instance.CellTiles * 64f;
                var all = _terrain.Roads.RoutesNear(new Rect2(-20000f, -20000f, 40000f, 40000f)).ToList();
                int fords = 0, streams = 0; var bends = new List<float>();
                foreach (var r in all)
                {
                    bool wet = false; Vector2 from = r[0]; float run = 0f;
                    for (int i = 1; i < r.Length; i++)
                    {
                        run += r[i].DistanceTo(r[i - 1]);
                        if (run >= 2000f) { if (_terrain.BaseHeight(r[i]) > 110f) bends.Add(run / r[i].DistanceTo(from)); from = r[i]; run = 0f; }
                        for (float t = 0f; t < 1f; t += 24f / Mathf.Max(24f, r[i].DistanceTo(r[i - 1])))
                        {
                            var p = r[i - 1].Lerp(r[i], t);
                            bool now = _map.GetBiomeAt(p) == BiomeType.Shallows;
                            if (now && !wet)
                            {
                                int x = Mathf.RoundToInt(p.X / 256f), y = Mathf.RoundToInt(p.Y / 256f); bool river = false;
                                for (int k = 0; k < 9; k++) { int u = x + k % 3 - 1, v = y + k / 3 - 1; river |= _map.Basins.Store.Get(_map.Basins.Store.World.OwnerAt(u, v, out _, out _)) is { } o && o.Has(u, v, out int q) && o.Water[q] == Generation.WaterKind.River; }
                                if (river) fords++; else streams++;
                            }
                            wet = now;
                        }
                    }
                }
                GD.Print($"UEBERGAENGE {all.Count} Wege im Umkreis von 312 Kacheln: Furt durch Bach {streams}, durch Fluss {fords}, Brücken {roads}; im Gebirge {bends.Count} Stücke, Umweg {(bends.Count == 0 ? 0f : 100f * (bends.Average() - 1f)):0}% (höchstens {(bends.Count == 0 ? 0f : 100f * (bends.Max() - 1f)):0}%); ohne Verbindung: {_terrain.Roads.Failed}");
            }
            var water = WorldArt.WorldArtLayer.Water;
            var seen = new Dictionary<string, int>(); int bad = 0, tested = 0, cut = 0; var wide = new List<float>();
            var hops = new List<(float Lift, float Off)>();
            foreach (var planned in plans)
            {
                // Quert ein Weg dicht daneben, ersetzt seine Brücke diesen Übergang; sie wird dann statt seiner geprüft
                var plan = planned;
                var built = _terrain.CrossingsNear(new Rect2(planned.Mid, Vector2.Zero).Grow(200f));
                if (!built.Contains(planned))
                {
                    if (built.Count == 0) { bad++; GD.Print($"UEBERGANG fehlt: {planned}"); continue; }
                    plan = built.MinBy(o => o.Mid.DistanceTo(planned.Mid));
                    seen["durch Wegbrücke ersetzt"] = seen.GetValueOrDefault("durch Wegbrücke ersetzt") + 1;
                }
                // Wasser und Lava liest Resolve aus der Karte, dafür muss der Ort nicht geladen sein
                if (Crossing.Resolve(water, plan) is not { } x) { seen["nichts zu queren"] = seen.GetValueOrDefault("nichts zu queren") + 1; continue; }
                string kind = x.Type + (plan.Joint ? "-Teilstück" : x.Vertical ? "-senkrecht" : "-waagerecht");
                int n = seen[kind] = seen.GetValueOrDefault(kind) + 1;
                if (!plan.Joint) wide.Add(x.From.DistanceTo(x.To));
                if (n > many) continue;
                if (n <= 2) spots.Add(($"{kind}{n - 1}", x.Rect.GetCenter()));
                await Visit(player, plan.Mid);
                tested++;
                Raster(plan.Mid);
                if (!plan.Joint) foreach (var end in new[] { x.From, x.To }) if (!ReachedNear(end)) { cut++; GD.Print($"UEBERGANG abgeschnitten: {kind} {end}"); }
                var lift = new Vector2(0f, Villages.VillageArt.SortLift);
                if (x.Type == Crossing.Kind.Stones && n <= 4)
                {
                    // Mitten über einer Lücke stehen bleiben: Die Figur muss auf den nächsten Stein rücken
                    Vector2 at = x.Rect.GetCenter(), gap = x.Vertical ? new Vector2(at.X, Mathf.Floor(at.Y / 64f) * 64f + 31f) : new Vector2(Mathf.Floor(at.X / 64f) * 64f + 31f, at.Y);
                    player.GlobalPosition = gap - lift;
                    Crossing.Hop(gap, out float up, out _);
                    player.SetPhysicsProcess(true);
                    for (int i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    player.SetPhysicsProcess(false);
                    Crossing.Hop(player.GlobalPosition + lift, out _, out Vector2 off);
                    hops.Add((up, off.Length()));
                }
                Vector2 start = plan.JointA ? plan.A : x.From, stop = plan.JointB ? plan.B : x.To;   // geknickte Reihe: nur bis zum Knick
                foreach (var (a, b) in new[] { (start, stop), (stop, start) })
                {
                    player.GlobalPosition = a - lift;
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    Vector2 step = (b - a).Normalized() * 6f; bool stuck = water.IsWater(a); string what = "";
                    for (float t = 0f; t < a.DistanceTo(b) && !stuck; t += 6f) stuck = (player.MoveAndCollide(step) is { } hit && (what = $"{((Node)hit.GetCollider()).Name} {hit.GetNormal()}") != null) || water.IsWater(player.GlobalPosition + lift);
                    if (stuck && bad++ < 15) GD.Print($"UEBERGANG gesperrt=1: {kind} {a} → {b}, fest bei {player.GlobalPosition + lift} an {what}, Start im Wasser {water.IsWater(a)}, Wand {_terrain.IsWall(player.GlobalPosition + lift + step * 3f)}; Umgebung {string.Join(" ", Enumerable.Range(0, 9).Select(k => { var q = player.GlobalPosition + lift + new Vector2(k % 3 - 1, k / 3 - 1) * 24f; return $"{(water.IsWater(q) ? "L" : "-")}{(_terrain.IsWall(q) ? "W" : "-")}"; }))}");
                }
            }
            if (hops.Count > 0) GD.Print($"UEBERGAENGE Trittsteine: Sprunghöhe höchstens {hops.Max(h => h.Lift):0}, nach dem Anhalten höchstens {hops.Max(h => h.Off):0} px neben der Steinmitte ({hops.Count} Proben)");
            GD.Print("UEBERGAENGE " + string.Join(", ", seen.Select(p => $"{p.Key} {p.Value}")) + $"; Länge {wide.DefaultIfEmpty().Min():0}–{wide.DefaultIfEmpty().Max():0}; geprüft {tested}, gesperrt {bad}, ohne Anschluss {cut}");
        }

        /// <summary>Die nächsten großen Gebirgszüge.</summary>
        private List<Generation.BasinWorld.Range> NearRanges(int count)
        {
            var all = new List<Generation.BasinWorld.Range>();
            for (int y = -3; y <= 3; y++) for (int x = -3; x <= 3; x++) if (_map.Basins.Store.World.RangeOf(new Vector2I(x, y)) is { Exists: true } r) all.Add(r);
            return all.OrderBy(r => (r.A + r.B).Length()).Take(count).ToList();
        }

        /// <summary>
        /// Bergdörfer: Wie viele gibt es, und führen ihre Wege über einen Kamm? Über einen Kamm heißt: Der Weg
        /// steigt mindestens 50 über das höhere seiner beiden Enden. Ein Sattel ist der höchste Punkt, wenn es quer zum Weg auf
        /// beiden Seiten (bis 1400 px) noch mindestens 20 höher geht. Gezählt wird in 28 × 28 Dorfzellen um den Start.
        /// </summary>
        private void CheckValleys(Villages.VillageManager vm)
        {
            var valley = new List<Villages.VillageSite>();
            for (int y = -14; y < 14; y++) for (int x = -14; x < 14; x++) if (vm.SiteAt(new Vector2I(x, y)) is { Valley: true } s) valley.Add(s);
            int routes = 0, over = 0, saddle = 0;
            var seen = new HashSet<Vector2[]>();
            foreach (var v in valley)
                foreach (var r in _terrain.Roads.RoutesNear(new Rect2(v.Position - new Vector2(900f, 900f), new Vector2(1800f, 1800f))))
                {
                    if (!seen.Add(r) || (r[0].DistanceTo(v.Position) > 1500f && r[^1].DistanceTo(v.Position) > 1500f)) continue;
                    routes++;
                    int top = 0;
                    for (int i = 1; i < r.Length; i++) if (_terrain.BaseHeight(r[i]) > _terrain.BaseHeight(r[top])) top = i;
                    float peak = _terrain.BaseHeight(r[top]);
                    if (peak - Mathf.Max(_terrain.BaseHeight(r[0]), _terrain.BaseHeight(r[^1])) < 50f) continue;
                    over++;
                    Vector2 dir = (r[Math.Min(top + 1, r.Length - 1)] - r[Math.Max(top - 1, 0)]).Normalized(), side = new(-dir.Y, dir.X);
                    float Rise(float s) => new[] { 300f, 700f, 1400f }.Max(d => _terrain.BaseHeight(r[top] + side * s * d)) - peak;
                    bool pass = Rise(1f) > 20f && Rise(-1f) > 20f;
                    if (pass) saddle++;
                    string across = string.Join(" ", new[] { -1400f, -700f, -300f, 300f, 700f, 1400f }.Select(d => $"{_terrain.BaseHeight(r[top] + side * d):0}"));
                    GD.Print($"BERGWEG {(pass ? "Sattel" : "Kamm")} bei {r[top].Round()} h={peak:0}, Enden h={_terrain.BaseHeight(r[0]):0}/{_terrain.BaseHeight(r[^1]):0}, quer {across}");
                }
            GD.Print($"BERGDOERFER {valley.Count} im Tal: {string.Join(" ", valley.Take(8).Select(s => $"{s.Position.Round()} h={_terrain.BaseHeight(s.Position):0}"))}");
            GD.Print($"BERGDOERFER Wege {routes}, davon über einen Kamm {over}, dort am Sattel {saddle}");
        }

        /// <summary>--places: Abstände aller Dörfer (auch Fährdörfer) und Zahl der Gräber im Umkreis von 660 Kacheln.</summary>
        private void CheckPlaces(GameWorld world)
        {
            var watch = Stopwatch.StartNew();
            var vm = Villages.VillageManager.Instance;
            float cell = world.HeroTombs.CellTiles * 64f;
            // --places=rueckwaerts: Dörfer zuerst und in umgekehrter Reihenfolge abfragen; die Prüfsumme muss gleich bleiben
            if (Arg("places") == "rueckwaerts")
                for (int y = 9; y >= -9; y--) for (int x = 9; x >= -9; x--) vm.SiteAt(new Vector2I(x, y));
            var graves = new List<Tombs.TombManager.Place>();
            for (int y = -3; y < 3; y++)
                for (int x = -3; x < 3; x++)
                    if (world.HeroTombs.Settle(new Vector2(x + 0.5f, y + 0.5f) * cell) is { } g) graves.Add(g);
            long graveMs = watch.ElapsedMilliseconds; watch.Restart();
            var all = new List<Villages.VillageSite>();
            int n = Mathf.CeilToInt(3f * cell / (vm.CellTiles * 64f));
            for (int y = -n; y < n; y++) for (int x = -n; x < n; x++) if (vm.SiteAt(new Vector2I(x, y)) is { } s) all.Add(s);
            all.AddRange(graves.Select(g => g.Route.Village).Where(v => !all.Contains(v)));
            GD.Print($"SEEDOERFER mit Platz für eine Grabinsel: {all.Count(s => s.Fetch > 4500f)}");
            var gaps = all.Select(a => all.Where(b => b != a).Min(b => b.Position.DistanceTo(a.Position)) / 64f).OrderBy(d => d).ToList();
            GD.Print($"DOERFER {all.Count} in {4 * n * n} Zellen, davon am See {all.Count(s => s.IsLake)}, Fährdörfer {all.Count(s => s.Ferry)}; nächster Nachbar in Kacheln: kleinster {gaps[0]:0.0}, Mitte {gaps[gaps.Count / 2]:0}, größter {gaps[^1]:0}; {watch.ElapsedMilliseconds}ms");
            CheckValleys(vm);
            GD.Print("DOERFER Biome: " + string.Join(", ", all.GroupBy(s => _map.GetBiomeAt(s.Position)).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
            GD.Print($"GRAEBER {graves.Count} in 36 Zellen, Überfahrt {string.Join(" ", graves.Select(g => $"{g.Route.Crossing:0}"))}; {graveMs}ms");
            // Lage prüfen: Dorf auf Land, ganze Fahrrinne im Wasser, Inseln überlappen sich nicht
            int bad = 0;
            foreach (var g in graves)
            {
                var r = g.Route; Vector2 side = new(-r.Axis.Y, r.Axis.X);
                bool ok = VillageOk(r.Village) && Tombs.FerryRoute.RouteClear(_map, g.Position, Tombs.TombManager.IslandPx, r.VillageDock, r.IslandDock, side)
                          && _map.GetBiomeAt(r.IslandPierStart) == BiomeType.Island && _map.GetBiomeAt(g.Position) == BiomeType.HeroTomb
                          && graves.All(o => o == g || o.Position.DistanceTo(g.Position) > 2f * Tombs.TombManager.IslandPx);
                if (!ok) { bad++; GD.Print($"GRAB falsch=1: Zelle {g.Cell} bei {g.Position}"); }
            }
            GD.Print($"GRAEBER fehlerhaft {bad}");
            // Fingerabdruck: muss gleich bleiben, egal in welcher Reihenfolge gefragt wird
            uint sum = 0;
            foreach (var s in all) sum += (uint)HashCode((int)s.Position.X, (int)s.Position.Y, (int)s.Radius, s.LakeDir);
            GD.Print($"ORTE Prüfsumme {sum:X8} (Gräber {graves.Aggregate(0u, (h, g) => h + (uint)HashCode(g.Tile.X, g.Tile.Y, 0, 0)):X8})");
        }

        /// <summary>Horte der legendären Gegner: Anzahl je Gegner; keiner in einem Dorf, auf einem Weg oder auf einem abgeschnittenen Fleck.</summary>
        private List<Vector2> CheckLairs(GameWorld world)
        {
            var lairs = new List<Legendary.LegendaryManager.Lair>();
            for (int y = -7; y < 7; y++) for (int x = -7; x < 7; x++) if (world.Legendary.LairInCell(new Vector2I(x, y)) is { } l) lairs.Add(l);
            GD.Print($"HORTE {lairs.Count} in 196 Zellen: " + string.Join(", ", lairs.GroupBy(l => l.Foe.Id).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
            foreach (var l in lairs)
            {
                var t = _map.WorldToTile(l.Position);
                bool shore = l.Foe.Id == Legendary.LegendaryCatalog.ShoreFoe;
                int lake = 99;
                if (shore)
                    for (int v = -8; v <= 8; v++) for (int u = -8; u <= 8; u++)
                        if (_map.Basins.IsLakeOrSea(t.X + u, t.Y + v)) lake = Math.Min(lake, (int)new Vector2(u, v).Length());
                // zusammenhängendes Land ringsum, höchstens 3000 Kacheln
                var seen = new HashSet<Vector2I> { t }; var next = new Queue<Vector2I>(seen);
                while (next.Count > 0 && seen.Count < 3000)
                {
                    var c = next.Dequeue();
                    foreach (var d in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down })
                        if (_map.GetBiomeAtTile(c + d) is not (BiomeType.Water or BiomeType.FrozenWater or BiomeType.Lava) && seen.Add(c + d)) next.Enqueue(c + d);
                }
                bool village = Villages.VillageManager.Instance.IsVillageSite(l.Position, 300f);
                bool small = seen.Count < 3000;
                float road = _terrain.RoadDistance(l.Position);
                bool far = shore && lake > 4;
                if (village || small || far || road < 60f) GD.Print($"HORT falsch=1: {l.Key} bei {l.Position}: Dorf {village}, Land {seen.Count}, Weg {road:0}, Ufer {lake}");
                if (shore) GD.Print($"HORT Ufer: {l.Position} {_map.GetBiomeAt(l.Position)}, Wasser in {lake} Kacheln");
            }
            return lairs.Where(l => l.Foe.Id == Legendary.LegendaryCatalog.ShoreFoe).Select(l => l.Position).OrderBy(p => p.Length()).ToList();
        }

        private static int HashCode(int a, int b, int c, int d) => ((a * 73856093) ^ (b * 19349663)) + c * 31 + d;
        private bool VillageOk(Villages.VillageSite s) => !Villages.VillageManager.IsBlocked(_map.GetBiomeAt(s.Position));

        /// <summary>Messorte in Welten aus Flussgebieten: Läufe in der Nähe des Starts, dazu der nächste vulkanische und der nächste vereiste Gebirgszug.</summary>
        private void BasinSpots(List<(string Name, Vector2 Pos)> spots)
        {
            var b = _map.Basins; var world = b.Store.World;
            void Near(string name, Vector2 mid, int reach, Func<int, int, bool> hit, int count = 1)
            {
                var found = new List<Vector2>();
                for (int r = 0; r < reach && found.Count < count; r += 2)
                    for (int k = 0; k < 8 + r * 2 && found.Count < count; k++)
                    {
                        var c = mid + Vector2.FromAngle(Mathf.Tau * k / (8 + r * 2)) * r;
                        int x = Mathf.RoundToInt(c.X), y = Mathf.RoundToInt(c.Y);
                        if (!hit(x, y)) continue;
                        var p = new Vector2(x, y) * 256f;
                        if (found.All(f => f.DistanceTo(p) > 6000f)) found.Add(p);
                    }
                for (int i = 0; i < found.Count; i++) spots.Add(($"{name}{i}", found[i]));
            }
            bool All(int x, int y, int r, BiomeType want) => b.CellBiome(x, y) == want && b.CellBiome(x + r, y) == want && b.CellBiome(x - r, y) == want && b.CellBiome(x, y + r) == want && b.CellBiome(x, y - r) == want;
            BiomeType T(int x, int y) => b.Tile(x * 4, y * 4);
            Generation.WaterKind Water(int x, int y) => b.Store.Get(world.OwnerAt(x, y, out _, out _)) is { } o && o.Has(x, y, out int i) ? o.Water[i] : default;
            Near("Wiese", Vector2.Zero, 200, (x, y) => All(x, y, 4, BiomeType.Meadow));
            Near("Wald", Vector2.Zero, 200, (x, y) => All(x, y, 4, BiomeType.Forest));
            Near("Bach", Vector2.Zero, 200, (x, y) => Water(x, y) == Generation.WaterKind.Stream, 2);
            Near("Fluss", Vector2.Zero, 200, (x, y) => Water(x, y) == Generation.WaterKind.River && T(x, y) == BiomeType.Water, 2);
            Near("Furt", Vector2.Zero, 200, (x, y) => Water(x, y) == Generation.WaterKind.River && T(x, y) == BiomeType.Shallows, 2);
            Near("Muendung", Vector2.Zero, 200, (x, y) => Water(x, y) == Generation.WaterKind.Stream && (Water(x + 1, y) == Generation.WaterKind.River || Water(x, y + 1) == Generation.WaterKind.River || Water(x - 1, y) == Generation.WaterKind.River), 2);
            Near("Sumpf", Vector2.Zero, 200, (x, y) => All(x, y, 3, BiomeType.Swamp));
            Near("Gebirge", Vector2.Zero, 200, (x, y) => All(x, y, 3, BiomeType.Mountains), 2);
            var ranges = new List<Generation.BasinWorld.Range>();
            for (int y = -4; y <= 4; y++) for (int x = -4; x <= 4; x++) if (world.RangeOf(new Vector2I(x, y)) is { Exists: true } r) ranges.Add(r);
            foreach (bool fire in new[] { true, false })
            {
                var mids = ranges.Where(r => r.Fire == fire).Select(r => (r.A + r.B) * 0.5f).Where(m => m.Length() * 4f > 2000f).OrderBy(m => m.Length()).Take(1).ToList();
                if (mids.Count == 0) continue;
                if (fire)
                {
                    Near("Lava", mids[0], 160, (x, y) => T(x, y) == BiomeType.Lava, 3);
                    Near("Kruste", mids[0], 160, (x, y) => T(x, y) == BiomeType.CooledLava);
                    _fireMid = mids[0] * 256f;
                    Near("Vulkan", mids[0], 160, (x, y) => b.CellBiome(x, y) == BiomeType.Volcano && b.Height(x, y) > 600f);
                }
                else
                {
                    Near("Eisberg", mids[0], 160, (x, y) => All(x, y, 2, BiomeType.IceMountain));
                    Near("Hochebene", mids[0], 160, (x, y) => All(x, y, 4, BiomeType.IceWaste));
                    Near("Gipfel", mids[0], 160, (x, y) => b.Height(x, y) > 650f);
                }
                if (fire) Near("Weide", mids[0], 160, (x, y) => All(x, y, 3, BiomeType.Highland));
            }
        }

        private async Task Visit(Player player, Vector2 foot)
        {
            player.GlobalPosition = foot - new Vector2(0f, 40f);
            for (int i = 0; i < 400; i++)   // weit entfernte Orte: Flussgebiete müssen erst berechnet werden
            {
                await Frames(1);
                var c = _map.WorldToChunk(foot);
                bool all = true;
                for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) all &= _map.IsChunkLoaded(c + new Vector2I(x, y));
                if (all) break;
            }
            await Frames(3);
            CollectShapes(foot, 2300f);
        }

        // ─── Kollision einsammeln ─────────────────────────────────────────

        private readonly List<Vector3> _circles = new();
        private readonly List<Rect2> _rects = new();
        private bool InRect(Vector2 p) { foreach (var r in _rects) if ((p - p.Clamp(r.Position, r.End)).Length() < Body) return true; return false; }

        // Kollision liegt um 32 px (VillageArt.CollisionLift) über dem Fußpunkt; hier zurückgerechnet
        private void CollectShapes(Vector2 center, float range)
        {
            _circles.Clear(); _rects.Clear();
            foreach (Node n in GetTree().Root.FindChildren("*", "CollisionShape2D", true, false))
            {
                if (n is not CollisionShape2D cs || cs.GetParent() is not StaticBody2D b || (b.CollisionLayer & (WorldArt.WorldArtLayer.SolidLayer | WaterMap.Layer)) == 0 || b.IsQueuedForDeletion()) continue;
                Vector2 p = cs.GlobalPosition + new Vector2(0f, 32f);
                if (Mathf.Abs(p.X - center.X) > range || Mathf.Abs(p.Y - center.Y) > range) continue;
                if (cs.Shape is CircleShape2D c) _circles.Add(new Vector3(p.X, p.Y, c.Radius));
                else if (cs.Shape is RectangleShape2D r) _rects.Add(new Rect2(p - r.Size * 0.5f, r.Size));
            }
        }

        private bool[] _solid; private bool[] _reach; private Vector2 _from; private const int N = 2048 / Res * 2;

        private void Raster(Vector2 center)
        {
            _solid = new bool[N * N]; _reach = new bool[N * N];
            _from = center - new Vector2(N, N) * Res * 0.5f;
            void Mark(Rect2 box, Func<Vector2, bool> hit)
            {
                int x0 = Math.Max(0, (int)((box.Position.X - _from.X) / Res)), x1 = Math.Min(N - 1, (int)((box.End.X - _from.X) / Res) + 1);
                int y0 = Math.Max(0, (int)((box.Position.Y - _from.Y) / Res)), y1 = Math.Min(N - 1, (int)((box.End.Y - _from.Y) / Res) + 1);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                    if (!_solid[y * N + x] && hit(_from + new Vector2(x + 0.5f, y + 0.5f) * Res)) _solid[y * N + x] = true;
            }
            foreach (var c in _circles) { var m = new Vector2(c.X, c.Y); float r = c.Z + Body; Mark(new Rect2(m - new Vector2(r, r), new Vector2(2 * r, 2 * r)), p => p.DistanceSquaredTo(m) < r * r); }
            foreach (var r in _rects) Mark(r.Grow(Body), p => (p - p.Clamp(r.Position, r.End)).LengthSquared() < Body * Body);
            // erreichbar vom Rand des Ausschnitts
            var q = new Queue<int>();
            void Push(int x, int y) { int i = y * N + x; if (!_solid[i] && !_reach[i]) { _reach[i] = true; q.Enqueue(i); } }
            for (int i = 0; i < N; i++) { Push(i, 0); Push(i, N - 1); Push(0, i); Push(N - 1, i); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % N, y = i / N;
                if (x > 0) Push(x - 1, y); if (x < N - 1) Push(x + 1, y); if (y > 0) Push(x, y - 1); if (y < N - 1) Push(x, y + 1);
            }
        }

        /// <summary>Kommt man vom Rand des Ausschnitts bis an diese Stelle?</summary>
        private bool ReachedNear(Vector2 pos)
        {
            for (int y = -3; y <= 3; y++)
                for (int x = -3; x <= 3; x++)
                {
                    Vector2 q = (pos - _from) / Res + new Vector2(x, y);
                    if (_reach[(int)q.Y * N + (int)q.X]) return true;
                }
            return false;
        }

        private bool ReachesEdge(Vector2 pos)
        {
            for (int d = 60; d < 200; d += 16)
            {
                Vector2 q = (pos + new Vector2(0f, d) - _from) / Res;
                if (_reach[(int)q.Y * N + (int)q.X]) return true;
            }
            return false;
        }

        private void Measure(Vector2 center, SortedDictionary<string, (int Free, int Reach, int All)> share)
        {
            Raster(center);
            const int skip = 260 / Res;   // Umkreis der Figur wird freigehalten
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    if (Math.Abs(x - N / 2) < skip && Math.Abs(y - N / 2) < skip) continue;
                    Vector2 p = _from + new Vector2(x + 0.5f, y + 0.5f) * Res;
                    if (Villages.VillageManager.Instance.IsVillageSite(p, 100f)) continue;
                    var b = _map.GetBiomeAt(p);
                    var keys = new List<string> { b.ToString() };
                    if (b == BiomeType.Mountains) { float h = _terrain.Height(p); keys.Add(h < TerrainMap.TreeLine ? "Mountains 1 Bergwald" : h < TerrainMap.ShrubLine ? "Mountains 2 Straeucher" : "Mountains 3 Fels"); }
                    foreach (var k in keys)
                    {
                        share.TryGetValue(k, out var v);
                        share[k] = (v.Free + (_solid[y * N + x] ? 0 : 1), v.Reach + (_reach[y * N + x] ? 1 : 0), v.All + 1);
                    }
                }
        }

        private async Task Shot(string dir, string name)
        {
            foreach (var layer in GetTree().Root.FindChildren("*", "CanvasLayer", true, false)) ((CanvasLayer)layer).Visible = false;
            if (Arg("nur-boden") != null) WorldArt.WorldArtLayer.ShowObjects(false);   // Geländevergleich ohne Bewuchs
            var cam = GetViewport().GetCamera2D();
            cam.ProcessMode = ProcessModeEnum.Disabled;
            float play = (cam as CoopCamera)?.HeightZoom ?? 1f;   // so weit zoomt das Spiel hier
            foreach (float zoom in new[] { play, 0.42f })
            {
                cam.Zoom = new Vector2(zoom, zoom);
                var pp = ((Node2D)GetTree().GetFirstNodeInGroup("player")).GlobalPosition;
                cam.GlobalPosition = pp - new Vector2(0f, Elevation.LiftAt(pp));   // gezeichnete Figur in die Mitte
                cam.ResetSmoothing();
                await Frames(zoom == play ? 90 : 40);
                double fps = Engine.GetFramesPerSecond();
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}_{(zoom == play ? "nah" : "weit")}.png");
                GD.Print($"BILD {name} zoom={zoom} fps={fps:0}");
            }
            cam.ProcessMode = ProcessModeEnum.Inherit;
        }
    }
}
