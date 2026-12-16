using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;

namespace SurvivorGame.Equipment
{
    /// <summary>
    /// Die 8 Ausrüstungsplätze (Diablo-Stil). Die ersten vier entsprechen EquipmentSlot (Set-Plätze),
    /// Amulett und Gürtel entsprechen ItemSlot; Ringe haben zwei Plätze.
    /// </summary>
    public enum EquipSlot { Head, Chest, Hands, Feet, Amulet, Belt, Ring1, Ring2 }

    public static class EquipSlots
    {
        public const int Count = 8;

        public static string Name(EquipSlot s) => s switch
        {
            EquipSlot.Ring1 => "Ring links",
            EquipSlot.Ring2 => "Ring rechts",
            _               => ItemCatalog.SlotName(ToItemSlot(s)),
        };

        public static ItemSlot ToItemSlot(EquipSlot s) =>
            s is EquipSlot.Ring1 or EquipSlot.Ring2 ? ItemSlot.Ring : (ItemSlot)(int)s;

        /// <summary>Plätze, auf die ein Gegenstand dieser Art passt.</summary>
        public static EquipSlot[] For(ItemSlot s) =>
            s == ItemSlot.Ring ? new[] { EquipSlot.Ring1, EquipSlot.Ring2 } : new[] { (EquipSlot)(int)s };

        public static bool IsSetSlot(EquipSlot s) => (int)s < EquipmentSetData.SlotCount;
    }

    /// <summary>
    /// Ein konkreter Gegenstand im Besitz eines Spielers: Grundwerte aus dem Katalog (fest),
    /// Aufwertungsstufe vom Schmied (0–5) und optional eine Verzauberung (ein Zusatzwert).
    /// Beim Verzauberer lassen sich die Grundwerte einzeln neu würfeln (Rolls).
    /// </summary>
    public class ItemInstance
    {
        public string         DefId         { get; }
        public int            Upgrade       { get; set; }
        public StatAttribute? EnchantAttr   { get; set; }
        public int            EnchantAmount { get; set; }
        /// <summary>Seltenheit dieses Exemplars (ItemGenerator); null = wie im Katalog (alte Spielstände, Set, Unique).</summary>
        public ItemRarity?    RarityOverride { get; set; }
        /// <summary>Erzeugter Name (z. B. „Eisenhelm der Kraft“); null = Katalogname.</summary>
        public string         CustomName    { get; set; }
        /// <summary>Vom ItemGenerator erzeugt (eigene Seltenheit und Werte statt fester Katalogwerte).</summary>
        public bool           IsGenerated   => RarityOverride != null;
        public ItemRarity     Rarity        => RarityOverride ?? Def?.Rarity ?? ItemRarity.Normal;

        /// <summary>Grundwerte dieses Exemplars auf Stufe 0 (null = wie im Katalog).</summary>
        public AttributeBonus[] Rolls       { get; set; }

        public ItemInstance(string defId, int upgrade = 0)
        {
            DefId   = defId;
            Upgrade = upgrade;
        }

        public ItemDef Def => ItemCatalog.All.TryGetValue(DefId, out var d) ? d : null;
        public bool    IsValid => Def != null;
        public string  Name    => CustomName != null ? (Upgrade > 0 ? $"{CustomName} +{Upgrade}" : CustomName) : Def?.DisplayName(Upgrade) ?? DefId;
        /// <summary>Name ohne Aufwertungsstufe.</summary>
        public string  BaseName => CustomName ?? Def?.Name ?? DefId;
        public bool    IsMaxUpgrade => Upgrade >= ItemDef.MaxUpgrade;

        /// <summary>Grundwerte auf Stufe 0: eigene (neu gewürfelte) oder die aus dem Katalog.</summary>
        public AttributeBonus[] BaseRolls => Rolls ?? Def?.Bonuses ?? System.Array.Empty<AttributeBonus>();

        /// <summary>Grundwerte auf einer Aufwertungsstufe (ohne Verzauberung).</summary>
        public IEnumerable<AttributeBonus> BonusesAt(int upgrade)
        {
            var def = Def;
            if (def == null) yield break;
            foreach (var b in BaseRolls) yield return new AttributeBonus(b.Attribute, def.BonusAt(b.Amount, upgrade));
        }

        /// <summary>z. B. „Konstitution +3, Stärke +1“ (Grundwerte auf einer Stufe, ohne Verzauberung).</summary>
        public string DescribeBaseAt(int upgrade)
        {
            var parts = new List<string>();
            foreach (var b in BonusesAt(upgrade)) parts.Add($"{b.Attribute.ToGerman()} +{b.Amount}");
            return string.Join(", ", parts);
        }

        /// <summary>Alle Werte: Grundwerte auf der Aufwertungsstufe plus Verzauberung.</summary>
        public IEnumerable<AttributeBonus> Bonuses()
        {
            foreach (var b in BonusesAt(Upgrade)) yield return b;
            if (EnchantAttr is StatAttribute a && EnchantAmount != 0)
                yield return new AttributeBonus(a, EnchantAmount);
        }

        /// <summary>z. B. „Konstitution +3, Stärke +1 · Verzaubert: Beweglichkeit +2".</summary>
        public string DescribeBonuses()
        {
            string text = DescribeBaseAt(Upgrade);
            if (EnchantAttr is StatAttribute a && EnchantAmount != 0)
                text += $" · Verzaubert: {a.ToGerman()} +{EnchantAmount}";
            return text;
        }

        public Color RarityColor => ItemCatalog.RarityColor(Rarity);

        // ─── Spielstand ───────────────────────────────────────────────────

        public Godot.Collections.Dictionary Capture()
        {
            var d = new Godot.Collections.Dictionary { ["id"] = DefId, ["up"] = Upgrade };
            if (EnchantAttr is StatAttribute a) { d["ea"] = (int)a; d["en"] = EnchantAmount; }
            if (RarityOverride is ItemRarity rar) d["rar"] = (int)rar;
            if (CustomName != null) d["n"] = CustomName;
            if (Rolls != null)
            {
                var r = new Godot.Collections.Array();
                foreach (var b in Rolls) { r.Add((int)b.Attribute); r.Add(b.Amount); }
                d["r"] = r;
            }
            return d;
        }

        public static ItemInstance FromDict(Godot.Collections.Dictionary d)
        {
            var it = new ItemInstance(Core.SessionSave.Str(d, "id"), Mathf.Clamp(Core.SessionSave.Int(d, "up"), 0, ItemDef.MaxUpgrade));
            if (d.ContainsKey("ea"))
            {
                it.EnchantAttr   = (StatAttribute)Core.SessionSave.Int(d, "ea");
                it.EnchantAmount = Core.SessionSave.Int(d, "en");
            }
            if (d.ContainsKey("rar")) it.RarityOverride = (ItemRarity)Core.SessionSave.Int(d, "rar");
            if (d.ContainsKey("n"))   it.CustomName     = Core.SessionSave.Str(d, "n");
            // Eigene Grundwerte: erzeugte Gegenstände beliebig viele Zeilen, alte nur passend zum Katalog
            if (it.IsValid && d.TryGetValue("r", out Variant rv) && rv.VariantType == Variant.Type.Array)
            {
                var r = rv.AsGodotArray();
                int lines = it.IsGenerated ? r.Count / 2 : it.Def.Bonuses.Length;
                if (r.Count == lines * 2 && lines > 0)
                {
                    it.Rolls = new AttributeBonus[lines];
                    for (int i = 0; i < it.Rolls.Length; i++)
                        it.Rolls[i] = new AttributeBonus((StatAttribute)r[i * 2].AsInt32(), r[i * 2 + 1].AsInt32());
                }
            }
            return it.IsValid ? it : null;
        }
    }
}
