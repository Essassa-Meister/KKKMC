namespace SamuraiAction
{
    public struct AttackDefinition
    {
        public AttackKind kind;
        public SlashDirection direction;
        public int comboStep; // 0 = 1段目, 1 = 2段目, 2 = 3段目（フィニッシュ）
        public float windup;
        public float active;
        public float recovery;
        public float comboCancelTime; // この時刻以降、先行入力で次段へ滑らかに派生可能
        public float slashGuardStart;
        public float slashGuardEnd;
        public float damageMultiplier;
        public float staminaMultiplier;
        public float rangeMultiplier;
        public float guardPenetration;
        public float guardStaminaDamage;
        public float lungeSpeed;

        public float TotalDuration => windup + active + recovery;

        public static AttackDefinition BuildSlash(WeaponData weapon, SlashDirection direction, float staminaAttackSpeedMult, int comboStep = 0)
        {
            float spd = weapon.attackSpeed * staminaAttackSpeedMult;
            bool isFinisher = comboStep >= 2 || direction == SlashDirection.Overhead;

            float baseWindup = comboStep == 0 ? 0.28f :
                               comboStep == 1 ? 0.22f :
                               0.30f;
            if (direction == SlashDirection.Overhead && comboStep == 0) baseWindup = 0.34f;

            float baseActive = 0.14f;
            float baseRecovery = (isFinisher ? 0.40f : 0.26f) * weapon.recoveryPenalty;

            float windup = baseWindup / spd;
            float active = baseActive / spd;
            float recovery = baseRecovery / spd;

            return new AttackDefinition
            {
                kind = AttackKind.Slash,
                direction = direction,
                comboStep = comboStep,
                windup = windup,
                active = active,
                recovery = recovery,
                comboCancelTime = windup + active + recovery * 0.28f,
                slashGuardStart = (baseWindup * 0.45f) / spd,
                slashGuardEnd = (baseWindup * 0.45f) / spd + weapon.slashGuardWindow,
                damageMultiplier = comboStep == 2 ? 1.24f : (comboStep == 1 ? 1.06f : (direction == SlashDirection.Overhead ? 1.15f : 1.0f)),
                staminaMultiplier = comboStep == 2 ? 1.15f : (comboStep == 1 ? 0.90f : 1.0f),
                rangeMultiplier = 1.0f,
                guardPenetration = 0f,
                guardStaminaDamage = weapon.guardStaminaCost * (isFinisher ? 1.28f : 1.10f),
                lungeSpeed = comboStep == 2 ? 4.4f : 3.4f
            };
        }

        public static AttackDefinition BuildThrust(WeaponData weapon, float staminaAttackSpeedMult)
        {
            float spd = weapon.attackSpeed * staminaAttackSpeedMult;
            float windup = 0.30f / spd;
            float active = 0.14f / spd;
            float recovery = (0.34f * weapon.recoveryPenalty) / spd;
            return new AttackDefinition
            {
                kind = AttackKind.Thrust,
                direction = SlashDirection.Thrust,
                comboStep = 0,
                windup = windup,
                active = active,
                recovery = recovery,
                comboCancelTime = windup + active + recovery * 0.32f,
                slashGuardStart = 0.18f / spd,
                slashGuardEnd = 0.18f / spd + weapon.slashGuardWindow * 0.65f,
                damageMultiplier = 0.95f,
                staminaMultiplier = 1.0f,
                rangeMultiplier = 1.16f,
                guardPenetration = weapon.thrustGuardPenetration,
                guardStaminaDamage = weapon.guardStaminaCost * 1.35f,
                lungeSpeed = 5.0f
            };
        }

        public static AttackDefinition BuildKick()
        {
            return new AttackDefinition
            {
                kind = AttackKind.Kick,
                direction = SlashDirection.Thrust,
                comboStep = 0,
                windup = 0.20f,
                active = 0.14f,
                recovery = 0.32f,
                comboCancelTime = 0.44f,
                slashGuardStart = -1f,
                slashGuardEnd = -1f,
                damageMultiplier = 0.28f,
                staminaMultiplier = 1.0f,
                rangeMultiplier = 0.66f,
                guardPenetration = 1.0f,
                guardStaminaDamage = 38f,
                lungeSpeed = 3.8f
            };
        }

        public static AttackDefinition BuildJujutsu()
        {
            return new AttackDefinition
            {
                kind = AttackKind.Jujutsu,
                direction = SlashDirection.Right,
                comboStep = 0,
                windup = 0.18f,
                active = 0.16f,
                recovery = 0.40f,
                comboCancelTime = 0.50f,
                slashGuardStart = -1f,
                slashGuardEnd = -1f,
                damageMultiplier = 0.65f,
                staminaMultiplier = 0.85f,
                rangeMultiplier = 0.62f,
                guardPenetration = 1.0f,
                guardStaminaDamage = 32f,
                lungeSpeed = 4.2f
            };
        }

        public static AttackDefinition BuildIaiCounter(WeaponData weapon)
        {
            float windup = 0.10f;
            float active = 0.18f;
            float recovery = 0.72f * weapon.iaiPostRecoveryMultiplier;
            return new AttackDefinition
            {
                kind = AttackKind.IaiCounter,
                direction = SlashDirection.Right,
                comboStep = 0,
                windup = windup,
                active = active,
                recovery = recovery,
                comboCancelTime = windup + active + recovery * 0.75f,
                slashGuardStart = 0f,
                slashGuardEnd = 0.22f,
                damageMultiplier = 1.85f,
                staminaMultiplier = weapon.iaiStaminaMultiplier,
                rangeMultiplier = 1.22f,
                guardPenetration = 0.50f,
                guardStaminaDamage = 36f,
                lungeSpeed = 8.4f
            };
        }
    }
}
