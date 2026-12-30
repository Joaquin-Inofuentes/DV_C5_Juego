# Destruibles: cómo agregar variantes (mods)

Los destruibles siguen MVC:

| Parte | Archivo | Qué decide |
|---|---|---|
| Modelo | `Gameplay/Maps/MapProps.cs` (`MapProp`) | vida, si está en pie, qué tipo es |
| Controlador | `Gameplay/Maps/MapDirector.cs` y `MapProps.Build` | cuántos hay, dónde, daño, red |
| Vista | `Gameplay/Props/*.cs` (`PropSkin`) | geometría, colores y animación |

Para una variante nueva no hace falta tocar reglas ni red:

```csharp
using Redes.Maps;
using Redes.Props;
using UnityEngine;

public class Barril : PropSkin
{
    public override MapProp.Sort Sort => MapProp.Sort.Crate;   // se usa donde iba una caja
    public override void Build(MeshKit kit, int pick) =>
        kit.Tube(Vector3.zero, Vector3.up * 1.3f, 0.6f, 0.6f, Redes.Art.Pastel.Coral, 12);
    public override void Dress(GameObject go, int pick) { /* opcional: agregar un componente que anime */ }

    [RuntimeInitializeOnLoadMethod]
    static void Registrar() => PropCatalog.Register(new Barril());
}
```

Las mallas y los colores salen de `MeshKit` y de la tira `Pastel`. Todos los equipos eligen la misma variante porque
sale de la semilla del mapa, así que todos los jugadores deben tener el mismo mod (la misma compilación).
