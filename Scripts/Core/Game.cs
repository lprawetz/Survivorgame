using Godot;

namespace SurvivorGame.Core
{
    public partial class Game : Node
    {
        public static Game Instance { get; private set; }

        public override void _Ready()
        {
            if (Instance == null)
            {
                Instance = this;
                // Gespeicherte Lautstärken direkt beim Spielstart anwenden,
                // nicht erst wenn das Optionsmenü geöffnet wird.
                AudioSettings.LoadAndApply();
                DisplaySettings.LoadAndApply(GetTree().Root);
                GameplaySettings.Load();
            }
            else
            {
                QueueFree();
            }
        }

        public void QuitGame()
        {
            GetTree().Quit();
        }
    }
}
