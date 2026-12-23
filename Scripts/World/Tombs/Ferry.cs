using Godot;
using System.Collections.Generic;
using SurvivorGame.Villages;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Automatische Fähre zwischen Ufer (Fährdorf oder bloßer Ufersteg) und Insel (<see cref="FerryRoute"/>).
    ///
    ///   • Liegt sie am Steg, kann man über die Stegspitze an Deck gehen. Wer an Deck oder direkt davor steht,
    ///     prallt nicht an der Uferkante ab, bleibt aber auf Deck und Steg (nicht ins Wasser).
    ///   • Stehen alle lebenden Spieler an Deck, legt sie nach kurzem Countdown ab; wer wieder aussteigt,
    ///     bricht ihn ab. Unterwegs fährt die Gruppe mit und kann sich nur auf dem Deck bewegen.
    ///   • Sind alle auf der anderen Seite, kommt sie leer hinüber.
    /// Wer doch einmal im offenen Wasser steht, holt die <see cref="WaterGuard"/> an Land.
    /// Den Inselsteg zeichnet die Fähre selbst, ebenso den Ufersteg, wenn es kein Fährdorf gibt (sonst das Dorf).
    /// </summary>
    public partial class Ferry : Node2D
    {
        public FerryRoute Route { get; set; }

        /// <summary>Unterwegs zwischen den Stegen?</summary>
        public bool    Sailing => _sailing;
        /// <summary>Aktuelle Bootsmitte.</summary>
        public Vector2 Center  => _center;

        private const float Speed     = 170f;   // px/s auf halber Strecke
        private const float Countdown = 2f;
        // So nah am Deck darf man über die Uferkante. Die Sperre beginnt je nach Rasterlage bis zu 8 px vor der
        // Stegspitze und der Körper ragt 14 px über den Fußpunkt – darum reichlich bemessen (bleibt auf dem Steg).
        private const float BoardReach = 64f;

        private enum Side { Village, Island }

        private Side    _at = Side.Village;
        private bool    _sailing, _armed = true;
        private float   _progress, _countdown = Countdown, _bob;
        private Vector2 _center;
        private Sprite2D _boat;
        private Label    _label;
        private Sprite2D _man;                              // Fährmann (y-sortiert bei den Figuren)
        private int      _manDir = -1;
        private float    _manTime;
        private readonly HashSet<Player> _free = new();     // Uferkante für diese Spieler aus
        private readonly HashSet<Player> _carried = new();

        private Vector2 Dock(Side s) => s == Side.Village ? Route.VillageDock : Route.IslandDock;
        private Rect2   Pier(Side s) => s == Side.Village ? Route.VillagePier : Route.IslandPier;
        private static Side Other(Side s) => s == Side.Village ? Side.Island : Side.Village;

        /// <summary>Deck als begehbare Fläche (Fußpunkte) um die Bootsmitte.</summary>
        private Rect2 Deck(Vector2 center)
        {
            Vector2 half = Route.Vertical ? new Vector2(FerryRoute.HalfWid - 14f, FerryRoute.HalfLen - 16f)
                                          : new Vector2(FerryRoute.HalfLen - 16f, FerryRoute.HalfWid - 14f);
            return new Rect2(center - half - new Vector2(0f, 6f), half * 2f);   // Planken liegen 4 px hoch
        }

        public override void _Ready()
        {
            if (Route == null) { QueueFree(); return; }
            ProcessPhysicsPriority = 100;   // nach den Spielern: deren Bewegung ist dann schon gelaufen
            ZIndex = -7; ZAsRelative = false;
            _center = Route.VillageDock;

            BuildPier(this, Route.IslandPierStart, -Route.Axis, Route.IslandSegs);
            if (Route.Village == null) BuildPier(this, Route.ShorePierStart, Route.Axis, Route.ShoreSegments);
            WaterMap.AddPassage(Route.IslandPier);
            WaterMap.AddPassage(Route.VillagePier);   // gilt auch, solange das Fährdorf nicht geladen ist

            if (VillageArt.Get(Route.Vertical ? "Ferry_V" : "Ferry_H") is { } def)
            {
                _boat = VillageArt.MakeFlat(def, _center);
                _boat.ZIndex = -7; _boat.ZAsRelative = false;
                AddChild(_boat);
            }

            _label = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Size = new Vector2(260f, 24f),
                ZIndex = 40, ZAsRelative = false,
                Visible = false,
            };
            _label.AddThemeFontSizeOverride("font_size", 14);
            _label.AddThemeColorOverride("font_color", new Color("FCF3D9"));
            _label.AddThemeColorOverride("font_outline_color", new Color("1B051C"));
            _label.AddThemeConstantOverride("outline_size", 4);
            AddChild(_label);
        }

        /// <summary>Steg aus Stücken von start aus in Richtung dir (von hinten nach vorn: größeres y zuletzt).</summary>
        public static void BuildPier(Node parent, Vector2 start, Vector2 dir, int segments)
        {
            if (VillageArt.Get(Mathf.Abs(dir.Y) > 0.5f ? "Pier_V" : "Pier_H") is not { } seg) return;
            var order = new List<Vector2>();
            for (int i = 0; i < segments; i++) order.Add(start + dir * (64f * i));
            order.Sort((a, b) => a.Y.CompareTo(b.Y));
            foreach (var p in order)
            {
                var s = VillageArt.MakeFlat(seg, p);
                s.ZIndex = -7; s.ZAsRelative = false;
                parent.AddChild(s);
            }
        }

        public override void _ExitTree()
        {
            if (_man != null && IsInstanceValid(_man)) _man.QueueFree();
            if (Route == null) return;
            WaterMap.RemovePassage(Route.IslandPier);
            WaterMap.RemovePassage(Route.VillagePier);
            foreach (var p in _free) if (IsInstanceValid(p)) p.CollisionMask |= WaterMap.Layer;
            _free.Clear();
        }

        // ─── Fährmann ─────────────────────────────────────────────────────

        /// <summary>
        /// Steht an der Reling (Ost/West: Südseite, Nord/Süd: Ostseite) und stakt, solange die Fähre fährt.
        /// Bilder aus Tools/WorldArt/CampGen.cs (Ferryman): 0 Stand, 1–4 Staken; je Fahrtrichtung ein Bogen.
        /// </summary>
        private void UpdateFerryman(float dt)
        {
            Vector2 v = Dock(Other(_at)) - Dock(_at);   // laufende bzw. nächste Fahrt
            int dir = Mathf.Abs(v.X) > Mathf.Abs(v.Y) ? (v.X > 0f ? 0 : 2) : (v.Y > 0f ? 1 : 3);
            if (dir != _manDir || _man == null || !IsInstanceValid(_man))
            {
                if (Combat.MerchantCamp.Def("Ferryman_" + "ESWN"[dir]) is not { } def) return;
                if (_man == null || !IsInstanceValid(_man)) { _man = VillageArt.MakeSprite(def, Vector2.Zero); GameWorld.AddToWorld(this, _man); }
                _man.Texture = def.Tex; _man.Hframes = def.Frames;
                _man.Offset = new Vector2(-def.Base.X, -def.Base.Y + VillageArt.SortLift);
                _manDir = dir;
            }
            if (_man == null || !IsInstanceValid(_man)) return;
            Vector2 boat = _boat != null ? _boat.Position : _center;
            Vector2 ground = boat + (Route.Vertical ? new Vector2(36f, -4f) : new Vector2(0f, 30f));   // Füße auf den Planken
            _man.Position = ground - new Vector2(0f, VillageArt.SortLift);
            if (_sailing) { _manTime += dt; _man.Frame = 1 + (int)(_manTime * 3.5f) % 4; }
            else { _manTime = 0f; _man.Frame = 0; }
        }

        // ─── Ablauf ───────────────────────────────────────────────────────

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            var players = new List<Player>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && IsInstanceValid(p)) players.Add(p);

            if (_sailing) Sail(dt, players);
            else Docked(dt, players);

            _bob += dt;
            if (_boat != null) _boat.Position = _center + new Vector2(0f, Mathf.Round(Mathf.Sin(_bob * 1.4f) * 1.5f));
            UpdateFerryman(dt);
            _label.Position = _center - new Vector2(130f, (Route.Vertical ? FerryRoute.HalfLen : FerryRoute.HalfWid) + 56f);
        }

        private static Vector2 Feet(Player p) => p.GlobalPosition + new Vector2(0f, VillageArt.SortLift);
        private static void SetFeet(Player p, Vector2 feet) => p.GlobalPosition = feet - new Vector2(0f, VillageArt.SortLift);

        private void Free(Player p, bool free)
        {
            if (free) { if (_free.Add(p)) p.CollisionMask &= ~WaterMap.Layer; }
            else if (_free.Remove(p)) p.CollisionMask |= WaterMap.Layer;
        }

        private void Docked(float dt, List<Player> players)
        {
            Rect2 deck = Deck(_center), pier = Gangway(Pier(_at), deck);
            int living = 0, aboard = 0, near = 0;
            foreach (var p in players)
            {
                Vector2 feet = Feet(p);
                bool onDeck = deck.HasPoint(feet);
                if (onDeck || deck.Grow(BoardReach).HasPoint(feet)) Free(p, true);
                // Zurück an Land – oder weit weg (Teleport): Uferkante wieder an, notfalls holt die WaterGuard ihn heraus
                else if (_free.Contains(p) && (!InWaterAt(feet) || !pier.Grow(BoardReach * 2f).HasPoint(feet))) Free(p, false);

                // Ohne Uferkante: nur Deck und Steg sind erlaubt
                if (_free.Contains(p) && !onDeck && !pier.HasPoint(feet))
                    SetFeet(p, Nearest(feet, deck, pier));

                if (p.IsDead) continue;
                living++;
                if (deck.Grow(-1f).HasPoint(Feet(p))) aboard++;   // auch an der Reling (dort hält Nearest 2 px Abstand)
                if (Feet(p).DistanceTo(_center) < 450f) near++;
            }

            // Nach dem Anlegen erst wieder ablegen, wenn zwischendurch alle von Bord waren (neu eingestiegen)
            if (aboard == 0) _armed = true;
            if (_armed && living > 0 && aboard == living)
            {
                _countdown -= dt;
                ShowLabel(_countdown > 0f ? $"Ablegen in {Mathf.CeilToInt(_countdown)} …" : "Leinen los!");
                if (_countdown <= 0f) Depart(players);
                return;
            }
            _countdown = Countdown;
            ShowLabel(aboard > 0 && _armed ? "Fähre wartet auf alle Spieler" : null);

            // Alle drüben (und niemand hier): leer hinüberfahren
            if (near == 0 && living > 0)
            {
                Rect2 there = Pier(Other(_at)).Grow(700f);
                bool all = true;
                foreach (var p in players) if (!p.IsDead && !there.HasPoint(Feet(p))) { all = false; break; }
                if (all) Depart(players);
            }
        }

        private void Depart(List<Player> players)
        {
            _carried.Clear();
            Rect2 deck = Deck(_center);
            foreach (var p in players)
                if (deck.HasPoint(Feet(p))) { _carried.Add(p); Free(p, true); }
            _sailing = true;
            _progress = 0f;
            _countdown = Countdown;
            ShowLabel(null);
        }

        private void Sail(float dt, List<Player> players)
        {
            Vector2 from = Dock(_at), to = Dock(Other(_at));
            float len = Mathf.Max(1f, from.DistanceTo(to));
            // Sanft an- und ablegen: unterwegs volle Fahrt, an den Enden langsamer
            float ease = 0.35f + 0.65f * Mathf.Sin(Mathf.Clamp(_progress, 0f, 1f) * Mathf.Pi);
            _progress = Mathf.Min(1f, _progress + Speed * ease * dt / len);
            Vector2 next = from.Lerp(to, _progress);
            Vector2 move = next - _center;
            _center = next;

            Rect2 deck = Deck(_center);
            foreach (var p in _carried)
            {
                if (!IsInstanceValid(p)) continue;
                Vector2 feet = Feet(p) + move;
                if (!deck.HasPoint(feet)) feet = Nearest(feet, deck, deck);
                SetFeet(p, feet);
            }

            if (_progress >= 1f)
            {
                _sailing = false;
                _armed = false;
                _at = Other(_at);
                _center = Dock(_at);
                _carried.Clear();
            }
        }

        private static bool InWaterAt(Vector2 feet) => WorldArt.WorldArtLayer.Water?.IsWater(feet) == true;

        /// <summary>Steg bis ans Deck verlängert (schließt die Lücke zwischen Stegspitze und Bordwand), in Stegbreite.</summary>
        private Rect2 Gangway(Rect2 pier, Rect2 deck)
        {
            Rect2 all = pier.Merge(deck);
            return Route.Vertical ? new Rect2(pier.Position.X, all.Position.Y, pier.Size.X, all.Size.Y)
                                  : new Rect2(all.Position.X, pier.Position.Y, all.Size.X, pier.Size.Y);
        }

        /// <summary>Nächster Punkt in einer der beiden Flächen (etwas eingerückt).</summary>
        private static Vector2 Nearest(Vector2 p, Rect2 a, Rect2 b)
        {
            Vector2 pa = Clamp(p, a.Grow(-2f)), pb = Clamp(p, b.Grow(-2f));
            return pa.DistanceSquaredTo(p) <= pb.DistanceSquaredTo(p) ? pa : pb;
        }

        private static Vector2 Clamp(Vector2 p, Rect2 r) =>
            new(Mathf.Clamp(p.X, r.Position.X, r.End.X), Mathf.Clamp(p.Y, r.Position.Y, r.End.Y));

        private void ShowLabel(string text)
        {
            _label.Visible = text != null;
            if (text != null) _label.Text = text;
        }
    }
}
