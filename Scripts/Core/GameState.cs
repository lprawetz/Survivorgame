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

        /// <summary>
        /// Gesetzt, wenn ein gespeicherter Spielstand fortgesetzt wird (Hauptmenü „Fortsetzen").
        /// Die Charakterauswahl ordnet dann nur die Geräte neu zu; GameWorld wendet den Stand
        /// an und setzt das Feld danach zurück.
        /// </summary>
        public Godot.Collections.Dictionary ResumeData { get; set; }

        /// <summary>
        /// Auf dem Kartenbildschirm gewählter Startpunkt (z. B. ein entdecktes Dorf).
        /// null = zentraler Spawn. GameWorld liest ihn beim Start und setzt ihn zurück.
        /// </summary>
        public Vector2? SpawnPosition { get; set; }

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
