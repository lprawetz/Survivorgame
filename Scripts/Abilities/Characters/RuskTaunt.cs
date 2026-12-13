using Godot;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Rusk fordert die Gegner heraus: Alle im Umkreis müssen ihn eine Weile angreifen (Spott),
    /// auch solche, die noch gar nicht auf die Gruppe aufmerksam waren. Solange der Spott wirkt,
    /// hält Rusk mehr aus. Meisterschaft „Ruf des Berges“ zieht die Aggro aller gespawnten Gegner
    /// der Karte – außer Champions, Endboss, Legendären Gegnern und Jagdzielen.
    /// </summary>
    public class Herausforderung : Ability
    {
        public override string     Id          => "rusk_herausforderung";
        public override string     Name        => "Herausforderung";
        public override string     Description => "Rusk brüllt die Gegner im Umkreis an: Sie müssen ihn angreifen (Spott). Solange der Spott wirkt, erhält Rusk +15 % Schadensreduktion.";
        public override DamageKind Kind        => DamageKind.Physical;
        public override (string Name, string Description) MasteryA => ("Felsenstimme", "50 % größerer Umkreis. Verspottete Gegner erleiden 15 % mehr Schaden.");
        public override (string Name, string Description) MasteryB => ("Ruf des Berges", "Zieht die Aggro aller gespawnten Gegner der Karte (außer Champions, Bossen und Legendären Gegnern). Spott 6 s, Abklingzeit ×2,5.");

        public const float ReductionWhileTaunting = 0.15f;

        private float _active;

        public override AbilityStats GetStats(int l, int m)
        {
            var s = new AbilityStats { Cooldown = Lv(l, 10f, -0.4f), Radius = Lv(l, 200f, 15f), Duration = Lv(l, 3f, 0.25f) };
            if (m == 1) s.Radius *= 1.5f;
            if (m == 2) { s.Cooldown *= 2.5f; s.Duration = 6f; }
            return s;
        }

        public override float DamageReductionBonus => _active > 0f ? ReductionWhileTaunting : 0f;

        public override void Update(float dt)
        {
            base.Update(dt);
            if (_active > 0f) _active -= dt;
        }

        /// <summary>Darf „Ruf des Berges“ diesen Gegner rufen?</summary>
        private static bool CanCall(EnemyBase e) =>
            Targeting.Valid(e) && !e.IsBoss && !e.IsElite && !e.Stationary
            && !e.IsInGroup("legendary_foe") && !e.IsInGroup("hunt_target");

        protected override bool Trigger()
        {
            var s = S;
            float duration = Dur(s.Duration);
            int taunted = 0;

            if (Mastery == 2)
            {
                foreach (var e in EnemyBase.Active.ToArray())
                    if (CanCall(e)) { e.Taunt(Owner, duration); taunted++; }
                if (taunted == 0) return false;
                Spawn(AbilityEffect.Ring(Pos, 900f, Col, 1.2f));
            }
            else
            {
                float r = Area(s.Radius);
                foreach (var e in Targeting.EnemiesInRadius(Pos, r))
                {
                    if (e.Stationary) continue;
                    e.Taunt(Owner, duration);
                    if (Mastery == 1) e.ApplyVulnerability(1.15f, duration);
                    taunted++;
                }
                if (taunted == 0) return false;
                Spawn(AbilityEffect.Ring(Pos, r, Col, 0.6f));
            }
            _active = duration;
            FloatingText.Spawn(Owner, Pos + new Vector2(0, -60), Mastery == 2 ? "Ruf des Berges!" : "Herausforderung!", Col);
            return true;
        }
    }
}
