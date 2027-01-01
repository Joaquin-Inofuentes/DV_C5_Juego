using Redes.Controllers;
using Redes.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views.Screens
{
    /// <summary>Azul o rojo: dos botones enormes con su soldado.</summary>
    public class TeamScreen : IMenuScreen
    {
        public bool Opaque => true;

        public void Build(RectTransform panel, MenuController menu)
        {
            UiKit.Label(panel, "ELIGE TU EQUIPO", 40, Tall.At(new Vector2(0f, 240f), new Vector2(0f, 460f)), new Vector2(600f, 56f));
            for (int i = 0; i < 2; i++)
            {
                PlayerTeam team = i == 0 ? PlayerTeam.Blue : PlayerTeam.Red;
                bool chosen = MatchSetup.PreferredTeam == team;
                var card = UiKit.Button(panel, i == 0 ? new Color(0.1f, 0.45f, 0.95f) : new Color(0.9f, 0.18f, 0.18f),
                    Tall.At(new Vector2(i == 0 ? -220f : 220f, 0f), new Vector2(0f, i == 0 ? 200f : -200f)), new Vector2(400f, 360f), () => menu.PickTeam(team), "Team" + i);
                // El que ya estaba elegido lleva marco blanco.
                if (chosen) { var frame = card.gameObject.AddComponent<Outline>(); frame.effectColor = Color.white; frame.effectDistance = new Vector2(7f, 7f); }
                var icon = new GameObject("Icon", typeof(RawImage)).GetComponent<RawImage>();
                icon.transform.SetParent(card.transform, false);
                icon.raycastTarget = false;
                icon.texture = Resources.Load<Texture2D>("ModeIcons/team" + i);
                icon.rectTransform.sizeDelta = new Vector2(280f, 250f);
                icon.rectTransform.anchoredPosition = new Vector2(0f, 34f);
                UiKit.Label(card.transform, i == 0 ? "AZUL" : "ROJO", 46, new Vector2(0f, -136f), new Vector2(380f, 60f));
            }
        }
    }
}
