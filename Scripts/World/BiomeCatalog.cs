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

    /// <summary>Kartenfarben und Anzeigenamen der Biome (den Boden malt Shaders/WorldGround.gdshader).</summary>
    public static class BiomeCatalog
    {
        /// <summary>Farbe je Biom auf Minimap und Weltkarte.</summary>
        public static readonly Dictionary<BiomeType, Color> MapColors = new()
        {
            { BiomeType.Water,           new Color("#3DA5C0") },
            { BiomeType.FrozenWater,     new Color("#A8C8E8") },
            { BiomeType.Swamp,           new Color("#4F6B3A") },
            { BiomeType.Meadow,          new Color("#6BA358") },
            { BiomeType.Forest,          new Color("#4A7C3F") },
            { BiomeType.Mountains,       new Color("#8B7D5A") },
            { BiomeType.Desert,          new Color("#E8C87A") },
            { BiomeType.IceWaste,        new Color("#F0F4FF") },
            { BiomeType.IceMountain,     new Color("#6CA0C8") },
            { BiomeType.Volcano,         new Color("#3D3D3D") },
            { BiomeType.SemiDesert,      new Color("#E8C87A") * new Color(0.82f, 0.86f, 0.58f) },
            { BiomeType.Highland,        new Color("#6BA358") * new Color(0.86f, 0.82f, 0.62f) },
            { BiomeType.WetMeadow,       new Color("#6BA358") * new Color(0.62f, 0.80f, 0.72f) },
            { BiomeType.FrostCoast,      new Color("#F0F4FF") * new Color(0.72f, 0.86f, 1.00f) },
            { BiomeType.AshPlain,        new Color("#E8C87A") * new Color(0.45f, 0.42f, 0.40f) },
            { BiomeType.AshSnowSlope,    new Color("#F0F4FF") * new Color(0.50f, 0.50f, 0.56f) },
            { BiomeType.GlacierShore,    new Color("#F0F4FF") * new Color(0.80f, 0.95f, 1.00f) },
            { BiomeType.ScarredSlope,    new Color("#8B7D5A") * new Color(0.70f, 0.48f, 0.42f) },
            { BiomeType.ColdSteppe,      new Color("#E8C87A") * new Color(0.78f, 0.84f, 0.92f) },
            { BiomeType.Island,          new Color("#BFC27A") },
            { BiomeType.DragonGraveyard, new Color("#D8D2C0") },
            { BiomeType.HeroTomb,        Tombs.TombSite.ObeliskCyan },
            { BiomeType.Shallows,        new Color("#6FBFD2") },
            { BiomeType.Lava,            new Color("#F0641E") },
            { BiomeType.CooledLava,      new Color("#57474A") },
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
