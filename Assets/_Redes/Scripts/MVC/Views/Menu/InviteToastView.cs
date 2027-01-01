using Redes.Controllers;
using Redes.Social;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>MVC view de las invitaciones que llegan: hasta 3 avisos chicos arriba a la derecha, sin bloquear nada.</summary>
    public class InviteToastView : MonoBehaviour
    {
        private class Card
        {
            public GameObject Root;
            public Text Title, Sub;
            public RectTransform Bar;
            public GameObject Yes, No;
            public string Host;
        }

        private SocialController _social;
        private readonly Card[] _cards = new Card[SocialRules.ToastMax];
        private Text _notice;

        public static void Create(Transform parent, SocialController social)
        {
            var go = new GameObject("Toasts", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<InviteToastView>();
            view._social = social;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            OrientedScaler.Add(scaler, new Vector2(600f, 1100f));
            for (int i = 0; i < view._cards.Length; i++) view._cards[i] = view.Build(i);
            view._notice = UiKit.Label(go.transform, "", 24, new Vector2(0f, -205f), new Vector2(800f, 40f), UiKit.Soft);
        }

        private Card Build(int index)
        {
            var card = new Card();
            var box = UiKit.Box(transform, new Color(0.1f, 0.14f, 0.24f, 0.97f), Vector2.zero, new Vector2(350f, 118f), "Invite");
            var rect = box.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-12f, -12f - index * 126f);
            box.raycastTarget = true;
            card.Root = box.gameObject;
            card.Title = UiKit.Label(box.transform, "", 19, new Vector2(0f, 38f), new Vector2(336f, 28f));
            card.Sub = UiKit.Label(box.transform, "", 16, new Vector2(0f, 14f), new Vector2(336f, 22f), UiKit.Soft);
            card.Yes = UiKit.TextButton(box.transform, "ACEPTAR", true, new Vector2(-85f, -24f), new Vector2(160f, 46f), 20, () => _social.Accept(card.Host)).gameObject;
            card.No = UiKit.TextButton(box.transform, "RECHAZAR", false, new Vector2(85f, -24f), new Vector2(160f, 46f), 20, () => _social.Reject(card.Host)).gameObject;
            card.Bar = UiKit.Box(box.transform, UiKit.Accent, new Vector2(0f, -55f), new Vector2(340f, 6f)).rectTransform;
            card.Root.SetActive(false);
            return card;
        }

        private void Update()
        {
            double now = _social.Now;
            var list = _social.Inbox.Visible;
            for (int i = 0; i < _cards.Length; i++)
            {
                Card card = _cards[i];
                bool on = i < list.Count;
                if (card.Root.activeSelf != on) card.Root.SetActive(on);
                if (!on) continue;
                Incoming inv = list[i];
                card.Host = inv.HostId;
                card.Title.text = inv.HostName + " te invita a su sala";
                card.Sub.text = inv.Accepted ? "Entrando…" : $"{inv.Players}/{inv.Max} jugadores  ·  {Mathf.CeilToInt((float)inv.TimeLeft(now))} s";
                card.Yes.SetActive(!inv.Accepted);
                card.No.SetActive(!inv.Accepted);
                card.Bar.sizeDelta = new Vector2(inv.Accepted ? 0f : 340f * (float)(inv.TimeLeft(now) / SocialRules.InviteTtl), 6f);
            }
            _notice.text = now - _social.NoticeAt < 3.5 ? _social.Notice : "";
        }
    }
}
