using UnityEngine;

namespace Redes.Maps
{
    /// <summary>Las puertas por las que entra la horda: lugares fijos del mapa, que se dibujan y se pueden vigilar.</summary>
    public static class Entrances
    {
        public const int Doors = 8;

        /// <summary>Donde van las tablas de una puerta (un poco hacia adentro) y hacia donde mira.</summary>
        public static Vector3 Boards(Vector3 door, out Vector3 inward)
        {
            inward = MapDefs.Center(MapDefs.Active) - door;
            inward.y = 0f;
            inward = inward.normalized;
            return door + inward * 1.5f;
        }

        /// <summary>Puertas en los lados del rectangulo que encierra las apariciones, nunca encima de ellas.</summary>
        private static Vector3[] Around(Vector3[] spawns)
        {
            var box = new Bounds(spawns[0], Vector3.zero);
            foreach (Vector3 p in spawns) box.Encapsulate(p);
            Vector3 c = box.center, e = box.extents + new Vector3(2f, 0f, 2f);
            c.y = 0f;
            return new[]
            {
                c + new Vector3(-e.x, 0f, 0f), c + new Vector3(e.x, 0f, 0f), c + new Vector3(0f, 0f, e.z), c + new Vector3(0f, 0f, -e.z),
                c + new Vector3(-e.x / 2f, 0f, e.z), c + new Vector3(e.x / 2f, 0f, -e.z)
            };
        }

        /// <summary>Posiciones relativas al centro, sobre el borde: dos por los costados y dos arriba y abajo.</summary>
        public static Vector3[] Of(MapId id)
        {
            // La ciudad es una escena de arte con otra forma: sus entradas son las esquinas donde se aparece.
            var spawner = id == MapId.City ? Object.FindAnyObjectByType<Redes.Photon.PlayerSpawner>() : null;
            if (spawner != null) return Around(spawner.Points());
            Vector3 center = MapDefs.Center(id);
            float x = MapDefs.HalfX - 1.3f, z = MapDefs.HalfZ - 1.3f;
            var points = new[]
            {
                new Vector3(-x, 0f, -7f), new Vector3(-x, 0f, 7f), new Vector3(x, 0f, -7f), new Vector3(x, 0f, 7f),
                new Vector3(-8f, 0f, z), new Vector3(8f, 0f, z), new Vector3(-8f, 0f, -z), new Vector3(8f, 0f, -z)
            };
            for (int i = 0; i < points.Length; i++) points[i] += center;
            return points;
        }
    }
}
