using Godot;

namespace SurvivorGame.Combat
{
	public enum HurtBoxType
	{
		Cooldown,  // Kurze Unverwundbarkeit nach Nahkampf-Treffer
		HitOnce    // Deaktiviert die angreifende HitBox nach Treffer
	}

	/// <summary>
	/// HurtBox empfängt Schaden von Angriffen aus der Gruppe "attack".
	/// Gibt das Signal Hurt(damage) aus, das die besitzende Einheit abhört.
	///
	/// Projektile treffen immer genau einmal (Projectile.TryConsumeHit) und unterliegen
	/// keiner Unverwundbarkeit – sonst würden Mehrfachschüsse verschluckt.
	/// Die Unverwundbarkeit gilt nur für dauerhafte Nahkampf-HitBoxen.
	///
	/// Physik-Layer: liegt auf "enemy_hurtbox" (3) und überwacht "player_attack" (4).
	/// </summary>
	public partial class HurtBox : Area2D
	{
		[Export] public HurtBoxType Type                  { get; set; } = HurtBoxType.Cooldown;
		[Export] public float       InvincibilityDuration { get; set; } = 0.5f;

		[Signal] public delegate void HurtEventHandler(float damage);

		private bool _isInvincible;

		public override void _Ready()
		{
			AreaEntered += OnAreaEntered;
		}

		private void OnAreaEntered(Area2D area)
		{
			if (!area.IsInGroup("attack")) return;

			if (area is Projectile projectile)
			{
				if (projectile.TryConsumeHit())
					EmitSignal(SignalName.Hurt, projectile.Damage);
				return;
			}

			if (_isInvincible || area is not HitBox hitBox) return;

			EmitSignal(SignalName.Hurt, hitBox.Damage);

			if (Type == HurtBoxType.Cooldown)
				StartInvincibility();
			else
				hitBox.TemporaryDisable();
		}

		private void StartInvincibility()
		{
			_isInvincible = true;
			GetTree().CreateTimer(InvincibilityDuration).Timeout += () =>
			{
				if (IsInstanceValid(this)) _isInvincible = false;
			};
		}
	}
}
