using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// 4種の武器デフォルト定義（刀身リーチ長め・硬派バランス）。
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
                    data.description = "攻防の均衡に優れた長めの打刀。連撃・突き・防御・蹴りすべてに素直に応える。";
                    data.baseDamage = 25f;
                    data.reach = 2.95f;
                    data.attackSpeed = 1.05f;
                    data.recoveryPenalty = 0.92f;
                    data.attackStaminaCost = 20f;
                    data.guardStaminaCost = 14f;
                    data.staminaRegenMultiplier = 1.00f;
                    data.moveSpeedMultiplier = 1.00f;
                    data.sheathDuration = 1.00f;
                    data.sheathedMoveMultiplier = 1.30f;
                    data.sheathedStaminaRegenMultiplier = 1.90f;
                    data.thrustGuardPenetration = 0.28f;
                    data.slashGuardWindow = 0.15f;
                    data.hasOffhandBlade = false;
                    data.allowsJujutsu = false;
                    data.supportsIaiCounter = false;
                    data.bladeTint = new Color(0.84f, 0.87f, 0.91f);
                    data.hiltColor = new Color(0.14f, 0.11f, 0.10f);
                    data.scabbardColor = new Color(0.06f, 0.06f, 0.08f);
                    break;

                case WeaponType.IaiKatana:
                    data.displayName = "居合刀";
                    data.description = "納刀中に敵の斬撃方向を見切って回避し、必殺のカウンターを放つ長刀。攻撃後は大きな隙とスタミナ消費を伴う。";
                    data.baseDamage = 36f;
                    data.reach = 3.35f;
                    data.attackSpeed = 0.96f;
                    data.recoveryPenalty = 1.50f;
                    data.attackStaminaCost = 28f;
                    data.guardStaminaCost = 16f;
                    data.staminaRegenMultiplier = 0.96f;
                    data.moveSpeedMultiplier = 0.98f;
                    data.sheathDuration = 1.20f;
                    data.sheathedMoveMultiplier = 1.34f;
                    data.sheathedStaminaRegenMultiplier = 2.05f;
                    data.thrustGuardPenetration = 0.34f;
                    data.slashGuardWindow = 0.14f;
                    data.hasOffhandBlade = false;
                    data.allowsJujutsu = false;
                    data.supportsIaiCounter = true;
                    data.iaiPostRecoveryMultiplier = 2.00f;
                    data.iaiStaminaMultiplier = 1.65f;
                    data.bladeTint = new Color(0.90f, 0.92f, 0.96f);
                    data.hiltColor = new Color(0.11f, 0.09f, 0.14f);
                    data.scabbardColor = new Color(0.15f, 0.05f, 0.06f);
                    break;

                case WeaponType.DualBlades:
                    data.displayName = "二刀流";
                    data.description = "脇差で防御しつつ高速連撃を叩き込む。攻撃速度に特化するが、スタミナ消費と一撃の威力に劣る。";
                    data.baseDamage = 17f;
                    data.reach = 2.55f;
                    data.attackSpeed = 1.45f;
                    data.recoveryPenalty = 0.72f;
                    data.attackStaminaCost = 24f;
                    data.guardStaminaCost = 12f;
                    data.staminaRegenMultiplier = 0.92f;
                    data.moveSpeedMultiplier = 1.05f;
                    data.sheathDuration = 1.30f;
                    data.sheathedMoveMultiplier = 1.26f;
                    data.sheathedStaminaRegenMultiplier = 1.80f;
                    data.thrustGuardPenetration = 0.24f;
                    data.slashGuardWindow = 0.18f;
                    data.hasOffhandBlade = true;
                    data.allowsJujutsu = false;
                    data.supportsIaiCounter = false;
                    data.bladeTint = new Color(0.79f, 0.84f, 0.88f);
                    data.hiltColor = new Color(0.09f, 0.14f, 0.17f);
                    data.scabbardColor = new Color(0.05f, 0.09f, 0.12f);
                    break;

                case WeaponType.OneHanded:
                    data.displayName = "片手持ち";
                    data.description = "高い機動力・スタミナ回復・最長クラスの大太刀リーチを備え、空いた片手で柔術を使える。攻撃速度・威力・燃費に劣る。";
                    data.baseDamage = 19f;
                    data.reach = 3.55f;
                    data.attackSpeed = 0.86f;
                    data.recoveryPenalty = 1.08f;
                    data.attackStaminaCost = 26f;
                    data.guardStaminaCost = 17f;
                    data.staminaRegenMultiplier = 1.44f;
                    data.moveSpeedMultiplier = 1.18f;
                    data.sheathDuration = 0.95f;
                    data.sheathedMoveMultiplier = 1.32f;
                    data.sheathedStaminaRegenMultiplier = 2.00f;
                    data.thrustGuardPenetration = 0.30f;
                    data.slashGuardWindow = 0.12f;
                    data.hasOffhandBlade = false;
                    data.allowsJujutsu = true;
                    data.supportsIaiCounter = false;
                    data.bladeTint = new Color(0.84f, 0.82f, 0.76f);
                    data.hiltColor = new Color(0.22f, 0.14f, 0.08f);
                    data.scabbardColor = new Color(0.16f, 0.11f, 0.07f);
                    break;
            }
        }
    }
}
