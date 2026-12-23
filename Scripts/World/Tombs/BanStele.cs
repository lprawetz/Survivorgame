using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Villages;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Eine Bannstele am Rand des Friedhofs. Am Boden liegt ihr Bannkreis, von der Spitze führt ein dunkler
    /// Energiestrahl in hohem Bogen zu einem Siegel der Krypta.
    ///
    /// Jede Lebensenergie (<see cref="LifeOrb"/>) färbt den Kreis von Schwarz ein Stück weiter ins Rote und
    /// lässt ihn heller leuchten. Bei <see cref="Capacity"/> Kugeln explodiert er in einer Druckwelle: Die Stele
    /// kippt, zerbirst in Bruchstücke, die liegen bleiben, und der Strahl reißt ab und zieht sich zur Krypta zurück.
    ///
    /// Der Knoten sitzt <see cref="VillageArt.SortLift"/> über dem Fußpunkt (Y-Sortierung wie die Figuren);
    /// <see cref="Foot"/> ist der Fußpunkt in Weltkoordinaten.
    /// </summary>
    public partial class BanStele : Node2D
    {
        public const int   Capacity     = 40;
        public const float CircleRadius = 95f;
        public const float WaveRadius   = 330f;
        private const float TipHeight   = 108f;     // Strahlursprung über dem Fußpunkt (PlaceGen "stele")

        /// <summary>Siegel an der Krypta, an dem der Strahl endet (Welt).</summary>
        public Vector2 BeamTarget { get; set; }

        public int   Charge      { get; private set; }
        public bool  Broken      { get; private set; }
        public float SpawnTimer  { get; set; }
        public Vector2 Foot      => GlobalPosition + new Vector2(0, VillageArt.SortLift);

        /// <summary>Kreis zerbrochen (für die TombSite).</summary>
        public event System.Action<BanStele> Shattered;

        private Sprite2D _sprite, _shadow;
        private Node2D   _ground, _beam;
        private CollisionShape2D _solid;
        private float _time, _flash, _breakTime = -1f, _shown;   // _shown folgt Charge weich

        // Palette
        private static readonly Color Black   = new("1B051C");   // Neutral_1
        private static readonly Color Red3    = new("C50520");   // Gefahr_3
        private static readonly Color Red4    = new("F90C17");   // Gefahr_4
        private static readonly Color Red5    = new("FF9FA2");   // Gefahr_5
        private static readonly Color Void1   = new("250A3B");   // Tod_1
        private static readonly Color Void2   = new("480B61");   // Tod_2
        private static readonly Color Void4   = new("9B2F9D");   // Tod_4

        /// <summary>Setzt Stele, Kreis und Strahl. <paramref name="solid"/> bekommt die Kollision des Schafts.</summary>
        public void Build(StaticBody2D solid, Node shadows)
        {
            Vector2 foot = new(0, VillageArt.SortLift);

            _ground = new Node2D { Name = "Circle", ZIndex = -6, ZAsRelative = false, Position = foot };
            _ground.Draw += DrawCircle;
            AddChild(_ground);

            if (World.PlaceArt.GetAlways("Stele") is { } def)
            {
                _sprite = VillageArt.MakeFlat(def, foot);
                AddChild(_sprite);
                if (VillageArt.MakeShadow(def, Foot) is { } sh) { shadows.AddChild(sh); _shadow = sh; }
            }

            _beam = new Node2D { Name = "Beam", ZIndex = 30, ZAsRelative = false };
            _beam.Draw += DrawBeam;
            AddChild(_beam);

            _solid = new CollisionShape2D
            {
                Shape    = new CircleShape2D { Radius = 16f },
                Position = solid.ToLocal(Foot) - new Vector2(0, VillageArt.CollisionLift - 6f),
            };
            solid.AddChild(_solid);
        }

        public bool Contains(Vector2 world) => !Broken && world.DistanceTo(Foot) <= CircleRadius;

        /// <summary>Eine Lebensenergie kommt an. Gibt false zurück, wenn die Stele schon gefallen ist.</summary>
        public bool Absorb()
        {
            if (Broken) return false;
            Charge = Mathf.Min(Capacity, Charge + 1);
            _flash = 1f;
            if (Charge >= Capacity) Explode();
            return true;
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _time  += dt;
            _flash  = Mathf.Max(0f, _flash - dt * 3f);
            _shown  = Mathf.MoveToward(_shown, Charge, dt * 12f);
            if (_breakTime >= 0f) _breakTime += dt;
            _ground.QueueRedraw();
            _beam.QueueRedraw();
        }

        // ─── Zerbersten ───────────────────────────────────────────────────

        private void Explode()
        {
            Broken     = true;
            _breakTime = 0f;
            Vector2 at = Foot;

            // Druckwelle: wirft Gegner zurück und verletzt sie – die Spieler bleiben verschont
            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not EnemyBase e || !IsInstanceValid(e) || e.IsDead) continue;
                Vector2 off = e.GlobalPosition - at;
                if (off.Length() > WaveRadius) continue;
                e.ApplyKnockback((off.Length() > 0.01f ? off.Normalized() : Vector2.Right) * 900f);
                e.TakeDamage(70f);
            }
            GameWorld.AddToWorld(this, AbilityEffect.Ring(at, WaveRadius, Red4, 0.55f));
            GameWorld.AddToWorld(this, AbilityEffect.Ring(at, WaveRadius * 0.6f, Red5, 0.4f));
            GameWorld.AddToWorld(this, AbilityEffect.Ring(at, CircleRadius, Red3, 0.3f));
            Core.Sfx.PlayAt(this, "explosion", at, -2f);

            _solid?.QueueFree(); // entfernen statt abschalten: so gibt auch das NavField den Weg frei
            _solid = null;
            Topple();
            Shattered?.Invoke(this);
        }

        /// <summary>Die Stele kippt von der Welle weg und zerspringt beim Aufschlag in Einzelteile.</summary>
        private void Topple()
        {
            if (_sprite == null) return;
            // Um den Fußpunkt drehen: Position auf den Fuß, Offset entsprechend
            Vector2 foot = new(0, VillageArt.SortLift);
            _sprite.Offset  += _sprite.Position - foot;
            _sprite.Position = foot;
            float dir = BeamTarget.X > Foot.X ? 1f : -1f;      // nach innen auf den Friedhof (Trümmer bleiben hinter dem Zaun)
            var tw = CreateTween();
            tw.TweenProperty(_sprite, "rotation", dir * 1.35f, 0.32f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.TweenCallback(Callable.From(() => Shatter(dir)));
        }

        private void Shatter(float dir)
        {
            if (_sprite?.Texture is not { } tex) return;
            Image img = tex.GetImage();
            Vector2 tile = new(15, 19);
            Vector2 baseOff = _sprite.Offset;
            var rng = new RandomNumberGenerator { Seed = (ulong)GetInstanceId() };

            // Bruchstücke aus dem Bild der Stele: nur Teile mit genug Stein darin
            for (int ty = 0; ty < tex.GetHeight(); ty += (int)tile.Y)
                for (int tx = 0; tx < tex.GetWidth(); tx += (int)tile.X)
                {
                    int solid = 0;
                    for (int y = ty; y < Mathf.Min(ty + (int)tile.Y, tex.GetHeight()); y += 2)
                        for (int x = tx; x < Mathf.Min(tx + (int)tile.X, tex.GetWidth()); x += 2)
                            if (img != null && img.GetPixel(x, y).A > 0.5f) solid++;
                    if (solid < 14) continue;

                    // Lage des Stücks auf der gekippten Stele
                    Vector2 local  = baseOff + new Vector2(tx + tile.X * 0.5f, ty + tile.Y * 0.5f);
                    Vector2 start  = _sprite.Position + local.Rotated(_sprite.Rotation);
                    Vector2 land   = start + new Vector2(dir * rng.RandfRange(6f, 50f) + rng.RandfRange(-20f, 20f), rng.RandfRange(-12f, 30f));
                    // liegen bleiben in Bodennähe (unterhalb der Figuren, Ebene −6)
                    land.Y = Mathf.Clamp(land.Y, VillageArt.SortLift - 40f, VillageArt.SortLift + 40f);
                    var piece = new Sprite2D
                    {
                        Texture        = new AtlasTexture { Atlas = tex, Region = new Rect2(tx, ty, tile.X, tile.Y) },
                        Position       = start,
                        Rotation       = _sprite.Rotation,
                        ZIndex         = 6, ZAsRelative = false,
                        TextureFilter  = TextureFilterEnum.Nearest,
                    };
                    AddChild(piece);
                    float rot  = rng.RandfRange(-2.5f, 2.5f);
                    float time = rng.RandfRange(0.35f, 0.6f);
                    var tw = piece.CreateTween().SetParallel();
                    tw.TweenProperty(piece, "position:x", land.X, time).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
                    // kleiner Bogen: erst hoch, dann auf den Boden
                    var up = piece.CreateTween();
                    up.TweenProperty(piece, "position:y", start.Y - rng.RandfRange(14f, 40f), time * 0.4f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
                    up.TweenProperty(piece, "position:y", land.Y, time * 0.6f).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
                    up.TweenCallback(Callable.From(() => piece.ZIndex = -6));
                    tw.TweenProperty(piece, "rotation", piece.Rotation + rot, time);
                }

            // Staub am Aufschlag
            Vector2 hit = Foot + new Vector2(dir * 60f, 0);
            GameWorld.AddToWorld(this, AbilityEffect.Ring(hit, 46f, new Color("6A657D"), 0.35f));
            _sprite.Visible = false;
            if (_shadow != null) _shadow.Visible = false;
        }

        // ─── Zeichnen ─────────────────────────────────────────────────────

        /// <summary>Kreisfarbe: Schwarz → Rot mit wachsender Ladung.</summary>
        private Color Tone(float t) => t < 0.5f ? Black.Lerp(Red3, t * 2f) : Red3.Lerp(Red4, (t - 0.5f) * 2f);

        private void DrawCircle()
        {
            if (_breakTime >= 0f)
            {
                // Nach der Explosion: verkohlter Ring, der langsam verblasst
                float a = Mathf.Clamp(1f - _breakTime / 3f, 0.25f, 1f);
                _ground.DrawArc(Vector2.Zero, CircleRadius, 0f, Mathf.Tau, 64, new Color(Black, 0.55f * a), 5f);
                return;
            }

            float t     = _shown / Capacity;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * (2f + 4f * t));
            Color tone  = Tone(t);
            float glow  = 0.25f + 0.55f * t + 0.2f * _flash;

            _ground.DrawCircle(Vector2.Zero, CircleRadius, new Color(tone, 0.18f + 0.22f * t));
            if (t > 0.05f)
                _ground.DrawCircle(Vector2.Zero, CircleRadius * (0.35f + 0.5f * t), new Color(t > 0.75f ? Red5 : tone, 0.08f + 0.18f * t * pulse));
            _ground.DrawArc(Vector2.Zero, CircleRadius, 0f, Mathf.Tau, 72, new Color(tone.Lerp(Red5, _flash * 0.6f), 0.55f + 0.4f * glow), 4f);
            _ground.DrawArc(Vector2.Zero, CircleRadius - 12f, 0f, Mathf.Tau, 64, new Color(tone, 0.35f + 0.4f * t), 2f);

            // Bannzeichen auf dem Ring, kreisend – je voller, desto schneller und heller
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.Tau * i / 10f + _time * (0.25f + 0.9f * t);
                Vector2 p = Vector2.FromAngle(a) * (CircleRadius - 6f);
                Color c = i < Mathf.RoundToInt(t * 10f) ? Red4.Lerp(Red5, pulse * t) : new Color(tone, 0.6f);
                _ground.DrawColoredPolygon(new[] { p + new Vector2(0, -4), p + new Vector2(3, 0), p + new Vector2(0, 4), p + new Vector2(-3, 0) }, c);
            }
            // Pentagramm-artiger Bann: fünf Sehnen
            for (int i = 0; i < 5; i++)
            {
                float a0 = -Mathf.Pi / 2f + Mathf.Tau * i / 5f, a1 = a0 + Mathf.Tau * 2f / 5f;
                _ground.DrawLine(Vector2.FromAngle(a0) * (CircleRadius - 12f), Vector2.FromAngle(a1) * (CircleRadius - 12f), new Color(tone, 0.25f + 0.45f * t), 1.5f);
            }
        }

        // Strahl: quadratische Bézierkurve von der Spitze der Stele zum Kryptasiegel, hoch gewölbt
        private Vector2 BeamPoint(float u)
        {
            Vector2 a = new(0, VillageArt.SortLift - TipHeight);
            Vector2 b = ToLocal(BeamTarget);
            Vector2 c = (a + b) * 0.5f + new Vector2(0, -Mathf.Max(220f, a.DistanceTo(b) * 0.45f));
            float v = 1f - u;
            return v * v * a + 2f * v * u * c + u * u * b;
        }

        private void DrawBeam()
        {
            const int N = 40;
            float from = 0f, fade = 1f;
            if (_breakTime >= 0f)
            {
                // Strahl reißt an der Stele ab und schnurrt zur Krypta zurück
                from = Mathf.Clamp(_breakTime / 0.8f, 0f, 1f);
                fade = 1f - Mathf.Clamp((_breakTime - 0.5f) / 0.5f, 0f, 1f);
                if (from >= 1f) return;
            }

            float t = _shown / Capacity;
            var pts = new Vector2[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float u = Mathf.Lerp(from, 1f, i / (float)N);
                Vector2 p = BeamPoint(u);
                // leichtes Flackern quer zur Bahn
                p += new Vector2(0, Mathf.Sin(u * 30f + _time * 9f) * 1.5f * (1f - u * 0.5f));
                pts[i] = p;
            }
            Color edge = Void4.Lerp(Red3, t * 0.5f);
            _beam.DrawPolyline(pts, new Color(edge, 0.22f * fade), 11f, true);
            _beam.DrawPolyline(pts, new Color(Void2, 0.85f * fade), 6f, true);
            _beam.DrawPolyline(pts, new Color(Void1, fade), 3f, true);

            // Energie wandert die Bahn entlang zur Krypta
            for (int k = 0; k < 5; k++)
            {
                float u = Mathf.PosMod(_time * 0.35f + k / 5f, 1f);
                if (u < from) continue;
                _beam.DrawCircle(BeamPoint(u), 3.2f, new Color(edge.Lerp(Colors.White, 0.15f), 0.8f * fade));
            }

            if (_breakTime >= 0f)
            {
                // Funken am abgerissenen Ende
                Vector2 end = pts[0];
                var rng = new RandomNumberGenerator { Seed = (ulong)(_time * 30f) };
                for (int s = 0; s < 6; s++)
                {
                    Vector2 d = Vector2.FromAngle(rng.RandfRange(0f, Mathf.Tau)) * rng.RandfRange(4f, 16f);
                    _beam.DrawLine(end, end + d, new Color(Red5, 0.9f * fade), 1.5f);
                }
                _beam.DrawCircle(end, 5f, new Color(Red4, 0.9f * fade));
            }
            else
            {
                // Glühen an der Spitze der Stele
                _beam.DrawCircle(pts[0], 4f + 2f * _flash, new Color(edge, 0.7f));
            }
        }
    }
}
