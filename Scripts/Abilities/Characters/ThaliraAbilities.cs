using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    // ═══ Thalira – Wasser, magisch: Kontrolle und Heilung (Gezeiten-Rhythmus) ═══

    /// <summary>Startattacke: Wasserkugel, die zwischen Gegnern abprallt (macht sie nass).</summary>
    public class Wasserkugel : Ability
    {
        public override string Id          => "tha_wasserkugel";
        public override bool       FiresProjectiles => true;
        public override string Name        => "Wasserkugel";
        public override string Description => "Eine Wasserkugel trifft den nächsten Gegner und prallt zu weiteren ab. Getroffene sind nass.";
        public override bool   IsStarter   => true;
        public override (string Name, string Description) MasteryA => ("Flutkugel", "+4 Abpraller, jeder Abprall verursacht 10 % mehr Schaden.");
        public override (string Name, string Description) MasteryB => ("Zwillingsquelle", "Eine zweite Kugel auf ein anderes Ziel.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 10f, 3f), Cooldown = Lv(l, 1.1f, -0.05f), Count = 1, Pierce = 1 + l / 3 };
            if (m == 1) s.Pierce += 4;
            if (m == 2) s.Count = 2;
            return s;
        }

        protected override bool Trigger()
        {
            var first = Targeting.Nearest(Pos, 450f);
            if (first == null) return false;
            var s = S;
            int n = N(s.Count);
            for (int i = 0; i < n; i++)
            {
                var target = i == 0 ? first : Targeting.Nearest(Pos, 450f, first) ?? first;
                int bounces = 0;
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = (target.GlobalPosition - Pos).Normalized(), Speed = 380f,
                    Range = 2000f, Lifetime = 3f, Radius = 8f, Color = Col, Shape = ProjectileShape.Orb, Pierce = -1,
                    HomingTarget = target, HomingTurn = 10f,
                    OnHit = (p, e) =>
                    {
                        float mul = Mastery == 1 ? 1f + 0.1f * bounces : 1f;
                        Hit(e, s.Damage * mul);
                        bounces++;
                        var next = bounces > s.Pierce ? null : Targeting.Nearest(e.GlobalPosition, 220f, e);
                        if (next == null) { p.Finish(); return; }
                        p.Direction    = (next.GlobalPosition - p.GlobalPosition).Normalized();
                        p.HomingTarget = next;
                        p.ClearHits(e);
                    },
                });
            }
            return true;
        }
    }

    /// <summary>Welle schiebt Gegner weg und zieht sie beim Rückfluss zurück.</summary>
    public class Gezeitenwelle : Ability
    {
        public override string Id          => "tha_welle";
        public override string Name        => "Gezeitenwelle";
        public override string Description => "Eine Welle breitet sich um Thalira aus und schiebt Gegner weg. Beim Rückfluss zieht sie sie wieder heran.";
        public override (string Name, string Description) MasteryA => ("Sturmflut", "Welle 50 % größer, 30 % mehr Schaden.");
        public override (string Name, string Description) MasteryB => ("Doppelte Gezeit", "Eine zweite Welle folgt kurz danach.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 14f, 4f), Cooldown = Lv(l, 4f, -0.15f), Radius = Lv(l, 180f, 10f) };
            if (m == 1) { s.Radius *= 1.5f; s.Damage *= 1.3f; }
            return s;
        }

        protected override bool Trigger()
        {
            var s = S;
            float r = Area(s.Radius);
            if (Targeting.Nearest(Pos, r) == null) return false;
            SpawnWave(r, s.Damage, Mastery == 2);
            return true;
        }

        private void SpawnWave(float r, float damage, bool followUp)
        {
            var hit = new HashSet<EnemyBase>();
            var wave = new SkillZone
            {
                Owner = Owner, Follow = Owner, Shape = ZoneShape.Ring, Radius = r, GrowTime = 0.5f, Duration = 0.55f,
                TickInterval = 0.05f, Color = Col, AboveEntities = true,
            };
            wave.OnTick = (z, inside) =>
            {
                foreach (var e in inside)
                    if (hit.Add(e)) Hit(e, damage, 380f, z.GlobalPosition);
            };
            wave.OnEnd = z =>
            {
                Vector2 center = z.GlobalPosition;
                var ebb = new SkillZone { Owner = Owner, GlobalPosition = center, Radius = r * 1.4f, Duration = 0.9f, Color = Col, Subtle = true };
                ebb.OnEnd = _ =>
                {
                    foreach (var e in Targeting.EnemiesInRadius(center, r * 1.4f))
                        e.ApplyKnockback((center - e.GlobalPosition).Normalized() * 260f);
                };
                Spawn(ebb);
                if (followUp && Alive) SpawnWave(r, damage, false);
            };
            Spawn(wave);
        }
    }

    /// <summary>Heilende Pfütze: Spieler regenerieren, Gegner werden langsamer.</summary>
    public class Heilquelle : Ability
    {
        public override string Id             => "tha_quelle";
        public override string Name           => "Heilquelle";
        public override string Description    => "Eine Quelle entspringt unter Thalira: Spieler darin heilen sich, Gegner werden verlangsamt und verletzt.";
        public override string ExtraLabel     => "Heilung pro Sekunde (vom max. Leben)";
        public override bool   ExtraIsPercent => true;
        public override (string Name, string Description) MasteryA => ("Lebensquell", "Die Quelle folgt Thalira.");
        public override (string Name, string Description) MasteryB => ("Stille Wasser", "Quelle 60 % größer, Gegner darin 70 % langsamer.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats
            {
                Damage = Lv(l, 4f, 1f), Cooldown = Lv(l, 7f, -0.25f), Radius = Lv(l, 90f, 6f),
                Duration = Lv(l, 4f, 0.3f), Extra = Lv(l, 0.015f, 0.003f),
            };
            if (m == 2) s.Radius *= 1.6f;
            return s;
        }

        protected override bool Trigger()
        {
            var s = S;
            var pool = new SkillZone
            {
                Owner = Owner, GlobalPosition = Pos, Follow = Mastery == 1 ? Owner : null, Radius = Area(s.Radius),
                Duration = Dur(s.Duration), TickInterval = 0.5f, Color = new Color(0.45f, 0.85f, 1f),
            };
            pool.OnPlayerTick = (z, players) => { foreach (var p in players) p.Heal(p.MaxHp * s.Extra * 0.5f); };
            pool.OnTick = (z, enemies) =>
            {
                foreach (var e in enemies)
                {
                    e.ApplySlow(Mastery == 2 ? 0.3f : 0.6f, 0.6f);
                    Hit(e, s.Damage * 0.5f);
                }
            };
            Spawn(pool);
            return true;
        }
    }

    /// <summary>Strudel saugt Gegner an einem Punkt zusammen.</summary>
    public class Strudel : Ability
    {
        public override string Id          => "tha_strudel";
        public override string Name        => "Strudel";
        public override string Description => "Ein Strudel beim nächsten Gegner saugt alles in der Nähe zusammen – ideal für Flächenangriffe.";
        public override (string Name, string Description) MasteryA => ("Mahlstrom", "Am Ende bricht der Strudel mit sechsfachem Schaden zusammen.");
        public override (string Name, string Description) MasteryB => ("Zwillingsstrudel", "Zwei Strudel gleichzeitig.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 5f, 1.5f), Cooldown = Lv(l, 5f, -0.18f), Radius = Lv(l, 110f, 6f), Duration = Lv(l, 2.5f, 0.2f), Count = 1 };
            if (m == 2) s.Count = 2;
            return s;
        }

        protected override bool Trigger()
        {
            var first = Targeting.Nearest(Pos, 450f);
            if (first == null) return false;
            var s = S;
            int n = N(s.Count);
            for (int i = 0; i < n; i++)
            {
                var target = i == 0 ? first : Targeting.Random(Pos, 450f) ?? first;
                Vector2 at = target.GlobalPosition;
                float r = Area(s.Radius);
                int ticks = 0;
                var whirl = new SkillZone
                {
                    Owner = Owner, GlobalPosition = at, Radius = r, Duration = Dur(s.Duration), TickInterval = 0.1f,
                    Color = Col, AboveEntities = false,
                };
                whirl.OnTick = (z, list) =>
                {
                    ticks++;
                    foreach (var e in list)
                    {
                        Vector2 to = z.GlobalPosition - e.GlobalPosition;
                        if (to.Length() > 12f) e.ApplyKnockback(to.Normalized() * 60f);
                        if (ticks % 5 == 0) Hit(e, s.Damage);
                    }
                };
                if (Mastery == 1) whirl.OnEnd = z => Explosion(z.GlobalPosition, r, s.Damage * 6f);
                Spawn(whirl);
            }
            return true;
        }
    }

    /// <summary>Spiegelbild lenkt Gegner ab und verletzt sie mit Wasser.</summary>
    public class Spiegelbild : Ability
    {
        public override string Id          => "tha_spiegelbild";
        public override string Name        => "Spiegelbild";
        public override string Description => "Ein Abbild Thaliras lockt Gegner in der Umgebung an – auch solche, die die Gruppe noch nicht bemerkt haben – und verletzt alles um sich herum mit Wasser.";
        public override (string Name, string Description) MasteryA => ("Spiegelsaal", "+2 Abbilder.");
        public override (string Name, string Description) MasteryB => ("Zerspringendes Bild", "Am Ende zerspringt das Abbild mit fünffachem Schaden in großem Umkreis.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 8f, 2f), Cooldown = Lv(l, 9f, -0.35f), Count = l >= 6 ? 2 : 1, Duration = Lv(l, 4f, 0.4f) };
            if (m == 1) s.Count += 2;
            return s;
        }

        protected override bool Trigger()
        {
            var near = Targeting.Nearest(Pos, 400f);
            if (near == null) return false;
            var s = S;
            int n = N(s.Count);
            Vector2 toward = (near.GlobalPosition - Pos).Normalized();
            for (int i = 0; i < n; i++)
            {
                Vector2 at = Pos + toward.Rotated(n > 1 ? Mathf.Tau * i / n : 0f) * (float)GD.RandRange(70, 120);
                var decoy = new SkillDecoy
                {
                    Owner = Owner, GlobalPosition = at, Lifetime = Dur(s.Duration), TauntRadius = Area(260f),
                    Texture = Owner.SpriteTexture, Color = Col, Water = true, // Gestalt aus Wasser
                };
                decoy.OnPulse = d => HitAll(Targeting.EnemiesInRadius(d.GlobalPosition, Area(80f)), s.Damage);
                decoy.OnEnd = d =>
                {
                    ElementFx.Dissolve(d, d.GlobalPosition + new Vector2(0, 8), DamageElement.Water, 10f, 14, 70f); // zerfließt
                    if (Mastery == 2) Explosion(d.GlobalPosition, Area(130f), s.Damage * 5f, 250f);
                };
                Spawn(decoy);
            }
            return true;
        }
    }

    /// <summary>Regen macht Gegner nass und anfällig.</summary>
    public class Regenschleier : Ability
    {
        public override string Id             => "tha_regen";
        public override string Name           => "Regenschleier";
        public override string Description    => "Ein Regenschauer über Gegnern macht sie nass und anfälliger für jeden Schaden.";
        public override string ExtraLabel     => "Anfälligkeit";
        public override bool   ExtraIsPercent => true;
        public override (string Name, string Description) MasteryA => ("Monsun", "Der Regen zieht mit Thalira und ist 20 % größer.");
        public override (string Name, string Description) MasteryB => ("Platzregen", "Jeder Regenschub schlägt zusätzlich mit sechsfachem Schaden auf einen Gegner ein.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats
            {
                Damage = Lv(l, 3f, 1f), Cooldown = Lv(l, 6f, -0.2f), Radius = Lv(l, 130f, 8f), Duration = Lv(l, 4f, 0.3f),
                Extra = Lv(l, 0.15f, 0.02f),
            };
            if (m == 1) s.Radius *= 1.2f;
            return s;
        }

        protected override bool Trigger()
        {
            var target = Targeting.Random(Pos, 450f);
            if (target == null) return false;
            var s = S;
            var rain = new SkillZone
            {
                Owner = Owner, GlobalPosition = Mastery == 1 ? Pos : target.GlobalPosition, Follow = Mastery == 1 ? Owner : null,
                Radius = Area(s.Radius), Duration = Dur(s.Duration), TickInterval = 0.5f, Color = new Color(0.5f, 0.7f, 0.95f),
            };
            rain.OnTick = (z, list) =>
            {
                foreach (var e in list)
                {
                    e.ApplyVulnerability(1f + s.Extra, 1f);
                    Hit(e, s.Damage);
                }
                if (Mastery == 2 && list.Count > 0)
                {
                    var struck = list[GD.RandRange(0, list.Count - 1)];
                    Hit(struck, s.Damage * 6f);
                    GameWorld.AddToWorld(Owner, AbilityEffect.Ring(struck.GlobalPosition, 30f, Col, 0.25f));
                }
            };
            Spawn(rain);
            return true;
        }
    }

    /// <summary>Passiv: Gegner lassen Heiltropfen fallen; Überheilung wird zum Schild.</summary>
    public class TraenenDerErinnerung : Ability
    {
        public override string Id             => "tha_traenen";
        public override string Name           => "Tränen der Erinnerung";
        public override string Description    => "Passiv: Gegner, die in der Nähe sterben, lassen manchmal Tränen fallen. Aufheben heilt; Überheilung wird zum Schild (bis 25 % Leben).";
        public override string ExtraLabel     => "Tropfchance";
        public override bool   ExtraIsPercent => true;
        public override (string Name, string Description) MasteryA => ("Flut der Tränen", "Doppelte Tropfchance.");
        public override (string Name, string Description) MasteryB => ("Kristalltränen", "Aufgehobene Tränen zerspringen und verletzen Gegner im Umkreis.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Extra = Lv(l, 0.08f, 0.02f) };
            if (m == 1) s.Extra *= 2f;
            if (m == 2) s.Damage = Lv(l, 20f, 5f);
            return s;
        }

        private float HealShare => Lv(Level, 0.04f, 0.005f);

        protected override bool Trigger() => false;

        public override void OnEnemyKilled(EnemyBase enemy)
        {
            if (!Alive || enemy.GlobalPosition.DistanceTo(Pos) > 500f || GD.Randf() >= S.Extra) return;
            float share  = HealShare;
            float damage = S.Damage;
            Spawn(new SkillPickup
            {
                GlobalPosition = enemy.GlobalPosition, Color = Col,
                OnPickup = (pickup, p) =>
                {
                    float overflow = p.HealWithOverflow(p.MaxHp * share);
                    if (overflow > 0f) p.AddShield(overflow, p.MaxHp * 0.25f);
                    if (Mastery == 2 && Owner != null && GodotObject.IsInstanceValid(Owner))
                        Explosion(pickup.GlobalPosition, Area(120f), damage);
                },
            });
        }
    }
}
