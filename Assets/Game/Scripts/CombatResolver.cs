using System.Collections.Generic;
using UnityEngine;

namespace LastBlock
{
    /// <summary>
    /// Physical contact resolution. Damage volumes are swept along the striking
    /// hand between successive sampled poses, subdivided so fast arcs cannot
    /// tunnel. Solid cover stops contact. Each target is recorded per attack
    /// and struck once per hit interval unless the move is multi-hit.
    /// </summary>
    public static class CombatResolver
    {
        public static bool Occluded(Vector3 from, Vector3 to, LayerMask mask)
        {
            var delta = to - from;
            float dist = delta.magnitude;
            if (dist < 1e-4f) return false;
            return Physics.Raycast(from, delta / dist, out _, dist, mask,
                QueryTriggerInteraction.Ignore);
        }

        public static Vector3 Closest(Vector3 a, Vector3 b, Vector3 point)
        {
            var ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-8f) return a;
            float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / lenSq);
            return a + ab * t;
        }

        /// <summary>
        /// Resolves one active tick. <paramref name="prevHand"/> and
        /// <paramref name="handNow"/> are successive sampled poses of the
        /// striking hand. Returns the hits applied this tick.
        /// </summary>
        public static List<HitRecord> Resolve(
            Component attacker, Vector3 attackerChest, MoveData move,
            Vector3 prevHand, Vector3 handNow, int tick, Vector3 startFoot,
            HitLog log, HashSet<Object> alreadyHit, List<string> rejections)
        {
            var hits = log.TickHits;
            hits.Clear();
            if (move.PhaseAt(tick) != MovePhase.Active) return hits;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(prevHand, handNow) / CombatMath.MaxSweepStep));
            var seenOwners = log.TickOwners;
            seenOwners.Clear();
            foreach (var box in Hurtbox.Active)
            {
                if (!box.isActiveAndEnabled) continue;
                var owner = box.GetComponentInParent<IDamageable>();
                if (owner == null) continue;
                var ownerComponent = owner as Component;
                if (ownerComponent == null) continue;
                if (ownerComponent == attacker || ownerComponent.gameObject == attacker.gameObject
                    || seenOwners.Contains(ownerComponent) || owner.Vitals.IsDead) continue;
                if (alreadyHit.Contains(ownerComponent) && (!move.allowMultiHit ||
                    (tick - move.startupTicks) % Mathf.Max(1, move.hitIntervalTicks) != 0)) continue;

                box.WorldCenters(out var centreA, out var centreB);
                for (int i = 0; i < steps; i++)
                {
                    var a = Vector3.Lerp(prevHand, handNow, (float)i / steps);
                    var b = Vector3.Lerp(prevHand, handNow, (float)(i + 1) / steps);
                    float radius = box.radius + move.fistRadius;
                    var point = Closest(a, b, centreA);
                    var center = centreA;
                    if ((point - center).sqrMagnitude > radius * radius)
                    {
                        center = centreB;
                        point = Closest(a, b, center);
                        if ((point - center).sqrMagnitude > radius * radius) continue;
                    }
                    if (owner.Invulnerable)
                    {
                        seenOwners.Add(ownerComponent);
                        rejections?.Add(move.id + " rejected: " + ownerComponent.name + " invulnerable at tick " + tick);
                        break;
                    }
                    if (Occluded(attackerChest, point, 1) || Occluded(attackerChest, center, 1))
                    {
                        rejections?.Add(move.id + " rejected: cover blocks contact with "
                            + ownerComponent.name + " at tick " + tick);
                        break; // solid cover stops the sweep for this hurtbox
                    }
                    var direction = point - attackerChest;
                    direction.y = 0;
                    direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : attacker.transform.forward;
                    owner.TakeHit(new HitInfo(box.part, move.damage, move.stagger, point, direction));
                    var record = new HitRecord(log.AttackId, tick, box.part, move.damage, point,
                        Vector3.Distance(startFoot, point));
                    log.Add(record);
                    hits.Add(record);
                    seenOwners.Add(ownerComponent);
                    alreadyHit.Add(ownerComponent);
                    break; // one contact per hurtbox per tick
                }
            }
            return hits;
        }
    }
}
