using UnityEngine;

namespace LastBlock
{
    public static class DuelTargeting
    {
        static Vector3 Chest(Transform t) => t.position + Vector3.up * (t.TryGetComponent<Zombie>(out var z) ? z.ChestHeight : 1.25f);
        public static bool Blocked(Transform player, Transform candidate)
            => CombatResolver.Occluded(Chest(player), Chest(candidate), 1);

        // Selection only runs on a button or wheel event, never on every tick.
        public static Transform Select(Transform player, Camera camera, Transform current, int direction)
        {
            if (!camera) return null;
            Vector3 origin = current ? camera.WorldToViewportPoint(Chest(current)) : new Vector3(.5f,.5f,1);
            Transform selected = null;
            float best = float.PositiveInfinity;
            void Consider(Transform candidate)
            {
                if (candidate == current) return;
                float distance = Vector3.Distance(player.position,candidate.position);
                if (distance > 14 || Blocked(player,candidate)) return;
                Vector3 pt = camera.WorldToViewportPoint(Chest(candidate));
                if (pt.z <= 0 || pt.x < 0 || pt.x > 1 || pt.y < 0 || pt.y > 1) return;
                float dx = pt.x-origin.x, dy = pt.y-origin.y;
                float score = direction == 0 ? distance + 3f*(dx*dx+dy*dy)
                    : MotionMath.SwitchScore(dx,dy,direction);
                if (score >= best) return;
                best = score;
                selected = candidate;
            }
            foreach (var z in Object.FindObjectsByType<Zombie>())
                if (z.isActiveAndEnabled && !z.IsDead) Consider(z.transform);
            foreach (var d in Object.FindObjectsByType<TrainingDummy>())
                if (d.isActiveAndEnabled && !d.Down) Consider(d.transform);
            return selected;
        }
    }
}
