using Godot;
using System.Collections.Generic;
using SurvivorGame.Equipment;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Pixel-Art-Icons (16×16) der Set-Teile und des Heiltranks aus Assets/UI/Items.
    /// Dateiname: {SetId}_{Slot}.png, z. B. Kharad_Head.png. Erzeugt mit Tools/gen_item_icons.js.
    /// Ist ein Bild noch nicht vom Editor importiert, wird es direkt von der Platte geladen.
    /// </summary>
    public static class ItemIcons
    {
        public const string Folder = "res://Assets/UI/Items/";

        private static readonly Dictionary<string, Texture2D> _cache = new();

        public static Texture2D ForPiece(string setId, EquipmentSlot slot) => Load($"{setId}_{slot}");
        public static Texture2D Potion => Load("Potion");
        public static Texture2D ForItem(ItemDef item) => item == null ? null : Load(item.Icon);

        /// <summary>
        /// Icon einer Fähigkeit (Assets/UI/Abilities/{Id}.png, erzeugt mit Tools/gen_ability_icons.js).
        /// Legendäre Startattacken teilen die Id und damit das Icon ihrer Grundattacke.
        /// </summary>
        public static Texture2D ForAbility(Abilities.Ability a) => a == null ? null : Load(a.Id, AbilityFolder);
        public static Texture2D ForMaterial(MaterialType m) => Load(MaterialCatalog.Icon(m));

        public const string AbilityFolder = "res://Assets/UI/Abilities/";

        private static Texture2D Load(string name, string folder = Folder)
        {
            if (_cache.TryGetValue(folder + name, out var cached)) return cached;
            string path = folder + name + ".png";
            Texture2D tex = null;
            if (ResourceLoader.Exists(path))
                tex = GD.Load<Texture2D>(path);
            else
            {
                var img = Image.LoadFromFile(ProjectSettings.GlobalizePath(path));
                if (img != null && !img.IsEmpty()) tex = ImageTexture.CreateFromImage(img);
            }
            _cache[folder + name] = tex;
            return tex;
        }

        /// <summary>Icon als Bild (scharf skaliert), z. B. für HUD und Inventar-Slots.</summary>
        public static TextureRect Rect(Texture2D tex, float size, float alpha = 1f) => new()
        {
            Texture           = tex,
            CustomMinimumSize = new Vector2(size, size),
            ExpandMode        = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode       = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter     = CanvasItem.TextureFilterEnum.Nearest,
            Modulate          = new Color(1f, 1f, 1f, alpha),
            MouseFilter       = Control.MouseFilterEnum.Ignore,
        };

        /// <summary>Icon an einen Button hängen (scharf, max. 32 px laut Theme).</summary>
        public static void Attach(Button button, Texture2D tex)
        {
            if (tex == null) return;
            button.Icon          = tex;
            button.ExpandIcon    = true;   // auf Buttonhöhe vergrößert, begrenzt durch icon_max_width
            button.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
            button.CustomMinimumSize = new Vector2(button.CustomMinimumSize.X, Mathf.Max(button.CustomMinimumSize.Y, 46f));
        }
    }
}
