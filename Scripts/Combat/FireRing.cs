using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// „Feuersturm": Ein Feuerring wächst vom Träger aus bis MaxRadius. Jeder Gegner,
    /// den der Ring erreicht, erhält einmalig Schaden und brennt danach eine Weile.
    /// </summary>
    public partial class FireRing : Node2D
    {
        public float MaxRadius    { get; set; } = 350f;
        public float Duration     { get; set; } = 0.6f;
        public float Damage       { get; set; } = 30f;
        public float BurnDps      { get; set; } = 6f;
        public float BurnDuration { get; set; } = 3f;
        public Player Source      { get; set; }
        public string Label       { get; set; }

        private float _age;
        private readonly HashSet<ulong> _hit = new();

        public override void _Ready() => ZIndex = 5;

        public override void _PhysicsProcess(double delta)
        {
            _age += (float)delta;
            float radius = MaxRadius * Mathf.Clamp(_age / Duration, 0f, 1f);

            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not EnemyBase e || !IsInstanceValid(e) || _hit.Contains(e.GetInstanceId())) continue;
                if (e.GlobalPosition.DistanceTo(GlobalPosition) > radius) continue;
                _hit.Add(e.GetInstanceId());
                e.ApplyBurn(BurnDps, BurnDuration, Source, Label);
                e.TakeHit(Damage, DamageElement.Fire, Source, Label);
            }

            if (_age >= Duration + 0.25f) QueueFree();
            QueueRedraw();
        }

        public override void _Draw()
        {
            float t      = Mathf.Clamp(_age / Duration, 0f, 1f);
            float radius = MaxRadius * t;
            float alpha  = _age > Duration ? 1f - (_age - Duration) / 0.25f : 1f;
            DrawArc(Vector2.Zero, radius, 0f, Mathf.Tau, 72, new Color(1f, 0.41f, 0.13f, alpha), 10f);
            DrawArc(Vector2.Zero, radius - 6f, 0f, Mathf.Tau, 72, new Color(1f, 0.85f, 0.3f, alpha * 0.7f), 4f);
        }
    }
}
