using UnityEngine;

namespace Redes.Combat
{
    /// <summary>
    /// One fragment of a broken prop. It flies, tumbles, bounces on the floor and shrinks away.
    /// Motion is integrated by hand so it looks the same on every peer and never depends on the physics step.
    /// </summary>
    public class DebrisPiece : MonoBehaviour
    {
        private const float Gravity = 22f;
        private const float Bounce = 0.58f;
        private const float Friction = 0.72f;
        private const float ShrinkSeconds = 0.8f;

        private Vector3 _velocity;
        private Vector3 _spin;
        private float _floorY;
        private float _life;
        private float _age;
        private Vector3 _initialScale;

        public void Launch(Vector3 velocity, Vector3 spin, float floorY, float lifeSeconds)
        {
            _velocity = velocity;
            _spin = spin;
            _floorY = floorY;
            _life = lifeSeconds;
            _initialScale = transform.localScale;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;

            _velocity.y -= Gravity * dt;
            transform.position += _velocity * dt;
            transform.Rotate(_spin * dt, Space.World);

            if (transform.position.y < _floorY)
            {
                Vector3 position = transform.position;
                position.y = _floorY;
                transform.position = position;

                _velocity.y = Mathf.Abs(_velocity.y) * Bounce;
                _velocity.x *= Friction;
                _velocity.z *= Friction;
                _spin *= Friction;
                if (_velocity.y < 0.6f) _velocity.y = 0f;
            }

            float remaining = _life - _age;
            if (remaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            if (remaining < ShrinkSeconds) transform.localScale = _initialScale * (remaining / ShrinkSeconds);
        }
    }
}
