using UnityEngine;

namespace LastBlock
{
    // Static single-level CombatLab. Build once from actual scenery, then reuse
    // a reverse breadth-first route field until the destination cell changes.
    public sealed class LabNavigation
    {
        const int Half = 24, Width = Half * 2 + 1, Size = Width * Width;
        const float Cell = .5f, Radius = .35f, MaxRise = .25f;
        readonly float[] heights = new float[Size];
        readonly int[] next = new int[Size], queue = new int[Size];
        int goal = -1;
        public int Searches { get; private set; }

        public LabNavigation()
        {
            for (int i = 0; i < Size; ++i)
            {
                var p = Position(i);
                heights[i] = float.NaN;
                // Cast below the lintel and above the landing. The bottom
                // clearance allows one stair, but not a vault over a barrier.
                if (!Physics.Raycast(p + Vector3.up * 2.05f, Vector3.down, out var hit,
                    2.2f, 1, QueryTriggerInteraction.Ignore) || hit.normal.y < .9f) continue;
                if (Physics.CheckCapsule(hit.point + Vector3.up * .61f, hit.point + Vector3.up * 1.52f,
                    Radius, 1, QueryTriggerInteraction.Ignore)) continue;
                heights[i] = hit.point.y;
            }
        }

        Vector3 Position(int i) => new Vector3((i % Width - Half) * Cell, heights[i], (i / Width - Half) * Cell);

        int Nearest(Vector3 p)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(p.x / Cell) + Half, 0, Width-1);
            int z = Mathf.Clamp(Mathf.RoundToInt(p.z / Cell) + Half, 0, Width-1);
            int best = -1;
            float min = float.PositiveInfinity;
            for (int row = Mathf.Max(0,z-2); row <= Mathf.Min(Width-1,z+2); row++)
            for (int col = Mathf.Max(0,x-2); col <= Mathf.Min(Width-1,x+2); col++)
            {
                int i = row * Width + col;
                if (float.IsNaN(heights[i])) continue;
                float d = (Position(i) - p).sqrMagnitude;
                if (d < min) { min = d; best = i; }
            }
            return best;
        }

        void Search(int destination)
        {
            goal = destination;
            Searches++;
            System.Array.Fill(next, -1);
            next[goal] = goal;
            queue[0] = goal;
            int end = 1;
            for (int head = 0; head < end; head++)
            {
                int i = queue[head];
                if (i % Width > 0) Visit(i, i-1, ref end);
                if (i % Width < Width-1) Visit(i, i+1, ref end);
                if (i >= Width) Visit(i, i-Width, ref end);
                if (i < Size-Width) Visit(i, i+Width, ref end);
            }
        }

        void Visit(int from, int to, ref int end)
        {
            if (next[to] >= 0 || float.IsNaN(heights[to]) || Mathf.Abs(heights[from]-heights[to]) > MaxRise) return;
            next[to] = from;
            queue[end++] = to;
        }

        public static bool Clear(Vector3 a, Vector3 b, bool leap = false)
        {
            if (Mathf.Abs(a.y - b.y) > MaxRise) return false;
            var delta = b - a;
            delta.y = 0;
            if (delta.sqrMagnitude < .0001f) return !leap;
            var bottom = a + Vector3.up * .44f;
            var top = a + Vector3.up * (leap ? 2.27f : 1.51f);
            if (leap && Physics.CheckCapsule(bottom, top, Radius, 1, QueryTriggerInteraction.Ignore)) return false;
            return !Physics.CapsuleCast(bottom, top, Radius, delta.normalized, delta.magnitude,
                1, QueryTriggerInteraction.Ignore);
        }

        public bool Waypoint(Vector3 from, Vector3 to, out Vector3 point)
        {
            point = from;
            int start = Nearest(from), destination = Nearest(to);
            if (start < 0 || destination < 0) return false;
            if (destination != goal) Search(destination);
            if (next[start] < 0) return false;
            int n = next[start];
            point = Position(n);
            // Shorten straight runs without cutting obstacle corners.
            for (int i = 0; i < 6 && n != goal; ++i)
            {
                var candidate = Position(next[n]);
                if (!Clear(from, candidate)) break;
                point = candidate;
                n = next[n];
            }
            return true;
        }
    }
}
