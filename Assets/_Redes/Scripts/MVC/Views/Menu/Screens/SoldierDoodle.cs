using Redes.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views.Screens
{
    /// <summary>Animacion 2D de espera: un soldado dibujado con cajas que camina y dispara.</summary>
    public class SoldierDoodle : MonoBehaviour
    {
        private const float Track = 300f, Speed = 90f;

        private RectTransform _body, _legA, _legB, _flash, _shot;
        private float _time;

        public static void Add(Transform parent, Vector2 position)
        {
            var root = new GameObject("Doodle", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchoredPosition = position;
            UiKit.Box(root, new Color(1f, 1f, 1f, 0.18f), new Vector2(0f, -84f), new Vector2(Track * 2f + 120f, 6f));
            root.gameObject.AddComponent<SoldierDoodle>().Build(root);
        }

        private void Build(RectTransform root)
        {
            Color team = Hues.Of(Hues.Saved), skin = new Color(1f, 0.8f, 0.65f), dark = new Color(0.3f, 0.32f, 0.5f);
            _body = new GameObject("Soldier", typeof(RectTransform)).GetComponent<RectTransform>();
            _body.SetParent(root, false);
            _legA = Leg(_body, team, dark, -10f);
            _legB = Leg(_body, team, dark, 10f);
            UiKit.Box(_body, new Color(0.55f, 0.75f, 0.65f), new Vector2(0f, 0f), new Vector2(50f, 56f));   // torso
            UiKit.Box(_body, new Color(0.7f, 0.55f, 0.4f), new Vector2(-32f, 2f), new Vector2(18f, 40f));    // mochila
            UiKit.Box(_body, skin, new Vector2(2f, 46f), new Vector2(40f, 36f));                             // cabeza
            UiKit.Box(_body, dark, new Vector2(14f, 46f), new Vector2(7f, 9f));                              // ojo
            UiKit.Box(_body, team, new Vector2(0f, 68f), new Vector2(54f, 18f));                             // casco
            UiKit.Box(_body, team, new Vector2(-4f, 20f), new Vector2(24f, 20f));                            // hombro
            UiKit.Box(_body, skin, new Vector2(20f, 6f), new Vector2(36f, 13f));                             // brazo
            UiKit.Box(_body, dark, new Vector2(50f, 8f), new Vector2(56f, 16f));                             // arma
            _flash = UiKit.Box(_body, new Color(1f, 0.85f, 0.25f), new Vector2(86f, 8f), new Vector2(20f, 24f)).rectTransform;
            _shot = UiKit.Box(_body, new Color(1f, 0.9f, 0.45f), new Vector2(100f, 8f), new Vector2(22f, 6f)).rectTransform;
        }

        private static RectTransform Leg(RectTransform body, Color cloth, Color boot, float x)
        {
            var leg = new GameObject("Leg", typeof(RectTransform)).GetComponent<RectTransform>();
            leg.SetParent(body, false);
            leg.anchoredPosition = new Vector2(x, -26f);   // la cadera: gira desde aca
            UiKit.Box(leg, cloth, new Vector2(0f, -22f), new Vector2(18f, 46f));
            UiKit.Box(leg, boot, new Vector2(5f, -50f), new Vector2(30f, 14f));
            return leg;
        }

        private void Update()
        {
            _time += Time.unscaledDeltaTime;
            float way = Mathf.PingPong(_time * Speed, Track * 2f);
            float facing = Mathf.Repeat(_time * Speed, Track * 4f) < Track * 2f ? 1f : -1f;
            _body.anchoredPosition = new Vector2(way - Track, Mathf.Abs(Mathf.Sin(_time * 9f)) * 6f);
            _body.localScale = new Vector3(facing, 1f, 1f);
            float swing = Mathf.Sin(_time * 9f) * 32f;
            _legA.localRotation = Quaternion.Euler(0f, 0f, swing);
            _legB.localRotation = Quaternion.Euler(0f, 0f, -swing);
            float shot = Mathf.Repeat(_time, 0.45f);
            _flash.gameObject.SetActive(shot < 0.08f);
            _shot.anchoredPosition = new Vector2(100f + shot * 420f, 8f);
        }
    }
}
