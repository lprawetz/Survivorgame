using Godot;
using System.Collections.Generic;
using System.Globalization;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Fehlersuche „Gegner fliegen durchs Bild“: schreibt nach user://enemy_motion.log, wenn ein Gegner länger
    /// deutlich schneller ist, als er laufen kann (FLUG), oder in einem Schritt weit versetzt wird (SPRUNG).
    ///
    /// Gemessen wird die tatsächliche Strecke je Physik-Schritt, unabhängig davon, wer den Gegner bewegt.
    /// „eigen“ ist das Tempo aus Velocity (Laufen und Rückstoß), „fremd“ der Rest (aus Hindernissen
    /// herausgedrückt oder von außen versetzt). Verändert nichts am Spiel; kann weg, sobald der Fehler gefunden ist.
    /// </summary>
    public partial class EnemyMotionLog : Node
    {
        private const string LogPath  = "user://enemy_motion.log";
        private const float  FastSpeed   = 500f;   // px/s – der schnellste normale Gegner läuft gut 100
        private const float  MinDuration = 0.35f;  // s – einzelne Rückstöße sind kürzer
        private const float  JumpDistance = 100f;  // px in einem Schritt
        private const ulong  MaxBytes = 1024 * 1024;

        private sealed class Track
        {
            public Vector2 Last, From;
            public float   Fast, Path, Peak;
            public ulong   Seen;
            public string  Start, AtPeak;
        }

        private readonly Dictionary<EnemyBase, Track> _tracks = new();
        private readonly List<EnemyBase> _gone = new();
        private ulong _step;

        public override void _Ready()
        {
            ProcessPhysicsPriority = 120;   // nach Gegnern und WaterGuard (110)
            bool keep = FileAccess.FileExists(LogPath);
            if (keep)
                using (var f = FileAccess.Open(LogPath, FileAccess.ModeFlags.Read))
                    keep = f != null && f.GetLength() < MaxBytes;
            if (!keep) using (FileAccess.Open(LogPath, FileAccess.ModeFlags.Write)) { }
            Write($"=== Runde gestartet {Time.GetDatetimeStringFromSystem(false, true)} ===");
        }

        public override void _ExitTree()
        {
            foreach (var t in _tracks.Values) Finish(t, "Runde beendet");
            _tracks.Clear();
        }

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            _step++;
            foreach (var e in EnemyBase.Active)
            {
                if (!IsInstanceValid(e) || !e.IsInsideTree()) continue;
                Vector2 pos = e.GlobalPosition;
                if (!_tracks.TryGetValue(e, out var t))
                {
                    _tracks[e] = new Track { Last = pos, Seen = _step };
                    continue;
                }
                Vector2 moved = pos - t.Last;
                Vector2 before = t.Last;
                t.Last = pos;
                t.Seen = _step;

                float dist = moved.Length();
                if (dist >= JumpDistance)
                {
                    Finish(t, "Sprung");
                    Write($"SPRUNG {P(before)} -> {P(pos)} ({N(dist)} px) | {Describe(e, moved, dt)}");
                    continue;
                }

                float speed = dist / dt;
                if (speed < FastSpeed) { Finish(t, "wieder langsam"); continue; }
                if (t.Fast == 0f) { t.From = before; t.Start = Describe(e, moved, dt); }
                t.Fast += dt;
                t.Path += dist;
                if (speed > t.Peak) { t.Peak = speed; t.AtPeak = Describe(e, moved, dt); }
            }

            _gone.Clear();
            foreach (var (e, t) in _tracks) if (t.Seen != _step) _gone.Add(e);
            foreach (var e in _gone) { Finish(_tracks[e], "Gegner entfernt"); _tracks.Remove(e); }
        }

        private static void Finish(Track t, string why)
        {
            if (t.Fast >= MinDuration)
                Write($"FLUG {N(t.Fast, "0.00")} s, {N(t.Path)} px, {P(t.From)} -> {P(t.Last)}, Spitze {N(t.Peak)} px/s, Ende: {why}\n" +
                      $"    Beginn: {t.Start}\n    Spitze: {t.AtPeak}");
            t.Fast = t.Path = t.Peak = 0f;
            t.Start = t.AtPeak = null;
        }

        private string Describe(EnemyBase e, Vector2 moved, float dt)
        {
            Vector2 real = moved / dt, foreign = real - e.Velocity;
            var hits = new List<string>();
            for (int i = 0; i < e.GetSlideCollisionCount(); i++)
                if (e.GetSlideCollision(i)?.GetCollider() is Node n)
                    hits.Add($"{n.GetParent()?.Name}/{n.Name}");

            Vector2 screen = GetViewport().GetCanvasTransform() * e.GlobalPosition;
            bool visible = GetViewport().GetVisibleRect().HasPoint(screen);
            var map = GameWorld.Instance?.Map;
            string biome = map != null ? map.GetBiomeAt(e.GlobalPosition).ToString() : "?";
            string kind = string.IsNullOrEmpty(e.SceneFilePath) ? e.GetType().Name : e.SceneFilePath.GetFile().GetBaseName();
            return $"{kind} #{e.GetInstanceId()}{(e.IsElite ? " Champion" : "")}{(e.Hunting ? " Welle" : "")}{(e.IsFleeing ? " flieht" : "")}" +
                   $" bei {N(GameWorld.Instance?.Spawner?.RunTime ?? 0f)} s, {biome}, {(visible ? "im Bild" : "außerhalb")}" +
                   $", Tempo {P(real)}, eigen {P(e.Velocity)}, fremd {P(foreign)}, Lauftempo {N(e.MovementSpeed)}" +
                   $", {e.DescribePush()}, Maske {e.CollisionMask}, berührt [{string.Join(", ", hits)}]";
        }

        private static string N(float v, string format = "0") => v.ToString(format, CultureInfo.InvariantCulture);
        private static string P(Vector2 v) => $"({N(v.X)}, {N(v.Y)})";

        private static void Write(string line)
        {
            using var f = FileAccess.Open(LogPath, FileAccess.ModeFlags.ReadWrite);
            if (f == null) return;
            f.SeekEnd();
            f.StoreLine(line);
        }
    }
}
