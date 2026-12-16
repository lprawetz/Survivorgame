using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Characters;

namespace SurvivorGame.Equipment
{
    /// <summary>
    /// Erzeugt Gegenstände statt fester Katalogeinträge:
    ///   1. Seltenheit würfeln (Gewöhnlich 50 · Magisch 35 · Selten 15, mit Mindestseltenheit);
    ///      mit kleiner Chance stattdessen ein Unique aus dem festen Pool.
    ///   2. Grundtyp für den Platz wählen (Icon, Material, Grundname – siehe ItemCatalog).
    ///   3. Eigenschaften: Anzahl der Zeilen nach Seltenheit (1 / 2 / 3), Attribute zufällig
    ///      und verschieden. Das Wertbudget der Seltenheit wird zufällig verteilt, die erste
    ///      Zeile bekommt den größten Anteil. Beweglichkeit (Endurance) zählt doppelt (wie beim Level-up).
    ///   4. Name: Gewöhnlich = Grundname, Magisch = „Grundname der Kraft“ (Hauptattribut),
    ///      Selten = Grundname mit Beinamen („Eisenhelm „Rabenschwinge““).
    /// Set-Teile und Uniques bleiben feste Katalogeinträge.
    /// </summary>
    public static class ItemGenerator
    {
        private static readonly RandomNumberGenerator Rng = CreateRng();
        private static RandomNumberGenerator CreateRng() { var r = new RandomNumberGenerator(); r.Randomize(); return r; }

        /// <summary>Chance, dass statt eines erzeugten Gegenstands ein Unique fällt.</summary>
        public const float UniqueChance      = 0.02f;
        public const float UniqueChanceMagic = 0.05f; // wenn mindestens „Magisch“ garantiert ist (Boss, Schatz, Hort)

        /// <summary>Wertbudget (Wertpunkte) je Seltenheit; Brustteile +1.</summary>
        public static int Budget(ItemRarity r, ItemSlot slot) =>
            (r switch { ItemRarity.Magic => 4, ItemRarity.Rare => 7, _ => 2 }) + (slot == ItemSlot.Chest ? 1 : 0);

        public static int Lines(ItemRarity r) => r switch { ItemRarity.Magic => 2, ItemRarity.Rare => 3, _ => 1 };

        // Grundnamen ohne Beinamen (die alten Katalognamen tragen teils schon einen)
        private static readonly Dictionary<string, string> BaseNames = new()
        {
            ["Ring_Siegel"]   = "Siegelring",
            ["Ring_Boeen"]    = "Böenring",
            ["Belt_Wacht"]    = "Kettengürtel",
            ["Chest_Robe"]    = "Adeptenrobe",
            ["Amulet_Sturmauge"] = "Sturmstein",
        };

        private static string BaseName(ItemDef def) => BaseNames.TryGetValue(def.Id, out var n) ? n : def.Name;

        private static string Suffix(StatAttribute a) => a switch
        {
            StatAttribute.Strength     => "der Kraft",
            StatAttribute.Constitution => "der Standhaftigkeit",
            StatAttribute.Agility      => "des Geschicks",
            StatAttribute.Intelligence => "der Weisheit",
            StatAttribute.Willpower    => "des Willens",
            _                          => "der Beweglichkeit",
        };

        private static readonly string[] Epithets =
        {
            "Rabenschwinge", "Sturmruf", "Glutherz", "Nachtwind", "Eisenwille", "Dornenkranz", "Sternfall",
            "Aschenkuss", "Wolfsbiss", "Grabesstille", "Donnerhall", "Frostbiss", "Seelenfunke", "Felsgrund",
            "Schattentanz", "Blutmond", "Morgenrot", "Wellenbrecher", "Knochenlied", "Funkenflug",
        };

        /// <summary>Grundtypen: alle Katalogeinträge außer Set-Teilen und Uniques.</summary>
        public static IEnumerable<ItemDef> BaseTypes()
        {
            foreach (var def in ItemCatalog.All.Values)
                if (def.Rarity is not (ItemRarity.Set or ItemRarity.Unique)) yield return def;
        }

        /// <summary>Neuer Gegenstand für Plätze, die <paramref name="fits"/> erlaubt.</summary>
        public static ItemInstance Roll(Func<ItemSlot, bool> fits, ItemRarity minRarity = ItemRarity.Normal)
        {
            // Unique?
            float uChance = minRarity >= ItemRarity.Magic ? UniqueChanceMagic : UniqueChance;
            if (Rng.Randf() < uChance && RollUnique(fits) is { } unique) return unique;

            var bases = new List<ItemDef>();
            foreach (var def in BaseTypes()) if (fits(def.Slot)) bases.Add(def);
            if (bases.Count == 0) return null;
            var baseDef = bases[Rng.RandiRange(0, bases.Count - 1)];

            var rarity = RollRarity(minRarity);
            var item = new ItemInstance(baseDef.Id, Rng.Randf() < 0.1f ? 1 : 0) // selten schon aufgewertet
            {
                RarityOverride = rarity,
                Rolls          = RollBonuses(rarity, baseDef.Slot),
            };
            item.CustomName = MakeName(baseDef, rarity, item.Rolls);
            return item;
        }

        private static ItemRarity RollRarity(ItemRarity min)
        {
            var pool = new List<(ItemRarity R, int W)>();
            if (min <= ItemRarity.Normal) pool.Add((ItemRarity.Normal, 50));
            if (min <= ItemRarity.Magic)  pool.Add((ItemRarity.Magic, 35));
            pool.Add((ItemRarity.Rare, 15));
            int total = 0; foreach (var e in pool) total += e.W;
            int roll = Rng.RandiRange(0, total - 1);
            foreach (var e in pool) { roll -= e.W; if (roll < 0) return e.R; }
            return ItemRarity.Rare;
        }

        public static ItemInstance RollUnique(Func<ItemSlot, bool> fits)
        {
            var pool = new List<ItemDef>();
            foreach (var def in ItemCatalog.All.Values)
                if (def.Rarity == ItemRarity.Unique && fits(def.Slot)) pool.Add(def);
            return pool.Count == 0 ? null : new ItemInstance(pool[Rng.RandiRange(0, pool.Count - 1)].Id);
        }

        /// <summary>Verschiedene Attribute, Budget zufällig verteilt (erste Zeile mit dem größten Anteil).</summary>
        public static AttributeBonus[] RollBonuses(ItemRarity rarity, ItemSlot slot)
        {
            int lines  = Lines(rarity);
            int budget = Budget(rarity, slot);

            var attrs = new List<StatAttribute>((StatAttribute[])Enum.GetValues(typeof(StatAttribute)));
            var pick = new StatAttribute[lines];
            for (int i = 0; i < lines; i++)
            {
                int k = Rng.RandiRange(0, attrs.Count - 1);
                pick[i] = attrs[k];
                attrs.RemoveAt(k);
            }

            // Wertpunkte: jede Zeile mindestens 1, der Rest zufällig (erste Zeile doppelt gewichtet)
            var vp = new int[lines];
            for (int i = 0; i < lines; i++) vp[i] = 1;
            for (int left = budget - lines; left > 0; left--)
            {
                int w = Rng.RandiRange(0, lines); // 0 und 1 → erste Zeile
                vp[Mathf.Max(0, w - 1)]++;
            }
            // Größter Anteil nach vorn
            Array.Sort(vp); Array.Reverse(vp);

            var result = new AttributeBonus[lines];
            for (int i = 0; i < lines; i++) result[i] = FromPoints(pick[i], vp[i]);
            return result;
        }

        /// <summary>Wertpunkte → Bonus (Ausdauer zählt doppelt).</summary>
        public static AttributeBonus FromPoints(StatAttribute a, int vp) =>
            new(a, a == StatAttribute.Endurance ? Mathf.Max(1, Mathf.RoundToInt(vp / 2f)) : Mathf.Max(1, vp));

        public static int Points(AttributeBonus b) => b.Attribute == StatAttribute.Endurance ? b.Amount * 2 : b.Amount;

        /// <summary>Spanne der Wertpunkte einer Zeile beim Neuwürfeln (Verzauberer), aus dem Budget abgeleitet.</summary>
        public static (int Lo, int Hi) RerollPoints(ItemInstance item, int line)
        {
            int lines = Mathf.Max(1, item.BaseRolls.Length);
            int budget = Budget(item.Rarity, item.Def?.Slot ?? ItemSlot.Ring);
            int avg = Mathf.Max(1, Mathf.RoundToInt((float)budget / lines));
            int bonus = line == 0 ? 1 : 0; // erste Zeile darf etwas mehr
            return (Mathf.Max(1, avg - 1), avg + 1 + bonus);
        }

        private static string MakeName(ItemDef def, ItemRarity rarity, AttributeBonus[] rolls)
        {
            string baseName = BaseName(def);
            return rarity switch
            {
                ItemRarity.Magic => $"{baseName} {Suffix(rolls[0].Attribute)}",
                ItemRarity.Rare  => $"{baseName} „{Epithets[Rng.RandiRange(0, Epithets.Length - 1)]}“",
                _                => baseName,
            };
        }
    }
}
