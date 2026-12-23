using Godot;
using SurvivorGame.Combat;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// End-Bildschirm einer Runde:
    ///   - Niederlage (alle Spieler tot): „Neuer Versuch" oder Hauptmenü.
    ///   - Sieg (Endboss besiegt): „Weiterspielen" (endlos) oder Hauptmenü.
    ///
    /// SZENEN-AUFBAU (GameOverScreen.tscn):
    ///   CanvasLayer  [Script]
    ///     Panel "Backdrop"
    ///       VBoxContainer
    ///         Label  "Title"
    ///         Button "RetryButton"
    ///         Button "MenuButton"
    /// </summary>
    public partial class GameOverScreen : CanvasLayer
    {
        private Panel  _backdrop;
        private Label  _title;
        private Button _retryButton;
        private bool   _won;
        private Label  _memories;
        private DamageSummary _damage;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            _backdrop    = GetNode<Panel>("Backdrop");
            _title       = GetNode<Label>("Backdrop/VBoxContainer/Title");
            _retryButton = GetNode<Button>("Backdrop/VBoxContainer/RetryButton");
            _backdrop.Visible = false;

            // Stil des Hauptmenüs
            MenuStyle.StyleOverlay(_backdrop, 0.8f);
            MenuStyle.StyleTitle(_title, 40);
            var box = GetNode<VBoxContainer>("Backdrop/VBoxContainer");
            var divider = MenuStyle.Divider(220f);
            box.AddChild(divider);
            box.MoveChild(divider, _title.GetIndex() + 1);
            box.OffsetLeft -= 120f; box.OffsetRight += 120f; // Platz für den Sieg-Titel

            // Verdiente Erinnerungen dieser Runde (Skilltree)
            _memories = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _memories.AddThemeColorOverride("font_color", new Color(0.78f, 0.7f, 1f));
            _memories.AddThemeFontSizeOverride("font_size", 17);
            box.AddChild(_memories);
            box.MoveChild(_memories, divider.GetIndex() + 1);
            _damage = new DamageSummary { Name = "DamageSummary" };
            _damage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
            _damage.OffsetTop = 14f;
            _backdrop.AddChild(_damage);
            foreach (var btn in new[] { _retryButton, GetNode<Button>("Backdrop/VBoxContainer/MenuButton") })
            {
                btn.AddThemeFontSizeOverride("font_size", 20);
                btn.CustomMinimumSize   = new Vector2(300f, 0f);
                btn.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
                btn.MouseEntered += () => btn.GrabFocus();
            }

            _retryButton.Pressed += OnRetry;
            GetNode<Button>("Backdrop/VBoxContainer/MenuButton").Pressed += OnMenu;
        }

        public void ConnectTo(RoundManager roundManager)
        {
            roundManager.AllPlayersDead += () => ShowScreen(false, roundManager.AfterVictory);
            roundManager.RoundWon       += () => ShowScreen(true);
        }

        private void ShowScreen(bool won, bool afterVictory = false)
        {
            _won               = won;
            GameWorld.Instance?.EndSession(); // Spielstand verwerfen – nach einem Sieg darf man nur noch in dieser Sitzung weiterspielen
            _title.Text        = won ? "Sieg! Der Endboss ist besiegt." : afterVictory ? "Runde beendet" : "Game Over";
            _title.AddThemeColorOverride("font_shadow_color",
                won || afterVictory ? new Color(MenuStyle.Accent, 0.55f) : new Color(0.85f, 0.2f, 0.2f, 0.5f));
            _retryButton.Text  = won ? "Weiterspielen" : afterVictory ? "Neue Runde" : "Neuer Versuch";
            _memories.Text     = (afterVictory ? "Der Sieg über die Gewitterschwinge zählt – niemand kehrt ins Grab der Helden zurück.\n" : "") + MemorySummary();
            _damage.Refresh();
            _backdrop.Visible  = true;
            PauseController.Request(this, PauseController.GameOver);
            _retryButton.GrabFocus();
        }

        private string MemorySummary()
        {
            var tracker = Progression.MemoryTracker.Instance;
            if (tracker == null) return "";
            var parts = new System.Collections.Generic.List<string>();
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p)
                    parts.Add($"{p.DisplayName}: +{tracker.EarnedBy(p.PlayerIndex)}");
            parts.Sort();
            return parts.Count == 0 ? "" : "Erinnerungen  ·  " + string.Join("   ", parts) + "\nIm Skilltree (Sammlung) ausgeben.";
        }

        private void OnRetry()
        {
            if (_won)
            {
                _backdrop.Visible = false;
                PauseController.Release(this, PauseController.GameOver);
                return;
            }
            PauseController.Reset(this);

            // Ist ein gewählter Nebencharakter ins Grab der Helden zurückgekehrt,
            // muss neu gewählt werden.
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            var selections = GameState.Instance?.PlayerSelections;
            if (save != null && selections != null)
                foreach (var sel in selections)
                    if (!save.IsCharacterUnlocked(sel.CharacterId))
                    {
                        GetTree().ChangeSceneToFile("res://Scenes/UI/CharacterSelect.tscn");
                        return;
                    }

            GetTree().ReloadCurrentScene();
        }

        private void OnMenu()
        {
            // Verlassen beendet die Runde endgültig (auch nach einem Sieg) – kein Fortsetzen.
            // Bruchstücke des Endbosses landen dabei automatisch in der Truhe.
            GameWorld.Instance?.SecureVictoryLoot();
            GameWorld.Instance?.EndSession();
            PauseController.Reset(this);
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }
    }
}
