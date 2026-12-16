using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Combat.Enemies;

namespace SurvivorGame.Legendary
{
    /// <summary>
    /// Kampfverhalten eines Legendären Gegners (hängt als Kind am Gegner, siehe LegendaryManager.SpawnFoe):
    ///   • Spezialangriff je Gegner, alle paar Sekunden, sobald ein Spieler in der Nähe ist.
    ///     Jeder Angriff wird vorher am Boden angezeigt (FoeTelegraph) – wer rechtzeitig ausweicht, bleibt heil.
    ///   • Zweite Phase ab 50 % Leben: schneller, häufigere und größere Angriffe, ruft einmalig Wachen.
    /// Schaden richtet sich nach dem Berührungsschaden des Gegners (schon mit Hort-Aufschlag).
    /// </summary>
    public partial class LegendaryFoeBrain : Node
    {
        public Foe Data;

        private EnemyBase _foe;
        private float _cooldown = 3.5f;
        private bool  _phase2;
        private readonly RandomNumberGenerator _rng = new();

        private const float EngageRange = 560f;
        private static readonly Color Danger = new("F90C17"); // Gefahr_4

        private float Interval => _phase2 ? 4.6f : 7f;
        private float Dmg(float mul) => (_foe?.ContactDamage ?? 10f) * mul;

        public override void _Ready()
        {
            _foe = GetParent() as EnemyBase;
            _rng.Randomize();
        }

        public override void _Process(double delta)
        {
            if (_foe == null || !IsInstanceValid(_foe) || _foe.IsDead || Data == null) return;
            float dt = (float)delta;

            if (!_phase2 && _foe.HpRatio <= 0.5f) EnterPhase2();

            _cooldown -= dt;
            if (_cooldown > 0f) return;
            var target = NearestPlayer(EngageRange);
            if (target == null) { _cooldown = 0.5f; return; }
            _cooldown = Interval;
            Special(target);
        }

        private void EnterPhase2()
        {
            _phase2 = true;
            _foe.MovementSpeed *= 1.15f;
            _cooldown = Mathf.Min(_cooldown, 1.2f);
            UI.DiscoveryBanner.Show("Zorn entfesselt", Data.FullName, Danger);
            ElementFxBurst(_foe.GlobalPosition);
            Summon(3);
        }

        // ─── Spezialangriffe ─────────────────────────────────────────────

        private void Special(Player t)
        {
            Vector2 f = _foe.GlobalPosition, at = t.GlobalPosition;
            Vector2 dir = (at - f).Normalized();
            if (dir == Vector2.Zero) dir = Vector2.Right;
            Color c = Data.Tint.Clamp(new Color(0, 0, 0, 0), new Color(1, 1, 1, 1));

            switch (Data.Id)
            {
                case "glutmaul":        // Lavaregen: Einschläge um das Ziel
                {
                    int n = _phase2 ? 5 : 3;
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 p = i == 0 ? at : at + Vector2.FromAngle(_rng.Randf() * Mathf.Tau) * _rng.RandfRange(60f, 150f);
                        Circle(p, 70f, 1.0f + i * 0.12f, new Color("EA7105"), list => Hurt(list, 1.4f));
                    }
                    break;
                }
                case "russhaeuptling":  // Aschepfähle brechen im Kreis um das Ziel hervor
                {
                    int n = _phase2 ? 9 : 6;
                    for (int i = 0; i < n; i++)
                        Circle(at + Vector2.FromAngle(Mathf.Tau * i / n) * 130f, 50f, 1.0f, new Color("9D8B7D"), list => Hurt(list, 1.2f));
                    Circle(at, 50f, 1.4f, new Color("9D8B7D"), list => Hurt(list, 1.2f)); // und kurz danach in der Mitte
                    break;
                }
                case "steinvater":      // Erdbeben um sich herum, stößt weg
                    Circle(f, _phase2 ? 230f : 190f, 1.2f, new Color("CFAB77"), list =>
                    {
                        Hurt(list, 1.8f);
                        foreach (var p in list) Push(p, f, 110f);
                    }, follow: true);
                    break;
                case "frostpanzer":     // Eislanzen in drei Linien, verlangsamen
                    for (int i = -1; i <= 1; i++)
                        Line(f, dir.Rotated(i * 0.35f), 520f, 40f, 1.0f, new Color("86CAF4"), list =>
                        {
                            Hurt(list, 1.2f);
                            foreach (var p in list) p.ApplySlow(0.5f, 2f);
                        });
                    break;
                case "gezeitenmutter":  // Brandungswelle im Kegel, schiebt zurück
                    Cone(f, dir, _phase2 ? 380f : 320f, Mathf.DegToRad(40f), 1.0f, new Color("45A2EC"), list =>
                    {
                        Hurt(list, 1.2f);
                        foreach (var p in list) Push(p, f, 140f);
                    });
                    break;
                case "moorhexe":        // Irrlichtsalve rundum und heilt die Ihren
                    Circle(f, 60f, 0.6f, new Color("9DB033"), _ =>
                    {
                        Volley(f, Vector2.Right, _phase2 ? 14 : 10, Mathf.Tau, 1.0f, 230f);
                        EnemyBase.ForEachInRange(f, 280f, null, e => e.Heal(e.MaxHp * (e == _foe ? 0.04f : 0.2f)));
                    }, follow: true);
                    break;
                case "sandspeier":      // Stachelfächer, in Phase 2 doppelt
                    Cone(f, dir, 360f, Mathf.DegToRad(32f), 0.6f, new Color("CFAB77"), _ =>
                    {
                        Volley(f, dir, 9, Mathf.DegToRad(64f), 1.0f, 360f);
                        if (_phase2) GetTree().CreateTimer(0.35f, false).Timeout += () =>
                        {
                            if (IsInstanceValid(_foe) && !_foe.IsDead) Volley(_foe.GlobalPosition, dir, 8, Mathf.DegToRad(56f), 1.0f, 360f);
                        };
                    });
                    break;
                case "sturmkobold":     // springt hinter das Ziel und entlädt einen Blitz
                {
                    Vector2 land = at + dir * 70f;
                    Circle(land, 95f, 0.9f, new Color("D6EDEE"), list =>
                    {
                        if (IsInstanceValid(_foe) && !_foe.IsDead) _foe.GlobalPosition = land;
                        Hurt(list, 1.3f);
                    });
                    break;
                }
                case "knochenfuerst":   // Knochenspeere in vier Linien und Knochenknechte
                    for (int i = 0; i < 4; i++)
                        Line(f, dir.Rotated(Mathf.Tau * i / 4f), 420f, 34f, 1.0f, new Color("C9BCA7"), list => Hurt(list, 1.3f));
                    Summon(_phase2 ? 4 : 2);
                    break;
                case "frostrufer":      // Frostnova um sich, verlangsamt stark
                    Circle(f, _phase2 ? 260f : 220f, 1.2f, new Color("B5D4DB"), list =>
                    {
                        Hurt(list, 1.4f);
                        foreach (var p in list) p.ApplySlow(0.45f, 3f);
                        if (_phase2) Summon(2);
                    }, follow: true);
                    break;
                default:                // unbekannt: Stampfer
                    Circle(f, 180f, 1.1f, c, list => Hurt(list, 1.5f), follow: true);
                    break;
            }
        }

        // ─── Bausteine ───────────────────────────────────────────────────

        private void Circle(Vector2 at, float r, float delay, Color c, Action<List<Player>> onFire, bool follow = false) =>
            AddTelegraph(new FoeTelegraph { Kind = FoeTelegraph.Shape.Circle, GlobalPosition = at, Radius = r, Delay = delay, Color = c, OnFire = onFire, Follow = follow ? _foe : null });

        private void Line(Vector2 from, Vector2 dir, float length, float width, float delay, Color c, Action<List<Player>> onFire) =>
            AddTelegraph(new FoeTelegraph { Kind = FoeTelegraph.Shape.Line, GlobalPosition = from, Direction = dir, Radius = length, Width = width, Delay = delay, Color = c, OnFire = onFire });

        private void Cone(Vector2 from, Vector2 dir, float r, float half, float delay, Color c, Action<List<Player>> onFire) =>
            AddTelegraph(new FoeTelegraph { Kind = FoeTelegraph.Shape.Cone, GlobalPosition = from, Direction = dir, Radius = r, HalfAngle = half, Delay = delay, Color = c, OnFire = onFire });

        private void AddTelegraph(FoeTelegraph t) { t.Source = _foe; GameWorld.AddToWorld(_foe, t); }

        private void Hurt(List<Player> players, float mul)
        {
            foreach (var p in players)
                if (IsInstanceValid(p) && !p.IsDead) p.TakeDamage(Dmg(mul), IsInstanceValid(_foe) ? _foe : null);
        }

        private static void Push(Player p, Vector2 from, float distance)
        {
            Vector2 d = p.GlobalPosition - from;
            if (d == Vector2.Zero) d = Vector2.Right;
            p.StartDash(d.Normalized(), distance, 0.15f);
        }

        private void Volley(Vector2 from, Vector2 dir, int count, float spread, float mul, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                float a = count > 1 ? (spread >= Mathf.Tau - 0.01f ? Mathf.Tau * i / count : (i - (count - 1) / 2f) * spread / (count - 1)) : 0f;
                Vector2 d = dir.Rotated(a);
                GameWorld.AddToWorld(_foe, new EnemyProjectile
                {
                    Velocity = d * speed, Damage = Dmg(mul * 0.6f), Source = _foe, GlobalPosition = from + d * 24f,
                });
            }
        }

        private void Summon(int n)
        {
            var spawner = GameWorld.Instance?.Spawner;
            if (spawner == null || !IsInstanceValid(_foe)) return;
            for (int i = 0; i < n; i++)
            {
                Vector2 at = _foe.GlobalPosition + Vector2.FromAngle(Mathf.Tau * i / n + _rng.Randf()) * 90f;
                spawner.SpawnBiomeEnemy(at, e => e.Summoned = true);
            }
        }

        private void ElementFxBurst(Vector2 at)
        {
            Abilities.ElementFx.Dissolve(_foe, at, DamageElement.Fire, 20f, 20, 120f);
            GameWorld.AddToWorld(_foe, AbilityEffect.Ring(at, 160f, Danger, 0.5f));
        }

        private Player NearestPlayer(float range)
        {
            Player best = null; float bestD = range * range;
            foreach (Node n in GetTree().GetNodesInGroup("player"))
            {
                if (n is not Player p || p.IsDead) continue;
                float d = p.GlobalPosition.DistanceSquaredTo(_foe.GlobalPosition);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }
    }

    /// <summary>
    /// Vorwarnung eines Gegnerangriffs am Boden: die Fläche füllt sich, bis der Angriff auslöst.
    /// Beim Auslösen bekommt OnFire die Spieler darin, dann blitzt die Fläche kurz auf und verschwindet.
    /// </summary>
    public partial class FoeTelegraph : Node2D
    {
        public enum Shape { Circle, Line, Cone }

        public Shape   Kind;
        public float   Radius = 100f, Width = 40f, HalfAngle = 0.6f, Delay = 1f;
        public Vector2 Direction = Vector2.Right;
        public Color   Color = Colors.Red;
        public Node2D  Follow;
        public EnemyBase Source;
        public Action<List<Player>> OnFire;

        private float _age;
        private bool  _fired;
        private const float Flash = 0.18f;

        public override void _Ready() => ZIndex = -3;

        public override void _Process(double delta)
        {
            _age += (float)delta;
            if (Follow != null && IsInstanceValid(Follow)) GlobalPosition = Follow.GlobalPosition;
            // Stirbt der Gegner vorher, verpufft der Angriff
            if (!_fired && Source != null && (!IsInstanceValid(Source) || Source.IsDead)) { QueueFree(); return; }
            if (!_fired && _age >= Delay)
            {
                _fired = true;
                OnFire?.Invoke(PlayersInside());
            }
            if (_age >= Delay + Flash) { QueueFree(); return; }
            QueueRedraw();
        }

        private List<Player> PlayersInside()
        {
            var list = new List<Player>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && !p.IsDead && Contains(p.GlobalPosition)) list.Add(p);
            return list;
        }

        private bool Contains(Vector2 world)
        {
            Vector2 d = world - GlobalPosition;
            switch (Kind)
            {
                case Shape.Circle: return d.Length() <= Radius + 8f;
                case Shape.Line:
                {
                    Vector2 dir = Direction.Normalized();
                    float along = d.Dot(dir);
                    return along >= 0f && along <= Radius && Mathf.Abs(d.Dot(dir.Orthogonal())) <= Width / 2f + 8f;
                }
                default:
                    return d.Length() <= Radius + 8f && Mathf.Abs(Direction.AngleTo(d)) <= HalfAngle;
            }
        }

        public override void _Draw()
        {
            float fill = Mathf.Clamp(_age / Delay, 0f, 1f);
            bool flash = _fired;
            float fa = flash ? 1f - (_age - Delay) / Flash : 1f;
            Color edge = new(Color, 0.85f * fa);
            Color body = new(Color, (flash ? 0.55f : 0.12f) * fa);
            Color grow = new(Color, 0.28f * fa);

            switch (Kind)
            {
                case Shape.Circle:
                    DrawCircle(Vector2.Zero, Radius, body);
                    if (!flash) DrawCircle(Vector2.Zero, Radius * fill, grow);
                    DrawArc(Vector2.Zero, Radius, 0f, Mathf.Tau, 48, edge, 2f);
                    break;
                case Shape.Line:
                {
                    float rot = Direction.Angle();
                    DrawSetTransform(Vector2.Zero, rot, Vector2.One);
                    var r = new Rect2(0, -Width / 2f, Radius, Width);
                    DrawRect(r, body);
                    if (!flash) DrawRect(new Rect2(0, -Width / 2f, Radius * fill, Width), grow);
                    DrawRect(r, edge, false, 2f);
                    DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                    break;
                }
                case Shape.Cone:
                {
                    float a0 = Direction.Angle() - HalfAngle, a1 = Direction.Angle() + HalfAngle;
                    DrawColoredPolygon(Sector(Radius, a0, a1), body);
                    if (!flash) DrawColoredPolygon(Sector(Radius * fill, a0, a1), grow);
                    DrawPolyline(Outline(Radius, a0, a1), edge, 2f);
                    break;
                }
            }
        }

        private static Vector2[] Sector(float r, float a0, float a1)
        {
            const int steps = 16;
            var pts = new Vector2[steps + 2];
            pts[0] = Vector2.Zero;
            for (int i = 0; i <= steps; i++) pts[i + 1] = Vector2.FromAngle(Mathf.Lerp(a0, a1, i / (float)steps)) * Mathf.Max(1f, r);
            return pts;
        }

        private static Vector2[] Outline(float r, float a0, float a1)
        {
            var s = Sector(r, a0, a1);
            var pts = new Vector2[s.Length + 1];
            s.CopyTo(pts, 0);
            pts[^1] = Vector2.Zero;
            return pts;
        }
    }
}
