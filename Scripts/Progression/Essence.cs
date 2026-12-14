using Godot;
using SurvivorGame.Characters;
using SurvivorGame.Equipment;

namespace SurvivorGame.Progression
{
    /// <summary>
    /// Elementessenz: dauerhafte Währung je Charakter für die großen Skilltree-Knoten.
    ///
    /// Man bekommt sie nur am Schrein im Dorf („Ritual durchführen“): Dort wird veredeltes Material
    /// vom Element des Charakters eingetauscht. Im Skilltree kosten Kernpunkte und Schlusssteine
    /// zusätzlich zu den Erinnerungen Essenz (<see cref="SkillGraph.EssenceCostOf"/>).
    /// Gespeichert wird sie sofort (SaveSystem), sie bleibt also auch, wenn die Runde scheitert.
    /// </summary>
    public static class Essence
    {
        /// <summary>Veredeltes Material je Essenz beim Ritual.</summary>
        public const int RitualInput = 1;

        /// <summary>Essenz für einen Kernpunkt (letzter Punkt einer Kette) bzw. einen Schlussstein.</summary>
        public const int NotableCost  = 1;
        public const int KeystoneCost = 3;

        public static CharacterElement? ElementOf(string characterId) =>
            characterId != null && CharacterDatabase.All.TryGetValue(characterId, out var d) ? d.Element : null;

        public static string Name(string characterId) => ElementOf(characterId) switch
        {
            CharacterElement.Fire  => "Glutessenz",
            CharacterElement.Earth => "Steinessenz",
            CharacterElement.Water => "Gezeitenessenz",
            CharacterElement.Wind  => "Windessenz",
            CharacterElement.Death => "Seelenessenz",
            _                      => "Essenz",
        };

        /// <summary>Veredeltes Material, das am Schrein zu dieser Essenz wird.</summary>
        public static MaterialType Material(string characterId) => ElementOf(characterId) switch
        {
            CharacterElement.Fire  => MaterialType.Flammenkern,
            CharacterElement.Earth => MaterialType.Sternenstahl,
            CharacterElement.Water => MaterialType.Eisherz,
            CharacterElement.Wind  => MaterialType.Sturmglas,
            CharacterElement.Death => MaterialType.Seelenkristall,
            _                      => MaterialType.Sternenstahl,
        };

        public static Color Color(string characterId) =>
            ElementOf(characterId) is { } e ? Tombs.TombSite.ElementColor(e) : Colors.White;
    }
}
