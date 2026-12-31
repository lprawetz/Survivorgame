using Godot;
using System.Collections.Generic;

namespace SurvivorGame
{
    public enum BiomeType
    {
        // Basisbiome
        Water,
        FrozenWater,
        Swamp,
        Meadow,
        Forest,
        Mountains,
        Desert,
        IceWaste,
        IceMountain,
        Volcano,

        // Übergangsbiome (GamesPlan Kap. 6)
        SemiDesert,     // Halbwüste / Dornsteppe      (Wald ↔ Wüste)
        Highland,       // Hochweide                   (Wiese ↔ Berge)
        WetMeadow,      // Nasswiese / Schilfzone      (Wiese ↔ Sumpf)
        FrostCoast,     // Frostküste                  (Wasser ↔ Eiswüste)
        AshPlain,       // Ascheebene                  (Vulkan ↔ Wüste, Sumpf ↔ Vulkan)
        AshSnowSlope,   // Asche-Schneeflanke          (Vulkan ↔ Eis)
        GlacierShore,   // Gletscherufer               (Eisgebirge ↔ gefrorenes Wasser)
        ScarredSlope,   // Vernarbte Hänge / Lavafeld  (Wald/Wiese ↔ Vulkan)
        ColdSteppe,     // Kältesteppe                 (Wüste ↔ Eis, Kernbiome ↔ Eis)

        // Sonderbiome auf Inseln (GamesPlan Kap. 3.3)
        Island,
        DragonGraveyard,
        HeroTomb,

        // Läufe in Welten aus Flussgebieten (ab Generation 4)
        Shallows,       // Wasserlauf, Furt: seicht und begehbar
        Lava,           // glühend, sperrt
        CooledLava,     // erstarrt, begehbar
    }

    /// <summary>
    /// Darstellung und Anzeigenamen der Biome.
    ///
    /// Jedes Biom nutzt eine Textur-Gruppe (Quelle im TileSet). Übergangs- und Sonderbiome
    /// haben noch keine eigenen Grafiken und verwenden vorerst eine eingefärbte Variante
    /// einer Basis-Textur (Alternative-Tile mit Modulate).
    /// </summary>
    public static class BiomeCatalog
    {
        /// <summary>Eine Texturquelle: Datei und optional ein Ausschnitt daraus.</summary>
        public readonly struct TextureDef
        {
            public string  Path   { get; }
            public Rect2I? Region { get; }
            public TextureDef(string path, Rect2I? region = null) { Path = path; Region = region; }
        }

        private const string Tiles = "res://Assets/World/Tiles/";

        /// <summary>Textur-Gruppen: Index = Source-ID im TileSet. Mehrere Einträge = zufällige Varianten.</summary>
        public static readonly Dictionary<BiomeType, TextureDef[]> TextureGroups = new()
        {
            { BiomeType.Water,       new[] { new TextureDef(Tiles + "Water_sketch.svg") } },
            { BiomeType.FrozenWater, new[] { new TextureDef(Tiles + "FrozenWater_sketch.svg") } },
            { BiomeType.Swamp,       new[] { new TextureDef(Tiles + "Swamp_sketch.svg") } },
            { BiomeType.Meadow,      new[] { new TextureDef(Tiles + "Grass1.png"), new TextureDef(Tiles + "Grass2.png"),
                                             new TextureDef(Tiles + "Grass3.png"), new TextureDef(Tiles + "Grass4.png") } },
            { BiomeType.Forest,      new[] { new TextureDef(Tiles + "Forest1.png"), new TextureDef(Tiles + "Forest2.png") } },
            { BiomeType.Mountains,   new[] { new TextureDef(Tiles + "Mountain1.png"), new TextureDef(Tiles + "Mountain2.png"),
                                             new TextureDef(Tiles + "Mountain3.png") } },
            { BiomeType.Desert,      new[] { new TextureDef(Tiles + "Desert1.png"), new TextureDef(Tiles + "Desert2.png") } },
            // Eis-Kacheln liegen nur im Sammelbild Tilemap.png (Zeile 5)
            { BiomeType.IceWaste,    new[] { new TextureDef(Tiles + "Tilemap.png", new Rect2I(0, 1024, 256, 256)),
                                             new TextureDef(Tiles + "Tilemap.png", new Rect2I(256, 1024, 256, 256)) } },
            { BiomeType.IceMountain, new[] { new TextureDef(Tiles + "IceMountain_sketch.svg") } },
            { BiomeType.Volcano,     new[] { new TextureDef(Tiles + "Volcano1.png"), new TextureDef(Tiles + "Volcano2.png"),
                                             new TextureDef(Tiles + "Volcano3.png"), new TextureDef(Tiles + "Volcano4.png"),
                                             new TextureDef(Tiles + "Volcano5.png"), new TextureDef(Tiles + "Volcano6.png") } },
        };

        /// <summary>Ersatzfarbe falls eine Textur nicht geladen werden kann.</summary>
        public static readonly Dictionary<BiomeType, Color> FallbackColors = new()
        {
            { BiomeType.Water,       new Color("#3DA5C0") },
            { BiomeType.FrozenWater, new Color("#A8C8E8") },
            { BiomeType.Swamp,       new Color("#4F6B3A") },
            { BiomeType.Meadow,      new Color("#6BA358") },
            { BiomeType.Forest,      new Color("#4A7C3F") },
            { BiomeType.Mountains,   new Color("#8B7D5A") },
            { BiomeType.Desert,      new Color("#E8C87A") },
            { BiomeType.IceWaste,    new Color("#F0F4FF") },
            { BiomeType.IceMountain, new Color("#6CA0C8") },
            { BiomeType.Volcano,     new Color("#3D3D3D") },
        };

        /// <summary>Darstellung je Biom: Textur-Gruppe + Einfärbung (Weiß = Original).</summary>
        public static readonly Dictionary<BiomeType, (BiomeType Group, Color Tint)> Visuals = new()
        {
            { BiomeType.Water,           (BiomeType.Water,       Colors.White) },
            { BiomeType.FrozenWater,     (BiomeType.FrozenWater, Colors.White) },
            { BiomeType.Swamp,           (BiomeType.Swamp,       Colors.White) },
            { BiomeType.Meadow,          (BiomeType.Meadow,      Colors.White) },
            { BiomeType.Forest,          (BiomeType.Forest,      Colors.White) },
            { BiomeType.Mountains,       (BiomeType.Mountains,   Colors.White) },
            { BiomeType.Desert,          (BiomeType.Desert,      Colors.White) },
            { BiomeType.IceWaste,        (BiomeType.IceWaste,    Colors.White) },
            { BiomeType.IceMountain,     (BiomeType.IceMountain, Colors.White) },
            { BiomeType.Volcano,         (BiomeType.Volcano,     Colors.White) },

            { BiomeType.SemiDesert,      (BiomeType.Desert,      new Color(0.82f, 0.86f, 0.58f)) },
            { BiomeType.Highland,        (BiomeType.Meadow,      new Color(0.86f, 0.82f, 0.62f)) },
            { BiomeType.WetMeadow,       (BiomeType.Meadow,      new Color(0.62f, 0.80f, 0.72f)) },
            { BiomeType.FrostCoast,      (BiomeType.IceWaste,    new Color(0.72f, 0.86f, 1.00f)) },
            { BiomeType.AshPlain,        (BiomeType.Desert,      new Color(0.45f, 0.42f, 0.40f)) },
            { BiomeType.AshSnowSlope,    (BiomeType.IceWaste,    new Color(0.50f, 0.50f, 0.56f)) },
            { BiomeType.GlacierShore,    (BiomeType.IceWaste,    new Color(0.80f, 0.95f, 1.00f)) },
            { BiomeType.ScarredSlope,    (BiomeType.Mountains,   new Color(0.70f, 0.48f, 0.42f)) },
            { BiomeType.ColdSteppe,      (BiomeType.Desert,      new Color(0.78f, 0.84f, 0.92f)) },

            { BiomeType.Island,          (BiomeType.Meadow,      new Color(1.00f, 1.00f, 0.80f)) },
            { BiomeType.DragonGraveyard, (BiomeType.Mountains,   new Color(0.92f, 0.90f, 0.82f)) },
            { BiomeType.HeroTomb,        (BiomeType.Mountains,   new Color(0.55f, 0.90f, 0.95f)) }, // Obelisk-Cyan

            { BiomeType.Shallows,        (BiomeType.Water,       new Color(1.15f, 1.12f, 1.05f)) },
            { BiomeType.Lava,            (BiomeType.Volcano,     new Color(1.60f, 0.70f, 0.30f)) },
            { BiomeType.CooledLava,      (BiomeType.Volcano,     new Color(0.80f, 0.76f, 0.76f)) },
        };

        public static readonly Dictionary<BiomeType, string> DisplayNames = new()
        {
            { BiomeType.Water,           "Wasser" },
            { BiomeType.FrozenWater,     "Gefrorenes Wasser" },
            { BiomeType.Swamp,           "Sumpf" },
            { BiomeType.Meadow,          "Wiese" },
            { BiomeType.Forest,          "Wald" },
            { BiomeType.Mountains,       "Berge" },
            { BiomeType.Desert,          "Wüste" },
            { BiomeType.IceWaste,        "Eiswüste" },
            { BiomeType.IceMountain,     "Eisgebirge" },
            { BiomeType.Volcano,         "Vulkan" },
            { BiomeType.SemiDesert,      "Halbwüste" },
            { BiomeType.Highland,        "Hochweide" },
            { BiomeType.WetMeadow,       "Nasswiese" },
            { BiomeType.FrostCoast,      "Frostküste" },
            { BiomeType.AshPlain,        "Ascheebene" },
            { BiomeType.AshSnowSlope,    "Asche-Schneeflanke" },
            { BiomeType.GlacierShore,    "Gletscherufer" },
            { BiomeType.ScarredSlope,    "Vernarbte Hänge" },
            { BiomeType.ColdSteppe,      "Kältesteppe" },
            { BiomeType.Island,          "Insel" },
            { BiomeType.DragonGraveyard, "Drachenfriedhof" },
            { BiomeType.HeroTomb,        "Grab der Helden" },
            { BiomeType.Shallows,        "Seichtes Wasser" },
            { BiomeType.Lava,            "Lava" },
            { BiomeType.CooledLava,      "Erstarrte Lava" },
        };

        public static string GetDisplayName(BiomeType biome) =>
            DisplayNames.TryGetValue(biome, out var name) ? name : biome.ToString();
    }
}
