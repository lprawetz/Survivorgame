using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Core
{
    public partial class SaveSystem : Node
    {
        private const string SAVE_PATH = "user://game_save.json";

        /// <summary>Charakter, der immer freigeschaltet ist und keine Extraleben nutzt.</summary>
        public const string MainCharacterId = "Esmeralda";

        public Dictionary<string, bool> UnlockedEquipmentSets { get; private set; } = new();
        public Dictionary<string, bool> UnlockedCharacters    { get; private set; } = new();

        /// <summary>Extraleben je Charakter-ID. Wird durch Ritual-Questreihe aufgefüllt.</summary>
        public Dictionary<string, int> ExtraLives { get; private set; } = new();

        /// <summary>Fortschritt der Ritual-Questreihe (0–3 Schritte).</summary>
        public int RitualQuestProgress { get; private set; } = 0;

        /// <summary>Fester Weltseed dieses Spielstands. 0 = noch nicht generiert.</summary>
        public int WorldSeed { get; private set; } = 0;

        public override void _Ready() => LoadGame();

        // Liefert den Weltseed; erzeugt ihn beim ersten Aufruf einmalig.
        public int GetOrCreateWorldSeed()
        {
            if (WorldSeed == 0)
            {
                WorldSeed = CreateRandomSeed();
                SaveGame();
            }
            return WorldSeed;
        }

        /// <summary>
        /// Setzt einen expliziten Weltseed. 0 bedeutet „zufällig": dann wird ein neuer
        /// zufälliger Seed erzeugt (vorher wurde 0 fälschlich immer zu Seed 1).
        /// </summary>
        public void SetWorldSeed(int seed)
        {
            WorldSeed = seed == 0 ? CreateRandomSeed() : seed;
            SaveGame();
        }

        public static int CreateRandomSeed()
        {
            var rng = new RandomNumberGenerator();
            rng.Randomize();
            int seed = (int)rng.Randi();
            return seed == 0 ? 1 : seed;
        }

        // ─── Freischaltungen ──────────────────────────────────────────────

        public bool IsCharacterUnlocked(string characterId) =>
            characterId == MainCharacterId ||
            (UnlockedCharacters.TryGetValue(characterId, out bool v) && v);

        /// <summary>True, wenn der Charakter schon einmal frei war und ins Grab zurückgekehrt ist.</summary>
        public bool WasReturnedToTomb(string characterId) =>
            UnlockedCharacters.TryGetValue(characterId, out bool v) && !v;

        public void UnlockCharacter(string characterId)
        {
            UnlockedCharacters[characterId] = true;
            SaveGame();
        }

        /// <summary>
        /// Laut Lore: Ein Nebencharakter ohne Extraleben kehrt in ein Grab der Helden zurück
        /// und muss dort erneut befreit werden. Die Hauptfigur ist davon ausgenommen.
        /// </summary>
        public void ReturnCharacterToTomb(string characterId)
        {
            if (characterId == MainCharacterId) return;
            UnlockedCharacters[characterId] = false;
            SaveGame();
        }

        public bool IsSetUnlocked(string setId) =>
            UnlockedEquipmentSets.TryGetValue(setId, out bool v) && v;

        public void UnlockSet(string setId)
        {
            if (IsSetUnlocked(setId)) return;
            UnlockedEquipmentSets[setId] = true;
            SaveGame();
        }

        // ─── ExtraLeben-Logik ─────────────────────────────────────────────

        public int GetExtraLives(string characterId) =>
            ExtraLives.TryGetValue(characterId, out int v) ? v : 0;

        public void AddExtraLife(string characterId, int amount = 1)
        {
            if (characterId == MainCharacterId) return; // Nur Nebencharaktere
            ExtraLives.TryGetValue(characterId, out int current);
            ExtraLives[characterId] = current + amount;
            SaveGame();
        }

        /// <summary>
        /// Verbraucht ein Extraleben. Gibt true zurück wenn eines verfügbar war.
        /// Die Hauptfigur hat keine Extraleben.
        /// </summary>
        public bool ConsumeExtraLife(string characterId)
        {
            if (characterId == MainCharacterId) return false;
            if (!ExtraLives.TryGetValue(characterId, out int lives) || lives <= 0)
                return false;
            ExtraLives[characterId] = lives - 1;
            SaveGame();
            return true;
        }

        public void AdvanceRitualQuest()
        {
            RitualQuestProgress = Mathf.Min(RitualQuestProgress + 1, 3);
            // Ab Schritt 1 gibt es Extraleben für alle freigeschalteten Nebencharaktere
            if (RitualQuestProgress >= 1)
                foreach (var kvp in new Dictionary<string, bool>(UnlockedCharacters))
                    if (kvp.Value && kvp.Key != MainCharacterId)
                    {
                        ExtraLives.TryGetValue(kvp.Key, out int current);
                        ExtraLives[kvp.Key] = current + 1;
                    }
            SaveGame();
        }

        // ─── Erinnerungen & Skilltree ─────────────────────────────────────

        /// <summary>Nicht ausgegebene Erinnerungen je Charakter.</summary>
        public Dictionary<string, int> Memories { get; private set; } = new();

        /// <summary>Gelernte Punkte im Skilltree-Netz je Charakter (Punkt-IDs aus <see cref="Progression.SkillGraph"/>).</summary>
        public Dictionary<string, HashSet<string>> TreeLearned { get; private set; } = new();

        /// <summary>Elementessenz je Charakter (vom Schrein, für Kernpunkte und Schlusssteine).</summary>
        public Dictionary<string, int> Essence { get; private set; } = new();

        /// <summary>
        /// Im Baum ausgegebene Essenz je Charakter. Beim Zurücksetzen wird genau das erstattet –
        /// Kernpunkte aus der Zeit vor den Essenzkosten geben so keine Gratis-Essenz.
        /// </summary>
        public Dictionary<string, int> EssenceSpent { get; private set; } = new();

        public int GetEssence(string characterId) =>
            characterId != null && Essence.TryGetValue(characterId, out int v) ? v : 0;

        public void AddEssence(string characterId, int amount)
        {
            if (amount <= 0 || string.IsNullOrEmpty(characterId)) return;
            Essence[characterId] = GetEssence(characterId) + amount;
            SaveGame();
        }

        public int GetMemories(string characterId) => Memories.TryGetValue(characterId, out int v) ? v : 0;

        public void AddMemories(string characterId, int amount)
        {
            if (amount <= 0 || string.IsNullOrEmpty(characterId)) return;
            Memories[characterId] = GetMemories(characterId) + amount;
            SaveGame();
        }

        /// <summary>Gelernte Punkte eines Charakters (leer, wenn noch nichts gelernt).</summary>
        public HashSet<string> GetLearned(string characterId) =>
            TreeLearned.TryGetValue(characterId, out var s) ? s : new HashSet<string>();

        /// <summary>Ränge je Katalog-Knoten (= gelernte Punkte seiner Kette) – für die Boni im Spiel.</summary>
        public IReadOnlyDictionary<string, int> GetTreeRanks(string characterId) =>
            Progression.SkillGraph.For(characterId)?.RanksFrom(GetLearned(characterId)) ?? new Dictionary<string, int>();

        /// <summary>Lernt einen Punkt im Netz, wenn Regeln und Erinnerungen es erlauben.</summary>
        public bool TryLearnNode(string characterId, string pointId, out string reason)
        {
            var graph = Progression.SkillGraph.For(characterId);
            var node  = graph?.Find(pointId);
            var learned = GetLearned(characterId);
            reason = graph == null ? "Kein Skilltree" : graph.CanLearn(node, learned, GetMemories(characterId), GetEssence(characterId));
            if (reason != null) return false;
            int cost = graph.CostOf(node, learned);
            int essence = Progression.SkillGraph.EssenceCostOf(node);
            if (!TreeLearned.TryGetValue(characterId, out var set)) TreeLearned[characterId] = set = new();
            set.Add(pointId);
            Memories[characterId] = GetMemories(characterId) - cost;
            if (essence > 0)
            {
                Essence[characterId]      = GetEssence(characterId) - essence;
                EssenceSpent[characterId] = (EssenceSpent.TryGetValue(characterId, out int s) ? s : 0) + essence;
            }
            SaveGame();
            return true;
        }

        /// <summary>Kostenloses Umverteilen: alle Punkte zurück, Erinnerungen und bezahlte Essenz erstattet.</summary>
        public int ResetTree(string characterId) => ResetTree(characterId, out _);

        public int ResetTree(string characterId, out int essenceRefund)
        {
            essenceRefund = 0;
            var graph = Progression.SkillGraph.For(characterId);
            if (graph == null || !TreeLearned.TryGetValue(characterId, out var set)) return 0;
            int refund = graph.Spent(set);
            TreeLearned.Remove(characterId);
            Memories[characterId] = GetMemories(characterId) + refund;
            if (EssenceSpent.Remove(characterId, out essenceRefund) && essenceRefund > 0)
                Essence[characterId] = GetEssence(characterId) + essenceRefund;
            SaveGame();
            return refund;
        }

        // ─── Legendäre Waffen ─────────────────────────────────────────────

        /// <summary>Geschmiedete legendäre Waffen (Waffen-IDs, dauerhaft für ihren Charakter).</summary>
        public HashSet<string> LegendaryWeapons { get; private set; } = new();

        /// <summary>Zuletzt ausgerüstete Waffe je Charakter ("" = keine).</summary>
        public Dictionary<string, string> EquippedWeapons { get; private set; } = new();

        /// <summary>Dorftruhen: ein gemeinsamer Speicher für Bruchstücke je Welt (Seed).</summary>
        public Dictionary<int, List<string>> ChestFragments { get; private set; } = new();

        public bool HasWeapon(string weaponId) => weaponId != null && LegendaryWeapons.Contains(weaponId);

        public void UnlockWeapon(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId) || !LegendaryWeapons.Add(weaponId)) return;
            SaveGame();
        }

        public string GetEquippedWeapon(string characterId) =>
            EquippedWeapons.TryGetValue(characterId, out var w) && HasWeapon(w) ? w : null;

        public void SetEquippedWeapon(string characterId, string weaponId)
        {
            EquippedWeapons[characterId] = weaponId ?? "";
            SaveGame();
        }

        /// <summary>Inhalt der Dorftruhen der aktuellen Welt (Kopie).</summary>
        public List<string> GetChest() =>
            ChestFragments.TryGetValue(WorldSeed, out var list) ? new List<string>(list) : new List<string>();

        public bool ChestContains(string fragmentId) =>
            ChestFragments.TryGetValue(WorldSeed, out var list) && list.Contains(fragmentId);

        /// <summary>Legt ein Bruchstück in die Truhen dieser Welt (zählt sofort, wird gleich gespeichert).</summary>
        public void ChestAdd(string fragmentId)
        {
            if (!ChestFragments.TryGetValue(WorldSeed, out var list)) ChestFragments[WorldSeed] = list = new();
            if (list.Contains(fragmentId)) return;
            list.Add(fragmentId);
            SaveGame();
        }

        public bool ChestRemove(string fragmentId)
        {
            if (!ChestFragments.TryGetValue(WorldSeed, out var list) || !list.Remove(fragmentId)) return false;
            SaveGame();
            return true;
        }

        /// <summary>Zahl der Bruchstücke in den Dorftruhen einer Welt.</summary>
        public int ChestCount(int seed) => ChestFragments.TryGetValue(seed, out var list) ? list.Count : 0;

        /// <summary>Welt gelöscht: ihre Dorftruhen gibt es nicht mehr.</summary>
        public void ForgetChest(int seed) { if (ChestFragments.Remove(seed)) SaveGame(); }

        // ─── Speichern / Laden ────────────────────────────────────────────

        public void SaveGame()
        {
            var weaponsRaw = new Godot.Collections.Array();
            foreach (var w in LegendaryWeapons) weaponsRaw.Add(w);
            var equippedRaw = new Godot.Collections.Dictionary();
            foreach (var kv in EquippedWeapons) equippedRaw[kv.Key] = kv.Value;
            var chestRaw = new Godot.Collections.Dictionary();
            foreach (var (seed, list) in ChestFragments)
            {
                var arr = new Godot.Collections.Array();
                foreach (var id in list) arr.Add(id);
                chestRaw[((uint)seed).ToString()] = arr;
            }

            var memoriesRaw = new Godot.Collections.Dictionary();
            foreach (var kv in Memories) memoriesRaw[kv.Key] = kv.Value;
            var essenceRaw = new Godot.Collections.Dictionary();
            foreach (var kv in Essence) essenceRaw[kv.Key] = kv.Value;
            var essenceSpentRaw = new Godot.Collections.Dictionary();
            foreach (var kv in EssenceSpent) essenceSpentRaw[kv.Key] = kv.Value;
            var treesRaw = new Godot.Collections.Dictionary();
            foreach (var (character, set) in TreeLearned)
            {
                var arr = new Godot.Collections.Array();
                foreach (var id in set) arr.Add(id);
                treesRaw[character] = arr;
            }

            var extraLivesRaw = new Godot.Collections.Dictionary();
            foreach (var kv in ExtraLives)
                extraLivesRaw[kv.Key] = kv.Value;

            var saveData = new Godot.Collections.Dictionary
            {
                ["unlockedSets"]       = SerializeBoolDict(UnlockedEquipmentSets),
                ["unlockedCharacters"] = SerializeBoolDict(UnlockedCharacters),
                ["extraLives"]         = extraLivesRaw,
                ["ritualProgress"]     = RitualQuestProgress,
                ["worldSeed"]          = WorldSeed,
                ["memories"]           = memoriesRaw,
                ["essence"]            = essenceRaw,
                ["essenceSpent"]       = essenceSpentRaw,
                ["skillTrees"]         = treesRaw,
                ["treeVersion"]        = TreeVersion,
                ["legendaryWeapons"]   = weaponsRaw,
                ["equippedWeapons"]    = equippedRaw,
                ["chests"]             = chestRaw,
            };

            using var file = FileAccess.Open(SAVE_PATH, FileAccess.ModeFlags.Write);
            if (file == null)
            {
                GD.PushError($"[SaveSystem] Speichern fehlgeschlagen: {FileAccess.GetOpenError()}");
                return;
            }
            file.StoreLine(Json.Stringify(saveData));
        }

        public void LoadGame()
        {
            ResetToDefaults();

            if (!FileAccess.FileExists(SAVE_PATH))
            {
                SaveGame();
                return;
            }

            Godot.Collections.Dictionary root = null;
            using (var file = FileAccess.Open(SAVE_PATH, FileAccess.ModeFlags.Read))
            {
                if (file != null)
                {
                    var json = new Json();
                    if (json.Parse(MigrateLegacyIds(file.GetAsText())) == Error.Ok &&
                        json.Data.VariantType == Variant.Type.Dictionary)
                        root = json.Data.AsGodotDictionary();
                }
            }

            if (root == null)
            {
                // Beschädigter Spielstand: Sicherung anlegen und mit Standardwerten weitermachen
                GD.PushWarning("[SaveSystem] Spielstand beschädigt – Sicherung als game_save.broken.json, starte neu.");
                DirAccess.CopyAbsolute(ProjectSettings.GlobalizePath(SAVE_PATH),
                    ProjectSettings.GlobalizePath("user://game_save.broken.json"));
                SaveGame();
                return;
            }

            UnlockedEquipmentSets = DeserializeBoolDict(GetDict(root, "unlockedSets"));
            UnlockedCharacters    = DeserializeBoolDict(GetDict(root, "unlockedCharacters"));
            UnlockedCharacters[MainCharacterId] = true;

            foreach (var kv in GetDict(root, "extraLives"))
                if (kv.Value.VariantType is Variant.Type.Int or Variant.Type.Float)
                    ExtraLives[kv.Key.AsString()] = kv.Value.AsInt32();

            RitualQuestProgress = GetInt(root, "ritualProgress");
            WorldSeed           = GetInt(root, "worldSeed");

            foreach (var kv in GetDict(root, "memories"))
                if (kv.Value.VariantType is Variant.Type.Int or Variant.Type.Float)
                    Memories[kv.Key.AsString()] = kv.Value.AsInt32();
            foreach (var kv in GetDict(root, "essence"))
                if (kv.Value.VariantType is Variant.Type.Int or Variant.Type.Float)
                    Essence[kv.Key.AsString()] = kv.Value.AsInt32();
            foreach (var kv in GetDict(root, "essenceSpent"))
                if (kv.Value.VariantType is Variant.Type.Int or Variant.Type.Float)
                    EssenceSpent[kv.Key.AsString()] = kv.Value.AsInt32();
            if (root.ContainsKey("legendaryWeapons") && root["legendaryWeapons"].VariantType == Variant.Type.Array)
                foreach (var w in root["legendaryWeapons"].AsGodotArray()) LegendaryWeapons.Add(w.AsString());
            foreach (var kv in GetDict(root, "equippedWeapons"))
                EquippedWeapons[kv.Key.AsString()] = kv.Value.AsString();
            foreach (var kv in GetDict(root, "chests"))
            {
                if (kv.Value.VariantType != Variant.Type.Array || !uint.TryParse(kv.Key.AsString(), out uint seed)) continue;
                var list = new List<string>();
                foreach (var id in kv.Value.AsGodotArray()) list.Add(id.AsString());
                ChestFragments[(int)seed] = list;
            }

            int treeVersion = GetInt(root, "treeVersion");
            if (treeVersion >= TreeVersion)
            {
                foreach (var kv in GetDict(root, "skillTrees"))
                {
                    if (kv.Value.VariantType != Variant.Type.Array) continue;
                    var set = new HashSet<string>();
                    foreach (var id in kv.Value.AsGodotArray()) set.Add(id.AsString());
                    TreeLearned[kv.Key.AsString()] = set;
                }
            }
            else
            {
                // Alte Bäume mit Rängen (v1/v2) → Netz (v3): alles zum damaligen Preis erstatten,
                // die Erinnerungen können im neuen Netz frei verteilt werden.
                bool any = false;
                foreach (var kv in GetDict(root, "skillTrees"))
                {
                    if (kv.Value.VariantType != Variant.Type.Dictionary) continue;
                    string character = kv.Key.AsString();
                    var tree = Progression.SkillTreeCatalog.For(character);
                    int refund = 0;
                    foreach (var r in kv.Value.AsGodotDictionary())
                    {
                        if (r.Value.VariantType is not (Variant.Type.Int or Variant.Type.Float)) continue;
                        if (tree?.Find(r.Key.AsString()) is not { } node) continue;
                        int rank = Mathf.Min(r.Value.AsInt32(), node.MaxRank);
                        refund += treeVersion < 2
                            ? rank * (node.Tier switch { 2 => 2, 3 => 3, 4 => 5, _ => 1 })   // v1: feste Kosten
                            : node.CostUpTo(rank);                                           // v2: steigende Kosten
                    }
                    if (refund > 0) { Memories[character] = GetMemories(character) + refund; any = true; }
                }
                if (any) SaveGame();
            }
        }

        /// <summary>Version des Skilltrees im Spielstand (3 = Netz aus einzelnen Punkten).</summary>
        private const int TreeVersion = 3;

        private void ResetToDefaults()
        {
            UnlockedEquipmentSets = new();
            UnlockedCharacters    = new() { { MainCharacterId, true } };
            ExtraLives            = new();
            RitualQuestProgress   = 0;
            WorldSeed             = 0;
            Memories              = new();
            Essence               = new();
            EssenceSpent          = new();
            TreeLearned           = new();
            LegendaryWeapons      = new();
            EquippedWeapons       = new();
            ChestFragments        = new();
        }

        // ─── Hilfsmethoden ────────────────────────────────────────────────

        /// <summary>
        /// Alte Charakter-IDs in Spielständen auf die aktuelle Schreibweise bringen
        /// (2026-12: Der Totensprecher heißt jetzt „Morvaine“, früher ohne i).
        /// </summary>
        public static string MigrateLegacyIds(string json) =>
            json.Replace("\"" + "Morv" + "ane\"", "\"Morvaine\"");

        private static Godot.Collections.Dictionary GetDict(Godot.Collections.Dictionary root, string key) =>
            root.ContainsKey(key) && root[key].VariantType == Variant.Type.Dictionary
                ? root[key].AsGodotDictionary()
                : new Godot.Collections.Dictionary();

        private static int GetInt(Godot.Collections.Dictionary root, string key) =>
            root.ContainsKey(key) && root[key].VariantType is Variant.Type.Int or Variant.Type.Float
                ? root[key].AsInt32()
                : 0;

        private static Godot.Collections.Dictionary SerializeBoolDict(Dictionary<string, bool> src)
        {
            var dict = new Godot.Collections.Dictionary();
            foreach (var kv in src) dict[kv.Key] = kv.Value;
            return dict;
        }

        private static Dictionary<string, bool> DeserializeBoolDict(Godot.Collections.Dictionary src)
        {
            var dict = new Dictionary<string, bool>();
            foreach (var kv in src)
                if (kv.Value.VariantType == Variant.Type.Bool)
                    dict[kv.Key.AsString()] = kv.Value.AsBool();
            return dict;
        }
    }
}
