using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Combat;
using SurvivorGame.Equipment;

namespace SurvivorGame.Villages
{
    /// <summary>
    /// Regeln der Dorf-Dienste (ohne Oberfläche): Schmied, Materialhändler, Glücksspiel, Verzauberer.
    /// Alle Preise sind pro Spieler (eigenes Gold, eigene Materialien).
    /// </summary>
    public static class VillageServices
    {
        private static ExperienceSystem Economy => GameWorld.Instance?.Experience;
        private static readonly RandomNumberGenerator Rng = CreateRng();
        private static RandomNumberGenerator CreateRng() { var r = new RandomNumberGenerator(); r.Randomize(); return r; }

        // ─── Schmied ──────────────────────────────────────────────────────

        /// <summary>Kann der Spieler den Gegenstand aufwerten? reason = Grund, falls nicht.</summary>
        public static bool CanUpgrade(Player p, ItemInstance item, out string reason)
        {
            reason = "";
            if (item.IsMaxUpgrade) { reason = "höchste Stufe"; return false; }
            var (gold, mats) = item.Def.UpgradeCost(item.Upgrade);
            var economy = Economy;
            if (economy == null) return false;
            if (economy.GetGold(p.PlayerIndex) < gold) { reason = "zu wenig Gold"; return false; }
            if (economy.GetMaterial(p.PlayerIndex, item.Def.Material) < mats) { reason = $"zu wenig {MaterialCatalog.Name(item.Def.Material)}"; return false; }
            return true;
        }

        public static bool Upgrade(Player p, ItemInstance item)
        {
            if (!CanUpgrade(p, item, out _)) return false;
            var (gold, mats) = item.Def.UpgradeCost(item.Upgrade);
            Economy.SpendGold(p.PlayerIndex, gold);
            Economy.SpendMaterial(p.PlayerIndex, item.Def.Material, mats);
            item.Upgrade++;
            p.SetManager?.NotifyItemChanged();
            return true;
        }

        // ─── Schmied: Veredeln ────────────────────────────────────────────
        // 5 Grundmaterialien + Gold → 1 veredeltes Material derselben Sorte.

        public static bool CanRefine(Player p, MaterialType baseMat, out string reason)
        {
            reason = "";
            var economy = Economy;
            if (economy == null || MaterialCatalog.IsRefined(baseMat)) return false;
            if (economy.GetMaterial(p.PlayerIndex, baseMat) < MaterialCatalog.RefineInput) { reason = $"zu wenig {MaterialCatalog.Name(baseMat)}"; return false; }
            if (economy.GetGold(p.PlayerIndex) < MaterialCatalog.RefineGold) { reason = "zu wenig Gold"; return false; }
            return true;
        }

        public static bool Refine(Player p, MaterialType baseMat)
        {
            if (!CanRefine(p, baseMat, out _)) return false;
            Economy.SpendGold(p.PlayerIndex, MaterialCatalog.RefineGold);
            Economy.SpendMaterial(p.PlayerIndex, baseMat, MaterialCatalog.RefineInput);
            AddMaterial(p, MaterialCatalog.RefinedOf(baseMat), 1);
            return true;
        }

        // ─── Schmied: Set-Teile schmieden ─────────────────────────────────
        // Set-Teile gibt es nicht mehr beim Händler. Man schmiedet sie aus veredeltem Material
        // des Sets (oder findet sie sehr selten bei Bossen und Champions).

        public static bool CanCraftSetPiece(Player p, string setId, EquipmentSlot slot, out string reason)
        {
            reason = "";
            var economy = Economy;
            if (economy == null || p.SetManager == null || ItemCatalog.SetPiece(setId, slot) == null) return false;
            if (p.SetManager.Owns(setId, slot)) { reason = "schon im Besitz"; return false; }
            var (gold, refined) = ItemCatalog.SetCraftCost(slot);
            var mat = ItemCatalog.SetMaterial(setId);
            if (economy.GetMaterial(p.PlayerIndex, mat) < refined) { reason = $"zu wenig {MaterialCatalog.Name(mat)}"; return false; }
            if (economy.GetGold(p.PlayerIndex) < gold) { reason = "zu wenig Gold"; return false; }
            return true;
        }

        public static ItemInstance CraftSetPiece(Player p, string setId, EquipmentSlot slot)
        {
            if (!CanCraftSetPiece(p, setId, slot, out _)) return null;
            var (gold, refined) = ItemCatalog.SetCraftCost(slot);
            Economy.SpendGold(p.PlayerIndex, gold);
            Economy.SpendMaterial(p.PlayerIndex, ItemCatalog.SetMaterial(setId), refined);
            var item = new ItemInstance($"{setId}_{slot}");
            p.SetManager.AddItem(item); // freier Platz: anlegen, sonst in den Rucksack
            return item;
        }

        /// <summary>Zufälliges Set-Teil (seltener Drop von Bossen und Champions).</summary>
        public static ItemInstance RollSetPiece()
        {
            var sets = new List<string>(EquipmentSetDatabase.All.Keys);
            if (sets.Count == 0) return null;
            string setId = sets[Rng.RandiRange(0, sets.Count - 1)];
            var slot = (EquipmentSlot)Rng.RandiRange(0, EquipmentSetData.SlotCount - 1);
            return ItemCatalog.SetPiece(setId, slot) != null ? new ItemInstance($"{setId}_{slot}") : null;
        }

        // ─── Schmied: Verwerten ───────────────────────────────────────────
        // Nicht mehr gebrauchte Gegenstände aus dem Rucksack zerlegen. Je nach Seltenheit gibt es
        // Grundmaterial des Teils (Set-Teile: 1 veredeltes Material ihres Sets), dazu die Hälfte
        // der beim Aufwerten verbrauchten Materialien zurück. Getragenes wird nicht verwertet.

        public static List<(MaterialType Mat, int Amount)> SalvageYield(ItemInstance item)
        {
            var list = new List<(MaterialType, int)>();
            if (item?.Def == null) return list;
            var def = item.Def;
            if (def.Rarity == ItemRarity.Set && !string.IsNullOrEmpty(def.SetId))
                list.Add((ItemCatalog.SetMaterial(def.SetId), 1));
            else
            {
                int n = def.Rarity switch { ItemRarity.Magic => 2, ItemRarity.Rare => 3, ItemRarity.Legendary => 5, _ => 1 };
                list.Add((MaterialCatalog.BaseOf(def.Material), n));
            }
            // Aufwertung von 0 auf u kostet u·(u+1) Material – die Hälfte kommt zurück
            int refund = item.Upgrade * (item.Upgrade + 1) / 2;
            if (refund > 0)
            {
                var m = MaterialCatalog.BaseOf(def.Material);
                int i = list.FindIndex(e => e.Item1 == m);
                if (i >= 0) list[i] = (m, list[i].Item2 + refund); else list.Add((m, refund));
            }
            return list;
        }

        public static bool CanSalvage(Player p, ItemInstance item, out string reason)
        {
            reason = "";
            if (item == null || p.SetManager == null || Economy == null) return false;
            if (p.SetManager.IsWorn(item)) { reason = "wird getragen"; return false; }
            return true;
        }

        public static bool Salvage(Player p, ItemInstance item)
        {
            if (!CanSalvage(p, item, out _)) return false;
            var yield = SalvageYield(item);
            if (!p.SetManager.RemoveFromBag(item)) return false;
            foreach (var (m, n) in yield) AddMaterial(p, m, n);
            return true;
        }

        // ─── Materialhändler ──────────────────────────────────────────────

        /// <summary>Kaufpreis; das Material der Dorfkultur ist günstiger.</summary>
        public static int BuyPrice(MaterialType m, Village v) => m == CultureMaterial(v) ? 25 : 35;
        public const int SellPrice = 6;

        public static MaterialType CultureMaterial(Village v) => v?.Culture switch
        {
            "Berg/Erde" => MaterialType.Erz,
            "Wasser"    => MaterialType.Frostkristall,
            "Wind"      => MaterialType.Wuestenglas,
            "Tod"       => MaterialType.Seelenasche,
            "Feuer"     => MaterialType.Glutstein,
            _           => MaterialType.Sumpfharz,
        };

        public static bool BuyMaterial(Player p, MaterialType m, Village v)
        {
            var economy = Economy;
            if (MaterialCatalog.IsRefined(m)) return false; // veredeltes Material nur beim Schmied
            if (economy == null || !economy.SpendGold(p.PlayerIndex, BuyPrice(m, v))) return false;
            AddMaterial(p, m, 1);
            return true;
        }

        public static bool SellMaterial(Player p, MaterialType m)
        {
            var economy = Economy;
            if (MaterialCatalog.IsRefined(m)) return false;
            if (economy == null || !economy.SpendMaterial(p.PlayerIndex, m, 1)) return false;
            economy.AddGold(p.PlayerIndex, SellPrice);
            return true;
        }

        /// <summary>Material nur für diesen Spieler (Kauf), nicht für alle.</summary>
        private static void AddMaterial(Player p, MaterialType m, int n)
        {
            Economy?.AddMaterial(p.PlayerIndex, m, n);
        }

        // ─── Schrein ──────────────────────────────────────────────────────

        /// <summary>Wie viel Essenz ein Ritual jetzt ergäbe (alles passende veredelte Material des Spielers).</summary>
        public static int RitualYield(Player p)
        {
            var economy = Economy;
            if (economy == null || p == null) return 0;
            var mat = Progression.Essence.Material(p.CharacterId);
            return economy.GetMaterial(p.PlayerIndex, mat) / Progression.Essence.RitualInput;
        }

        /// <summary>
        /// Ritual am Schrein: tauscht das veredelte Material vom Element des Charakters gegen
        /// dauerhafte Essenz (sofort gespeichert). Gibt die erhaltene Essenz zurück (0 = nicht genug).
        /// </summary>
        public static int PerformRitual(Player p)
        {
            int n = RitualYield(p);
            var save = p?.GetNodeOrNull<Core.SaveSystem>("/root/SaveSystem");
            if (n <= 0 || save == null) return 0;
            if (!Economy.SpendMaterial(p.PlayerIndex, Progression.Essence.Material(p.CharacterId), n * Progression.Essence.RitualInput)) return 0;
            save.AddEssence(p.CharacterId, n);
            return n;
        }

        // ─── Glücksspiel ──────────────────────────────────────────────────

        public enum GambleKind { Schmuck, Guertel, Ruestung }

        public static string GambleName(GambleKind k) => k switch
        {
            GambleKind.Schmuck  => "Unbekanntes Schmuckstück (Amulett oder Ring)",
            GambleKind.Guertel  => "Unbekannter Gürtel",
            _                   => "Unbekanntes Rüstungsteil (Kopf, Brust, Hände oder Füße)",
        };

        public static int GamblePrice(GambleKind k) => k switch
        {
            GambleKind.Schmuck => 180,
            GambleKind.Guertel => 140,
            _                  => 170,
        };

        /// <summary>
        /// Zufälliger Gegenstand einer Art (nie ein Set-Teil – die gibt es nur beim Schmied oder
        /// als seltenen Drop, siehe RollSetPiece). Seltenheit gewichtet: Gewöhnlich 50, Magisch 35, Selten 15.
        /// </summary>
        public static ItemInstance RollItem(GambleKind k, ItemRarity minRarity = ItemRarity.Normal)
        {
            var pool = new List<(ItemDef Def, int Weight)>();
            foreach (var def in ItemCatalog.All.Values)
            {
                if (def.Rarity == ItemRarity.Set) continue;
                bool fits = k switch
                {
                    GambleKind.Schmuck => def.Slot is ItemSlot.Amulet or ItemSlot.Ring,
                    GambleKind.Guertel => def.Slot == ItemSlot.Belt,
                    _                  => def.Slot is ItemSlot.Head or ItemSlot.Chest or ItemSlot.Hands or ItemSlot.Feet,
                };
                if (!fits) continue;
                if (def.Rarity < minRarity) continue;
                int w = def.Rarity switch { ItemRarity.Normal => 50, ItemRarity.Magic => 35, ItemRarity.Rare => 15, _ => 10 };
                pool.Add((def, w));
            }
            if (pool.Count == 0) return null;
            int total = 0; foreach (var e in pool) total += e.Weight;
            int roll = Rng.RandiRange(0, total - 1);
            foreach (var e in pool)
            {
                roll -= e.Weight;
                if (roll < 0)
                    return new ItemInstance(e.Def.Id, Rng.Randf() < 0.1f ? 1 : 0); // selten schon aufgewertet
            }
            return new ItemInstance(pool[0].Def.Id);
        }

        public static ItemInstance Gamble(Player p, GambleKind k)
        {
            var economy = Economy;
            if (economy == null || p.SetManager == null || !economy.SpendGold(p.PlayerIndex, GamblePrice(k))) return null;
            var item = RollItem(k);
            p.SetManager.AddItem(item);
            return item;
        }

        // ─── Verzauberer ──────────────────────────────────────────────────
        // Grundwerte bleiben fest; eine Verzauberung fügt genau einen Zusatzwert hinzu (neu
        // verzaubern ersetzt ihn). Spätere Baustelle: echte Zufallswerte im Diablo-Stil.

        public static int EnchantPrice(ItemInstance item) =>
            (item.Def.Rarity switch { ItemRarity.Rare => 200, ItemRarity.Set => 170, ItemRarity.Magic => 150, _ => 120 })
            + (item.EnchantAttr != null ? 50 : 0);

        public static bool Enchant(Player p, ItemInstance item)
        {
            var economy = Economy;
            if (economy == null || !economy.SpendGold(p.PlayerIndex, EnchantPrice(item))) return false;
            // Keine Eigenschaft, die der Gegenstand schon als Grundwert hat
            var attrs = new List<StatAttribute>();
            foreach (StatAttribute a in System.Enum.GetValues(typeof(StatAttribute)))
            {
                bool onItem = false;
                foreach (var b in item.BaseRolls) if (b.Attribute == a) onItem = true;
                if (!onItem) attrs.Add(a);
            }
            if (attrs.Count == 0) attrs.AddRange((StatAttribute[])System.Enum.GetValues(typeof(StatAttribute)));
            StatAttribute pick;
            do pick = attrs[Rng.RandiRange(0, attrs.Count - 1)];
            while (item.EnchantAttr == pick && attrs.Count > 1 && Rng.Randf() < 0.7f); // meist etwas Neues
            int max = item.Def.Rarity switch { ItemRarity.Rare => 4, ItemRarity.Magic or ItemRarity.Set => 3, _ => 2 };
            item.EnchantAttr   = pick;
            item.EnchantAmount = pick == StatAttribute.Endurance ? Mathf.Max(1, max / 2) : Rng.RandiRange(Mathf.Max(1, max - 2), max);
            p.SetManager?.NotifyItemChanged();
            return true;
        }

        // Einzelne Grundwerte neu würfeln: Eigenschaft und Wert werden neu bestimmt. Der Wert
        // schwankt um den Katalogwert (±1 Wertpunkt); Ausdauer zählt doppelt (wie beim Level-up).
        // Eigenschaften, die der Gegenstand schon in anderen Zeilen hat, kommen nicht doppelt.

        public static int RerollPrice(ItemInstance item) =>
            item.Def.Rarity switch { ItemRarity.Rare => 160, ItemRarity.Set => 140, ItemRarity.Magic => 120, _ => 90 };

        private static int ValuePoints(AttributeBonus b) => b.Attribute == StatAttribute.Endurance ? b.Amount * 2 : b.Amount;

        /// <summary>Spanne des Grundwerts (Stufe 0) für eine Zeile – für normale Attribute bzw. Ausdauer.</summary>
        public static (int Lo, int Hi, int EndLo, int EndHi) RerollRange(ItemInstance item, int line)
        {
            int vp = ValuePoints(item.Def.Bonuses[line]);
            int lo = Mathf.Max(1, vp - 1), hi = vp + 1;
            return (lo, hi, Mathf.Max(1, Mathf.RoundToInt(lo / 2f)), Mathf.Max(1, Mathf.RoundToInt(hi / 2f)));
        }

        public static bool RerollLine(Player p, ItemInstance item, int line, out AttributeBonus before, out AttributeBonus after)
        {
            before = after = default;
            var economy = Economy;
            if (economy == null || item?.Def == null || line < 0 || line >= item.Def.Bonuses.Length) return false;
            if (!economy.SpendGold(p.PlayerIndex, RerollPrice(item))) return false;

            var rolls = (AttributeBonus[])item.BaseRolls.Clone();
            before = rolls[line];

            var taken = new List<StatAttribute>();
            for (int i = 0; i < rolls.Length; i++) if (i != line) taken.Add(rolls[i].Attribute);
            if (item.EnchantAttr is StatAttribute ea) taken.Add(ea);
            var choices = new List<StatAttribute>();
            foreach (StatAttribute a in System.Enum.GetValues(typeof(StatAttribute)))
                if (!taken.Contains(a)) choices.Add(a);
            if (choices.Count == 0) choices.Add(before.Attribute);

            var (lo, hi, _, _) = RerollRange(item, line);
            AttributeBonus pick;
            int guard = 0;
            do
            {
                var attr = choices[Rng.RandiRange(0, choices.Count - 1)];
                int vp = Rng.RandiRange(lo, hi);
                pick = new AttributeBonus(attr, attr == StatAttribute.Endurance ? Mathf.Max(1, Mathf.RoundToInt(vp / 2f)) : vp);
            }
            while (pick.Attribute == before.Attribute && pick.Amount == before.Amount && ++guard < 20); // immer eine Änderung

            rolls[line] = pick;
            item.Rolls  = rolls;
            after = pick;
            p.SetManager?.NotifyItemChanged();
            return true;
        }
    }
}
