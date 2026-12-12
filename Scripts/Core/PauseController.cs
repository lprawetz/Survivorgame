using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Zentrale Pausensteuerung. Mehrere Systeme (Level-Up, Händler, Pause-Menü, Game Over)
    /// können unabhängig voneinander eine Pause anfordern; das Spiel läuft erst weiter,
    /// wenn alle Gründe wieder freigegeben wurden.
    ///
    /// Beispiel: ESC während der Level-Up-Auswahl öffnet das Pause-Menü; „Fortsetzen"
    /// schließt nur das Menü, die Level-Up-Auswahl hält das Spiel weiter angehalten.
    /// </summary>
    public static class PauseController
    {
        public const string LevelUp  = "level_up";
        public const string Menu     = "menu";
        public const string Shop     = "shop";
        public const string Inventory = "inventory";
        public const string GameOver = "game_over";
        public const string Cutscene = "cutscene";

        private static readonly HashSet<string> Reasons = new();

        public static bool IsPausedFor(string reason) => Reasons.Contains(reason);

        /// <summary>Frame, in dem die Pause zuletzt aufgehoben wurde.</summary>
        public static ulong LastUnpauseFrame { get; private set; }

        public static void Request(Node anyNode, string reason)
        {
            Reasons.Add(reason);
            Apply(anyNode);
        }

        public static void Release(Node anyNode, string reason)
        {
            Reasons.Remove(reason);
            Apply(anyNode);
        }

        /// <summary>Alle Pausengründe verwerfen (z. B. beim Szenenwechsel).</summary>
        public static void Reset(Node anyNode)
        {
            Reasons.Clear();
            Apply(anyNode);
        }

        private static void Apply(Node anyNode)
        {
            var tree = anyNode?.GetTree();
            if (tree == null) return;
            bool paused = Reasons.Count > 0;
            if (tree.Paused && !paused)
                LastUnpauseFrame = Engine.GetProcessFrames();
            tree.Paused = paused;
        }
    }
}
