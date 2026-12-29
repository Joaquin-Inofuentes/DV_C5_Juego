using UnityEngine;
using System.Collections.Generic;

namespace Redes.Player
{
    /// <summary>
    /// Builds a ragdoll at runtime by matching bone names (rigidbodies, colliders, joints) and
    /// exposes SetRagdollActive/ResetBones. Used by networked players and the offline test characters.
    /// </summary>
    public class RagdollController : MonoBehaviour
    {
        private Animator _animator;
        private Rigidbody _mainRigidbody;
        private Collider _mainCollider;

        private struct BoneJointData
        {
            public Transform transform;
            public Rigidbody rigidbody;
            public Collider collider;
            public Vector3 initialLocalPos;
            public Quaternion initialLocalRot;
        }

        private List<BoneJointData> _bones = new List<BoneJointData>();

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            _mainRigidbody = GetComponent<Rigidbody>();
            _mainCollider = GetComponent<Collider>();

            SetupRagdollBones();
            SetRagdollActive(false);
        }

        private void SetupRagdollBones()
        {
            var allTransforms = GetComponentsInChildren<Transform>();
            foreach (var t in allTransforms)
            {
                if (t == transform) continue;

                string name = t.name.ToLower();
                bool isKeyBone = false;
                float mass = 1f;
                float radius = 0.15f;
                float height = 0.3f;
                int direction = 1;

                if (name.Contains("pelvis") || name.Contains("hips"))
                {
                    isKeyBone = true;
                    mass = 15f;
                    radius = 0.125f;
                }
                else if (name.Contains("spine") || name.Contains("chest"))
                {
                    isKeyBone = true;
                    mass = 20f;
                    radius = 0.11f;
                    height = 0.2f;
                }
                else if (name.Contains("head"))
                {
                    isKeyBone = true;
                    mass = 10f;
                    radius = 0.09f;
                }
                else if (name.Contains("thigh") || name.Contains("upperleg") || name.Contains("upleg"))
                {
                    isKeyBone = true;
                    mass = 10f;
                    radius = 0.03f;
                    height = 0.1125f;
                }
                else if (name.Contains("calf") || name.Contains("lowerleg") || name.Contains("shin") || (name.Contains("leg") && !name.Contains("upleg") && !name.Contains("upperleg") && !name.Contains("foot")))
                {
                    isKeyBone = true;
                    mass = 8f;
                    radius = 0.025f;
                    height = 0.1f;
                }
                else if (name.Contains("upperarm") || (name.Contains("arm") && !name.Contains("forearm") && !name.Contains("lowerarm") && !name.Contains("hand")))
                {
                    isKeyBone = true;
                    mass = 7f;
                    radius = 0.0225f;
                    height = 0.0875f;
                    direction = 2;
                }
                else if (name.Contains("forearm") || name.Contains("lowerarm"))
                {
                    isKeyBone = true;
                    mass = 5f;
                    radius = 0.02f;
                    height = 0.075f;
                    direction = 2;
                }

                if (isKeyBone)
                {
                    var rb = t.GetComponent<Rigidbody>();
                    if (rb == null) rb = t.gameObject.AddComponent<Rigidbody>();
                    rb.mass = mass;
                    // Blando y sin tirones: si no, los huesos se separaban y la malla se estiraba.
                    rb.maxDepenetrationVelocity = 1.5f;
                    rb.drag = 0.4f;
                    rb.angularDrag = 2f;
                    rb.solverIterations = 16;

                    Collider col = t.GetComponent<Collider>();
                    if (col == null)
                    {
                        if (name.Contains("pelvis") || name.Contains("hips") || name.Contains("head"))
                        {
                            var sphere = t.gameObject.AddComponent<SphereCollider>();
                            sphere.radius = radius;
                            col = sphere;
                        }
                        else
                        {
                            var capsule = t.gameObject.AddComponent<CapsuleCollider>();
                            capsule.radius = radius;
                            capsule.height = height;
                            capsule.direction = direction;
                            col = capsule;
                        }
                    }

                    if (t.parent != null && !name.Contains("pelvis") && !name.Contains("hips"))
                    {
                        var parentRb = t.parent.GetComponentInParent<Rigidbody>();
                        if (parentRb != null && parentRb.gameObject != gameObject)
                        {
                            var joint = t.GetComponent<CharacterJoint>();
                            if (joint == null) joint = t.gameObject.AddComponent<CharacterJoint>();
                            joint.connectedBody = parentRb;
                            joint.enableProjection = true;
                            joint.projectionDistance = 0.02f;
                            joint.enablePreprocessing = false;
                            joint.lowTwistLimit = new SoftJointLimit { limit = -25f };
                            joint.highTwistLimit = new SoftJointLimit { limit = 25f };
                            joint.swing1Limit = new SoftJointLimit { limit = 50f };
                            joint.swing2Limit = new SoftJointLimit { limit = 30f };
                        }
                    }

                    _bones.Add(new BoneJointData
                    {
                        transform = t,
                        rigidbody = rb,
                        collider = col,
                        initialLocalPos = t.localPosition,
                        initialLocalRot = t.localRotation
                    });
                }
            }
        }

        private bool _limp;
        private float _floor;
        private const float BoneRadius = 0.12f;

        /// <summary>El trapo no atraviesa el suelo, haya o no colisionador debajo.</summary>
        private void FixedUpdate()
        {
            if (!_limp) return;
            foreach (var bone in _bones)
            {
                Rigidbody body = bone.rigidbody;
                if (body == null || body.isKinematic || body.position.y >= _floor + BoneRadius) continue;
                float deep = _floor + BoneRadius - body.position.y;
                Vector3 v = body.velocity;
                // Empuja hacia arriba sin teletransportar: moverlo de golpe estiraba las articulaciones.
                body.velocity = new Vector3(v.x * 0.85f, Mathf.Max(v.y * 0.3f, Mathf.Min(deep * 12f, 4f)), v.z * 0.85f);
            }
        }

        public void SetRagdollActive(bool active, Vector3 forceDirection = default)
        {
            if (active) _floor = transform.position.y;
            _limp = active;
            Redes.Gameplay.ClientPhysics.Ragdoll(active);
            if (_animator != null)
            {
                _animator.enabled = !active;
            }

            if (_mainRigidbody != null)
            {
                _mainRigidbody.isKinematic = active;
            }

            if (_mainCollider != null)
            {
                _mainCollider.enabled = !active;
            }

            foreach (var bone in _bones)
            {
                if (bone.rigidbody != null)
                {
                    bone.rigidbody.isKinematic = !active;
                    bone.rigidbody.useGravity = active;
                    // Solo interpola cayendo: en vida la fisica volvia a escribir los huesos, dejaba el cuerpo lejos del
                    // jugador, el renderer salia de camara y el animator (que no anima lo que no se ve) no lo recuperaba.
                    bone.rigidbody.interpolation = active ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
                }
                if (bone.collider != null)
                {
                    bone.collider.isTrigger = !active;
                }
            }

            if (active && forceDirection != Vector3.zero)
            {
                var rootBone = _bones.Count > 0 ? _bones[0].rigidbody : null;
                if (rootBone != null)
                {
                    // El mismo empujon a todo el cuerpo: empujando solo la cadera, el resto quedaba atras y se estiraba.
                    foreach (var bone in _bones)
                        if (bone.rigidbody != null) bone.rigidbody.AddForce(forceDirection.normalized * 3f + Vector3.up * 1.5f, ForceMode.VelocityChange);
                }
            }
        }

        public void ResetBones()
        {
            foreach (var bone in _bones)
            {
                if (bone.rigidbody != null && !bone.rigidbody.isKinematic)
                {
                    bone.rigidbody.velocity = Vector3.zero;
                    bone.rigidbody.angularVelocity = Vector3.zero;
                }
                bone.transform.localPosition = bone.initialLocalPos;
                bone.transform.localRotation = bone.initialLocalRot;
            }
            SetRagdollActive(false);
        }
    }
}
