using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    // ═══ Rusk – Erde, physisch: Festung und Schutz („Gegner zu sich holen und zerquetschen") ═══

    /// <summary>Startattacke: schwerer Steinwurf mit Rückstoß.</summary>
    public class Steinwurf : Ability
    {
        public override string     Id          => "rusk_steinwurf";
        public override bool       FiresProjectiles => true;
        public override string     Name        => "Steinwurf";
        public override string     Description => "Wirft einen schweren Stein auf den nächsten Gegner und stößt ihn zurück.";
        public override bool       IsStarter   => true;
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Felsbrecher", "Steine zerbersten beim Aufprall und treffen Gegner im Umkreis (60 % Schaden).");
        public override (string Name, string Description) MasteryB => ("Steinhagel", "+3 kleinere Steine im Fächer, je 60 % Schaden.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 16f, 4f), Cooldown = Lv(l, 1.3f, -0.06f), Count = 1 + l / 4, Pierce = l >= 5 ? 1 : 0 };
            if (m == 2) { s.Count += 3; s.Damage *= 0.6f; }
            return s;
        }

        protected override bool Trigger()
        {
            var target = Targeting.Nearest(Pos, 380f);
            if (target == null) return false;
            var s = S;
            int n = N(s.Count);
            Vector2 baseDir = (target.GlobalPosition - Pos).Normalized();
            Spawn(BendingForm.Create(BendingShape.RockBurst, Pos + baseDir * 14f, duration: 0.3f)); // der Stein bricht aus dem Boden
            for (int i = 0; i < n; i++)
            {
                float spread = n > 1 ? Mathf.DegToRad((i - (n - 1) / 2f) * 14f) : 0f;
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = baseDir.Rotated(spread), Speed = 320f, Range = 430f,
                    Radius = Mastery == 2 ? 7f : 10f, Color = Col, Shape = ProjectileShape.Rock, Pierce = (int)s.Pierce,
                    OnHit = (p, e) =>
                    {
                        Hit(e, s.Damage, 260f, p.GlobalPosition - p.Direction * 10f);
                        if (Mastery == 1)
                            foreach (var o in Targeting.EnemiesInRadius(e.GlobalPosition, Area(80f)))
                                if (o != e) Hit(o, s.Damage * 0.6f);
                    },
                });
            }
            return true;
        }
    }

    /// <summary>Schockwelle um Rusk – stärker bei voller Steinhaut.</summary>
    public class Erdstampfer : Ability
    {
        public override string     Id          => "rusk_erdstampfer";
        public override string     Name        => "Erdstampfer";
        public override string     Description => "Rusk stampft auf: Schockwelle mit Rückstoß um ihn herum. Bei voller Steinhaut bis zu doppelter Schaden.";
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Erdbeben", "Drei Nachbeben mit je 60 % Schaden.");
        public override (string Name, string Description) MasteryB => ("Spaltenstoß", "Zusätzlich reißen vier Erdspalten in alle Richtungen auf.");

        public override AbilityStats GetStats(int l, int m) =>
            new() { Damage = Lv(l, 18f, 5f), Cooldown = Lv(l, 3.0f, -0.12f), Radius = Lv(l, 110f, 6f) };

        private float SkinBonus => 1f + ((Manager.Trait as StoneSkinTrait)?.Amount ?? 0f);

        protected override bool Trigger()
        {
            var s = S;
            float r = Area(s.Radius);
            if (Targeting.Nearest(Pos, r) == null) return false;
            float dmg = s.Damage * SkinBonus;
            Explosion(Pos, r, dmg, 300f);

            if (Mastery == 1)
            {
                var quake = new SkillZone { Owner = Owner, Follow = Owner, Radius = r, Duration = 1.25f, TickInterval = 0.4f, Color = Col, Subtle = true };
                quake.OnTick = (z, list) => HitAll(list, dmg * 0.6f, 150f, z.GlobalPosition);
                Spawn(quake);
            }
            if (Mastery == 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    var crack = new SkillZone
                    {
                        Owner = Owner, GlobalPosition = Pos, Shape = ZoneShape.Line, Direction = Vector2.FromAngle(Mathf.Pi / 4f + i * Mathf.Pi / 2f),
                        Radius = Area(260f), Width = 34f, Duration = 0.4f, Color = Col, AboveEntities = true,
                    };
                    crack.OnTick = (z, list) => HitAll(list, dmg * 0.8f);
                    Spawn(crack);
                }
            }
            return true;
        }
    }

    /// <summary>Steinsäulen, die Gegner blockieren und beim Zerbrechen splittern.</summary>
    public class Steinwall : Ability
    {
        public override string     Id          => "rusk_steinwall";
        public override string     Name        => "Steinwall";
        public override string     Description => "Ein Ring aus Steinsäulen blockiert Gegner. Beim Zerbrechen splittern die Säulen und verletzen Gegner in der Nähe.";
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Festung", "Doppelter Ring, Säulen halten 50 % länger.");
        public override (string Name, string Description) MasteryB => ("Splitterwall", "Säulen verletzen angrenzende Gegner jede Sekunde. Splitter: doppelter Schaden, größerer Bereich.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 15f, 4f), Cooldown = Lv(l, 8f, -0.3f), Count = 3 + l / 2, Duration = Lv(l, 4f, 0.3f) };
            if (m == 1) s.Duration *= 1.5f;
            return s;
        }

        protected override bool Trigger()
        {
            if (Targeting.Nearest(Pos, 400f) == null) return false;
            var s = S;
            int rings = Mastery == 1 ? 2 : 1;
            for (int ring = 0; ring < rings; ring++)
            {
                int   n      = N(s.Count) + ring * 2;
                float radius = Area(110f + ring * 70f);
                float offset = ring * 0.3f;
                for (int i = 0; i < n; i++)
                {
                    Vector2 at = Pos + Vector2.FromAngle(offset + Mathf.Tau * i / n) * radius;
                    float tick = 1f;
                    var wall = new SkillWall { GlobalPosition = at, Lifetime = Dur(s.Duration), Color = new Color(0.62f, 0.52f, 0.38f) };
                    wall.OnShatter = w =>
                        Explosion(w.GlobalPosition, Area(60f) * (Mastery == 2 ? 1.8f : 1f), s.Damage * (Mastery == 2 ? 2f : 1f), 200f);
                    if (Mastery == 2)
                        wall.OnUpdate = (w, dt) =>
                        {
                            tick -= dt;
                            if (tick > 0f) return;
                            tick = 1f;
                            HitAll(Targeting.EnemiesInRadius(w.GlobalPosition, 50f), s.Damage * 0.4f);
                        };
                    Spawn(wall);
                }
            }
            return true;
        }
    }

    /// <summary>
    /// Großer Felsbrocken, der durch alle Gegner rollt. Läuft Rusk in einen rollenden Fels hinein,
    /// stößt er ihn zum nächsten Gegner weiter: Die Rollstrecke beginnt von vorn, und der Fels darf
    /// jeden Gegner erneut treffen – beliebig oft.
    /// </summary>
    public class RollenderFels : Ability
    {
        public override string     Id          => "rusk_fels";
        public override bool       FiresProjectiles => true;
        public override string     Name        => "Rollender Fels";
        public override string     Description => "Ein großer Brocken rollt langsam durch die Gegner, trifft jeden einmal und stößt ihn weg. Läuft Rusk in einen rollenden Fels hinein, lenkt er ihn auf den nächsten Gegner und er rollt von vorn.";

        private const float RollRange   = 700f;
        private const float KickSearch  = 600f;   // so weit sucht ein angestoßener Fels sein neues Ziel
        private const float KickPause   = 0.4f;   // danach erst wieder anstoßbar (kein Dauer-Anstoßen beim Mitlaufen)
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Lawine", "Der Fels wächst beim Rollen auf doppelte Größe, 30 % mehr Schaden.");
        public override (string Name, string Description) MasteryB => ("Geröll", "Der Fels rollt am Ende zu Rusk zurück und trifft dabei erneut.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 25f, 7f), Cooldown = Lv(l, 4f, -0.15f), Count = 1 + l / 4, Radius = Lv(l, 26f, 2f) };
            if (m == 1) s.Damage *= 1.3f;
            return s;
        }

        protected override bool Trigger()
        {
            var target = Targeting.Nearest(Pos, 500f);
            if (target == null) return false;
            var s = S;
            int n = N(s.Count);
            Vector2 baseDir = (target.GlobalPosition - Pos).Normalized();
            Spawn(BendingForm.Create(BendingShape.RockBurst, Pos + baseDir * 14f, duration: 0.3f)); // der Stein bricht aus dem Boden
            for (int i = 0; i < n; i++)
            {
                float spread = n > 1 ? Mathf.DegToRad((i - (n - 1) / 2f) * 25f) : 0f;
                float baseR  = Area(s.Radius) * 0.6f;
                var rock = new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = baseDir.Rotated(spread), Speed = 170f, Range = RollRange,
                    Radius = baseR, Color = Col.Darkened(0.1f), Shape = ProjectileShape.Rock, Pierce = -1,
                    SpinVisual = true,
                    OnHit = (p, e) => Hit(e, s.Damage, 400f, p.GlobalPosition),
                };
                rock.Mover = RollMover(baseR, Mastery == 1, Mastery == 2);
                Spawn(rock);
            }
            return true;
        }

        /// <summary>
        /// Bewegung eines Felsens: rollt geradeaus (Lawine: wächst dabei bis auf doppelte Größe,
        /// Geröll: rollt am Ende zu Rusk zurück). Läuft Rusk hinein, wird er weitergestoßen.
        /// </summary>
        private System.Func<SkillProjectile, float, bool> RollMover(float baseR, bool grows, bool returns)
        {
            float traveled = 0f, totalRolled = 0f, kickPause = 0f, emerged = 0f;
            bool  returning = false, leftRusk = false, wasTunneling = false;
            return (p, dt) =>
            {
                var owner = p.Owner;
                bool ownerOk = owner != null && GodotObject.IsInstanceValid(owner) && !owner.IsDead;
                kickPause -= dt;
                emerged   -= dt;

                if (ownerOk)
                {
                    float touch = p.Radius + 18f;
                    float dist  = owner.GlobalPosition.DistanceTo(p.GlobalPosition);
                    if (!leftRusk && dist > touch + 12f) leftRusk = true; // erst anstoßbar, wenn er Rusk verlassen hat

                    // Unter der Erde taucht Rusk unter dem Fels hindurch, ohne ihn anzustoßen. Taucht er
                    // direkt neben ihm auf, stößt er ihn kurz danach auch ohne Laufbewegung an.
                    bool tunneling = owner.Dodge?.Tunneling == true;
                    if (wasTunneling && !tunneling) emerged = 0.25f;
                    wasTunneling = tunneling;

                    if (returning && dist < 24f && !tunneling) return false; // Geröll ist zurück bei Rusk
                    if (leftRusk && !returning && !tunneling && (owner.IsMoving || emerged > 0f) && kickPause <= 0f && dist < touch)
                    {
                        Kick(p, owner);
                        traveled = 0f; kickPause = KickPause;
                    }
                }

                if (returning && ownerOk) p.Direction = (owner.GlobalPosition - p.GlobalPosition).Normalized();
                Vector2 step = p.Direction * p.Speed * dt;
                p.GlobalPosition += step;
                traveled    += step.Length();
                totalRolled += step.Length();
                if (grows) p.Radius = baseR * (1f + Mathf.Min(totalRolled / RollRange, 1f));

                if (traveled < RollRange) return true;
                if (returning || !returns || !ownerOk) return returning && traveled < RollRange * 3f; // Sicherheitsnetz
                returning = true; traveled = 0f;
                p.ClearHits();   // auf dem Rückweg trifft er erneut
                return true;
            };
        }

        /// <summary>Rusk stößt den Fels zum nächsten Gegner (sonst einfach von sich weg).</summary>
        private static void Kick(SkillProjectile p, Player owner)
        {
            var target = Targeting.Nearest(p.GlobalPosition, KickSearch);
            Vector2 dir = target != null
                ? target.GlobalPosition - p.GlobalPosition
                : p.GlobalPosition - owner.GlobalPosition;
            if (dir.LengthSquared() < 1f) dir = owner.LastMoveDirection;
            p.Direction = dir.Normalized();
            p.ClearHits();
            ElementFx.Dissolve(p, p.GlobalPosition, DamageElement.Earth, p.Radius, 10, 70f);
        }
    }

    /// <summary>Passiv: wirft einen Teil des Kontaktschadens auf den Angreifer zurück.</summary>
    public class Dornenpanzer : Ability
    {
        public override string     Id             => "rusk_dornen";
        public override string     Name           => "Dornenpanzer";
        public override string     Description    => "Passiv: Wer Rusk berührt, erleidet Dornenschaden und einen Teil des verursachten Schadens zurück. Etwas Schadensreduktion.";
        public override DamageKind Kind           => DamageKind.Physical;
        public override string     ExtraLabel     => "Rückwurf";
        public override bool       ExtraIsPercent => true;
        public override (string Name, string Description) MasteryA => ("Stachelhaut", "Dornen treffen bei jedem Treffer auch alle Gegner im Umkreis (50 %).");
        public override (string Name, string Description) MasteryB => ("Granithaut", "+15 % Schadensreduktion, Rückwurf halbiert.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 8f, 3f), Extra = Lv(l, 0.5f, 0.1f) };
            if (m == 2) s.Extra *= 0.5f;
            return s;
        }

        public override float DamageReductionBonus => Lv(Level, 0.02f, 0.01f) + (Mastery == 2 ? 0.15f : 0f);

        protected override bool Trigger() => false;

        public override void OnOwnerHit(ref float damage, EnemyBase attacker, ref bool dodged)
        {
            if (!Targeting.Valid(attacker)) return;
            var s = S;
            float reflect = Dmg(s.Damage) + damage * s.Extra;
            attacker.TakeHit(reflect, DamageElement.Earth, Owner, Name);
            if (Mastery == 1)
                foreach (var e in Targeting.EnemiesInRadius(Pos, Area(70f)))
                    if (e != attacker) e.TakeHit(reflect * 0.5f, DamageElement.Earth, Owner, Name);
        }
    }

    /// <summary>Zieht Gegner in der Nähe zu Rusk.</summary>
    public class RufDerTiefe : Ability
    {
        public override string     Id          => "rusk_ruf";
        public override string     Name        => "Ruf der Tiefe";
        public override string     Description => "Zieht Gegner in der Umgebung zu Rusk heran und verlangsamt sie – im Coop holt er sie von Mitspielern weg.";
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Schwerkraftbrunnen", "Herangezogene Gegner sind 2 s lang fast bewegungsunfähig.");
        public override (string Name, string Description) MasteryB => ("Tiefenschlag", "Kurz nach dem Heranziehen bebt der Boden um Rusk (dreifacher Schaden).");

        public override AbilityStats GetStats(int l, int m) =>
            new() { Damage = Lv(l, 6f, 2f), Cooldown = Lv(l, 5f, -0.2f), Radius = Lv(l, 200f, 12f) };

        protected override bool Trigger()
        {
            var s = S;
            float r = Area(s.Radius);
            var enemies = Targeting.EnemiesInRadius(Pos, r);
            if (enemies.Count == 0) return false;
            int dust = 0;
            foreach (var e in enemies)
            {
                e.ApplyKnockback((Pos - e.GlobalPosition).Normalized() * 380f);
                e.ApplySlow(Mastery == 1 ? 0.2f : 0.7f, Mastery == 1 ? 2f : 1.5f);
                Hit(e, s.Damage);
                // Der Boden unter dem Gegner hebt sich und trägt ihn heran
                if (dust++ < 12) ElementFx.Dissolve(Owner, e.GlobalPosition + new Vector2(0, 10), DamageElement.Earth, 6f, 3, 50f);
            }
            Spawn(BendingForm.Create(BendingShape.GroundWave, Pos, r, 0.55f));
            if (Mastery == 2)
            {
                var delay = new SkillZone { Owner = Owner, Follow = Owner, Radius = Area(90f), Duration = 0.45f, Color = Col, Subtle = true };
                delay.OnEnd = z => Explosion(z.GlobalPosition, Area(90f), s.Damage * 3f, 150f);
                Spawn(delay);
            }
            return true;
        }
    }

    /// <summary>Kristalle, die Spielern darauf einen Schild geben.</summary>
    public class Erzader : Ability
    {
        public override string     Id          => "rusk_erzader";
        public override string     Name        => "Erzader";
        public override string     Description => "Kristalle wachsen aus dem Boden. Spieler auf einem Kristall erhalten einen Schild (bis 25 % ihres Lebens).";
        public override DamageKind Kind        => DamageKind.Physical;
        public override string     ExtraLabel  => "Schild pro Sekunde";
        public override (string Name, string Description) MasteryA => ("Kristallhain", "+2 Kristalle.");
        public override (string Name, string Description) MasteryB => ("Resonanz", "Kristalle pulsieren und verletzen Gegner in der Nähe.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Count = 1 + l / 3, Cooldown = Lv(l, 6f, -0.2f), Duration = Lv(l, 5f, 0.4f), Extra = Lv(l, 4f, 1.5f) };
            if (m == 1) s.Count += 2;
            if (m == 2) s.Damage = Lv(l, 10f, 3f);
            return s;
        }

        protected override bool Trigger()
        {
            var s = S;
            int n = N(s.Count);
            for (int i = 0; i < n; i++)
            {
                Vector2 at = i == 0 ? Pos : Pos + Vector2.FromAngle((float)GD.RandRange(0, Mathf.Tau)) * (float)GD.RandRange(60, 140);
                var crystal = new SkillZone
                {
                    Owner = Owner, GlobalPosition = at, Radius = Area(46f), Duration = Dur(s.Duration), TickInterval = 0.5f,
                    Color = new Color(0.55f, 0.95f, 0.85f),
                };
                crystal.OnPlayerTick = (z, players) =>
                {
                    foreach (var p in players) p.AddShield(s.Extra * 0.5f, p.MaxHp * 0.25f);
                };
                if (Mastery == 2)
                    crystal.OnTick = (z, list) => HitAll(Targeting.EnemiesInRadius(z.GlobalPosition, Area(70f)), s.Damage * 0.5f);
                Spawn(crystal);
            }
            return true;
        }
    }
}
