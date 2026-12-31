using Godot;
using System.Collections.Generic;
using SurvivorGame.Core;

namespace SurvivorGame
{
    /// <summary>
    /// Wählt die Musik nach dem Biom unter der Spielergruppe (Mittelpunkt aller Spieler,
    /// wie die Coop-Kamera) und lässt den MusicManager überblenden.
    ///
    /// Ein Wechsel passiert erst, wenn die Gruppe <see cref="SwitchDelay"/> Sekunden im neuen
    /// Biom ist. Wer nur kurz eine Grenze streift, löst keinen Wechsel aus.
    /// Übergangsbiome verwenden das Stück eines ihrer Nachbarbiome.
    /// </summary>
    public partial class BiomeMusic : Node
    {
        public static readonly Dictionary<BiomeType, string> Tracks = new()
        {
            { BiomeType.Meadow,          "meadow" },
            { BiomeType.Highland,        "meadow" },
            { BiomeType.Forest,          "forest" },
            { BiomeType.Swamp,           "swamp" },
            { BiomeType.WetMeadow,       "swamp" },
            { BiomeType.Mountains,       "mountains" },
            { BiomeType.Desert,          "desert" },
            { BiomeType.SemiDesert,      "desert" },
            { BiomeType.IceWaste,        "ice" },
            { BiomeType.IceMountain,     "ice" },
            { BiomeType.FrozenWater,     "ice" },
            { BiomeType.FrostCoast,      "ice" },
            { BiomeType.GlacierShore,    "ice" },
            { BiomeType.ColdSteppe,      "ice" },
            { BiomeType.Volcano,         "volcano" },
            { BiomeType.AshPlain,        "volcano" },
            { BiomeType.AshSnowSlope,    "volcano" },
            { BiomeType.ScarredSlope,    "volcano" },
            { BiomeType.Water,           "sea" },
            { BiomeType.Island,          "sea" },
            { BiomeType.DragonGraveyard, "dragon_graveyard" },
            { BiomeType.HeroTomb,        "hero_tomb" },
            { BiomeType.Lava,            "volcano" },
            { BiomeType.CooledLava,      "volcano" },
        };

        /// <summary>So lange muss die Gruppe im neuen Biom sein, bevor die Musik wechselt.</summary>
        [Export] public float SwitchDelay { get; set; } = 2.0f;
        [Export] public float CrossfadeTime { get; set; } = 4.0f;

        private const float CheckInterval = 0.25f;
        private float _checkTimer;
        private string _candidate;
        private float _candidateTime;
        private bool _started;

        public override void _Process(double delta)
        {
            _checkTimer -= (float)delta;
            if (_checkTimer > 0f) return;
            float dt = CheckInterval - _checkTimer;
            _checkTimer = CheckInterval;

            var music = MusicManager.Instance;
            var map = GameWorld.Instance?.Map;
            if (music == null || map == null || !TryGetGroupCenter(out var center)) return;

            string track = Tracks.TryGetValue(map.GetBiomeAt(center), out var t) ? t : "meadow";

            if (!_started) // Rundenbeginn: sofort das passende Stück, kurz eingeblendet
            {
                _started = true;
                _candidate = track;
                music.Play(track, 2.0f);
                return;
            }

            if (track != _candidate)
            {
                _candidate = track;
                _candidateTime = 0f;
                return;
            }
            _candidateTime += dt;
            if (_candidateTime >= SwitchDelay && track != music.CurrentTrack)
                music.Play(track, CrossfadeTime);
        }

        public override void _ExitTree()
        {
            MusicManager.Instance?.Stop(1.0f);
        }

        private bool TryGetGroupCenter(out Vector2 center)
        {
            center = Vector2.Zero;
            int n = 0;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Node2D p && IsInstanceValid(p)) { center += p.GlobalPosition; n++; }
            if (n == 0) return false;
            center /= n;
            return true;
        }
    }
}
