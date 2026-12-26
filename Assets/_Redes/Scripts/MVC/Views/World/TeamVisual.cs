using UnityEngine;
using Redes.Core;

namespace Redes.Views
{
    /// <summary>Paints a player in its team color: model tint plus a ring on the ground, so teams read at a glance.</summary>
    public class TeamVisual : MonoBehaviour
    {
        private const float RingHeight = 0.6f;
        private const float RingSize = 1.9f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Sprite _ringSprite;

        private SpriteRenderer _ring;
        private MaterialPropertyBlock _block;

        public static Color ColorOf(PlayerTeam team)
        {
            switch (team)
            {
                case PlayerTeam.Red: return new Color(1f, 0.12f, 0.1f);
                case PlayerTeam.Blue: return new Color(0.25f, 0.5f, 1f);
                default: return Color.white;
            }
        }

        private static readonly Color[] Seats =
        {
            new Color(0.25f, 0.5f, 1f), new Color(1f, 0.12f, 0.1f), new Color(0.2f, 0.9f, 0.3f), new Color(1f, 0.85f, 0.1f),
            new Color(0.95f, 0.3f, 0.95f), new Color(0.1f, 0.9f, 0.95f), new Color(1f, 0.55f, 0.1f), new Color(0.75f, 0.75f, 0.8f)
        };

        public void Apply(PlayerTeam team) => Apply(team, 0);

        public void Apply(PlayerTeam team, int seat)
        {
            Color color = team == PlayerTeam.None ? Seats[Mathf.Abs(seat) % Seats.Length] : ColorOf(team);
            Tint(color);
            ShowRing(color);
        }

        private void Tint(Color color)
        {
            _block ??= new MaterialPropertyBlock();
            Color tint = Color.Lerp(Color.white, color, 0.95f);
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is SpriteRenderer || renderer is ParticleSystemRenderer || renderer == _ring) continue;

                renderer.GetPropertyBlock(_block);
                _block.SetColor(ColorId, tint);
                _block.SetColor(BaseColorId, tint);
                renderer.SetPropertyBlock(_block);
            }
        }

        private void ShowRing(Color color)
        {
            if (_ringSprite == null) return;

            if (_ring == null)
            {
                var go = new GameObject("TeamRing");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, RingHeight, 0f);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _ring = go.AddComponent<SpriteRenderer>();
                _ring.sprite = _ringSprite;
            }

            float scale = RingSize / _ringSprite.bounds.size.x;
            _ring.transform.localScale = new Vector3(scale, scale, 1f);
            _ring.color = new Color(color.r, color.g, color.b, 0.9f);
        }
    }
}
