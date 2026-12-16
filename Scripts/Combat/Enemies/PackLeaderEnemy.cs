using Godot;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Rudelführer: großer, zäher Nahkämpfer. Normale Gegner in seiner Nähe schließen sich ihm an,
    /// folgen ihm beim Umherstreifen und greifen an, sobald er angreift. Solange er lebt, sind sie
    /// etwas schneller und entschlossener. Stirbt er, packt das Rudel die Panik: Alle Gefolgsleute
    /// fliehen einige Sekunden lang (ohne Kontaktschaden) – ihn zuerst zu erlegen zerschlägt den Trupp.
    /// </summary>
    public partial class PackLeaderEnemy : EnemyBase
    {
        [Export] public float PackRadius   { get; set; } = 260f;
        [Export] public int   MaxFollowers { get; set; } = 8;
        [Export] public float FleeDuration { get; set; } = 4f;
        [Export] public float FleeRadius   { get; set; } = 520f;
        [Export] public float PackSpeed    { get; set; } = 1.1f;
        [Export] public float PackDamage   { get; set; } = 1.15f;

        private float _scan = 0.5f;
        private float _howl;

        // Rostrot wie Fell und Kriegsbemalung
        private static readonly Color HowlColor = new(0.85f, 0.3f, 0.18f);

        protected override void Behave(float dt)
        {
            if (_howl > 0f) { _howl = Mathf.Max(0f, _howl - dt * 1.5f); QueueRedraw(); }
            _scan -= dt;
            if (_scan > 0f) return;
            _scan = 0.5f;

            int count = 0;
            ForEachInRange(GlobalPosition, PackRadius * 1.5f, this, e => { if (e.Leader == this) count++; });

            var target = Target;
            bool howled = false;
            ForEachInRange(GlobalPosition, PackRadius, this, e =>
            {
                if (e.IsSupport || e.IsBoss || e.Stationary || e.Hunting || e.IsFleeing) return;
                if (e.Leader != this)
                {
                    if (e.Leader != null || count >= MaxFollowers) return;
                    e.JoinPack(this);
                    count++;
                }
                e.ApplyRally(PackSpeed, PackDamage, 0.8f);
                // Der Anführer greift an → das Rudel stürzt sich mit auf dasselbe Ziel
                if (target != null && !e.IsEngaged) { e.PullAggro(target, alertPack: false); howled = true; }
            });
            if (howled) _howl = 1f;
        }

        protected override void Die()
        {
            if (IsDead) return;
            Vector2 pos = GlobalPosition;
            ForEachInRange(pos, FleeRadius, this, e => { if (e.Leader == this) e.Flee(pos, FleeDuration); });
            base.Die();
        }

        public override void _Draw()
        {
            base._Draw();
            if (_howl <= 0f) return;
            // Ruf an das Rudel: zwei Bögen, die nach außen laufen
            for (int i = 0; i < 2; i++)
            {
                float k = Mathf.Clamp(1f - _howl + i * 0.25f, 0f, 1f);
                float r = Mathf.Lerp(20f, PackRadius * 0.6f, k);
                DrawSetTransform(new Vector2(0, 20), 0f, new Vector2(1f, 0.55f) / Scale);
                DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 40, new Color(HowlColor, 0.5f * _howl), 2f);
            }
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
