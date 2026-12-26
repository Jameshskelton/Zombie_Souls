using UnityEngine;

namespace LastBlock
{
    /// <summary>Damageable body regions, kept separate from the movement capsule.</summary>
    public enum BodyPart { Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg }

    /// <summary>
    /// A capsule approximated by two spheres along the anchor's local up axis.
    /// Sweeps, not point samples, are tested against these so fast arcs cannot
    /// tunnel through a thin target.
    /// </summary>
    public sealed class Hurtbox : MonoBehaviour
    {
        public BodyPart part;
        public Vector3 offset;
        internal static readonly System.Collections.Generic.List<Hurtbox> Active = new();
        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);
        [Min(0.05f)] public float radius = 0.18f;
        /// <summary>Half-length of the capsule above and below the anchor.</summary>
        [Min(0)] public float halfLength = 0.2f;

        public void WorldCenters(out Vector3 a, out Vector3 b)
        {
            var up = transform.up;
            var center = transform.TransformPoint(offset);
            a = center + up * halfLength;
            b = center - up * halfLength;
        }

        /// <summary>Distance from a point to the nearest hurtbox sphere centre, minus radius.</summary>
        public float SurfaceDistance(Vector3 point)
        {
            WorldCenters(out var a, out var b);
            return Mathf.Min(Vector3.Distance(point, a), Vector3.Distance(point, b)) - radius;
        }
    }
}
