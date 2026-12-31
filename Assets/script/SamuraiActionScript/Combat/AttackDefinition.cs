namespace SamuraiAction
{
    public struct AttackDefinition
    {
        public AttackKind kind;
        public SlashDirection direction;
        public float windup;
        public float active;
        public float recovery;
        public float slashGuardStart;
        public float slashGuardEnd;
        public float damageMultiplier;
        public float staminaMultiplier;
        public float rangeMultiplier;
        public float guardPenetration;
        public float guardStaminaDamage;
        public float lungeSpeed;

        public float TotalDuration => windup + active + recovery;

        public static AttackDefinition BuildSlash(WeaponData weapon, SlashDirection direction, float staminaAttackSpeedMult)
        {
            float spd = weapon.attackSpeed * staminaAttackSpeedMult;
            float baseWindup = direction == SlashDirection.Overhead ? 0.38f : 0.31f;
            float baseActive = 0.13f;
            float baseRecovery = (direction == SlashDirection.Overhead ? 0.42f : 0.34f) * weapon.recoveryPenalty;

            return new AttackDefinition
            {
                kind = AttackKind.Slash,
                direction = direction,
                windup = baseWindup / spd,
                active = baseActive / spd,
                recovery = baseRecovery / spd,
                slashGuardStart = (baseWindup * 0.55f) / spd,
                slashGuardEnd = (baseWindup * 0.55f) / spd + weapon.slashGuardWindow,
                damageMultiplier = direction == SlashDirection.Overhead ? 1.18f : 1.0f,
                staminaMultiplier = direction == SlashDirection.Overhead ? 1.15f : 1.0f,
                rangeMultiplier = 1.0f,
                guardPenetration = 0f,
                guardStaminaDamage = weapon.guardStaminaCost * 1.15f,
                lungeSpeed = 3.2f
            };
        }

        public static AttackDefinition BuildThrust(WeaponData weapon, float staminaAttackSpeedMult)
        {
            float spd = weapon.attackSpeed * staminaAttackSpeedMult;
            return new AttackDefinition
            {
                kind = AttackKind.Thrust,
                direction = SlashDirection.Thrust,
                windup = 0.35f / spd,
                active = 0.14f / spd,
                recovery = (0.38f * weapon.recoveryPenalty) / spd,
                slashGuardStart = 0.22f / spd,
                slashGuardEnd = 0.22f / spd + weapon.slashGuardWindow * 0.65f,
                damageMultiplier = 0.92f,
                staminaMultiplier = 1.05f,
                rangeMultiplier = 1.18f,
                guardPenetration = weapon.thrustGuardPenetration,
                guardStaminaDamage = weapon.guardStaminaCost * 1.35f,
                lungeSpeed = 4.6f
            };
        }

        public static AttackDefinition BuildKick()
        {
            return new AttackDefinition
            {
                kind = AttackKind.Kick,
                direction = SlashDirection.Thrust,
                windup = 0.22f,
                active = 0.14f,
                recovery = 0.36f,
                slashGuardStart = -1f,
                slashGuardEnd = -1f,
                damageMultiplier = 0.28f,
                staminaMultiplier = 1.0f,
                rangeMultiplier = 0.72f,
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
                windup = 0.20f,
                active = 0.16f,
                recovery = 0.44f,
                slashGuardStart = -1f,
                slashGuardEnd = -1f,
                damageMultiplier = 0.65f,
                staminaMultiplier = 0.85f,
                rangeMultiplier = 0.66f,
                guardPenetration = 1.0f,
                guardStaminaDamage = 32f,
                lungeSpeed = 4.2f
            };
        }

        public static AttackDefinition BuildIaiCounter(WeaponData weapon)
        {
            return new AttackDefinition
            {
                kind = AttackKind.IaiCounter,
                direction = SlashDirection.Right,
                windup = 0.10f,
                active = 0.18f,
                recovery = 0.78f * weapon.iaiPostRecoveryMultiplier,
                slashGuardStart = 0f,
                slashGuardEnd = 0.22f,
                damageMultiplier = 1.85f,
                staminaMultiplier = weapon.iaiStaminaMultiplier,
                rangeMultiplier = 1.24f,
                guardPenetration = 0.50f,
                guardStaminaDamage = 36f,
                lungeSpeed = 8.2f
            };
        }
    }
}
