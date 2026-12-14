using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// LÃ¤sst in regelmÃ¤Ãigen AbstÃ¤nden einen HÃ¤ndler in der NÃ¤he der Gruppe erscheinen.
    /// Der vorherige HÃ¤ndler zieht dann weiter. âGoldene Gelegenheit" ruft
    /// SpawnMerchantNear direkt auf.
    ///
    /// HÃ¤ndler erscheinen knapp auÃerhalb des Bildes, damit sie nicht sichtbar ins Spiel
    /// âploppen". Sie verschwinden auch erst, wenn sie nicht mehr im Bild sind (Merchant).
    /// </summary>
    public partial class MerchantSpawner : Node
    {
        [Export] public PackedScene MerchantScene    { get; set; }
        [Export] public float       SpawnInterval    { get; set; } = 75f;  // vorher 150 s
        [Export] public float       MerchantLifetime { get; set; } = 70f;
        [Export] public float       FirstSpawnDelay  { get; set; } = 40f;
        /// <summary>Abstand hinter dem Bildrand (px Welt). Klein genug, dass man ihn beim Weiterlaufen findet.</summary>
        [Export] public float       OffscreenMargin  { get; set; } = 90f;

        [Signal] public delegate void MerchantSpawnedEventHandler(Merchant merchant);

        private readonly RandomNumberGenerator _rng = new();
        private Merchant _current;

        public override void _Ready()
        {
            AddToGroup("merchant_spawner");
            _rng.Randomize();

            var timer = new Timer { WaitTime = FirstSpawnDelay, Autostart = true };
            timer.Timeout += () =>
            {
                SpawnPeriodic();
                timer.Start(SpawnInterval);
            };
            AddChild(timer);
        }

        private void SpawnPeriodic()
        {
            Player anchor = null;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) { anchor = p; break; }
            if (anchor == null) return;

            if (_current != null && IsInstanceValid(_current))
                _current.RequestDespawn();

            var pos = OffscreenPosition(anchor.GlobalPosition, anchor.LastMoveDirection);
            _current = pos.HasValue ? SpawnMerchantAt(pos.Value) : null;
        }

        /// <summary>
        /// HÃ¤ndler in der NÃ¤he, aber auÃerhalb des Bildes â bevorzugt in Laufrichtung, damit man
        /// ihn gleich entdeckt. distance wird nur genutzt, wenn es keine Kamera gibt.
        /// </summary>
        public Merchant SpawnMerchantNear(Vector2 position, float distance)
        {
            var player = FindClosestPlayer(position);
            Vector2? pos = GetViewport().GetCamera2D() != null
                ? OffscreenPosition(position, player?.LastMoveDirection ?? Vector2.Zero)
                : position + Vector2.FromAngle(_rng.RandfRange(0f, Mathf.Tau)) * distance;
            return pos.HasValue ? SpawnMerchantAt(pos.Value) : null;
        }

        private Merchant SpawnMerchantAt(Vector2 position)
        {
            if (MerchantScene == null) return null;
            var merchant = MerchantScene.Instantiate<Merchant>();
            merchant.GlobalPosition = position;
            merchant.Lifetime       = MerchantLifetime;
            GameWorld.AddToWorld(this, merchant);
            EmitSignal(SignalName.MerchantSpawned, merchant);
            return merchant;
        }

        /// <summary>
        /// Punkt knapp hinter dem Bildrand. Die Richtung streut um die Laufrichtung (Â±70Â°),
        /// ohne Laufrichtung zufÃ¤llig. Der Abstand richtet sich nach dem sichtbaren Rechteck
        /// (Zoom der Coop-Kamera), nicht nach einem Kreis â so landet er nah am Rand.
        /// </summary>
        private Vector2? OffscreenPosition(Vector2 fallbackCenter, Vector2 moveDir)
        {
            var     camera = GetViewport().GetCamera2D();
            Vector2 half   = GetViewport().GetVisibleRect().Size * 0.5f / (camera?.Zoom ?? Vector2.One);
            Vector2 center = camera?.GetScreenCenterPosition() ?? fallbackCenter;

            float angle = moveDir == Vector2.Zero
                ? _rng.RandfRange(0f, Mathf.Tau)
                : moveDir.Angle() + _rng.RandfRange(-1.2f, 1.2f);

            // Mit Lager-Grafik reicht der HÃ¤ndler weit Ã¼ber seinen Ursprung hinaus: so weit hinter den
            // Bildrand, dass nichts davon sichtbar auftaucht. Offenes Wasser wird gemieden.
            var map = GameWorld.Instance?.Map;
            for (int attempt = 0; attempt < 24; attempt++)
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
                // Ab dem 9. Versuch zusÃ¤tzlich weiter hinaus, falls die nahe Umgebung Wasser ist
                float extra = attempt < 8 ? 0f : (attempt / 8) * 220f;
                Vector2 pos = center + dir * (Mathf.Min(tx, ty) + margin + extra);
                if (map == null || IsDry(map, pos)) return pos;
            }
            return null;   // nur Wasser ringsum: diesmal kein HÃ¤ndler
        }

        /// <summary>
        /// Kein Wasser (auch kein Eiswasser) unter dem Händler und – mit Lager-Grafik – auch
        /// nicht unter den Ecken und Kanten des Lagers.
        /// </summary>
        private static bool IsDry(MapGenerator map, Vector2 pos)
        {
            static bool Wet(BiomeType b) => b == BiomeType.Water || b == BiomeType.FrozenWater;
            if (Wet(map.GetBiomeAt(pos))) return false;
            if (!MerchantCamp.Available) return true;
            var b = MerchantCamp.Bounds;
            for (int ix = 0; ix <= 2; ix++)
            for (int iy = 0; iy <= 2; iy++)
            {
                var p = pos + b.Position + new Vector2(b.Size.X * ix * 0.5f, b.Size.Y * iy * 0.5f);
                if (Wet(map.GetBiomeAt(p))) return false;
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
    }
}
