using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    // ═══ Morvaine – Tod, magisch: Seelen, Diener, Flüche und Hinrichtungen ═══

    /// <summary>Basis für Morvaine-Fähigkeiten: Zugriff auf die Seelen-Verstärkung.</summary>
    public abstract class MorvaineAbility : Ability
    {
        protected SoulsTrait Souls      => Manager?.Trait as SoulsTrait;
        protected float      SoulFactor => Souls?.SoulFactor ?? 1f;
    }

    /// <summary>Startattacke: zielsuchender Seelenfunke, Kills geben Seelen.</summary>
    public class Seelenfunke : MorvaineAbility
    {
        public override string Id          => "mor_seelenfunke";
        public override bool       FiresProjectiles => true;
        public override string Name        => "Seelenfunke";
        public override string Description => "Ein zielsuchender Funke jagt Gegner. Tötet er einen, erhält Morvaine eine zusätzliche Seele.";
        public override bool   IsStarter   => true;
        public override (string Name, string Description) MasteryA => ("Seelenlanze", "Funken durchschlagen 3 Gegner, 50 % mehr Schaden.");
        public override (string Name, string Description) MasteryB => ("Irrlichter", "+3 Funken, die ihr Ziel unerbittlich verfolgen, je 60 % Schaden.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 11f, 3f), Cooldown = Lv(l, 1.0f, -0.05f), Count = 1 + l / 4 };
            if (m == 1) { s.Pierce = 3; s.Damage *= 1.5f; }
            if (m == 2) { s.Count += 3; s.Damage *= 0.6f; }
            return s;
        }

        protected override bool Trigger()
        {
            var first = Targeting.Nearest(Pos, 520f);
            if (first == null) return false;
            var s = S;
            int n = N(s.Count);
            var used = new HashSet<EnemyBase>();
            for (int i = 0; i < n; i++)
            {
                var t = i == 0 ? first : (Targeting.Nearest(Pos, 520f, first) ?? first);
                if (i > 0 && used.Contains(t)) t = Targeting.Random(Pos, 520f) ?? first;
                used.Add(t);
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = (t.GlobalPosition - Pos).Normalized().Rotated((i - (n - 1) / 2f) * 0.5f),
                    Speed = 380f, Range = 900f, Radius = 7f, Color = Col, Shape = ProjectileShape.Orb, Pierce = (int)s.Pierce,
                    HomingTarget = t, HomingTurn = Mastery == 2 ? 12f : 5f,
                    OnHit = (p, e) =>
                    {
                        Hit(e, s.Damage);
                        if (e.IsDead) Souls?.AddSouls(1f);
                        if (!Targeting.Valid(p.HomingTarget)) p.HomingTarget = Targeting.Nearest(p.GlobalPosition, 300f, e);
                    },
                });
            }
            return true;
        }
    }

    /// <summary>Passiv: Gefallene Gegner erheben sich als Skelette.</summary>
    public class Seelenernte : MorvaineAbility
    {
        public override string Id             => "mor_seelenernte";
        public override string Name           => "Seelenernte";
        public override string Description    => "Passiv: Getötete Gegner erheben sich mit einer Chance als Skelett-Diener. Diener ziehen nahe Gegner auf sich und werden durch Seelen stärker.";
        public override string ExtraLabel     => "Chance";
        public override bool   ExtraIsPercent => true;
        public override (string Name, string Description) MasteryA => ("Knochenheer", "+4 Diener gleichzeitig.");
        public override (string Name, string Description) MasteryB => ("Todesritter", "Weniger, aber große Diener mit 120 % mehr Schaden.");

        private readonly List<SkillMinion> _minions = new();

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 8f, 2.5f), Count = 2 + l / 2, Duration = Lv(l, 10f, 1f), Extra = Lv(l, 0.10f, 0.03f) };
            if (m == 1) s.Count += 4;
            if (m == 2) { s.Damage *= 2.2f; s.Extra *= 0.6f; }
            return s;
        }

        protected override bool Trigger() => false;

        public override void Detach()
        {
            foreach (var m in _minions) if (GodotObject.IsInstanceValid(m)) m.QueueFree();
            _minions.Clear();
        }

        public override void OnEnemyKilled(EnemyBase enemy)
        {
            if (!Alive || enemy.GlobalPosition.DistanceTo(Pos) > 600f) return;
            var s = S;
            if (GD.Randf() >= s.Extra) return;
            _minions.RemoveAll(m => !GodotObject.IsInstanceValid(m));
            if (_minions.Count >= N(s.Count)) return;

            var minion = new SkillMinion
            {
                Owner = Owner, GlobalPosition = enemy.GlobalPosition, Lifetime = Dur(s.Duration),
                Size = Mastery == 2 ? 1.4f : 1f, Look = MinionLook.Skeleton,
                LureRadius = Mastery == 2 ? 160f : 110f,   // Diener ziehen nahe Gegner auf sich
                OnStrike = (mi, e) => Hit(e, s.Damage * SoulFactor),
            };
            _minions.Add(minion);
            // Eine Seele fährt in die Knochen des Gefallenen – erst dann erhebt sich der Diener
            var rise = BendingForm.Create(BendingShape.SoulIntoBones, enemy.GlobalPosition, duration: 0.5f);
            rise.OnEnd = _ =>
            {
                if (Alive && GodotObject.IsInstanceValid(minion) && !minion.IsInsideTree()) Spawn(minion);
                else if (GodotObject.IsInstanceValid(minion) && !minion.IsInsideTree()) minion.Free();
            };
            Spawn(rise);
        }
    }

    /// <summary>Aura, die Gegner verlangsamt, schwächt und verletzt.</summary>
    public class Grabeskaelte : MorvaineAbility
    {
        public override string Id          => "mor_grabeskaelte";
        public override string Name        => "Grabeskälte";
        public override string Description => "Ein Kreis klagender Seelen umgibt Morvaine: Gegner darin werden verlangsamt, richten weniger Schaden an und erleiden Schaden (stärker mit Seelen).";
        public override (string Name, string Description) MasteryA => ("Ewiger Winter", "Aura 50 % größer.");
        public override (string Name, string Description) MasteryB => ("Totenfrost", "Dreifacher Schaden, stärkere Verlangsamung.");

        private SkillZone _aura;

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 3f, 1f), Cooldown = 0.5f, Radius = Lv(l, 140f, 8f) };
            if (m == 1) s.Radius *= 1.5f;
            if (m == 2) s.Damage *= 3f;
            return s;
        }

        private float Slow(int l)   => Lv(l, 0.25f, 0.02f) * (Mastery == 2 ? 1.3f : 1f);
        private float Weaken(int l) => Lv(l, 0.2f, 0.02f);

        public override void Rebuild()
        {
            if (_aura == null || !GodotObject.IsInstanceValid(_aura))
            {
                _aura = new SkillZone { Owner = Owner, Follow = Owner, Duration = -1f, Color = Col, Subtle = true };
                Spawn(_aura);
            }
            _aura.Radius = Area(S.Radius);
            // Die Kälte ist Totenkälte: ein Kreis klagender Seelen umkreist Morvaine
            if (_circle == null || !GodotObject.IsInstanceValid(_circle))
            {
                _circle = new BendingForm { Shape = BendingShape.SoulCircle, GlobalPosition = Pos, Follow = Owner, Duration = -1f };
                Spawn(_circle);
            }
            _circle.Radius = _aura.Radius;
        }

        private BendingForm _circle;

        public override void Detach()
        {
            if (_aura != null && GodotObject.IsInstanceValid(_aura)) _aura.Close();
            _aura = null;
            if (_circle != null && GodotObject.IsInstanceValid(_circle)) _circle.Close();
            _circle = null;
        }

        protected override bool Trigger()
        {
            if (_aura == null || !GodotObject.IsInstanceValid(_aura)) Rebuild();
            var s = S;
            _aura.Radius = Area(s.Radius);
            if (_circle != null && GodotObject.IsInstanceValid(_circle)) _circle.Radius = _aura.Radius;
            _aura.GlobalPosition = Pos;
            foreach (var e in Targeting.EnemiesInRadius(Pos, _aura.Radius))
            {
                e.ApplySlow(1f - Mathf.Min(0.7f, Slow(Level)), 0.6f);
                e.ApplyWeaken(1f - Mathf.Min(0.6f, Weaken(Level)), 0.6f);
                Hit(e, s.Damage * SoulFactor);
            }
            return true;
        }
    }

    /// <summary>Knochenspeere schießen in einer Linie aus dem Boden.</summary>
    public class Knochenspeer : MorvaineAbility
    {
        public override string Id          => "mor_knochenspeer";
        public override bool       FiresProjectiles => true;
        public override string Name        => "Knochenspeer";
        public override string Description => "Knochenspeere brechen in Richtung des nächsten Gegners aus dem Boden und treffen alles auf der Linie. Mehrere Speere folgen kurz nacheinander in dieselbe Richtung.";
        public override (string Name, string Description) MasteryA => ("Knochenstern", "Speere brechen in 6 Richtungen hervor.");
        public override (string Name, string Description) MasteryB => ("Pfähler", "80 % längere Linie, 60 % mehr Schaden.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 20f, 5f), Cooldown = Lv(l, 2.2f, -0.08f), Count = 1 + l / 4, Radius = Lv(l, 300f, 15f) };
            if (m == 2) { s.Radius *= 1.8f; s.Damage *= 1.6f; }
            return s;
        }

        /// <summary>Abstand zwischen zwei Speeren einer Salve (Sekunden).</summary>
        private const float VolleyGap = 0.14f;

        // Noch ausstehende Speere der laufenden Salve (gleiche Richtung, nacheinander)
        private int     _pending;
        private float   _pendingTimer;
        private Vector2 _volleyDir;

        public override void Update(float dt)
        {
            if (_pending > 0 && Alive)
            {
                _pendingTimer -= dt;
                if (_pendingTimer <= 0f)
                {
                    _pending--;
                    _pendingTimer = VolleyGap;
                    SpawnSpear(_volleyDir);
                }
            }
            base.Update(dt);
        }

        protected override bool Trigger()
        {
            var t = Targeting.Nearest(Pos, 450f);
            if (t == null) return false;
            var s = S;
            Vector2 dir = (t.GlobalPosition - Pos).Normalized();
            if (Mastery == 1)
            {
                // Knochenstern: alle Richtungen gleichzeitig
                int n6 = 6 + Owner.Stats.ExtraProjectiles;
                for (int i = 0; i < n6; i++) SpawnSpear(dir.Rotated(Mathf.Tau * i / n6));
                return true;
            }
            // Mehrere Speere brechen kurz nacheinander in dieselbe Richtung hervor
            SpawnSpear(dir);
            _volleyDir    = dir;
            _pending      = N(s.Count) - 1;
            _pendingTimer = VolleyGap;
            return true;
        }

        private void SpawnSpear(Vector2 d)
        {
            var s = S;
            var line = new SkillZone
            {
                Owner = Owner, GlobalPosition = Pos, Shape = ZoneShape.Line, Direction = d, Radius = Area(s.Radius), Width = 30f,
                Duration = 0.35f, Color = new Color(0.92f, 0.9f, 0.82f), AboveEntities = true,
            };
            line.OnTick = (z, list) => HitAll(list, s.Damage);
            Spawn(line);
        }
    }

    /// <summary>Glockenschlag: schwache Gegner werden hingerichtet.</summary>
    public class Totenglocke : MorvaineAbility
    {
        public override string Id             => "mor_totenglocke";
        public override string Name           => "Totenglocke";
        public override string Description    => "Ein Glockenschlag richtet geschwächte Gegner (keine Bosse) unterhalb einer Lebensschwelle hin. Alle anderen erleiden Schaden.";
        public override string ExtraLabel     => "Hinrichtungsschwelle";
        public override bool   ExtraIsPercent => true;
        public override (string Name, string Description) MasteryA => ("Letzte Stunde", "+8 % Hinrichtungsschwelle.");
        public override (string Name, string Description) MasteryB => ("Seelenzoll", "Jede Hinrichtung gibt eine Seele und heilt 1 % der max. LP.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 5f, 2f), Cooldown = Lv(l, 6f, -0.25f), Radius = Lv(l, 220f, 12f), Extra = Lv(l, 0.08f, 0.015f) };
            if (m == 1) s.Extra += 0.08f;
            return s;
        }

        protected override bool Trigger()
        {
            var s = S;
            float r = Area(s.Radius);
            var list = Targeting.EnemiesInRadius(Pos, r);
            if (list.Count == 0) return false;
            Spawn(new BendingForm { Shape = BendingShape.SoulBell, GlobalPosition = Pos, Follow = Owner, Duration = 0.6f }); // Glocke aus Seelenlicht
            Spawn(new SkillZone { Owner = Owner, GlobalPosition = Pos, Shape = ZoneShape.Ring, Radius = r, GrowTime = 0.3f, Duration = 0.4f, Color = Col, AboveEntities = true });
            foreach (var e in list)
            {
                if (!e.IsBoss && e.HpRatio <= s.Extra)
                {
                    e.Execute(Owner, Name);
                    if (Mastery == 2)
                    {
                        Souls?.AddSouls(1f);
                        Owner.Heal(Owner.MaxHp * 0.01f);
                    }
                }
                else Hit(e, s.Damage);
            }
            return true;
        }
    }

    /// <summary>Opfert Leben für eine Blutnova; heilt durch Lebensraub.</summary>
    public class Blutpakt : MorvaineAbility
    {
        public override string Id             => "mor_blutpakt";
        public override string Name           => "Blutpakt";
        public override string Description    => "Morvaine opfert etwas Leben für eine Blutnova, die mit fehlendem Leben stärker wird. Fähigkeitsschaden heilt durch Lebensraub.";
        public override string ExtraLabel     => "Lebensraub";
        public override bool   ExtraIsPercent => true;
        public override (string Name, string Description) MasteryA => ("Blutdurst", "Doppelter Lebensraub.");
        public override (string Name, string Description) MasteryB => ("Hohepriester", "Doppeltes Opfer, doppelter Novaschaden.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 25f, 8f), Cooldown = Lv(l, 4f, -0.15f), Radius = Lv(l, 150f, 8f), Extra = Lv(l, 0.03f, 0.005f) };
            if (m == 1) s.Extra *= 2f;
            if (m == 2) s.Damage *= 2f;
            return s;
        }

        protected override bool Trigger()
        {
            var s = S;
            float r = Area(s.Radius);
            if (Targeting.EnemiesInRadius(Pos, r).Count == 0) return false;
            float missing = 1f - Owner.CurrentHp / Mathf.Max(1f, Owner.MaxHp);
            Owner.SacrificeHp(Owner.CurrentHp * (Mastery == 2 ? 0.08f : 0.04f), 0.2f);
            Explosion(Pos, r, s.Damage * (1f + missing), 120f, new Color(0.75f, 0.08f, 0.15f));
            return true;
        }

        public override void OnDamageDealt(float amount)
        {
            if (Alive) Owner.Heal(amount * S.Extra);
        }
    }

    /// <summary>Namenlose Grabsteine ziehen Gegner an und explodieren.</summary>
    public class NamenloseSteine : MorvaineAbility
    {
        public override string Id          => "mor_steine";
        public override string Name        => "Namenlose Steine";
        public override string Description => "Grabsteine erheben sich bei Gegnern, ziehen sie heran und explodieren dann (stärker mit Seelen).";
        public override (string Name, string Description) MasteryA => ("Friedhof", "+2 Grabsteine.");
        public override (string Name, string Description) MasteryB => ("Verfluchte Erde", "50 % größere Explosion, die Gegner verdammt.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 30f, 8f), Cooldown = Lv(l, 6f, -0.2f), Count = 1 + l / 4, Radius = Lv(l, 160f, 8f), Duration = Lv(l, 3f, 0.25f) };
            if (m == 1) s.Count += 2;
            return s;
        }

        protected override bool Trigger()
        {
            if (Targeting.Nearest(Pos, 550f) == null) return false;
            var s = S;
            int n = N(s.Count);
            float boomR = Area(90f) * (Mastery == 2 ? 1.5f : 1f);
            for (int i = 0; i < n; i++)
            {
                var t = Targeting.Random(Pos, 550f);
                if (t == null) break;
                var stone = new SkillZone
                {
                    Owner = Owner, GlobalPosition = t.GlobalPosition, Radius = Area(s.Radius), Duration = Dur(s.Duration),
                    TickInterval = 0.1f, Color = Col, Subtle = true,
                };
                stone.OnTick = (z, list) =>
                {
                    foreach (var e in list)
                    {
                        Vector2 to = z.GlobalPosition - e.GlobalPosition;
                        if (to.Length() > 12f) e.ApplyKnockback(to.Normalized() * 35f);
                    }
                };
                stone.OnEnd = z =>
                {
                    if (!Alive) return;
                    Vector2 at = z.GlobalPosition;
                    if (Mastery == 2)
                        foreach (var e in Targeting.EnemiesInRadius(at, boomR)) e.ApplyDoom(6f);
                    Explosion(at, boomR, s.Damage * SoulFactor, 200f);
                };
                Spawn(stone);
            }
            return true;
        }
    }
}
