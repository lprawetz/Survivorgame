using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Einstellungen (Lautstärken) im gemeinsamen Menü-Stil mit Obelisk-Hintergrund.
    /// Die Beschriftungen zeigen den aktuellen Wert in Prozent. B/Escape = Zurück.
    /// </summary>
    public partial class OptionsMenu : Control
    {
        private const string Box = "Panel/VBoxContainer/";

        private HSlider _masterVolumeSlider;
        private HSlider _musicVolumeSlider;
        private HSlider _sfxVolumeSlider;
        private Button  _backButton;

        public override void _Ready()
        {
            _masterVolumeSlider = GetNode<HSlider>(Box + "MasterVolume");
            _musicVolumeSlider  = GetNode<HSlider>(Box + "MusicVolume");
            _sfxVolumeSlider    = GetNode<HSlider>(Box + "SFXVolume");
            _backButton         = GetNode<Button>("BackButton");

            MenuStyle.Apply(this, MenuBackground.Layout.Dimmed);
            MenuStyle.StyleTitle(GetNode<Label>("Title"), 40);

            // Werte setzen, bevor die Signale verbunden werden (kein unnötiges Speichern)
            _masterVolumeSlider.Value = AudioSettings.Master;
            _musicVolumeSlider.Value  = AudioSettings.Music;
            _sfxVolumeSlider.Value    = AudioSettings.Sfx;

            Bind(_masterVolumeSlider, Box + "MasterVolumeLabel", "Gesamtlautstärke", v => { AudioSettings.Master = v; AudioSettings.Apply("Master", v); });
            Bind(_musicVolumeSlider,  Box + "MusicVolumeLabel",  "Musik",            v => { AudioSettings.Music  = v; AudioSettings.Apply("Music",  v); });
            Bind(_sfxVolumeSlider,    Box + "SFXVolumeLabel",    "Effekte",          v => { AudioSettings.Sfx    = v; AudioSettings.Apply("SFX",    v); });

            _backButton.Pressed      += OnBackPressed;
            _backButton.MouseEntered += () => _backButton.GrabFocus();
            _masterVolumeSlider.CallDeferred(Control.MethodName.GrabFocus); // Gamepad-Bedienung
        }

        /// <summary>Regler mit Beschriftung „Name  80 %" verbinden.</summary>
        private void Bind(HSlider slider, string labelPath, string name, System.Action<double> apply)
        {
            var label = GetNode<Label>(labelPath);
            void Show(double v) => label.Text = $"{name}  {Mathf.RoundToInt((float)v * 100f)} %";
            Show(slider.Value);
            slider.ValueChanged += v => { apply(v); Show(v); };
            slider.MouseEntered += () => slider.GrabFocus();
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (@event.IsActionPressed("ui_cancel"))
            {
                GetViewport().SetInputAsHandled();
                OnBackPressed();
            }
        }

        private void OnBackPressed()
        {
            AudioSettings.Save();
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }
    }
}
