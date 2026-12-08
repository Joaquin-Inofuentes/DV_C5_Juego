using System.Collections.Generic;

namespace Redes.Combat
{
    /// <summary>
    /// Gives every destructible prop the same id on every peer. Ids come from the sorted hierarchy path,
    /// so no network spawn is needed: each peer loads the same scene and derives identical ids.
    /// </summary>
    public static class DestructibleRegistry
    {
        private static readonly List<DestructibleProp> Props = new List<DestructibleProp>();
        private static bool _sorted;

        public static void Register(DestructibleProp prop)
        {
            if (!Props.Contains(prop)) Props.Add(prop);
            _sorted = false;
        }

        public static void Unregister(DestructibleProp prop)
        {
            Props.Remove(prop);
            _sorted = false;
        }

        public static int IdOf(DestructibleProp prop)
        {
            Sort();
            return Props.IndexOf(prop);
        }

        public static DestructibleProp Find(int id)
        {
            Sort();
            return id >= 0 && id < Props.Count ? Props[id] : null;
        }

        private static void Sort()
        {
            if (_sorted) return;

            Props.Sort((a, b) => string.CompareOrdinal(a.HierarchyPath, b.HierarchyPath));
            _sorted = true;
        }
    }
}
