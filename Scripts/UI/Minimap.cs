using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Tombs;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Minikarte mit Fog of War (rechts oben, unter dem Feld von P2).
    ///   - Zeigt nur Gebiet, das in dieser Welt schon aufgedeckt wurde (FogOfWar, bleibt über Runden).
    ///   - Entdeckte Dörfer und Legendäre Schmieden kommen aus dem WorldAtlas.
    ///   - Markierungen: Spieler (Spielerfarbe), Händler (Gold) und das Grab der Helden
    ///     (Runenfarbe) – Händler und Grab erst, wenn ihr Standort aufgedeckt ist.
    ///   - Taste M (Gamepad: Back/Select) öffnet die große Weltkarte (UI.WorldMapScreen, Zeit steht).
    ///
    /// Klein: 1 Kartenpixel = 1 Tile (180 Tiles Ausschnitt).
    /// Groß:  1 Kartenpixel = 2 Tiles, doppelt so groß dargestellt (560 Tiles Ausschnitt).
    /// </summary>
    public partial class Minimap : Control
    {
        private const int   SmallImage = 180, SmallDisplay = 180, SmallTilesPerPx = 1;
        private const int   LargeImage = 280, LargeDisplay = 560, LargeTilesPerPx = 2;
        private const float SmallRefresh = 0.25f, LargeRefresh = 0.5f;

        private static readonly Color UnknownColor = new(0.02f, 0.07f, 0.10f, 0.85f); // Glas wie im Menü
        private static readonly Color FrameColor   = new(MenuStyle.Accent, 0.75f);

        // Große Karte als durchsichtiges Overlay: Flächen schwach, Ränder kräftiger.
        private const byte OverlayFillAlpha      = 70;
        private const byte OverlayBiomeEdgeAlpha = 150;
        private const byte OverlayFogEdgeAlpha   = 210;

        private FogOfWar     _fog;
        private MapGenerator _map;

        private Image        _image;
        private ImageTexture _texture;
        private byte[]       _pixels;
        private byte[]       _biomes;
        private bool         _large;
        private float        _timer;
        private int          _imageSize;
        private Vector2I     _centerTile;
        private float        _time;
        private Label        _hint;

        private static byte[][] _biomeColors;

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            BuildColorTable();

            _hint = new Label { Text = "Karte [M]", MouseFilter = MouseFilterEnum.Ignore };
            MenuStyle.StyleOutlined(_hint, 10, new Color(MenuStyle.TextNormal, 0.8f));
            AddChild(_hint);

            ApplyLayout();
        }

        public void Setup(FogOfWar fog, MapGenerator map)
        {
            _fog = fog;
            _map = map;
            _timer = 0f;
        }

        private void ApplyLayout()
        {
            if (_large)
            {
                AnchorLeft = AnchorRight = AnchorTop = AnchorBottom = 0.5f;
                OffsetLeft = -LargeDisplay / 2f; OffsetRight  = LargeDisplay / 2f;
                OffsetTop  = -LargeDisplay / 2f; OffsetBottom = LargeDisplay / 2f;
            }
            else
            {
                AnchorLeft = AnchorRight = 1f; AnchorTop = AnchorBottom = 0f;
                OffsetLeft = -10f - SmallDisplay; OffsetRight  = -10f;
                OffsetTop  = 205f;                OffsetBottom = 205f + SmallDisplay;
            }
            _hint.Position = new Vector2(2f, (_large ? LargeDisplay : SmallDisplay) + 2f);
        }

        public override void _Process(double delta)
        {
            _time  += (float)delta;
            _timer -= (float)delta;
            if (_timer <= 0f && _fog != null && _map != null)
            {
                _timer = _large ? LargeRefresh : SmallRefresh;
                Render();
            }
            QueueRedraw(); // Markierungen bewegen sich flüssig
        }

        // ─── Kartenbild ───────────────────────────────────────────────────

        private void Render()
        {
            int size = _large ? LargeImage : SmallImage;
            int tpp  = _large ? LargeTilesPerPx : SmallTilesPerPx;

            var camera = GetViewport().GetCamera2D();
            Vector2 centerWorld = camera?.GetScreenCenterPosition() ?? Vector2.Zero;
            // Schrägsicht: Die Kamera zeigt die angehobenen Figuren, die Karte die Spielebene
            if (Terrain.Elevation.Active && GetTree().GetFirstNodeInGroup("player") is Player lead)
                centerWorld += new Vector2(0f, Terrain.Elevation.LiftAt(lead.GlobalPosition));
            _centerTile = _map.WorldToTile(centerWorld);
            bool relief = Terrain.Elevation.Active;

            if (_pixels == null || _imageSize != size)
            {
                _imageSize = size;
                _pixels    = new byte[size * size * 4];
                _biomes    = new byte[size * size];
            }

            int half = size / 2;
            int cs   = FogOfWar.ChunkTiles;
            var lastChunk = new Vector2I(int.MinValue, int.MinValue);
            byte[] chunkData = null;

            // 1. Durchgang: Biom je Kartenpixel bestimmen
            for (int iy = 0; iy < size; iy++)
            {
                int ty = _centerTile.Y + (iy - half) * tpp;
                int cy = FloorDiv(ty, cs);
                int ly = ty - cy * cs;

                for (int ix = 0; ix < size; ix++)
                {
                    int tx = _centerTile.X + (ix - half) * tpp;
                    int cx = FloorDiv(tx, cs);

                    if (cx != lastChunk.X || cy != lastChunk.Y)
                    {
                        lastChunk = new Vector2I(cx, cy);
                        if (!_fog.TryGetChunk(lastChunk, out chunkData)) chunkData = null;
                    }

                    _biomes[iy * size + ix] = chunkData == null ? FogOfWar.Unknown : chunkData[ly * cs + (tx - cx * cs)];
                }
            }

            // 2. Durchgang: Farben. Groß = durchsichtiges Overlay (Diablo-Stil):
            //    Unerkundetes unsichtbar, Flächen nur angedeutet, Ränder deutlich.
            byte unknownAlpha = _large ? (byte)0 : (byte)(UnknownColor.A * 255);
            for (int iy = 0; iy < size; iy++)
            {
                for (int ix = 0; ix < size; ix++)
                {
                    int    i     = iy * size + ix;
                    byte   biome = _biomes[i];
                    byte[] c     = biome < _biomeColors.Length ? _biomeColors[biome] : null;

                    int o = i * 4;
                    if (c == null)
                    {
                        _pixels[o]     = (byte)(UnknownColor.R * 255);
                        _pixels[o + 1] = (byte)(UnknownColor.G * 255);
                        _pixels[o + 2] = (byte)(UnknownColor.B * 255);
                        _pixels[o + 3] = unknownAlpha;
                        continue;
                    }

                    byte alpha = 255;
                    if (_large)
                    {
                        alpha = OverlayFillAlpha;
                        bool fogEdge = false, biomeEdge = false;
                        CheckNeighbor(ix - 1, iy, size, biome, ref fogEdge, ref biomeEdge);
                        CheckNeighbor(ix + 1, iy, size, biome, ref fogEdge, ref biomeEdge);
                        CheckNeighbor(ix, iy - 1, size, biome, ref fogEdge, ref biomeEdge);
                        CheckNeighbor(ix, iy + 1, size, biome, ref fogEdge, ref biomeEdge);
                        if (fogEdge)        alpha = OverlayFogEdgeAlpha;
                        else if (biomeEdge) alpha = OverlayBiomeEdgeAlpha;
                    }
                    if (relief)
                    {
                        // Relief: Hänge zum Licht (Westen) heller, abgewandte dunkler – Massive, Pässe und Täler lesbar
                        float k = Shade(_centerTile.X + (ix - half) * tpp, _centerTile.Y + (iy - half) * tpp, tpp);
                        _pixels[o] = (byte)Mathf.Clamp(c[0] * k, 0f, 255f); _pixels[o + 1] = (byte)Mathf.Clamp(c[1] * k, 0f, 255f); _pixels[o + 2] = (byte)Mathf.Clamp(c[2] * k, 0f, 255f);
                        _pixels[o + 3] = alpha;
                        continue;
                    }
                    _pixels[o] = c[0]; _pixels[o + 1] = c[1]; _pixels[o + 2] = c[2]; _pixels[o + 3] = alpha;
                }
            }

            if (_image == null || _image.GetWidth() != size)
            {
                _image   = Image.CreateFromData(size, size, false, Image.Format.Rgba8, _pixels);
                _texture = ImageTexture.CreateFromImage(_image);
            }
            else
            {
                _image.SetData(size, size, false, Image.Format.Rgba8, _pixels);
                _texture.Update(_image);
            }
        }

        private readonly Dictionary<long, float> _shade = new();

        /// <summary>Helligkeit des Reliefs an einer Kachel (Grundform des Geländes, Licht aus Westen), gecacht.</summary>
        private float Shade(int tx, int ty, int tpp)
        {
            long key = ((long)tx << 32) ^ (uint)ty ^ ((long)tpp << 58);
            if (_shade.TryGetValue(key, out float v)) return v;
            var terrain = GameWorld.Instance?.Terrain;
            if (terrain == null) return 1f;
            float px = _map.TileSizePx, step = Mathf.Max(1, tpp) * px;
            var p = new Vector2((tx + 0.5f) * px, (ty + 0.5f) * px);
            float hx = (terrain.BaseHeight(p + new Vector2(step, 0f)) - terrain.BaseHeight(p - new Vector2(step, 0f))) / (2f * step);
            float hy = (terrain.BaseHeight(p + new Vector2(0f, step)) - terrain.BaseHeight(p - new Vector2(0f, step))) / (2f * step);
            var n = new Vector3(-hx * 2.5f, -hy * 2.5f, 1f).Normalized();
            float lit = n.Dot(new Vector3(-0.6178f, 0.1196f, 0.7772f)) - 0.7772f;
            v = Mathf.Clamp(1f + lit * 1.8f, 0.55f, 1.3f);
            if (_shade.Count > 200_000) _shade.Clear();
            return _shade[key] = v;
        }

        private void CheckNeighbor(int x, int y, int size, byte biome, ref bool fogEdge, ref bool biomeEdge)
        {
            if (x < 0 || y < 0 || x >= size || y >= size) return;
            byte n = _biomes[y * size + x];
            if (n == FogOfWar.Unknown) fogEdge = true;
            else if (n != biome)       biomeEdge = true;
        }

        private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        // ─── Gemeinsame Symbole (auch für den Kartenbildschirm) ───────────

        /// <summary>Dorf: Palisadenring mit hellem Platz.</summary>
        public static void DrawVillageIcon(CanvasItem c, Vector2 p, float scale)
        {
            c.DrawCircle(p, 5.5f * scale, new Color("1B051C"));
            c.DrawCircle(p, 4.5f * scale, new Color("C9A66B"));
            c.DrawRect(new Rect2(p - new Vector2(1.5f, 1.5f) * scale, new Vector2(3, 3) * scale), new Color("6B3E26"));
        }

        /// <summary>Legendäre Schmiede: glühende Raute mit dunklem Rand.</summary>
        /// <summary>Turm: schmaler Schaft mit Spitze; benutzt = gedämpft, sonst mit Bernstein-Licht.</summary>
        public static void DrawTowerIcon(CanvasItem c, Vector2 p, float scale, bool used)
        {
            Color outline = new("1B051C"), body = used ? new Color("6A657D") : new Color("C9BCA7"), top = used ? new Color("4E415B") : new Color("FDCA3A");
            var shaft = new[] { p + new Vector2(-3, 4) * scale, p + new Vector2(-2, -4) * scale, p + new Vector2(2, -4) * scale, p + new Vector2(3, 4) * scale };
            c.DrawRect(new Rect2(p + new Vector2(-4, -5) * scale, new Vector2(8, 10) * scale), outline);
            c.DrawColoredPolygon(shaft, body);
            c.DrawColoredPolygon(new[] { p + new Vector2(-3, -4) * scale, p + new Vector2(0, -8) * scale, p + new Vector2(3, -4) * scale }, top);
        }

        /// <summary>Hort eines Legendären Gegners: gehörnter Schädel (Blut), besiegt gedämpft grau.</summary>
        public static void DrawLairIcon(CanvasItem c, Vector2 p, float scale, float time, bool defeated)
        {
            Color outline = new("1B051C");
            Color fill    = defeated ? new Color("6A657D") : new Color("C50520");   // Neutral_4 / Gefahr_3
            Color eye     = defeated ? new Color("332039") : new Color("FDCA3A");   // Neutral_2 / Bernstein_4
            float pulse = defeated ? 0f : 0.6f * Mathf.Sin(time * 2.4f);
            float s = (5f + pulse) * scale;
            // Hörner
            c.DrawColoredPolygon(new[] { p + new Vector2(-s, -s * 0.2f), p + new Vector2(-s * 1.5f, -s * 1.5f), p + new Vector2(-s * 0.3f, -s * 0.8f) }, outline);
            c.DrawColoredPolygon(new[] { p + new Vector2(s, -s * 0.2f), p + new Vector2(s * 1.5f, -s * 1.5f), p + new Vector2(s * 0.3f, -s * 0.8f) }, outline);
            // Schädel
            c.DrawCircle(p, s + 1.5f, outline);
            c.DrawCircle(p, s, fill);
            c.DrawRect(new Rect2(p + new Vector2(-s * 0.55f, s * 0.5f), new Vector2(s * 1.1f, s * 0.7f)), fill);
            c.DrawRect(new Rect2(p + new Vector2(-s * 0.5f, -s * 0.2f), new Vector2(s * 0.35f, s * 0.35f)), eye);
            c.DrawRect(new Rect2(p + new Vector2(s * 0.15f, -s * 0.2f), new Vector2(s * 0.35f, s * 0.35f)), eye);
        }

        public static void DrawForgeIcon(CanvasItem c, Vector2 p, float scale, float time)
        {
            float s = (5.5f + 0.6f * Mathf.Sin(time * 3f)) * scale;
            var outer = new[] { p + new Vector2(0, -s - 1.5f), p + new Vector2(s + 1.5f, 0), p + new Vector2(0, s + 1.5f), p + new Vector2(-s - 1.5f, 0) };
            var inner = new[] { p + new Vector2(0, -s), p + new Vector2(s, 0), p + new Vector2(0, s), p + new Vector2(-s, 0) };
            c.DrawColoredPolygon(outer, new Color("1B051C"));
            c.DrawColoredPolygon(inner, new Color("EA7105"));
            c.DrawRect(new Rect2(p - new Vector2(1.5f, 1.5f) * scale, new Vector2(3, 3) * scale), new Color("FDCA3A"));
        }

        /// <summary>Farbe eines Bioms als RGB-Bytes (null für unbekannt).</summary>
        public static byte[] BiomeColorBytes(byte biome)
        {
            BuildColorTable();
            return biome < _biomeColors.Length ? _biomeColors[biome] : null;
        }

        private static void BuildColorTable()
        {
            if (_biomeColors != null) return;
            var values = Enum.GetValues<BiomeType>();
            _biomeColors = new byte[values.Length][];
            foreach (var biome in values)
            {
                Color color = BiomeCatalog.MapColors[biome];
                _biomeColors[(int)biome] = new[]
                {
                    (byte)(color.R * 255), (byte)(color.G * 255), (byte)(color.B * 255)
                };
            }
        }

        // ─── Zeichnen ─────────────────────────────────────────────────────

        public override void _Draw()
        {
            float display = _large ? LargeDisplay : SmallDisplay;
            var   rect    = new Rect2(Vector2.Zero, new Vector2(display, display));

            if (!_large) DrawRect(rect, UnknownColor);
            if (_texture != null) DrawTextureRect(_texture, rect, false);
            if (_map == null) return;

            int   tpp     = _large ? LargeTilesPerPx : SmallTilesPerPx;
            float pxScale = display / Mathf.Max(1, _imageSize);
            Vector2 centerWorld = _map.TileToWorld(_centerTile);
            float tileSize = _map.TileSizePx;

            Vector2 ToMap(Vector2 world) =>
                ((world - centerWorld) / (tileSize * tpp) + new Vector2(_imageSize / 2f, _imageSize / 2f)) * pxScale
                + new Vector2(pxScale / 2f, pxScale / 2f);

            // Händler
            foreach (Node node in GetTree().GetNodesInGroup("merchant"))
                if (node is Node2D m && _fog.IsRevealed(_map.WorldToTile(m.GlobalPosition)))
                {
                    Vector2 p = ToMap(m.GlobalPosition);
                    if (rect.HasPoint(p))
                        DrawRect(new Rect2(p - new Vector2(3, 3), new Vector2(6, 6)), new Color(1f, 0.82f, 0.2f));
                }

            // Dörfer: Palisadenring mit hellem Platz
            foreach (Node node in GetTree().GetNodesInGroup("village"))
                if (node is Node2D v && _fog.IsRevealed(_map.WorldToTile(v.GlobalPosition)))
                {
                    Vector2 p = ToMap(v.GlobalPosition);
                    if (!rect.HasPoint(p)) continue;
                    DrawVillageIcon(this, p, 1f);
                }

            // Entdeckte Dörfer aus früheren Runden (auch wenn sie gerade nicht geladen sind)
            var atlas = GameWorld.Instance?.Atlas;
            if (atlas != null)
                foreach (var place in atlas.Villages)
                {
                    Vector2 p = ToMap(place.Position);
                    if (rect.HasPoint(p)) DrawVillageIcon(this, p, 1f);
                }

            // Horte Legendärer Gegner (entdeckte)
            if (atlas != null)
                foreach (var place in atlas.Lairs)
                {
                    Vector2 p = ToMap(place.Position);
                    if (rect.HasPoint(p)) DrawLairIcon(this, p, 1f, _time, atlas.IsFoeDefeated(place.Key));
                }

            // Legendäre Schmieden: entdeckte aus dem Atlas, dazu gesehene, aber noch unbenannte
            if (atlas != null)
                foreach (var place in atlas.Forges)
                {
                    Vector2 p = ToMap(place.Position);
                    if (rect.HasPoint(p)) DrawForgeIcon(this, p, 1f, _time);
                }
            foreach (Node node in GetTree().GetNodesInGroup("legendary_forge"))
                if (node is Node2D f && _fog.IsRevealed(_map.WorldToTile(f.GlobalPosition)))
                {
                    Vector2 p = ToMap(f.GlobalPosition);
                    if (rect.HasPoint(p)) DrawForgeIcon(this, p, 1f, _time);
                }

            // Türme / Leuchttürme / Aussichtspunkte (benutzte gedämpft)
            foreach (Node node in GetTree().GetNodesInGroup("watchtower"))
                if (node is Poi.Watchtower t && IsInstanceValid(t) && _fog.IsRevealed(_map.WorldToTile(t.GlobalPosition)))
                {
                    Vector2 p = ToMap(t.GlobalPosition);
                    if (rect.HasPoint(p)) DrawTowerIcon(this, p, 1f, t.IsUsed);
                }

            // Jagdziele (nur sichtbar, wenn ihr Gebiet aufgedeckt ist)
            foreach (Node node in GetTree().GetNodesInGroup("hunt_target"))
                if (node is Node2D h && IsInstanceValid(h) && _fog.IsRevealed(_map.WorldToTile(h.GlobalPosition)))
                {
                    Vector2 p = ToMap(h.GlobalPosition);
                    if (!rect.HasPoint(p)) continue;
                    float s = 4f + 1f * (0.5f + 0.5f * Mathf.Sin(_time * 5f));
                    DrawLine(p + new Vector2(-s, -s), p + new Vector2(s, s), Colors.Black, 3f);
                    DrawLine(p + new Vector2(-s, s), p + new Vector2(s, -s), Colors.Black, 3f);
                    DrawLine(p + new Vector2(-s, -s), p + new Vector2(s, s), new Color("D6303A"), 1.6f);
                    DrawLine(p + new Vector2(-s, s), p + new Vector2(s, -s), new Color("D6303A"), 1.6f);
                }

            // Grab der Helden
            foreach (Node node in GetTree().GetNodesInGroup("hero_tomb"))
                if (node is TombSite t && _fog.IsRevealed(_map.WorldToTile(t.GlobalPosition)))
                {
                    Vector2 p = ToMap(t.GlobalPosition);
                    if (!rect.HasPoint(p)) continue;
                    float pulse = t.IsFinished ? 0f : 0.5f + 0.5f * Mathf.Sin(_time * 4f);
                    Color col   = t.IsFinished ? new Color(0.6f, 0.6f, 0.65f) : t.RuneColor;
                    float s     = 5f + 2f * pulse;
                    DrawColoredPolygon(new[] { p + new Vector2(0, -s), p + new Vector2(s, 0), p + new Vector2(0, s), p + new Vector2(-s, 0) }, col);
                    DrawPolyline(new[] { p + new Vector2(0, -s), p + new Vector2(s, 0), p + new Vector2(0, s), p + new Vector2(-s, 0), p + new Vector2(0, -s) },
                        Colors.Black, 1f);
                }

            // Spieler
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player pl && IsInstanceValid(pl))
                {
                    Vector2 p = ToMap(pl.GlobalPosition);
                    if (!rect.HasPoint(p)) continue;
                    DrawCircle(p, 4.5f, Colors.Black);
                    DrawCircle(p, 3.5f, pl.IsDead ? new Color(pl.PlayerColor, 0.4f) : pl.PlayerColor);
                }

            if (!_large)
            {
                DrawRect(rect.Grow(3f), new Color(MenuStyle.Accent, 0.12f), false, 4f); // leichter Schein
                DrawRect(rect, FrameColor, false, 1.5f);
            }
        }
    }
}
