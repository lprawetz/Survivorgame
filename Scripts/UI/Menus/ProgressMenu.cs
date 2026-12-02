using Godot;
using SurvivorGame.Characters;
using SurvivorGame.Core;
using SurvivorGame.Equipment;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Fortschrittsmenü: zeigt entdeckte Ausrüstungssets (aus EquipmentSetDatabase),
    /// befreite Charaktere mit ihren Extraleben und den Stand der Ritual-Questreihe.
    /// </summary>
    public partial class ProgressMenu : Control
    {
        private GridContainer _grid;
        private Label         _infoName;
        private Label         _infoDescription;
        private SaveSystem    _save;

        public override void _Ready()
        {
            _grid            = GetNode<GridContainer>("EquipmentGrid");
            _infoName        = GetNode<Label>("InfoPanel/SetName");
            _infoDescription = GetNode<Label>("InfoPanel/SetDescription");
            _save            = GetNode<SaveSystem>("/root/SaveSystem");

            GetNode<Button>("BackButton").Pressed += OnBackPressed;

            var ritual = new Label
            {
                Text                = $"Ritual-Questreihe: {_save.RitualQuestProgress}/3",
                HorizontalAlignment = HorizontalAlignment.Center,
                AnchorRight         = 1f,
                OffsetTop           = 100f,
                OffsetBottom        = 130f,
            };
            AddChild(ritual);

            BuildEntries();
        }

        private void BuildEntries()
        {
            foreach (var (id, set) in EquipmentSetDatabase.All)
            {
                bool unlocked = _save.IsSetUnlocked(id);
                AddEntry(
                    unlocked ? set.DisplayName : "Unbekanntes Set",
                    unlocked,
                    () => ShowInfo(
                        unlocked ? set.DisplayName : $"Unbekanntes Set ({set.Culture})",
                        unlocked
                            ? $"Kultur: {set.Culture}\n{set.AbilityDesc} (Abklingzeit {set.Cooldown:0} s)"
                            : "Noch nicht vollständig getragen. Set-Teile gibt es bei Händlern dieser Kultur."));
            }

            foreach (var (id, data) in CharacterDatabase.All)
            {
                bool unlocked = _save.IsCharacterUnlocked(id);
                int  lives    = _save.GetExtraLives(id);
                AddEntry(
                    unlocked ? data.DisplayName : "???",
                    unlocked,
                    () => ShowInfo(
                        unlocked ? $"{data.DisplayName} – {data.Element.ToGerman()}" : "Verschollener Held",
                        unlocked
                            ? (id == SaveSystem.MainCharacterId
                                ? data.Role
                                : $"{data.Role} · Extraleben: {lives}")
                            : "Liegt in einem Grab der Helden und muss befreit werden."));
            }
        }

        private void AddEntry(string text, bool unlocked, System.Action onSelect)
        {
            var btn = new Button
            {
                Text              = text,
                CustomMinimumSize = new Vector2(180, 60),
                Modulate          = unlocked ? Colors.White : new Color(0.5f, 0.5f, 0.5f),
                ClipText          = true,
            };
            btn.Pressed     += onSelect;
            btn.FocusEntered += onSelect;
            _grid.AddChild(btn);
        }

        private void ShowInfo(string name, string description)
        {
            _infoName.Text        = name;
            _infoDescription.Text = description;
        }

        private void OnBackPressed()
        {
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }
    }
}
