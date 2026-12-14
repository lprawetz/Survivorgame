using Godot;
using System.Collections.Generic;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Scrollen mit dem rechten Stick in Menüs – überall dort, wo eine Bildlaufleiste zu sehen ist.
    ///
    /// Genutzt vom SeatHost (Händler, Dorf, Inventar: pro Spieler mit seinem Gamepad), vom Level-Up
    /// (Fenster „Deine Fähigkeiten“) und für alle Menüs mit normalem Godot-Fokus (Optionen, Pause …)
    /// über PlayerInputManager. Gescrollt wird der Container, in dem die Auswahl liegt; sonst der
    /// größte sichtbare, der überhaupt scrollen kann.
    /// </summary>
    public static class MenuScroll
    {
        /// <summary>Pixel pro Sekunde bei voll ausgelenktem Stick.</summary>
        public const float Speed = 900f;
        private const float Deadzone = 0.25f;

        /// <summary>Rechter Stick (senkrecht) eines Gamepads, mit Totzone; 0 ohne Gerät.</summary>
        public static float StickY(int device)
        {
            if (device < 0) return 0f;
            float v = Input.GetJoyAxis(device, JoyAxis.RightY);
            if (Mathf.Abs(v) < Deadzone) return 0f;
            return Mathf.Sign(v) * (Mathf.Abs(v) - Deadzone) / (1f - Deadzone);
        }

        /// <summary>Kann dieser Container gerade senkrecht scrollen (Leiste sichtbar)?</summary>
        public static bool CanScroll(ScrollContainer sc)
        {
            if (sc == null || !GodotObject.IsInstanceValid(sc) || !sc.IsVisibleInTree()) return false;
            if (sc.VerticalScrollMode == ScrollContainer.ScrollMode.Disabled) return false;
            var bar = sc.GetVScrollBar();
            return bar != null && bar.MaxValue - bar.Page > 1.0;
        }

        /// <summary>
        /// Passender Container: der um <paramref name="near"/> (z. B. die Auswahl), sonst der größte
        /// scrollbare unter <paramref name="root"/>. Null, wenn nichts scrollen kann.
        /// </summary>
        public static ScrollContainer Find(Node root, Control near = null)
        {
            if (near != null && GodotObject.IsInstanceValid(near))
                for (Node n = near.GetParent(); n != null; n = n.GetParent())
                {
                    if (n is ScrollContainer sc && CanScroll(sc)) return sc;
                    if (n == root) break;
                }
            if (root == null || !GodotObject.IsInstanceValid(root)) return null;
            ScrollContainer best = null;
            float bestArea = 0f;
            var stack = new Stack<Node>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var n = stack.Pop();
                if (n is CanvasItem ci && !ci.Visible) continue;
                if (n is ScrollContainer sc && CanScroll(sc))
                {
                    float area = sc.Size.X * sc.Size.Y;
                    if (area > bestArea) { bestArea = area; best = sc; }
                }
                foreach (Node c in n.GetChildren()) stack.Push(c);
            }
            return best;
        }

        /// <summary>Um <paramref name="stick"/> (−1…1) scrollen. True, wenn sich etwas bewegt hat.</summary>
        public static bool Apply(ScrollContainer sc, float stick, double delta)
        {
            if (Mathf.IsZeroApprox(stick) || !CanScroll(sc)) return false;
            int before = sc.ScrollVertical;
            // Unterpixel-Anteile ansammeln, sonst bleibt langsames Scrollen bei kleinen Schritten hängen
            float acc = (float)sc.GetMeta(AccKey, 0f) + stick * Speed * (float)delta;
            int step = (int)acc;
            sc.SetMeta(AccKey, acc - step);
            if (step == 0) return false;
            sc.ScrollVertical = before + step;
            return sc.ScrollVertical != before;
        }

        private static readonly StringName AccKey = "menu_scroll_acc";

        /// <summary>Liegt <paramref name="c"/> vollständig im sichtbaren Teil von <paramref name="sc"/>?</summary>
        public static bool IsFullyVisible(ScrollContainer sc, Control c)
        {
            Rect2 view = sc.GetGlobalRect();
            Rect2 r = c.GetGlobalRect();
            return r.Position.Y >= view.Position.Y - 1f && r.End.Y <= view.End.Y + 1f;
        }
    }
}
