namespace SamuraiAction
{
    public struct CombatResolution
    {
        public CombatResultType resultType;
        public float hpDamage;
        public float defenderStaminaDrain;
        public float attackerStaminaDrain;
        public float defenderStunDuration;
        public float attackerStunDuration;
        public float hitstopDuration;
        public bool triggersIaiCounter;
        public string callout;
    }

    public static class CombatResolver
    {
        public static CombatResolution Resolve(FighterController attacker, FighterController defender, AttackDefinition attack, float rawDamage)
        {
            var res = new CombatResolution
            {
                resultType = CombatResultType.CleanHit,
                hpDamage = rawDamage,
                defenderStaminaDrain = 6f,
                attackerStaminaDrain = 0f,
                defenderStunDuration = 0.34f,
                attackerStunDuration = 0f,
                hitstopDuration = 0.06f,
                triggersIaiCounter = false,
                callout = ""
            };

            // 1. 居合見切り（納刀時のみ・攻撃方向に応じた回避）
            if (defender.State == FighterState.IaiDodge && attack.kind != AttackKind.Kick && attack.kind != AttackKind.Jujutsu)
            {
                SlashDirection requiredDir = SamuraiLabels.GetRequiredIaiDodgeDirection(attack.direction);
                if (defender.IaiDodgeDirection == requiredDir)
                {
                    res.resultType = CombatResultType.IaiPerfectDodge;
                    res.hpDamage = 0f;
                    res.defenderStaminaDrain = 0f;
                    res.attackerStaminaDrain = 10f;
                    res.defenderStunDuration = 0f;
                    res.attackerStunDuration = 0.25f;
                    res.hitstopDuration = 0.09f;
                    res.triggersIaiCounter = true;
                    res.callout = "居合見切り!";
                    return res;
                }
                else
                {
                    // 方向を読み違えるとカウンター失敗で痛手
                    res.resultType = CombatResultType.IaiWrongDirection;
                    res.hpDamage = rawDamage * 1.15f;
                    res.defenderStaminaDrain = 14f;
                    res.defenderStunDuration = 0.45f;
                    res.hitstopDuration = 0.08f;
                    res.callout = "見切り失敗!";
                    return res;
                }
            }

            // 2. キック：攻撃力は低いがガードを貫通し、スタミナを大きく削る
            if (attack.kind == AttackKind.Kick)
            {
                res.resultType = CombatResultType.KickGuardPierce;
                res.hpDamage = rawDamage;
                res.defenderStaminaDrain = attack.guardStaminaDamage;
                res.hitstopDuration = 0.06f;

                bool willBreak = defender.Stamina.CurrentStamina <= res.defenderStaminaDrain;
                res.defenderStunDuration = willBreak ? 1.15f : 0.48f;
                res.callout = willBreak ? "蹴り崩し!" : "蹴り貫通!";
                if (willBreak) res.resultType = CombatResultType.GuardBreak;
                return res;
            }

            // 3. 柔術（片手持ち専用）：ガードを崩して投げ・打撃を入れる
            if (attack.kind == AttackKind.Jujutsu)
            {
                res.resultType = CombatResultType.JujutsuThrow;
                res.hpDamage = rawDamage;
                res.defenderStaminaDrain = attack.guardStaminaDamage;
                res.defenderStunDuration = 0.85f;
                res.hitstopDuration = 0.09f;
                res.callout = "柔術崩し!";
                return res;
            }

            // 4. 斬りあいの一瞬のガード効果（弾き）
            if (defender.IsInSlashGuardWindow && (attack.kind == AttackKind.Slash || attack.kind == AttackKind.Thrust))
            {
                res.resultType = CombatResultType.SlashDeflect;
                res.hpDamage = attack.kind == AttackKind.Thrust ? rawDamage * 0.12f : 0f;
                res.defenderStaminaDrain = defender.CurrentWeapon.guardStaminaCost * 0.55f;
                res.attackerStaminaDrain = 10f;
                res.defenderStunDuration = 0.06f;
                res.attackerStunDuration = 0.24f;
                res.hitstopDuration = 0.085f;
                res.callout = "弾き!";
                return res;
            }

            // 5. 通常ガード / 二刀流の片刀ガード
            if (defender.State == FighterState.Guarding)
            {
                float guardCost = attack.guardStaminaDamage > 0f ? attack.guardStaminaDamage : defender.CurrentWeapon.guardStaminaCost;
                bool willBreak = defender.Stamina.CurrentStamina <= guardCost;

                if (willBreak)
                {
                    res.resultType = CombatResultType.GuardBreak;
                    res.hpDamage = rawDamage * (attack.guardPenetration > 0f ? 0.55f : 0.25f);
                    res.defenderStaminaDrain = guardCost;
                    res.defenderStunDuration = 1.25f;
                    res.hitstopDuration = 0.11f;
                    res.callout = "崩れ!";
                    return res;
                }

                if (attack.kind == AttackKind.Thrust || attack.guardPenetration > 0f)
                {
                    res.resultType = CombatResultType.ThrustChipBlock;
                    res.hpDamage = rawDamage * attack.guardPenetration;
                    res.defenderStaminaDrain = guardCost;
                    res.defenderStunDuration = 0.22f;
                    res.hitstopDuration = 0.065f;
                    res.callout = "突き貫通!";
                    return res;
                }

                res.resultType = CombatResultType.Blocked;
                res.hpDamage = 0f;
                res.defenderStaminaDrain = guardCost;
                res.defenderStunDuration = 0.14f;
                res.hitstopDuration = 0.055f;
                res.callout = "防御";
                return res;
            }

            // 6. 居合一閃ヒット
            if (attack.kind == AttackKind.IaiCounter)
            {
                res.resultType = CombatResultType.IaiCounterHit;
                res.hpDamage = rawDamage;
                res.defenderStaminaDrain = 20f;
                res.defenderStunDuration = 0.62f;
                res.hitstopDuration = 0.12f;
                res.callout = "居合一閃!";
                return res;
            }

            // 7. 通常直撃
            res.resultType = CombatResultType.CleanHit;
            res.callout = attack.kind == AttackKind.Thrust ? "突き!" : "";
            return res;
        }
    }
}
