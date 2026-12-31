using UnityEngine;

namespace SamuraiAction
{
    [CreateAssetMenu(fileName = "WeaponData", menuName = "SamuraiAction/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        public string displayName = "通常刀";
        public WeaponType weaponType = WeaponType.Katana;
        [TextArea(2, 4)]
        public string description = "攻防のバランスが取れた標準的な打刀。";

        [Header("攻撃・リーチ")]
        public float baseDamage = 24f;
        public float reach = 2.45f;
        public float attackSpeed = 1.0f;
        public float recoveryPenalty = 1.0f;

        [Header("スタミナ")]
        public float attackStaminaCost = 22f;
        public float guardStaminaCost = 14f;
        public float staminaRegenMultiplier = 1.0f;

        [Header("移動・納刀")]
        public float moveSpeedMultiplier = 1.0f;
        public float sheathDuration = 1.05f;
        public float sheathedMoveMultiplier = 1.28f;
        public float sheathedStaminaRegenMultiplier = 1.85f;

        [Header("固有性能")]
        [Range(0f, 1f)] public float thrustGuardPenetration = 0.28f;
        public float slashGuardWindow = 0.14f;
        public bool hasOffhandBlade = false;
        public bool allowsJujutsu = false;
        public bool supportsIaiCounter = false;
        public float iaiPostRecoveryMultiplier = 1.85f;
        public float iaiStaminaMultiplier = 1.65f;

        [Header("見た目カラー")]
        public Color bladeTint = new Color(0.84f, 0.87f, 0.92f);
        public Color hiltColor = new Color(0.16f, 0.14f, 0.14f);
        public Color scabbardColor = new Color(0.10f, 0.08f, 0.08f);
    }
}
