using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Equipment;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Effekte der Unique-Gegenstände. Uniques passen zu jedem Helden, deshalb verändern sie Attacken,
    /// die alle haben: die Startattacke, das Ausweichen und den Gegenschlag beim Getroffenwerden.
    /// Die Texte stehen am Gegenstand (ItemDef.Effect), die Wirkung hier; je Spieler eine Instanz
    /// im AbilityManager. Effekte stapeln nicht mit sich selbst (zwei gleiche Ringe = ein Effekt).
    /// </summary>
    public sealed class UniqueEffects
    {
        public const string Glutfaeuste   = "U_Glutfaeuste";
        public const string Gewitterherz  = "U_Gewitterherz";
        public const string Bettlerkrone  = "U_Bettlerkrone";
        public const string Mondsichel    = "U_Mondsichel";
        public const string Nachtwind     = "U_Nachtwind";
        public const string Steinvaterhaut = "U_Steinvaterhaut";
        public const string Faehrmann     = "U_Faehrmann";
        public const string Federsohlen   = "U_Federsohlen";
        public const string Sprungecho    = "U_Sprungecho";

        private readonly AbilityManager _mgr;
        private readonly HashSet<string> _worn = new();
        private SetManager _connected;

        // Zustand
        private int   _glutHits, _moonHits;
        private bool  _fullMoon, _forcedCrit;
        private ulong _chainReadyMs, _counterReadyMs;

        /// <summary>Während ein Unique-Effekt selbst Schaden macht: keine weiteren Auslöser (keine Ketten ohne Ende).</summary>
        public bool Suppressed { get; private set; }

        public UniqueEffects(AbilityManager mgr) => _mgr = mgr;

        public bool Has(string id) { EnsureConnected(); return _worn.Contains(id); }

        private bool Any { get { EnsureConnected(); return _worn.Count > 0; } }

        private void EnsureConnected()
        {
            var sm = _mgr.Owner?.SetManager;
            if (sm == null || sm == _connected || !GodotObject.IsInstanceValid(sm)) return;
            _connected = sm;
            sm.EquipmentChanged += Refresh;
            var dodge = _mgr.Owner.Dodge;
            if (dodge != null) dodge.Dodged += OnDodged;
            Refresh();
        }

        private void Refresh()
        {
            _worn.Clear();
            if (_connected == null || !GodotObject.IsInstanceValid(_connected)) return;
            foreach (var it in _connected.Worn.Values)
                if (it?.Def != null && it.Def.Rarity == ItemRarity.Unique) _worn.Add(it.Def.Id);
        }

        private Ability Starter
        {
            get
            {
                foreach (var a in _mgr.Slots) if (a != null && a.IsStarter) return a;
                return null;
            }
        }

        private static ulong Now => Time.GetTicksMsec();

        // ─── Startattacke trifft ─────────────────────────────────────────

        /// <summary>Vor dem Schaden: erzwungener Krit (Nachtwind), Vollmond-Treffer (Mondsichel).</summary>
        public void BeforeStarterHit(ref float damage, ref bool crit, float critMultiplier)
        {
            if (!Any || Suppressed) return;
            if (_forcedCrit && Has(Nachtwind))
            {
                _forcedCrit = false;
                if (!crit) { crit = true; damage *= critMultiplier; }
            }
            if (Has(Mondsichel))
            {
                if (_fullMoon)
                {
                    _fullMoon = false;
                    damage *= 3f;
                    _mgr.Owner.Heal(_mgr.Owner.MaxHp * 0.02f);
                }
                else if (++_moonHits >= 8) { _moonHits = 0; _fullMoon = true; }
            }
        }

        /// <summary>Nach dem Schaden: Glutexplosion, Kettenblitz, Abklingzeiten, Hinrichtung.</summary>
        public void AfterStarterHit(Ability starter, EnemyBase e, float baseDamage, bool crit)
        {
            if (!Any || Suppressed || e == null) return;
            Vector2 at = e.GlobalPosition;
            Suppressed = true;
            try
            {
                if (Has(Glutfaeuste) && ++_glutHits >= 4)
                {
                    _glutHits = 0;
                    float r = 64f * _mgr.Owner.Stats.AbilityArea;
                    foreach (var o in Targeting.EnemiesInRadius(at, r))
                    {
                        starter.EffectHit(o, baseDamage * 0.8f, DamageElement.Fire);
                        starter.EffectBurn(o, 2);
                    }
                    GameWorld.AddToWorld(_mgr.Owner, AbilityEffect.Ring(at, r, ElementReactions.ElementColor(DamageElement.Fire), 0.3f));
                    ElementFx.Dissolve(_mgr.Owner, at, DamageElement.Fire, 10f, 14, 90f);
                }

                if (Has(Gewitterherz) && Now >= _chainReadyMs)
                {
                    _chainReadyMs = Now + 400;
                    Vector2 from = at;
                    var hit = new HashSet<EnemyBase> { e };
                    for (int jump = 0; jump < 2; jump++)
                    {
                        EnemyBase next = null; float best = 170f * 170f;
                        foreach (var o in Targeting.EnemiesInRadius(from, 170f))
                        {
                            if (hit.Contains(o)) continue;
                            float d = o.GlobalPosition.DistanceSquaredTo(from);
                            if (d < best) { best = d; next = o; }
                        }
                        if (next == null) break;
                        hit.Add(next);
                        GameWorld.AddToWorld(_mgr.Owner, new LightningArc { From = from, To = next.GlobalPosition });
                        starter.EffectHit(next, baseDamage * 0.4f, DamageElement.Wind);
                        from = next.GlobalPosition;
                    }
                }

                if (crit && Has(Bettlerkrone))
                    foreach (var a in _mgr.Slots)
                        if (a != null && a != starter) a.ReduceCooldown(0.3f);

                if (Has(Faehrmann) && Targeting.Valid(e) && !e.IsBoss && !e.IsElite && e.HpRatio <= 0.12f)
                {
                    e.Execute(_mgr.Owner, starter.Name);
                    GameWorld.Instance?.Experience?.AddGold(_mgr.Owner.PlayerIndex, 1);
                    ElementFx.Dissolve(_mgr.Owner, at, DamageElement.Death, 6f, 6, 40f);
                }
            }
            finally { Suppressed = false; }
        }

        // ─── Ausweichen und Getroffenwerden ──────────────────────────────

        private void OnDodged()
        {
            var owner = _mgr.Owner;
            if (owner == null || !GodotObject.IsInstanceValid(owner)) return;
            if (Has(Nachtwind))
            {
                Starter?.ResetCooldown();   // die Startattacke ist sofort wieder bereit …
                _forcedCrit = true;         // … und ihr nächster Treffer ist kritisch
            }
            if (Has(Federsohlen)) owner.Heal(owner.MaxHp * 0.03f);
            if (Has(Sprungecho) && Starter is Ability s)
            {
                // Am Absprungpunkt bleibt ein Echo, das kurz darauf im Element des Helden explodiert
                Vector2 at = owner.GlobalPosition;
                Color col = ElementReactions.ElementColor(s.Element);
                GameWorld.AddToWorld(owner, AbilityEffect.Ring(at, 26f, col, 0.6f));
                owner.GetTree().CreateTimer(0.6f, false).Timeout += () =>
                {
                    if (!GodotObject.IsInstanceValid(owner)) return;
                    float r = 95f * owner.Stats.AbilityArea;
                    Suppressed = true;
                    try { foreach (var e in Targeting.EnemiesInRadius(at, r)) s.EffectHit(e, s.EffectBaseDamage * 1.5f); }
                    finally { Suppressed = false; }
                    GameWorld.AddToWorld(owner, AbilityEffect.Ring(at, r, col, 0.35f));
                    ElementFx.Dissolve(owner, at, s.Element, 14f, 16, 110f);
                };
            }
        }

        /// <summary>Haut des Steinvaters: Getroffen → die Startattacke schlägt sofort zurück (höchstens alle 2 s).</summary>
        public void OnOwnerHit(EnemyBase attacker)
        {
            if (attacker == null || !Has(Steinvaterhaut) || Now < _counterReadyMs) return;
            var s = Starter;
            if (s == null) return;
            _counterReadyMs = Now + 2000;
            if (s.ForceTrigger())
                ElementFx.Dissolve(_mgr.Owner, _mgr.Owner.GlobalPosition + new Vector2(0, 10), DamageElement.Earth, 12f, 8, 70f);
        }

        public void Detach()
        {
            if (_connected != null && GodotObject.IsInstanceValid(_connected)) _connected.EquipmentChanged -= Refresh;
            var dodge = _mgr.Owner?.Dodge;
            if (dodge != null && GodotObject.IsInstanceValid(dodge)) dodge.Dodged -= OnDodged;
            _connected = null;
        }
    }

    /// <summary>Kurzer, gezackter Blitz zwischen zwei Punkten (Herz der Gewitterschwinge).</summary>
    public partial class LightningArc : Node2D
    {
        public Vector2 From, To;
        private float _age;
        private Vector2[] _pts;
        private static readonly Color Core = new("FCF3D9"), Glow = new("86CAF4");

        public override void _Ready()
        {
            ZIndex = 4;
            GlobalPosition = Vector2.Zero;
            int n = Mathf.Clamp((int)(From.DistanceTo(To) / 14f), 3, 12);
            _pts = new Vector2[n + 1];
            Vector2 side = (To - From).Orthogonal().Normalized();
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n;
                float j = (i == 0 || i == n) ? 0f : (float)GD.RandRange(-7, 7);
                _pts[i] = (From.Lerp(To, t) + side * j).Round();
            }
        }

        public override void _Process(double delta)
        {
            _age += (float)delta;
            if (_age >= 0.22f) { QueueFree(); return; }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float a = 1f - _age / 0.22f;
            DrawPolyline(_pts, new Color(Glow, 0.5f * a), 4f);
            DrawPolyline(_pts, new Color(Core, a), 1.5f);
        }
    }
}
