using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Combat;
using SurvivorGame.Equipment;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Gemeinsame Bausteine für Gegenstands-Anzeigen (Inventar, Händler, Level-Up):
    /// Attributfarben, farbige Wertezeilen und die Vorschau „was ändert sich beim Anlegen?“.
    /// </summary>
    public static class ItemInfo
    {
        public static readonly Color Better = new(0.55f, 1f, 0.55f);
        public static readonly Color Worse  = new(1f, 0.5f, 0.5f);

        public static Color AttributeColor(StatAttribute a) => a switch
        {
            StatAttribute.Intelligence => Abilities.Ability.ScalingColor(StatAttribute.Intelligence),
            StatAttribute.Strength     => Abilities.Ability.ScalingColor(StatAttribute.Strength),
            StatAttribute.Agility      => Abilities.Ability.ScalingColor(StatAttribute.Agility),
            StatAttribute.Constitution => new Color("FF9FA2"),
            StatAttribute.Willpower    => new Color("C95BBA"),
            _                          => new Color("96B8C3"),
        };

        /// <summary>Kurzform für enge Anzeigen (Level-Up-Leiste).</summary>
        public static string Short(StatAttribute a) => a switch
        {
            StatAttribute.Intelligence => "INT",
            StatAttribute.Strength     => "STR",
            StatAttribute.Agility      => "GES",   // Geschick
            StatAttribute.Constitution => "KON",
            StatAttribute.Willpower    => "WIL",
            _                          => "BEW",   // Beweglichkeit
        };

        /// <summary>Werte eines Gegenstands als BBCode, je Attribut eingefärbt; Verzauberung abgesetzt.</summary>
        public static string BonusesBBCode(ItemInstance item, string separator = "   ")
        {
            if (item?.Def == null) return "";
            var parts = new List<string>();
            foreach (var b in item.BonusesAt(item.Upgrade))
                parts.Add($"[color=#{AttributeColor(b.Attribute).ToHtml(false)}]{b.Attribute.ToGerman()}[/color] +{b.Amount}");
            string text = string.Join(separator, parts);
            if (item.EnchantAttr is StatAttribute ea && item.EnchantAmount != 0)
                text += $"\n[color=#86CAF4]✦ Verzaubert:[/color] [color=#{AttributeColor(ea).ToHtml(false)}]{ea.ToGerman()}[/color] +{item.EnchantAmount}";
            if (!string.IsNullOrEmpty(item.Def.Effect))
                text += $"\n[color=#EEA2D4]◆ {item.Def.Effect}[/color]";
            return text;
        }

        /// <summary>Typzeile „Brust · Selten · Schmied 2/5“.</summary>
        public static string TypeLine(ItemInstance item)
        {
            var def = item?.Def;
            if (def == null) return "";
            string slot = ItemCatalog.SlotName(def.Slot);
            string type = item.Name.StartsWith(slot) ? ItemCatalog.RarityName(item.Rarity) : $"{slot} · {ItemCatalog.RarityName(item.Rarity)}";
            if (item.Upgrade > 0) type += $" · Schmied {item.Upgrade}/{ItemDef.MaxUpgrade}";
            return type;
        }

        /// <summary>Getragene Teile in den Plätzen, in die <paramref name="def"/> passt (Ringe: beide).</summary>
        public static List<ItemInstance> WornFor(SetManager sm, ItemDef def)
        {
            var list = new List<ItemInstance>();
            if (sm == null || def == null) return list;
            foreach (var s in EquipSlots.For(def.Slot))
                if (sm.Worn.TryGetValue(s, out var it) && it != null) list.Add(it);
            return list;
        }

        /// <summary>
        /// Attributänderung, wenn <paramref name="item"/> angelegt (nicht getragen) bzw. abgelegt
        /// (getragen) würde. Anlegen: freier Platz, sonst wird das Teil im ersten passenden Platz ersetzt.
        /// </summary>
        public static Dictionary<StatAttribute, int> EquipDelta(SetManager sm, ItemInstance item)
        {
            var d = new Dictionary<StatAttribute, int>();
            if (item?.Def == null || sm == null) return d;

            void Add(ItemInstance it, int sign)
            {
                if (it == null) return;
                foreach (var b in it.Bonuses())
                    d[b.Attribute] = (d.TryGetValue(b.Attribute, out int n) ? n : 0) + sign * b.Amount;
            }

            if (sm.IsWorn(item)) { Add(item, -1); return d; }
            var slots = EquipSlots.For(item.Def.Slot);
            ItemInstance replaced = null;
            bool free = false;
            foreach (var s in slots) if (!sm.Worn.ContainsKey(s)) { free = true; break; }
            if (!free && slots.Length > 0) sm.Worn.TryGetValue(slots[0], out replaced);
            Add(item, 1);
            Add(replaced, -1);
            return d;
        }
    }
}
