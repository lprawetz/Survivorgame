using Godot;
using System.Collections.Generic;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Gruppenmenü in der Wildnis – Menüs verhalten sich wie das Level-Up:
    /// Öffnet ein Spieler außerhalb eines Dorfes den Händler oder sein Inventar, geht dasselbe
    /// Fenster für ALLE auf und das Spiel steht (Pausengrund <see cref="PauseController.Group"/>).
    /// Wer sein Fenster schließt, sieht an dessen Stelle „Warte auf die anderen“ (und darf sein
    /// Inventar noch einmal öffnen); erst wenn niemand mehr ein Menü offen hat, geht es weiter.
    ///
    /// Im Dorf bleibt es beim Einzelbetrieb: Jeder öffnet sein eigenes Fenster, die anderen spielen weiter.
    /// </summary>
    public partial class GroupMenu : CanvasLayer
    {
        private static GroupMenu _instance;
        private bool _active;
        private Control _root;
        private readonly Dictionary<int, Control> _cards = new();

        /// <summary>Läuft gerade ein Gruppenmenü?</summary>
        public static bool Active => _instance != null && IsInstanceValid(_instance) && _instance._active;

        /// <summary>Wildnis = der Spieler, der das Menü öffnet, steht in keinem Dorf.</summary>
        public static bool IsWilderness(Player opener) =>
            opener != null && IsInstanceValid(opener) && !Villages.Village.IsInside(opener.GlobalPosition);

        /// <summary>Gruppenmenü beginnen (die Menüs öffnet der Aufrufer für alle Spieler).</summary>
        public static void Begin(Node anyNode)
        {
            if (_instance == null || !IsInstanceValid(_instance)) return;
            _instance._active = true;
            PauseController.Request(anyNode, PauseController.Group);
        }

        public override void _EnterTree() => _instance = this;

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            Layer       = 9;
            _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = MenuStyle.Theme };
            _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            AddChild(_root);
        }

        public override void _Process(double delta)
        {
            if (!_active) { ClearCards(); return; }
            // Von außen aufgehoben (Szenenwechsel, PauseController.Reset): Sitzung beenden
            if (!PauseController.IsPausedFor(PauseController.Group)) { End(); return; }

            var players = new List<Player>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && IsInstanceValid(p)) players.Add(p);
            players.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));

            bool anyOpen = false;
            foreach (var p in players) if (PauseController.IsInMenu(p.PlayerIndex)) { anyOpen = true; break; }
            if (!anyOpen) { End(); return; }

            // Warte-Karten für alle, die fertig sind – an der Stelle ihres Fensters
            Vector2 area = _root.Size.X >= 100f && _root.Size.Y >= 100f ? _root.Size : _root.GetViewportRect().Size;
            var waiting = new HashSet<int>();
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (PauseController.IsInMenu(p.PlayerIndex)) continue;
                waiting.Add(p.PlayerIndex);
                if (!_cards.TryGetValue(p.PlayerIndex, out var card) || !IsInstanceValid(card))
                    _cards[p.PlayerIndex] = card = BuildCard(p, players.Count > 1);
                Rect2 slot = SeatHost.SlotRect(area, i, players.Count);
                Vector2 size = card.GetCombinedMinimumSize();
                card.Size = size;
                card.Position = slot.Position + (slot.Size - size) / 2f;
            }
            foreach (var idx in new List<int>(_cards.Keys))
                if (!waiting.Contains(idx)) { if (IsInstanceValid(_cards[idx])) _cards[idx].QueueFree(); _cards.Remove(idx); }
        }

        private void End()
        {
            _active = false;
            ClearCards();
            PauseController.Release(this, PauseController.Group);
        }

        private void ClearCards()
        {
            if (_cards.Count == 0) return;
            foreach (var c in _cards.Values) if (IsInstanceValid(c)) c.QueueFree();
            _cards.Clear();
        }

        private Control BuildCard(Player p, bool coop)
        {
            var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            panel.AddThemeStyleboxOverride("panel", MenuStyle.WindowBox(coop ? p.PlayerColor : MenuStyle.Accent));
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 6);
            panel.AddChild(box);

            var title = new Label { Text = coop ? $"P{p.PlayerIndex + 1} – fertig" : "Fertig", HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleTitle(title, 22);
            if (coop) title.AddThemeColorOverride("font_color", p.PlayerColor);
            box.AddChild(title);
            box.AddChild(new Label { Text = "Warte auf die anderen …", HorizontalAlignment = HorizontalAlignment.Center });

            string key = PlayerInputManager.Instance?.InventoryLabel(p.PlayerIndex);
            if (!string.IsNullOrEmpty(key))
            {
                var hint = new Label { Text = $"Inventar: {key}", HorizontalAlignment = HorizontalAlignment.Center };
                hint.AddThemeFontSizeOverride("font_size", 12);
                hint.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.6f));
                box.AddChild(hint);
            }
            _root.AddChild(panel);
            return panel;
        }
    }
}
