using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    // ═══ Vehyr – Wind, physisch: Tempo, Krits und Jagd auf starke Gegner ═══

    /// <summary>Startattacke: schneller, durchschlagender Windpfeil mit erhöhter Krit-Chance.</summary>
    public class Windpfeil : Ability
    {
        public override string     Id          => "veh_windpfeil";
        public override bool       FiresProjectiles => true;
        public override string     Name        => "Windpfeil";
        public override string     Description => "Schneller Pfeil auf den nächsten Gegner. Durchschlägt Gegner, +10 % Krit-Chance.";
        public override bool       IsStarter   => true;
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Sturmpfeil", "Pfeile durchschlagen alles, 40 % mehr Schaden.");
        public override (string Name, string Description) MasteryB => ("Pfeilfächer", "+2 Pfeile im Fächer.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 10f, 2.8f), Cooldown = Lv(l, 0.8f, -0.035f), Count = 1, Pierce = 1 + l / 3 };
            if (m == 1) s.Damage *= 1.4f;
            if (m == 2) s.Count += 2;
            return s;
        }

        protected override bool Trigger()
        {
            var target = Targeting.Nearest(Pos, 520f);
            if (target == null) return false;
            var s = S;
            int n = N(s.Count);
            Vector2 baseDir = (target.GlobalPosition - Pos).Normalized();
            for (int i = 0; i < n; i++)
            {
                float spread = n > 1 ? Mathf.DegToRad((i - (n - 1) / 2f) * 15f) : 0f;
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = baseDir.Rotated(spread), Speed = 720f, Range = 600f,
                    Radius = 6f, Color = Col, Shape = ProjectileShape.Arrow, Pierce = Mastery == 1 ? -1 : (int)s.Pierce,
                    OnHit = (p, e) => Hit(e, s.Damage, bonusCrit: 0.1f),
                });
            }
            return true;
        }
    }

    /// <summary>Sichelklingen fliegen in Zielrichtung (rechter Stick, sonst Laufrichtung).</summary>
    public class Klingenwind : Ability
    {
        public override string     Id          => "veh_klingenwind";
        public override bool       FiresProjectiles => true;
        public override string     Name        => "Klingenwind";
        public override string     Description => "Sichelklingen aus Wind fliegen fächerförmig auf den nächsten Gegner (rechter Stick zielt selbst).";
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Sichelmond", "Die Klingen kehren wie Bumerangs zurück.");
        public override (string Name, string Description) MasteryB => ("Klingenkranz", "+4 Klingen in alle Richtungen.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 13f, 3.5f), Cooldown = Lv(l, 1.7f, -0.07f), Count = 2 + l / 3, Pierce = 2 + l / 3 };
            if (m == 2) s.Count += 4;
            return s;
        }

        protected override bool Trigger()
        {
            var nearest = Targeting.Nearest(Pos, 500f);
            if (nearest == null) return false;
            var s = S;
            int n = N(s.Count);
            Vector2 dir = AimAt(nearest);
            for (int i = 0; i < n; i++)
            {
                Vector2 d = Mastery == 2
                    ? dir.Rotated(Mathf.Tau * i / n)
                    : dir.Rotated(n > 1 ? Mathf.DegToRad(-15f + 30f * i / (n - 1)) : 0f);
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = d, Speed = 480f, Range = 420f, Radius = 14f,
                    Color = Col, Shape = ProjectileShape.Blade, Pierce = (int)s.Pierce, Boomerang = Mastery == 1,
                    OnHit = (p, e) => Hit(e, s.Damage),
                });
            }
            return true;
        }
    }

    /// <summary>Beim Laufen bleibt eine schädigende Wirbelspur zurück.</summary>
    public class Windschleppe : Ability
    {
        public override string     Id          => "veh_schleppe";
        public override string     Name        => "Windschleppe";
        public override string     Description => "Solange Vehyr läuft, bleibt hinter ihm eine Spur aus Wirbeln, die Verfolger verletzt und um 30 % verlangsamt.";
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Sturmspur", "Wirbel 60 % größer.");
        public override (string Name, string Description) MasteryB => ("Wirbelspur", "Wirbel halten 30 % länger, schleudern Gegner zur Seite und verlangsamen sie um 50 %.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 7f, 2.2f), Cooldown = 0.15f, Radius = Lv(l, 42f, 2.5f), Duration = Lv(l, 1.4f, 0.1f) };
            if (m == 1) s.Radius *= 1.6f;
            if (m == 2) s.Duration *= 1.3f;
            return s;
        }

        protected override bool Trigger()
        {
            if (!Owner.IsMoving) return false;
            var s = S;
            var swirl = new SkillZone
            {
                Owner = Owner, GlobalPosition = Pos, Radius = Area(s.Radius), Duration = Dur(s.Duration), TickInterval = 0.3f,
                Color = Col, Subtle = true,
            };
            swirl.OnTick = (z, list) =>
            {
                foreach (var e in list)
                {
                    if (Mastery == 2)
                    {
                        e.ApplyKnockback((e.GlobalPosition - z.GlobalPosition).Normalized().Orthogonal() * 160f);
                        e.ApplySlow(0.5f, 0.8f);
                    }
                    else e.ApplySlow(0.7f, 0.6f);
                    Hit(e, s.Damage);
                }
            };
            Spawn(swirl);
            return true;
        }
    }

    /// <summary>Wandernder Tornado, der Gegner einsammelt.</summary>
    public class Zyklon : Ability
    {
        public override string     Id          => "veh_zyklon";
        public override string     Name        => "Zyklon";
        public override string     Description => "Ein Tornado zieht über das Feld, sucht sich Gegner und reißt sie mit.";
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Hurrikan", "Riesiger, langsamer Tornado.");
        public override (string Name, string Description) MasteryB => ("Windhosen", "+2 kleinere Tornados.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats
            {
                Damage = Lv(l, 8f, 2.5f), Cooldown = Lv(l, 4.5f, -0.18f), Count = l >= 5 ? 2 : 1,
                Radius = Lv(l, 60f, 4f), Duration = Lv(l, 3f, 0.25f),
            };
            if (m == 1) s.Radius *= 1.8f;
            if (m == 2) { s.Count += 2; s.Radius *= 0.7f; }
            return s;
        }

        protected override bool Trigger()
        {
            var nearest = Targeting.Nearest(Pos, 500f);
            if (nearest == null) return false;
            var s = S;
            int n = N(s.Count);
            float speed = Mastery == 1 ? 70f : 140f;
            Vector2 aim = AimAt(nearest);
            for (int i = 0; i < n; i++)
            {
                int ticks = 0;
                var twister = new SkillZone
                {
                    Owner = Owner, GlobalPosition = Pos + aim.Rotated(Mathf.Tau * i / n) * 60f, Radius = Area(s.Radius),
                    Duration = Dur(s.Duration), TickInterval = 0.1f, Color = Col, AboveEntities = true,
                    Velocity = aim.Rotated(Mathf.Tau * i / n) * speed,
                };
                twister.OnUpdate = (z, dt) =>
                {
                    var t = Targeting.Nearest(z.GlobalPosition, 400f);
                    if (t != null)
                        z.Velocity = z.Velocity.Lerp((t.GlobalPosition - z.GlobalPosition).Normalized() * speed, dt * 2f);
                };
                twister.OnTick = (z, list) =>
                {
                    ticks++;
                    foreach (var e in list)
                    {
                        Vector2 to = z.GlobalPosition - e.GlobalPosition;
                        if (to.Length() > 10f) e.ApplyKnockback(to.Normalized() * 40f);
                        if (ticks % 2 == 0) Hit(e, s.Damage);
                    }
                };
                Spawn(twister);
            }
            return true;
        }
    }

    /// <summary>Papier-Doppelgänger springt von starkem Gegner zu starkem Gegner.</summary>
    public class Scherenschnitt : Ability
    {
        public override string     Id          => "veh_scherenschnitt";
        public override string     Name        => "Scherenschnitt";
        public override string     Description => "Ein Doppelgänger aus Papier stürzt sich auf den stärksten Gegner (Champions zuerst) und springt zum nächststärksten. +25 % Krit-Chance.";
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Klingentänzer", "+4 Sprünge, 80 % Schaden.");
        public override (string Name, string Description) MasteryB => ("Henker", "Nur ein Ziel, dafür dreifacher Schaden und immer kritisch.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 20f, 6f), Cooldown = Lv(l, 3f, -0.1f), Pierce = 2 + l / 2 };
            if (m == 1) { s.Pierce += 4; s.Damage *= 0.8f; }
            if (m == 2) { s.Pierce = 0; s.Damage *= 3f; }
            return s;
        }

        protected override bool Trigger()
        {
            var targets = Targeting.Strongest(Pos, 600f, 1);
            if (targets.Count == 0) return false;
            var s = S;
            var done = new HashSet<EnemyBase>();
            int jumps = 0;
            Spawn(new SkillProjectile
            {
                Owner = Owner, GlobalPosition = Pos, Direction = (targets[0].GlobalPosition - Pos).Normalized(), Speed = 900f,
                Range = 4000f, Lifetime = 3f, Radius = 12f, Color = Col, Shape = ProjectileShape.Paper, Pierce = -1,
                HomingTarget = targets[0], HomingTurn = 25f,
                OnHit = (p, e) =>
                {
                    if (e != p.HomingTarget && Targeting.Valid(p.HomingTarget)) return; // nur das Ziel schneiden
                    Hit(e, s.Damage, bonusCrit: Mastery == 2 ? 1f : 0.25f);
                    done.Add(e);
                    if (++jumps > s.Pierce) { p.Finish(); return; }
                    var next = Targeting.Strongest(e.GlobalPosition, 400f, 1, done);
                    if (next.Count == 0) { p.Finish(); return; }
                    p.HomingTarget = next[0];
                    p.Direction    = (next[0].GlobalPosition - p.GlobalPosition).Normalized();
                    p.ClearHits(e);
                },
            });
            return true;
        }
    }

    /// <summary>Passiv: Ausweichen mit Windstoß als Gegenangriff.</summary>
    public class Boeenschild : Ability
    {
        public override string     Id             => "veh_boeenschild";
        public override string     Name           => "Böenschild";
        public override string     Description    => "Chance, Treffern auszuweichen. Nach jedem Ausweichen und regelmäßig, sobald Gegner zu nahe kommen, schleudert ein Windstoß sie weg.";
        public override DamageKind Kind           => DamageKind.Physical;
        public override string     ExtraLabel     => "Ausweichchance";
        public override bool       ExtraIsPercent => true;
        public override (string Name, string Description) MasteryA => ("Sturmauge", "Der Windstoß ist 60 % größer und verursacht 50 % mehr Schaden.");
        public override (string Name, string Description) MasteryB => ("Windmantel", "+10 % Ausweichchance.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats
            {
                Damage = Lv(l, 14f, 4.5f), Cooldown = Lv(l, 3.5f, -0.12f), Radius = Lv(l, 110f, 5f),
                Extra = Mathf.Min(0.35f, Lv(l, 0.10f, 0.025f)),
            };
            if (m == 1) { s.Radius *= 1.6f; s.Damage *= 1.5f; }
            if (m == 2) s.Extra += 0.1f;
            return s;
        }

        /// <summary>Regelmäßiger Windstoß, sobald ein Gegner im Wirkbereich steht.</summary>
        protected override bool Trigger()
        {
            var s = S;
            float r = Area(s.Radius);
            if (Targeting.Nearest(Pos, r * 0.8f) == null) return false;
            Explosion(Pos, r, s.Damage, 350f);
            return true;
        }

        public override void OnOwnerHit(ref float damage, EnemyBase attacker, ref bool dodged)
        {
            var s = S;
            if (GD.Randf() >= s.Extra) return;
            dodged = true;
            Explosion(Pos, Area(s.Radius), s.Damage, 350f);
            FloatingText.Spawn(Owner, Pos, "Ausgewichen", Col);
        }
    }

    /// <summary>Zielsuchende Pfeilsalve auf den Gegner mit den meisten Lebenspunkten.</summary>
    public class Falkenauge : Ability
    {
        public override string     Id          => "veh_falkenauge";
        public override bool       FiresProjectiles => true;
        public override string     Name        => "Falkenauge";
        public override string     Description => "Eine Pfeilsalve sucht den Gegner mit den meisten Lebenspunkten. 50 % mehr Schaden gegen Champions und Bosse.";
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Adlerblick", "+2 Pfeile, dreifacher Schaden gegen Champions und Bosse.");
        public override (string Name, string Description) MasteryB => ("Pfeilregen", "Doppelt so viele Pfeile auf die drei stärksten Gegner, je 70 % Schaden.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 11f, 3f), Cooldown = Lv(l, 3.5f, -0.13f), Count = 3 + l / 2 };
            if (m == 1) s.Count += 2;
            if (m == 2) { s.Count *= 2; s.Damage *= 0.7f; }
            return s;
        }

        protected override bool Trigger()
        {
            var targets = Targeting.Strongest(Pos, 700f, Mastery == 2 ? 3 : 1);
            if (targets.Count == 0) return false;
            var s = S;
            int n = N(s.Count);
            float bonus = Mastery == 1 ? 3f : 1.5f;
            for (int i = 0; i < n; i++)
            {
                var t = targets[i % targets.Count];
                Vector2 dir = (t.GlobalPosition - Pos).Normalized().Rotated((float)GD.RandRange(-0.6, 0.6));
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = dir, Speed = 620f, Range = 1000f, Radius = 6f,
                    Color = Col, Shape = ProjectileShape.Arrow, HomingTarget = t, HomingTurn = 9f,
                    OnHit = (p, e) => Hit(e, s.Damage * (e.IsElite || e.IsBoss ? bonus : 1f)),
                });
            }
            return true;
        }
    }
}
