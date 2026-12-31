using System;
using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// スタミナ管理システム。
    /// ・残量が減るほど移動速度・攻撃速度・攻撃力が低下
    /// ・納刀時や片手持ちで回復が早くなる
    /// ・Fatigue（疲労度）に応じて口から出る白い息が増える
    /// </summary>
    public class StaminaSystem : MonoBehaviour
    {
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float baseRegenPerSecond = 14f;
        [SerializeField] private float regenDelayAfterConsume = 0.55f;
        [SerializeField] private float guardRegenFactor = 0.25f;

        private float currentStamina;
        private float regenDelayTimer;

        public float MaxStamina => maxStamina;
        public float CurrentStamina => currentStamina;
        public float Ratio => maxStamina > 0f ? Mathf.Clamp01(currentStamina / maxStamina) : 0f;

        /// <summary>0 = 元気満タン, 1 = 完全に息切れ（白い息の強度に直結）</summary>
        public float Fatigue => 1f - Ratio;

        /// <summary>スタミナ残量に応じた移動速度倍率（最小0.55）</summary>
        public float MoveSpeedMultiplier => Mathf.Lerp(0.55f, 1.0f, Mathf.SmoothStep(0f, 1f, Ratio));

        /// <summary>スタミナ残量に応じた攻撃速度倍率（最小0.60）</summary>
        public float AttackSpeedMultiplier => Mathf.Lerp(0.60f, 1.0f, Mathf.SmoothStep(0f, 1f, Ratio));

        /// <summary>スタミナ残量に応じた攻撃力倍率（最小0.45）</summary>
        public float AttackDamageMultiplier => Mathf.Lerp(0.45f, 1.0f, Mathf.SmoothStep(0f, 1f, Ratio));

        public bool IsExhausted => Ratio < 0.15f;

        public event Action<float, float> OnStaminaChanged;

        private void Awake()
        {
            currentStamina = maxStamina;
        }

        public void ResetStamina()
        {
            currentStamina = maxStamina;
            regenDelayTimer = 0f;
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }

        /// <summary>
        /// スタミナを消費する。0未満にはならず、0になったらtrueを返す（崩れ判定などに使用）。
        /// </summary>
        public bool Consume(float amount, float customRegenDelay = -1f)
        {
            if (amount <= 0f) return false;

            currentStamina = Mathf.Max(0f, currentStamina - amount);
            regenDelayTimer = customRegenDelay >= 0f ? customRegenDelay : regenDelayAfterConsume;
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
            return currentStamina <= 0.001f;
        }

        public void TickRecovery(float deltaTime, bool isSheathed, bool isGuarding, bool allowRegen, float weaponRegenMult, float sheathedRegenMult)
        {
            if (regenDelayTimer > 0f)
            {
                regenDelayTimer -= deltaTime;
                return;
            }

            if (!allowRegen || currentStamina >= maxStamina) return;

            float mult = weaponRegenMult;
            if (isSheathed) mult *= sheathedRegenMult;
            if (isGuarding) mult *= guardRegenFactor;

            currentStamina = Mathf.Min(maxStamina, currentStamina + baseRegenPerSecond * mult * deltaTime);
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }

        public bool HasEnoughForAction(float minRatio = 0.04f)
        {
            return Ratio >= minRatio;
        }
    }
}
