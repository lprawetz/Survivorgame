using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Lebensenergie eines besiegten Untoten: ein dickes rotes Licht mit kurzem Schweif, das in flachen
    /// Schlangenlinien mit mittlerer Geschwindigkeit zu seinem Bannkreis fliegt und ihn dort auflädt.
    /// Ist der Kreis inzwischen zerbrochen, sucht es sich über <see cref="Retarget"/> einen anderen.
    /// </summary>
    public partial class LifeOrb : Node2D
    {
        public const float Speed = 260f;

        public BanStele Target { get; set; }
        /// <summary>Liefert einen anderen intakten Kreis (oder null, dann verlischt das Licht).</summary>
        public System.Func<Vector2, BanStele> Retarget { get; set; }

        private const int   TrailLength = 9;
        private const float Amplitude   = 16f;     // flach: Ausschlag quer zur Flugbahn
        private const float Wavelength  = 150f;

        private readonly Queue<Vector2> _trail = new();
        private Vector2 _base;           // Position auf der geraden Bahn
        private float   _travelled, _phase, _time, _fade = -1f;

        private static readonly Color Core  = new("FF9FA2");   // Gefahr_5
        private static readonly Color Glow  = new("F90C17");   // Gefahr_4
        private static readonly Color Deep  = new("C50520");   // Gefahr_3

        public override void _Ready()
        {
            ZIndex = 25; ZAsRelative = false;
            _base  = GlobalPosition;
            _phase = (float)GD.RandRange(0.0, Mathf.Tau);
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _time += dt;
            QueueRedraw();

            if (_fade >= 0f)
            {
                _fade += dt;
                if (_trail.Count > 0) _trail.Dequeue();
                if (_fade > 0.35f) QueueFree();
                return;
            }

            if (Target == null || !IsInstanceValid(Target) || Target.Broken)
            {
                Target = Retarget?.Invoke(GlobalPosition);
                if (Target == null) { _fade = 0f; return; }
            }

            Vector2 goal = Target.Foot;
            Vector2 to   = goal - _base;
            float   dist = to.Length();
            float   step = Speed * dt;
            if (dist <= step + 4f)
            {
                if (!Target.Absorb())
                {
                    Target = null;          // im selben Moment gefallen: nächster Kreis
                    return;
                }
                _fade = 0f;
                return;
            }

            Vector2 dir = to / dist;
            _base      += dir * step;
            _travelled += step;
            // Schlangenlinie, die zum Ziel hin ausläuft, damit das Licht genau im Kreis landet
            float damp  = Mathf.Clamp(dist / 120f, 0f, 1f);
            float side  = Mathf.Sin(_phase + _travelled / Wavelength * Mathf.Tau) * Amplitude * damp;
            Vector2 pos = _base + new Vector2(-dir.Y, dir.X) * side;

            _trail.Enqueue(GlobalPosition);
            while (_trail.Count > TrailLength) _trail.Dequeue();
            GlobalPosition = pos;
        }

        public override void _Draw()
        {
            float a = _fade < 0f ? 1f : Mathf.Clamp(1f - _fade / 0.35f, 0f, 1f);
            float pulse = 0.85f + 0.15f * Mathf.Sin(_time * 14f);

            // Schweif: ältester Punkt zuerst, wird zur Kugel hin dicker
            int i = 0, n = _trail.Count;
            foreach (Vector2 p in _trail)
            {
                float k = (i + 1f) / (n + 1f);
                DrawCircle(ToLocal(p), 2f + 4f * k, new Color(Deep, 0.55f * k * a));
                i++;
            }

            DrawCircle(Vector2.Zero, 13f * pulse, new Color(Glow, 0.22f * a));
            DrawCircle(Vector2.Zero, 8.5f, new Color(Glow, 0.9f * a));
            DrawCircle(Vector2.Zero, 5f, new Color(Core, a));
        }
    }
}
