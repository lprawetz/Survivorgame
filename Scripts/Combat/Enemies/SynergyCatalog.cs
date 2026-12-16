using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Synergie-Gegner: Unterstützer, die andere Gegner stärker machen. Sie werden im Lauf einer
    /// Runde nach und nach freigeschaltet und erscheinen vor allem in Trupps (EnemySpawner.SpawnSquad):
    /// ein Unterstützer mit einer Eskorte normaler Gegner aus dem Biom.
    ///
    ///   Moosmutter     (ab  5 min) heilt Gegner in der Nähe, hält Abstand
    ///   Stachelspucker (ab  7 min) Fernkampf: bläht den Kehlsack und spuckt einen Stachel
    ///   Rudelführer    (ab  9 min) Gegner folgen ihm und greifen mit ihm an; stirbt er, flieht das Rudel
    ///   Borkenwächter  (ab 10 min) langsamer Panzer, gibt Gegnern in der Nähe einen Borkenschild
    ///   Pfahlträger    (ab 13 min) rammt einen Blutpfahl in den Boden: Gegner im Umkreis schneller/stärker
    ///   Knochenrufer   (ab 16 min) erweckt gefallene Gegner als Knochenknechte
    ///   Seelenbinder   (ab 19 min) bindet Gegner zu einem Seelenband: Treffer werden auf alle verteilt
    ///   Sprengkäfer    (ab 14 min) begleiten Pfahlträger, bewachen den Blutpfahl, explodieren dort verstärkt
    ///
    /// Sprites: Assets/Characters/Enemies (vorläufig, erzeugt mit Tools/EnemyArt/Export-Enemies.ps1).
    /// </summary>
    public static class SynergyCatalog
    {
        public sealed record Entry(string Id, string Name, string ScenePath, float UnlockTime);

        public static readonly Entry[] Supports =
        {
            new("moosmutter",     "Moosmutter",     "res://Scenes/World/Enemies/Moosmutter.tscn",     300f),
            new("stachelspucker", "Stachelspucker", "res://Scenes/World/Enemies/Stachelspucker.tscn", 420f),
            new("rudelfuehrer",   "Rudelführer",    "res://Scenes/World/Enemies/Rudelfuehrer.tscn",   540f),
            new("borkenwaechter", "Borkenwächter",  "res://Scenes/World/Enemies/Borkenwaechter.tscn", 600f),
            new("pfahltraeger",   "Pfahlträger",    "res://Scenes/World/Enemies/Pfahltraeger.tscn",   780f),
            new("knochenrufer",   "Knochenrufer",   "res://Scenes/World/Enemies/Knochenrufer.tscn",   960f),
            new("seelenbinder",   "Seelenbinder",   "res://Scenes/World/Enemies/Seelenbinder.tscn",   1140f),
        };

        public const string BlutpfahlScene     = "res://Scenes/World/Enemies/Blutpfahl.tscn";
        public const string KnochenknechtScene = "res://Scenes/World/Enemies/Knochenknecht.tscn";
        /// <summary>Sprengkäfer: begleiten ab <see cref="SprengkaeferUnlock"/> die Trupps der Pfahlträger und bewachen deren Blutpfahl.</summary>
        public const string SprengkaeferScene  = "res://Scenes/World/Enemies/Sprengkaefer.tscn";
        public const float  SprengkaeferUnlock = 840f; // 14 min
        public const int    SprengkaeferPerSquad = 3;
        public const string PfahltraegerLeerTexture = "res://Assets/Characters/Enemies/PfahltraegerLeer.png";

        /// <summary>Früheste Freischaltung (vorher keine Trupps).</summary>
        public static float FirstUnlock => Supports[0].UnlockTime;

        public static List<Entry> Unlocked(float runTime)
        {
            var list = new List<Entry>();
            foreach (var e in Supports)
                if (runTime >= e.UnlockTime) list.Add(e);
            return list;
        }

        private static readonly Dictionary<string, PackedScene> _cache = new();

        public static PackedScene Load(string path)
        {
            if (_cache.TryGetValue(path, out var scene) && scene != null) return scene;
            scene = GD.Load<PackedScene>(path);
            _cache[path] = scene;
            return scene;
        }

        /// <summary>Lebende Unterstützer (für die Obergrenze im Spawner).</summary>
        public static int CountAlive()
        {
            int n = 0;
            foreach (var e in EnemyBase.Active)
                if (e.IsSupport && !e.IsDead) n++;
            return n;
        }
    }
}
