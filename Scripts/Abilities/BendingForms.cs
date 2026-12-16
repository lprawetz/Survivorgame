using Godot;
using System;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    public enum BendingShape
    {
        /// <summary>Ein Stein bricht aus dem Boden (Steinwurf): Risse, der Brocken hebt sich, Geröll fällt.</summary>
        RockBurst,
        /// <summary>Der Boden wellt sich von außen nach innen und trägt Gegner heran (Ruf der Tiefe).</summary>
        GroundWave,
        /// <summary>Eine Seele fährt von oben in einen Knochenhaufen und erhebt ihn (Seelenernte).</summary>
        SoulIntoBones,
        /// <summary>Eine Glocke formt sich aus Seelenlicht über dem Besitzer und schlägt (Totenglocke).</summary>
        SoulBell,
        /// <summary>Dauerhafter Kreis klagender Seelen um den Besitzer (Grabeskälte).</summary>
        SoulCircle,
        /// <summary>Glutlache (Sonnenfunke): brodelnde Lava mit Kruste, aufsteigende Glut.</summary>
        EmberPool,
        /// <summary>Felseinschlag mit Schockwelle (Grollschlag): Risse, Ring aus Geröll, Splitter.</summary>
        Shockwave,
        /// <summary>Sensenhieb im Halbkreis (Seelenschnitt): Klinge fegt durch, Seelenlicht zieht nach.</summary>
        ScytheSweep,
    }

    /// <summary>
    /// Gezeichnete Formen des Elementarbendings: das Element nimmt die Gestalt an, die die Fähigkeit
    /// beschreibt (siehe Docs/Elementarbending.md). Rein visuell – Schaden und Wirkung bleiben in der Fähigkeit.
    /// Farben aus der Spielpalette.
    /// </summary>
    public partial class BendingForm : Node2D
    {
        public BendingShape Shape;
        public float   Radius    = 100f;
        public float   Duration  = 0.4f;   // < 0: bleibt, bis Close() aufgerufen wird
        public Vector2 Direction = Vector2.Right;
        public Node2D  Follow;
        public Action<BendingForm> OnEnd;

        private float _age;
        private float _closing = -1f;      // ≥ 0: blendet aus
        private float _seed;

        private static readonly Color Earth1 = new("CFAB77"), Earth2 = new("9F5F3A"), Stone3 = new("737058"), Stone2 = new("555440");
        private static readonly Color Soul6 = new("EEA2D4"), Soul5 = new("C95BBA"), Soul4 = new("9B2F9D"), Pale = new("D6EDEE");
        private static readonly Color Bone  = new(0.92f, 0.9f, 0.82f);
        private static readonly Color Fire1 = new("AD3202"), Fire2 = new("CB5204"), Fire3 = new("EA7105"), Amber4 = new("FDCA3A"), Amber5 = new("FFEC95"), Crust = new("332039");

        private const float CloseTime = 0.4f;

        public static BendingForm Create(BendingShape shape, Vector2 at, float radius = 100f, float duration = 0.4f) =>
            new() { Shape = shape, GlobalPosition = at, Radius = radius, Duration = duration };

        /// <summary>Dauerhafte Form ausblenden und entfernen.</summary>
        public void Close() { if (_closing < 0f) _closing = 0f; }

        public override void _Ready()
        {
            _seed  = GD.Randf() * 100f;
            ZIndex = Shape is BendingShape.RockBurst or BendingShape.GroundWave or BendingShape.EmberPool or BendingShape.Shockwave ? -4 : 4;
            if (Shape == BendingShape.Shockwave) ElementFx.Dissolve(this, GlobalPosition, DamageElement.Earth, 10f, 14, 120f);
            if (Follow != null && IsInstanceValid(Follow)) GlobalPosition = Follow.GlobalPosition;

            switch (Shape)
            {
                case BendingShape.RockBurst:
                    ElementFx.Dissolve(this, GlobalPosition, DamageElement.Earth, 8f, 6, 70f);
                    break;
                case BendingShape.SoulBell:
                    // Das Seelenlicht sammelt sich dort, wo die Glocke entsteht
                    ElementFx.Gather(this, GlobalPosition + BellOffset, DamageElement.Death, 40f, 14, 0.16f);
                    break;
            }
        }

        private static readonly Vector2 BellOffset = new(0, -46);

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _age += dt;
            if (Shape == BendingShape.EmberPool) EmitEmbers(dt);
            if (Follow != null)
            {
                if (IsInstanceValid(Follow)) GlobalPosition = Follow.GlobalPosition;
                else if (Duration < 0f) Close();
            }
            if (_closing >= 0f)
            {
                _closing += dt;
                if (_closing >= CloseTime) { QueueFree(); return; }
            }
            else if (Duration >= 0f && _age >= Duration)
            {
                Finish();
                return;
            }
            QueueRedraw();
        }

        private void Finish()
        {
            switch (Shape)
            {
                case BendingShape.SoulIntoBones:
                    ElementFx.Dissolve(this, GlobalPosition, DamageElement.Death, 10f, 10, 60f);
                    break;
                case BendingShape.SoulBell:
                    ElementFx.Dissolve(this, GlobalPosition + BellOffset, DamageElement.Death, 14f, 12, 50f);
                    break;
            }
            OnEnd?.Invoke(this);
            QueueFree();
        }

        private float CloseFade => _closing < 0f ? 1f : 1f - _closing / CloseTime;

        public override void _Draw()
        {
            float t = Duration > 0f ? Mathf.Clamp(_age / Duration, 0f, 1f) : 0f;
            switch (Shape)
            {
                case BendingShape.RockBurst:     DrawRockBurst(t);     break;
                case BendingShape.GroundWave:    DrawGroundWave(t);    break;
                case BendingShape.SoulIntoBones: DrawSoulIntoBones(t); break;
                case BendingShape.SoulBell:      DrawSoulBell(t);      break;
                case BendingShape.SoulCircle:    DrawSoulCircle();     break;
                case BendingShape.EmberPool:     DrawEmberPool(t);     break;
                case BendingShape.Shockwave:     DrawShockwave(t);     break;
                case BendingShape.ScytheSweep:   DrawScytheSweep(t);   break;
            }
        }

        // ─── Steinwurf: Stein bricht aus dem Boden ──────────────────────────

        private void DrawRockBurst(float t)
        {
            float a = 1f - t * t;
            // Risse im Boden, sternförmig um die Bruchstelle
            for (int i = 0; i < 5; i++)
            {
                float ang = _seed + i * Mathf.Tau / 5f + Mathf.Sin(_seed * (i + 1)) * 0.4f;
                Vector2 d = Vector2.FromAngle(ang);
                float len = 7f + 5f * Mathf.Abs(Mathf.Sin(_seed + i * 1.7f));
                Vector2 mid = d * len * 0.55f + d.Orthogonal() * 1.5f;
                DrawLine(Vector2.Zero, mid.Round(), new Color(Stone2, a), 1.5f);
                DrawLine(mid.Round(), (d * len).Round(), new Color(Stone2, a * 0.7f), 1f);
            }
            // Loch, aus dem der Stein gebrochen ist
            DrawCircle(Vector2.Zero, 4f, new Color(Stone2, a * 0.8f));
            // Der Brocken hebt sich in der ersten Hälfte aus dem Boden
            if (t < 0.55f)
            {
                float rise = Mathf.Sin(t / 0.55f * Mathf.Pi * 0.5f);
                Vector2 c = new(0, Mathf.Round(4f - rise * 12f));
                var rock = new[] { c + new Vector2(-6, 1), c + new Vector2(-4, -4), c + new Vector2(2, -6), c + new Vector2(6, -2), c + new Vector2(5, 4), c + new Vector2(-2, 5) };
                DrawColoredPolygon(rock, Stone3);
                DrawLine(c + new Vector2(-4, -4), c + new Vector2(2, -6), Earth1, 1.5f);
                DrawPolyline(new[] { rock[0], rock[1], rock[2], rock[3], rock[4], rock[5], rock[0] }, Stone2, 1f);
            }
        }

        // ─── Ruf der Tiefe: Bodenwelle trägt Gegner heran ───────────────────

        private void DrawGroundWave(float t)
        {
            // Drei Wellen laufen kurz nacheinander von außen nach innen
            for (int w = 0; w < 3; w++)
            {
                float wt = Mathf.Clamp((t - w * 0.15f) / 0.7f, 0f, 1f);
                if (wt <= 0f || wt >= 1f) continue;
                float r = Mathf.Lerp(Radius, 16f, wt * wt);
                float a = Mathf.Sin(wt * Mathf.Pi) * (1f - w * 0.25f);
                int bumps = Mathf.Max(10, (int)(r / 9f));
                for (int i = 0; i < bumps; i++)
                {
                    float ang = (i + (w % 2) * 0.5f) * Mathf.Tau / bumps + _seed;
                    Vector2 d = Vector2.FromAngle(ang);
                    Vector2 p = (d * r).Round();
                    float h = 3f + 2f * Mathf.Sin(ang * 3f + _age * 12f);
                    // Erdhügel: dunkler Rücken nach innen, heller Kamm nach außen
                    DrawCircle(p, h, new Color(Earth2, a * 0.85f));
                    DrawCircle(p + d * 1.5f - new Vector2(0, 1), h * 0.55f, new Color(Earth1, a));
                }
                DrawArc(Vector2.Zero, r + 5f, 0f, Mathf.Tau, Mathf.Max(24, bumps * 2), new Color(Stone2, a * 0.35f), 2f);
            }
        }

        // ─── Seelenernte: Seele fährt in die Knochen ────────────────────────

        private void DrawSoulIntoBones(float t)
        {
            // Knochenhaufen am Boden
            float boneA = 0.4f + 0.6f * t;
            DrawLine(new Vector2(-7, 4), new Vector2(5, 7), new Color(Bone, boneA), 2f);
            DrawLine(new Vector2(-4, 8), new Vector2(7, 3), new Color(Bone, boneA), 2f);
            DrawCircle(new Vector2(-1, 2), 3.5f, new Color(Bone, boneA));
            // Glimmen, sobald die Seele ankommt
            if (t > 0.6f)
            {
                float g = (t - 0.6f) / 0.4f;
                DrawCircle(new Vector2(0, 4), 6f + 8f * g, new Color(Soul5, 0.35f * (1f - g * 0.5f)));
            }
            // Die Seele schraubt sich von oben herab
            float st = Mathf.Min(1f, t / 0.75f);
            float e = st * st;
            Vector2 wisp = new Vector2(Mathf.Sin(st * Mathf.Tau * 1.5f + _seed) * 12f * (1f - e), Mathf.Lerp(-56f, 3f, e)).Round();
            float wa = st < 1f ? 1f : 1f - (t - 0.75f) / 0.25f;
            DrawCircle(wisp, 7f, new Color(Soul5, 0.3f * wa));
            DrawRect(new Rect2(wisp - new Vector2(3, 3), new Vector2(6, 6)), new Color(Soul6, wa));
            DrawRect(new Rect2(wisp - new Vector2(1, 1), new Vector2(2, 2)), new Color(Pale, wa));
            // Schweif
            for (int i = 1; i <= 4; i++)
            {
                float pt = Mathf.Max(0f, st - i * 0.06f);
                float pe = pt * pt;
                Vector2 tp = new Vector2(Mathf.Sin(pt * Mathf.Tau * 1.5f + _seed) * 12f * (1f - pe), Mathf.Lerp(-56f, 3f, pe)).Round();
                DrawRect(new Rect2(tp - new Vector2(1.5f, 1.5f), new Vector2(3, 3)), new Color(Soul5, wa * (0.7f - i * 0.15f)));
            }
        }

        // ─── Totenglocke: Glocke aus Seelenlicht ────────────────────────────

        private void DrawSoulBell(float t)
        {
            float form = Mathf.Clamp(t / 0.25f, 0f, 1f);                  // formt sich
            float fade = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;            // löst sich auf
            float a = form * fade;
            float swing = t < 0.25f ? 0f : Mathf.Sin((t - 0.25f) * 22f) * 0.35f * (1f - t);

            DrawSetTransform(BellOffset + new Vector2(0, -10), swing, Vector2.One);
            Vector2 o = new(0, 10); // Drehpunkt oben an der Glocke
            var bell = new[]
            {
                o + new Vector2(-4, -10), o + new Vector2(4, -10), o + new Vector2(8, -4), o + new Vector2(9, 6),
                o + new Vector2(14, 12), o + new Vector2(-14, 12), o + new Vector2(-9, 6), o + new Vector2(-8, -4),
            };
            DrawCircle(o, 22f, new Color(Soul5, 0.18f * a));
            DrawColoredPolygon(bell, new Color(Soul4, 0.45f * a));
            var outline = new Vector2[bell.Length + 1];
            for (int i = 0; i < bell.Length; i++) outline[i] = bell[i];
            outline[^1] = bell[0];
            DrawPolyline(outline, new Color(Soul6, a), 2f);
            DrawLine(o + new Vector2(-12, 11), o + new Vector2(12, 11), new Color(Pale, a), 1.5f);
            DrawLine(o + new Vector2(0, -14), o + new Vector2(0, -10), new Color(Soul6, a), 2f);          // Aufhängung
            DrawCircle(o + new Vector2(-swing * 18f, 13), 2.5f, new Color(Pale, a));                        // Klöppel
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        // ─── Grabeskälte: Kreis klagender Seelen ────────────────────────────

        private void DrawSoulCircle()
        {
            float fadeIn = Mathf.Clamp(_age / 0.5f, 0f, 1f);
            float a = fadeIn * CloseFade;
            if (a <= 0f) return;
            int n = Mathf.Clamp((int)(Radius / 22f), 6, 14);
            float spin = _age * 0.55f;
            for (int i = 0; i < n; i++)
            {
                float ang = spin + i * Mathf.Tau / n;
                float wob = Mathf.Sin(_age * 2.3f + i * 1.9f);
                Vector2 p = (Vector2.FromAngle(ang) * (Radius * 0.9f + wob * 6f)).Round();
                float sa = a * (0.55f + 0.25f * Mathf.Sin(_age * 3f + i));
                // Schweif gegen die Laufrichtung
                for (int k = 1; k <= 3; k++)
                {
                    Vector2 tp = (Vector2.FromAngle(ang - k * 0.07f) * (Radius * 0.9f + wob * 6f)).Round();
                    DrawRect(new Rect2(tp - new Vector2(1.5f, 1.5f), new Vector2(3, 3)), new Color(Soul5, sa * (0.5f - k * 0.12f)));
                }
                // Seele: Kopf mit klagendem Gesicht, ausfransender Körper
                DrawCircle(p, 7f, new Color(Soul5, sa * 0.25f));
                DrawRect(new Rect2(p + new Vector2(-3, -4), new Vector2(6, 6)), new Color(Pale, sa));
                DrawRect(new Rect2(p + new Vector2(-2, 2), new Vector2(4, 3)), new Color(Soul6, sa * 0.8f));
                DrawRect(new Rect2(p + new Vector2(-1, 5), new Vector2(2, 2)), new Color(Soul5, sa * 0.6f));
                DrawRect(new Rect2(p + new Vector2(-2, -2), new Vector2(1, 1)), new Color(Soul4, sa));    // Augen
                DrawRect(new Rect2(p + new Vector2(1, -2), new Vector2(1, 1)), new Color(Soul4, sa));
                DrawRect(new Rect2(p + new Vector2(-1, 0), new Vector2(2, 1)), new Color(Soul4, sa));    // klagender Mund
            }
        }

        // ─── Sonnenfunke: Glutlache ─────────────────────────────────────────

        private float _emberTimer;

        private void EmitEmbers(float dt)
        {
            _emberTimer -= dt;
            if (_emberTimer > 0f || _closing >= 0f) return;
            _emberTimer = 0.12f;
            Vector2 off = Vector2.FromAngle(GD.Randf() * Mathf.Tau) * Radius * 0.7f * Mathf.Sqrt(GD.Randf());
            ElementFx.Dissolve(this, GlobalPosition + new Vector2(off.X, off.Y * 0.6f), DamageElement.Fire, 2f, 1, 25f);
        }

        private void DrawEmberPool(float t)
        {
            float a = Mathf.Clamp(_age / 0.15f, 0f, 1f) * (t < 0.8f ? 1f : 1f - (t - 0.8f) / 0.2f);
            float r = Radius * (0.85f + 0.15f * Mathf.Min(1f, _age / 0.25f));
            DrawSetTransform(Vector2.Zero, 0f, new Vector2(1f, 0.6f)); // flach auf dem Boden
            DrawCircle(Vector2.Zero, r, new Color(Crust, 0.55f * a));
            DrawCircle(Vector2.Zero, r * 0.86f, new Color(Fire1, 0.75f * a));
            // Brodelnde Flecken, die sich langsam bewegen
            for (int i = 0; i < 7; i++)
            {
                float ang = _seed + i * 0.9f + _age * (0.3f + i * 0.05f);
                float d = r * (0.15f + 0.5f * Mathf.Abs(Mathf.Sin(_seed * 3f + i)));
                Vector2 p = (Vector2.FromAngle(ang) * d).Round();
                float br = r * (0.18f + 0.06f * Mathf.Sin(_age * 5f + i * 2f));
                DrawCircle(p, br, new Color(i % 2 == 0 ? Fire3 : Fire2, 0.85f * a));
                DrawCircle(p, br * 0.45f, new Color(Amber4, 0.9f * a));
            }
            // Blasen, die aufplatzen
            for (int i = 0; i < 3; i++)
            {
                float bt = (_age * 1.6f + i * 0.33f) % 1f;
                Vector2 p = (Vector2.FromAngle(_seed * 7f + i * 2.1f + Mathf.Floor(_age * 1.6f + i * 0.33f)) * r * 0.5f).Round();
                DrawArc(p, 2f + bt * 4f, 0f, Mathf.Tau, 10, new Color(Amber5, (1f - bt) * a), 1f);
            }
            DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 32, new Color(Crust, 0.8f * a), 2f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        // ─── Grollschlag: Felseinschlag mit Schockwelle ─────────────────────

        private void DrawShockwave(float t)
        {
            float a = 1f - t * t;
            // Risse vom Einschlagpunkt
            for (int i = 0; i < 7; i++)
            {
                float ang = _seed + i * Mathf.Tau / 7f;
                Vector2 d = Vector2.FromAngle(ang);
                float len = Radius * (0.45f + 0.25f * Mathf.Abs(Mathf.Sin(_seed + i * 2.3f))) * Mathf.Min(1f, t * 4f);
                Vector2 bend = d.Orthogonal() * 4f * Mathf.Sin(i * 1.7f);
                DrawLine(Vector2.Zero, (d * len * 0.5f + bend).Round(), new Color(Stone2, a), 2f);
                DrawLine((d * len * 0.5f + bend).Round(), (d * len).Round(), new Color(Stone2, a * 0.7f), 1f);
            }
            DrawCircle(Vector2.Zero, 6f, new Color(Stone2, a));
            // Ring aus aufgeworfenem Geröll läuft nach außen
            float rr = Radius * Mathf.Sqrt(t);
            int chunks = Mathf.Max(10, (int)(rr / 7f));
            for (int i = 0; i < chunks; i++)
            {
                Vector2 d = Vector2.FromAngle(_seed + i * Mathf.Tau / chunks);
                Vector2 p = (d * rr).Round();
                float s = 3f + 2f * Mathf.Abs(Mathf.Sin(i * 2.7f + _seed));
                DrawRect(new Rect2(p - new Vector2(s, s) * 0.5f, new Vector2(s, s)), new Color(i % 3 == 0 ? Earth1 : Stone3, a));
            }
            DrawArc(Vector2.Zero, rr, 0f, Mathf.Tau, 40, new Color(Earth2, a * 0.5f), 3f);
        }

        // ─── Seelenschnitt: Sensenhieb im Halbkreis ─────────────────────────

        private void DrawScytheSweep(float t)
        {
            float a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            float baseAng = Direction.Angle();
            float sweep = Mathf.Min(1f, t / 0.6f);                     // Klinge fegt in 60 % der Zeit durch
            float from = baseAng - Mathf.Pi / 2f, to = from + Mathf.Pi * sweep;
            // Nachziehendes Seelenlicht (breite, verblassende Bögen)
            for (int k = 0; k < 3; k++)
            {
                float rr = Radius * (0.62f + k * 0.14f);
                DrawArc(Vector2.Zero, rr, from, to, 24, new Color(k == 1 ? Soul6 : Soul5, a * (0.55f - k * 0.12f)), 4f - k);
            }
            // Die Sensenklinge: Mondsichel an der Spitze des Hiebs
            Vector2 d = Vector2.FromAngle(to);
            Vector2 tip = d * Radius * 0.9f;
            Vector2 back = d * Radius * 0.45f;
            Vector2 side = d.Orthogonal();
            var blade = new[] { back, back + side * 12f, tip + side * 3f, tip };
            DrawColoredPolygon(blade, new Color(Pale, a));
            DrawPolyline(new[] { back, back + side * 12f, tip + side * 3f, tip, back }, new Color(Soul4, a), 1f);
            DrawLine(Vector2.Zero, back, new Color(Bone, a * 0.8f), 2f); // Stiel
        }
    }
}
