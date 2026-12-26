using System.Collections.Generic;
using UnityEngine;

namespace LastBlock
{
    /// <summary>
    /// Stationary combat target with separate head/torso/arm/leg hurtboxes.
    /// Flashes on contact, leans when staggered, and tips over at zero health
    /// until reset. Fills the V0.2 test role of a marked-distance dummy.
    /// </summary>
    [RequireComponent(typeof(Vitals))]
    public sealed class TrainingDummy : MonoBehaviour, IDamageable
    {
        public Transform torsoJoint;
        public float flashDuration = .12f;
        public float staggerDuration = .5f;
        public Vitals Vitals => vitals;
        public bool Invulnerable => down;
        public bool Down => down;
        public bool Staggered => staggerTimer > 0;
        public int HitCount { get; private set; }
        public HitInfo LastHit { get; private set; }
        Vitals vitals;
        bool down;
        float flashTimer, staggerTimer;
        readonly List<Renderer> flashers = new List<Renderer>();
        readonly List<Color> baseColors = new List<Color>();

        void Awake()
        {
            vitals = GetComponent<Vitals>();
        }

        void Start()
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                if (renderer.sharedMaterial == null) continue;
                renderer.material = new Material(renderer.sharedMaterial);
                flashers.Add(renderer);
                baseColors.Add(renderer.material.GetColor("_BaseColor"));
            }
            ResetDummy();
        }

        void OnDestroy()
        {
            foreach (var renderer in flashers)
                if (renderer != null) Destroy(renderer.sharedMaterial);
        }

        void Update()
        {
            if (flashTimer > 0)
            {
                flashTimer -= Time.deltaTime;
                SetFlash(flashTimer > 0);
            }
            if (staggerTimer > 0)
            {
                staggerTimer -= Time.deltaTime;
                if (torsoJoint != null)
                    torsoJoint.localRotation = Quaternion.Euler(0, 0, 12f * Mathf.Clamp01(staggerTimer / staggerDuration));
            }
            else if (torsoJoint != null && torsoJoint.localRotation != Quaternion.identity)
                torsoJoint.localRotation = Quaternion.identity;
        }

        void SetFlash(bool on)
        {
            for (int i = 0; i < flashers.Count && i < baseColors.Count; i++)
            {
                if (flashers[i].material.HasProperty("_BaseColor"))
                    flashers[i].material.SetColor("_BaseColor", on ? Color.red : baseColors[i]);
            }
        }

        public void TakeHit(HitInfo hit)
        {
            if (down) return;
            HitCount++;
            LastHit = hit;
            vitals.Damage(hit.Damage);
            flashTimer = flashDuration;
            SetFlash(true);
            if (hit.Stagger) staggerTimer = staggerDuration;
            if (vitals.Health <= 0)
            {
                down = true;
                transform.rotation = Quaternion.Euler(-78, 180, 0);
            }
        }

        public void ResetDummy()
        {
            down = false;
            flashTimer = staggerTimer = 0;
            HitCount = 0;
            LastHit = default;
            transform.rotation = Quaternion.Euler(0, 180, 0);
            if (torsoJoint != null) torsoJoint.localRotation = Quaternion.identity;
            vitals?.Restore();
            SetFlash(false);
        }
    }
}
