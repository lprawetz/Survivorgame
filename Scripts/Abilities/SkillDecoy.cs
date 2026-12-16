using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Köder (Thaliras Spiegelbild): Gegner im TauntRadius laufen auf ihn statt auf die Spieler zu –
    /// auch solche, die noch umherstreifen und die Gruppe gar nicht bemerkt haben (sie werden
    /// aufmerksam und kommen zum Köder). Er nimmt keinen Schaden und verschwindet nach Lifetime.
    /// OnPulse wird im Takt aufgerufen (z. B. Wasserschaden um den Köder), OnEnd am Ende (z. B. Zerspringen).
    ///
    /// Auch Diener (SkillMinion mit LureRadius &gt; 0) sind Köder: Gegner in ihrer Nähe greifen sie an.
    /// </summary>
    public partial class SkillDecoy : Node2D
    {
        private static readonly List<SkillDecoy> Active = new();

        public new Player Owner;
        public float  TauntRadius   = 260f;
        public float  Lifetime      = 4f;
        public float  PulseInterval = 1f;
        public Color  Color         = new(0.45f, 0.75f, 1f);
        public Texture2D Texture;

        public Action<SkillDecoy> OnPulse;
        public Action<SkillDecoy> OnEnd;

        private float _age;
        private float _pulse;

        /// <summary>Nächster Köder in Reichweite einer Gegnerposition (oder null).</summary>
        public static Vector2? FindLure(Vector2 enemyPos, bool minions = true)
        {
            Vector2? best = null;
            float bestD = float.MaxValue;
            foreach (var d in Active)
            {
                float dist = d.GlobalPosition.DistanceSquaredTo(enemyPos);
                if (dist <= d.TauntRadius * d.TauntRadius && dist < bestD) { bestD = dist; best = d.GlobalPosition; }
            }
            if (minions) foreach (var m in SkillMinion.Lures)
            {
                if (!IsInstanceValid(m)) continue;
                float dist = m.GlobalPosition.DistanceSquaredTo(enemyPos);
                if (dist <= m.LureRadius * m.LureRadius && dist < bestD) { bestD = dist; best = m.GlobalPosition; }
            }
            return best;
        }

        private float _alertTimer;

        /// <summary>Umherstreifende Gegner im Umkreis werden aufmerksam (auf den Besitzer) und laufen so zum Köder.</summary>
        private void AlertWanderers()
        {
            if (Owner == null || !IsInstanceValid(Owner) || Owner.IsDead) return;
            foreach (var e in Targeting.EnemiesInRadius(GlobalPosition, TauntRadius))
                if (!e.IsEngaged && !e.Stationary) e.PullAggro(Owner, alertPack: false);
        }

        public override void _Ready()
        {
            Active.Add(this);
            ZIndex = 2;
            TextureFilter = TextureFilterEnum.Nearest; // Pixel-Sprites scharf zeichnen
            _pulse = PulseInterval;
        }

        public override void _ExitTree() => Active.Remove(this);

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            _age += dt;
            if (_age >= Lifetime) { OnEnd?.Invoke(this); QueueFree(); return; }
            _pulse -= dt;
            if (_pulse <= 0f) { _pulse = PulseInterval; OnPulse?.Invoke(this); }
            _alertTimer -= dt;
            if (_alertTimer <= 0f) { _alertTimer = 0.25f; AlertWanderers(); }
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (Water && Texture != null) { DrawWaterFigure(); return; }
            float fade    = Mathf.Clamp((Lifetime - _age) / 0.5f, 0f, 1f) * Mathf.Clamp(_age / 0.3f, 0f, 1f);
            float shimmer = 0.6f + 0.4f * Mathf.Sin(_age * 9f);
            DrawCircle(new Vector2(0, 20), 16f, new Color(Color, 0.25f * fade));
            if (Texture != null)
            {
                // Gleiche Größe wie die Spielfigur (Sprite2D zeichnet 1:1)
                Vector2 size = Texture.GetSize();
                DrawTextureRect(Texture, new Rect2(-size / 2f, size), false, new Color(Color.Lerp(Colors.White, 0.4f), 0.55f * shimmer * fade));
            }
            else
            {
                DrawCircle(Vector2.Zero, 14f, new Color(Color, 0.5f * shimmer * fade));
            }
            DrawArc(Vector2.Zero, 30f, 0f, Mathf.Tau, 32, new Color(Color, 0.5f * fade), 1.5f);
        }

        // ─── Gestalt aus Wasser (Thaliras Spiegelbild) ──────────────────────

        /// <summary>Zeichnet den Köder als Gestalt aus Wasser: steigt aus einer Pfütze, wogt und zerfließt am Ende.</summary>
        public bool Water;

        private static readonly Color WaterLight = new("86CAF4"), WaterMid = new("45A2EC"), WaterDeep = new("2279DC"), Foam = new("D6EDEE");
        private float _dripTimer;

        public override void _Process(double delta)
        {
            if (!Water) return;
            _dripTimer -= (float)delta;
            if (_dripTimer <= 0f && _age > 0.35f)
            {
                _dripTimer = 0.18f;
                float h = Texture != null ? Texture.GetSize().Y : 32f;
                Vector2 at = GlobalPosition + new Vector2((float)GD.RandRange(-8, 8), (float)GD.RandRange(-h * 0.3f, h * 0.3f));
                ElementFx.Dissolve(this, at, DamageElement.Water, 1f, 1, 15f); // Tropfen perlen ab
            }
        }

        private void DrawWaterFigure()
        {
            Vector2 size = Texture.GetSize();
            float rise = Mathf.Clamp(_age / 0.35f, 0f, 1f);                         // steigt aus der Pfütze
            float melt = Mathf.Clamp((_age - (Lifetime - 0.45f)) / 0.45f, 0f, 1f);  // zerfließt am Ende
            float feet = size.Y / 2f;

            // Pfütze: wächst beim Entstehen, breitet sich beim Zerfließen aus
            float pw = 14f + 6f * rise + 12f * melt;
            DrawSetTransform(new Vector2(0, feet - 2f), 0f, new Vector2(1f, 0.35f));
            DrawCircle(Vector2.Zero, pw, new Color(WaterDeep, 0.45f * (1f - melt * 0.6f)));
            DrawArc(Vector2.Zero, pw, 0f, Mathf.Tau, 24, new Color(WaterLight, 0.6f * (1f - melt)), 2f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

            // Sichtbar ist nur der Teil, der schon aus der Pfütze gestiegen ist und noch nicht zerflossen
            float visible = size.Y * rise * (1f - melt);
            if (visible < 1f) return;
            const int strip = 2;
            Color tint = new(WaterLight.Lerp(Foam, 0.25f), 0.7f);
            for (float y = size.Y - visible; y < size.Y; y += strip)
            {
                float h = Mathf.Min(strip, size.Y - y);
                float wave = Mathf.Round(Mathf.Sin(_age * 7f + y * 0.35f) * 1.5f * (1f + melt * 3f));
                var dst = new Rect2(new Vector2(-size.X / 2f + wave, -size.Y / 2f + y), new Vector2(size.X, h));
                DrawTextureRectRegion(Texture, dst, new Rect2(0, y, size.X, h), tint);
            }
            // Glanzlinie an der Wasseroberfläche (Oberkante der Gestalt)
            if (rise < 1f)
            {
                float top = -size.Y / 2f + size.Y - visible;
                DrawLine(new Vector2(-size.X * 0.3f, top), new Vector2(size.X * 0.3f, top), new Color(Foam, 0.8f), 1f);
            }
            DrawArc(Vector2.Zero, 30f, 0f, Mathf.Tau, 32, new Color(WaterMid, 0.35f * (1f - melt)), 1.5f);
        }
    }
}
