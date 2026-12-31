using Godot;
using System.Collections.Generic;

namespace SurvivorGame
{
    /// <summary>
    /// Dynamische Coop-Kamera für 1–4 Spieler.
    /// Zentriert sich auf den Mittelpunkt aller lebenden Spieler und zoomt automatisch
    /// heraus, damit alle im Bild bleiben (Minimum ZoomMin).
    ///
    /// Im Gebirge zoomt sie mit der Höhe sanft weiter heraus (HeightZoom), unten merkt man davon nichts.
    ///
    /// Gummiband: Spieler, die weiter als RubberbandRadius (Pixel) vom Gruppenmittelpunkt
    /// entfernt sind, werden sanft zurückgezogen. Der Sog wird als zusätzliche
    /// Geschwindigkeit an den Spieler übergeben (Player.ExternalPull), damit Kollisionen
    /// respektiert werden und nichts ruckelt.
    /// </summary>
    public partial class CoopCamera : Camera2D
    {
        [Export] public float ZoomDefault      { get; set; } = 1.0f;
        [Export] public float ZoomMin          { get; set; } = 0.4f;
        /// <summary>Im Coop nie näher als dieser Zoom – auch wenn alle dicht beieinander stehen.</summary>
        [Export] public float CoopZoomMax      { get; set; } = 0.75f;
        [Export] public float ZoomSpeed        { get; set; } = 2.0f;   // Zoom-Glättung
        /// <summary>Zoom-Faktor hoch oben im Gebirge (1 = kein Herauszoomen).</summary>
        [Export] public float ZoomAtPeak       { get; set; } = 0.75f;
        [Export] public float ZoomFromHeight   { get; set; } = 150f;   // ab der Baumgrenze …
        [Export] public float ZoomToHeight     { get; set; } = 420f;   // … bis hier
        [Export] public float CameraLerpSpeed  { get; set; } = 5.0f;   // Positions-Glättung
        [Export] public float ScreenMargin     { get; set; } = 160f;   // Rand um die Spieler (px)
        [Export] public float RubberbandRadius { get; set; } = 600f;   // px bis Gummiband greift
        [Export] public float RubberbandStrength { get; set; } = 2.5f; // px/s Sog je px Überschreitung
        [Export] public float RubberbandMaxPull  { get; set; } = 260f; // max. Sog in px/s

        // Spielerfarben: P1=Rot, P2=Blau, P3=Grün, P4=Gelb
        public static readonly Color[] PlayerColors =
        {
            new Color("#FF4444"), // P1 Rot
            new Color("#4488FF"), // P2 Blau
            new Color("#44CC44"), // P3 Grün
            new Color("#FFDD00"), // P4 Gelb
        };

        public static Color GetPlayerColor(int index) =>
            index >= 0 && index < PlayerColors.Length ? PlayerColors[index] : Colors.White;

        private readonly List<Player> _players = new();
        private readonly List<Player> _alive   = new();
        private bool _snapped;
        private Vector2 _lastCenter = Vector2.Inf;

        /// <summary>
        /// Geglättete Geländehöhe der Gruppe (Grundform der Berge, ohne einzelne Felskuppen und Hügel) – für Zoom und Nebel.
        /// </summary>
        public float Altitude { get; private set; }

        public float HeightZoom => Mathf.Lerp(1f, ZoomAtPeak, Terrain.TerrainMap.Smooth(ZoomFromHeight, ZoomToHeight, Altitude));

        private void UpdateAltitude(Vector2 center, float dt)
        {
            var terrain = Core.GameplaySettings.NewWorldArt ? GameWorld.Instance?.Terrain : null;
            float h = terrain?.BaseHeight(center + new Vector2(0f, Villages.VillageArt.SortLift)) ?? 0f;
            bool jumped = _lastCenter.DistanceSquaredTo(center) > 1500f * 1500f;   // Start, Laden, Teleport
            _lastCenter = center;
            Altitude = jumped ? h : Mathf.Lerp(Altitude, h, 1f - Mathf.Exp(-dt * 1.5f));
        }

        public override void _Ready()
        {
            // Glättung passiert manuell in _Process – keine doppelte Glättung
            PositionSmoothingEnabled = false;
            Zoom = new Vector2(ZoomDefault, ZoomDefault);
        }

        public override void _Process(double delta)
        {
            RefreshPlayerList();
            var focus = _alive.Count > 0 ? _alive : _players;
            if (focus.Count == 0) return;

            Vector2 center = ComputeCenter(focus);
            UpdateAltitude(center, (float)delta);
            float   target = ComputeTargetZoom(focus, center);

            if (!_snapped)
            {
                GlobalPosition = center;
                Zoom           = new Vector2(target, target);
                _snapped       = true;
                return;
            }

            float t = 1f - Mathf.Exp(-(float)delta * CameraLerpSpeed);
            GlobalPosition = GlobalPosition.Lerp(center, t);

            float z = 1f - Mathf.Exp(-(float)delta * ZoomSpeed);
            Zoom = Zoom.Lerp(new Vector2(target, target), z);
        }

        public override void _PhysicsProcess(double delta)
        {
            RefreshPlayerList();
            if (_alive.Count < 2)
            {
                foreach (var p in _players) p.ExternalPull = Vector2.Zero;
                return;
            }

            Vector2 center = ComputeCenter(_alive);
            foreach (var p in _players)
            {
                float dist = p.GlobalPosition.DistanceTo(center);
                if (dist <= RubberbandRadius)
                {
                    p.ExternalPull = Vector2.Zero;
                    continue;
                }
                float pull = Mathf.Min((dist - RubberbandRadius) * RubberbandStrength, RubberbandMaxPull);
                p.ExternalPull = (center - p.GlobalPosition).Normalized() * pull;
            }
        }

        // ─── Hilfsmethoden ───────────────────────────────────────────────

        private void RefreshPlayerList()
        {
            _players.Clear();
            _alive.Clear();
            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player p || !IsInstanceValid(p)) continue;
                _players.Add(p);
                if (!p.IsDead) _alive.Add(p);
            }
        }

        private static Vector2 ComputeCenter(List<Player> list)
        {
            Vector2 sum = Vector2.Zero;
            foreach (var p in list)
                sum += p.GlobalPosition;
            return sum / list.Count;
        }

        /// <summary>Zoom so wählen, dass alle Spieler plus Rand ins Bild passen.</summary>
        private float ComputeTargetZoom(List<Player> list, Vector2 center)
        {
            Vector2 extent = Vector2.Zero;
            foreach (var p in list)
            {
                Vector2 d = (p.GlobalPosition - center).Abs();
                extent = new Vector2(Mathf.Max(extent.X, d.X), Mathf.Max(extent.Y, d.Y));
            }

            Vector2 viewport = GetViewportRect().Size;
            float zx = viewport.X / (2f * extent.X + 2f * ScreenMargin);
            float zy = viewport.Y / (2f * extent.Y + 2f * ScreenMargin);
            float max = _players.Count > 1 ? Mathf.Min(ZoomDefault, CoopZoomMax) : ZoomDefault;
            max *= HeightZoom;
            return Mathf.Clamp(Mathf.Min(zx, zy), ZoomMin, max);
        }
    }
}
