using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    // ═══ Esmeralda – Feuer, magisch: Flächenkontrolle und Brand („alles brennt") ═══

    /// <summary>Startattacke: zielsuchender Feuerball mit kleinem Einschlag und Brand-Stapel.</summary>
    public class Feuerball : Ability
    {
        public override string Id          => "esm_feuerball";
        public override bool       FiresProjectiles => true;
        public override string Name        => "Feuerball";
        public override string Description => "Zielsuchender Feuerball auf den nächsten Gegner. Kleiner Einschlag, setzt einen Brand-Stapel.";
        public override bool   IsStarter   => true;
        public override (string Name, string Description) MasteryA => ("Sonnenkugel", "Ein einzelner riesiger Feuerball: 2,5× Schaden, großer Einschlag, 3 Brand-Stapel.");
        public override (string Name, string Description) MasteryB => ("Funkenschwarm", "+3 kleine, stark zielsuchende Feuerbälle mit 60 % Schaden.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats
            {
                Damage = Lv(l, 12f, 3f), Cooldown = Lv(l, 1.0f, -0.05f),
                Count  = 1 + (l >= 3 ? 1 : 0) + (l >= 6 ? 1 : 0), Radius = Lv(l, 30f, 4f),
            };
            if (m == 1) { s.Count = 1; s.Damage *= 2.5f; s.Radius *= 2.5f; }
            if (m == 2) { s.Count += 3; s.Damage *= 0.6f; }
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
                    Range = 600f, Radius = Mastery == 1 ? 16f : 8f, Color = Col, Shape = ProjectileShape.Flame,
                    HomingTarget = target, HomingTurn = Mastery == 2 ? 12f : 4f,
                    OnHit = (p, e) =>
                    {
                        Hit(e, s.Damage);
                        Burn(e, Mastery == 1 ? 3 : 1);
                        foreach (var o in Targeting.EnemiesInRadius(e.GlobalPosition, Area(s.Radius)))
                            if (o != e) Hit(o, s.Damage * 0.5f);
                        if (e.IsDead && Owner.Tree.Has("ks:funkenspalter")) SplitSparks(e.GlobalPosition, s.Damage * 0.5f);
                    },
                });
            }
            return true;
        }

        /// <summary>Skilltree „Funkenspalter“: 2 zielsuchende Funken vom getöteten Gegner aus.</summary>
        private void SplitSparks(Vector2 from, float damage)
        {
            for (int i = 0; i < 2; i++)
            {
                var target = Targeting.Random(from, 260f);
                if (target == null) return;
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = from, Direction = (target.GlobalPosition - from).Normalized(),
                    Speed = 420f, Range = 320f, Radius = 5f, Color = Col, Shape = ProjectileShape.Flame,
                    HomingTarget = target, HomingTurn = 10f,
                    OnHit = (p, e) => { Hit(e, damage); Burn(e, 1); },
                });
            }
        }
    }

    /// <summary>Feuerbälle schlagen auf zufälligen Gegnern ein und hinterlassen brennenden Boden.</summary>
    public class Funkenregen : Ability
    {
        public override string Id          => "esm_funkenregen";
        public override string Name        => "Funkenregen";
        public override string Description => "Feuerbälle schlagen auf zufälligen Gegnern in der Nähe ein und hinterlassen kurz brennenden Boden.";
        public override (string Name, string Description) MasteryA => ("Meteor", "Ein einziger Meteor: 5× Schaden, riesiger Einschlag mit Rückstoß.");
        public override (string Name, string Description) MasteryB => ("Glutsturm", "Doppelt so viele Einschläge mit 60 % Schaden, 30 % kürzere Abklingzeit.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats
            {
                Damage = Lv(l, 14f, 4f), Cooldown = Lv(l, 3.0f, -0.1f), Count = 2 + l / 2,
                Radius = Lv(l, 55f, 4f), Duration = Lv(l, 2f, 0.2f),
            };
            if (m == 1) { s.Count = 1; s.Damage *= 5f; s.Radius *= 2.2f; }
            if (m == 2) { s.Count *= 2; s.Damage *= 0.6f; s.Cooldown *= 0.7f; }
            return s;
        }

        protected override bool Trigger()
        {
            var enemies = Targeting.EnemiesInRadius(Pos, 520f);
            if (enemies.Count == 0) return false;
            var s = S;
            int n = N(s.Count);
            for (int i = 0; i < n; i++)
            {
                Vector2 at = enemies[GD.RandRange(0, enemies.Count - 1)].GlobalPosition +
                             new Vector2((float)GD.RandRange(-30, 30), (float)GD.RandRange(-30, 30));
                float radius = Area(s.Radius);
                var warn = new SkillZone
                {
                    Owner = Owner, GlobalPosition = at, Radius = radius, Duration = 0.35f + i * 0.06f,
                    Color = Col, Subtle = true,
                };
                warn.OnEnd = _ =>
                {
                    Explosion(at, radius, s.Damage, Mastery == 1 ? 350f : 0f);
                    var ground = new SkillZone
                    {
                        Owner = Owner, GlobalPosition = at, Radius = radius * 0.8f, Duration = Dur(s.Duration),
                        TickInterval = 0.5f, Color = new Color(1f, 0.3f, 0.05f),
                    };
                    ground.OnTick = (z, list) => { foreach (var e in list) Burn(e, 1); };
                    Spawn(ground);
                };
                Spawn(warn);
            }
            return true;
        }
    }

    /// <summary>Flammenkugeln kreisen dauerhaft um Esmeralda.</summary>
    public class Kronenflammen : Ability
    {
        public override string Id          => "esm_kronenflammen";
        public override bool   FiresProjectiles => true; // Ausdauer: zusätzliche Flammen auf der Bahn
        public override string Name        => "Kronenflammen";
        public override string Description => "Flammenkugeln kreisen um Esmeralda, verbrennen Gegner bei Berührung und setzen Brand-Stapel.";
        public override string ExtraLabel  => "Drehtempo";
        public override (string Name, string Description) MasteryA => ("Sonnenkrone", "+2 Flammen auf einer weiten Bahn.");
        public override (string Name, string Description) MasteryB => ("Flammenwirbel", "Die Bahn pulsiert nach außen und innen, 50 % mehr Schaden.");

        private readonly List<SkillProjectile> _orbs = new();
        private float _angle;
        private int   _builtCount = -1;

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats
            {
                Damage = Lv(l, 8f, 2.5f), Count = 2 + (l + 1) / 3, Radius = Lv(l, 85f, 3f), Extra = Lv(l, 2.4f, 0.15f),
            };
            if (m == 1) { s.Count += 2; s.Radius *= 1.6f; }
            if (m == 2) { s.Damage *= 1.5f; }
            return s;
        }

        protected override bool Trigger() => true;

        public override void Update(float dt)
        {
            var s = S;
            _angle += s.Extra * dt;
            // Neue Zusatzgeschosse (Ausdauer) oder Skilltree-Boni: Bahn mit neuer Anzahl aufbauen
            if (_builtCount >= 0 && N(s.Count) != _builtCount) Rebuild();
        }

        public override void Rebuild()
        {
            Detach();
            int n = N(S.Count);
            _builtCount = n;
            for (int i = 0; i < n; i++)
            {
                int index = i;
                var orb = new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Radius = 10f, Color = Col, Shape = ProjectileShape.Orb,
                    Pierce = -1, RehitInterval = 0.5f,
                    OnHit = (p, e) => { if (Alive) { Hit(e, S.Damage); Burn(e, 1); } },
                };
                orb.Mover = (p, dt) =>
                {
                    if (Owner == null || !GodotObject.IsInstanceValid(Owner)) return false;
                    var s = S;
                    float r = Area(s.Radius);
                    if (Mastery == 2) r *= 0.7f + 0.55f * (0.5f + 0.5f * Mathf.Sin(_angle * 0.8f));
                    p.GlobalPosition = Owner.GlobalPosition + Vector2.FromAngle(_angle + Mathf.Tau * index / n) * r;
                    p.Visible = Alive;
                    return true;
                };
                _orbs.Add(orb);
                Spawn(orb);
            }
        }

        public override void Detach()
        {
            foreach (var o in _orbs) if (GodotObject.IsInstanceValid(o)) o.QueueFree();
            _orbs.Clear();
            _builtCount = -1;
        }
    }

    /// <summary>Durchschlagende Feder, die wie ein Bumerang zurückkehrt.</summary>
    public class Phoenixfeder : Ability
    {
        public override string Id          => "esm_phoenixfeder";
        public override bool       FiresProjectiles => true;
        public override string Name        => "Phönixfeder";
        public override string Description => "Eine brennende Feder durchschlägt alle Gegner und kehrt wie ein Bumerang zurück.";
        public override (string Name, string Description) MasteryA => ("Phönix", "Doppelt so große Feder. Bei der Rückkehr heilt sie 1 % max. Leben je getroffenem Gegner (max. 6 %).");
        public override (string Name, string Description) MasteryB => ("Federsturm", "+3 Federn in alle Richtungen, je 70 % Schaden.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats
            {
                Damage = Lv(l, 16f, 4f), Cooldown = Lv(l, 2.2f, -0.08f), Count = 1 + l / 4, Radius = Lv(l, 380f, 10f),
            };
            if (m == 2) { s.Count += 3; s.Damage *= 0.7f; }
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
                Vector2 dir = Mastery == 2
                    ? baseDir.Rotated(Mathf.Tau * i / n)
                    : baseDir.Rotated(n > 1 ? Mathf.DegToRad((i - (n - 1) / 2f) * 20f) : 0f);
                int hits = 0;
                Spawn(new SkillProjectile
                {
                    Owner = Owner, GlobalPosition = Pos, Direction = dir, Speed = 430f, Range = Area(s.Radius),
                    Radius = Mastery == 1 ? 20f : 10f, Color = Col, Shape = ProjectileShape.Feather,
                    Pierce = -1, Boomerang = true,
                    OnHit  = (p, e) => { Hit(e, s.Damage); Burn(e, 1); hits++; },
                    OnReturn = p =>
                    {
                        if (Mastery == 1 && Alive) Owner.Heal(Owner.MaxHp * Mathf.Min(0.06f, 0.01f * hits));
                    },
                });
            }
            return true;
        }
    }

    /// <summary>Feuerkegel in Zielrichtung (rechter Stick, sonst Laufrichtung).</summary>
    public class Flammenatem : Ability
    {
        public override string Id          => "esm_flammenatem";
        public override string Name        => "Flammenatem";
        public override string Description => "Ein Feuerkegel in Blickrichtung (rechter Stick zielt) trifft mehrmals und setzt Brand-Stapel.";
        public override (string Name, string Description) MasteryA => ("Drachenatem", "Schmaler, 60 % längerer Kegel mit 60 % mehr Schaden.");
        public override (string Name, string Description) MasteryB => ("Feuerwirbel", "Die Flammen umhüllen Esmeralda in alle Richtungen.");

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 7f, 2f), Cooldown = Lv(l, 2.5f, -0.08f), Radius = Lv(l, 170f, 8f), Duration = 0.6f };
            if (m == 1) { s.Radius *= 1.6f; s.Damage *= 1.6f; }
            return s;
        }

        protected override bool Trigger()
        {
            var s = S;
            float length = Area(s.Radius);
            if (Targeting.Nearest(Pos, length + 40f) == null) return false;
            var zone = new SkillZone
            {
                Owner = Owner, Follow = Owner, Duration = s.Duration, TickInterval = 0.2f, Color = Col, AboveEntities = true,
                Shape = Mastery == 2 ? ZoneShape.Circle : ZoneShape.Cone,
                Radius = Mastery == 2 ? length * 0.8f : length,
                HalfAngle = Mastery == 1 ? 0.26f : 0.45f, Direction = AimDir,
            };
            zone.OnUpdate = (z, dt) => z.Direction = AimDir;
            zone.OnTick   = (z, list) => { foreach (var e in list) { Hit(e, s.Damage); Burn(e, 1); } };
            Spawn(zone);
            return true;
        }
    }

    /// <summary>Glutsamen am Boden explodieren, wenn ein Gegner darauf tritt.</summary>
    public class Glutsaat : Ability
    {
        public override string Id          => "esm_glutsaat";
        public override string Name        => "Glutsaat";
        public override string Description => "Streut Glutsamen um Esmeralda. Tritt ein Gegner darauf, explodieren sie und setzen 2 Brand-Stapel.";
        public override (string Name, string Description) MasteryA => ("Vulkansaat", "Explosionen hinterlassen 3 s lang Magma.");
        public override (string Name, string Description) MasteryB => ("Streufeuer", "+2 Samen, die direkt unter Gegner geworfen werden (80 % Schaden).");

        private readonly List<SkillZone> _seeds = new();

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats
            {
                Damage = Lv(l, 22f, 6f), Cooldown = Lv(l, 3.5f, -0.1f), Count = 2 + l / 3, Radius = Lv(l, 70f, 4f), Duration = 8f,
            };
            if (m == 2) { s.Count += 2; s.Damage *= 0.8f; }
            return s;
        }

        protected override bool Trigger()
        {
            _seeds.RemoveAll(z => !GodotObject.IsInstanceValid(z));
            var s = S;
            int n = N(s.Count);
            for (int i = 0; i < n && _seeds.Count < 14; i++)
            {
                Vector2 at = Pos + Vector2.FromAngle((float)GD.RandRange(0, Mathf.Tau)) * (float)GD.RandRange(50, 160);
                if (Mastery == 2 && Targeting.Random(Pos, 400f) is EnemyBase target) at = target.GlobalPosition;
                float radius = Area(s.Radius);
                var seed = new SkillZone
                {
                    Owner = Owner, GlobalPosition = at, Radius = 26f, Duration = Dur(s.Duration), TriggerOnEnter = true,
                    Color = new Color(1f, 0.35f, 0.1f), Subtle = true,
                };
                seed.OnTrigger = z =>
                {
                    Explosion(at, radius, s.Damage);
                    foreach (var e in Targeting.EnemiesInRadius(at, radius)) Burn(e, 2);
                    if (Mastery == 1)
                    {
                        var magma = new SkillZone
                        {
                            Owner = Owner, GlobalPosition = at, Radius = radius * 0.8f, Duration = 3f, TickInterval = 0.5f,
                            Color = new Color(1f, 0.25f, 0.05f),
                        };
                        magma.OnTick = (mz, list) => HitAll(list, s.Damage * 0.2f);
                        Spawn(magma);
                    }
                };
                _seeds.Add(seed);
                Spawn(seed);
            }
            return true;
        }
    }

    /// <summary>Aura, die Brand verteilt; jeder brennende Gegner in der Nähe stärkt alle Fähigkeiten.</summary>
    public class ErbeDerAsche : Ability
    {
        public override string Id             => "esm_erbe";
        public override string Name           => "Erbe der Asche";
        public override string Description    => "Aura setzt jede Sekunde Brand auf Gegner in der Nähe. Jeder brennende Gegner im Umkreis stärkt alle Fähigkeiten (max. +25 %).";
        public override string ExtraLabel     => "Bonus je brennendem Gegner";
        public override bool   ExtraIsPercent => true;
        public override (string Name, string Description) MasteryA => ("Aschenkrone", "Aura 50 % größer.");
        public override (string Name, string Description) MasteryB => ("Fegefeuer", "2 Brand-Stapel pro Sekunde, Bonus bis +40 %.");

        private SkillZone _aura;
        private float _bonus;
        private float _bonusTimer;

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Damage = Lv(l, 2f, 0.5f), Cooldown = 1f, Radius = Lv(l, 120f, 8f), Extra = Lv(l, 0.01f, 0.0025f) };
            if (m == 1) s.Radius *= 1.5f;
            return s;
        }

        public override float DamageBonus => _bonus;

        public override void Update(float dt)
        {
            base.Update(dt);
            if (_aura != null && GodotObject.IsInstanceValid(_aura)) _aura.Radius = Area(S.Radius);
            _bonusTimer -= dt;
            if (_bonusTimer > 0f || Owner == null) return;
            _bonusTimer = 0.25f;
            int burning = 0;
            foreach (var e in Targeting.EnemiesInRadius(Pos, 400f)) if (e.IsBurning) burning++;
            _bonus = Mathf.Min(Mastery == 2 ? 0.4f : 0.25f, burning * S.Extra);
        }

        protected override bool Trigger()
        {
            var s = S;
            foreach (var e in Targeting.EnemiesInRadius(Pos, Area(s.Radius)))
                Burn(e, Mastery == 2 ? 2 : 1, s.Damage);
            return true;
        }

        public override void Rebuild()
        {
            if (_aura != null && GodotObject.IsInstanceValid(_aura)) return;
            _aura = new SkillZone
            {
                Owner = Owner, Follow = Owner, Duration = -1f, Radius = Area(S.Radius), Subtle = true,
                Color = new Color(1f, 0.4f, 0.1f),
            };
            Spawn(_aura);
        }

        public override void Detach()
        {
            if (_aura != null && GodotObject.IsInstanceValid(_aura)) _aura.QueueFree();
            _aura = null;
            _bonus = 0f;
        }
    }
}
