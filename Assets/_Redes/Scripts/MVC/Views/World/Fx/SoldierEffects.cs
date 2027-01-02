using Redes.Art;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>Efectos pegados a los soldados: cuerda, golpes, recarga y rachas.</summary>
    public class SoldierEffects
    {
        private readonly FxDirector _o;

        public SoldierEffects(FxDirector owner) => _o = owner;

        private const int Seats = MatchSetup.MaxSoldiers;

        private readonly FxDirector.Seen[] _seen = new FxDirector.Seen[Seats];

        internal void Players()
        {
            for (int seat = 0; seat < Seats; seat++)
            {
                NetworkPlayer p = PlayerRegistry.BySeat(seat);
                if (!FxDirector.Valid(p))
                {
                    if (_seen[seat] != null && _seen[seat].Ring != null) _seen[seat].Ring.enabled = false;
                    if (_seen[seat] != null && _seen[seat].Blade != null) _seen[seat].Blade.enabled = false;
                    continue;
                }
                FxDirector.Seen s = _seen[seat];
                if (s == null) _seen[seat] = s = new FxDirector.Seen();
                Vector3 at = p.transform.position;
                if (s.Player != p)
                {
                    s.Player = p;
                    s.Shots = p.Shooting.ShootCount; s.Health = p.Health.CurrentHealth; s.Melee = p.MeleeCount;
                    s.Coins = p.Coins; s.Streak = p.Streak; s.Infected = p.Infected; s.Last = at;
                    Fx.Ring(at, new Color(0.5f, 0.8f, 1f), 0.8f);
                }
                bool local = p == PlayerRegistry.Local;
                Vector3 forward = p.transform.forward;

                if (p.Shooting.ShootCount != s.Shots)
                {
                    s.Shots = p.Shooting.ShootCount;
                    Weapon weapon = p.Shooting.Weapon;
                    bool heavy = weapon.Blast > 0f || weapon.Pellets > 3 || weapon.Cooldown >= 0.45f;
                    Vector3 muzzle = at + Vector3.up * 1.3f + forward * 1.1f;
                    Fx.Muzzle(muzzle, forward, heavy ? 1.6f : 1f, weapon.Color);
                    Fx.Casing(muzzle - forward * 0.6f, p.transform.right);
                    if (heavy) { s.FireStart = Time.time; if (local) CameraShake.Trigger(0.15f, 0.12f); }
                }

                int health = p.Health.CurrentHealth;
                if (health != s.Health)
                {
                    int change = health - s.Health;
                    s.Health = health;
                    if (change < 0)
                    {
                        Fx.Blood(at + Vector3.up * 1.4f, p.Health.LastHitDirection, Mathf.Clamp(-change / 15f, 0.5f, 2f), new Color(0.72f, 0f, 0.02f));
                        Fx.Text(at + Vector3.up * 3f, change.ToString(), new Color(1f, 0.35f, 0.3f), local ? 1.2f : 0.9f);
                        if (local) _o._hurt = Mathf.Min(1f, _o._hurt + 0.35f + -change / 60f);
                        if (health <= 0) { Fx.Gibs(at + Vector3.up, new Color(0.3f, 0.35f, 0.45f), 1f); Fx.Ring(at, new Color(1f, 0.15f, 0.1f), 1.4f, 0.8f); }
                    }
                    else if (change >= 8)
                    {
                        Fx.Heal(at);
                        Fx.Text(at + Vector3.up * 3f, "+" + change, new Color(0.4f, 1f, 0.5f));
                    }
                }

                if (p.MeleeCount != s.Melee)
                {
                    s.Melee = p.MeleeCount;
                    MeleeWeapon blade = MeleeWeapons.All[Mathf.Clamp(p.Melee, 0, MeleeWeapons.All.Length - 1)];
                    Fx.Slash(at, p.transform.eulerAngles.y, blade.Range, blade.Color);
                    if (local) CameraShake.Trigger(0.12f, 0.1f);
                    s.SwingStart = Time.time;
                    s.SwingYaw = p.transform.eulerAngles.y;
                }
                Swing(s, at, p.Melee);

                if (p.Coins > s.Coins && local && s.Coins >= 0) Fx.Text(at + Vector3.up * 3.6f, "+" + (p.Coins - s.Coins), new Color(1f, 0.85f, 0.2f), 0.8f);
                s.Coins = p.Coins;

                if (p.Infected != s.Infected) { s.Infected = p.Infected; if (p.Infected > 0) Fx.SpawnDust(at, 1.3f); }

                Streaks(s, p, at, local);

                Reload(s, p, at, local);

                Rope(s, p, at);

                Vector3 moved = at - s.Last;
                s.Last = at;
                moved.y = 0f;
                if (p.Health.IsAlive && moved.magnitude > Time.deltaTime * 2f && Time.time >= s.StepAt)
                {
                    s.StepAt = Time.time + 0.14f;
                    Fx.Dust(at - forward * 0.2f);
                }
                if (p.Health.IsAlive && Time.time >= s.AuraAt)
                {
                    s.AuraAt = Time.time + 0.07f;
                    if (p.Beast) { Fx.Flame(at + Random.insideUnitSphere * 0.5f + Vector3.up, 0.7f); Fx.Ring(at, new Color(1f, 0.5f, 0.05f, 0.8f), 0.8f, 0.3f); }
                    if (p.Movement.IsBoosted) Fx.Mote(at + Vector3.up * Random.value * 2f, -forward * 3f, new Color(1f, 0.9f, 0.2f, 0.8f), 0.35f, 0.3f);
                    if (p.Shooting.IsBoosted) Fx.Mote(at + Random.insideUnitSphere + Vector3.up, Vector3.up * 2f, new Color(1f, 0.25f, 0.55f, 0.8f), 0.35f, 0.4f);
                    if (p.HeldBy != 0) Fx.Ring(at, new Color(1f, 0.1f, 0.1f, 0.7f), 0.6f, 0.3f);
                    if (p.Slowed) Fx.Mote(at + Random.insideUnitSphere + Vector3.up * 0.5f, Vector3.zero, new Color(0.9f, 0.9f, 1f, 0.6f), 0.25f, 0.4f);
                }
            }
        }

        private const float SwingSeconds = 0.28f;

        /// <summary>El lazo (o la lengua) que une al zombie con quien tiene atrapado.</summary>
        internal void Rope(FxDirector.Seen s, NetworkPlayer p, Vector3 at)
        {
            int holder = p.HeldBy - 1;
            var trait = holder >= 0 && holder < Modes.Zombies.Slots ? Modes.Enemies.All[_o._match.ZombieKinds[holder]].Trait : Modes.Trait.Melee;
            bool tied = p.Health.IsAlive && (trait == Modes.Trait.Lasso || trait == Modes.Trait.Tongue);
            if (s.Rope == null)
            {
                if (!tied) return;
                s.Rope = new GameObject("Rope").AddComponent<LineRenderer>();
                s.Rope.transform.SetParent(_o.transform, false);
                s.Rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.Rope.positionCount = 12;
            }
            s.Rope.enabled = tied;
            if (!tied) return;
            s.Rope.sharedMaterial = MeshKit.Glow(trait == Modes.Trait.Lasso ? new Color(0.85f, 0.6f, 0.25f) : new Color(0.9f, 0.3f, 0.45f));
            s.Rope.widthMultiplier = 0.16f;
            Vector3 from = _o._match.ZombieSpots[holder] + Vector3.up * 1.6f, to = at + Vector3.up * 1f;
            for (int i = 0; i < 12; i++)
            {
                float k = i / 11f;
                s.Rope.SetPosition(i, Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * Mathf.Sin(Time.time * 18f) * 0.25f);
            }
        }

        /// <summary>Estela del filo: un arco que barre de un lado al otro, grueso en la punta.</summary>
        private void Swing(FxDirector.Seen s, Vector3 at, int melee)
        {
            float k = s.SwingStart > 0f ? (Time.time - s.SwingStart) / SwingSeconds : 1f;
            if (s.Blade == null)
            {
                if (k >= 1f) return;
                var line = new GameObject("Blade").AddComponent<LineRenderer>();
                line.transform.SetParent(_o.transform, false);
                line.useWorldSpace = true;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0.1f));
                line.numCapVertices = 3;
                s.Blade = line;
            }
            s.Blade.enabled = k < 1f;
            if (k >= 1f) return;
            MeleeWeapon weapon = MeleeWeapons.All[Mathf.Clamp(melee, 0, MeleeWeapons.All.Length - 1)];
            s.Blade.sharedMaterial = MeshKit.Glow(weapon.Color);
            s.Blade.widthMultiplier = 1.1f * (1f - k * 0.6f);
            float head = Mathf.Lerp(-weapon.Arc * 0.5f, weapon.Arc * 0.5f, Mathf.Clamp01(k * 1.8f));
            float tail = Mathf.Lerp(-weapon.Arc * 0.5f, weapon.Arc * 0.5f, Mathf.Clamp01(k * 1.8f - 0.8f));
            const int points = 14;
            s.Blade.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float a = (s.SwingYaw + Mathf.Lerp(tail, head, i / (points - 1f))) * Mathf.Deg2Rad;
                s.Blade.SetPosition(i, at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * weapon.Range * 0.85f + Vector3.up * 1.3f);
            }
        }

        /// <summary>Recarga: anillo que se llena sobre la cabeza, cargador que cae y destello al terminar.</summary>
        private void Reload(FxDirector.Seen s, NetworkPlayer p, Vector3 at, bool local)
        {
            bool reloading = p.Health.IsAlive && p.Ammo != null && p.Ammo.IsReloading;
            Weapon weapon = p.Shooting.Weapon;
            float pump = weapon.Cooldown >= 0.3f && s.FireStart > 0f ? (Time.time - s.FireStart) / weapon.Cooldown : 1f;
            bool show = reloading || (p.Health.IsAlive && pump < 1f);

            if (reloading != s.Reloading)
            {
                s.Reloading = reloading;
                if (reloading)
                {
                    s.ReloadStart = Time.time;
                    Fx.Chips(at + Vector3.up * 1.2f + p.transform.forward * 0.5f, new Color(0.2f, 0.22f, 0.26f), 2);
                }
                else if (p.Health.IsAlive)
                {
                    Fx.Flash(at + Vector3.up * 1.4f, new Color(0.5f, 1f, 0.6f, 0.9f), 2.6f, 0.16f);
                    Fx.Sparks(at + Vector3.up * 1.6f, new Color(0.6f, 1f, 0.7f), 8);
                }
            }

            if (s.Ring == null)
            {
                if (!show) return;
                var line = new GameObject("Reload " + p.Seat).AddComponent<LineRenderer>();
                line.transform.SetParent(_o.transform, false);
                line.sharedMaterial = MeshKit.Glow(new Color(1f, 0.85f, 0.25f));
                line.useWorldSpace = true;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.Ring = line;
            }
            s.Ring.enabled = show;
            if (!show) return;
            float progress = reloading ? Mathf.Clamp01((Time.time - s.ReloadStart) / p.Ammo.Duration) : Mathf.Clamp01(pump);
            int points = 2 + Mathf.RoundToInt(progress * 22f);
            s.Ring.positionCount = points;
            s.Ring.widthMultiplier = reloading ? 0.22f : 0.1f;
            float spin = reloading ? (Time.time - s.ReloadStart) * 540f : 0f;
            for (int i = 0; i < points; i++)
            {
                float a = (spin + progress * 360f * i / (points - 1)) * Mathf.Deg2Rad;
                s.Ring.SetPosition(i, at + new Vector3(Mathf.Sin(a) * 1.15f, 2.9f, Mathf.Cos(a) * 1.15f));
            }
        }

        /// <summary>Carteles de racha: cada quien ve los suyos; la furia la ven todos.</summary>
        private static readonly Color[] TierColors = { new Color(0.4f, 1f, 0.5f), new Color(0.3f, 0.85f, 1f), new Color(1f, 0.8f, 0.15f), new Color(1f, 0.25f, 0.55f) };

        /// <summary>Nivel de racha (cada cinco bajas sin morir): aviso, fuegos y estela mientras dura.</summary>
        private void SpreeFx(FxDirector.Seen s, NetworkPlayer p, Vector3 at, bool local)
        {
            int tier = p.SpreeTier;
            if (tier > s.Tier && _o._ready)
            {
                Color color = TierColors[tier - 1];
                Fx.Text(at + Vector3.up * 6f, "x" + tier * Redes.Balance.StreakRules.Every + " >>", color, 1.5f, 1.8f);
                Fx.Ring(at, color, 2f + tier * 0.5f, 0.8f);
                Fx.Firework(at + Vector3.up * 4f);
                if (local) UiSounds.Spree();
            }
            s.Tier = tier;
            if (tier > 0 && p.Health.IsAlive && Time.time >= s.TierAt)
            {
                s.TierAt = Time.time + 0.12f - tier * 0.02f;
                Color color = TierColors[tier - 1];
                color.a = 0.85f;
                Fx.Mote(at + Random.insideUnitSphere * 0.7f + Vector3.up * 0.6f, Vector3.up * (1.5f + tier * 0.6f), color, 0.22f + tier * 0.05f, 0.45f);
            }
        }

        private void Streaks(FxDirector.Seen s, NetworkPlayer p, Vector3 at, bool local)
        {
            int streak = p.Streak;
            bool frenzy = p.InFrenzy;
            if (frenzy && !s.Frenzy && _o._ready)
            {
                Fx.Text(at + Vector3.up * 5.5f, "!!!", new Color(1f, 0.2f, 0.9f), 2.6f, 2f);
                Fx.Explosion(at, 2.5f);
                if (local) CameraShake.Trigger(0.8f, 0.5f);
            }
            s.Frenzy = frenzy;
            if (frenzy) Fx.Mote(at + Random.insideUnitSphere + Vector3.up, Vector3.up * 3f, Color.HSVToRGB(Random.value, 1f, 1f), 0.5f, 0.4f);
            SpreeFx(s, p, at, local);
            if (streak == s.Streak) return;
            if (local && _o._ready)
            {
                if (streak > s.Streak)
                {
                    if (streak % 10 == 0)
                    {
                        Fx.Text(at + Vector3.up * 5f, "x" + streak + "!", new Color(1f, 0.85f, 0.15f), 1.9f, 2f);
                        Fx.Ring(at, new Color(1f, 0.85f, 0.15f), 2.2f, 0.9f);
                        Fx.Firework(at + Vector3.up * 4f);
                    }
                    else if (streak >= 2 && streak <= 5) Fx.Text(at + Vector3.up * 4.5f, "x" + streak, new Color(1f, 0.55f, 0.1f), 1.3f + streak * 0.12f, 1.1f);
                    else if (streak > 5) Fx.Text(at + Vector3.up * 4.5f, "x" + streak, new Color(1f, 0.55f, 0.1f), 1.4f, 0.7f);
                }
            }
            s.Streak = streak;
        }
    }
}
