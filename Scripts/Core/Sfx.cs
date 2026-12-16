using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Spielt kurze Soundeffekte (Assets/Audio/SFX/&lt;name&gt;.wav, erzeugt mit Tools/gen_sfx.js) auf dem Bus „SFX“.
    /// Mit Position räumlich (AudioStreamPlayer2D in der Welt), sonst ohne Ortung.
    /// Jeder Aufruf bekommt einen eigenen Player, der sich nach dem Abspielen entfernt.
    /// </summary>
    public static class Sfx
    {
        private const string Dir = "res://Assets/Audio/SFX/";
        private static readonly Dictionary<string, AudioStream> Cache = new();

        private static AudioStream Load(string name)
        {
            if (Cache.TryGetValue(name, out var s)) return s;
            string path = Dir + name + ".wav";
            s = ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
            Cache[name] = s;
            return s;
        }

        /// <summary>Effekt an einer Weltposition abspielen (leicht variierte Tonhöhe, damit Wiederholungen nicht gleich klingen).</summary>
        public static void PlayAt(Node caller, string name, Vector2 at, float volumeDb = 0f, float pitchJitter = 0.06f)
        {
            var stream = Load(name);
            if (stream == null || caller == null || !caller.IsInsideTree()) return;
            var p = new AudioStreamPlayer2D
            {
                Stream = stream, Bus = "SFX", VolumeDb = volumeDb, GlobalPosition = at,
                PitchScale = 1f + (float)GD.RandRange(-pitchJitter, pitchJitter), MaxDistance = 1600f,
            };
            p.Finished += p.QueueFree;
            GameWorld.AddToWorld(caller, p);
            p.Play();
        }
    }
}
