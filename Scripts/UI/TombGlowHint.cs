using Godot;
using SurvivorGame.Tombs;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Dezenter Hinweis auf das nächste Grab der Helden: Ab und zu glimmt am Bildschirmrand
    /// ein Leuchten in der Runenfarbe auf – an der Stelle, hinter der das Grab liegt.
    /// Kein Pfeil, keine Entfernungsangabe: Je näher die Gruppe kommt, desto öfter ruft das Grab.
    /// Ist das Grab im Bild oder schon geöffnet, bleibt es still.
    ///
    /// Es ruft nur, wenn ein toter Held darin liegt und die Gruppe näher als die Entfernung ist, in
    /// TombManager.ForcedMaxTiles (170 Kacheln). Weiter weg bleibt es ebenfalls still.
    /// </summary>
    public partial class TombGlowHint : Control
    {
        [Export] public float PulseDuration { get; set; } = 2.8f;
        [Export] public float NearInterval  { get; set; } = 8f;     // s zwischen Rufen, wenn nah
        [Export] public float FarInterval   { get; set; } = 24f;    // s zwischen Rufen, wenn fern
        [Export] public float NearDistance  { get; set; } = 1500f;  // px
        [Export] public float GlowLength    { get; set; } = 720f;   // Ausdehnung entlang des Randes
        [Export] public float GlowDepth     { get; set; } = 380f;   // Ausdehnung ins Bild hinein

        private TombManager _tombs;
        private TombManager.Place _target;

        private static Color HeroColor(TombManager.Place p) =>
            p.Character != null && Characters.CharacterDatabase.All.TryGetValue(p.Character, out var c)
                ? TombSite.ElementColor(c.Element) : TombSite.ObeliskCyan;
        private GradientTexture2D _texture;
        private readonly RandomNumberGenerator _rng = new();

        private float   _cooldown = 1.5f;
        private float   _pulseTime = -1f;
        private Vector2 _edgePoint;
        private bool    _verticalEdge;
        private Color   _color;

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsPreset(LayoutPreset.FullRect);
            _rng.Randomize();
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

            var gradient = new Gradient();
            gradient.SetColor(0, new Color(1f, 1f, 1f, 0.95f));
            gradient.SetColor(1, new Color(1f, 1f, 1f, 0f));
            gradient.AddPoint(0.45f, new Color(1f, 1f, 1f, 0.35f));
            _texture = new GradientTexture2D
            {
                Gradient = gradient,
                Fill     = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo   = new Vector2(1f, 0.5f),
                Width    = 256,
                Height   = 256,
            };
        }

        public void Setup(TombManager tombs) => _tombs = tombs;

        public override void _Process(double delta)
        {
            float dt = (float)delta;

            if (_pulseTime >= 0f)
            {
                _pulseTime += dt;
                if (_pulseTime >= PulseDuration) _pulseTime = -1f;
                if (_target != null) UpdateEdgePoint(out _);
                QueueRedraw();
                return;
            }

            // Nächstes Grab, in dem ein toter Held liegt (Gräber mit Bruchstück oder Gabe rufen nicht)
            var camera0 = GetViewport().GetCamera2D();
            _target = _tombs?.NearestHeroTomb(camera0?.GetScreenCenterPosition() ?? Vector2.Zero);
            if (_target == null) return;
            if (!UpdateEdgePoint(out float distance)) return; // Grab ist im Bild

            float far = HintRange();
            if (distance > far)
            {
                _cooldown = Mathf.Min(_cooldown, 1.5f); // gleich nach dem Unterschreiten zum ersten Mal rufen
                return;
            }

            _cooldown -= dt;
            if (_cooldown > 0f) return;

            float t = Mathf.Clamp((distance - NearDistance) / (far - NearDistance), 0f, 1f);
            _cooldown  = Mathf.Lerp(NearInterval, FarInterval, t) * _rng.RandfRange(0.75f, 1.25f);
            _pulseTime = 0f;
            _color     = HeroColor(_target);
        }

        /// <summary>Ab dieser Entfernung (px) ruft das Grab: so weit, wie ein Grab höchstens von der Gruppe entfernt erscheint.</summary>
        private float HintRange()
        {
            int tile = GameWorld.Instance?.Map?.TileSizePx ?? 64;
            return Mathf.Max(NearDistance + 1f, _tombs.ForcedMaxTiles * tile);
        }

        /// <returns>false, wenn das Grab im sichtbaren Bereich liegt.</returns>
        private bool UpdateEdgePoint(out float worldDistance)
        {
            var site   = _target;
            var camera = GetViewport().GetCamera2D();
            Vector2 camCenter = camera?.GetScreenCenterPosition() ?? Vector2.Zero;
            worldDistance = camCenter.DistanceTo(site.Position);

            Vector2 screen = GetViewport().GetCanvasTransform() * site.Position;
            Vector2 size   = GetViewportRect().Size;
            if (new Rect2(Vector2.Zero, size).Grow(-40f).HasPoint(screen)) return false;

            Vector2 center = size / 2f;
            Vector2 dir    = screen - center;
            if (dir == Vector2.Zero) return false;

            float tx = Mathf.Abs(dir.X) > 0.001f ? center.X / Mathf.Abs(dir.X) : float.MaxValue;
            float ty = Mathf.Abs(dir.Y) > 0.001f ? center.Y / Mathf.Abs(dir.Y) : float.MaxValue;
            _verticalEdge = tx < ty; // linker/rechter Rand
            _edgePoint    = center + dir * Mathf.Min(tx, ty);
            return true;
        }

        public override void _Draw()
        {
            if (_pulseTime < 0f) return;
            float phase = Mathf.Clamp(_pulseTime / PulseDuration, 0f, 1f);
            float alpha = Mathf.Pow(Mathf.Sin(Mathf.Pi * phase), 1.5f);

            Vector2 extent = _verticalEdge
                ? new Vector2(GlowDepth * 2f, GlowLength)
                : new Vector2(GlowLength, GlowDepth * 2f);
            var rect = new Rect2(_edgePoint - extent / 2f, extent);
            DrawTextureRect(_texture, rect, false, new Color(_color, 0.8f * alpha));
        }
    }
}
