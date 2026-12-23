using Godot;
using SurvivorGame.Characters;
using SurvivorGame.Core;
using SurvivorGame.Legendary;
using SurvivorGame.Tombs;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Fortschrittsmenü im gemeinsamen Menü-Stil: legendäre Waffen (geschmiedet bzw. Bruchstücke in der
    /// Dorftruhe der gewählten Welt), befreite Helden
    /// (mit Porträt und Extraleben) und der Stand der Ritual-Questreihe. B/Escape = Zurück.
    /// </summary>
    public partial class ProgressMenu : Control
    {
        private GridContainer _weaponGrid;
        private GridContainer _heroGrid;
        private Label         _infoName;
        private Label         _infoDescription;
        private SaveSystem    _save;
        private Button        _firstEntry;

        public override void _Ready()
        {
            _weaponGrid      = GetNode<GridContainer>("Content/VBox/WeaponGrid");
            _heroGrid        = GetNode<GridContainer>("Content/VBox/HeroGrid");
            _infoName        = GetNode<Label>("InfoPanel/VBox/SetName");
            _infoDescription = GetNode<Label>("InfoPanel/VBox/SetDescription");
            _save            = GetNode<SaveSystem>("/root/SaveSystem");

            MenuStyle.Apply(this, MenuBackground.Layout.Dimmed);
            MenuStyle.StyleTitle(GetNode<Label>("Title"), 40);
            _infoName.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
            foreach (var header in new[] { "Content/VBox/WeaponsHeader", "Content/VBox/HeroesHeader" })
                GetNode<Label>(header).AddThemeColorOverride("font_color", MenuStyle.Accent);

            // Ritual-Questreihe als Rauten-Anzeige: ◆◆◇ 2/3
            int ritual = _save.RitualQuestProgress;
            var ritualLabel = GetNode<Label>("Ritual");
            ritualLabel.Text = $"Ritual-Questreihe   {new string('◆', ritual)}{new string('◇', 3 - ritual)}   {ritual}/3";
            ritualLabel.AddThemeColorOverride("font_color", new Color(MenuStyle.Accent, 0.9f));

            var back = GetNode<Button>("BackButton");
            back.Pressed      += OnBackPressed;
            back.MouseEntered += () => back.GrabFocus();

            BuildEntries();

            // Startfokus auf den ersten Eintrag (Gamepad), damit sofort Details sichtbar sind
            (_firstEntry ?? back).CallDeferred(Control.MethodName.GrabFocus);
        }

        private void BuildEntries()
        {
            foreach (var weapon in LegendaryCatalog.Weapons)
            {
                var w = weapon;
                bool forged = _save.HasWeapon(w.Id);
                int  found  = 0;
                foreach (var f in w.Fragments) if (_save.ChestContains(f.Id)) found++;
                // Geschmiedet: Haken; sonst gefüllte und leere Rauten für die drei Bruchstücke
                string status = forged ? "geschmiedet ✓" : new string('◆', found) + new string('◇', w.Fragments.Length - found);
                AddEntry(_weaponGrid, new Vector2(260, 56), $"{w.Name}\n{status}", forged || found > 0,
                    ResourceLoader.Exists(w.IconPath) ? GD.Load<Texture2D>(w.IconPath) : null, w.Accent,
                    () => ShowInfo(w.FullName, WeaponInfo(w, forged)), pixelArt: true);
            }

            foreach (var (id, data) in CharacterDatabase.All)
            {
                bool unlocked = _save.IsCharacterUnlocked(id);
                int  lives    = _save.GetExtraLives(id);
                Texture2D portrait = unlocked && ResourceLoader.Exists(data.PortraitPath)
                    ? GD.Load<Texture2D>(data.PortraitPath) : null;
                int memories = _save.GetMemories(id);
                string heroId = id;
                AddEntry(_heroGrid, new Vector2(156, 56),
                    unlocked ? id : "???",
                    unlocked, portrait, TombSite.ElementColor(data.Element),
                    () => ShowInfo(
                        unlocked ? $"{data.DisplayName} – {data.Element.ToGerman()}" : "Verschollener Held",
                        unlocked
                            ? (id == SaveSystem.MainCharacterId
                                ? data.Role
                                : $"{data.Role} · Extraleben: {lives}")
                              + $"\nErinnerungen: {memories} · A / Klick öffnet den Skilltree"
                            : "Liegt in einem Grab der Helden und muss befreit werden."),
                    onPress: unlocked ? () =>
                    {
                        SkillTreeMenu.CharacterId = heroId;
                        GetTree().ChangeSceneToFile("res://Scenes/UI/SkillTreeMenu.tscn");
                    } : null);
            }
        }

        /// <summary>Geschmiedet: Träger und neue Startattacke. Sonst: je Bruchstück, ob es in der Truhe liegt oder wo man sucht.</summary>
        private string WeaponInfo(Weapon w, bool forged)
        {
            string hero = CharacterDatabase.All.TryGetValue(w.CharacterId, out var c) ? c.DisplayName : w.CharacterId;
            if (forged)
                return $"Waffe von {hero}{(_save.GetEquippedWeapon(w.CharacterId) == w.Id ? "  ·  ausgerüstet" : "")}\n" +
                       $"{w.StarterName}: {w.StarterDescription}";
            var lines = new System.Collections.Generic.List<string>();
            foreach (var f in w.Fragments)
                lines.Add(_save.ChestContains(f.Id) ? $"◆ {f.Name} – in der Dorftruhe" : $"◇ {f.Name} – {f.Source}");
            return $"Waffe von {hero}\n" + string.Join("\n", lines);
        }

        private void AddEntry(GridContainer grid, Vector2 size, string text, bool unlocked,
                              Texture2D icon, Color accent, System.Action onSelect, bool pixelArt = false,
                              System.Action onPress = null)
        {
            var btn = new Button
            {
                Text              = text,
                CustomMinimumSize = size,
                ClipText          = true,
                Icon              = icon,
                ExpandIcon        = icon != null,
                Alignment         = icon != null ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                TextureFilter     = pixelArt ? TextureFilterEnum.Nearest : TextureFilterEnum.LinearWithMipmaps,
            };
            if (icon != null)
            {
                btn.AddThemeConstantOverride("icon_max_width", 36);
                btn.AddThemeConstantOverride("h_separation", 6);
                btn.AddThemeFontSizeOverride("font_size", 16);
            }

            if (unlocked)
            {
                // Farbiger Akzentstreifen links (Set: türkis, Held: Elementfarbe)
                foreach (var state in new[] { "normal", "hover", "pressed", "focus" })
                {
                    if (MenuStyle.Theme.GetStylebox(state, "Button").Duplicate() is StyleBoxFlat box)
                    {
                        box.BorderColor = state == "normal" ? new Color(accent, 0.75f) : accent;
                        if (icon != null) { box.ContentMarginLeft = 10; box.ContentMarginRight = 8; }
                        btn.AddThemeStyleboxOverride(state, box);
                    }
                }
            }
            else
            {
                btn.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.4f));
                btn.AddThemeStyleboxOverride("normal", MenuStyle.Theme.GetStylebox("disabled", "Button"));
                // Unentdeckt: Icon nur als dunkle Silhouette
                foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color" })
                    btn.AddThemeColorOverride(state, new Color(0f, 0f, 0f, 0.7f));
            }

            btn.Pressed      += onPress ?? onSelect;
            btn.FocusEntered += onSelect;
            btn.MouseEntered += () => btn.GrabFocus();
            grid.AddChild(btn);
            _firstEntry ??= btn;
        }

        private void ShowInfo(string name, string description)
        {
            _infoName.Text        = name;
            _infoDescription.Text = description;
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (@event.IsActionPressed("ui_cancel"))
            {
                GetViewport().SetInputAsHandled();
                OnBackPressed();
            }
        }

        private void OnBackPressed()
        {
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }
    }
}
