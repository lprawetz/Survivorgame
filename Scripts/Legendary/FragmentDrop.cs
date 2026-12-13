using Godot;

namespace SurvivorGame.Legendary
{
    /// <summary>
    /// Bruchstück einer legendären Waffe am Boden. Fällt mit einem Lichtstrahl in der Akzentfarbe
    /// der Waffe, schwebt über einem Glimmen und wird bei Berührung eingesammelt (für die ganze Gruppe).
    /// Verschwindet nicht von selbst.
    /// </summary>
    public partial class FragmentDrop : Node2D
    {
        public string FragmentId { get; set; }

        private const float CollectRadius = 28f;
        private const float MagnetRadius  = 60f;

        private Fragment _fragment;
        private Sprite2D _sprite;
        private Vector2  _velocity;
        private float    _age;
        private Player   _target;
        private float    _speed;

        public override void _Ready()
        {
            _fragment = LegendaryCatalog.Fragment(FragmentId);
            if (_fragment == null) { QueueFree(); return; }
            AddToGroup("fragment_drop");
            ZIndex = 5;
            _sprite = new Sprite2D
            {
                Texture       = ResourceLoader.Exists(_fragment.IconPath) ? GD.Load<Texture2D>(_fragment.IconPath) : null,
                TextureFilter = TextureFilterEnum.Nearest,
                Scale         = new Vector2(1.5f, 1.5f),
            };
            AddChild(_sprite);
            _velocity = Vector2.FromAngle((float)GD.RandRange(-2.4, -0.7)) * 120f;
        }

        public override void _Process(double delta)
        {
            if (_fragment == null) return;
            float dt = (float)delta;
            _age += dt;

            if (_target == null && _velocity.LengthSquared() > 1f)
            {
                GlobalPosition += _velocity * dt;
                _velocity = _velocity.Lerp(Vector2.Zero, 5f * dt);
            }
            _sprite.Position = new Vector2(0, Mathf.Sin(_age * 2.4f) * 3f - 8f);
            QueueRedraw();

            if (_age < 0.6f) return; // erst landen lassen
            if (_target == null || !IsInstanceValid(_target) || _target.IsDead) _target = FindPlayer();
            if (_target == null) return;
            _speed = Mathf.Min(_speed + 700f * dt, 500f);
            Vector2 to = _target.GlobalPosition - GlobalPosition;
            if (to.Length() <= CollectRadius) { Collect(); return; }
            GlobalPosition += to.Normalized() * Mathf.Min(_speed * dt, to.Length());
        }

        public override void _Draw()
        {
            if (_fragment == null) return;
            Color c = _fragment.Weapon.Accent;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_age * 3.5f);
            // Lichtsäule beim Erscheinen, danach ein leiser Schimmer
            float beam = Mathf.Clamp(1f - _age / 2.5f, 0f, 1f);
            if (beam > 0f)
                DrawRect(new Rect2(-6, -160, 12, 160), new Color(c, 0.35f * beam));
            DrawRect(new Rect2(-1.5f, -60, 3, 52), new Color(c, 0.10f + 0.08f * pulse));
            DrawCircle(new Vector2(0, 6), 16f, new Color(c, 0.10f + 0.06f * pulse));
            DrawCircle(new Vector2(0, 6), 9f, new Color(c, 0.20f + 0.10f * pulse));
            // Funken
            for (int i = 0; i < 4; i++)
            {
                float t = (_age * 0.7f + i * 0.25f) % 1f;
                var s = new Vector2(Mathf.Sin(i * 2.1f + _age * 1.3f) * 12f, -4f - t * 30f);
                DrawRect(new Rect2(s, new Vector2(2, 2)), new Color(c, 1f - t));
            }
        }

        private Player FindPlayer()
        {
            Player best = null; float bestD = float.MaxValue;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead)
                {
                    float d = p.GlobalPosition.DistanceSquaredTo(GlobalPosition);
                    float reach = MagnetRadius + p.Stats.PickupBonus;
                    if (d < reach * reach && d < bestD) { best = p; bestD = d; }
                }
            return best;
        }

        private void Collect()
        {
            LegendaryManager.Instance?.Collect(FragmentId);
            Combat.FloatingText.Spawn(this, GlobalPosition + new Vector2(0, -26), _fragment.Name, _fragment.Weapon.Accent);
            GameWorld.AddToWorld(this, Combat.AbilityEffect.Ring(GlobalPosition, 60f, _fragment.Weapon.Accent, 0.5f));
            QueueFree();
        }
    }
}
