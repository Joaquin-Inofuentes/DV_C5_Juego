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
    /// <summary>
    /// Mira el estado replicado y dispara los efectos: asi cada equipo los ve igual sin mandar nada por la red.
    /// Tambien dibuja la animacion de recarga, el borde rojo de dano y el clima de cada ambiente.
    /// </summary>
    public class FxDirector : MonoBehaviour
    {
        private const int Seats = MatchSetup.MaxSoldiers;

        private class Seen
        {
            public NetworkPlayer Player;
            public int Shots, Health, Melee, Coins, Streak, Round, Infected;
            public bool Reloading, Frenzy;
            public float StepAt, AuraAt, ReloadStart, FireStart;
            public Vector3 Last;
            public LineRenderer Ring, Blade, Rope;
            public int Tier;
            public float TierAt;
            public float SwingStart, SwingYaw;
        }

        private readonly Seen[] _seen = new Seen[Seats];
        private readonly int[] _kinds = new int[Zombies.Slots], _health = new int[Zombies.Slots];
        private readonly Vector3[] _spots = new Vector3[Zombies.Slots];
        private readonly int[] _pools = new int[Zombies.Pools], _pickups = new int[Pickups.Slots];
        private readonly Vector3[] _poolSpots = new Vector3[Zombies.Pools];
        private MatchNetworkController _match;
        private RawImage _edge;
        private Image _storm;
        private Text _stormText;
        private float _hurt, _ambientAt, _poolAt, _fireworkAt;
        private int _mission = -1, _wave = -1;
        private bool _ready;
        private float _labelAt;

        public void Bind(MatchNetworkController match)
        {
            _match = match;
            var canvas = new GameObject("Fx Screen", typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 3;
            _edge = new GameObject("Edge", typeof(RawImage)).GetComponent<RawImage>();
            _edge.transform.SetParent(canvas.transform, false);
            _edge.rectTransform.anchorMin = Vector2.zero;
            _edge.rectTransform.anchorMax = Vector2.one;
            _edge.rectTransform.offsetMin = _edge.rectTransform.offsetMax = Vector2.zero;
            _edge.raycastTarget = false;
            _edge.enabled = false;

            const int n = 64;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude;
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01((d - 0.65f) / 0.7f) * 255f));
                }
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _edge.texture = texture;

            _storm = new GameObject("Storm", typeof(Image)).GetComponent<Image>();
            _storm.transform.SetParent(canvas.transform, false);
            _storm.rectTransform.anchorMin = Vector2.zero;
            _storm.rectTransform.anchorMax = Vector2.one;
            _storm.rectTransform.offsetMin = _storm.rectTransform.offsetMax = Vector2.zero;
            _storm.raycastTarget = false;
            _storm.enabled = false;
            _stormText = new GameObject("Storm text", typeof(Text)).GetComponent<Text>();
            _stormText.transform.SetParent(canvas.transform, false);
            _stormText.rectTransform.anchorMin = _stormText.rectTransform.anchorMax = new Vector2(0.5f, 0.78f);
            _stormText.rectTransform.sizeDelta = new Vector2(900f, 60f);
            _stormText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _stormText.fontSize = 34;
            _stormText.fontStyle = FontStyle.Bold;
            _stormText.alignment = TextAnchor.MiddleCenter;
            _stormText.color = new Color(0.85f, 0.95f, 1f);
            _stormText.gameObject.AddComponent<Outline>().effectColor = new Color(0.05f, 0.1f, 0.3f);
            _stormText.raycastTarget = false;
            _stormText.enabled = false;
        }

        /// <summary>La ventisca: aviso, velo gris azulado y copos que cruzan hacia donde empuja.</summary>
        private void Blizzard()
        {
            MapDirector map = MapDirector.Instance;
            float side = 0f;
            bool warning = false;
            float strength = map != null && _match.Phase == MatchPhase.Playing ? map.Storm(out side, out warning) : 0f;
            _storm.enabled = strength > 0.01f;
            if (_storm.enabled) _storm.color = new Color(0.4f, 0.5f, 0.7f, 0.34f * strength);
            bool show = warning || strength > 0f;
            _stormText.enabled = show && (!warning || Mathf.Repeat(Time.time, 0.5f) < 0.35f);
            if (show) _stormText.text = side > 0f ? (warning ? "SE VIENE LA VENTISCA  >>>" : "VENTISCA  >>>") : (warning ? "<<<  SE VIENE LA VENTISCA" : "<<<  VENTISCA");
            NetworkPlayer me = PlayerRegistry.Local;
            if (strength <= 0f || me == null) return;
            for (int i = 0; i < Mathf.CeilToInt(strength * 4f); i++)
            {
                Vector3 from = me.transform.position + new Vector3(Random.Range(-16f, 16f) - side * 6f, Random.Range(0.5f, 4f), Random.Range(-9f, 12f));
                Fx.Mote(from, new Vector3(side * Random.Range(13f, 20f), -1f, 0f), Color.white, Random.Range(0.22f, 0.5f), 0.9f);
            }
        }

        private void LateUpdate()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            Players();
            if (MatchSetup.Zombies) { Horde(); Ground(); Events(); }
            Loot();
            Screen2();
            Blizzard();
            Weather();
            _ready = true;
            if (!MatchSetup.Zombies && MatchSetup.Active != Mode.Rts && Time.time >= _labelAt)
            {
                _labelAt = Time.time + 0.25f;
                TouchSticks.Labels(_match.Phase == MatchPhase.Playing ? "32:@knife|512:@teleport" : "");
            }
        }

        private static bool Valid(NetworkPlayer p) => p != null && p.Object != null && p.Object.IsValid && p.Health != null && p.Health.Object != null;

        private void Players()
        {
            for (int seat = 0; seat < Seats; seat++)
            {
                NetworkPlayer p = PlayerRegistry.BySeat(seat);
                if (!Valid(p))
                {
                    if (_seen[seat] != null && _seen[seat].Ring != null) _seen[seat].Ring.enabled = false;
                    if (_seen[seat] != null && _seen[seat].Blade != null) _seen[seat].Blade.enabled = false;
                    continue;
                }
                Seen s = _seen[seat];
                if (s == null) _seen[seat] = s = new Seen();
                Vector3 at = p.transform.position;
                if (s.Player != p)
                {
                    s.Player = p;
                    s.Shots = p.Shooting.ShootCount; s.Health = p.Health.CurrentHealth; s.Melee = p.MeleeCount;
                    s.Coins = p.Coins; s.Streak = p.Streak; s.Round = p.PickedRound; s.Infected = p.Infected; s.Last = at;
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
                        if (local) _hurt = Mathf.Min(1f, _hurt + 0.35f + -change / 60f);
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

                if (p.Coins > s.Coins && local && s.Coins >= 0) Fx.Text(at + Vector3.up * 3.6f, "+" + (p.Coins - s.Coins) + " $", new Color(1f, 0.85f, 0.2f), 0.8f);
                s.Coins = p.Coins;

                if (p.PickedRound != s.Round) { s.Round = p.PickedRound; if (_ready) Fx.Sparkle(at, new Color(0.8f, 0.55f, 1f)); }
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
        private void Rope(Seen s, NetworkPlayer p, Vector3 at)
        {
            int holder = p.HeldBy - 1;
            var trait = holder >= 0 && holder < Modes.Zombies.Slots ? Modes.Enemies.All[_match.ZombieKinds[holder]].Trait : Modes.Trait.Melee;
            bool tied = p.Health.IsAlive && (trait == Modes.Trait.Lasso || trait == Modes.Trait.Tongue);
            if (s.Rope == null)
            {
                if (!tied) return;
                s.Rope = new GameObject("Rope").AddComponent<LineRenderer>();
                s.Rope.transform.SetParent(transform, false);
                s.Rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.Rope.positionCount = 12;
            }
            s.Rope.enabled = tied;
            if (!tied) return;
            s.Rope.sharedMaterial = MeshKit.Glow(trait == Modes.Trait.Lasso ? new Color(0.85f, 0.6f, 0.25f) : new Color(0.9f, 0.3f, 0.45f));
            s.Rope.widthMultiplier = 0.16f;
            Vector3 from = _match.ZombieSpots[holder] + Vector3.up * 1.6f, to = at + Vector3.up * 1f;
            for (int i = 0; i < 12; i++)
            {
                float k = i / 11f;
                s.Rope.SetPosition(i, Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * Mathf.Sin(Time.time * 18f) * 0.25f);
            }
        }

        /// <summary>Estela del filo: un arco que barre de un lado al otro, grueso en la punta.</summary>
        private void Swing(Seen s, Vector3 at, int melee)
        {
            float k = s.SwingStart > 0f ? (Time.time - s.SwingStart) / SwingSeconds : 1f;
            if (s.Blade == null)
            {
                if (k >= 1f) return;
                var line = new GameObject("Blade").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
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
        private void Reload(Seen s, NetworkPlayer p, Vector3 at, bool local)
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
                    Fx.Text(at + Vector3.up * 3.3f, "RECARGA", new Color(1f, 0.85f, 0.3f), local ? 1.8f : 1.1f, p.Ammo.Duration + 0.15f);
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
                line.transform.SetParent(transform, false);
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
        private void SpreeFx(Seen s, NetworkPlayer p, Vector3 at, bool local)
        {
            int tier = p.SpreeTier;
            if (tier > s.Tier && _ready)
            {
                Color color = TierColors[tier - 1];
                Fx.Text(at + Vector3.up * 6f, "RACHA x" + tier * Redes.Balance.StreakRules.Every + " · +" + Mathf.RoundToInt(tier * Redes.Balance.StreakRules.SpeedPerTier * 100f) + "% VELOCIDAD Y CADENCIA", color, 1.5f, 1.8f);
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

        private void Streaks(Seen s, NetworkPlayer p, Vector3 at, bool local)
        {
            int streak = p.Streak;
            bool frenzy = p.InFrenzy;
            if (frenzy && !s.Frenzy && _ready)
            {
                Fx.Text(at + Vector3.up * 5.5f, "¡FRENESÍ!", new Color(1f, 0.2f, 0.9f), 2.6f, 2f);
                Fx.Explosion(at, 2.5f);
                if (local) CameraShake.Trigger(0.8f, 0.5f);
            }
            s.Frenzy = frenzy;
            if (frenzy) Fx.Mote(at + Random.insideUnitSphere + Vector3.up, Vector3.up * 3f, Color.HSVToRGB(Random.value, 1f, 1f), 0.5f, 0.4f);
            SpreeFx(s, p, at, local);
            if (streak == s.Streak) return;
            if (local && _ready)
            {
                if (streak > s.Streak)
                {
                    string[] names = { "BAJA DOBLE", "BAJA TRIPLE", "BAJA CUÁDRUPLE", "PENTA BAJA" };
                    if (streak % 10 == 0)
                    {
                        Fx.Text(at + Vector3.up * 5f, "LOGRO: " + streak + " SEGUIDAS", new Color(1f, 0.85f, 0.15f), 1.9f, 2f);
                        Fx.Ring(at, new Color(1f, 0.85f, 0.15f), 2.2f, 0.9f);
                        Fx.Firework(at + Vector3.up * 4f);
                    }
                    else if (streak >= 2 && streak <= 5) Fx.Text(at + Vector3.up * 4.5f, names[streak - 2], new Color(1f, 0.55f, 0.1f), 1.3f + streak * 0.12f, 1.1f);
                    else if (streak > 5) Fx.Text(at + Vector3.up * 4.5f, "x" + streak, new Color(1f, 0.55f, 0.1f), 1.4f, 0.7f);
                }
                else if (streak == 0 && s.Streak >= 3) Fx.Text(at + Vector3.up * 4.5f, "RACHA PERDIDA (" + s.Streak + ")", new Color(0.75f, 0.75f, 0.8f), 1f, 1.1f);
            }
            s.Streak = streak;
        }

        private void Horde()
        {
            for (int i = 0; i < Zombies.Slots; i++)
            {
                int kind = _match.ZombieKinds[i], health = _match.ZombieHealth[i];
                Vector3 at = _match.ZombieSpots[i];
                int before = _kinds[i];
                if (kind != before)
                {
                    if (before > 0 && before < Enemies.Count && _ready) Death(Enemies.All[before], _spots[i]);
                    if (kind > 0 && kind < Enemies.Count && _ready)
                    {
                        Enemy born = Enemies.All[kind];
                        Fx.SpawnDust(at, born.Size);
                        if (born.Boss)
                        {
                            Fx.Text(at + Vector3.up * 5f, born.Name, new Color(1f, 0.25f, 0.2f), 2.2f, 2.5f);
                            Fx.Ring(at, new Color(1f, 0.1f, 0.1f), 3f, 1.2f);
                            CameraShake.Trigger(0.8f, 0.4f);
                        }
                    }
                }
                else if (kind > 0 && health < _health[i])
                {
                    Enemy e = Enemies.All[kind];
                    Vector3 chest = at + Vector3.up * 1.7f * e.Size;
                    Fx.Chips(chest, e.Skin, 3);
                    Fx.Flash(chest, new Color(1f, 1f, 1f, 0.8f), 1.2f * e.Size, 0.08f);
                    Fx.Sparks(chest, new Color(1f, 0.95f, 0.6f), 4);
                    Fx.Blood(chest, Random.insideUnitSphere, 0.5f, e.Skin);
                    Fx.Text(chest + Vector3.up + Random.insideUnitSphere * 0.5f, (_health[i] - health).ToString(), _health[i] - health >= 40 ? new Color(1f, 0.8f, 0.2f) : Color.white, _health[i] - health >= 40 ? 1.2f : 0.8f, 0.6f);
                    if (e.Trait == Trait.Armored) Fx.Sparks(chest, new Color(1f, 0.9f, 0.55f), 5);
                }
                else if (kind > 0 && health > _health[i]) Fx.Sparkle(at, new Color(0.3f, 1f, 0.7f), 5);
                _kinds[i] = kind;
                _health[i] = health;
                _spots[i] = at;
            }
        }

        private static void Death(Enemy e, Vector3 at)
        {
            Vector3 chest = at + Vector3.up * 1.4f * e.Size;
            Fx.Gibs(chest, e.Skin, e.Size);
            Fx.Gibs(chest + Vector3.up * 0.4f, e.Skin * 0.7f, e.Size * 0.8f);
            Fx.Blood(chest, Vector3.up, 1.6f, new Color(0.45f, 0.02f, 0.03f));
            Fx.Ring(at, new Color(e.Skin.r, e.Skin.g, e.Skin.b, 0.8f), 1.1f * e.Size, 0.45f);
            Fx.Flash(chest, new Color(1f, 0.95f, 0.8f), 2.2f * e.Size, 0.12f);
            Fx.Puff(chest, new Color(e.Skin.r, e.Skin.g, e.Skin.b, 0.55f), 1.5f * e.Size, 0.7f);
            switch (e.Trait)
            {
                case Trait.Bloat:
                    Fx.Blood(chest, Vector3.up, 3f, new Color(0.45f, 0.7f, 0.1f));
                    for (int i = 0; i < 8; i++) Fx.Puff(chest + Random.insideUnitSphere * 2f, new Color(0.5f, 0.75f, 0.15f, 0.7f), 1.4f, 1.2f);
                    break;
                case Trait.Bomber: Fx.Explosion(at, 3f); break;
                case Trait.Burn: for (int i = 0; i < 10; i++) Fx.Flame(at + Random.insideUnitSphere, 0.9f); break;
                case Trait.Blink: Fx.Sparkle(at, new Color(0.4f, 0.6f, 1f)); break;
            }
            if (!e.Boss) return;
            Fx.Explosion(at, 5f);
            for (int i = 0; i < 6; i++) Fx.Firework(chest + Random.insideUnitSphere * 4f);
            CameraShake.Trigger(1f, 0.8f);
        }

        /// <summary>Lo que hay en el piso respira: burbujas, llamas, avisos.</summary>
        private void Ground()
        {
            bool beat = Time.time >= _poolAt;
            if (beat) _poolAt = Time.time + 0.09f;
            for (int i = 0; i < Zombies.Pools; i++)
            {
                int kind = _match.PoolKinds[i];
                Vector3 at = _match.PoolSpots[i];
                if (kind != _pools[i])
                {
                    var old = (PoolKind)_pools[i];
                    if (_ready && old == PoolKind.Warning) Fx.Explosion(_poolSpots[i], 2.4f);
                    if (_ready && (kind == (int)PoolKind.Flames || kind == (int)PoolKind.Fire)) { Fx.Flash(at + Vector3.up, new Color(1f, 0.6f, 0.2f), 6f, 0.2f); Fx.Sparks(at + Vector3.up, new Color(1f, 0.7f, 0.2f), 20); }
                    _pools[i] = kind;
                }
                _poolSpots[i] = at;
                if (kind == 0 || !beat) continue;
                float radius = Zombies.PoolRadius((PoolKind)kind);
                Vector2 c = Random.insideUnitCircle * radius;
                Vector3 p = at + new Vector3(c.x, 0.2f, c.y);
                switch ((PoolKind)kind)
                {
                    case PoolKind.Acid: Fx.Bubble(p, new Color(0.6f, 0.95f, 0.15f)); break;
                    case PoolKind.Fire:
                    case PoolKind.Flames: Fx.Flame(p, 0.8f); Fx.Flame(at + new Vector3(-c.x, 0.2f, -c.y), 0.6f); break;
                    case PoolKind.Warning: if (Random.value < 0.35f) Fx.Ring(at, new Color(1f, 0.2f, 0.1f, 0.6f), radius * 0.55f, 0.3f); break;
                    case PoolKind.Lure: if (Random.value < 0.4f) Fx.Ring(at, new Color(0.7f, 0.35f, 1f, 0.8f), 1f, 0.6f); Fx.Mote(p, Vector3.up * 3f, new Color(0.8f, 0.5f, 1f), 0.3f, 0.4f); break;
                    case PoolKind.Web: Fx.Mote(p, Vector3.zero, new Color(0.9f, 0.9f, 0.95f, 0.4f), 0.3f, 0.8f); break;
                }
            }
        }

        private void Events()
        {
            if (_match.MissionDone != _mission)
            {
                if (_mission >= 0 && _match.MissionDone > _mission && PlayerRegistry.Local != null)
                {
                    Vector3 at = PlayerRegistry.Local.transform.position;
                    Fx.Sparkle(at, new Color(0.3f, 0.9f, 1f), 40);
                    Fx.Text(at + Vector3.up * 4.5f, "¡OBJETIVO!", new Color(0.4f, 0.9f, 1f), 1.5f, 1.3f);
                }
                _mission = _match.MissionDone;
            }
            if (MatchSetup.Active == Mode.Survival && _match.Wave != _wave)
            {
                if (_ready && PlayerRegistry.Local != null) Fx.Text(PlayerRegistry.Local.transform.position + Vector3.up * 4.5f, "OLEADA " + _match.Wave, new Color(1f, 0.8f, 0.2f), 2f, 1.8f);
                _wave = _match.Wave;
            }
            if (_match.Refuge && PlayerRegistry.Local != null && Random.value < 0.35f)
            {
                Vector2 c = Random.insideUnitCircle * Zombies.RefugeRadius;
                Fx.Mote(_match.RefugeSpot + new Vector3(c.x, 0.2f, c.y), Vector3.up * 1.5f, new Color(0.35f, 1f, 0.55f, 0.8f), 0.3f, 1.2f);
            }
        }

        private void Loot()
        {
            for (int i = 0; i < Pickups.Slots; i++)
            {
                int kind = _match.PickupKinds[i];
                if (kind == _pickups[i]) continue;
                Vector3 at = _match.PickupSpots[i];
                if (_ready && kind == 0) Fx.Sparkle(at, Pickups.ColorOf((PickupKind)_pickups[i]));
                else if (_ready) { Fx.Ring(at, Pickups.ColorOf((PickupKind)kind), 0.8f); Fx.Flash(at + Vector3.up, Pickups.ColorOf((PickupKind)kind), 2.5f, 0.2f); }
                _pickups[i] = kind;
            }
        }

        private void Screen2()
        {
            NetworkPlayer me = PlayerRegistry.Local;
            _hurt = Mathf.Max(0f, _hurt - Time.deltaTime / 0.6f);
            float low = Valid(me) && me.Health.IsAlive && me.Health.CurrentHealth < 30 ? 0.3f + Mathf.Sin(Time.time * 6f) * 0.15f : 0f;
            float alpha = SplitScreen.Split ? 0f : Mathf.Max(_hurt * _hurt, low);
            _edge.enabled = alpha > 0.01f;
            if (_edge.enabled) _edge.color = new Color(0.75f, 0.02f, 0.02f, alpha);

            if (_match.Phase != MatchPhase.Finished || Time.time < _fireworkAt || me == null) return;
            _fireworkAt = Time.time + 0.35f;
            Fx.Firework(me.transform.position + new Vector3(Random.Range(-8f, 8f), Random.Range(3f, 6f), Random.Range(-4f, 6f)));
        }

        /// <summary>Cada ambiente tiene su aire: hojas, brasas, luciernagas, goteras.</summary>
        private void Weather()
        {
            if (Time.time < _ambientAt || PlayerRegistry.Local == null) return;
            _ambientAt = Time.time + 0.12f;
            Vector3 at = PlayerRegistry.Local.transform.position + new Vector3(Random.Range(-13f, 13f), Random.Range(0.5f, 5f), Random.Range(-7f, 11f));
            int map = (int)MapDefs.Active;
            string theme = MapCatalog.Is(map) ? MapCatalog.Theme(map).Name : MapDefs.Name(map);
            switch (theme)
            {
                case "CEMENTERIO": Fx.Mote(at, Random.insideUnitSphere * 0.5f, new Color(0.7f, 1f, 0.4f, 0.8f), 0.18f, 2.2f); break;
                case "BOSQUE": Fx.Mote(at + Vector3.up * 3f, new Vector3(1f, -1.4f, 0f), new Color(0.6f, 0.75f, 0.2f, 0.9f), 0.22f, 2.5f); break;
                case "CLOACAS": Fx.Mote(at + Vector3.up * 3f, Vector3.down * 6f, new Color(0.5f, 0.8f, 0.7f, 0.7f), 0.12f, 0.8f); break;
                case "REFINERÍA":
                case "FUNDICIÓN": Fx.Mote(at, new Vector3(0.6f, 1.6f, 0f), new Color(1f, 0.55f, 0.15f, 0.9f), 0.14f, 1.8f); break;
                case "FÁBRICA": Fx.Puff(at, new Color(0.6f, 0.6f, 0.62f, 0.18f), 1.2f, 2f); break;
                case "HOSPITAL":
                case "LAB LÁSER": Fx.Mote(at, Vector3.up * 0.3f, new Color(0.6f, 0.95f, 1f, 0.5f), 0.12f, 1.8f); break;
                case "NEVADA":
                case "LAGO HELADO": Fx.Mote(at + Vector3.up * 3f, new Vector3(0.8f, -1.8f, 0f), new Color(1f, 1f, 1f, 0.9f), 0.14f, 2.4f); break;
                default: Fx.Mote(at, new Vector3(0.5f, 0.1f, 0f), new Color(0.85f, 0.8f, 0.7f, 0.3f), 0.16f, 2f); break;
            }
        }
    }
}
