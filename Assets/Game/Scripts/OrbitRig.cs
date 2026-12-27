using UnityEngine;

namespace LastBlock
{
    public sealed class OrbitRig : MonoBehaviour
    {
        public Transform target;
        public float distance = 4.1f, pivotHeight = 1.38f;
        [Range(.02f,.4f)] public float sensitivity = .13f;
        public bool autoRecenter;
        [Min(0)] public float recenterDelay = 1.2f;
        [Min(0)] public float sprintZoom = .7f, duelZoom = .45f;
        [Min(.1f)] public float recoveryRate = 7f;
        public LayerMask scenery = 1;
        public float Yaw { get; private set; }
        public float CurrentDistance => length;
        public bool Obstructed { get; private set; }
        public float SpeedChange { get; private set; }
        public bool Diagnostics { get; set; }
        float pitch, length, idleLook, expansionDelay, previousSpeed;
        Vector3 offset,impulse;
        [Range(0,1)] public float impactScale=1;
        public Vector3 Impulse => impulse;
        public void Kick(Vector3 direction,float distance)
        {
            var axis=Vector3.up*.42f-direction.normalized;
            impulse=axis.normalized*Mathf.Clamp(distance,0,.08f)*Mathf.Clamp01(impactScale);
        }
        bool sprint, locked, centering;

        public void Snap()
        {
            if (!target) return;
            impulse=Vector3.zero;
            Yaw = target.eulerAngles.y;
            pitch = 14;
            length = distance;
            offset = Vector3.zero;
            previousSpeed = SpeedChange = idleLook = expansionDelay = 0;
            sprint = locked = centering = false;
            Place(0);
        }
        public void Aim(Vector2 delta)
        {
            if (delta.sqrMagnitude > .001f) { idleLook = 0; centering = false; }
            Yaw += delta.x * sensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * sensitivity, -32, 72);
        }

        public void AlignYaw(float desired, float dt, float rate)
            => Yaw = Mathf.LerpAngle(Yaw, desired, MotionMath.Damp(rate, dt));

        public void RefreshPaused()
        {
            offset = Vector3.zero;
            Place(0);
        }
        public void Center() => centering = true;

        public void Follow(Vector3 renderOffset, bool running, bool moving, bool hasLock, float dt)
        {
            offset = renderOffset;
            sprint = running;
            locked = hasLock;
            idleLook += dt;
            if (locked) { centering = false; idleLook = 0; }
            if (!locked && (centering || (autoRecenter && moving && idleLook > recenterDelay)))
            {
                float desired = target.eulerAngles.y;
                AlignYaw(desired, dt, centering ? 12 : 3);
                pitch = Mathf.Lerp(pitch, 14, MotionMath.Damp(6, dt));
                if (Mathf.Abs(Mathf.DeltaAngle(Yaw,desired)) < .5f && Mathf.Abs(pitch-14) < .5f)
                    centering = false;
            }
        }
        void LateUpdate()
        {
            if (Time.timeScale > 0) Place(Time.deltaTime);
        }
        void Place(float dt)
        {
            if (!target) return;
            var pivot = target.position + Vector3.up * pivotHeight;
            var rotation = Quaternion.Euler(pitch,Yaw,0);
            float desired = Mathf.Max(1,distance + (sprint ? sprintZoom : 0) - (locked ? duelZoom : 0));
            Vector3 back = rotation * Vector3.back;
            // Predict only sub-tick translation and never push the anchor through cover.
            var shift = offset+impulse;
            impulse*=1-MotionMath.Damp(23,dt);
            if (shift.sqrMagnitude > .000001f &&
                Physics.SphereCast(pivot,.19f,shift.normalized,out _,shift.magnitude,scenery,QueryTriggerInteraction.Ignore))
                shift = Vector3.zero;
            pivot += shift;
            float limit = Mathf.Max(desired,length);
            Obstructed = Physics.SphereCast(pivot,.19f,back,out var hit,limit,scenery,QueryTriggerInteraction.Ignore);
            if (Obstructed)
            {
                limit = Mathf.Max(.04f,hit.distance-.04f);
                expansionDelay = .07f;
            }
            else expansionDelay = Mathf.Max(0,expansionDelay-dt);

            // Retract immediately. Delay only after losing contact with cover,
            // allowing the boom to follow a receding wall without popping.
            if (Obstructed || expansionDelay <= 0 || length > desired)
                length = Mathf.Lerp(length,desired,MotionMath.Damp(recoveryRate,dt));
            length = Mathf.Min(limit,length);
            var position = pivot + back * length;
            if (dt > 0)
            {
                float speed = (position-transform.position).magnitude / dt;
                SpeedChange = Mathf.Abs(speed-previousSpeed);
                previousSpeed = speed;
            }
            transform.SetPositionAndRotation(position,rotation);
        }
    }
}
