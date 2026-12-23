using Godot;
using SurvivorGame.Characters;

namespace SurvivorGame.Combat
{
    /// <summary>Element eines Treffers. None = neutral (löst keine Reaktion aus).</summary>
    public enum DamageElement { None, Fire, Earth, Water, Wind, Death }

    /// <summary>
    /// Element-Reaktionen: Jeder Treffer mit einem Element hinterlässt am Gegner für kurze Zeit
    /// ein Mal (Wasser = „nass", 4 s; sonst 3 s). Trifft ein ANDERES Element auf ein Mal,
    /// entsteht eine Reaktion und das Mal wird verbraucht:
    ///
    ///   Feuer + Wasser  → Dampf        Gegner verfehlen 4 s lang oft (50 %), Treffer +25 %
    ///   Feuer + Erde    → Magma        brennender Boden für 3 s
    ///   Feuer + Wind    → Flächenbrand Brand springt auf bis zu 3 Nachbarn über
    ///   Wasser + Erde   → Schlamm      70 % langsamer für 3 s
    ///   Wasser + Wind   → Frost        fast eingefroren (90 % langsamer) für 1,5 s, Treffer +15 %
    ///   Erde + Wind     → Sandsturm    Druckwelle trifft Gegner in der Nähe und stößt sie weg
    ///   Tod + beliebig  → Verdammnis   6 s: stirbt der Gegner, gibt er 50 % mehr EP
    ///                                  (und Morvaine zusätzliche Seelen)
    ///
    /// Solo entstehen Reaktionen über die Set-Fähigkeiten (die ebenfalls Elemente haben),
    /// im Coop zwischen den Elementen der Mitspieler.
    /// </summary>
    public static class ElementReactions
    {
        public const float MarkerDuration      = 3f;
        public const float WetMarkerDuration   = 4f;
        public const float ReactionCooldown    = 0.8f; // je Gegner

        public static DamageElement FromCharacter(CharacterElement element) => element switch
        {
            CharacterElement.Fire  => DamageElement.Fire,
            CharacterElement.Earth => DamageElement.Earth,
            CharacterElement.Water => DamageElement.Water,
            CharacterElement.Wind  => DamageElement.Wind,
            CharacterElement.Death => DamageElement.Death,
            _                      => DamageElement.None,
        };

        public static Color ElementColor(DamageElement element) => element switch
        {
            DamageElement.Fire  => new Color(1.0f, 0.45f, 0.12f),
            DamageElement.Earth => new Color(0.78f, 0.6f, 0.32f),
            DamageElement.Water => new Color(0.3f, 0.7f, 1.0f),
            DamageElement.Wind  => new Color(0.75f, 0.98f, 0.88f),
            DamageElement.Death => new Color(0.68f, 0.45f, 1.0f),
            _                   => Colors.White,
        };

        /// <summary>
        /// Wird von EnemyBase.TakeHit aufgerufen, bevor der Schaden verrechnet wird.
        /// Darf den Schaden verändern.
        /// </summary>
        public static void Process(EnemyBase enemy, DamageElement element, Player source, ref float damage)
        {
            if (element == DamageElement.None) return;

            if (enemy.CanReact)
            {
                // Tod reagiert mit jedem anderen Element – in beide Richtungen
                if (element == DamageElement.Death)
                {
                    if (enemy.HasAnyMarkerExcept(DamageElement.Death))
                        Doom(enemy);
                }
                else if (enemy.HasMarker(DamageElement.Death))
                {
                    enemy.ConsumeMarker(DamageElement.Death);
                    Doom(enemy);
                }
                else
                {
                    foreach (var other in new[] { DamageElement.Fire, DamageElement.Earth, DamageElement.Water, DamageElement.Wind })
                    {
                        if (other == element || !enemy.HasMarker(other)) continue;
                        enemy.ConsumeMarker(other);
                        React(enemy, element, other, source, ref damage);
                        break;
                    }
                }
            }

            enemy.SetMarker(element, element == DamageElement.Water ? WetMarkerDuration : MarkerDuration);
        }

        private static bool Pair(DamageElement a, DamageElement b, DamageElement x, DamageElement y) =>
            (a == x && b == y) || (a == y && b == x);

        private static void React(EnemyBase enemy, DamageElement a, DamageElement b, Player source, ref float damage)
        {
            enemy.MarkReacted();
            Vector2 pos = enemy.GlobalPosition;

            if (Pair(a, b, DamageElement.Fire, DamageElement.Water))
            {
                enemy.ApplyBlind(4f);
                damage *= 1.25f;
                FloatingText.Spawn(enemy, pos, "Dampf!", new Color(0.9f, 0.95f, 1f));
            }
            else if (Pair(a, b, DamageElement.Fire, DamageElement.Earth))
            {
                float tick = Mathf.Max(3f, damage * 0.25f);
                var zone = new Abilities.SkillZone
                {
                    GlobalPosition = pos, Radius = 60f, Duration = 3f, TickInterval = 0.5f, FxElement = DamageElement.Fire,
                    Color = new Color(1f, 0.35f, 0.1f),
                };
                zone.OnTick = (z, enemies) =>
                {
                    foreach (var e in enemies) e.TakeHit(tick, DamageElement.None, source, DamageStats.Reactions);
                };
                GameWorld.AddToWorld(enemy, zone);
                FloatingText.Spawn(enemy, pos, "Magma!", new Color(1f, 0.5f, 0.2f));
            }
            else if (Pair(a, b, DamageElement.Fire, DamageElement.Wind))
            {
                int spread = 0;
                foreach (var e in Abilities.Targeting.EnemiesInRadius(pos, 140f))
                {
                    if (e == enemy) continue;
                    e.AddBurnStacks(2, 3f, 4f, source, DamageStats.Reactions);
                    if (++spread >= 3) break;
                }
                enemy.AddBurnStacks(1, 3f, 4f, source, DamageStats.Reactions);
                FloatingText.Spawn(enemy, pos, "Flächenbrand!", new Color(1f, 0.6f, 0.25f));
            }
            else if (Pair(a, b, DamageElement.Water, DamageElement.Earth))
            {
                enemy.ApplySlow(0.3f, 3f);
                FloatingText.Spawn(enemy, pos, "Schlamm!", new Color(0.6f, 0.5f, 0.35f));
            }
            else if (Pair(a, b, DamageElement.Water, DamageElement.Wind))
            {
                enemy.ApplySlow(0.1f, 1.5f);
                damage *= 1.15f;
                FloatingText.Spawn(enemy, pos, "Frost!", new Color(0.75f, 0.92f, 1f));
            }
            else if (Pair(a, b, DamageElement.Earth, DamageElement.Wind))
            {
                float splash = damage * 0.5f;
                foreach (var e in Abilities.Targeting.EnemiesInRadius(pos, 100f))
                {
                    if (e == enemy) continue;
                    Vector2 dir = (e.GlobalPosition - pos).Normalized();
                    e.ApplyKnockback(dir * 450f);
                    e.TakeHit(splash, DamageElement.None, source, DamageStats.Reactions);
                }
                GameWorld.AddToWorld(enemy, AbilityEffect.Ring(pos, 100f, new Color(0.85f, 0.75f, 0.5f), 0.35f));
                FloatingText.Spawn(enemy, pos, "Sandsturm!", new Color(0.9f, 0.8f, 0.5f));
            }
        }

        private static void Doom(EnemyBase enemy)
        {
            enemy.MarkReacted();
            enemy.ApplyDoom(6f);
            FloatingText.Spawn(enemy, enemy.GlobalPosition, "Verdammt!", new Color(0.75f, 0.5f, 1f));
        }
    }
}
