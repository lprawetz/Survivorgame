using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI.Menus
{
    public partial class OptionsMenu : Control
    {
        private HSlider _masterVolumeSlider;
        private HSlider _musicVolumeSlider;
        private HSlider _sfxVolumeSlider;
        private Button  _backButton;

        public override void _Ready()
        {
            _masterVolumeSlider = GetNode<HSlider>("VBoxContainer/MasterVolume");
            _musicVolumeSlider  = GetNode<HSlider>("VBoxContainer/MusicVolume");
            _sfxVolumeSlider    = GetNode<HSlider>("VBoxContainer/SFXVolume");
            _backButton         = GetNode<Button>("BackButton");

            // Werte setzen, bevor die Signale verbunden werden (kein unnötiges Speichern)
            _masterVolumeSlider.Value = AudioSettings.Master;
            _musicVolumeSlider.Value  = AudioSettings.Music;
            _sfxVolumeSlider.Value    = AudioSettings.Sfx;

            _masterVolumeSlider.ValueChanged += v => { AudioSettings.Master = v; AudioSettings.Apply("Master", v); };
            _musicVolumeSlider.ValueChanged  += v => { AudioSettings.Music  = v; AudioSettings.Apply("Music",  v); };
            _sfxVolumeSlider.ValueChanged    += v => { AudioSettings.Sfx    = v; AudioSettings.Apply("SFX",    v); };
            _backButton.Pressed += OnBackPressed;
        }

        private void OnBackPressed()
        {
            AudioSettings.Save();
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }
    }
}
