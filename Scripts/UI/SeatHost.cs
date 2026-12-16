using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Mehrere Menüs gleichzeitig – eins pro Spieler, wie beim Level-Up.
    ///
    /// Jeder Spieler bekommt einen eigenen Bereich (solo mittig, zu zweit nebeneinander, zu dritt/viert
    /// 2×2; feste Plätze nach Spielerreihenfolge, damit nichts springt). Ist das Menü größer als der
    /// Bereich, wird es verkleinert. Weil Godot nur einen GUI-Fokus kennt, navigiert jeder Spieler
    /// über sein eigenes Gerät (PlayerInputManager.ReadMenuAction) mit einer Markierung in Spielerfarbe:
    ///   Richtungen = nächster Button in der Richtung, A/Enter = drücken, B/Rücktaste = OnCancel.
    /// Die Maus wählt per Überfahren/Klick – im eigenen Bereich, mit Mastercontrol überall.
    ///
    /// Gewählte Buttons bekommen das Signal focus_entered (ohne echten Fokus), damit vorhandene
    /// Info-Anzeigen („Details zum gewählten Gegenstand“) weiter funktionieren.
    /// </summary>
    public partial class SeatHost : Control
    {
        public sealed class Seat
        {
            public int        Player;
            public Control    Content;
            public Vector2    DesignSize;
            public Action     OnCancel;
            public Control    Selected;
            public Control    Cell;
            public SeatMarker Marker;
            public Vector2    LaidOut;
        }

        private readonly SortedDictionary<int, Seat> _seats = new();

        /// <summary>Solange true, ignoriert der Host Tasten (z. B. Pausenmenü liegt darüber).</summary>
        public Func<bool> Blocked { get; set; }
        /// <summary>Alle Bereiche geschlossen.</summary>
        public event Action AllClosed;

        /// <summary>Pausengrund der Menüs dieses Hosts (pro Spieler, siehe PauseController.SetInMenu).</summary>
        public string MenuSource { get; set; } = Core.PauseController.Shop;
        /// <summary>Abdunklung hinter den Menüs: nur sichtbar, solange die Zeit steht.</summary>
        public Control Backdrop { get; set; }

        /// <summary>Fenster bleiben immer voll deckend, auch wenn die Zeit weiterläuft (Dorf: Ruhezone, nichts zu sehen).</summary>
        public bool AlwaysOpaque { get; set; }

        /// <summary>
        /// Ein Level-Up hat Vorrang vor Händler-, Dorf- und Inventarfenstern: Solange es läuft, sind diese
        /// Fenster ausgeblendet und nehmen keine Eingaben an – jeder Spieler wählt erst seine Fähigkeit,
        /// danach stehen die Fenster wieder genau so da.
        /// </summary>
        public static bool Suspended => Core.PauseController.IsPausedFor(Core.PauseController.LevelUp);
        private bool _wasSuspended;

        public int  Count => _seats.Count;
        public bool IsOpen(int player) => _seats.ContainsKey(player);
        public IEnumerable<int> OpenPlayers => _seats.Keys;

        public override void _Ready()
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); // mit Offsets: sonst bleibt die Größe 0 (im Baum gesetzt)
            MouseFilter = MouseFilterEnum.Ignore;
            ProcessMode = ProcessModeEnum.Always;
            Resized += Layout;
        }

        // ─── Öffnen / Schließen ───────────────────────────────────────────

        public Seat Open(int player, Control content, Vector2 designSize, Action onCancel)
        {
            Close(player, notify: false);
            var cell = new Control { MouseFilter = MouseFilterEnum.Ignore, ClipContents = false };
            AddChild(cell);
            content.Position = Vector2.Zero;
            content.Size = designSize;
            content.CustomMinimumSize = designSize;
            cell.AddChild(content);
            var seat = new Seat { Player = player, Content = content, DesignSize = designSize, OnCancel = onCancel, Cell = cell };
            seat.Marker = new SeatMarker { Host = this, SeatRef = seat };
            cell.AddChild(seat.Marker);
            _seats[player] = seat;
            Core.PauseController.SetInMenu(this, player, MenuSource, true);
            PlayerInputManager.Instance?.BlockHeldMenuInput(); // gehaltene Richtungen zählen erst nach dem Loslassen
            GetViewport()?.GuiReleaseFocus();
            Layout();
            Callable.From(() => SelectFirst(player)).CallDeferred();
            return seat;
        }

        public void Close(int player, bool notify = true)
        {
            if (!_seats.TryGetValue(player, out var seat)) return;
            _seats.Remove(player);
            if (IsInstanceValid(seat.Cell)) seat.Cell.QueueFree();
            Core.PauseController.SetInMenu(this, player, MenuSource, false);
            Layout();
            if (notify && _seats.Count == 0) AllClosed?.Invoke();
        }

        public void CloseAll()
        {
            foreach (var p in new List<int>(_seats.Keys)) Close(p, notify: false);
            AllClosed?.Invoke();
        }

        // ─── Anordnung ────────────────────────────────────────────────────

        private List<int> GamePlayers()
        {
            var list = new List<int>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && IsInstanceValid(p)) list.Add(p.PlayerIndex);
            list.Sort();
            if (list.Count == 0) list.AddRange(_seats.Keys);
            return list;
        }

        public bool IsCoop => GamePlayers().Count > 1;

        private void Layout()
        {
            if (!IsInsideTree()) return;
            var players = GamePlayers();
            int n = Mathf.Max(1, players.Count);
            // Sicherheitsnetz: ohne gültige Größe den ganzen Bildschirm nehmen (sonst negative Skalierung = unsichtbar)
            Vector2 area = Size.X >= 100f && Size.Y >= 100f ? Size : GetViewportRect().Size;
            const float pad = 8f;

            foreach (var seat in _seats.Values)
            {
                Rect2 cell = SlotRect(area, Mathf.Max(0, players.IndexOf(seat.Player)), n);
                var avail = cell.Size - new Vector2(pad * 2, pad * 2);
                Vector2 design = EffectiveSize(seat);
                seat.LaidOut = design;
                float s = Mathf.Clamp(Mathf.Min(avail.X / design.X, avail.Y / design.Y), 0.2f, 1f);
                Vector2 size = design * s;
                seat.Cell.Position = cell.Position + (cell.Size - size) / 2f;
                seat.Cell.Size = size;
                seat.Content.Scale = new Vector2(s, s);
                seat.Content.Position = Vector2.Zero;
                seat.Content.Size = design;
            }
        }

        /// <summary>Bereich des <paramref name="slot"/>-ten von <paramref name="count"/> Spielern
        /// (solo mittig, zu zweit nebeneinander, zu dritt/viert 2×2). Auch für die Warte-Karten (GroupMenu).</summary>
        public static Rect2 SlotRect(Vector2 area, int slot, int count)
        {
            int n = Mathf.Max(1, count);
            int cols = n == 1 ? 1 : 2, rows = n <= 2 ? 1 : 2;
            Vector2 cellSize = new(area.X / cols, area.Y / rows);
            int cx = n == 1 ? 0 : slot % 2, cy = n <= 2 ? 0 : slot / 2;
            return new Rect2(new Vector2(cx * cellSize.X, cy * cellSize.Y), cellSize);
        }

        /// <summary>Sollgröße, mindestens so groß wie der Inhalt verlangt.</summary>
        private static Vector2 EffectiveSize(Seat seat) =>
            IsInstanceValid(seat.Content) ? seat.DesignSize.Max(seat.Content.GetCombinedMinimumSize()) : seat.DesignSize;

        public override void _Process(double delta)
        {
            bool suspended = Suspended && _seats.Count > 0;
            if (suspended != _wasSuspended)
            {
                _wasSuspended = suspended;
                Visible = !suspended;
                // Zurück aus dem Level-Up: die Bestätigung der Fähigkeit nicht gleich im Fenster auslösen
                if (!suspended) PlayerInputManager.Instance?.BlockHeldMenuInput();
            }
            if (suspended) { if (Backdrop != null && IsInstanceValid(Backdrop)) Backdrop.Visible = false; return; }
            if (Backdrop != null && IsInstanceValid(Backdrop)) Backdrop.Visible = _seats.Count > 0 && GetTree().Paused;
            float alpha = AlwaysOpaque ? 1f : WindowAlpha(GetTree().Paused);
            bool relayout = false;
            foreach (var seat in _seats.Values)
            {
                // Inhalte wachsen beim Aufbau kurz (Textfelder messen erst bei 0 Breite) und schrumpfen
                // nicht von selbst zurück → jedes Bild auf die Sollgröße festhalten
                if (IsInstanceValid(seat.Content))
                {
                    Vector2 want = EffectiveSize(seat);
                    if (!want.IsEqualApprox(seat.LaidOut)) relayout = true;
                    else if (!seat.Content.Size.IsEqualApprox(want) || seat.Content.Position != Vector2.Zero)
                    {
                        seat.Content.Size = want;
                        seat.Content.Position = Vector2.Zero;
                    }
                }
                if (seat.Selected != null && (!IsInstanceValid(seat.Selected) || !seat.Selected.IsVisibleInTree() || IsDisabled(seat.Selected)))
                {
                    var old = seat.Selected;
                    seat.Selected = null;
                    // Nach einem Neuaufbau: nächstgelegenen Button wählen
                    SelectNearest(seat, IsInstanceValid(old) ? old.GetGlobalRect().GetCenter() : (Vector2?)null);
                }
                if (seat.Selected == null) SelectFirst(seat.Player);
                ScrollWithStick(seat, delta);
                seat.Marker.QueueRedraw();
                if (IsInstanceValid(seat.Cell)) seat.Cell.Modulate = FadeTo(seat.Cell.Modulate, alpha, delta);
            }
            if (relayout) Layout();
        }

        /// <summary>
        /// Rechter Stick: scrollt die Liste mit der Auswahl (sonst die größte scrollbare) des Spielers.
        /// Rutscht die Auswahl dabei aus dem Bild, wandert sie mit auf ein sichtbares Element der Liste.
        /// </summary>
        private void ScrollWithStick(Seat seat, double delta)
        {
            var input = PlayerInputManager.Instance;
            if (input == null || Suspended || (Blocked?.Invoke() ?? false) || !IsInstanceValid(seat.Content)) return;
            float y = input.MenuScrollStick(seat.Player);
            if (!IsCoop && y == 0f) y = SoloScrollStick();
            if (y == 0f) return;
            var sc = MenuScroll.Find(seat.Content, seat.Selected);
            if (!MenuScroll.Apply(sc, y, delta)) return;
            if (seat.Selected == null || !IsInstanceValid(seat.Selected) || !sc.IsAncestorOf(seat.Selected)) return;
            if (MenuScroll.IsFullyVisible(sc, seat.Selected)) return;
            Vector2 from = seat.Selected.GetGlobalRect().GetCenter();
            Control best = null; float bd = float.MaxValue;
            foreach (var c in Candidates(seat))
            {
                if (!sc.IsAncestorOf(c) || !MenuScroll.IsFullyVisible(sc, c)) continue;
                float d = c.GetGlobalRect().GetCenter().DistanceSquaredTo(from);
                if (d < bd) { bd = d; best = c; }
            }
            if (best != null) Select(seat, best);
        }

        /// <summary>Solo: jedes Gamepad darf scrollen (wie es auch jedes navigieren darf).</summary>
        internal static float SoloScrollStick()
        {
            float best = 0f;
            foreach (int pad in Input.GetConnectedJoypads())
            {
                float v = MenuScroll.StickY(pad);
                if (Mathf.Abs(v) > Mathf.Abs(best)) best = v;
            }
            return best;
        }

        /// <summary>Deckkraft der Menüfenster: voll, solange die Zeit steht; durchsichtig, wenn sie läuft
        /// (ein Mitspieler ist schon fertig) – so sieht man das Spiel und läuft trotzdem mit.</summary>
        public static float WindowAlpha(bool paused) => paused ? 1f : 0.4f;

        /// <summary>Sanft auf die Ziel-Deckkraft überblenden.</summary>
        public static Color FadeTo(Color c, float alpha, double delta) =>
            Mathf.IsEqualApprox(c.A, alpha) ? c : new Color(c.R, c.G, c.B, Mathf.MoveToward(c.A, alpha, (float)delta * 4f));

        // ─── Auswahl ──────────────────────────────────────────────────────

        private static bool IsDisabled(Control c) => c is BaseButton b && b.Disabled;

        private static void Collect(Node node, List<Control> into)
        {
            foreach (Node child in node.GetChildren())
            {
                if (child is not Control c || !c.Visible) continue;
                if (c is BaseButton b)
                {
                    b.FocusMode = FocusModeEnum.None;   // Godot-Fokus spielt hier keine Rolle
                    // Tasten-Schaltflächen (Schließen, Reiter …) liegen auf festen Tasten – nicht per Stick anwählbar
                    if (!b.Disabled && !MenuKeys.IsKeyOnly(b)) into.Add(b);
                    continue;                           // Inhalte eines Buttons sind nicht einzeln wählbar
                }
                Collect(c, into);
            }
        }

        private List<Control> Candidates(Seat seat)
        {
            var list = new List<Control>();
            if (IsInstanceValid(seat.Content)) Collect(seat.Content, list);
            list.RemoveAll(c => !c.IsVisibleInTree());
            return list;
        }

        public void SelectFirst(int player)
        {
            if (!_seats.TryGetValue(player, out var seat)) return;
            var list = Candidates(seat);
            if (list.Count > 0) Select(seat, list[0]);
        }

        private void SelectNearest(Seat seat, Vector2? around)
        {
            var list = Candidates(seat);
            if (list.Count == 0) return;
            if (around is not Vector2 p) { Select(seat, list[0]); return; }
            Control best = null; float bd = float.MaxValue;
            foreach (var c in list)
            {
                float d = c.GetGlobalRect().GetCenter().DistanceSquaredTo(p);
                if (d < bd) { bd = d; best = c; }
            }
            Select(seat, best);
        }

        /// <summary>Button für einen Spieler markieren (z. B. nach einem Neuaufbau das gleiche Element).</summary>
        public void Select(int player, Control control)
        {
            if (_seats.TryGetValue(player, out var seat) && control != null) Select(seat, control);
        }

        private void Select(Seat seat, Control control)
        {
            if (control == null || !IsInstanceValid(control)) return;
            bool changed = seat.Selected != control;
            seat.Selected = control;
            // Im ScrollContainer sichtbar machen
            for (Node n = control.GetParent(); n != null && n != seat.Content; n = n.GetParent())
                if (n is ScrollContainer sc) { sc.EnsureControlVisible(control); break; }
            if (changed) control.EmitSignal(Control.SignalName.FocusEntered);
            seat.Marker.QueueRedraw();
        }

        private void Move(Seat seat, Vector2 dir)
        {
            var list = Candidates(seat);
            if (list.Count == 0) return;
            if (seat.Selected == null || !list.Contains(seat.Selected)) { Select(seat, list[0]); return; }
            Rect2 from = seat.Selected.GetGlobalRect();
            Vector2 c0 = from.GetCenter();
            Control best = null; float bestScore = float.MaxValue;
            foreach (var c in list)
            {
                if (c == seat.Selected) continue;
                Rect2 r = c.GetGlobalRect();
                Vector2 d = r.GetCenter() - c0;
                float along = d.Dot(dir);
                // Muss wirklich in der Richtung liegen (Kanten berücksichtigen, damit Nachbarn in einer Zeile zählen)
                float edge = dir.X != 0 ? (dir.X > 0 ? r.Position.X - from.End.X : from.Position.X - r.End.X)
                                        : (dir.Y > 0 ? r.Position.Y - from.End.Y : from.Position.Y - r.End.Y);
                if (along <= 1f || edge < -Mathf.Min(from.Size.Length(), r.Size.Length()) * 0.5f) continue;
                float side = Mathf.Abs(d.Dot(new Vector2(dir.Y, dir.X)));
                // Überlappen sich die Spannen quer zur Richtung, ist der Seitenabstand egal
                bool overlap = dir.X != 0 ? (r.Position.Y < from.End.Y && r.End.Y > from.Position.Y)
                                          : (r.Position.X < from.End.X && r.End.X > from.Position.X);
                float score = Mathf.Max(0f, edge) + (overlap ? 0f : side * 2f) + along * 0.1f;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            if (best != null) Select(seat, best);
        }

        private static void Press(Control c)
        {
            if (c is not BaseButton b || b.Disabled) return;
            if (b is CheckBox or CheckButton)
            {
                b.ButtonPressed = !b.ButtonPressed;   // löst toggled aus
                return;
            }
            if (b is OptionButton ob) { ob.ShowPopup(); return; }
            b.EmitSignal(BaseButton.SignalName.Pressed);
        }

        // ─── Eingabe ──────────────────────────────────────────────────────

        private bool MouseMayControl(int owner)
        {
            var input = PlayerInputManager.Instance;
            if (input == null || !IsCoop || input.MasterControl) return true;
            int slot = input.GetSlotForEvent(new InputEventMouseMotion());
            return slot < 0 || slot == owner || input.IsWaitingForPad(owner);
        }

        private Seat SeatUnderMouse(Vector2 m)
        {
            foreach (var s in _seats.Values)
                if (IsInstanceValid(s.Cell) && s.Cell.GetGlobalRect().HasPoint(m)) return s;
            return null;
        }

        public override void _Input(InputEvent e)
        {
            if (_seats.Count == 0 || Suspended || !IsVisibleInTree() || (Blocked?.Invoke() ?? false)) return;
            var input = PlayerInputManager.Instance;

            if (e is InputEventMouse mouse)
            {
                var seat = SeatUnderMouse(mouse.GlobalPosition);
                if (seat == null) return;
                if (!MouseMayControl(seat.Player)) { GetViewport().SetInputAsHandled(); return; }
                if (e is InputEventMouseMotion)
                    foreach (var c in Candidates(seat))
                        if (c.GetGlobalRect().HasPoint(mouse.GlobalPosition)) { if (seat.Selected != c) Select(seat, c); break; }
                return; // Klicks gehen normal an die Buttons
            }
            if (e is not (InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)) return;

            // Pause (Start) bleibt dem Pausenmenü überlassen
            if (e is InputEventJoypadButton { ButtonIndex: JoyButton.Start }) return;
            // Esc: schließt das Menü des Tastaturspielers („Schließen“ ist eine reine Tasten-Schaltfläche);
            // hat er hier keins offen, öffnet Esc wie gewohnt das Pausenmenü
            if (e is InputEventKey { Keycode: Key.Escape } || e is InputEventKey { PhysicalKeycode: Key.Escape })
            {
                if (input == null || !e.IsPressed() || e.IsEcho()) return;
                int ks = input.GetSlotForEvent(e);
                if (!IsCoop) foreach (var k in _seats.Keys) { ks = k; break; }
                if (!_seats.TryGetValue(ks, out var escSeat)) return;
                GetViewport().SetInputAsHandled();
                escSeat.OnCancel?.Invoke();
                return;
            }

            if (input == null) { GetViewport().SetInputAsHandled(); return; }

            int slot = input.GetSlotForEvent(e);
            if (!IsCoop && _seats.Count > 0) foreach (var k in _seats.Keys) { slot = k; break; } // solo: jedes Gerät
            if (!_seats.TryGetValue(slot, out var s))
            {
                // Kein eigener Bereich: einem Spieler mit getrenntem Controller helfen
                s = null;
                foreach (var other in _seats.Values) if (input.IsWaitingForPad(other.Player)) { s = other; break; }
                if (s == null) return;
            }
            // Erst jetzt verbrauchen: Tasten eines Spielers, der in einem ANDEREN Menü (anderer Host)
            // steckt, müssen dort ankommen
            GetViewport().SetInputAsHandled(); // keine Godot-Fokusnavigation

            // Schultertasten / Q,E / Num 7,9: an den Inhalt weiterreichen (Reiter wechseln)
            int tabDir = PlayerInputManager.TabDirection(e);
            if (tabDir != 0)
            {
                (s.Content as ISeatContent)?.OnShoulder(tabDir);
                return;
            }
            // Y / Tab / Num 2: Umschalter des Inhalts (z. B. Laden ⇄ Inventar)
            if (PlayerInputManager.IsToggleEvent(e))
            {
                (s.Content as ISeatContent)?.OnToggle();
                return;
            }
            // X / F / Num 3: Info-Taste des Inhalts (z. B. Vergleich mit Angelegtem beim Händler)
            if (PlayerInputManager.IsInfoEvent(e) && s.Content is ISeatContent info)
            {
                info.OnInfo();
                return;
            }

            switch (input.ReadMenuAction(e))
            {
                case PlayerInputManager.MenuAction.Up:      Move(s, Vector2.Up); break;
                case PlayerInputManager.MenuAction.Down:    Move(s, Vector2.Down); break;
                case PlayerInputManager.MenuAction.Left:    Move(s, Vector2.Left); break;
                case PlayerInputManager.MenuAction.Right:   Move(s, Vector2.Right); break;
                case PlayerInputManager.MenuAction.Confirm: if (s.Selected != null) Press(s.Selected); break;
                case PlayerInputManager.MenuAction.Cancel:  s.OnCancel?.Invoke(); break;
            }
        }
    }

    /// <summary>Optional: Inhalt eines Bereichs reagiert auf Schultertasten (LB/RB).</summary>
    public interface ISeatContent
    {
        void OnShoulder(int direction);
        /// <summary>Y / Tab / Num 2.</summary>
        void OnToggle() { }
        /// <summary>X / F / Num 3.</summary>
        void OnInfo() { }
    }

    /// <summary>Markierung des gewählten Buttons in Spielerfarbe (über dem Inhalt).</summary>
    public partial class SeatMarker : Control
    {
        public SeatHost      Host;
        public SeatHost.Seat SeatRef;

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); // mit Offsets: sonst bleibt die Größe 0 (im Baum gesetzt)
            ZIndex = 10;
        }

        public override void _Draw()
        {
            var c = SeatRef?.Selected;
            if (c == null || !IsInstanceValid(c) || !c.IsVisibleInTree()) return;
            Rect2 g = c.GetGlobalRect();
            // Nur zeichnen, wenn im sichtbaren Teil eines ScrollContainers
            for (Node n = c.GetParent(); n != null && n != SeatRef.Content; n = n.GetParent())
                if (n is ScrollContainer sc) { g = g.Intersection(sc.GetGlobalRect()); break; }
            if (g.Size.X <= 1 || g.Size.Y <= 1) return;
            Transform2D inv = GetGlobalTransform().AffineInverse();
            Rect2 r = new(inv * g.Position, inv.BasisXform(g.Size));
            Color col = Host.IsCoop ? CoopCamera.GetPlayerColor(SeatRef.Player) : MenuStyle.Accent;
            DrawRect(r.Grow(2f), col, false, 2f);
            DrawRect(r, new Color(col, 0.10f));
        }
    }
}
