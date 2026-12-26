using UnityEngine;

namespace LastBlock
{
    public sealed class Vitals : MonoBehaviour
    {
        [Min(1)] public float maxHealth = 100, maxStamina = 100;
        [Min(0)] public float regen = 25, delay = .5f;
        public float Health { get; private set; }
        public float Stamina { get; private set; }
        public bool IsDead => Health <= 0;
        float cooldown;

        public void Restore()
        {
            Health = maxHealth;
            Stamina = maxStamina;
            cooldown = 0;
        }

        public void Damage(float amount) => Health = Mathf.Max(0, Health - Mathf.Max(0, amount));

        public bool Spend(float cost)
        {
            if (cost < 0 || Stamina < cost) return false;
            Stamina -= cost;
            cooldown = delay;
            return true;
        }

        public void Tick(float dt)
        {
            float available = Mathf.Max(0, dt - cooldown);
            cooldown = Mathf.Max(0, cooldown - dt);
            Stamina = Mathf.Min(maxStamina, Stamina + regen * available);
        }
    }
}
