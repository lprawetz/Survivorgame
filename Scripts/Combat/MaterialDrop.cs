using Godot;
using SurvivorGame.Equipment;
using SurvivorGame.UI;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Material am Boden. Leuchtet leicht in seiner Farbe, schwebt auf und ab und fliegt zum
    /// nächsten lebenden Spieler, sobald er nah genug ist. Eingesammelt bekommt jeder Spieler
    /// den Fund (wie Gold). Liegt es zu lange, blinkt es und verschwindet.
    /// </summary>
    public partial class MaterialDrop : Node2D
    {
        public MaterialType Kind { get; set; }
        public int          Amount   { get; set; } = 1;

        private const float MagnetRadius  = 70f;
        private const float CollectRadius = 14f;
        private const float Lifetime      = 90f;
        private const float BlinkTime     = 8f;

        private Sprite2D _sprite;
        private Vector2  _velocity;
        private float    _age;
        private float    _speed;
        private Player   _target;

        public override void _Ready()
        {
            AddToGroup("material_drop");
            ZIndex = 4;
            _sprite = new Sprite2D
            {
                Texture       = ItemIcons.ForMaterial(Kind),
                TextureFilter = TextureFilterEnum.Nearest,
                Scale         = new Vector2(1.5f, 1.5f),
            };
            AddChild(_sprite);
            // Kleiner Hüpfer beim Erscheinen, damit man den Fund bemerkt
            _velocity = Vector2.FromAngle((float)GD.RandRange(-2.6, -0.5)) * 90f;
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _age += dt;
            if (_age >= Lifetime) { QueueFree(); return; }

            // Erscheinen: kurz wegrutschen und abbremsen
            if (_target == null && _velocity.LengthSquared() > 1f)
            {
                GlobalPosition += _velocity * dt;
                _velocity = _velocity.Lerp(Vector2.Zero, 6f * dt);
            }

            _sprite.Position = new Vector2(0, Mathf.Sin(_age * 3f) * 2f - 4f);
            _sprite.Visible  = _age < Lifetime - BlinkTime || Mathf.PosMod(_age, 0.3f) < 0.2f;
            QueueRedraw();

            if (_target == null || !IsInstanceValid(_target) || _target.IsDead) _target = FindPlayerInRange();
            if (_target == null) return;

            // Anziehen: wird immer schneller
            _speed = Mathf.Min(_speed + 900f * dt, 600f);
            Vector2 to = _target.GlobalPosition - GlobalPosition;
            if (to.Length() <= CollectRadius + _speed * dt) { Collect(); return; }
            GlobalPosition += to.Normalized() * _speed * dt;
        }

        public override void _Draw()
        {
            // Weiches Leuchten unter dem Fund (pulsiert leicht)
            Color glow = MaterialCatalog.Glow(Kind);
            float pulse = 0.5f + 0.5f * Mathf.Sin(_age * 4f);
            DrawCircle(new Vector2(0, 6), 9f, new Color(glow, 0.10f + 0.08f * pulse));
            DrawCircle(new Vector2(0, 6), 5f, new Color(glow, 0.18f + 0.10f * pulse));
        }

        private Player FindPlayerInRange()
        {
            Player best = null; float bestD = float.MaxValue;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead)
                {
                    float d = p.GlobalPosition.DistanceSquaredTo(GlobalPosition);
                    float reach = MagnetRadius + p.Stats.PickupBonus; // Intelligenz: größerer Sammelradius
                    if (d < reach * reach && d < bestD) { best = p; bestD = d; }
                }
            return best;
        }

        private void Collect()
        {
            GameWorld.Instance?.Experience?.AddMaterialToAll(Kind, Amount);
            FloatingText.Spawn(this, GlobalPosition + new Vector2(0, -20),
                $"+{Amount} {MaterialCatalog.Name(Kind)}", MaterialCatalog.Glow(Kind));
            QueueFree();
        }
    }
}
