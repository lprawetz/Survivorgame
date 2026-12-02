using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Lässt in regelmäßigen Abständen einen Händler in der Nähe der Gruppe erscheinen.
    /// Der vorherige Händler verschwindet dann. „Goldene Gelegenheit" ruft
    /// SpawnMerchantNear direkt auf.
    /// </summary>
    public partial class MerchantSpawner : Node
    {
        [Export] public PackedScene MerchantScene    { get; set; }
        [Export] public float       SpawnInterval    { get; set; } = 150f;
        [Export] public float       MerchantLifetime { get; set; } = 90f;
        [Export] public float       MinDistance      { get; set; } = 350f;
        [Export] public float       MaxDistance      { get; set; } = 550f;

        [Signal] public delegate void MerchantSpawnedEventHandler(Merchant merchant);

        private readonly RandomNumberGenerator _rng = new();
        private Merchant _current;

        public override void _Ready()
        {
            AddToGroup("merchant_spawner");
            _rng.Randomize();

            var timer = new Timer { WaitTime = SpawnInterval, Autostart = true };
            timer.Timeout += SpawnPeriodic;
            AddChild(timer);
        }

        private void SpawnPeriodic()
        {
            Player anchor = null;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) { anchor = p; break; }
            if (anchor == null) return;

            if (_current != null && IsInstanceValid(_current))
                _current.Despawn();

            float angle = _rng.RandfRange(0f, Mathf.Tau);
            float dist  = _rng.RandfRange(MinDistance, MaxDistance);
            _current = SpawnMerchantAt(anchor.GlobalPosition + Vector2.FromAngle(angle) * dist);
        }

        public Merchant SpawnMerchantNear(Vector2 position, float distance)
        {
            float angle = _rng.RandfRange(0f, Mathf.Tau);
            return SpawnMerchantAt(position + Vector2.FromAngle(angle) * distance);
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
    }
}
