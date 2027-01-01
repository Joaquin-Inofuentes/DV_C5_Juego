using Redes.Controllers;
using Redes.Social;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views.Screens
{
    /// <summary>
    /// La sala de quien la creo: quienes estan adentro y a quienes se puede invitar. Se arma una vez y despues solo
    /// cambia los textos, para que ningun toque se pierda.
    /// </summary>
    public class RoomScreen : IMenuScreen
    {
        private const int InsideRows = 7, Rows = 5;

        public bool Opaque => true;

        public void Build(RectTransform panel, MenuController menu)
        {
            var live = new GameObject("RoomLive", typeof(RectTransform)).AddComponent<Live>();
            live.transform.SetParent(panel, false);
            live.Build();
            UiKit.Primary(panel, "SIGUIENTE", menu.Next);
        }

        private class Live : MonoBehaviour
        {
            private Text _title, _insideHead, _outsideHead, _empty, _all, _pageText;
            private readonly Text[] _inside = new Text[InsideRows];
            private readonly GameObject[] _rows = new GameObject[Rows], _invite = new GameObject[Rows];
            private readonly Text[] _name = new Text[Rows], _state = new Text[Rows];
            private readonly string[] _ids = new string[Rows];
            private GameObject _allButton, _pager;
            private float _next;
            private int _page;

            public void Build()
            {
                Transform t = transform;
                bool tall = Tall.Now;
                _title = UiKit.Label(t, "TU SALA", 34, new Vector2(0f, tall ? 490f : 258f), new Vector2(tall ? 600f : 940f, 44f));
                UiKit.Box(t, new Color(0.11f, 0.15f, 0.24f), tall ? new Vector2(0f, 315f) : new Vector2(-300f, 25f), tall ? new Vector2(600f, 280f) : new Vector2(360f, 400f));
                _insideHead = UiKit.Label(t, "", 21, tall ? new Vector2(0f, 425f) : new Vector2(-300f, 200f), new Vector2(340f, 30f), UiKit.Soft);
                for (int i = 0; i < InsideRows; i++) _inside[i] = UiKit.Label(t, "", 22, tall ? new Vector2(i % 2 == 0 ? -148f : 148f, 370f - i / 2 * 48f) : new Vector2(-300f, 152f - i * 46f), new Vector2(tall ? 290f : 330f, 40f));
                UiKit.Box(t, new Color(0.11f, 0.15f, 0.24f), tall ? new Vector2(0f, -120f) : new Vector2(190f, 25f), tall ? new Vector2(590f, 550f) : new Vector2(580f, 400f));
                _outsideHead = UiKit.Label(t, "", 21, new Vector2(tall ? 0f : 190f, tall ? 130f : 200f), new Vector2(540f, 30f), UiKit.Soft);
                _empty = UiKit.Label(t, "", 20, new Vector2(tall ? 0f : 190f, tall ? -60f : 60f), new Vector2(520f, 80f));
                for (int i = 0; i < Rows; i++)
                {
                    int row = i;
                    var box = UiKit.Box(t, UiKit.Card, new Vector2(tall ? 0f : 190f, (tall ? 70f : 145f) - i * (tall ? 66f : 56f)), new Vector2(556f, 50f));
                    _rows[i] = box.gameObject;
                    _name[i] = UiKit.Label(box.transform, "", 19, new Vector2(-165f, 0f), new Vector2(210f, 44f));
                    _state[i] = UiKit.Label(box.transform, "", 16, new Vector2(30f, 0f), new Vector2(200f, 44f), UiKit.Soft);
                    _invite[i] = UiKit.TextButton(box.transform, "INVITAR", true, new Vector2(203f, 0f), new Vector2(134f, 42f), 19, () => SocialController.Instance.Invite(_ids[row])).gameObject;
                }
                var all = UiKit.TextButton(t, "", false, new Vector2(tall ? -50f : 190f, tall ? -340f : -145f), new Vector2(330f, 52f), 22, () => SocialController.Instance.InviteAll());
                _allButton = all.gameObject;
                _all = all.GetComponentInChildren<Text>();
                var pager = UiKit.TextButton(t, ">", false, new Vector2(tall ? 200f : 435f, tall ? -340f : -145f), new Vector2(64f, 52f), 28, () => { _page++; _next = 0f; });
                _pager = pager.gameObject;
                _pageText = pager.GetComponentInChildren<Text>();
                Refresh();
            }

            private void Update() { if (Time.unscaledTime >= _next) Refresh(); }

            private void Refresh()
            {
                _next = Time.unscaledTime + 0.25f;
                SocialController social = SocialController.Instance;
                if (social?.Host == null) return;
                HostInvites host = social.Host;
                double now = social.Now;
                var inside = social.Presence.Inside(host.Room.Session, now).FindAll(p => p.Id != social.Me);
                _title.text = $"TU SALA  ·  {host.Room.Players}/{host.Room.Max}";
                _insideHead.text = $"EN LA SALA ({inside.Count + 1})";
                _inside[0].text = Core.PlayerName.Current + "  (tú)";
                for (int i = 1; i < InsideRows; i++) _inside[i].text = i - 1 < inside.Count ? inside[i - 1].Name : "";

                var list = social.Presence.Candidates(social.Me, now);
                list.Sort((a, b) => string.CompareOrdinal(a.Name + a.Id, b.Name + b.Id));   // que las filas no salten
                int pages = Mathf.Max(1, (list.Count + Rows - 1) / Rows);
                _page %= pages;
                _outsideHead.text = $"DISPONIBLES ({list.Count})";
                _empty.text = list.Count > 0 ? "" : social.Connected ? "No hay nadie más esperando ahora.\nApenas entre alguien, aparece aquí." : "Conectando…";
                for (int i = 0; i < Rows; i++)
                {
                    bool on = _page * Rows + i < list.Count;
                    if (_rows[i].activeSelf != on) _rows[i].SetActive(on);
                    if (!on) continue;
                    PlayerPresence p = list[_page * Rows + i];
                    _ids[i] = p.Id;
                    _name[i].text = p.Name;
                    InviteRecord record = host.Of(p.Id);
                    _state[i].text = InviteText.Of(record, now);
                    bool can = host.CanInvite(p.Id, now);
                    _invite[i].GetComponent<Button>().interactable = can;
                    _invite[i].SetActive(record == null || (record.State != InviteState.Pending && record.State != InviteState.Sending && record.State != InviteState.Accepted));
                    _invite[i].GetComponentInChildren<Text>().text = can ? "INVITAR" : $"{Mathf.CeilToInt((float)host.Cooldown(p.Id, now))} s";
                }
                double wait = host.BulkWait(now);
                _all.text = wait > 0 ? $"INVITAR A TODOS ({Mathf.CeilToInt((float)wait)} s)" : "INVITAR A TODOS";
                _allButton.GetComponent<Button>().interactable = wait <= 0 && list.Count > 0;
                _pager.SetActive(pages > 1);
                _pageText.text = ">";
            }
        }
    }
}
