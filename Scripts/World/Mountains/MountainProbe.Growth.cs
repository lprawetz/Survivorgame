using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.World.Mountains
{
    // Bewuchs, Geröll und Häuser der Probe samt Kollision. Abseits der Wege steht viel im Weg – so lohnen sich die Wege.
    public partial class MountainProbe
    {
        private readonly record struct Thing(string Name, Vector2 Foot, string Folder);
        private readonly record struct Obstacle(Vector2 C, float R);

        private const float Tick = 64f;                          // Zelle der Hindernissuche
        private const int   T = (int)(World / Tick);
        private readonly List<Thing> _things = new();
        private readonly List<Obstacle>[] _obstacles = new List<Obstacle>[T * T];
        private readonly Dictionary<string, float> _radii = new();
        private int _obstacleCount;

        /// <summary>Sträucher und kleine Steine haben im Hauptspiel keine Kollision, hier schon.</summary>
        private float RadiusOf(string name) =>
            name.Contains("Bush") ? 30f : name.StartsWith("Well") ? 34f : name.StartsWith("Forge_") ? 24f :
            _radii.TryGetValue(name, out float r) ? r : 0f;

        private void Block(Vector2 c, float r)
        {
            if (r <= 0f) return;
            _obstacleCount++;
            // in jede Zelle eintragen, die der Kreis samt Fußbreite berührt: Abfragen brauchen dann nur eine Zelle
            float e = r + FootR;
            for (int y = Math.Max(0, (int)((c.Y - e) / Tick)); y <= Math.Min(T - 1, (int)((c.Y + e) / Tick)); y++)
            for (int x = Math.Max(0, (int)((c.X - e) / Tick)); x <= Math.Min(T - 1, (int)((c.X + e) / Tick)); x++)
                (_obstacles[y * T + x] ??= new()).Add(new Obstacle(c, r));
        }

        /// <summary>Hindernis, das der Fuß an dieser Stelle berührt.</summary>
        private bool Blocked(Vector2 p, out Obstacle hit)
        {
            hit = default;
            int x = (int)(p.X / Tick), y = (int)(p.Y / Tick);
            if (x < 0 || y < 0 || x >= T || y >= T || _obstacles[y * T + x] is not { } list) return false;
            foreach (var o in list)
                if (p.DistanceSquaredTo(o.C) < (o.R + FootR) * (o.R + FootR)) { hit = o; return true; }
            return false;
        }

        private void Put(string name, Vector2 foot, string folder = "Objects", bool solid = true)
        {
            _things.Add(new Thing(name, foot, folder));
            if (solid) Block(foot, RadiusOf(name));
        }

        // ─── Verteilung ───────────────────────────────────────────────────

        private void PlanGrowth()
        {
            _things.Clear(); _obstacleCount = 0;
            foreach (var l in _obstacles) l?.Clear();
            var rng = new RandomNumberGenerator { Seed = _rng.Seed * 7919UL };

            foreach (var a in _areas)
                switch (a.Kind)
                {
                    case Kind.Dorf:     PlanVillage(a, rng); break;
                    case Kind.Schmiede: PlanForge(a); break;
                    case Kind.Arena:
                        for (int i = 0; i < 9; i++)
                        {
                            var p = a.At(Mathf.Tau * i / 9f + 0.2f, 0.78f);
                            if (RoadGap(p) > 45f) Put($"Monolith{1 + i % 3}", p);
                        }
                        Put("Ribs1", a.C + new Vector2(-60f, 20f));
                        Put("BoneRock1", a.C + new Vector2(70f, -30f));
                        break;
                    case Kind.Bergsee:
                        for (int i = 0; i < 40; i++)
                        {
                            var p = a.At(rng.RandfRange(0f, Mathf.Tau), rng.RandfRange(0.8f, 0.92f));
                            if (!IsWater(p) && RoadGap(p) > 30f) Put($"Reed{1 + i % 3}", p);
                        }
                        break;
                }

            // Rest der Welt: versetztes Raster, je Zelle höchstens ein Objekt nach Höhenstufe
            const float S = 70f;
            int n = (int)((World - 200f) / S);
            for (int gy = 0; gy < n; gy++)
            for (int gx = 0; gx < n; gx++)
            {
                var p = new Vector2(100f + (gx + rng.RandfRange(0.12f, 0.88f)) * S, 100f + (gy + rng.RandfRange(0.12f, 0.88f)) * S);
                float roll = rng.Randf(); int k = rng.RandiRange(0, 99);
                string name = Growth(p, roll, k);
                if (name == null) continue;
                float r = RadiusOf(name);
                if (RoadGap(p) < r + 16f || InArea(p) || IsWater(p) || IsWater(p + new Vector2(0f, r + 14f)) || IsWater(p - new Vector2(0f, r + 14f))) continue;
                if (SlopeAt(p) > StepSlope) continue; // an Felswänden wächst nichts
                if (NearVillage(p) && (name.StartsWith("Tree") || name.StartsWith("Pine"))) continue; // Bäume verdecken sonst die Häuser
                Put(name, p);
            }
        }

        /// <summary>Was hier wächst: unten dichter Wald mit Unterholz, dann lichter Wald, Sträucher, oben Geröll und Fels.</summary>
        private string Growth(Vector2 p, float roll, int k)
        {
            float h = Height(p), tree = TreeLine(p);
            // Dickicht und Lichtungen wechseln sich ab: 0 = offen, 1 = dicht
            float thick = SmoothStep(-0.5f, 0.12f, _warp.GetNoise2D(p.X * 2.8f + 1300f, p.Y * 2.8f + 200f));
            if (h < tree)
            {
                float up = Mathf.Clamp(h / tree, 0f, 1f);
                if (roll > Mathf.Lerp(0.42f, 0.95f, thick)) return null;
                bool conifer = h > 110f || _warp.GetNoise2D(p.X, p.Y + 3300f) > 0.15f;
                int trees = (int)Mathf.Lerp(38f, 18f, up);                 // nach oben lichter, dafür mehr Gebüsch
                if (k < trees) return conifer ? $"Pine{1 + k % 4}" : $"Tree{1 + k % 6}";
                if (k < 90 - (int)(up * 12f)) return $"Bush{1 + k % 4}";
                return $"Rock{2 + k % 3}";
            }
            if (h < tree + ShrubBand)
            {
                float up = (h - tree) / ShrubBand;
                if (roll > Mathf.Lerp(0.5f, 0.95f, thick)) return null;
                if (k < (int)Mathf.Lerp(8f, 0f, up)) return $"Pine{(k % 2 == 0 ? 2 : 4)}"; // letzte kleine Bäume
                if (k < (int)Mathf.Lerp(78f, 35f, up)) return k % 3 == 0 ? $"DryBush{1 + k % 2}" : $"Bush{1 + k % 4}";
                return $"Rock{1 + k % 4}";
            }
            // karge Hochlage: Geröllfelder, einzelne große Blöcke
            if (roll > Mathf.Lerp(0.42f, 0.95f, thick)) return null;
            if (k < 7) return $"Boulder{1 + k % 2}";
            if (k < 12) return "DryBush2";
            return $"Rock{1 + k % 4}";
        }

        private float RoadGap(Vector2 p) => Sample(_roadD, p);

        private bool InArea(Vector2 p)
        {
            foreach (var a in _areas)
                if (a.Rel(p) < (a.Kind == Kind.Dorf ? 1.12f : 1f)) return true;
            return false;
        }

        /// <summary>Freier Saum ums Dorf; nach Süden breiter, weil Kronen dort die Häuser verdecken.</summary>
        private bool NearVillage(Vector2 p)
        {
            foreach (var a in _areas)
                if (a.Kind == Kind.Dorf && (a.Rel(p) < 1.3f || (p.Y > a.C.Y && a.Rel(p - new Vector2(0f, 230f)) < 1f))) return true;
            return false;
        }

        // ─── Orte ─────────────────────────────────────────────────────────

        private void PlanVillage(Area a, RandomNumberGenerator rng)
        {
            // Brunnen und Kleinkram dicht am Platz, aber nie auf einem Weg
            void Beside(string prop, float ang, float dist)
            {
                for (int i = 0; i < 24; i++)
                {
                    var p = a.Goal + Vector2.FromAngle(ang + i * 0.8f) * (dist + i * 5f) * new Vector2(1f, 0.8f);
                    if (RoadGap(p) < RadiusOf(prop) + 22f) continue;
                    bool free = true;
                    foreach (var t in _things) if (t.Foot.DistanceTo(p) < RadiusOf(prop) + RadiusOf(t.Name) + 34f) free = false;
                    if (!free) continue;
                    Put(prop, p, "Village"); return;
                }
            }
            Beside($"Well_{a.Style}", -1.3f, 110f);
            Beside("Lantern1", 0.4f, 70f);
            Beside("Barrel1", -0.5f, 120f);
            Beside("Crates1", 2.8f, 130f);
            Beside("Hay1", 2.2f, 170f);
            string[] sizes = { "L1", "M1", "S1", "M2", "S2", "S1", "M1", "S2" };
            int placed = 0;
            for (int t = 0; t < 40 && placed < sizes.Length; t++)
            {
                float ang = Mathf.Tau * (t * 0.382f) + rng.RandfRange(-0.1f, 0.1f);
                var p = a.At(ang, rng.RandfRange(0.62f, 0.92f));
                string name = $"House_{a.Style}_{sizes[placed]}";
                Vector2 foot = _feet.TryGetValue(name, out var f) ? f : new Vector2(150f, 90f);
                // Häuser stehen frei: weder auf dem Weg noch ineinander
                bool free = true;
                for (float x = -0.5f; x <= 0.5f; x += 0.25f)
                    if (RoadGap(p + new Vector2(foot.X * x, 0f)) < 34f || RoadGap(p + new Vector2(foot.X * x, -foot.Y)) < 34f) free = false;
                foreach (var o in _things)
                    if (o.Name.StartsWith("House") ? Mathf.Abs(o.Foot.X - p.X) < 235f && Mathf.Abs(o.Foot.Y - p.Y) < 165f
                        : o.Foot.DistanceTo(a.C) < 420f && Mathf.Abs(o.Foot.X - p.X) < foot.X * 0.5f + 45f && o.Foot.Y < p.Y + 40f && o.Foot.Y > p.Y - 200f) free = false;
                if (!free) continue;
                Put(name, p, "Village", solid: false);
                float r = foot.Y * 0.5f; // Grundfläche als Reihe von Kreisen
                int count = Mathf.CeilToInt(foot.X / r);
                for (int i = 0; i < count; i++)
                    Block(p + new Vector2(Mathf.Lerp(-foot.X * 0.5f + r, foot.X * 0.5f - r, count == 1 ? 0.5f : (float)i / (count - 1)), -r), r);
                placed++;
            }
        }

        private void PlanForge(Area a)
        {
            Put("Forge_Hearth", a.C, "Places");
            Put("Forge_Anvil", a.C + new Vector2(-75f, 60f), "Places");
            foreach (var o in new[] { new Vector2(-150f, -80f), new Vector2(150f, -80f), new Vector2(-160f, 80f), new Vector2(160f, 80f) })
                if (RoadGap(a.C + o) > 30f) Put("Forge_Pillar", a.C + o, "Places");
        }
    }
}
