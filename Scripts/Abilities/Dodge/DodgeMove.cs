using Godot;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Ausweich-Move eines Spielers (B am Gamepad, linke Strg für WASD, rechte Strg für die Pfeiltasten).
    /// Jeder Charakter weicht in seinem Stil aus:
    ///   Esmeralda – Flammensprung: kurzer Satz nach vorn, am Absprung lodert eine Flamme auf (Brand)
    ///   Rusk      – Erdtunnel: taucht in den Boden ab, gräbt sich ein Stück weit und bricht an anderer Stelle
    ///               hervor (unverwundbar); beim Auftauchen werden nahe Gegner weggestoßen
    ///   Thalira   – Wellengleiten: gleitet als Welle, wer berührt wird, ist nass und verlangsamt
    ///   Vehyr     – Windschritt: weiter, sehr schneller Sprung mit kurzer Abklingzeit
    ///   Morvaine  – Schattenschritt: wird zum Schatten (unverwundbar, kurzer starker Tempo-Schub) und zieht weiter
    /// Die Abklingzeit sinkt mit Ausdauer (3 % je Punkt, höchstens halbiert).
    /// Unter der Figur zeigt ein kleiner Bogen, wie lange es noch dauert.
    /// </summary>
    public partial class DodgeMove : Node2D
    {
        public Player Caster { get; set; }

        public sealed record Style(string Name, string Description, float BaseCooldown);

        public static Style StyleOf(string characterId) => characterId switch
        {
            "Esmeralda" => new("Flammensprung",    "Ein kurzer Satz nach vorn. Am Absprung lodert eine Flamme auf und setzt Gegner in Brand.", 7f),
            "Rusk"      => new("Erdtunnel",        "Taucht in den Boden ab und bricht ein Stück weiter wieder hervor – unterwegs unverwundbar. Beim Auftauchen werden nahe Gegner weggestoßen.", 8f),
            "Thalira"   => new("Wellengleiten",    "Gleitet als Welle ein Stück weit. Berührte Gegner werden nass und langsamer.", 7f),
            "Vehyr"     => new("Windschritt",      "Ein weiter, blitzschneller Sprung mit dem Wind.", 4f),
            "Morvaine"  => new("Schattenschritt",  "Wird für einen Moment zum Schatten: unverwundbar und kurz sehr schnell – ideal zum Neupositionieren.", 8f),
            _           => new("Ausweichrolle",    "Eine kurze Rolle in Laufrichtung.", 6f),
        };

        public Style Move { get; private set; }
        public float Cooldown     => Move.BaseCooldown / CooldownDivisor * CooldownFactor;

        /// <summary>Skilltree „Leichtfuß“ (g:dodge_cd) und Unique „Federleichte Sohlen“ verkürzen die Abklingzeit.</summary>
        private float CooldownFactor
        {
            get
            {
                if (Caster == null) return 1f;
                float f = 1f - Mathf.Clamp(Caster.Tree.Get("g:dodge_cd"), 0f, 0.5f);
                if (Caster.Abilities?.Uniques?.Has(UniqueEffects.Federsohlen) == true) f *= 0.7f;
                return f;
            }
        }

        private ulong _lastDodgeMs;
        /// <summary>Sekunden seit dem letzten Ausweichen (groß, wenn noch nie).</summary>
        public float SinceDodge => _lastDodgeMs == 0 ? 999f : (Time.GetTicksMsec() - _lastDodgeMs) / 1000f;
        public float CooldownLeft { get; private set; }
        public float Ratio        => Cooldown > 0f ? CooldownLeft / Cooldown : 0f;

        /// <summary>Rusk ist gerade unter der Erde.</summary>
        public bool Tunneling => _tunnelTime > 0f;

        /// <summary>
        /// Rusk ist wieder aufgetaucht: (Einstieg, Ausgang). Ansatzpunkt z. B. für eine legendäre Waffe,
        /// die entlang des Tunnels Felszacken aus dem Boden treibt.
        /// </summary>
        public event System.Action<Vector2, Vector2> TunnelFinished;
        /// <summary>Nach jedem ausgelösten Ausweichen (z. B. Unique „Schritte des Nachtwinds“).</summary>
        public event System.Action Dodged;

        private float CooldownDivisor => Caster?.Stats.DodgeCooldownDivisor ?? 1f;

        private const float TunnelDuration = 0.45f;
        private const float TunnelDistance = 260f;

        private float _tunnelTime, _shadowTime, _waveTime, _readyFlash, _moundTimer;
        private Vector2 _tunnelFrom;
        private float _shadowBonus;
        private System.Collections.Generic.HashSet<EnemyBase> _wetted = new();

        public override void _Ready()
        {
            Move = StyleOf(Caster?.CharacterId);
            ZIndex = 4;
            Position = Vector2.Zero;
        }

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            if (Caster == null || !IsInstanceValid(Caster)) return;

            if (CooldownLeft > 0f)
            {
                CooldownLeft = Mathf.Max(0f, CooldownLeft - dt);
                if (CooldownLeft == 0f) _readyFlash = 0.35f;
            }
            if (_readyFlash > 0f) _readyFlash -= dt;

            if (_tunnelTime > 0f)
            {
                _tunnelTime -= dt;
                // Aufgeworfene Erde zeigt, wo Rusk sich unter dem Boden entlanggräbt
                _moundTimer -= dt;
                if (_moundTimer <= 0f)
                {
                    _moundTimer = 0.04f;
                    ElementFx.Trail(Caster, Caster.GlobalPosition + new Vector2(0f, 14f), Caster.LastMoveDirection, DamageElement.Earth, 12f);
                }
                if (_tunnelTime <= 0f || Caster.IsDead) EndTunnel();
            }
            if (_shadowTime > 0f)
            {
                _shadowTime -= dt;
                if (_shadowTime <= 0f || Caster.IsDead) EndShadow();
                else SetShadowBonus(ShadowSpeed(_shadowTime));
            }
            if (_waveTime > 0f)
            {
                _waveTime -= dt;
                WaveTouch();
                ElementFx.Trail(Caster, Caster.GlobalPosition, Caster.LastMoveDirection, DamageElement.Water, 8f);
            }

        }

        // Tastendrücke gelten genau ein Bild lang – darum im Bild-Takt abfragen, nicht im Physik-Takt
        public override void _Process(double delta)
        {
            if (Caster == null || !IsInstanceValid(Caster)) return;
            if (!Caster.IsDead && PlayerInputManager.Instance?.IsDodgeJustPressed(Caster.PlayerIndex) == true)
                TryDodge();
            QueueRedraw();
        }

        /// <summary>Ausweichen, falls bereit. Gibt true zurück, wenn ausgelöst.</summary>
        public bool TryDodge()
        {
            if (CooldownLeft > 0f || Caster.IsDead || Tunneling || _shadowTime > 0f) return false;
            Vector2 dir = Caster.IsMoving ? Caster.LastMoveDirection : Caster.AimDirection;
            if (dir == Vector2.Zero) dir = Vector2.Right;
            dir = dir.Normalized();
            Vector2 from = Caster.GlobalPosition;

            switch (Caster.CharacterId)
            {
                case "Esmeralda":
                    Caster.StartDash(dir, 170f, 0.18f);
                    Caster.GrantInvulnerability(0.3f);
                    FireBurst(from);
                    break;
                case "Rusk":
                    // Abtauchen: unsichtbar und unverwundbar, unter der Erde ein Stück in Laufrichtung
                    _tunnelTime = TunnelDuration;
                    _tunnelFrom = from;
                    _moundTimer = 0f;
                    Caster.StartDash(dir, TunnelDistance, TunnelDuration);
                    Caster.GrantInvulnerability(TunnelDuration + 0.2f);
                    Caster.SetDodgeTint(new Color(1f, 1f, 1f, 0f));
                    GameWorld.AddToWorld(Caster, AbilityEffect.Ring(from, 34f, new Color("9C8A6E"), 0.3f));
                    ElementFx.Dissolve(Caster, from, DamageElement.Earth, 18f, 12, 60f);
                    break;
                case "Thalira":
                    Caster.StartDash(dir, 190f, 0.3f);
                    Caster.GrantInvulnerability(0.4f);
                    _waveTime = 0.3f;
                    _wetted.Clear();
                    ElementFx.Dissolve(Caster, from, DamageElement.Water, 20f, 12, 60f);
                    break;
                case "Vehyr":
                    Caster.StartDash(dir, 230f, 0.15f);
                    Caster.GrantInvulnerability(0.25f);
                    for (int i = 0; i < 6; i++)
                        ElementFx.Trail(Caster, from + dir * i * 30f, dir, DamageElement.Wind, 10f);
                    break;
                case "Morvaine":
                    // Schub zum Neupositionieren: anfangs dreifaches Tempo, das bis zum Ende abflaut
                    _shadowTime = ShadowDuration;
                    SetShadowBonus(ShadowSpeed(_shadowTime));
                    Caster.GrantInvulnerability(0.8f);
                    Caster.SetDodgeTint(new Color(0.35f, 0.25f, 0.45f, 0.55f));
                    ElementFx.Dissolve(Caster, from, DamageElement.Death, 24f, 14, 50f);
                    break;
                default:
                    Caster.StartDash(dir, 150f, 0.2f);
                    Caster.GrantInvulnerability(0.3f);
                    break;
            }
            CooldownLeft = Cooldown;
            Core.Sfx.PlayAt(Caster, Caster.CharacterId switch
            {
                "Esmeralda" => "dodge_fire", "Rusk" => "dodge_earth", "Thalira" => "dodge_water",
                "Vehyr" => "dodge_wind", "Morvaine" => "dodge_shadow", _ => "dodge",
            }, from, -4f);
            _lastDodgeMs = Time.GetTicksMsec();
            Dodged?.Invoke();
            return true;
        }

        // ─── Wirkungen ────────────────────────────────────────────────────

        private void FireBurst(Vector2 at)
        {
            const float radius = 70f;
            GameWorld.AddToWorld(Caster, AbilityEffect.Ring(at, radius, new Color("EA7105"), 0.35f));
            ElementFx.Dissolve(Caster, at, DamageElement.Fire, radius * 0.5f, 16, 90f);
            float dps = 6f * Caster.Stats.MagicScale;
            foreach (var e in EnemyBase.Active.ToArray())
                if (IsInstanceValid(e) && e.GlobalPosition.DistanceTo(at) <= radius)
                    e.ApplyBurn(dps, 2.5f, Caster, "Ausweichen");
        }

        private void Shockwave(Vector2 at)
        {
            const float radius = 95f;
            GameWorld.AddToWorld(Caster, AbilityEffect.Ring(at, radius, new Color("9C8A6E"), 0.4f));
            ElementFx.Dissolve(Caster, at, DamageElement.Earth, radius * 0.4f, 14, 70f);
            foreach (var e in EnemyBase.Active.ToArray())
            {
                if (!IsInstanceValid(e) || e.IsBoss) continue;
                Vector2 to = e.GlobalPosition - at;
                float d = to.Length();
                if (d > radius) continue;
                e.ApplyKnockback((d < 1f ? Vector2.Right : to / d) * 380f * Caster.Stats.KnockbackScale);
            }
        }

        private void WaveTouch()
        {
            const float radius = 44f;
            foreach (var e in EnemyBase.Active.ToArray())
            {
                if (!IsInstanceValid(e) || _wetted.Contains(e)) continue;
                if (e.GlobalPosition.DistanceTo(Caster.GlobalPosition) > radius) continue;
                _wetted.Add(e);
                e.SetMarker(DamageElement.Water, 4f);
                e.ApplySlow(0.6f, 1.5f);
            }
        }

        /// <summary>Auftauchen: Erde bricht auf und stößt nahe Gegner weg.</summary>
        private void EndTunnel()
        {
            _tunnelTime = 0f;
            Caster.SetDodgeTint(null);
            if (Caster.IsDead) return;
            Vector2 exit = Caster.GlobalPosition;
            Shockwave(exit);
            Core.Sfx.PlayAt(Caster, "dodge_earth_rise", exit, -3f);
            TunnelFinished?.Invoke(_tunnelFrom, exit);
        }

        private const float ShadowDuration = 0.8f;
        private const float ShadowSpeedStart = 2.0f; // +200 % Lauftempo direkt nach dem Auslösen …
        private const float ShadowSpeedEnd   = 0.5f; // … abflauend auf +50 % am Ende

        private static float ShadowSpeed(float timeLeft) =>
            Mathf.Lerp(ShadowSpeedEnd, ShadowSpeedStart, Mathf.Clamp(timeLeft / ShadowDuration, 0f, 1f));

        /// <summary>Tempo-Bonus des Schattenschritts auf einen neuen Wert setzen (nur die Differenz anwenden).</summary>
        private void SetShadowBonus(float bonus)
        {
            if (Mathf.IsEqualApprox(bonus, _shadowBonus)) return;
            Caster.ApplyStatModifier(moveSpeedPercent: bonus - _shadowBonus);
            _shadowBonus = bonus;
        }

        private void EndShadow()
        {
            _shadowTime = 0f;
            if (_shadowBonus != 0f) { Caster.ApplyStatModifier(moveSpeedPercent: -_shadowBonus); _shadowBonus = 0f; }
            Caster.SetDodgeTint(null);
        }

        public override void _ExitTree()
        {
            if (_shadowTime > 0f && Caster != null && IsInstanceValid(Caster)) EndShadow();
            if (_tunnelTime > 0f && Caster != null && IsInstanceValid(Caster)) { _tunnelTime = 0f; Caster.SetDodgeTint(null); }
        }

        // ─── Anzeige: kleiner Bogen unter der Figur ──────────────────────

        public override void _Draw()
        {
            if (Caster == null || Caster.IsDead) return;
            var center = new Vector2(0f, 22f);
            const float r = 9f;
            if (CooldownLeft > 0f)
            {
                float filled = 1f - Ratio;
                DrawArc(center, r, 0f, Mathf.Tau, 24, new Color(0f, 0f, 0f, 0.35f), 2.5f);
                DrawArc(center, r, -Mathf.Pi / 2f, -Mathf.Pi / 2f + Mathf.Tau * filled, 24, new Color(0.84f, 0.93f, 0.93f, 0.7f), 2f);
            }
            else if (_readyFlash > 0f)
                DrawArc(center, r + (0.35f - _readyFlash) * 12f, 0f, Mathf.Tau, 24, new Color(0.84f, 0.93f, 0.93f, _readyFlash / 0.35f), 2f);
        }
    }
}
