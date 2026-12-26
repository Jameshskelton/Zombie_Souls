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

            // Sound gives the lab zombie a pursuit destination. Selecting an
            // attack additionally requires a clear approach and line of sight.
            if (!LabNavigation.Clear(origin, target))
            {
                inSight = 0;
                sampled = false;
                if (tick >= routeAt || (waypoint - origin).sqrMagnitude < .06f)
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
                    var kind = tactics.Choose(tick, observation, actor.moves, actor.aggression);
                    if (kind != StrikeKind.None)
                    {
                        for (int i = 0; i < actor.moves.Length; i++)
                        {
                            var move = actor.moves[i];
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
            return distance > actor.engageDistance ? dir : Vector3.zero;
        }
    }
}
