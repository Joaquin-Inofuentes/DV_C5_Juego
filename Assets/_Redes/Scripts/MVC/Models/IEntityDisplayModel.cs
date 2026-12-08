using UnityEngine;

namespace Redes.Models
{
    /// <summary>
    /// An entity whose status can be shown in the world-space UI overlay.
    /// Progress values are normalized to 0..1.
    /// </summary>
    public interface IEntityDisplayModel
    {
        Vector3 WorldPosition { get; }
        float HealthProgress { get; }
        string Nickname { get; }
        bool IsActive { get; }
        float ReloadProgress { get; }
        bool IsReloading { get; }
    }
}
