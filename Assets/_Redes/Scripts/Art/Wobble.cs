using System.Collections.Generic;
using UnityEngine;

namespace Redes.Art
{
    /// <summary>Rebote de goma: al recibir un golpe el objeto se aplasta, se estira y se bambolea hasta quedar quieto.</summary>
    public class Wobble : MonoBehaviour
    {
        private static readonly List<Wobble> All = new List<Wobble>();
        private Vector3 _scale, _axis;
        private Quaternion _turn;
        private float _energy, _time;
        private bool _moving;

        /// <summary>Se balancea solo (arbustos, globos).</summary>
        public float Sway;

        private void OnEnable() => All.Add(this);

        private void OnDisable()
        {
            All.Remove(this);
            if (_moving) Rest();
        }

        public static void HitAround(Vector3 point, float radius, float strength = 1f)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                Wobble w = All[i];
                Vector3 d = w.transform.position - point;
                d.y = 0f;
                if (d.sqrMagnitude < radius * radius) w.Hit(d, strength);
            }
        }

        public void Hit(Vector3 from, float strength = 1f)
        {
            if (!_moving) { _scale = transform.localScale; _turn = transform.localRotation; }
            _moving = true;
            _energy = Mathf.Min(1.4f, _energy * 0.4f + strength);
            _time = 0f;
            _axis = from.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, from.normalized) : Vector3.right;
        }

        private void Rest()
        {
            transform.localScale = _scale;
            transform.localRotation = _turn;
            _moving = false;
            _energy = 0f;
        }

        private void LateUpdate()
        {
            if (!_moving)
            {
                if (Sway > 0f) transform.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f + transform.position.x) * Sway, transform.localEulerAngles.y,
                                                                          Mathf.Cos(Time.time * 1.3f + transform.position.z) * Sway);
                return;
            }
            _time += Time.deltaTime;
            _energy = Mathf.MoveTowards(_energy, 0f, Time.deltaTime * 2.1f);
            if (_energy <= 0f) { Rest(); return; }
            float s = Mathf.Sin(_time * 26f) * _energy;
            transform.localScale = Vector3.Scale(_scale, new Vector3(1f + 0.18f * s, 1f - 0.22f * s, 1f + 0.18f * s));
            transform.localRotation = Quaternion.AngleAxis(Mathf.Cos(_time * 17f) * _energy * 11f, _axis) * _turn;
        }
    }
}
