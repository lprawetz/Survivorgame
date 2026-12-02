using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Autoload-Singleton: Überträgt Daten zwischen Szenen (CharacterSelect → GameWorld).
    /// Hält die Spielerauswahlen (Charakter + Variante + Spieler-Slot) für die aktuelle Runde.
    /// </summary>
    public partial class GameState : Node
    {
        public static GameState Instance { get; private set; }

        /// <summary>Auswahlen aller aktiven Spieler für die laufende Runde.</summary>
        public List<PlayerSelection> PlayerSelections { get; private set; } = new()
        {
            new PlayerSelection(SaveSystem.MainCharacterId, 0, 0) // Fallback: Solo P1
        };

        public int ActivePlayerCount => PlayerSelections.Count;

        public override void _Ready()
        {
            if (Instance == null) Instance = this;
            else { QueueFree(); return; }
        }

        /// <summary>
        /// Wird von CharacterSelect aufgerufen um die Auswahl zu speichern.
        /// </summary>
        public void SetSelections(List<PlayerSelection> selections)
        {
            if (selections == null || selections.Count == 0) return;
            PlayerSelections = new List<PlayerSelection>(selections);
        }
    }
}
