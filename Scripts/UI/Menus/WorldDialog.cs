using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Core;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Fenster der Weltwahl: Welt erstellen (Name, Seed), umbenennen oder das Löschen bestätigen.
    ///   • Tastatur: tippen, Tab oder ▲▼ wechselt das Feld, Enter übernimmt, Esc bricht ab.
    ///   • Gamepad: Bildschirmtastatur (erscheint mit der ersten Gamepad-Eingabe). A tippt, X löscht ein Zeichen, Y wechselt
    ///     Groß/Klein, Start übernimmt, B bricht ab.
    /// </summary>
    public partial class WorldDialog : Control
    {
        private const int NameLength = 24;
        private static readonly string[] KeyRows = { "1234567890", "ABCDEFGHIJ", "KLMNOPQRST", "UVWXYZÄÖÜß" };

        /// <summary>Prüft und übernimmt (Name, Seed-Text); null = erledigt, sonst die Meldung für den Spieler.</summary>
        private Func<string, string, string> _submit;
        private Action _closed;

        private string _title, _text, _okText, _name, _suggestion;
        private bool   _withSeed, _typing;

        private readonly List<LineEdit>     _fields = new();
        private readonly List<List<Button>> _rows = new();      // mit Stick/Steuerkreuz anwählbar
        private readonly List<Button>       _letters = new();
        private VBoxContainer _keys;
        private Label         _message;
        private LineEdit      _active;
        private int  _row, _col;
        private bool _upper = true, _done;

        /// <summary>suggestion gilt, wenn das Namensfeld leer bleibt.</summary>
        public static WorldDialog Create(string suggestion, Func<string, string, string> submit, Action closed) => new()
        {
            _title = "Neue Welt", _okText = "Erstellen", _name = "", _suggestion = suggestion, _typing = true, _withSeed = true,
            _submit = submit, _closed = closed,
        };

        public static WorldDialog Rename(string name, Func<string, string, string> submit, Action closed) => new()
        {
            _title = "Welt umbenennen", _okText = "Übernehmen", _name = name, _suggestion = name, _typing = true, _submit = submit, _closed = closed,
        };

        public static WorldDialog Delete(string name, string text, Func<string, string, string> submit, Action closed) => new()
        {
            _title = $"„{name}“ löschen?", _text = text, _okText = "Löschen", _submit = submit, _closed = closed,
        };

        public override void _Ready()
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Stop;
            var back = new Panel { MouseFilter = MouseFilterEnum.Stop };
            back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(back);
            MenuStyle.StyleOverlay(back);

            var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
            center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(center);
            var window = new PanelContainer { CustomMinimumSize = new Vector2(500f, 0f), Theme = MenuStyle.Theme };
            window.AddThemeStyleboxOverride("panel", MenuStyle.WindowBox());
            center.AddChild(window);
            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 10);
            window.AddChild(col);

            var title = new Label { Text = _title, HorizontalAlignment = HorizontalAlignment.Center, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            MenuStyle.StyleTitle(title, 24);
            col.AddChild(title);
            if (_text != null)
            {
                var text = new Label { Text = _text, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(456f, 0f) };
                text.AddThemeFontSizeOverride("font_size", 14);
                col.AddChild(text);
            }
            if (_typing) AddField(col, "Name", _name, _suggestion, NameLength);
            if (_withSeed) AddField(col, "Seed", "", "leer = zufällig, sonst Zahl oder Text", 40);

            _message = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(456f, 0f), Visible = false };
            _message.AddThemeFontSizeOverride("font_size", 13);
            _message.AddThemeColorOverride("font_color", new Color(1f, 0.6f, 0.45f));
            col.AddChild(_message);

            if (_typing) BuildKeys(col);

            var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            buttons.AddThemeConstantOverride("separation", 14);
            col.AddChild(buttons);
            _rows.Add(new List<Button> { AddButton(buttons, "Abbrechen", Close, 170f), AddButton(buttons, _okText, Submit, 170f) });

            var hint = new Label { HorizontalAlignment = HorizontalAlignment.Center, Text = _typing
                ? "Enter / Start: " + _okText + "   ·   Esc / B: Abbrechen" + (_withSeed ? "   ·   Tab: Feld wechseln" : "")
                : "◀▶: wählen   ·   A / Enter: bestätigen   ·   B / Esc: Abbrechen" };
            MenuStyle.StyleOutlined(hint, 11, new Color(MenuStyle.TextNormal, 0.65f));
            col.AddChild(hint);

            if (_typing) Callable.From(() => Activate(_fields[0], selectAll: true)).CallDeferred();
            else Mark(0, 0);   // „Abbrechen“ ist vorgewählt
        }

        private void AddField(VBoxContainer col, string caption, string text, string placeholder, int length)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            var label = new Label { Text = caption, CustomMinimumSize = new Vector2(56f, 0f) };
            label.AddThemeFontSizeOverride("font_size", 15);
            row.AddChild(label);
            var edit = new LineEdit { Text = text, PlaceholderText = placeholder, MaxLength = length, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            edit.AddThemeFontSizeOverride("font_size", 16);
            edit.FocusEntered += () => SetActive(edit);
            edit.TextChanged += _ => _message.Visible = false;
            row.AddChild(edit);
            col.AddChild(row);
            _fields.Add(edit);
        }

        private Button AddButton(Container into, string text, Action press, float width)
        {
            var b = new Button { Text = text, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(width, 0f) };
            b.AddThemeFontSizeOverride("font_size", 16);
            b.Pressed += press;
            into.AddChild(b);
            return b;
        }

        // ─── Bildschirmtastatur ───────────────────────────────────────────

        private void BuildKeys(VBoxContainer col)
        {
            _keys = new VBoxContainer { Visible = false };
            _keys.AddThemeConstantOverride("separation", 4);
            col.AddChild(_keys);
            List<Button> NewRow(out HBoxContainer box)
            {
                box = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
                box.AddThemeConstantOverride("separation", 4);
                _keys.AddChild(box);
                var list = new List<Button>();
                _rows.Add(list);
                return list;
            }
            foreach (string line in KeyRows)
            {
                var list = NewRow(out var box);
                foreach (char ch in line)
                {
                    Button b = null;
                    b = AddButton(box, ch.ToString(), () => Type(b.Text), 42f);
                    list.Add(b); _letters.Add(b);
                }
            }
            var last = NewRow(out var lastBox);
            last.Add(AddButton(lastBox, "Groß/Klein (Y)", () => SetUpper(!_upper), 0f));
            last.Add(AddButton(lastBox, "Leer", () => Type(" "), 0f));
            last.Add(AddButton(lastBox, "–", () => Type("-"), 0f));
            last.Add(AddButton(lastBox, "Löschen (X)", Erase, 0f));
            if (_withSeed) last.Add(AddButton(lastBox, "Nächstes Feld", NextField, 0f));
            foreach (var b in _letters) Slim(b);
            foreach (var b in last) Slim(b);
        }

        private static void Slim(Button b)
        {
            b.AddThemeFontSizeOverride("font_size", 14);
            foreach (string s in new[] { "normal", "hover", "pressed" })
            {
                var box = (StyleBoxFlat)MenuStyle.Theme.GetStylebox(s, "Button").Duplicate();
                box.ContentMarginLeft = box.ContentMarginRight = 9f; box.ContentMarginTop = box.ContentMarginBottom = 3f;
                b.AddThemeStyleboxOverride(s, box);
            }
        }

        private void Type(string s)
        {
            if (_active.HasSelection()) { _active.Text = ""; _active.Deselect(); }   // Vorschlag überschreiben
            if (_active.Text.Length >= _active.MaxLength) return;
            _active.Text += s;
            AfterTyping();
        }

        private void Erase()
        {
            _active.Text = _active.HasSelection() || _active.Text.Length == 0 ? "" : _active.Text[..^1];
            _active.Deselect();
            AfterTyping();
        }

        private void AfterTyping()
        {
            _active.CaretColumn = _active.Text.Length;
            _message.Visible = false;
            SetUpper(_active.Text.Length == 0 || _active.Text[^1] is ' ' or '-');   // Wortanfang groß
        }

        private void SetUpper(bool on)
        {
            _upper = on;
            foreach (var b in _letters) if (b.Text != "ß") b.Text = on ? b.Text.ToUpperInvariant() : b.Text.ToLowerInvariant();
        }

        private void SetActive(LineEdit edit)
        {
            _active = edit;
            foreach (var f in _fields) f.Modulate = new Color(1f, 1f, 1f, f == edit ? 1f : 0.65f);
        }

        private void Activate(LineEdit edit, bool selectAll = false)
        {
            if (_done) return;
            SetActive(edit);
            edit.Edit();
            if (selectAll) edit.SelectAll(); else edit.CaretColumn = edit.Text.Length;
            SetUpper(edit.Text.Length == 0 || selectAll);
        }

        private void NextField() => Activate(_fields[(_fields.IndexOf(_active) + 1) % _fields.Count]);

        // ─── Eingabe ──────────────────────────────────────────────────────

        public override void _Input(InputEvent e)
        {
            if (_done || e is InputEventMouse) return;
            bool pad = e is InputEventJoypadButton or InputEventJoypadMotion;

            if (_typing && e is InputEventKey k)
            {
                // Tippen gehört dem Textfeld, hier nur die Tasten mit fester Bedeutung
                if (!k.Pressed) return;
                switch (k.Keycode)
                {
                    case Key.Escape: Accept(); Close(); break;
                    case Key.Enter: case Key.KpEnter: Accept(); if (!k.Echo) Submit(); break;
                    case Key.Tab: case Key.Up: case Key.Down: Accept(); if (_fields.Count > 1) NextField(); break;
                }
                return;
            }

            if (_typing && e is InputEventJoypadButton { Pressed: true } jb)
            {
                ShowKeys();
                switch (jb.ButtonIndex)
                {
                    case JoyButton.X:     Accept(); Erase(); return;
                    case JoyButton.Y:     Accept(); SetUpper(!_upper); return;
                    case JoyButton.Start: Accept(); Submit(); return;
                }
            }
            var action = PlayerInputManager.Instance?.ReadMenuAction(e) ?? PlayerInputManager.MenuAction.None;
            if (pad || action != PlayerInputManager.MenuAction.None) Accept();
            if (_typing && action != PlayerInputManager.MenuAction.None) ShowKeys();
            switch (action)
            {
                case PlayerInputManager.MenuAction.Up:      Move(-1, 0); break;
                case PlayerInputManager.MenuAction.Down:    Move(1, 0); break;
                case PlayerInputManager.MenuAction.Left:    Move(0, -1); break;
                case PlayerInputManager.MenuAction.Right:   Move(0, 1); break;
                case PlayerInputManager.MenuAction.Confirm: _rows[_row][_col].EmitSignal(BaseButton.SignalName.Pressed); break;
                case PlayerInputManager.MenuAction.Cancel:  Close(); break;
            }
        }

        private void ShowKeys()
        {
            if (_keys == null || _keys.Visible) return;
            _keys.Visible = true;
            Mark(_rows.Count - 1, 1);   // auf „Erstellen“: wer den Vorschlag mag, bestätigt gleich
        }

        /// <summary>Zeilen sind verschieden lang: Beim Wechsel zählt, welcher Knopf am nächsten darüber oder darunter liegt.</summary>
        private void Move(int dy, int dx)
        {
            if (dy == 0) { Mark(_row, Mathf.PosMod(_col + dx, _rows[_row].Count)); return; }
            if (_rows.Count == 1) return;
            float x = _rows[_row][_col].GetGlobalRect().GetCenter().X;
            int row = Mathf.PosMod(_row + dy, _rows.Count), best = 0;
            for (int i = 1; i < _rows[row].Count; i++)
                if (Mathf.Abs(_rows[row][i].GetGlobalRect().GetCenter().X - x) < Mathf.Abs(_rows[row][best].GetGlobalRect().GetCenter().X - x)) best = i;
            Mark(row, best);
        }

        private void Mark(int row, int col)
        {
            Frame(_rows[_row][_col], false);
            _row = row; _col = col;
            Frame(_rows[row][col], true);
        }

        private static void Frame(Button b, bool on)
        {
            var old = b.GetNodeOrNull<Panel>("Mark");
            if (!on) { if (old != null) { b.RemoveChild(old); old.QueueFree(); } return; }
            if (old != null) return;
            var mark = new Panel { Name = "Mark", MouseFilter = MouseFilterEnum.Ignore };
            mark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            mark.AddThemeStyleboxOverride("panel", MenuStyle.Theme.GetStylebox("focus", "Button"));
            b.AddChild(mark);
        }

        private void Accept() => GetViewport().SetInputAsHandled();

        // ─── Abschluss ────────────────────────────────────────────────────

        private void Submit()
        {
            if (_done) return;
            string name = _typing ? _fields[0].Text.Trim() : "";
            string error = _submit(name.Length > 0 ? name : _suggestion, _withSeed ? _fields[1].Text : "");
            if (error == null) { Close(); return; }
            _message.Text = error;
            _message.Visible = true;
        }

        private void Close()
        {
            if (_done) return;
            _done = true;
            _closed?.Invoke();
            QueueFree();
        }
    }
}
