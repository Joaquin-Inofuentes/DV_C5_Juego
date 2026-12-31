using System;
using Redes.Core;
using UnityEngine;

namespace Redes.Photon
{
    /// <summary>Reads the local keyboard and mouse and turns them into one networked input sample.</summary>
    public static class LocalInputReader
    {
        private static readonly Plane GroundPlane = new Plane(Vector3.up, Vector3.zero);

        /// <summary>Test seam: when set, it replaces the keyboard and mouse (used by the automated play-through).</summary>
        public static Func<NetworkInputData> Override { get; set; }

        public static NetworkInputData Read()
        {
            NetworkInputData data = Sample();
            GameBus.Emit(new InputSampled(0, data.Buttons.Bits, TouchSticks.Active));
            return data;
        }

        private static NetworkInputData Sample()
        {
            if (Override != null) return Override();
            if (TouchSticks.Active) return TouchSticks.Read();

            var data = new NetworkInputData
            {
                Move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")),
                AimDirection = ReadAimPoint()
            };

            data.Buttons.Set(InputButton.Fire, Input.GetMouseButton(0));
            data.Buttons.Set(InputButton.Trigger, Input.GetMouseButton(0));
            data.Buttons.Set(InputButton.Reload, Input.GetKey(KeyCode.R));
            data.Buttons.Set(InputButton.Crouch, Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
            data.Buttons.Set(InputButton.Teleport, Input.GetKey(KeyCode.Space));
            TouchSticks.Commands(ref data);
            return data;
        }

        private static Vector2 ReadAimPoint()
        {
            Camera cam = Camera.main;
            if (cam == null) return Vector2.zero;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (!GroundPlane.Raycast(ray, out float distance)) return Vector2.zero;

            Vector3 point = ray.GetPoint(distance);
            return new Vector2(point.x, point.z);
        }
    }
}
