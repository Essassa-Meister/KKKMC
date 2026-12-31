using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// 硬派な決闘AI。
    /// ・間合い管理、旋回、スタミナ低下時の後退＆納刀回復
    /// ・方向予告付きの斬撃・突き・キック（ガード対策）
    /// ・武器特性に応じた行動（居合刀の居合構え、片手持ちの柔術、二刀流の連撃）
    /// </summary>
    [RequireComponent(typeof(FighterController))]
    public class SamuraiAIController : MonoBehaviour
    {
        [SerializeField] private float preferredRange = 2.6f;
        [SerializeField] private float decisionInterval = 0.28f;
        [SerializeField] private bool trainingMode = false;

        private FighterController fighter;
        private float decisionTimer = 0f;
        private float strafeDirection = 1f;
        private float strafeFlipTimer = 1.6f;
        private float actionCooldown = 0.5f;
        private float guardHoldTimer = 0f;
        private int trainingAttackCycle = 0;

        private void Awake()
        {
            fighter = GetComponent<FighterController>();
        }

        public void ResetAI()
        {
            decisionTimer = 0.25f;
            actionCooldown = 0.7f;
            guardHoldTimer = 0f;
            trainingAttackCycle = 0;
        }

        public void SetTrainingMode(bool enabled)
        {
            trainingMode = enabled;
            guardHoldTimer = 0f;
            actionCooldown = 0.6f;
        }

        private void Update()
        {
            if (fighter.Opponent == null || fighter.State == FighterState.Dead) return;
            if (DuelGameManager.Instance != null && !DuelGameManager.Instance.IsFighting)
            {
                fighter.SetMoveInput(Vector3.zero, false);
                fighter.SetGuardHeld(false);
                return;
            }

            float dt = Time.deltaTime;
            actionCooldown -= dt;
            strafeFlipTimer -= dt;
            if (strafeFlipTimer <= 0f)
            {
                strafeFlipTimer = Random.Range(1.2f, 2.8f);
                strafeDirection = Random.value > 0.5f ? 1f : -1f;
            }

            if (guardHoldTimer > 0f)
            {
                guardHoldTimer -= dt;
                fighter.SetGuardHeld(true);
            }
            else
            {
                fighter.SetGuardHeld(false);
            }

            Vector3 toTarget = fighter.Opponent.transform.position - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            Vector3 fwd = dist > 0.01f ? toTarget.normalized : transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            if (trainingMode)
            {
                UpdateTrainingMode(fwd, dist);
                return;
            }

            decisionTimer -= dt;
            if (decisionTimer <= 0f)
            {
                decisionTimer = decisionInterval;
                MakeTacticalDecision(dist);
            }

            // 移動ベクトル
            float targetRange = Mathf.Min(preferredRange, fighter.CurrentWeapon.reach * 0.96f);
            Vector3 move = Vector3.zero;
            bool dash = false;

            if (fighter.Stamina.Ratio < 0.25f)
            {
                move = -fwd * 0.95f + right * (strafeDirection * 0.45f);
                dash = false;
            }
            else if (dist > targetRange + 0.9f)
            {
                move = fwd + right * (strafeDirection * 0.2f);
                dash = dist > 5.0f && fighter.Stamina.Ratio > 0.55f;
            }
            else if (dist < 1.35f)
            {
                move = -fwd * 0.65f + right * (strafeDirection * 0.55f);
            }
            else
            {
                move = right * (strafeDirection * 0.72f);
            }

            fighter.SetMoveInput(move, dash);
        }

        private void UpdateTrainingMode(Vector3 fwd, float dist)
        {
            if (dist > fighter.CurrentWeapon.reach * 0.9f)
            {
                fighter.SetMoveInput(fwd * 0.65f, false);
            }
            else
            {
                fighter.SetMoveInput(Vector3.zero, false);
            }

            if (actionCooldown <= 0f && dist <= fighter.CurrentWeapon.reach * 1.15f)
            {
                SlashDirection dir = (SlashDirection)(trainingAttackCycle % 4);
                trainingAttackCycle++;
                if (dir == SlashDirection.Thrust) fighter.TryThrust();
                else fighter.TrySlash(dir);
                actionCooldown = 2.0f;
            }
        }

        private void MakeTacticalDecision(float dist)
        {
            FighterController opp = fighter.Opponent;
            float reach = fighter.CurrentWeapon.reach;

            // スタミナが極端に減ったら距離を取って納刀回復
            if (fighter.Stamina.Ratio < 0.24f && !fighter.IsSheathed && dist > 3.2f)
            {
                fighter.TryToggleSheathe();
                return;
            }

            // 納刀中に相手が接近してきたら抜刀 or 居合待機
            if (fighter.IsSheathed && dist < reach * 1.35f)
            {
                if (fighter.CurrentWeapon.supportsIaiCounter)
                {
                    guardHoldTimer = 0.65f;
                    if (opp.IsWindingUpAttack && Random.value < 0.62f)
                    {
                        SlashDirection dir = SamuraiLabels.GetRequiredIaiDodgeDirection(opp.CurrentAttack.direction);
                        if (Random.value < 0.2f) dir = (SlashDirection)(((int)dir + 1) % 3); // 時々読み違いさせる
                        fighter.TryIaiDodge(dir);
                        actionCooldown = 0.9f;
                    }
                    return;
                }
                else
                {
                    fighter.TryToggleSheathe();
                }
            }

            // 相手の攻撃予告への防御反応
            if (opp.IsWindingUpAttack && dist < opp.CurrentWeapon.reach * 1.25f)
            {
                float guardChance = fighter.Stamina.Ratio > 0.3f ? 0.56f : 0.25f;
                if (Random.value < guardChance)
                {
                    guardHoldTimer = 0.48f;
                    return;
                }
                else if (fighter.Stamina.Ratio > 0.42f && Random.value < 0.24f)
                {
                    // たまに斬り合いの一瞬の弾きを狙う
                    fighter.TrySlash((SlashDirection)Random.Range(0, 3));
                    actionCooldown = 0.6f;
                    return;
                }
            }

            if (actionCooldown > 0f) return;

            // 間合い内の攻撃判断
            if (dist <= reach * 1.06f && fighter.Stamina.Ratio > 0.22f)
            {
                // 相手がガード固めならキックか柔術
                if (opp.State == FighterState.Guarding)
                {
                    if (fighter.CurrentWeapon.allowsJujutsu && dist <= reach * 0.72f && Random.value < 0.55f)
                    {
                        fighter.TryJujutsu();
                        actionCooldown = 0.9f;
                        return;
                    }
                    if (dist <= reach * 0.78f && Random.value < 0.50f)
                    {
                        fighter.TryKick();
                        actionCooldown = 0.85f;
                        return;
                    }
                    if (Random.value < 0.45f)
                    {
                        fighter.TryThrust();
                        actionCooldown = 0.78f;
                        return;
                    }
                }

                float roll = Random.value;
                if (roll < 0.22f)
                {
                    fighter.TryThrust();
                }
                else if (roll < 0.34f && dist <= reach * 0.76f)
                {
                    fighter.TryKick();
                }
                else if (roll < 0.44f && fighter.CurrentWeapon.allowsJujutsu && dist <= reach * 0.70f)
                {
                    fighter.TryJujutsu();
                }
                else
                {
                    SlashDirection slashDir = (SlashDirection)Random.Range(0, 3);
                    fighter.TrySlash(slashDir);
                }

                float baseCd = fighter.CurrentWeapon.weaponType == WeaponType.DualBlades ? 0.52f : 0.88f;
                actionCooldown = Random.Range(baseCd, baseCd + 0.55f);
            }
        }
    }
}
