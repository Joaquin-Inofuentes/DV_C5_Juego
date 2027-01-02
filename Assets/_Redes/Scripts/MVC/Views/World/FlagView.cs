using Redes.Art;
using System.Collections.Generic;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>
    /// Todo lo que hace que las banderas se vean: bases marcadas con un faro, adonde entregar, flechas a lo que esta
    /// fuera de pantalla, el estado de las dos arriba y el festejo (o la alarma) cuando algo pasa. Con sonido.
    /// </summary>
    public class FlagView : MonoBehaviour
    {
        private static readonly Color[] Team = { new Color(0.25f, 0.6f, 1f), new Color(1f, 0.28f, 0.2f) };
        private static readonly Color Gold = new Color(1f, 0.82f, 0.2f);

        private MatchNetworkController _match;
        private readonly Vector3[] _bases = new Vector3[2];
        private readonly Transform[] _beams = new Transform[2], _flagBeams = new Transform[2];
        private Transform _deliver;
        private ChipRow _state;
        private Image _flash, _banner, _bannerPlate;
        private float _bannerAt = -10f, _flashAt = -10f, _spark;
        private Color _flashColor;
        private readonly Image[] _arrows = new Image[3];
        private readonly Image[] _arrowIcons = new Image[3];
        private readonly List<Chip> _chips = new List<Chip>();
        private Canvas _canvas;
        private static readonly Dictionary<FlagMoment, AudioClip[]> Clips = new Dictionary<FlagMoment, AudioClip[]>();

        public void Bind(MatchNetworkController match)
        {
            _match = match;
            Modes.Objectives.FindBases(_bases);
            for (int f = 0; f < 2; f++) { Base(f); _flagBeams[f] = Beam("Flag Beam " + f, Team[f], 0.16f, 7f); }
            _deliver = new MeshKit().Box(new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 1.3f, 0.7f), Color.white)
                .Box(new Vector3(0f, 0.05f, 0f), new Vector3(1.7f, 0.4f, 0.5f), Color.white).Box(new Vector3(0f, -0.35f, 0f), new Vector3(1f, 0.4f, 0.5f), Color.white)
                .Box(new Vector3(0f, -0.72f, 0f), new Vector3(0.4f, 0.35f, 0.5f), Color.white)
                .Build("Deliver", transform, MeshKit.Glow(Gold)).transform;
            Hud();
            GameBus.On<FlagChanged>(OnFlag);
        }

        private void OnDestroy() => GameBus.Off<FlagChanged>(OnFlag);

        /// <summary>La base: un disco del color, un aro de postes y un faro alto que se ve desde lejos.</summary>
        private void Base(int f)
        {
            var kit = new MeshKit().Cylinder(new Vector3(0f, 0.03f, 0f), 2.6f, 0.04f, Team[f], 24);
            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.PI / 5f;
                kit.Box(new Vector3(Mathf.Cos(a) * 2.75f, 0.35f, Mathf.Sin(a) * 2.75f), new Vector3(0.28f, 0.7f, 0.28f), Color.white);
            }
            kit.Build("Flag Base " + f, transform, MeshKit.Glow(Team[f] * 0.75f)).transform.position = new Vector3(_bases[f].x, 0f, _bases[f].z);
            _beams[f] = Beam("Base Beam " + f, Team[f], 0.28f, 11f);
            _beams[f].position = new Vector3(_bases[f].x, 0f, _bases[f].z);
        }

        private Transform Beam(string name, Color color, float radius, float height) =>
            new MeshKit().Cylinder(Vector3.zero, radius, height, Color.white, 8).Build(name, transform, MeshKit.Glow(color)).transform;

        private void Hud()
        {
            _canvas = new GameObject("Flags HUD", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            _canvas.transform.SetParent(transform, false);
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 7;
            var scaler = _canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            scaler.matchWidthOrHeight = 0.5f;
            OrientedScaler.Add(scaler, new Vector2(600f, 1060f));

            _flash = new GameObject("Flash", typeof(Image)).GetComponent<Image>();
            _flash.transform.SetParent(_canvas.transform, false);
            _flash.rectTransform.anchorMin = Vector2.zero;
            _flash.rectTransform.anchorMax = Vector2.one;
            _flash.rectTransform.offsetMin = _flash.rectTransform.offsetMax = Vector2.zero;
            _flash.raycastTarget = false;
            _flash.enabled = false;

            for (int i = 0; i < _arrows.Length; i++)
            {
                _arrows[i] = Icons.Make(_canvas.transform, Icon.Up, Color.white, 40f);
                _arrowIcons[i] = Icons.Make(_canvas.transform, Icon.Flag, Color.white, 34f);
                _arrows[i].enabled = _arrowIcons[i].enabled = false;
            }
            _state = ChipRow.Make(_canvas.transform, "State", 40f, new Vector2(0.5f, 1f), new Vector2(0f, -8f));
            _bannerPlate = Icons.Make(_canvas.transform, Icon.Coin, new Color(0f, 0f, 0f, 0.6f), 64f);
            _banner = Icons.Make(_canvas.transform, Icon.Flag, Color.white, 44f);
            foreach (RectTransform mark in new[] { _bannerPlate.rectTransform, _banner.rectTransform })
            {
                mark.anchorMin = mark.anchorMax = new Vector2(0.5f, 0f);   // abajo de todo y al centro: no tapa la pelea
                mark.anchoredPosition = new Vector2(0f, 112f);
            }
            _banner.enabled = _bannerPlate.enabled = false;
        }

        /// <summary>Lo que paso, en grande: icono, destello, particulas, sonido y vibracion.</summary>
        private void OnFlag(FlagChanged e)
        {
            int f = e.Flag;
            bool good = e.Moment == FlagMoment.Captured || e.Moment == FlagMoment.Returned ? (e.Moment == FlagMoment.Captured ? !e.Ours : e.Ours) : !e.Ours;
            Vector3 at = e.Moment == FlagMoment.Captured ? _bases[1 - f] : _match.FlagSpots[f];
            int amount = e.Moment == FlagMoment.Captured ? 60 : 24;
            Fx.Sparks(at + Vector3.up, Team[f], amount);
            Fx.Sparks(at + Vector3.up * 2f, good ? Gold : Color.white, amount / 2);
            Fx.Ring(at, Team[f], e.Moment == FlagMoment.Captured ? 5f : 3f, 0.7f);
            if (e.Moment == FlagMoment.Captured)
                for (int k = 0; k < 40; k++)
                    Fx.Mote(at + Vector3.up * 0.5f, new Vector3(Random.Range(-4f, 4f), Random.Range(5f, 11f), Random.Range(-4f, 4f)), k % 2 == 0 ? Gold : Team[1 - f], 0.35f, 1.1f);

            _banner.sprite = Icons.Of(e.Moment == FlagMoment.Captured ? (good ? Icon.Star : Icon.Skull) : e.Moment == FlagMoment.Returned ? Icon.House : e.Moment == FlagMoment.Dropped ? Icon.Down : e.Mine ? Icon.Hand : Icon.Flag);
            _banner.color = e.Mine ? Gold : Team[f];
            _bannerAt = Time.unscaledTime;
            if (e.Moment == FlagMoment.Captured || e.Ours || e.Mine)
            {
                _flashColor = good ? (e.Mine ? Gold : new Color(0.3f, 1f, 0.5f)) : new Color(1f, 0.15f, 0.1f);
                _flashAt = Time.unscaledTime;
                Photon.TouchSticks.Vibrate(e.Moment == FlagMoment.Captured ? 220 : 90);
            }
            Sfx.Play(Clip(e.Moment, good), 0.5f, own: true);
        }

        /// <summary>Notas suaves hechas en el momento: suben cuando es bueno para uno, bajan cuando es malo.</summary>
        private static AudioClip Clip(FlagMoment moment, bool good)
        {
            if (!Clips.TryGetValue(moment, out AudioClip[] pair)) Clips[moment] = pair = new AudioClip[2];
            int side = good ? 0 : 1;
            if (pair[side] != null) return pair[side];
            float[] notes = moment == FlagMoment.Captured ? (good ? new[] { 523f, 659f, 784f, 1047f } : new[] { 392f, 311f, 262f, 196f })
                : moment == FlagMoment.Taken ? (good ? new[] { 587f, 880f } : new[] { 440f, 415f, 440f, 415f })
                : moment == FlagMoment.Returned ? (good ? new[] { 494f, 740f } : new[] { 370f, 294f })
                : good ? new[] { 660f, 494f } : new[] { 330f, 247f };
            const int rate = 22050;
            int each = rate / 8, tail = rate / 5;
            var samples = new float[each * notes.Length + tail];
            for (int n = 0; n < notes.Length; n++)
                for (int i = 0; i < each + tail && n * each + i < samples.Length; i++)
                {
                    float t = i / (float)rate, envelope = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 11f);
                    samples[n * each + i] += (Mathf.Sin(2f * Mathf.PI * notes[n] * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * notes[n] * t)) * envelope * 0.32f;
                }
            var clip = AudioClip.Create("flag " + moment, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return pair[side] = clip;
        }

        private void LateUpdate()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            bool playing = _match.Phase == MatchPhase.Playing;
            _canvas.enabled = playing && !CinematicView.Busy;
            var me = PlayerRegistry.Local;
            bool known = me != null && me.Object != null && me.Object.IsValid;
            int mine = known && me.Team == PlayerTeam.Red ? 1 : 0;

            for (int f = 0; f < 2; f++)
            {
                float pulse = 1f + 0.35f * Mathf.Sin(Time.time * 4f + f * 3f);
                _beams[f].localScale = new Vector3(pulse, 1f, pulse);
                Vector3 spot = _match.FlagSpots[f];
                bool away = _match.FlagCarriers[f] > 0 || (spot - _bases[f]).sqrMagnitude > 0.5f;
                _flagBeams[f].gameObject.SetActive(away && spot != Vector3.zero);
                var carrier = _match.FlagCarriers[f] > 0 ? PlayerRegistry.BySeat(_match.FlagCarriers[f] - 1) : null;
                Vector3 at = carrier != null ? carrier.transform.position : spot;
                _flagBeams[f].position = new Vector3(at.x, 0f, at.z);
                // Quien la lleva deja una estela de su color: se lo ve desde cualquier lado.
                if (carrier != null && Time.time >= _spark) { Fx.Sparks(at + Vector3.up * 2.4f, Team[f], 4); Fx.Ring(at, Team[f], 1.6f, 0.35f); }
                else if (away && carrier == null && Time.time >= _spark) Fx.Ring(at, Team[f], 2.4f, 0.5f);   // tirada en el piso
            }
            if (Time.time >= _spark) _spark = Time.time + 0.18f;

            int carrying = known && _match.FlagCarriers[1 - mine] == me.Seat + 1 ? 1 - mine : -1;
            _deliver.gameObject.SetActive(playing && carrying >= 0);
            if (carrying >= 0)
            {
                _deliver.position = _bases[mine] + Vector3.up * (4.2f + Mathf.Sin(Time.time * 6f) * 0.5f);
                _deliver.Rotate(0f, 120f * Time.deltaTime, 0f);
            }

            State(mine, carrying);
            Banner();
            // Flechas: a la bandera enemiga (o a la base si la llevo) y a la propia cuando la sacaron.
            if (!known || SplitScreen.Split) { for (int i = 0; i < _arrows.Length; i++) _arrows[i].enabled = _arrowIcons[i].enabled = false; return; }
            if (carrying >= 0) Arrow(0, _bases[mine], Gold, Icon.House, true);
            else Arrow(0, _match.FlagSpots[1 - mine], Team[1 - mine], Icon.Flag, true);
            bool stolen = _match.FlagCarriers[mine] > 0 || (_match.FlagSpots[mine] - _bases[mine]).sqrMagnitude > 0.5f;
            Arrow(1, _match.FlagSpots[mine], Team[mine], _match.FlagCarriers[mine] > 0 ? Icon.Skull : Icon.Down, stolen);
            Arrow(2, _bases[mine], Team[mine], Icon.House, false);
        }

        /// <summary>Arriba: las dos banderas y donde esta cada una (en casa, en manos de alguien o en el piso).</summary>
        private void State(int mine, int carrying)
        {
            _chips.Clear();
            for (int k = 0; k < 2; k++)
            {
                int f = k == 0 ? mine : 1 - mine;
                Icon where = _match.FlagCarriers[f] > 0 ? Icon.Hand : (_match.FlagSpots[f] - _bases[f]).sqrMagnitude > 0.5f ? Icon.Down : Icon.House;
                _chips.Add(new Chip(Icon.Flag, "", Team[f]));
                _chips.Add(new Chip(where, "", carrying == f ? Gold : Color.white));
            }
            _state.Show(_chips);
        }

        private void Banner()
        {
            float since = Time.unscaledTime - _bannerAt;
            bool show = since < 1.8f;
            _banner.enabled = _bannerPlate.enabled = show;
            if (show)
            {
                float pop = since < 0.18f ? Mathf.Lerp(1.5f, 1f, since / 0.18f) : 1f + 0.06f * Mathf.Sin(since * 14f);
                _banner.rectTransform.localScale = _bannerPlate.rectTransform.localScale = Vector3.one * pop;
            }
            float flash = Time.unscaledTime - _flashAt;
            _flash.enabled = flash < 0.5f;
            if (_flash.enabled) { Color c = _flashColor; c.a = 0.18f * (1f - flash * 2f); _flash.color = c; }
        }

        private void Arrow(int i, Vector3 target, Color color, Icon icon, bool wanted)
        {
            var camera = Camera.main;
            if (!wanted || camera == null) { _arrows[i].enabled = _arrowIcons[i].enabled = false; return; }
            Vector3 view = camera.WorldToViewportPoint(target + Vector3.up);
            bool outside = view.z < 0f || view.x < 0.04f || view.x > 0.96f || view.y < 0.06f || view.y > 0.94f;
            _arrows[i].enabled = _arrowIcons[i].enabled = outside;
            if (!outside) return;
            Vector2 way = new Vector2(view.x - 0.5f, view.y - 0.5f) * (view.z < 0f ? -1f : 1f);
            var size = ((RectTransform)_canvas.transform).rect.size;
            var flat = new Vector2(way.x * size.x, way.y * size.y);
            Vector2 half = size / 2f - new Vector2(46f, 60f);
            float k = Mathf.Min(half.x / Mathf.Max(1f, Mathf.Abs(flat.x)), half.y / Mathf.Max(1f, Mathf.Abs(flat.y)));
            Vector2 at = flat * k;
            _arrows[i].color = _arrowIcons[i].color = color;
            _arrows[i].rectTransform.anchoredPosition = at;
            _arrows[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(flat.y, flat.x) * Mathf.Rad2Deg - 90f);
            _arrowIcons[i].sprite = Icons.Of(icon);
            _arrowIcons[i].rectTransform.anchoredPosition = at - flat.normalized * 38f;
        }
    }
}
