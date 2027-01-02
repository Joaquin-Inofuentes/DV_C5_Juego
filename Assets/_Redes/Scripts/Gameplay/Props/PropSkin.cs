using Redes.Art;
using System.Collections.Generic;
using Redes.Maps;
using UnityEngine;

namespace Redes.Props
{
    /// <summary>
    /// La forma y la animacion de un destruible (la vista en MVC). Las reglas (vida, si tapa el paso, cuantos hay)
    /// viven en el modelo (MapProp) y las aplica el controlador (MapDirector): un mod solo cambia como se ve y se mueve.
    /// </summary>
    public abstract class PropSkin
    {
        /// <summary>Que destruible viste.</summary>
        public abstract MapProp.Sort Sort { get; }
        /// <summary>Arma la geometria con el origen en el piso. pick es un numero fijo del mapa para variar colores.</summary>
        public abstract void Build(MeshKit kit, int pick);
        /// <summary>Piezas aparte o componentes de animacion, una vez creado el objeto.</summary>
        public virtual void Dress(GameObject go, int pick) { }
    }

    /// <summary>
    /// Registro de variantes. Para agregar un mod: crear una clase que herede de PropSkin y registrarla, por ejemplo
    /// con [RuntimeInitializeOnLoadMethod] static void Add() => PropCatalog.Register(new MiCaja());
    /// Cada objeto del mapa elige una variante con la semilla del mapa: todos los equipos ven la misma.
    /// </summary>
    public static class PropCatalog
    {
        private static Dictionary<MapProp.Sort, List<PropSkin>> _skins;

        private static Dictionary<MapProp.Sort, List<PropSkin>> Skins
        {
            get
            {
                if (_skins != null) return _skins;
                _skins = new Dictionary<MapProp.Sort, List<PropSkin>>();
                foreach (PropSkin skin in new PropSkin[] { new WoodCrate(), new MetalDrum(), new FlowerPot(), new CactusPot(), new Balloon(), new StreetLamp(), new PowerTower() })
                    Register(skin);
                return _skins;
            }
        }

        public static void Register(PropSkin skin)
        {
            if (!Skins.TryGetValue(skin.Sort, out List<PropSkin> list)) Skins[skin.Sort] = list = new List<PropSkin>();
            list.Add(skin);
        }

        public static PropSkin Pick(MapProp.Sort sort, int pick)
        {
            List<PropSkin> list = Skins[sort];
            return list[(pick & 0x7fffffff) % list.Count];
        }
    }
}
