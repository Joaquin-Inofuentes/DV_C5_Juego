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
    /// <summary>
    /// Mira el estado replicado y dispara los efectos: asi cada equipo los ve igual sin mandar nada por la red.
    /// Tambien dibuja la animacion de recarga, el borde rojo de dano y el clima de cada ambiente.
    /// </summary>
    public class FxDirector : MonoBehaviour
    {
        private SkyEffects _skyEffects;
        internal SkyEffects Sky => _skyEffects ?? (_skyEffects = new SkyEffects(this));

        private HordeEffects _hordeEffects;
        internal HordeEffects Monsters => _hordeEffects ?? (_hordeEffects = new HordeEffects(this));

        private SoldierEffects _soldierEffects;
        internal SoldierEffects Soldiers => _soldierEffects ?? (_soldierEffects = new SoldierEffects(this));


        internal class Seen
        {
            public NetworkPlayer Player;
            public int Shots, Health, Melee, Coins, Streak, Infected;
            public bool Reloading, Frenzy;
            public float StepAt, AuraAt, ReloadStart, FireStart;
            public Vector3 Last;
            public LineRenderer Ring, Blade, Rope;
            public int Tier;
            public float TierAt;
            public float SwingStart, SwingYaw;
        }

        internal MatchNetworkController _match;
        internal RawImage _edge;
        internal Image _storm;
        internal Text _stormText;
        internal float _hurt, _ambientAt, _poolAt, _fireworkAt;
        internal bool _ready;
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


        private void LateUpdate()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            Soldiers.Players();
            if (MatchSetup.Zombies) { Monsters.Horde(); Monsters.Ground(); Monsters.Events(); }
            Monsters.Loot();
            Sky.Screen2();
            Sky.Blizzard();
            Sky.Weather();
            _ready = true;
            if (!MatchSetup.Zombies && MatchSetup.Active != Mode.Rts && Time.time >= _labelAt)
            {
                _labelAt = Time.time + 0.25f;
                TouchSticks.Labels(_match.Phase == MatchPhase.Playing ? "32:@knife|512:@teleport" : "");
            }
        }

        internal static bool Valid(NetworkPlayer p) => p != null && p.Object != null && p.Object.IsValid && p.Health != null && p.Health.Object != null;















    }
}
