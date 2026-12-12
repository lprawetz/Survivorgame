using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Spielt Musik auf dem Bus "Music" und blendet zwischen Stücken weich über (Autoload "Music").
    ///
    /// Zwei Player wechseln sich ab: der neue wird lauter, der alte leiser (Equal-Power-Kurve,
    /// damit die Lautstärke in der Mitte nicht einbricht). Jedes Stück merkt sich, wo es
    /// aufgehört hat, und setzt dort wieder ein. So hört man beim Hin- und Herwechseln
    /// zwischen zwei Biomen nicht ständig denselben Anfang.
    ///
    /// Stücke liegen als &lt;name&gt;.wav in Assets/Audio/Music (erzeugt von Tools/gen_music.js).
    /// </summary>
    public partial class MusicManager : Node
    {
        public static MusicManager Instance { get; private set; }

        private const string MusicDir = "res://Assets/Audio/Music/";
        private const float Silent = -80f;

        /// <summary>Standard-Überblendzeit in Sekunden.</summary>
        public float DefaultFade { get; set; } = 3.5f;

        public string CurrentTrack { get; private set; }

        private AudioStreamPlayer _a, _b, _current;
        private Tween _tween;
        private readonly Dictionary<string, AudioStream> _cache = new();
        private readonly Dictionary<string, float> _resumeAt = new();

        public override void _EnterTree()
        {
            if (Instance == null) Instance = this;
            else QueueFree();
        }

        public override void _ExitTree()
        {
            if (Instance == this) Instance = null;
        }

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always; // Überblendung läuft auch im Pausenmenü weiter
            _a = CreatePlayer("MusicA");
            _b = CreatePlayer("MusicB");
        }

        private AudioStreamPlayer CreatePlayer(string name)
        {
            var p = new AudioStreamPlayer { Name = name, Bus = "Music", VolumeDb = Silent };
            AddChild(p);
            // Sicherheitsnetz, falls ein Stück ohne Loop-Marker importiert wurde
            p.Finished += () => { if (p == _current) p.Play(); };
            return p;
        }

        /// <summary>Wechselt zum Stück <paramref name="track"/> (Dateiname ohne .wav).</summary>
        public void Play(string track, float fade = -1f)
        {
            if (string.IsNullOrEmpty(track) || track == CurrentTrack) return;
            var stream = Load(track);
            if (stream == null) return;
            if (fade < 0f) fade = DefaultFade;

            var old = _current;
            var next = old == _a ? _b : _a;
            RememberPosition(old, CurrentTrack);

            // Wird gerade zu einem Stück zurückgewechselt, das noch ausklingt, läuft es einfach weiter
            float nextStart = 0f;
            if (next.Playing && next.Stream == stream)
                nextStart = Mathf.DbToLinear(next.VolumeDb);
            else
            {
                next.Stream = stream;
                next.VolumeDb = Silent;
                _resumeAt.TryGetValue(track, out float pos);
                next.Play(pos < stream.GetLength() ? pos : 0f);
            }
            float oldStart = old != null && old.Playing ? Mathf.DbToLinear(old.VolumeDb) : 0f;

            _current = next;
            CurrentTrack = track;
            Crossfade(old, oldStart, next, nextStart, fade);
        }

        /// <summary>Blendet die Musik aus und hält sie an.</summary>
        public void Stop(float fade = 1.5f)
        {
            if (_current == null) return;
            RememberPosition(_current, CurrentTrack);
            var old = _current;
            var other = old == _a ? _b : _a;
            float start = Mathf.DbToLinear(old.VolumeDb);
            _current = null;
            CurrentTrack = null;
            other.Stop();
            Crossfade(old, start, null, 0f, fade);
        }

        private void Crossfade(AudioStreamPlayer old, float oldStart, AudioStreamPlayer next, float nextStart, float fade)
        {
            _tween?.Kill();
            if (fade <= 0.01f)
            {
                SetVolume(next, 1f);
                old?.Stop();
                return;
            }
            _tween = CreateTween();
            _tween.TweenMethod(Callable.From<float>(t =>
            {
                float angle = t * Mathf.Pi * 0.5f;
                SetVolume(next, nextStart + (1f - nextStart) * Mathf.Sin(angle));
                SetVolume(old, oldStart * Mathf.Cos(angle));
            }), 0f, 1f, fade);
            if (old != null)
                _tween.TweenCallback(Callable.From(() => { if (old != _current) old.Stop(); }));
        }

        private static void SetVolume(AudioStreamPlayer p, float linear)
        {
            if (p == null) return;
            p.VolumeDb = linear <= 0.0001f ? Silent : Mathf.LinearToDb(linear);
        }

        private void RememberPosition(AudioStreamPlayer p, string track)
        {
            if (p != null && p.Playing && !string.IsNullOrEmpty(track))
                _resumeAt[track] = p.GetPlaybackPosition();
        }

        private AudioStream Load(string track)
        {
            if (_cache.TryGetValue(track, out var cached)) return cached;
            string path = MusicDir + track + ".wav";
            if (!ResourceLoader.Exists(path))
            {
                GD.PushWarning($"[MusicManager] Stück nicht gefunden: {path}");
                _cache[track] = null;
                return null;
            }
            var stream = GD.Load<AudioStream>(path);
            // Falls der Import den Loop-Marker ignoriert hat: Loop über die ganze Datei setzen
            if (stream is AudioStreamWav wav && wav.LoopMode == AudioStreamWav.LoopModeEnum.Disabled)
            {
                wav.LoopMode  = AudioStreamWav.LoopModeEnum.Forward;
                wav.LoopBegin = 0;
                wav.LoopEnd   = (int)(wav.GetLength() * wav.MixRate);
            }
            _cache[track] = stream;
            return stream;
        }
    }
}
