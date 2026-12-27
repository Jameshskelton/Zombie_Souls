using UnityEngine;

namespace LastBlock
{
    // One brain per combatant. Decisions run on simulation time, not render frames.
    public sealed class ZombieBrain
    {
        readonly ZombieTactics tactics = new ZombieTactics();
        LabNavigation navigation;
        int tick, thinkAt, inSight, routeAt;
        Vector3 previous, waypoint;
        bool sampled, routed;
        public string Intent { get; private set; }
        public StrikeKind Last => tactics.Last;
        public int Cooldown => Mathf.Max(0, tactics.ReadyAt - tick);

        public void Reset(Zombie actor)
        {
            tick = thinkAt = inSight = routeAt = 0;
            sampled = routed = false;
            tactics.Reset(actor.seed, actor.reactionTicks);
            Intent = "Observing";
        }

        public void Advance() => tick++;

        public void Finish(Zombie actor, bool missed)
        {
            tactics.Recover(tick, missed, actor.aggression, actor.reactionTicks);
            Intent = tactics.Reason;
            sampled = false;
            thinkAt = tactics.ReadyAt;
            routeAt = 0;
        }

        public Vector3 Decide(Zombie actor, Survivor player, bool grounded)
        {
            var origin = actor.transform.position;
            var target = player.transform.position;
            var delta = target - origin;
            delta.y = 0;
            float distance = delta.magnitude;
            if (distance > actor.awarenessRange)
            {
                Intent = "Out of range";
                inSight = 0;
                sampled = false;
                return Vector3.zero;
            }

            // Inside awareness range the zombie can pursue through cover. Selecting an
            // attack additionally requires a clear approach and line of sight.
            // A capsule sweep misses walls already overlapping its starting radius.
            if (CombatResolver.Occluded(origin + Vector3.up * actor.ChestHeight, target + Vector3.up * actor.ChestHeight, 1)
                || !LabNavigation.Clear(origin, target))
            {
                inSight = 0;
                sampled = false;
                if (tick >= routeAt || (routed && (waypoint - origin).sqrMagnitude < .06f))
                {
                    navigation ??= new LabNavigation();
                    routed = navigation.Waypoint(origin, target, out waypoint);
                    routeAt = tick + 10;
                }
                Intent = routed ? "Route around cover" : "No route";
                var step = waypoint - origin;
                step.y = 0;
                return routed ? step.normalized : Vector3.zero;
            }
            routeAt = 0;
            inSight++;
            var dir = delta.normalized;
            if (inSight == 1) { previous = target; sampled = true; thinkAt = tick + actor.reactionTicks; }
            if (Cooldown == 0) Intent = distance > actor.engageDistance ? "Pursue" : "Watching";
            if (tick >= thinkAt)
            {
                int interval = Mathf.Max(1, actor.reactionTicks);
                thinkAt = tick + interval;
                var motion = sampled ? (target - previous) * (CombatMath.TickRate / interval) : Vector3.zero;
                sampled = true;
                previous = target;
                bool facing = Vector3.Dot(actor.transform.forward, dir) > .95f;
                if (grounded && facing && distance <= 3.25f && Cooldown == 0)
                {
                    var observation = new DuelObservation(distance, Vector3.Dot(motion, dir),
                        Vector3.Dot(motion, Vector3.Cross(Vector3.up, dir)),
                        player.CurrentPhase == MovePhase.Recovery,
                        distance >= 1.85f && LabNavigation.Clear(origin, target, true));
                    var options=actor.Options;
                    var kind = tactics.Choose(tick, observation, options, actor.aggression,actor.Injury);
                    if (kind != StrikeKind.None)
                    {
                        for (int i = 0; i < options.Length; i++)
                        {
                            var move = options[i];
                            if (move == null || move.strikeKind != kind) continue;
                            if (actor.TriggerAttack(i))
                            {
                                tactics.Commit(kind, tick, move.TotalTicks);
                                Intent = tactics.Reason;
                                return Vector3.zero;
                            }
                        }
                    }
                }
            }
            // A short lateral step after contact changes the angle without
            // erasing the exposed window after a miss or stepping off a ledge.
            if (Cooldown > actor.reactionTicks && !tactics.Exposed && tactics.Last != StrikeKind.None && distance < 1.2f)
            {
                var side = Vector3.Cross(Vector3.up, dir) * (actor.TriggeredAttacks % 2 == 0 ? 1 : -1);
                var end = origin + side * .55f;
                if (LabNavigation.Clear(origin, end) && Physics.Raycast(end + Vector3.up*.15f,
                    Vector3.down, .4f, 1, QueryTriggerInteraction.Ignore))
                {
                    Intent = "Reposition";
                    return side * .55f;
                }
            }
            return distance > Mathf.Min(1.04f, actor.engageDistance) ? dir : Vector3.zero;
        }
    }
}
