using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    // ═══════════════════════════════════════════════════════════════════════
    // Starterattacken mit ausgerüsteter legendärer Waffe (Docs/Legendaere_Waffen.md).
    // Jede Variante behält die Id ihrer Starterattacke: Skilltree-Knoten, Meisterschaften und
    // der Spielstand (Fähigkeiten-Slots) gelten damit unverändert weiter.
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Vaelithra: Feuerball, der eine Glutlache hinterlässt. Direktschaden −15 %.</summary>
    public class Sonnenfunke : Feuerball
    {
        public override string Name        => "Sonnenfunke";
        public override string Description => "Zielsuchender Feuerball. Beim Einschlag bleibt 2 s eine Glutlache, die Brand-Stapel setzt. Direktschaden −15 %.";

        public override AbilityStats GetStats(int l, int m)
        {
            var s = base.GetStats(l, m);
            s.Damage *= 0.85f;
            return s;
        }

        protected override bool Trigger()
        {
            var target = Targeting.Nearest(Pos, 450f);
            if (target == null) return false;
            var s = S;
            int n = N(s.Count);
            Vector2 baseDir = (target.GlobalPosition - Pos).Normalized();
            for (int i = 0; i < n; i++)
            {
                float spread = n > 1 ? Mathf.DegToRad((i - (n - 1) / 2f) * 16f) : 0f;
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = baseDir.Rotated(spread), Speed = 380f,
                    Range = 600f, Radius = Mastery == 1 ? 16f : 9f, Color = Col, Shape = ProjectileShape.Flame,
                    HomingTarget = target, HomingTurn = Mastery == 2 ? 12f : 4f,
                    OnHit = (p, e) =>
                    {
                        Hit(e, s.Damage);
                        Burn(e, Mastery == 1 ? 3 : 1);
                        foreach (var o in Targeting.EnemiesInRadius(e.GlobalPosition, Area(s.Radius)))
                            if (o != e) Hit(o, s.Damage * 0.5f);
                        EmberPool(e.GlobalPosition, s.Radius);
                    },
                });
            }
            return true;
        }

        private void EmberPool(Vector2 at, float radius)
        {
            float r = Area(Mathf.Max(34f, radius * 1.2f));
            float dur = Dur(2f);
            // Wirkung: unsichtbare Fläche; zu sehen ist die brodelnde Glutlache
            Spawn(new SkillZone
            {
                Owner = Owner, GlobalPosition = at, Radius = r, Duration = dur,
                TickInterval = 0.5f, Color = new Color(1f, 1f, 1f, 0f), Subtle = true,
                OnTick = (z, enemies) => { foreach (var e in enemies) Burn(e, 1); },
            });
            Spawn(BendingForm.Create(BendingShape.EmberPool, at, r, dur));
        }
    }

    /// <summary>Grollmund: Fels mit Schockwelle (70 %), Getroffene 0,5 s betäubt. Abklingzeit +40 %.</summary>
    public class Grollschlag : Steinwurf
    {
        public override string Name        => "Grollschlag";
        public override string Description => "Ein Fels schlägt beim nächsten Gegner ein: Schockwelle (70 % Schaden), Getroffene sind 0,5 s betäubt (Bosse nicht). Abklingzeit +40 %.";

        public override AbilityStats GetStats(int l, int m)
        {
            var s = base.GetStats(l, m);
            s.Cooldown *= 1.4f;
            return s;
        }

        protected override bool Trigger()
        {
            var target = Targeting.Nearest(Pos, 380f);
            if (target == null) return false;
            var s = S;
            int n = N(s.Count);
            Vector2 baseDir = (target.GlobalPosition - Pos).Normalized();
            for (int i = 0; i < n; i++)
            {
                float spread = n > 1 ? Mathf.DegToRad((i - (n - 1) / 2f) * 14f) : 0f;
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = baseDir.Rotated(spread), Speed = 300f, Range = 430f,
                    Radius = Mastery == 2 ? 9f : 13f, Color = Col, Shape = ProjectileShape.Rock, Pierce = 0,
                    OnHit = (p, e) =>
                    {
                        Hit(e, s.Damage, 200f, p.GlobalPosition - p.Direction * 10f);
                        Stun(e);
                        float r = Area(Mastery == 1 ? 110f : 80f);
                        Spawn(BendingForm.Create(BendingShape.Shockwave, e.GlobalPosition, r, 0.4f)); // Fels schlägt ein
                        foreach (var o in Targeting.EnemiesInRadius(e.GlobalPosition, r))
                            if (o != e) { Hit(o, s.Damage * 0.7f, 160f, e.GlobalPosition); Stun(o); }
                    },
                });
            }
            return true;
        }

        private static void Stun(EnemyBase e)
        {
            if (Targeting.Valid(e) && !e.IsBoss) e.ApplySlow(0f, 0.5f);
        }
    }

    /// <summary>Nerys: Wasserstrahl in einer Linie, durchschlägt alle, schiebt zurück, macht nass. 80 % Schaden.</summary>
    public class Gezeitenstoss : Wasserkugel
    {
        public override string Name        => "Gezeitenstoß";
        public override string Description => "Ein Wasserstrahl in einer Linie durchschlägt alle Gegner, schiebt sie zurück und macht sie nass. 80 % Schaden.";

        public override AbilityStats GetStats(int l, int m)
        {
            var s = base.GetStats(l, m);
            s.Damage *= 0.8f;
            return s;
        }

        protected override bool Trigger()
        {
            var first = Targeting.Nearest(Pos, 450f);
            if (first == null) return false;
            var s = S;
            int n = N(s.Count);
            float length = Area(380f + (Mastery == 1 ? 120f : 0f) + s.Pierce * 10f);
            var hitOnce = new HashSet<EnemyBase>();
            for (int i = 0; i < n; i++)
            {
                var target = i == 0 ? first : Targeting.Nearest(Pos, 450f, first) ?? first;
                Vector2 dir = (target.GlobalPosition - Pos).Normalized();
                if (i > 0 && target == first) dir = dir.Rotated(0.35f);
                Spawn(new SkillZone
                {
                    Owner = Owner, GlobalPosition = Pos, Shape = ZoneShape.Line, Direction = dir, Radius = length,
                    Width = Area(30f), Duration = 0.25f, Color = Col, AboveEntities = true,
                    OnTick = (z, enemies) =>
                    {
                        foreach (var e in enemies)
                            if (hitOnce.Add(e)) Hit(e, s.Damage, 180f, Pos);
                    },
                });
            }
            return true;
        }
    }

    /// <summary>Himmelsriss: drei Pfeile im Fächer mit je 45 % Schaden, Durchschlag bleibt.</summary>
    public class Sturmsalve : Windpfeil
    {
        public override string Name        => "Sturmsalve";
        public override string Description => "Drei Pfeile im Fächer mit je 45 % Schaden, Durchschlag bleibt. Aus der Nähe treffen alle drei.";

        public override AbilityStats GetStats(int l, int m)
        {
            var s = base.GetStats(l, m);
            s.Damage *= 0.45f;
            s.Count  += 2;
            return s;
        }

        protected override bool Trigger()
        {
            var target = Targeting.Nearest(Pos, 520f);
            if (target == null) return false;
            var s = S;
            int n = N(s.Count);
            Vector2 baseDir = (target.GlobalPosition - Pos).Normalized();
            // Enger Fächer: aus der Nähe treffen alle Pfeile dasselbe Ziel
            for (int i = 0; i < n; i++)
            {
                float spread = n > 1 ? Mathf.DegToRad((i - (n - 1) / 2f) * 9f) : 0f;
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = baseDir.Rotated(spread), Speed = 760f, Range = 600f,
                    Radius = 6f, Color = Col, Shape = ProjectileShape.Arrow, Pierce = Mastery == 1 ? -1 : (int)s.Pierce,
                    OnHit = (p, e) => Hit(e, s.Damage, bonusCrit: 0.1f),
                });
            }
            return true;
        }
    }

    /// <summary>Die Letzte Ernte: Sensenhieb im Halbkreis (140 %), Hinrichtung unter 8 %, jeder Kill eine Seele.</summary>
    public class Seelenschnitt : Seelenfunke
    {
        public const float ExecuteThreshold = 0.08f;

        public override string Name        => "Seelenschnitt";
        public override string Description => "Sensenhieb im Halbkreis (140 % Schaden). Gegner unter 8 % Leben werden hingerichtet, jeder Kill gibt eine Seele. Nur Nahkampf.";
        public override bool   FiresProjectiles => false;

        public override AbilityStats GetStats(int l, int m)
        {
            var s = base.GetStats(l, m);
            s.Damage *= 1.4f;
            return s;
        }

        protected override bool Trigger()
        {
            var target = Targeting.Nearest(Pos, 150f);
            if (target == null) return false;
            var s = S;
            Vector2 dir = (target.GlobalPosition - Pos).Normalized();
            float reach = Area(Mastery == 1 ? 150f : 120f);
            int swings = Mastery == 2 ? 2 : 1;
            for (int i = 0; i < swings; i++)
            {
                // Sichtbar: die Sense fegt durch den Halbkreis (Zweithieb mit kurzem Versatz zurück)
                Spawn(new BendingForm
                {
                    Shape = BendingShape.ScytheSweep, GlobalPosition = Pos, Follow = Owner,
                    Direction = i == 0 ? dir : -dir, Radius = reach, Duration = 0.3f,
                });
                Spawn(new SkillZone
                {
                    Owner = Owner, GlobalPosition = Pos, Shape = ZoneShape.Cone, Direction = i == 0 ? dir : -dir,
                    HalfAngle = Mathf.Pi / 2f, Radius = reach, Duration = 0.22f, Color = Col, AboveEntities = true, Subtle = true,
                    OnTick = (z, enemies) =>
                    {
                        foreach (var e in enemies)
                        {
                            if (!Targeting.Valid(e)) continue;
                            Hit(e, s.Damage * (Mastery == 2 ? 0.75f : 1f));
                            if (Targeting.Valid(e) && !e.IsBoss && e.HpRatio < ExecuteThreshold) e.Execute(Owner, Name);
                            if (e.IsDead) Souls?.AddSouls(1f);
                        }
                    },
                });
            }
            return true;
        }
    }
}
