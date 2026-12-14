using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Tasten-Schaltflächen und Reiter für die Spieler-Menüs (SeatHost).
    ///
    /// Aktionen wie „Schließen“ oder „Inventar“ liegen fest auf einer Taste (B, Y …) und sind mit dem
    /// Stick NICHT anwählbar – so springt die Markierung beim Durchgehen einer Liste nie unten heraus
    /// auf einen solchen Knopf. Sie zeigen ihre Taste als kleine Kappe und lassen sich mit der Maus klicken.
    /// </summary>
    public static class MenuKeys
    {
        private static readonly StringName KeyOnlyMeta = "menu_key_only";

        /// <summary>Button nur per Taste/Maus auslösbar, nicht per Stick-Navigation.</summary>
        public static T MarkKeyOnly<T>(T button) where T : BaseButton
        {
            button.SetMeta(KeyOnlyMeta, true);
            button.FocusMode = Control.FocusModeEnum.None;
            return button;
        }

        public static bool IsKeyOnly(Control c) => c.HasMeta(KeyOnlyMeta) && (bool)c.GetMeta(KeyOnlyMeta);

        /// <summary>Kleine Tastenkappe, z. B. „B“ oder „LB“.</summary>
        public static Control KeyCap(string key, int fontSize = 12)
        {
            var cap = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(MenuStyle.TextNormal, 0.12f),
                BorderColor = new Color(MenuStyle.TextNormal, 0.55f),
                ContentMarginLeft = 5, ContentMarginRight = 5, ContentMarginTop = 0, ContentMarginBottom = 1,
            };
            style.SetBorderWidthAll(1);
            style.BorderWidthBottom = 2;
            style.SetCornerRadiusAll(4);
            cap.AddThemeStyleboxOverride("panel", style);
            var label = new Label { Text = key, MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", fontSize);
            label.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
            cap.AddChild(label);
            return cap;
        }

        /// <summary>
        /// Tasten-Schaltfläche „[Taste] Text“ (nicht per Stick anwählbar, Maus klickt).
        /// </summary>
        public static Button KeyButton(string text, string key, Action onPress, float minWidth = 0f, int fontSize = 15)
        {
            var btn = MarkKeyOnly(new Button { CustomMinimumSize = new Vector2(minWidth, 32) });
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
            row.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            row.AddThemeConstantOverride("separation", 8);
            btn.AddChild(row);
            row.AddChild(KeyCap(key, fontSize - 3));
            var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", fontSize);
            row.AddChild(label);
            // Platz für Kappe + Text (der Button kennt seinen Inhalt sonst nicht)
            btn.CustomMinimumSize = new Vector2(Mathf.Max(minWidth, 24 + key.Length * 9 + text.Length * fontSize * 0.55f + 30), 32);
            if (onPress != null) btn.Pressed += onPress;
            return btn;
        }

        /// <summary>Hinweiszeile ohne Knopf: „[Taste] Text“ in gedämpfter Farbe.</summary>
        public static Control KeyHint(string text, string key, int fontSize = 12)
        {
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 6);
            row.AddChild(KeyCap(key, fontSize - 1));
            var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            label.AddThemeFontSizeOverride("font_size", fontSize);
            label.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.7f));
            row.AddChild(label);
            return row;
        }
    }

    /// <summary>
    /// Reiterleiste „[LB]  Reiter 1 | Reiter 2 | …  [RB]“ für Spieler-Menüs. Gewechselt wird mit
    /// LB/RB (Q/E, Num 7/9) über <see cref="Step"/> oder per Mausklick; die Reiter selbst sind
    /// nicht per Stick anwählbar.
    /// </summary>
    public partial class MenuTabs : HBoxContainer
    {
        private readonly List<Button> _buttons = new();
        private Action<int> _onSelect;

        public int Current { get; private set; }
        public int Count => _buttons.Count;

        public MenuTabs() { }

        public MenuTabs(IReadOnlyList<string> titles, int current, Action<int> onSelect, int playerIndex, float tabWidth = 140f)
        {
            Alignment = AlignmentMode.Center;
            AddThemeConstantOverride("separation", 6);
            _onSelect = onSelect;
            var (left, right) = PlayerInputManager.Instance?.TabLabels(playerIndex) ?? ("LB", "RB");
            if (titles.Count > 1) AddChild(MenuKeys.KeyCap(left, 11));
            for (int i = 0; i < titles.Count; i++)
            {
                int index = i;
                var b = MenuKeys.MarkKeyOnly(new Button { Text = titles[i], ToggleMode = true, CustomMinimumSize = new Vector2(tabWidth, 0) });
                b.AddThemeFontSizeOverride("font_size", 14);
                b.Pressed += () => Select(index);
                AddChild(b);
                _buttons.Add(b);
            }
            if (titles.Count > 1) AddChild(MenuKeys.KeyCap(right, 11));
            Show(Mathf.Clamp(current, 0, Mathf.Max(0, titles.Count - 1)));
        }

        /// <summary>Einen Reiter weiter (−1 / +1), ringsum.</summary>
        public void Step(int direction)
        {
            if (_buttons.Count < 2) return;
            Select(Mathf.PosMod(Current + direction, _buttons.Count));
        }

        public void Select(int index)
        {
            Show(index);
            _onSelect?.Invoke(Current);
        }

        private void Show(int index)
        {
            Current = index;
            for (int i = 0; i < _buttons.Count; i++)
            {
                bool on = i == index;
                _buttons[i].SetPressedNoSignal(on);
                if (on) _buttons[i].AddThemeColorOverride("font_color", MenuStyle.Accent);
                else _buttons[i].RemoveThemeColorOverride("font_color");
            }
        }
    }
}
