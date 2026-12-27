using System.Collections.Generic;
using UnityEngine;

namespace LastBlock
{
    /// <summary>
    /// Physical contact resolution. Damage volumes are swept along the striking
    /// hand between successive sampled poses using continuous segment tests. Solid cover stops contact. Each target is recorded per attack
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
            return ResolveSurface(attacker,attackerChest,move,prevHand,handNow,prevHand,handNow,
                tick,startFoot,log,alreadyHit,rejections);
        }

        // Sweep a row of overlapping spheres from the striking edge's base
        // to its tip. Compare entry times across all lanes before applying recoil.
        public static List<HitRecord> ResolveSurface(Component attacker,Vector3 attackerChest,MoveData move,
            Vector3 oldBase,Vector3 newBase,Vector3 oldTip,Vector3 newTip,int tick,Vector3 startFoot,
            HitLog log,HashSet<Object> alreadyHit,List<string> rejections)
        {
            var hits = log.TickHits;
            hits.Clear();
            if (move.PhaseAt(tick) != MovePhase.Active) return hits;
            var candidates=log.Candidates;
            candidates.Clear();
            float length=Mathf.Max((oldTip-oldBase).magnitude,(newTip-newBase).magnitude);
            int lanes=Mathf.CeilToInt(length/Mathf.Max(.02f,move.fistRadius));
            foreach (var box in Hurtbox.Active)
            {
                if (!box.isActiveAndEnabled) continue;
                var owner=box.GetComponentInParent<IDamageable>();
                if (!(owner is Component actor) || actor.gameObject==attacker.gameObject || owner.Vitals.IsDead) continue;
                if (alreadyHit.Contains(actor) && (!move.allowMultiHit ||
                    (tick-move.startupTicks)%Mathf.Max(1,move.hitIntervalTicks)!=0)) continue;

                box.WorldCenters(out var a,out var b);
                float radius=box.radius+move.fistRadius;
                for (int n=0;n<=lanes;n++)
                {
                    float t=lanes==0 ? 0 : (float)n/lanes;
                    var from=Vector3.Lerp(oldBase,oldTip,t);
                    var delta=Vector3.Lerp(newBase,newTip,t)-from;
                    Consider(a);
                    if (a!=b) Consider(b);

                    void Consider(Vector3 center)
                    {
                        if (!Entry(from,delta,center,radius,out float time)) return;
                        float depth=time==0 ? radius-Vector3.Distance(from,center) : 0;
                        if (candidates.TryGetValue(actor,out var best) &&
                            (time>best.Time || (time==best.Time && (depth<best.Depth ||
                            (depth==best.Depth && box.part>=best.Box.part))))) return;
                        var point=from+delta*time;
                        if (Occluded(attackerChest,point,1) || Occluded(attackerChest,center,1))
                        {
                            rejections?.Add(move.id+" rejected: cover blocks contact with "+actor.name+" at tick "+tick);
                            return;
                        }
                        candidates[actor]=new Contact(box,point,center,time,depth);
                    }
                }
            }

            foreach (var pair in candidates)
            {
                var ownerComponent=pair.Key;
                var owner=(IDamageable)ownerComponent;
                var box=pair.Value.Box;
                var point=pair.Value.Point;
                var center=pair.Value.Center;
                if (owner.Invulnerable)
                {
                    if (ownerComponent is Survivor dodger && attacker is Zombie source)
                        dodger.Evade(source,log.AttackId);
                    rejections?.Add(move.id + " rejected: " + ownerComponent.name + " invulnerable at tick " + tick);
                    continue;
                }
                var direction = point - attackerChest;
                direction.y = 0;
                direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : attacker.transform.forward;
                var feedback=(attacker as Survivor ?? ownerComponent as Survivor)?.Impact;
                // Capture the surface in joint space before recoil shifts the skeleton.
                var normal=(point-center).normalized;
                var surface=center+(normal.sqrMagnitude>.001f ? normal : -direction)*box.radius;
                var local=box.transform.InverseTransformPoint(surface);
                bool heavy=move.stagger || (ownerComponent is Zombie && ImpactRules.Weight(move)!=ImpactWeight.Light);
                float damage=move.damage;
                bool critical=false;
                if (ownerComponent is Zombie enemy && attacker is Survivor fighter)
                {
                    critical=heavy && enemy.Injury.Broken;
                    bool counter=fighter.CanCounter(enemy);
                    damage=enemy.Receive(new HitInfo(box.part,damage,heavy || counter,point,direction),critical,counter);
                }
                else owner.TakeHit(new HitInfo(box.part, damage, heavy, point, direction));
                if (damage>0) feedback?.Contact(move,box.transform,local,surface,direction,ownerComponent is Zombie or Survivor,critical);
                var record = new HitRecord(log.AttackId, tick, box.part, damage, point,
                    Vector3.Distance(startFoot, point));
                log.Add(record);
                hits.Add(record);
                alreadyHit.Add(ownerComponent);
            }
            return hits;
        }

        internal readonly struct Contact
        {
            public readonly Hurtbox Box;
            public readonly Vector3 Point,Center;
            public readonly float Time,Depth;
            public Contact(Hurtbox box,Vector3 point,Vector3 center,float time,float depth)
            {
                Box=box; Point=point; Center=center; Time=time; Depth=depth;
            }
        }

        // First intersection of a moving sphere and a hurtbox sphere, with
        // their radii combined. A starting overlap also covers stationary hits.
        static bool Entry(Vector3 from,Vector3 delta,Vector3 center,float radius,out float time)
        {
            time=0;
            Vector3 offset=from-center;
            float c=offset.sqrMagnitude-radius*radius;
            if (c<=0) return true;
            float a=delta.sqrMagnitude;
            float b=Vector3.Dot(offset,delta);
            if (a<1e-12f || b>=0) return false;
            float discriminant=b*b-a*c;
            if (discriminant<0) return false;
            time=c/(-b+Mathf.Sqrt(discriminant));
            return time<=1;
        }
    }
}
