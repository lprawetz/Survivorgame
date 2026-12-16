using Godot;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Pfahlträger: flinker Kobold mit einem Blutpfahl auf dem Rücken. Kommt er in Sichtweite der
    /// Helden, rammt er den Pfahl in den Boden (eigener Gegner, TotemEnemy) und kämpft danach
    /// etwas schneller mit dem Knochenmesser weiter. Erwischt man ihn vorher, gibt es keinen Pfahl.
    /// </summary>
    public partial class TotemCarrierEnemy : EnemyBase
    {
        [Export] public float PlantDistance { get; set; } = 320f;

        private bool  _planted;
        /// <summary>Trägt den Pfahl noch (Sprengkäfer folgen ihm dann, statt vorzustürmen).</summary>
        public bool IsCarrying => !_planted && !IsDead;
        private float _plantAnim; // kurzes Ducken beim Einrammen

        protected override void Behave(float dt)
        {
            if (_plantAnim > 0f)
            {
                _plantAnim = Mathf.Max(0f, _plantAnim - dt);
                if (Sprite != null) Sprite.Scale = new Vector2(1f + 0.12f * _plantAnim / 0.25f, 1f - 0.12f * _plantAnim / 0.25f);
            }
            if (_planted || Target == null || !IsInstanceValid(Target)) return;
            if (GlobalPosition.DistanceSquaredTo(Target.GlobalPosition) > PlantDistance * PlantDistance) return;
            if (Villages.Village.IsInside(GlobalPosition)) return;
            Plant();
        }

        private void Plant()
        {
            _planted = true;
            var spawner = EnemySpawner.Instance;
            var scene   = SynergyCatalog.Load(SynergyCatalog.BlutpfahlScene);
            if (spawner != null && scene != null)
            {
                bool elite = IsElite;
                spawner.SpawnSupport(scene, GlobalPosition, e => { if (elite) e.MakeElite(); });
            }
            if (Sprite != null && !IsInGroup("legendary_foe"))   // Legendäre behalten ihr eigenes Bild
            {
                var empty = GD.Load<Texture2D>(SynergyCatalog.PfahltraegerLeerTexture);
                if (empty != null) Sprite.Texture = empty;
            }
            _plantAnim = 0.25f;
            MovementSpeed *= 1.15f;
            ContactDamage *= 1.2f;
            IsSupport = false; // zählt danach als normaler Gegner
        }
    }
}
