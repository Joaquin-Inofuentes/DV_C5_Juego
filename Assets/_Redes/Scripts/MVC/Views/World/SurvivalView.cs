using System.Collections.Generic;
using Fusion;
using Redes.Core;
using Redes.Modes;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>
    /// Lo que solo ven los supervivientes: su equipo, la tienda de los momentos de calma, el orden del codigo, la
    /// ceguera, la paralisis y la oscuridad. Todo con iconos y numeros. Tambien pone los botones tactiles.
    /// </summary>
    public class SurvivalView : MonoBehaviour
    {
        private const float BlindSeconds = 3f, StunSeconds = 2f;
        private MatchNetworkController _match;
        private ChipRow _gear, _store, _code;
        private Image _blind, _status, _ring;
        private RawImage _dark;
        private float _next;
        private readonly List<Chip> _chips = new List<Chip>();
        private static Texture2D _hole;
        private static Sprite _blot;
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Green = new Color(0.35f, 1f, 0.55f), Red = new Color(1f, 0.45f, 0.4f), Dim = new Color(0.6f, 0.6f, 0.65f), Violet = new Color(0.82f, 0.65f, 1f);

        public void Bind(MatchNetworkController match)
        {
            _match = match;
            var canvas = new GameObject("Survival HUD", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            OrientedScaler.Add(scaler, new Vector2(720f, 1280f));

            _dark = new GameObject("Dark", typeof(RawImage)).GetComponent<RawImage>();
            _dark.transform.SetParent(canvas.transform, false);
            _dark.texture = Hole();
            _dark.raycastTarget = false;
            _dark.enabled = false;

            // Encandilado: una mancha espesa que casi no deja ver.
            _blind = Full(canvas.transform, "Blind");
            _blind.sprite = Blot();
            _blind.enabled = false;

            _status = Icons.Make(canvas.transform, Icon.Eye, Color.white, 110f);
            _status.rectTransform.anchoredPosition = new Vector2(0f, 110f);
            _ring = new GameObject("Ring", typeof(Image)).GetComponent<Image>();
            _ring.transform.SetParent(_status.transform, false);
            _ring.sprite = Icons.Of(Icon.Coin);
            _ring.type = Image.Type.Filled;
            _ring.fillMethod = Image.FillMethod.Radial360;
            _ring.raycastTarget = false;
            _ring.rectTransform.sizeDelta = new Vector2(150f, 150f);
            _status.enabled = _ring.enabled = false;

            _gear = ChipRow.Make(canvas.transform, "Gear", 34f, new Vector2(0f, 1f), new Vector2(14f, -100f));
            _code = ChipRow.Make(canvas.transform, "Code", 40f, new Vector2(0.5f, 1f), new Vector2(0f, -96f));
            _store = ChipRow.Make(canvas.transform, "Store", 64f, new Vector2(0.5f, 0.5f), new Vector2(0f, -170f));
        }

        private static Image Full(Transform parent, string name)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Manchones de tinta: tapan casi todo y dejan apenas unos resquicios.</summary>
        private static Sprite Blot()
        {
            if (_blot != null) return _blot;
            const int n = 128;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float noise = Mathf.PerlinNoise(x * 0.06f, y * 0.06f);
                    pixels[y * n + x] = new Color32(40, 12, 62, (byte)(noise > 0.34f ? 250 : 215));
                }
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply();
            return _blot = Sprite.Create(texture, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Negro con un agujero suave en el centro.</summary>
        private static Texture2D Hole()
        {
            if (_hole != null) return _hole;
            const int n = 128;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f, y - n / 2f).magnitude / (n / 2f);
                    pixels[y * n + x] = new Color32(0, 0, 4, (byte)(Mathf.Clamp01((d - 0.14f) / 0.2f) * 238f));
                }
            _hole = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            _hole.SetPixels32(pixels);
            _hole.Apply();
            return _hole;
        }

        private void LateUpdate()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            NetworkPlayer me = PlayerRegistry.Local;
            bool playing = _match.Phase == MatchPhase.Playing && me != null && me.Object != null && me.Object.IsValid;

            bool dark = playing && _match.Rule == (int)Rule.Fog && !SplitScreen.Split && Camera.main != null;
            _dark.enabled = dark;
            if (dark)
            {
                var rect = _dark.rectTransform;
                rect.anchorMin = rect.anchorMax = Camera.main.WorldToViewportPoint(me.transform.position + Vector3.up);
                float side = Mathf.Max(((RectTransform)rect.parent).rect.width, ((RectTransform)rect.parent).rect.height) * 2.6f;
                rect.sizeDelta = new Vector2(side, side);
                rect.anchoredPosition = Vector2.zero;
            }
            Status(playing && !SplitScreen.Split ? me : null);

            bool touch = TouchSticks.Active;
            _gear.Place(new Vector2(0f, 1f), new Vector2(14f, touch ? -175f : -100f));
            _store.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, touch ? 150f : -170f));
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.15f;
            _gear.gameObject.SetActive(playing);
            _store.gameObject.SetActive(playing);
            _code.gameObject.SetActive(playing);
            if (!playing) return;
            if (me.Infected > 0) { Infected(me); return; }
            Gear(me);
            Store(me, touch);
            Code();
            Buttons(me);
        }

        /// <summary>Encandilado o paralizado: el icono grande y un aro que se vacia con el tiempo que falta.</summary>
        private void Status(NetworkPlayer me)
        {
            bool blind = me != null && me.Blinded, stunned = me != null && me.Stunned;
            _blind.enabled = blind;
            _status.enabled = _ring.enabled = blind || stunned;
            if (!blind && !stunned) return;
            TickTimer timer = stunned ? me.StunTimer : me.BlindTimer;
            _status.sprite = Icons.Of(stunned ? Icon.Bolt : Icon.Eye);
            _status.color = _ring.color = stunned ? new Color(0.4f, 0.9f, 1f) : Violet;
            _ring.fillAmount = Mathf.Clamp01((timer.RemainingTime(me.Runner) ?? 0f) / (stunned ? StunSeconds : BlindSeconds));
        }

        private void Gear(NetworkPlayer me)
        {
            _chips.Clear();
            _chips.Add(new Chip(Icon.Coin, me.Coins.ToString(), Gold));
            var item = (Item)me.Carried;
            if (item != Item.None) _chips.Add(new Chip(Of(item)));
            if (me.Traps > 0) _chips.Add(new Chip(Icon.Trap, me.Traps.ToString()));
            if (me.Mines > 0) _chips.Add(new Chip(Icon.Mine, me.Mines.ToString()));
            if (me.Turrets > 0) _chips.Add(new Chip(Icon.Turret, me.Turrets.ToString()));
            if (me.Downs > 0) _chips.Add(new Chip(Icon.Heart, me.Downs + "/" + Survivor.MaxDowns, Red));
            if (me.Carrying) _chips.Add(new Chip(Icon.Can, "", Gold));
            if (_match.Rule > 0) _chips.Add(new Chip(Of((Rule)_match.Rule), "", Violet));
            _gear.Show(_chips);
        }

        private static Icon Of(Item item) => item == Item.Medkit ? Icon.Medkit : item == Item.Pills ? Icon.Pill : item == Item.Adrenaline ? Icon.Syringe : Icon.Heart;

        private static Icon Of(Rule rule) => rule == Rule.Frenzy ? Icon.Bolt : rule == Rule.Hardened ? Icon.Skull : rule == Rule.Fog ? Icon.Moon : rule == Rule.Scarce ? Icon.Drop : Icon.Soldier;

        private bool Inside(NetworkPlayer me) => Zombies.InStore(_match.Refuge, _match.RefugeSpot, me.transform.position);

        /// <summary>En la calma: botiquin, torreta y mina, cada uno con su precio (y su tecla en PC).</summary>
        private void Store(NetworkPlayer me, bool touch)
        {
            _chips.Clear();
            if (_match.Refuge && me.HeldBy == 0)
            {
                if (!Inside(me)) _chips.Add(new Chip(Icon.House, "!", Green));
                else if (!touch)
                {
                    Offer(me, Good.Medkit, Icon.Medkit, "1");
                    Offer(me, Good.Turret, Icon.Turret, "2");
                    Offer(me, Good.Mine, Icon.Mine, "3");
                    _chips.Add(new Chip(Icon.Check, "5", me.Ready ? Green : Color.white));
                }
            }
            _store.Show(_chips);
        }

        private void Offer(NetworkPlayer me, Good good, Icon icon, string key)
        {
            bool full = Shop.Full(me, good);
            _chips.Add(new Chip(icon, "[" + key + "] " + (full ? "✓" : Shop.Price(good).ToString()), full || me.Coins < Shop.Price(good) ? Dim : Color.white));
        }

        private void Code()
        {
            _chips.Clear();
            if (MatchSetup.Active == Mode.Campaign && Campaign.At(_match.Level).Goal == Goal.Code)
                for (int k = 0; k < 4; k++)
                    _chips.Add(k < _match.PuzzleStep ? new Chip(Icon.Check, "", Green) : new Chip(Icon.Target, "", GroundView.CodeColors[ChapterMechanics.CodeColor(_match.PuzzleSeed, k)]));
            _code.Show(_chips);
        }

        private void Infected(NetworkPlayer me)
        {
            bool ready = me.AbilityTimer.ExpiredOrNotRunning(me.Runner);
            _chips.Clear();
            _chips.Add(new Chip(Icon.Skull, Enemies.All[me.Infected].Name, Red));
            _chips.Add(new Chip(Icon.Bolt, TouchSticks.Active ? "" : "CLIC", ready ? Green : Dim));
            _gear.Show(_chips);
            _store.gameObject.SetActive(false);
            _code.gameObject.SetActive(false);
            TouchSticks.Labels("");
        }

        private void Buttons(NetworkPlayer me)
        {
            string knife = "32:@knife|512:@teleport";
            TouchSticks.Shopping = Inside(me);
            if (Inside(me))
            {
                TouchSticks.Labels($"1:@medkit {Shop.Price(Good.Medkit)}|2:@turret {Shop.Price(Good.Turret)}|4:@mine {Shop.Price(Good.Mine)}|256:@check|{knife}");
                return;
            }
            var item = (Item)me.Carried;
            string spec = item == Item.None ? "" : $"8:@{Of(item).ToString().ToLowerInvariant()}|";
            if (me.Mines > 0) spec += $"16:@mine {me.Mines}|";
            else if (me.Traps > 0) spec += $"16:@trap {me.Traps}|";
            if (me.Turrets > 0) spec += $"128:@turret {me.Turrets}|";
            TouchSticks.Labels(spec + knife + "|64:@target" + (_match.Refuge ? "|256:@check" : ""));
        }

        private void OnDestroy()
        {
            TouchSticks.Shopping = false;
            TouchSticks.Labels("");
        }
    }
}
