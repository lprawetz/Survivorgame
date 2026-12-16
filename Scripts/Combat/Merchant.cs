using Godot;
using System.Collections.Generic;
using SurvivorGame.Equipment;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Händler-NPC. Bietet immer einen Heiltrank, 1–2 Rüstungsteile ohne Set und ein Schmuckstück oder
    /// einen Gürtel an, manchmal noch ein weiteres Teil. Set-Teile verkauft er nicht: die schmiedet man
    /// beim Dorfschmied (oder findet sie sehr selten bei Bossen und Champions).
    /// Steht ein Spieler im Radius, öffnet seine Aktiv-Taste den Laden (MerchantUI).
    ///
    /// SZENEN-AUFBAU (Merchant.tscn):
    ///   Area2D  [Script]   Layer "interactable" (5), Maske "player_body" (1)
    ///     CollisionShape2D (Interaktionsradius)
    /// Dargestellt wird ein Lager passend zur Umgebung (MerchantCamp); fehlt dessen Grafik, ein gezeichnetes Zelt.
    /// </summary>
    public partial class Merchant : Area2D
    {
        [Export] public float Lifetime { get; set; } = 0f; // 0 = bleibt bis zum Entfernen

        [Signal] public delegate void ShopRequestedEventHandler(Merchant merchant, int playerIndex);

        public string      CultureName { get; private set; }
        public List<Offer> Inventory   { get; } = new();

        public const int PotionPrice = 60;

        private readonly RandomNumberGenerator _rng = new();
        private readonly List<Player> _playersInRange = new();
        private Label _prompt;
        private float _age;
        private bool  _leaving;
        private VisibleOnScreenNotifier2D _onScreen;
        private MerchantCamp _camp;

        private static readonly string[] Cultures =
            { "Berg/Erde", "Wasser", "Wind", "Tod", "Feuer", "Überregional" };

        public enum OfferKind { HealthPotion, Item }

        public struct Offer
        {
            public OfferKind     Kind;
            public int           Price;
            public ItemInstance  Item;     // nur OfferKind.Item (erzeugtes Exemplar)
            public string        ItemId => Item?.DefId;

            public string Describe()
            {
                if (Kind == OfferKind.HealthPotion) return "Heiltrank (heilt 50 %)";
                return Item?.Def != null
                    ? $"{Item.Name} – {ItemCatalog.RarityName(Item.Rarity)} ({Item.DescribeBonuses()})" : "";
            }
        }

        /// <summary>Gespeicherter Stand (Kultur und Angebote) – gesetzt vor dem Einfügen, statt neu zu würfeln.</summary>
        public Godot.Collections.Dictionary Preset { get; set; }

        public override void _Ready()
        {
            AddToGroup("merchant");
            _rng.Randomize();
            if (Preset == null || !RestoreInventory(Preset)) GenerateInventory();

            BodyEntered += OnBodyEntered;
            BodyExited  += OnBodyExited;

            // Lager passend zur Umgebung (sonst das gezeichnete Zelt aus _Draw)
            if (MerchantCamp.Available)
            {
                var map = GameWorld.Instance?.Map;
                var biome = map != null ? map.GetBiomeAt(GlobalPosition) : BiomeType.Meadow;
                YSortEnabled = true;   // Teile des Lagers sortieren sich mit Figuren und Welt
                _camp = new MerchantCamp
                {
                    Name  = "Camp",
                    Style = MerchantCamp.StyleFor(biome),
                    Seed  = (uint)(Mathf.FloorToInt(GlobalPosition.X) * 73856093 ^ Mathf.FloorToInt(GlobalPosition.Y) * 19349663),
                };
                AddChild(_camp);
            }

            // Umfasst Lager bzw. Zelt und Beschriftungen (Name unten, Hinweis oben)
            _onScreen = new VisibleOnScreenNotifier2D { Rect = _camp != null ? MerchantCamp.Bounds : new Rect2(-80, -70, 160, 120) };
            AddChild(_onScreen);

            _prompt = new Label
            {
                Text                = "[Aktiv-Taste] Handeln",
                HorizontalAlignment = HorizontalAlignment.Center,
                Position            = new Vector2(-80, _camp != null ? -118 : -70),
                Size                = new Vector2(160, 20),
                Visible             = false,
                ZIndex              = 10,
            };
            _prompt.AddThemeFontSizeOverride("font_size", 12);
            _prompt.AddThemeConstantOverride("outline_size", 4);
            _prompt.AddThemeColorOverride("font_outline_color", SurvivorGame.UI.MenuStyle.Outline);
            _prompt.AddThemeColorOverride("font_color", SurvivorGame.UI.MenuStyle.Accent);
            AddChild(_prompt);

            var nameLabel = new Label
            {
                Text                = $"Händler ({CultureName})",
                HorizontalAlignment = HorizontalAlignment.Center,
                Position            = new Vector2(-80, _camp != null ? 40 : 30),
                Size                = new Vector2(160, 20),
                ZIndex              = 10,
            };
            nameLabel.AddThemeFontSizeOverride("font_size", 11);
            nameLabel.AddThemeConstantOverride("outline_size", 4);
            nameLabel.AddThemeColorOverride("font_outline_color", SurvivorGame.UI.MenuStyle.Outline);
            AddChild(nameLabel);
        }

        public override void _Process(double delta)
        {
            if (Lifetime > 0f && !_leaving)
            {
                _age += (float)delta;
                if (_age >= Lifetime) RequestDespawn();
            }
            // Erst verschwinden, wenn niemand mehr handelt und der Händler nicht im Bild ist
            if (_leaving && _playersInRange.Count == 0 && !_onScreen.IsOnScreen()) { Despawn(); return; }

            var input = PlayerInputManager.Instance;
            if (input == null) return;
            foreach (var p in _playersInRange)
            {
                if (IsInstanceValid(p) && !p.IsDead && (p.NearbyItem == null || !IsInstanceValid(p.NearbyItem)) && input.IsActiveAbilityJustPressed(p.PlayerIndex))
                {
                    EmitSignal(SignalName.ShopRequested, this, p.PlayerIndex);
                    break;
                }
            }
        }

        /// <summary>
        /// Händler zieht weiter: Er verschwindet, sobald kein Spieler mehr in Reichweite und er
        /// außerhalb des Bildes ist – so „ploppt" er nicht sichtbar weg.
        /// </summary>
        public void RequestDespawn() => _leaving = true;

        public void Despawn()
        {
            foreach (var p in _playersInRange)
                if (IsInstanceValid(p) && p.NearbyMerchant == this) p.NearbyMerchant = null;
            _playersInRange.Clear();
            QueueFree();
        }

        private void OnBodyEntered(Node2D body)
        {
            if (body is not Player p) return;
            if (!_playersInRange.Contains(p)) _playersInRange.Add(p);
            p.NearbyMerchant = this;
            _prompt.Visible  = true;
            _camp?.Greet();
        }

        private void OnBodyExited(Node2D body)
        {
            if (body is not Player p) return;
            _playersInRange.Remove(p);
            if (p.NearbyMerchant == this) p.NearbyMerchant = null;
            _prompt.Visible = _playersInRange.Count > 0;
        }

        public override void _Draw()
        {
            if (_camp != null) return;
            // Einfaches Händlerzelt, falls die Lager-Grafik fehlt
            DrawColoredPolygon(new[] { new Vector2(-28, 18), new Vector2(0, -30), new Vector2(28, 18) },
                new Color(0.75f, 0.35f, 0.2f));
            DrawColoredPolygon(new[] { new Vector2(-8, 18), new Vector2(0, -2), new Vector2(8, 18) },
                new Color(0.2f, 0.1f, 0.05f));
            DrawCircle(new Vector2(0, -34), 6f, new Color(1f, 0.85f, 0.2f)); // Goldmünze
        }

        private void GenerateInventory()
        {
            CultureName = Cultures[_rng.RandiRange(0, Cultures.Length - 1)];

            // Heiltrank gibt es immer, damit kein Händler leer ist
            Inventory.Add(new Offer { Kind = OfferKind.HealthPotion, Price = PotionPrice });

            // 1–2 Rüstungsteile (Kopf, Brust, Hände, Füße) und ein Schmuckstück oder Gürtel
            int armor = _rng.RandiRange(1, 2);
            for (int i = 0; i < armor; i++) AddItemOffer(Villages.VillageServices.GambleKind.Ruestung);
            AddItemOffer(_rng.Randf() < 0.65f ? Villages.VillageServices.GambleKind.Schmuck : Villages.VillageServices.GambleKind.Guertel);
            // Manchmal noch ein weiteres Teil beliebiger Art
            if (_rng.Randf() < 0.35f)
            {
                var kinds = (Villages.VillageServices.GambleKind[])System.Enum.GetValues(typeof(Villages.VillageServices.GambleKind));
                AddItemOffer(kinds[_rng.RandiRange(0, kinds.Length - 1)]);
            }
        }

        /// <summary>Position, Kultur und verbliebene Angebote für den Spielstand.</summary>
        public Godot.Collections.Dictionary CaptureState()
        {
            var offers = new Godot.Collections.Array();
            foreach (var o in Inventory)
            {
                var od = new Godot.Collections.Dictionary { ["kind"] = (int)o.Kind, ["price"] = o.Price, ["item"] = o.ItemId ?? "" };
                if (o.Item != null) od["inst"] = o.Item.Capture();
                offers.Add(od);
            }
            return new Godot.Collections.Dictionary
            {
                ["x"] = GlobalPosition.X, ["y"] = GlobalPosition.Y,
                ["culture"] = CultureName ?? "", ["offers"] = offers,
            };
        }

        private bool RestoreInventory(Godot.Collections.Dictionary d)
        {
            string culture = Core.SessionSave.Str(d, "culture");
            if (string.IsNullOrEmpty(culture)) return false;
            CultureName = culture;
            Inventory.Clear();
            foreach (var v in Core.SessionSave.Arr(d, "offers"))
            {
                var o = v.AsGodotDictionary();
                var kind = (OfferKind)Core.SessionSave.Int(o, "kind");
                ItemInstance item = null;
                if (kind == OfferKind.Item)
                {
                    // Erzeugtes Exemplar (neu) bzw. nur die Katalog-ID (ältere Spielstände)
                    item = o.ContainsKey("inst") ? ItemInstance.FromDict(o["inst"].AsGodotDictionary())
                         : ItemCatalog.All.ContainsKey(Core.SessionSave.Str(o, "item")) ? new ItemInstance(Core.SessionSave.Str(o, "item")) : null;
                    if (item == null) continue; // Gegenstand gibt es nicht mehr
                }
                Inventory.Add(new Offer { Kind = kind, Price = Core.SessionSave.Int(o, "price"), Item = item });
            }
            return true;
        }

        /// <summary>Ein zufälliger Gegenstand dieser Art (nie ein Set-Teil, kein Teil doppelt). Preis nach Seltenheit.</summary>
        private void AddItemOffer(Villages.VillageServices.GambleKind kind)
        {
            ItemInstance item = null;
            for (int tries = 0; tries < 6; tries++)
            {
                item = Villages.VillageServices.RollItem(kind);
                if (item?.Def != null && !Inventory.Exists(o => o.ItemId == item.DefId)) break;
                item = null;
            }
            if (item?.Def == null) return;
            int basePrice = item.Rarity switch { ItemRarity.Unique => 600, ItemRarity.Rare => 300, ItemRarity.Magic => 200, _ => 120 };
            Inventory.Add(new Offer
            {
                Kind = OfferKind.Item, Item = item,
                Price = basePrice + _rng.RandiRange(-10, 30),
            });
        }

        /// <summary>
        /// Versucht ein Angebot für einen Spieler zu kaufen. Gold wird vom Konto dieses
        /// Spielers abgezogen. Gegenstände werden bei freiem Platz angelegt, sonst ins Inventar gelegt.
        /// </summary>
        public bool TryBuy(int offerIndex, ExperienceSystem economy, Player buyer)
        {
            if (offerIndex < 0 || offerIndex >= Inventory.Count || buyer == null) return false;
            var offer = Inventory[offerIndex];

            if (offer.Kind == OfferKind.HealthPotion)
            {
                if (buyer.CurrentHp >= buyer.MaxHp) return false;
                if (!economy.SpendGold(buyer.PlayerIndex, offer.Price)) return false;
                buyer.Heal(buyer.MaxHp * 0.5f);
                return true; // Tränke bleiben im Sortiment
            }

            if (buyer.SetManager == null || !economy.SpendGold(buyer.PlayerIndex, offer.Price)) return false;
            buyer.SetManager.AddItem(offer.Item);
            Inventory.RemoveAt(offerIndex);
            return true;
        }
    }
}
