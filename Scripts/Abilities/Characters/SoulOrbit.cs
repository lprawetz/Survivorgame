using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Morvaines Seelen sichtbar: Jede gesammelte Seele kreist als kleines Licht um ihn (bis 16 sichtbar,
    /// danach wird der Schwarm dichter und heller). Ist der Vorrat voll, ziehen die Seelen enger und
    /// schneller, ein pulsierender Ring und aufsteigende Funken zeigen: Der Seelensturm ist bereit.
    /// Hier wird auch die Spezial-Taste abgefragt (im Bild-Takt, Tastendrücke gelten ein Bild lang).
    /// </summary>
    public partial class SoulOrbit : Node2D
    {
        public Player Caster { get; set; }

        private const int MaxVisible = 16;
        // Palette Tod_3 … Tod_6
        private static readonly Color Dim    = new("9B2F9D");
        private static readonly Color Bright = new("C95BBA");
        private static readonly Color Glow   = new("EEA2D4");

        private sealed class Wisp { public float Angle, Radius, Speed, Bob, Phase, Appear; }
        private readonly List<Wisp> _wisps = new();
        private readonly List<(Vector2 Pos, float Life)> _sparks = new();
        private float _time, _readyTime, _sparkTimer;
        private bool  _wasReady;

        private SoulsTrait Trait => Caster?.Abilities?.Trait as SoulsTrait;

        public override void _Ready()
        {
            ZIndex = 3;
            ShowBehindParent = false;
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _time += dt;
            var trait = Trait;
            if (Caster == null || !IsInstanceValid(Caster) || trait == null) { Visible = false; return; }
            Visible = !Caster.IsDead;

            // Spezial-Taste: Seelensturm, wenn voll
            if (PlayerInputManager.Instance?.IsSpecialJustPressed(Caster.PlayerIndex) == true && trait.TryStorm())
            {
                // Die Seelen fahren in den Sturm: auseinanderstieben lassen
                foreach (var w in _wisps)
                    ElementFx.Dissolve(Caster, Caster.GlobalPosition + Vector2.FromAngle(w.Angle) * w.Radius, DamageElement.Death, 4f, 2, 140f);
                _wisps.Clear();
            }

            bool ready = trait.Ready && !trait.InRush;
            if (ready && !_wasReady)
            {
                _readyTime = 0f;
                FloatingText.Spawn(Caster, Caster.GlobalPosition + new Vector2(0, -46),
                    $"Seelensturm bereit [{PlayerInputManager.Instance?.SpecialLabel(Caster.PlayerIndex)}]", Glow);
                PlayerInputManager.Instance?.Rumble(Caster.PlayerIndex, 0.3f, 0.1f, 0.15f);
            }
            _wasReady = ready;
            if (ready) _readyTime += dt;

            // Anzahl sichtbarer Seelen folgt dem Vorrat (anteilig, damit es bei hoher Schwelle nicht überquillt)
            int want = Mathf.Clamp(Mathf.CeilToInt(trait.Souls / Mathf.Max(1f, trait.Threshold) * MaxVisible), trait.Souls > 0f ? 1 : 0, MaxVisible);
            while (_wisps.Count < want)
                _wisps.Add(new Wisp
                {
                    Angle = GD.Randf() * Mathf.Tau, Radius = 26f + GD.Randf() * 12f, Speed = 1.4f + GD.Randf() * 0.9f,
                    Bob = 2f + GD.Randf() * 3f, Phase = GD.Randf() * Mathf.Tau,
                });
            if (_wisps.Count > want) _wisps.RemoveRange(want, _wisps.Count - want);

            foreach (var w in _wisps)
            {
                w.Appear = Mathf.Min(1f, w.Appear + dt * 3f);
                w.Angle += w.Speed * dt * (ready ? 2.2f : 1f);
            }

            // Bereit: Funken steigen auf
            if (ready)
            {
                _sparkTimer -= dt;
                if (_sparkTimer <= 0f)
                {
                    _sparkTimer = 0.07f;
                    _sparks.Add((Vector2.FromAngle(GD.Randf() * Mathf.Tau) * (14f + GD.Randf() * 18f), 0.8f));
                }
            }
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                var (p, life) = _sparks[i];
                life -= dt;
                if (life <= 0f) { _sparks.RemoveAt(i); continue; }
                _sparks[i] = (p + new Vector2(0f, -38f * dt), life);
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            var trait = Trait;
            if (trait == null) return;
            bool ready = trait.Ready && !trait.InRush;
            float squeeze = ready ? 0.75f : 1f;

            if (ready)
            {
                // Pulsierender Ring am Boden
                float pulse = 0.5f + 0.5f * Mathf.Sin(_readyTime * 6f);
                var feet = new Vector2(0f, 6f);
                DrawCircle(feet, 34f, new Color(Dim, 0.10f + 0.10f * pulse));
                DrawArc(feet, 30f + pulse * 6f, 0f, Mathf.Tau, 40, new Color(Glow, 0.35f + 0.4f * pulse), 2f);
            }

            foreach (var w in _wisps)
            {
                float r = w.Radius * squeeze;
                var pos = new Vector2(Mathf.Cos(w.Angle) * r, Mathf.Sin(w.Angle) * r * 0.55f - 10f)
                        + new Vector2(0f, Mathf.Sin(_time * 3f + w.Phase) * w.Bob);
                float a = w.Appear * (ready ? 1f : 0.8f);
                var core = ready ? Glow : Bright;
                DrawCircle(pos, ready ? 4.5f : 3.5f, new Color(Dim, 0.35f * a));
                DrawCircle(pos, ready ? 2.5f : 2f, new Color(core, a));
                // kleiner Schweif gegen die Laufrichtung der Bahn
                var tail = pos - new Vector2(-Mathf.Sin(w.Angle), Mathf.Cos(w.Angle) * 0.55f) * 5f;
                DrawLine(pos, tail, new Color(core, 0.45f * a), 1.5f);
            }

            foreach (var (p, life) in _sparks)
                DrawCircle(p, 1.6f, new Color(Glow, Mathf.Clamp(life / 0.8f, 0f, 1f)));
        }
    }
}
