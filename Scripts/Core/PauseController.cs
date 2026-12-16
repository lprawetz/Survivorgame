using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Zentrale Pausensteuerung.
    ///
    /// Globale Gründe (Pausenmenü, Game Over, Zwischensequenz) halten das Spiel immer an.
    /// Spieler-Menüs (Level-Up, Händler, Dorf, Inventar) zählen pro Spieler: Die Zeit steht nur,
    /// solange <b>alle</b> Spieler in einem Menü sind. Verlässt einer sein Menü, läuft sie weiter –
    /// wer dann noch im Menü ist, folgt ihm (Player.FollowLeader) und steuert nicht selbst.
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
        /// <summary>Gruppenmenü in der Wildnis (UI.GroupMenu): steht, bis ALLE ihr Fenster geschlossen haben.</summary>
        public const string Group    = "group_menu";
        public const string GameOver = "game_over";
        public const string Cutscene = "cutscene";
        /// <summary>Weltkarte in der Runde (UI.WorldMapScreen).</summary>
        public const string Map      = "world_map";

        private static readonly HashSet<string> Reasons = new();
        private static readonly Dictionary<int, HashSet<string>> PlayerMenus = new();
        private static readonly Dictionary<int, ulong> LeftMenuFrame = new();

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

        // ─── Spieler-Menüs ────────────────────────────────────────────────

        /// <summary>Ein Spieler betritt bzw. verlässt ein Menü (source z. B. <see cref="Shop"/>).</summary>
        public static void SetInMenu(Node anyNode, int playerIndex, string source, bool inMenu)
        {
            if (inMenu)
            {
                if (!PlayerMenus.TryGetValue(playerIndex, out var set)) PlayerMenus[playerIndex] = set = new HashSet<string>();
                set.Add(source);
            }
            else if (PlayerMenus.TryGetValue(playerIndex, out var set) && set.Remove(source) && set.Count == 0)
            {
                PlayerMenus.Remove(playerIndex);
                LeftMenuFrame[playerIndex] = Engine.GetProcessFrames();
            }
            Apply(anyNode);
        }

        /// <summary>Ist dieser Spieler gerade in irgendeinem Menü?</summary>
        public static bool IsInMenu(int playerIndex) => PlayerMenus.ContainsKey(playerIndex);

        public static bool IsInMenu(int playerIndex, string source) =>
            PlayerMenus.TryGetValue(playerIndex, out var set) && set.Contains(source);

        /// <summary>Hat der Spieler gerade (diesen oder letzten Frame) ein Menü verlassen? (Taste nicht doppelt werten)</summary>
        public static bool JustLeftMenu(int playerIndex) =>
            LeftMenuFrame.TryGetValue(playerIndex, out var f) && Engine.GetProcessFrames() <= f + 1;

        /// <summary>Spielerzahl hat sich geändert o. Ä.: Pausenzustand neu bestimmen.</summary>
        public static void Refresh(Node anyNode) => Apply(anyNode);

        /// <summary>Alle Pausengründe verwerfen (z. B. beim Szenenwechsel).</summary>
        public static void Reset(Node anyNode)
        {
            Reasons.Clear();
            PlayerMenus.Clear();
            LeftMenuFrame.Clear();
            Apply(anyNode);
        }

        private static bool AllPlayersInMenu(SceneTree tree)
        {
            if (PlayerMenus.Count == 0) return false;
            int players = 0;
            foreach (Node n in tree.GetNodesInGroup("player"))
            {
                if (n is not Player p || !GodotObject.IsInstanceValid(p)) continue;
                players++;
                if (!PlayerMenus.ContainsKey(p.PlayerIndex)) return false;
            }
            return players > 0;
        }

        private static void Apply(Node anyNode)
        {
            var tree = anyNode?.GetTree();
            if (tree == null) return;
            bool paused = Reasons.Count > 0 || AllPlayersInMenu(tree);
            if (tree.Paused && !paused)
                LastUnpauseFrame = Engine.GetProcessFrames();
            tree.Paused = paused;
        }
    }
}
