using System.Collections.Generic;
using UnityEngine;

namespace Redes.Combat
{
    /// <summary>
    /// Breaks a prop into real fragments of its own meshes. Triangles are grouped around random seed points
    /// (a cheap Voronoi split), so each piece keeps the original surface and materials. Meshes that cannot be
    /// read at runtime fall back to scaled-down copies of the whole object.
    /// </summary>
    public static class FractureBuilder
    {
        private const int MaxPieces = 22;
        private const int MinPiecesPerMesh = 3;
        private const float LifeSeconds = 3.2f;
        private const float OutwardSpeed = 5.5f;
        private const float UpwardSpeed = 4.5f;

        public static int Shatter(GameObject target, Vector3 impactOrigin)
        {
            MeshFilter[] filters = target.GetComponentsInChildren<MeshFilter>(false);
            if (filters.Length == 0) return 0;

            Bounds bounds = BoundsOf(target);
            float floorY = bounds.min.y;
            int perMesh = Mathf.Max(MinPiecesPerMesh, MaxPieces / filters.Length);
            int created = 0;

            foreach (MeshFilter filter in filters)
            {
                if (created >= MaxPieces) break;

                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.enabled || filter.sharedMesh == null) continue;

                created += filter.sharedMesh.isReadable
                    ? SplitMesh(filter, renderer, perMesh, bounds.center, floorY)
                    : CopyAsChunks(filter, renderer, perMesh, bounds.center, floorY);
            }
            return created;
        }

        private static int SplitMesh(MeshFilter filter, MeshRenderer renderer, int pieces, Vector3 center, float floorY)
        {
            Mesh source = filter.sharedMesh;
            Matrix4x4 toWorld = filter.transform.localToWorldMatrix;

            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            Vector2[] uvs = source.uv;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = toWorld.MultiplyPoint3x4(vertices[i]);
            Matrix4x4 normalMatrix = toWorld.inverse.transpose;
            for (int i = 0; i < normals.Length; i++) normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;

            int subMeshCount = source.subMeshCount;
            var triangles = new int[subMeshCount][];
            var allCentroids = new List<Vector3>();
            for (int sub = 0; sub < subMeshCount; sub++)
            {
                triangles[sub] = source.GetTriangles(sub);
                for (int t = 0; t < triangles[sub].Length; t += 3)
                    allCentroids.Add((vertices[triangles[sub][t]] + vertices[triangles[sub][t + 1]] + vertices[triangles[sub][t + 2]]) / 3f);
            }
            if (allCentroids.Count == 0) return 0;

            var seeds = new Vector3[Mathf.Min(pieces, allCentroids.Count)];
            for (int i = 0; i < seeds.Length; i++) seeds[i] = allCentroids[Random.Range(0, allCentroids.Count)];

            var clusterTriangles = new List<int>[seeds.Length][];
            for (int c = 0; c < seeds.Length; c++)
            {
                clusterTriangles[c] = new List<int>[subMeshCount];
                for (int sub = 0; sub < subMeshCount; sub++) clusterTriangles[c][sub] = new List<int>();
            }

            int centroidIndex = 0;
            for (int sub = 0; sub < subMeshCount; sub++)
            {
                for (int t = 0; t < triangles[sub].Length; t += 3)
                {
                    Vector3 centroid = allCentroids[centroidIndex++];
                    int best = 0;
                    float bestDistance = float.MaxValue;
                    for (int c = 0; c < seeds.Length; c++)
                    {
                        float distance = (centroid - seeds[c]).sqrMagnitude;
                        if (distance < bestDistance) { bestDistance = distance; best = c; }
                    }
                    clusterTriangles[best][sub].Add(triangles[sub][t]);
                    clusterTriangles[best][sub].Add(triangles[sub][t + 1]);
                    clusterTriangles[best][sub].Add(triangles[sub][t + 2]);
                }
            }

            int created = 0;
            for (int c = 0; c < seeds.Length; c++)
            {
                Mesh piece = BuildPiece(vertices, normals, uvs, clusterTriangles[c], out Vector3 pieceCenter);
                if (piece == null) continue;

                GameObject go = SpawnPiece(piece, renderer.sharedMaterials, pieceCenter);
                Launch(go, pieceCenter, center, floorY);
                created++;
            }
            return created;
        }

        private static Mesh BuildPiece(Vector3[] vertices, Vector3[] normals, Vector2[] uvs, List<int>[] subTriangles, out Vector3 pieceCenter)
        {
            var remap = new Dictionary<int, int>();
            var newVertices = new List<Vector3>();
            var newNormals = new List<Vector3>();
            var newUvs = new List<Vector2>();
            var newTriangles = new List<int>[subTriangles.Length];
            Vector3 sum = Vector3.zero;

            for (int sub = 0; sub < subTriangles.Length; sub++)
            {
                newTriangles[sub] = new List<int>();
                foreach (int index in subTriangles[sub])
                {
                    if (!remap.TryGetValue(index, out int mapped))
                    {
                        mapped = newVertices.Count;
                        remap[index] = mapped;
                        newVertices.Add(vertices[index]);
                        newNormals.Add(normals.Length > index ? normals[index] : Vector3.up);
                        newUvs.Add(uvs.Length > index ? uvs[index] : Vector2.zero);
                        sum += vertices[index];
                    }
                    newTriangles[sub].Add(mapped);
                }
            }

            pieceCenter = Vector3.zero;
            if (newVertices.Count == 0) return null;

            pieceCenter = sum / newVertices.Count;
            for (int i = 0; i < newVertices.Count; i++) newVertices[i] -= pieceCenter;

            var mesh = new Mesh { name = "DebrisPiece" };
            mesh.SetVertices(newVertices);
            mesh.SetNormals(newNormals);
            mesh.SetUVs(0, newUvs);
            mesh.subMeshCount = newTriangles.Length;
            for (int sub = 0; sub < newTriangles.Length; sub++) mesh.SetTriangles(newTriangles[sub], sub);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int CopyAsChunks(MeshFilter filter, MeshRenderer renderer, int pieces, Vector3 center, float floorY)
        {
            int count = Mathf.Min(pieces, 6);
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = Random.insideUnitSphere * 0.4f;
                GameObject go = SpawnPiece(filter.sharedMesh, renderer.sharedMaterials, filter.transform.position + offset);
                go.transform.rotation = Random.rotation;
                go.transform.localScale = filter.transform.lossyScale * Random.Range(0.18f, 0.32f);
                Launch(go, go.transform.position, center, floorY);
            }
            return count;
        }

        private static GameObject SpawnPiece(Mesh mesh, Material[] materials, Vector3 position)
        {
            var go = new GameObject("Fragment");
            go.transform.position = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = materials;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        private static void Launch(GameObject piece, Vector3 piecePosition, Vector3 center, float floorY)
        {
            Vector3 outward = piecePosition - center;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = Random.insideUnitSphere;
            outward.y = 0f;

            Vector3 velocity = outward.normalized * Random.Range(0.5f, 1f) * OutwardSpeed + Vector3.up * Random.Range(0.4f, 1f) * UpwardSpeed;
            Vector3 spin = Random.insideUnitSphere * 540f;
            piece.AddComponent<DebrisPiece>().Launch(velocity, spin, floorY + 0.08f, LifeSeconds + Random.Range(-0.4f, 0.6f));
        }

        private static Bounds BoundsOf(GameObject target)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(target.transform.position, Vector3.zero);
            bool first = true;
            foreach (Renderer renderer in renderers)
            {
                if (renderer is ParticleSystemRenderer) continue;
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }
    }
}
