using System;
using UnityEngine;

namespace SamuraiAction
{
    public class HealthSystem : MonoBehaviour
    {
        [SerializeField] private float maxHealth = 120f;
        [SerializeField] private float currentHealth = 120f;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public float Ratio => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
        public bool IsDead => currentHealth <= 0f;

        public event Action<float, float> OnHealthChanged;
        public event Action OnDied;

        private void Awake()
        {
            currentHealth = maxHealth;
        }

        public void ResetHealth()
        {
            currentHealth = maxHealth;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void ApplyDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;

            currentHealth = Mathf.Max(0f, currentHealth - amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (currentHealth <= 0f)
            {
                OnDied?.Invoke();
            }
        }
    }
}
