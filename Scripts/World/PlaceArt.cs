using Godot;
using System.Collections.Generic;
using SurvivorGame.Villages;

namespace SurvivorGame.World
{
    /// <summary>
    /// Sprites der Orte (Schrein, Legendäre Schmiede, Türme, Heldengrab) aus Assets/World/Places
    /// (Tools/WorldArt/Export-PlaceSprites.ps1). Nur mit der neuen Weltgrafik; ohne sie zeichnen die
    /// Orte weiter ihre alten Formen. Leuchtende und bewegte Teile malen die Orte selbst darüber.
    /// </summary>
    public static class PlaceArt
    {
        private const string Dir = "res://Assets/World/Places/";
        private static Dictionary<string, VillageDef> _defs;

        /// <summary>Sprite, wenn die neue Weltgrafik an ist und das Bild existiert, sonst null.</summary>
        public static VillageDef Get(string name) => Core.GameplaySettings.NewWorldArt ? GetAlways(name) : null;

        /// <summary>Sprite unabhängig von der Weltgrafik-Option (Dörfer nutzen ihre Grafik immer).</summary>
        public static VillageDef GetAlways(string name)
        {
            _defs ??= VillageArt.LoadSet(Dir, "places.json");
            return _defs.TryGetValue(name, out var d) ? d : null;
        }

        /// <summary>
        /// Hängt das Sprite als Kind an <paramref name="owner"/> (Fußpunkt bei <paramref name="ground"/>,
        /// lokal). Es liegt hinter der eigenen Zeichnung des Orts, damit Runen und Licht darauf sitzen.
        /// Der Schlagschatten kommt auf die Schattenebene der Welt (−7).
        /// </summary>
        public static Sprite2D Attach(Node2D owner, VillageDef def, Vector2 ground, int shadowZ = -7)
        {
            var s = new Sprite2D
            {
                Texture          = def.Tex,
                Centered         = false,
                Position         = ground,
                Offset           = -def.Base,
                TextureFilter    = CanvasItem.TextureFilterEnum.Nearest,
                ShowBehindParent = true,
            };
            owner.AddChild(s);
            if (VillageArt.MakeShadow(def, ground) is { } sh)
            {
                sh.ZIndex = shadowZ; sh.ZAsRelative = false;
                owner.AddChild(sh);
            }
            return s;
        }
    }
}
