using Godot;

namespace SurvivorGame.Combat
{
	/// <summary>
	/// Projektil für automatische Angriffe. Bewegt sich in einer Richtung, trägt Schaden
	/// und löscht sich beim ersten Treffer oder nach Erreichen der Maximalreichweite.
	///
	/// SZENEN-AUFBAU (Projectile.tscn):
	///   Area2D  [Script: Projectile.cs]  Layer "player_attack" (4), Maske "enemy_hurtbox" (3)
	///     CollisionShape2D  (CircleShape2D, Radius 6)
	///
	/// Die visuelle Darstellung wird prozedural erstellt (Polygon2D).
	/// Ersetze sie sobald Sprite-Assets vorliegen durch ein Sprite2D.
	/// </summary>
	public partial class Projectile : Area2D
	{
		[Export] public float Speed      { get; set; } = 320f;
		[Export] public float Damage     { get; set; } = 12f;
		[Export] public float MaxRange   { get; set; } = 500f;
		[Export] public Color TintColor  { get; set; } = new Color(1f, 0.5f, 0.1f); // Orange-Feuer

		private Vector2 _direction = Vector2.Right;
		private float   _distanceTraveled;
		private bool    _spent;

		public override void _Ready()
		{
			AddToGroup("attack");
			Rotation = _direction.Angle() + Mathf.Pi / 2f;
			CreateVisual();
		}

		/// <summary>Muss direkt nach Instantiierung (vor AddChild) aufgerufen werden.</summary>
		public void Initialize(Vector2 direction, float damage, Color tint, float maxRange)
		{
			_direction = direction.Normalized();
			Damage     = damage;
			TintColor  = tint;
			MaxRange   = maxRange;
		}

		/// <summary>
		/// Wird von der getroffenen HurtBox aufgerufen. Gibt nur beim ersten Treffer true
		/// zurück, damit ein Projektil nie zwei Gegner gleichzeitig trifft.
		/// </summary>
		public bool TryConsumeHit()
		{
			if (_spent) return false;
			_spent = true;
			SetDeferred(Area2D.PropertyName.Monitorable, false);
			QueueFree();
			return true;
		}

		public override void _PhysicsProcess(double delta)
		{
			var motion = _direction * Speed * (float)delta;
			Position          += motion;
			_distanceTraveled += motion.Length();

			if (_distanceTraveled >= MaxRange || Terrain.Elevation.Blocks(GlobalPosition))   // Felswände halten Geschosse auf
				QueueFree();
		}

		/// <summary>Erstellt einen einfachen Leuchtpunkt als Platzhalter-Visual.</summary>
		private void CreateVisual()
		{
			AddChild(new Polygon2D
			{
				Polygon = new[] { new Vector2(0, -7), new Vector2(4, 0), new Vector2(0, 7), new Vector2(-4, 0) },
				Color   = TintColor
			});
			AddChild(new Polygon2D
			{
				Polygon = new[] { new Vector2(0, -3), new Vector2(2, 0), new Vector2(0, 3), new Vector2(-2, 0) },
				Color   = new Color(1f, 1f, 1f, 0.8f)
			});
		}
	}
}
