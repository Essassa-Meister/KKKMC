using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// 4種の武器デフォルト定義。アセット未割当時のフォールバックおよびEditor生成時の元データとして使用。
    /// </summary>
    public static class WeaponDataFactory
    {
        public static WeaponData CreateRuntime(WeaponType type)
        {
            var data = ScriptableObject.CreateInstance<WeaponData>();
            ApplyDefaults(data, type);
            return data;
        }

        public static void ApplyDefaults(WeaponData data, WeaponType type)
        {
            data.weaponType = type;

            switch (type)
            {
                case WeaponType.Katana:
                    data.displayName = "通常刀";
                    data.description = "攻防の均衡に優れた打刀。斬り・突き・ガード・キックすべてに素直に応える。";
                    data.baseDamage = 25f;
                    data.reach = 2.50f;
                    data.attackSpeed = 1.00f;
                    data.recoveryPenalty = 1.00f;
                    data.attackStaminaCost = 22f;
                    data.guardStaminaCost = 14f;
                    data.staminaRegenMultiplier = 1.00f;
                    data.moveSpeedMultiplier = 1.00f;
                    data.sheathDuration = 1.05f;
                    data.sheathedMoveMultiplier = 1.30f;
                    data.sheathedStaminaRegenMultiplier = 1.90f;
                    data.thrustGuardPenetration = 0.28f;
                    data.slashGuardWindow = 0.15f;
                    data.hasOffhandBlade = false;
                    data.allowsJujutsu = false;
                    data.supportsIaiCounter = false;
                    data.bladeTint = new Color(0.86f, 0.89f, 0.94f);
                    data.hiltColor = new Color(0.18f, 0.14f, 0.12f);
                    data.scabbardColor = new Color(0.08f, 0.08f, 0.10f);
                    break;

                case WeaponType.IaiKatana:
                    data.displayName = "居合刀";
                    data.description = "納刀中に敵の斬撃方向を見切って回避し、必殺のカウンターを放つ。抜刀後は大きな隙とスタミナ消費を伴う。";
                    data.baseDamage = 36f;
                    data.reach = 2.85f;
                    data.attackSpeed = 0.92f;
                    data.recoveryPenalty = 1.65f;
                    data.attackStaminaCost = 30f;
                    data.guardStaminaCost = 16f;
                    data.staminaRegenMultiplier = 0.96f;
                    data.moveSpeedMultiplier = 0.97f;
                    data.sheathDuration = 1.25f;
                    data.sheathedMoveMultiplier = 1.34f;
                    data.sheathedStaminaRegenMultiplier = 2.05f;
                    data.thrustGuardPenetration = 0.34f;
                    data.slashGuardWindow = 0.13f;
                    data.hasOffhandBlade = false;
                    data.allowsJujutsu = false;
                    data.supportsIaiCounter = true;
                    data.iaiPostRecoveryMultiplier = 2.15f;
                    data.iaiStaminaMultiplier = 1.75f;
                    data.bladeTint = new Color(0.92f, 0.94f, 0.98f);
                    data.hiltColor = new Color(0.12f, 0.10f, 0.16f);
                    data.scabbardColor = new Color(0.16f, 0.05f, 0.06f);
                    break;

                case WeaponType.DualBlades:
                    data.displayName = "二刀流";
                    data.description = "脇差で防御しつつ高速連撃を叩き込む。攻撃速度に特化するが、スタミナ消費と一撃の威力に劣る。";
                    data.baseDamage = 17f;
                    data.reach = 2.15f;
                    data.attackSpeed = 1.42f;
                    data.recoveryPenalty = 0.78f;
                    data.attackStaminaCost = 26f;
                    data.guardStaminaCost = 12f;
                    data.staminaRegenMultiplier = 0.92f;
                    data.moveSpeedMultiplier = 1.04f;
                    data.sheathDuration = 1.35f;
                    data.sheathedMoveMultiplier = 1.26f;
                    data.sheathedStaminaRegenMultiplier = 1.80f;
                    data.thrustGuardPenetration = 0.24f;
                    data.slashGuardWindow = 0.18f;
                    data.hasOffhandBlade = true;
                    data.allowsJujutsu = false;
                    data.supportsIaiCounter = false;
                    data.bladeTint = new Color(0.80f, 0.86f, 0.90f);
                    data.hiltColor = new Color(0.10f, 0.16f, 0.20f);
                    data.scabbardColor = new Color(0.06f, 0.10f, 0.13f);
                    break;

                case WeaponType.OneHanded:
                    data.displayName = "片手持ち";
                    data.description = "高い機動力・スタミナ回復・リーチを備え、空いた片手で柔術（崩し・投げ）を使える。攻撃速度・威力・燃費に劣る。";
                    data.baseDamage = 19f;
                    data.reach = 3.05f;
                    data.attackSpeed = 0.82f;
                    data.recoveryPenalty = 1.15f;
                    data.attackStaminaCost = 28f;
                    data.guardStaminaCost = 17f;
                    data.staminaRegenMultiplier = 1.42f;
                    data.moveSpeedMultiplier = 1.18f;
                    data.sheathDuration = 0.95f;
                    data.sheathedMoveMultiplier = 1.32f;
                    data.sheathedStaminaRegenMultiplier = 2.00f;
                    data.thrustGuardPenetration = 0.30f;
                    data.slashGuardWindow = 0.12f;
                    data.hasOffhandBlade = false;
                    data.allowsJujutsu = true;
                    data.supportsIaiCounter = false;
                    data.bladeTint = new Color(0.86f, 0.85f, 0.78f);
                    data.hiltColor = new Color(0.24f, 0.16f, 0.08f);
                    data.scabbardColor = new Color(0.18f, 0.13f, 0.07f);
                    break;
            }
        }
    }
}
