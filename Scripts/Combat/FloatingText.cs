using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Kurzer, aufsteigender Text in der Welt (z. B. Element-Reaktionen).
    /// Gedrosselt, damit bei vielen Gegnern keine Textwand entsteht.
    /// </summary>
    public partial class FloatingText : Node2D
    {
        private const int   MaxPerSecond = 8;
        private static ulong _windowStart;
        private static int   _countInWindow;

        public string Text  { get; set; } = "";
        public Color  Color { get; set; } = Colors.White;

        private float _age;
        private const float Lifetime = 0.9f;

        public static void Spawn(Node caller, Vector2 position, string text, Color color)
        {
            ulong now = Time.GetTicksMsec();
            if (now - _windowStart > 1000) { _windowStart = now; _countInWindow = 0; }
            if (++_countInWindow > MaxPerSecond) return;

            var label = new FloatingText { Text = text, Color = color, GlobalPosition = position + new Vector2(0, -26) };
            GameWorld.AddToWorld(caller, label);
        }

        public override void _Ready() => ZIndex = 20;

        public override void _Process(double delta)
        {
            _age += (float)delta;
            if (_age >= Lifetime) { QueueFree(); return; }
            Position += new Vector2(0, -40f * (float)delta);
            QueueRedraw();
        }

        public override void _Draw()
        {
            float alpha = 1f - Mathf.Clamp((_age - Lifetime * 0.5f) / (Lifetime * 0.5f), 0f, 1f);
            var font = ThemeDB.FallbackFont;
            const int size = 13;
            Vector2 textSize = font.GetStringSize(Text, HorizontalAlignment.Left, -1, size);
            Vector2 at = new(-textSize.X / 2f, 0);
            DrawStringOutline(font, at, Text, HorizontalAlignment.Left, -1, size, 4, new Color(0, 0, 0, alpha));
            DrawString(font, at, Text, HorizontalAlignment.Left, -1, size, new Color(Color, alpha));
        }
    }
}
