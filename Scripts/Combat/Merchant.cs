using Godot;
using System.Collections.Generic;
using SurvivorGame.Equipment;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Händler-NPC. Bietet immer einen Heiltrank, 1–3 Set-Teile seiner Kultur und ein Einzelstück (Schmuck/Gürtel) an.
    /// Steht ein Spieler im Radius, öffnet seine Aktiv-Taste den Laden (MerchantUI).
    ///
    /// SZENEN-AUFBAU (Merchant.tscn):
    ///   Area2D  [Script]   Layer "interactable" (5), Maske "player_body" (1)
    ///     CollisionShape2D (Interaktionsradius)
    /// Die Darstellung wird gezeichnet (Platzhalter bis es ein Händler-Sprite gibt).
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

        private static readonly string[] Cultures =
            { "Berg/Erde", "Wasser", "Wind", "Tod", "Feuer", "Überregional" };

        public enum OfferKind { SetPiece, HealthPotion, Item }

        public struct Offer
        {
            public OfferKind     Kind;
            public string        SetId;
            public EquipmentSlot Slot;
            public int           Price;
            public string        ItemId;   // nur OfferKind.Item (Schmuck, Gürtel)

            public string Describe()
            {
                if (Kind == OfferKind.HealthPotion) return "Heiltrank (heilt 50 %)";
                if (Kind == OfferKind.Item)
                    return ItemCatalog.All.TryGetValue(ItemId ?? "", out var item)
                        ? $"{item.Name} – {ItemCatalog.RarityName(item.Rarity)} ({item.DescribeBonuses()})" : ItemId;
                string setName = EquipmentSetDatabase.All.TryGetValue(SetId, out var d) ? d.DisplayName : SetId;
                var def = ItemCatalog.SetPiece(SetId, Slot);
                return $"{EquipmentSetData.SlotName(Slot)} – {setName}" + (def != null ? $" ({def.DescribeBonuses()})" : "");
            }
        }

        public override void _Ready()
        {
            AddToGroup("merchant");
            _rng.Randomize();
            GenerateInventory();

            BodyEntered += OnBodyEntered;
            BodyExited  += OnBodyExited;

            // Umfasst Zelt und Beschriftungen (Name unten, Hinweis oben)
            _onScreen = new VisibleOnScreenNotifier2D { Rect = new Rect2(-80, -70, 160, 120) };
            AddChild(_onScreen);

            _prompt = new Label
            {
                Text                = "[Aktiv-Taste] Handeln",
                HorizontalAlignment = HorizontalAlignment.Center,
                Position            = new Vector2(-80, -70),
                Size                = new Vector2(160, 20),
                Visible             = false,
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
                Position            = new Vector2(-80, 30),
                Size                = new Vector2(160, 20),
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
            // Einfaches Händlerzelt als Platzhalter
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

            string setId = MatchSetToCulture(CultureName);
            var slots = new List<EquipmentSlot>
            {
                EquipmentSlot.Head, EquipmentSlot.Chest, EquipmentSlot.Hands, EquipmentSlot.Feet
            };
            int count = _rng.RandiRange(1, 3);

            for (int i = 0; i < count && slots.Count > 0; i++)
            {
                int idx = _rng.RandiRange(0, slots.Count - 1);
                Inventory.Add(new Offer
                {
                    Kind  = OfferKind.SetPiece,
                    SetId = setId,
                    Slot  = slots[idx],
                    Price = _rng.RandiRange(100, 200)
                });
                slots.RemoveAt(idx);
            }

            // Immer auch ein Einzelstück (Schmuck oder Gürtel) – so hat jeder Händler etwas Neues,
            // selbst wenn man alle Set-Teile seiner Kultur schon besitzt
            AddItemOffer();
        }

        /// <summary>Ein zufälliges Schmuckstück oder ein Gürtel (Preis nach Seltenheit).</summary>
        private void AddItemOffer()
        {
            var kind = _rng.Randf() < 0.65f ? Villages.VillageServices.GambleKind.Schmuck : Villages.VillageServices.GambleKind.Guertel;
            var item = Villages.VillageServices.RollItem(kind);
            if (item?.Def == null) return;
            int basePrice = item.Def.Rarity switch { ItemRarity.Rare => 300, ItemRarity.Magic => 200, _ => 120 };
            Inventory.Add(new Offer
            {
                Kind = OfferKind.Item, ItemId = item.DefId,
                Price = basePrice + _rng.RandiRange(-10, 30),
            });
        }

        private static string MatchSetToCulture(string culture) => culture switch
        {
            "Berg/Erde" => "Kharad",
            "Wasser"    => "Spiegelsee",
            "Wind"      => "Wind",
            "Tod"       => "Asche",
            "Feuer"     => "Koenigserbe",
            _           => "Haendler"
        };

        /// <summary>
        /// Versucht ein Angebot für einen Spieler zu kaufen. Gold wird vom Konto dieses
        /// Spielers abgezogen. Set-Teile werden bei freiem Slot angelegt, sonst ins Inventar gelegt.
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

            if (offer.Kind == OfferKind.Item)
            {
                if (buyer.SetManager == null || !economy.SpendGold(buyer.PlayerIndex, offer.Price)) return false;
                buyer.SetManager.AddItem(new ItemInstance(offer.ItemId));
                Inventory.RemoveAt(offerIndex);
                return true;
            }

            if (buyer.SetManager == null || buyer.SetManager.Owns(offer.SetId, offer.Slot)) return false;
            if (!economy.SpendGold(buyer.PlayerIndex, offer.Price)) return false;

            buyer.SetManager.AddPiece(offer.SetId, offer.Slot); // freier Slot: anlegen, sonst ins Inventar
            Inventory.RemoveAt(offerIndex);
            return true;
        }
    }
}
