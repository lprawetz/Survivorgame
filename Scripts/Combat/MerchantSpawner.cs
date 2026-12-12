using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Lässt in regelmäßigen Abständen einen Händler in der Nähe der Gruppe erscheinen.
    /// Der vorherige Händler zieht dann weiter. „Goldene Gelegenheit" ruft
    /// SpawnMerchantNear direkt auf.
    ///
    /// Händler erscheinen knapp außerhalb des Bildes, damit sie nicht sichtbar ins Spiel
    /// „ploppen". Sie verschwinden auch erst, wenn sie nicht mehr im Bild sind (Merchant).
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

            _current = SpawnMerchantAt(OffscreenPosition(anchor.GlobalPosition, anchor.LastMoveDirection));
        }

        /// <summary>
        /// Händler in der Nähe, aber außerhalb des Bildes – bevorzugt in Laufrichtung, damit man
        /// ihn gleich entdeckt. distance wird nur genutzt, wenn es keine Kamera gibt.
        /// </summary>
        public Merchant SpawnMerchantNear(Vector2 position, float distance)
        {
            var player = FindClosestPlayer(position);
            Vector2 pos = GetViewport().GetCamera2D() != null
                ? OffscreenPosition(position, player?.LastMoveDirection ?? Vector2.Zero)
                : position + Vector2.FromAngle(_rng.RandfRange(0f, Mathf.Tau)) * distance;
            return SpawnMerchantAt(pos);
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
        /// Punkt knapp hinter dem Bildrand. Die Richtung streut um die Laufrichtung (±70°),
        /// ohne Laufrichtung zufällig. Der Abstand richtet sich nach dem sichtbaren Rechteck
        /// (Zoom der Coop-Kamera), nicht nach einem Kreis – so landet er nah am Rand.
        /// </summary>
        private Vector2 OffscreenPosition(Vector2 fallbackCenter, Vector2 moveDir)
        {
            var     camera = GetViewport().GetCamera2D();
            Vector2 half   = GetViewport().GetVisibleRect().Size * 0.5f / (camera?.Zoom ?? Vector2.One);
            Vector2 center = camera?.GetScreenCenterPosition() ?? fallbackCenter;

            float angle = moveDir == Vector2.Zero
                ? _rng.RandfRange(0f, Mathf.Tau)
                : moveDir.Angle() + _rng.RandfRange(-1.2f, 1.2f);
            Vector2 dir = Vector2.FromAngle(angle);

            // Strahl vom Bildmittelpunkt bis zum Bildrand, dann OffscreenMargin weiter
            float tx = Mathf.Abs(dir.X) > 0.001f ? half.X / Mathf.Abs(dir.X) : float.MaxValue;
            float ty = Mathf.Abs(dir.Y) > 0.001f ? half.Y / Mathf.Abs(dir.Y) : float.MaxValue;
            return center + dir * (Mathf.Min(tx, ty) + OffscreenMargin);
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
