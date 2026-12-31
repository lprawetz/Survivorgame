using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Lässt in regelmäßigen Abständen einen Händler in der Nähe der Gruppe erscheinen.
    /// „Goldene Gelegenheit“ ruft SpawnMerchantNear direkt auf.
    ///
    /// Händler bleiben, wo sie einmal lagern: Sie ziehen nicht weiter und werden mit dem
    /// Spielstand der Runde gespeichert (Ort und verbliebene Angebote).
    ///
    /// Sie erscheinen knapp außerhalb des Bildes, damit sie nicht sichtbar ins Spiel „ploppen“,
    /// und nie im Wasser, in Dörfern oder an anderen Orten (Schmieden, Caches, Türme, Horte,
    /// Gräber) – und nicht direkt neben einem anderen Händler.
    /// </summary>
    public partial class MerchantSpawner : Node
    {
        [Export] public PackedScene MerchantScene    { get; set; }
        [Export] public float       SpawnInterval    { get; set; } = 150f; // halb so viele Händler wie mit 75 s
        [Export] public float       FirstSpawnDelay  { get; set; } = 40f;
        /// <summary>Abstand hinter dem Bildrand (px Welt). Klein genug, dass man ihn beim Weiterlaufen findet.</summary>
        [Export] public float       OffscreenMargin  { get; set; } = 90f;
        /// <summary>Mindestabstand zwischen zwei Händlern (px).</summary>
        [Export] public float       MerchantSpacing  { get; set; } = 1200f;

        [Signal] public delegate void MerchantSpawnedEventHandler(Merchant merchant);

        private readonly RandomNumberGenerator _rng = new();
        private readonly List<Merchant> _merchants = new();
        private Timer _timer;

        public override void _Ready()
        {
            AddToGroup("merchant_spawner");
            _rng.Randomize();

            _timer = new Timer { WaitTime = FirstSpawnDelay, Autostart = true };
            _timer.Timeout += () =>
            {
                SpawnPeriodic();
                _timer.Start(SpawnInterval);
            };
            AddChild(_timer);
        }

        private void SpawnPeriodic()
        {
            Player anchor = null;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) { anchor = p; break; }
            if (anchor == null) return;

            var pos = OffscreenPosition(anchor.GlobalPosition, anchor.LastMoveDirection);
            if (pos.HasValue) SpawnMerchantAt(pos.Value);
        }

        /// <summary>
        /// Händler in der Nähe, aber außerhalb des Bildes – bevorzugt in Laufrichtung, damit man
        /// ihn gleich entdeckt. distance wird nur genutzt, wenn es keine Kamera gibt.
        /// </summary>
        public Merchant SpawnMerchantNear(Vector2 position, float distance)
        {
            var player = FindClosestPlayer(position);
            if (GetViewport().GetCamera2D() != null)
            {
                var pos = OffscreenPosition(position, player?.LastMoveDirection ?? Vector2.Zero);
                return pos.HasValue ? SpawnMerchantAt(pos.Value) : null;
            }
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var pos = position + Vector2.FromAngle(_rng.RandfRange(0f, Mathf.Tau)) * distance;
                if (IsFreeSpot(pos)) return SpawnMerchantAt(pos);
            }
            return null;
        }

        private Merchant SpawnMerchantAt(Vector2 position, Godot.Collections.Dictionary preset = null)
        {
            if (MerchantScene == null) return null;
            var merchant = MerchantScene.Instantiate<Merchant>();
            merchant.GlobalPosition = position;
            merchant.Lifetime       = 0f;   // bleibt dauerhaft
            merchant.Preset         = preset;
            GameWorld.AddToWorld(this, merchant);
            _merchants.Add(merchant);
            merchant.TreeExiting += () => _merchants.Remove(merchant);
            EmitSignal(SignalName.MerchantSpawned, merchant);
            return merchant;
        }

        /// <summary>
        /// Punkt knapp hinter dem Bildrand. Die Richtung streut um die Laufrichtung (±70°),
        /// ohne Laufrichtung zufällig. Der Abstand richtet sich nach dem sichtbaren Rechteck
        /// (Zoom der Coop-Kamera), nicht nach einem Kreis – so landet er nah am Rand.
        /// </summary>
        private Vector2? OffscreenPosition(Vector2 fallbackCenter, Vector2 moveDir)
        {
            var     camera = GetViewport().GetCamera2D();
            Vector2 half   = GetViewport().GetVisibleRect().Size * 0.5f / (camera?.Zoom ?? Vector2.One);
            Vector2 center = camera?.GetScreenCenterPosition() ?? fallbackCenter;

            float angle = moveDir == Vector2.Zero
                ? _rng.RandfRange(0f, Mathf.Tau)
                : moveDir.Angle() + _rng.RandfRange(-1.2f, 1.2f);

            // Mit Lager-Grafik reicht der Händler weit über seinen Ursprung hinaus: so weit hinter den
            // Bildrand, dass nichts davon sichtbar auftaucht.
            for (int attempt = 0; attempt < 32; attempt++)
            {
                int k = attempt % 8;   // 8 Richtungen um die Laufrichtung, je Runde weiter hinaus
                Vector2 dir = Vector2.FromAngle(angle + (k == 0 ? 0f : (k % 2 == 1 ? 1 : -1) * ((k + 1) / 2) * 0.45f));
                float margin = OffscreenMargin;
                if (MerchantCamp.Available)
                {
                    var b = MerchantCamp.Bounds;   // Ausdehnung des Lagers in Richtung Bildmitte
                    float reach = Mathf.Max(dir.X > 0 ? -b.Position.X : b.End.X, 0f) * Mathf.Abs(dir.X)
                                + Mathf.Max(dir.Y > 0 ? -b.Position.Y : b.End.Y, 0f) * Mathf.Abs(dir.Y);
                    margin = Mathf.Max(margin, reach + 20f);
                }
                // Strahl vom Bildmittelpunkt bis zum Bildrand, dann margin weiter
                float tx = Mathf.Abs(dir.X) > 0.001f ? half.X / Mathf.Abs(dir.X) : float.MaxValue;
                float ty = Mathf.Abs(dir.Y) > 0.001f ? half.Y / Mathf.Abs(dir.Y) : float.MaxValue;
                // Ab dem 9. Versuch zusätzlich weiter hinaus, falls die nahe Umgebung belegt ist
                float extra = attempt < 8 ? 0f : (attempt / 8) * 220f;
                Vector2 pos = center + dir * (Mathf.Min(tx, ty) + margin + extra);
                if (IsFreeSpot(pos)) return pos;
            }
            return null;   // ringsum kein Platz: diesmal kein Händler
        }

        /// <summary>Platz für ein Lager: trocken, kein Grab und kein anderer Ort, kein Händler in der Nähe.</summary>
        private bool IsFreeSpot(Vector2 pos)
        {
            var map = GameWorld.Instance?.Map;
            if (map != null && !IsDry(map, pos)) return false;

            float clearing = WorldArt.WorldArtLayer.MerchantClearing;
            if (Villages.VillageManager.Instance?.IsVillageSite(pos, clearing) == true) return false;
            if (GameWorld.Instance?.Forges?.IsForgeSite(pos, clearing) == true) return false;
            if (Poi.PoiManager.Instance?.IsPoiSite(pos, clearing) == true) return false;
            if (Legendary.LegendaryManager.Instance?.IsLairSite(pos, 700f) == true) return false;
            if (GameWorld.Instance?.HeroTombs?.IsTombSite(pos, 1150f) == true) return false;

            // kein Lager in eine Felswand, höchstens am Wegrand
            var terrain = GameWorld.Instance?.Terrain;
            if (Core.GameplaySettings.NewWorldArt && terrain != null && (!terrain.IsOpen(pos, 190f) || terrain.RoadDistance(pos) < 130f)) return false;

            foreach (var m in _merchants)
                if (IsInstanceValid(m) && m.GlobalPosition.DistanceTo(pos) < MerchantSpacing) return false;
            return true;
        }

        /// <summary>
        /// Kein Wasser (auch kein Eiswasser) und kein Grab unter dem Händler und – mit Lager-Grafik –
        /// auch nicht unter den Ecken und Kanten des Lagers.
        /// </summary>
        private static bool IsDry(MapGenerator map, Vector2 pos)
        {
            static bool Bad(BiomeType b) => b == BiomeType.Water || b == BiomeType.FrozenWater || b == BiomeType.HeroTomb || b is BiomeType.Shallows or BiomeType.Lava;
            if (Bad(map.GetBiomeAt(pos))) return false;
            if (!MerchantCamp.Available) return true;
            var b = MerchantCamp.Bounds;
            for (int ix = 0; ix <= 2; ix++)
            for (int iy = 0; iy <= 2; iy++)
            {
                var p = pos + b.Position + new Vector2(b.Size.X * ix * 0.5f, b.Size.Y * iy * 0.5f);
                if (Bad(map.GetBiomeAt(p))) return false;
            }
            return true;
        }

        private Player FindClosestPlayer(Vector2 position)
        {
            Player best = null; float bestD = float.MaxValue;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead && p.GlobalPosition.DistanceSquaredTo(position) < bestD)
                { best = p; bestD = p.GlobalPosition.DistanceSquaredTo(position); }
            return best;
        }

        // ─── Spielstand der Runde ─────────────────────────────────────────

        public Godot.Collections.Dictionary CaptureState()
        {
            var list = new Godot.Collections.Array();
            foreach (var m in _merchants)
                if (IsInstanceValid(m)) list.Add(m.CaptureState());
            return new Godot.Collections.Dictionary { ["merchants"] = list, ["next"] = _timer?.TimeLeft ?? SpawnInterval };
        }

        public void RestoreState(Godot.Collections.Dictionary d)
        {
            foreach (var m in _merchants.ToArray())
                if (IsInstanceValid(m)) m.Despawn();
            _merchants.Clear();

            foreach (var v in Core.SessionSave.Arr(d, "merchants"))
            {
                var md = v.AsGodotDictionary();
                SpawnMerchantAt(new Vector2(Core.SessionSave.Float(md, "x"), Core.SessionSave.Float(md, "y")), md);
            }
            float next = Core.SessionSave.Float(d, "next", FirstSpawnDelay);
            if (_timer != null && next > 0f) _timer.Start(next);
        }
    }
}
