using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Kurzer, aufsteigender Text in der Welt (z. B. Element-Reaktionen, Schadenszahlen).
    /// Gedrosselt, damit bei vielen Gegnern keine Textwand entsteht. Schadenszahlen haben
    /// eine eigene, höhere Drossel, damit sie die Reaktions-Texte nicht verdrängen.
    /// </summary>
    public partial class FloatingText : Node2D
    {
        private const int   MaxPerSecond       = 8;
        private const int   MaxDamagePerSecond = 40;
        private static ulong _windowStart, _damageWindowStart;
        private static int   _countInWindow, _damageCountInWindow;
        private static readonly RandomNumberGenerator Rng = new();

        public string Text     { get; set; } = "";
        public Color  Color    { get; set; } = Colors.White;
        public int    FontSize { get; set; } = 13;
        public float  Lifetime { get; set; } = 0.9f;
        public float  Rise     { get; set; } = 40f;

        private float _age;

        public static void Spawn(Node caller, Vector2 position, string text, Color color)
        {
            ulong now = Time.GetTicksMsec();
            if (now - _windowStart > 1000) { _windowStart = now; _countInWindow = 0; }
            if (++_countInWindow > MaxPerSecond) return;

            var label = new FloatingText { Text = text, Color = color, GlobalPosition = position + new Vector2(0, -26) };
            GameWorld.AddToWorld(caller, label);
        }

        /// <summary>Schadenszahl (nur wenn in den Optionen eingeschaltet). Leicht versetzt, damit
        /// sich Zahlen bei schnellen Treffern nicht genau überdecken.</summary>
        public static void SpawnDamage(Node caller, Vector2 position, float amount, Color color, bool big = false)
        {
            if (!Core.GameplaySettings.ShowDamageNumbers || amount < 0.5f) return;
            ulong now = Time.GetTicksMsec();
            if (now - _damageWindowStart > 1000) { _damageWindowStart = now; _damageCountInWindow = 0; }
            if (++_damageCountInWindow > MaxDamagePerSecond) return;

            Vector2 jitter = new(Rng.RandfRange(-10f, 10f), Rng.RandfRange(-6f, 2f));
            var label = new FloatingText
            {
                Text = FormatAmount(amount), Color = color,
                FontSize = big ? 16 : 11, Lifetime = 0.7f, Rise = 30f,
                GlobalPosition = position + jitter,
            };
            GameWorld.AddToWorld(caller, label);
        }

        private static string FormatAmount(float amount) =>
            amount >= 10000f ? $"{amount / 1000f:0}k" :
            amount >= 1000f  ? $"{amount / 1000f:0.0}k" :
            Mathf.RoundToInt(amount).ToString();

        public override void _Ready() => ZIndex = 20;

        public override void _Process(double delta)
        {
            _age += (float)delta;
            if (_age >= Lifetime) { QueueFree(); return; }
            Position += new Vector2(0, -Rise * (float)delta);
            QueueRedraw();
        }

        public override void _Draw()
        {
            float alpha = 1f - Mathf.Clamp((_age - Lifetime * 0.5f) / (Lifetime * 0.5f), 0f, 1f);
            var font = ThemeDB.FallbackFont;
            Vector2 textSize = font.GetStringSize(Text, HorizontalAlignment.Left, -1, FontSize);
            Vector2 at = new(-textSize.X / 2f, 0);
            DrawStringOutline(font, at, Text, HorizontalAlignment.Left, -1, FontSize, 4, new Color(0, 0, 0, alpha));
            DrawString(font, at, Text, HorizontalAlignment.Left, -1, FontSize, new Color(Color, alpha));
        }
    }
}
