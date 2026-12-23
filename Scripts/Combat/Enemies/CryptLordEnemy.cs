using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Kryptalord – der Sensenmann der Heldengräber. Zäh, schwebt langsam heran und führt Sturmangriffe aus:
    ///   1. Ausholen: Sense hoch über den Kopf, am Boden zeigt eine Bahn, wohin er stürmt (fest ab Beginn).
    ///   2. Sturm: rast die Bahn entlang. Wer getroffen wird, verliert 80 % seines Lebens (Rüstung zählt nicht,
    ///      Ausweichen schützt). Hinter ihm bleiben verblassende Nachbilder.
    ///   3. Erholen: kurz träge – das Fenster zum Zurückschlagen.
    /// Unter der Hälfte seines Lebens holt er schneller aus und stürmt öfter.
    /// Animationsstreifen: 0–1 Schweben, 2 Ausholen, 3 Sturm.
    /// </summary>
    public partial class CryptLordEnemy : EnemyBase
    {
        [Export] public float ChargeRange    { get; set; } = 650f;
        [Export] public float ChargeSpeed    { get; set; } = 1050f;
        [Export] public float WindupTime     { get; set; } = 0.95f;
        [Export] public float RecoverTime    { get; set; } = 0.7f;
        [Export] public float ChargeCooldown { get; set; } = 3.4f;
        [Export] public float HitFraction    { get; set; } = 0.8f;
        [Export] public float HitRadius      { get; set; } = 54f;

        private enum Phase { Chase, Windup, Charge, Recover }
        private Phase   _phase = Phase.Chase;
        private float   _timer;
        private float   _cooldown = 2f;
        private Vector2 _dir = Vector2.Right;
        private float   _chargeLeft;
        private float   _anim;
        private float   _ghostTimer;
        private readonly HashSet<Player> _hit = new();

        private static readonly Color Telegraph = new("9B2F9D");   // Tod_4

        public override void _Ready()
        {
            base._Ready();
            if (Sprite?.Texture is { } tex)
                Sprite.Hframes = Mathf.Max(1, tex.GetWidth() / Mathf.Max(1, tex.GetHeight()));
        }

        private bool Enraged => CurrentHp < MaxHp * 0.5f;

        protected override bool UsesPathfinding => _phase != Phase.Charge; // der Sturm bleibt auf seiner Bahn

        protected override Vector2 Steer(Vector2 toGoal) => _phase switch
        {
            Phase.Chase   => base.Steer(toGoal),
            Phase.Charge  => _dir * ChargeSpeed,
            Phase.Recover => base.Steer(toGoal) * 0.25f,
            _             => Vector2.Zero,
        };

        protected override void Behave(float dt)
        {
            _anim += dt;
            switch (_phase)
            {
                case Phase.Chase:
                {
                    SetFrame((int)(_anim * 3f) % 2);
                    _cooldown -= dt;
                    if (_cooldown <= 0f && Target != null && IsInstanceValid(Target))
                    {
                        Vector2 to = Target.GlobalPosition - GlobalPosition;
                        if (to.Length() <= ChargeRange) StartWindup(to);
                    }
                    break;
                }
                case Phase.Windup:
                {
                    SetFrame(2);
                    if (Sprite != null) Sprite.FlipH = _dir.X < 0;
                    _timer -= dt;
                    if (_timer <= 0f)
                    {
                        _phase = Phase.Charge;
                        _hit.Clear();
                        Core.Sfx.PlayAt(this, "dodge_shadow", GlobalPosition, -2f);
                    }
                    break;
                }
                case Phase.Charge:
                {
                    SetFrame(3);
                    if (Sprite != null) Sprite.FlipH = _dir.X < 0;
                    _chargeLeft -= ChargeSpeed * dt;
                    HitPlayers();
                    _ghostTimer -= dt;
                    if (_ghostTimer <= 0f) { _ghostTimer = 0.05f; SpawnGhost(); }
                    if (_chargeLeft <= 0f || GetSlideCollisionCount() > 0 && _chargeLeft < 200f)
                    {
                        _phase = Phase.Recover;
                        _timer = RecoverTime;
                    }
                    break;
                }
                case Phase.Recover:
                {
                    SetFrame(0);
                    _timer -= dt;
                    if (_timer <= 0f)
                    {
                        _phase = Phase.Chase;
                        _cooldown = Enraged ? ChargeCooldown * 0.65f : ChargeCooldown;
                    }
                    break;
                }
            }
        }

        private void StartWindup(Vector2 to)
        {
            _phase = Phase.Windup;
            _timer = Enraged ? WindupTime * 0.75f : WindupTime;
            _dir = to.Normalized();
            _chargeLeft = Mathf.Clamp(to.Length() + 200f, 350f, 800f);
            GameWorld.AddToWorld(this, new Legendary.FoeTelegraph
            {
                Kind = Legendary.FoeTelegraph.Shape.Line, GlobalPosition = GlobalPosition, Direction = _dir,
                Radius = _chargeLeft, Width = HitRadius * 1.6f, Delay = _timer, Color = Telegraph, Source = this,
            });
        }

        private void HitPlayers()
        {
            foreach (Node n in GetTree().GetNodesInGroup("player"))
            {
                if (n is not Player p || p.IsDead || _hit.Contains(p)) continue;
                if (p.GlobalPosition.DistanceTo(GlobalPosition) > HitRadius) continue;
                _hit.Add(p);
                p.TakeDamage(p.MaxHp * HitFraction, this, ignoreReduction: true);
                GameWorld.AddToWorld(this, AbilityEffect.Ring(p.GlobalPosition, 60f, new Color("F90C17"), 0.35f));
            }
        }

        private void SpawnGhost()
        {
            if (Sprite?.Texture == null) return;
            var g = new Sprite2D
            {
                Texture = Sprite.Texture, Hframes = Sprite.Hframes, Frame = Sprite.Frame, FlipH = Sprite.FlipH,
                GlobalPosition = Sprite.GlobalPosition, Scale = Sprite.GlobalScale, TextureFilter = TextureFilterEnum.Nearest,
                Modulate = new Color(0.45f, 0.15f, 0.5f, 0.55f), ZIndex = -1,
            };
            GameWorld.AddToWorld(this, g);
            var tw = g.CreateTween();
            tw.TweenProperty(g, "modulate:a", 0f, 0.35f);
            tw.TweenCallback(Callable.From(g.QueueFree));
        }

        private void SetFrame(int f)
        {
            if (Sprite != null && Sprite.Hframes > f) Sprite.Frame = f;
        }
    }
}
