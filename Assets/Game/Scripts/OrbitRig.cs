using UnityEngine;

namespace LastBlock
{
    public sealed class OrbitRig : MonoBehaviour
    {
        public Transform target;
        public float distance = 4.1f, sensitivity = .13f, pivotHeight = 1.38f;
        public LayerMask scenery = 1;
        public float Yaw { get; private set; }
        float pitch, length;
        public void Snap()
        {
            if (target == null) return;
            Yaw = target.eulerAngles.y;
            pitch = 14;
            length = distance;
            Place(0);
        }
        public void Aim(Vector2 delta)
        {
            Yaw += delta.x * sensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * sensitivity, -32, 72);
        }
        /// <summary>Turn the camera behind the target direction (lock-on).
        /// Pitch is still driven by mouse aim.</summary>
        public void AlignYaw(float desired, float dt, float rate)
            => Yaw = Mathf.LerpAngle(Yaw, desired, Mathf.Min(1f, rate * dt));
        void LateUpdate()
        {
            if (Time.timeScale > 0) Place(Time.deltaTime);
        }
        void Place(float dt)
        {
            if (target == null) return;
            var pivot = target.position + Vector3.up * pivotHeight;
            var rotation = Quaternion.Euler(pitch, Yaw, 0);
            Vector3 back = rotation * Vector3.back;
            float limit = distance;
            if (Physics.SphereCast(pivot, .19f, back, out var hit, distance,
                scenery, QueryTriggerInteraction.Ignore))
                limit = Mathf.Max(.04f, hit.distance - .04f);
            length = Mathf.Min(limit, Mathf.MoveTowards(length, limit, 6 * dt));
            transform.SetPositionAndRotation(pivot + back * length, rotation);
        }
    }
}
