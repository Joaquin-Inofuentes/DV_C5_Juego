using UnityEngine;

namespace Redes.Views
{
    /// <summary>Transparencia de todo lo que dibuja a un soldado (agachado se ve mas tenue).</summary>
    public static class SoldierFade
    {
        public static void Apply(GameObject soldier, float alpha)
        {
            var spriteRenderers = soldier.GetComponentsInChildren<SpriteRenderer>();
            foreach (var sr in spriteRenderers)
            {
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }

            var renderers = soldier.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                if (r is SpriteRenderer) continue;
                if (r.material != null)
                {
                    Color c = r.material.color;
                    c.a = alpha;
                    r.material.color = c;
                }
            }
        }
    }
}
