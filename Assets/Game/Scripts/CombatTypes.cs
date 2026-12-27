using System.Collections.Generic;
using UnityEngine;

namespace LastBlock
{
    /// <summary>One resolved contact. Recorded per attack, per hit interval.</summary>
    public readonly struct HitRecord
    {
        public readonly int AttackId;
        public readonly int Tick;
        public readonly BodyPart Part;
        public readonly float Damage;
        public readonly Vector3 Point;
        /// <summary>Distance from the starting foot position to the hit point.</summary>
        public readonly float Reach;
        public HitRecord(int attackId, int tick, BodyPart part, float damage, Vector3 point, float reach)
        {
            AttackId = attackId; Tick = tick; Part = part; Damage = damage; Point = point; Reach = reach;
        }
    }

    /// <summary>Payload delivered to a damageable target by the contact resolver.</summary>
    public readonly struct HitInfo
    {
        public readonly BodyPart Part;
        public readonly float Damage;
        public readonly bool Stagger;
        public readonly Vector3 Point;
        public readonly Vector3 Direction;
        public HitInfo(BodyPart part, float damage, bool stagger, Vector3 point, Vector3 direction)
        {
            Part = part; Damage = damage; Stagger = stagger; Point = point; Direction = direction;
        }
    }

    /// <summary>Targets that can be struck by a swept damage volume.</summary>
    public interface IDamageable
    {
        Vitals Vitals { get; }
        bool Invulnerable { get; }
        void TakeHit(HitInfo hit);
    }

    /// <summary>One buffered combat input, held for up to 120 ms (7 ticks).</summary>
    public enum BufferedAction { None, Light, Heavy, Roll, Jump }

    public static class BufferedActionNames
    {
        public static string Name(BufferedAction action) => action switch
        {
            BufferedAction.Light => "Light",
            BufferedAction.Heavy => "Heavy",
            BufferedAction.Roll => "Roll",
            BufferedAction.Jump => "Jump",
            _ => "—"
        };
    }

    public sealed class HitLog
    {
        public readonly List<HitRecord> Records = new List<HitRecord>();
        internal readonly List<HitRecord> TickHits = new();
        internal readonly Dictionary<Component,CombatResolver.Contact> Candidates = new();
        public int AttackId;
        public float LastReach;
        public void Begin(int attackId)
        {
            Records.Clear();
            Candidates.Clear();
            AttackId = attackId;
            LastReach = 0;
        }
        public void Add(HitRecord record)
        {
            Records.Add(record);
            LastReach = record.Reach;
        }
    }
}
