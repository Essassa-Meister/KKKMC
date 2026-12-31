using System;
using UnityEngine;

namespace SamuraiAction
{
    [RequireComponent(typeof(UnityEngine.CharacterController))]
    [RequireComponent(typeof(HealthSystem))]
    [RequireComponent(typeof(StaminaSystem))]
    public class FighterController : MonoBehaviour
    {
        [Header("基本設定")]
        [SerializeField] private bool isPlayer = true;
        [SerializeField] private string fighterName = "侍";
        [SerializeField] private WeaponData startingWeapon;
        [SerializeField] private WeaponType fallbackWeaponType = WeaponType.Katana;
        [SerializeField] private FighterController opponent;

        [Header("移動・スタミナ消費")]
        [SerializeField] private float baseMoveSpeed = 4.6f;
        [SerializeField] private float dashSpeedMultiplier = 1.62f;
        [SerializeField] private float dashStaminaPerSecond = 20f;
        [SerializeField] private float kickStaminaCost = 26f;
        [SerializeField] private float jujutsuStaminaCost = 18f;
        [SerializeField] private float iaiDodgeStaminaCost = 12f;
        [SerializeField] private float iaiDodgeDuration = 0.36f;
        [SerializeField] private float turnSpeed = 12f;
        [SerializeField] private float arenaRadius = 11.2f;
        [SerializeField] private float minSeparation = 1.05f;
        [SerializeField] private float gravity = -18f;

        private UnityEngine.CharacterController controller;
        private HealthSystem health;
        private StaminaSystem stamina;
        private WeaponData currentWeapon;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;

        private FighterState state = FighterState.Idle;
        private bool isSheathed = false;
        private bool isDashing = false;
        private float stateTimer = 0f;
        private float sheathProgress = 0f;
        private float verticalVelocity = 0f;
        private Vector3 moveInput = Vector3.zero;
        private Vector3 knockbackVelocity = Vector3.zero;
        private Vector3 lastDodgeMoveDir = Vector3.zero;
        private SlashDirection iaiDodgeDirection = SlashDirection.Overhead;
        private bool iaiCounterQueued = false;
        private AttackDefinition currentAttack;
        private bool attackHasHit = false;
        private float hitstunDuration = 0f;
        private bool wantGuard = false;
        private bool isLockedInput = false;

        // ロックオン状態（プレイヤー用。AIは常に相手を意識）
        private bool isLockedOnTarget = false;

        // 連撃（コンボ）＆先行入力バッファ
        private int comboStep = 0;
        private float comboResetTimer = 0f;
        private const float ComboResetWindow = 0.95f;
        private AttackKind? bufferedAttackKind = null;
        private SlashDirection bufferedSlashDirection = SlashDirection.Right;
        private bool hasExplicitBufferedDirection = false;
        private float bufferExpireTimer = 0f;
        private const float InputBufferWindow = 0.42f;

        public bool IsPlayer => isPlayer;
        public string FighterName => fighterName;
        public HealthSystem Health => health;
        public StaminaSystem Stamina => stamina;
        public WeaponData CurrentWeapon => currentWeapon;
        public FighterController Opponent => opponent;
        public FighterState State => state;
        public bool IsSheathed => isSheathed;
        public bool IsDashing => isDashing;
        public bool IsLockedOnTarget => isLockedOnTarget;
        public float StateTimer => stateTimer;
        public float SheathProgress => sheathProgress;
        public AttackDefinition CurrentAttack => currentAttack;
        public SlashDirection IaiDodgeDirection => iaiDodgeDirection;
        public Vector3 MoveInput => moveInput;
        public int CurrentComboStep => comboStep;

        public bool IsInSlashGuardWindow =>
            (state == FighterState.Attacking || state == FighterState.IaiCounter) &&
            currentAttack.slashGuardEnd > currentAttack.slashGuardStart &&
            stateTimer >= currentAttack.slashGuardStart &&
            stateTimer <= currentAttack.slashGuardEnd;

        public bool IsWindingUpAttack =>
            (state == FighterState.Attacking || state == FighterState.IaiCounter || state == FighterState.Kicking || state == FighterState.Jujutsu) &&
            stateTimer < currentAttack.windup;

        public bool IsAttackActive =>
            (state == FighterState.Attacking || state == FighterState.IaiCounter || state == FighterState.Kicking || state == FighterState.Jujutsu) &&
            stateTimer >= currentAttack.windup &&
            stateTimer <= currentAttack.windup + currentAttack.active;

        public float EffectiveMoveSpeed
        {
            get
            {
                float speed = baseMoveSpeed * currentWeapon.moveSpeedMultiplier * stamina.MoveSpeedMultiplier;
                if (isSheathed) speed *= currentWeapon.sheathedMoveMultiplier;
                if (isDashing) speed *= dashSpeedMultiplier;
                if (state == FighterState.Guarding) speed *= 0.48f;
                if (state == FighterState.Sheathing) speed *= 0.35f;
                if (state == FighterState.IaiStance) speed *= 0.30f;
                return speed;
            }
        }

        public float EffectiveAttackSpeed => currentWeapon.attackSpeed * stamina.AttackSpeedMultiplier;
        public float EffectiveAttackDamage => currentWeapon.baseDamage * stamina.AttackDamageMultiplier;

        public event Action<WeaponData> OnWeaponChanged;
        public event Action<CombatResultType, Vector3, string, FighterController> OnCombatFeedback;
        public event Action<AttackDefinition> OnAttackStarted;
        public event Action<FighterController> OnDied;

        private void Awake()
        {
            controller = GetComponent<UnityEngine.CharacterController>();
            health = GetComponent<HealthSystem>();
            stamina = GetComponent<StaminaSystem>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;

            // AIは常に相手を意識、プレイヤーは自由視点（デフォルト非ロックオン）
            isLockedOnTarget = !isPlayer;

            if (startingWeapon != null)
            {
                currentWeapon = Instantiate(startingWeapon);
            }
            else
            {
                currentWeapon = WeaponDataFactory.CreateRuntime(fallbackWeaponType);
            }

            health.OnDied += HandleDied;
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.OnDied -= HandleDied;
            }
        }

        public void SetOpponent(FighterController target)
        {
            opponent = target;
        }

        public void SetLockedOn(bool locked)
        {
            isLockedOnTarget = locked;
        }

        public void SetInputLocked(bool locked)
        {
            isLockedInput = locked;
            if (locked)
            {
                moveInput = Vector3.zero;
                wantGuard = false;
                isDashing = false;
                ClearBuffer();
            }
        }

        public void EquipWeapon(WeaponData weaponAsset, WeaponType fallbackType)
        {
            if (weaponAsset != null)
            {
                currentWeapon = Instantiate(weaponAsset);
            }
            else
            {
                currentWeapon = WeaponDataFactory.CreateRuntime(fallbackType);
            }

            if (state == FighterState.Sheathing || state == FighterState.IaiStance || state == FighterState.IaiDodge)
            {
                state = isSheathed ? FighterState.Sheathed : FighterState.Idle;
                stateTimer = 0f;
                sheathProgress = 0f;
            }

            comboStep = 0;
            ClearBuffer();
            OnWeaponChanged?.Invoke(currentWeapon);
        }

        public void ResetFighter()
        {
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            controller.enabled = wasEnabled;

            health.ResetHealth();
            stamina.ResetStamina();
            state = FighterState.Idle;
            isSheathed = false;
            isDashing = false;
            stateTimer = 0f;
            sheathProgress = 0f;
            knockbackVelocity = Vector3.zero;
            moveInput = Vector3.zero;
            wantGuard = false;
            iaiCounterQueued = false;
            attackHasHit = false;
            isLockedInput = false;
            comboStep = 0;
            comboResetTimer = 0f;
            ClearBuffer();
            isLockedOnTarget = !isPlayer;
        }

        private void ClearBuffer()
        {
            bufferedAttackKind = null;
            hasExplicitBufferedDirection = false;
            bufferExpireTimer = 0f;
        }

        private void HandleDied()
        {
            state = FighterState.Dead;
            isDashing = false;
            wantGuard = false;
            moveInput = Vector3.zero;
            ClearBuffer();
            OnDied?.Invoke(this);
        }

        #region Public Action Commands

        public void SetMoveInput(Vector3 worldDir, bool dashHeld)
        {
            if (isLockedInput || state == FighterState.Dead)
            {
                moveInput = Vector3.zero;
                isDashing = false;
                return;
            }

            moveInput = worldDir.sqrMagnitude > 1f ? worldDir.normalized : worldDir;

            bool canDash = dashHeld &&
                           moveInput.sqrMagnitude > 0.08f &&
                           (state == FighterState.Idle || state == FighterState.Moving || state == FighterState.Sheathed) &&
                           stamina.HasEnoughForAction(0.05f);
            isDashing = canDash;
        }

        public void SetGuardHeld(bool held)
        {
            if (isLockedInput || state == FighterState.Dead)
            {
                wantGuard = false;
                return;
            }

            wantGuard = held;

            if (held && state == FighterState.Sheathed && currentWeapon.supportsIaiCounter)
            {
                state = FighterState.IaiStance;
                stateTimer = 0f;
            }
            else if (!held && state == FighterState.IaiStance)
            {
                state = FighterState.Sheathed;
                stateTimer = 0f;
            }
            else if (held && (state == FighterState.Idle || state == FighterState.Moving || state == FighterState.Sheathed))
            {
                if (isSheathed) isSheathed = false;
                state = FighterState.Guarding;
                stateTimer = 0f;
            }
            else if (!held && state == FighterState.Guarding)
            {
                state = FighterState.Idle;
                stateTimer = 0f;
            }
        }

        public bool TrySlash(SlashDirection direction, bool explicitDirection = false)
        {
            if (isLockedInput || state == FighterState.Dead) return false;

            // 攻撃中に連打した場合は先行入力としてキューに入れ、滑らかに次段コンボへ繋げる
            if (IsInAttackState())
            {
                bufferedAttackKind = AttackKind.Slash;
                bufferedSlashDirection = direction;
                hasExplicitBufferedDirection = explicitDirection;
                bufferExpireTimer = InputBufferWindow;
                return true;
            }

            if (!CanStartAction()) return false;

            // 居合刀で納刀状態からの攻撃＝大振り居合斬り（隙・スタミナ消費大）
            if (isSheathed && currentWeapon.supportsIaiCounter)
            {
                return StartIaiCounter(false);
            }

            return ExecuteSlash(direction, explicitDirection);
        }

        private bool ExecuteSlash(SlashDirection direction, bool explicitDirection)
        {
            if (isSheathed) isSheathed = false;
            if (!stamina.HasEnoughForAction(0.04f)) return false;

            int step = comboResetTimer > 0f ? comboStep : 0;
            SlashDirection actualDir = explicitDirection ? direction : GetComboDirection(step);

            currentAttack = AttackDefinition.BuildSlash(currentWeapon, actualDir, stamina.AttackSpeedMultiplier, step);
            float cost = currentWeapon.attackStaminaCost * currentAttack.staminaMultiplier;
            stamina.Consume(cost, 0.65f);

            comboStep = (step + 1) % 3;
            comboResetTimer = currentAttack.TotalDuration + ComboResetWindow;

            EnterAttackState(FighterState.Attacking);
            return true;
        }

        private SlashDirection GetComboDirection(int step)
        {
            // 1段目：右→左の横薙ぎ、2段目：左→右の返し斬り、3段目：兜割り（上段）
            switch (step)
            {
                case 0: return SlashDirection.Right;
                case 1: return SlashDirection.Left;
                default: return SlashDirection.Overhead;
            }
        }

        public bool TryThrust()
        {
            if (isLockedInput || state == FighterState.Dead) return false;

            if (IsInAttackState())
            {
                bufferedAttackKind = AttackKind.Thrust;
                bufferExpireTimer = InputBufferWindow;
                return true;
            }

            if (!CanStartAction()) return false;
            return ExecuteThrust();
        }

        private bool ExecuteThrust()
        {
            if (isSheathed) isSheathed = false;
            if (!stamina.HasEnoughForAction(0.05f)) return false;

            currentAttack = AttackDefinition.BuildThrust(currentWeapon, stamina.AttackSpeedMultiplier);
            float cost = currentWeapon.attackStaminaCost * currentAttack.staminaMultiplier;
            stamina.Consume(cost, 0.70f);
            comboStep = 1;
            comboResetTimer = currentAttack.TotalDuration + ComboResetWindow;
            EnterAttackState(FighterState.Attacking);
            return true;
        }

        public bool TryKick()
        {
            if (isLockedInput || state == FighterState.Dead) return false;

            if (IsInAttackState())
            {
                bufferedAttackKind = AttackKind.Kick;
                bufferExpireTimer = InputBufferWindow;
                return true;
            }

            if (!CanStartAction()) return false;
            return ExecuteKick();
        }

        private bool ExecuteKick()
        {
            if (!stamina.HasEnoughForAction(0.07f)) return false;

            currentAttack = AttackDefinition.BuildKick();
            stamina.Consume(kickStaminaCost, 0.76f);
            comboStep = 0;
            EnterAttackState(FighterState.Kicking);
            return true;
        }

        public bool TryJujutsu()
        {
            if (!currentWeapon.allowsJujutsu) return false;
            if (isLockedInput || state == FighterState.Dead) return false;

            if (IsInAttackState())
            {
                bufferedAttackKind = AttackKind.Jujutsu;
                bufferExpireTimer = InputBufferWindow;
                return true;
            }

            if (!CanStartAction()) return false;
            return ExecuteJujutsu();
        }

        private bool ExecuteJujutsu()
        {
            if (!stamina.HasEnoughForAction(0.05f)) return false;

            currentAttack = AttackDefinition.BuildJujutsu();
            stamina.Consume(jujutsuStaminaCost, 0.68f);
            comboStep = 0;
            EnterAttackState(FighterState.Jujutsu);
            return true;
        }

        public bool TryIaiDodge(SlashDirection direction)
        {
            if (!currentWeapon.supportsIaiCounter) return false;
            if (state != FighterState.Sheathed && state != FighterState.IaiStance) return false;
            if (!stamina.HasEnoughForAction(0.04f)) return false;

            stamina.Consume(iaiDodgeStaminaCost, 0.45f);
            iaiDodgeDirection = direction;
            state = FighterState.IaiDodge;
            stateTimer = 0f;
            iaiCounterQueued = false;

            Vector3 right = transform.right;
            switch (direction)
            {
                case SlashDirection.Left: lastDodgeMoveDir = -right; break;
                case SlashDirection.Right: lastDodgeMoveDir = right; break;
                case SlashDirection.Overhead: lastDodgeMoveDir = -transform.forward; break;
                default: lastDodgeMoveDir = -right; break;
            }
            return true;
        }

        public bool TryToggleSheathe()
        {
            if (isLockedInput || state == FighterState.Dead) return false;
            if (state != FighterState.Idle && state != FighterState.Moving && state != FighterState.Sheathed && state != FighterState.IaiStance)
                return false;

            if (isSheathed)
            {
                isSheathed = false;
                state = FighterState.Idle;
                stateTimer = 0f;
                sheathProgress = 0f;
                return true;
            }

            state = FighterState.Sheathing;
            stateTimer = 0f;
            sheathProgress = 0f;
            isDashing = false;
            ClearBuffer();
            return true;
        }

        private bool StartIaiCounter(bool fromPerfectDodge)
        {
            isSheathed = false;
            currentAttack = AttackDefinition.BuildIaiCounter(currentWeapon);
            if (!fromPerfectDodge)
            {
                currentAttack.windup = 0.22f;
            }
            float cost = currentWeapon.attackStaminaCost * currentAttack.staminaMultiplier;
            stamina.Consume(cost, 1.0f);
            comboStep = 0;
            EnterAttackState(FighterState.IaiCounter);
            return true;
        }

        private bool IsInAttackState()
        {
            return state == FighterState.Attacking ||
                   state == FighterState.IaiCounter ||
                   state == FighterState.Kicking ||
                   state == FighterState.Jujutsu;
        }

        private bool CanStartAction()
        {
            if (isLockedInput || state == FighterState.Dead) return false;
            return state == FighterState.Idle ||
                   state == FighterState.Moving ||
                   state == FighterState.Sheathed ||
                   state == FighterState.IaiStance ||
                   state == FighterState.Guarding;
        }

        private void EnterAttackState(FighterState targetState)
        {
            state = targetState;
            stateTimer = 0f;
            attackHasHit = false;
            isDashing = false;
            ClearBuffer();

            if (isLockedOnTarget)
            {
                FaceOpponentImmediate();
            }
            else if (moveInput.sqrMagnitude > 0.08f)
            {
                // 非ロックオン時は移動方向（または前）に素直に振り抜く
                transform.rotation = Quaternion.LookRotation(moveInput.normalized);
            }

            OnAttackStarted?.Invoke(currentAttack);
        }

        #endregion

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (comboResetTimer > 0f)
            {
                comboResetTimer -= dt;
                if (comboResetTimer <= 0f) comboStep = 0;
            }

            if (bufferExpireTimer > 0f)
            {
                bufferExpireTimer -= dt;
                if (bufferExpireTimer <= 0f) ClearBuffer();
            }

            UpdateFacing(dt);
            UpdateStateMachine(dt);
            UpdateStamina(dt);
            ApplyMovementAndConstraints(dt);
        }

        private void UpdateFacing(float dt)
        {
            if (state == FighterState.Dead) return;
            if (IsInAttackState() && stateTimer > currentAttack.windup * 0.65f) return;
            if (state == FighterState.GuardBroken || state == FighterState.HitStun) return;

            Vector3 desiredForward = Vector3.zero;

            if (isLockedOnTarget && opponent != null)
            {
                Vector3 toOpp = opponent.transform.position - transform.position;
                toOpp.y = 0f;
                if (toOpp.sqrMagnitude > 0.001f) desiredForward = toOpp.normalized;
            }
            else if (moveInput.sqrMagnitude > 0.06f)
            {
                // 非ロックオン：ダークソウル同様、移動した方向へ自然に身体を向ける
                desiredForward = moveInput.normalized;
            }

            if (desiredForward.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredForward);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * dt);
            }
        }

        private void FaceOpponentImmediate()
        {
            if (opponent == null) return;
            Vector3 toOpp = opponent.transform.position - transform.position;
            toOpp.y = 0f;
            if (toOpp.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(toOpp.normalized);
            }
        }

        private void UpdateStateMachine(float dt)
        {
            stateTimer += dt;

            switch (state)
            {
                case FighterState.Idle:
                case FighterState.Moving:
                case FighterState.Sheathed:
                    if (wantGuard)
                    {
                        if (isSheathed && currentWeapon.supportsIaiCounter)
                        {
                            state = FighterState.IaiStance;
                            stateTimer = 0f;
                        }
                        else
                        {
                            isSheathed = false;
                            state = FighterState.Guarding;
                            stateTimer = 0f;
                        }
                        break;
                    }
                    if (!isSheathed)
                    {
                        state = moveInput.sqrMagnitude > 0.04f ? FighterState.Moving : FighterState.Idle;
                    }
                    break;

                case FighterState.Guarding:
                    if (!wantGuard)
                    {
                        state = FighterState.Idle;
                        stateTimer = 0f;
                    }
                    break;

                case FighterState.IaiStance:
                    if (!wantGuard)
                    {
                        state = FighterState.Sheathed;
                        stateTimer = 0f;
                    }
                    break;

                case FighterState.Sheathing:
                    sheathProgress = Mathf.Clamp01(stateTimer / Mathf.Max(0.1f, currentWeapon.sheathDuration));
                    if (wantGuard)
                    {
                        state = FighterState.Guarding;
                        stateTimer = 0f;
                        sheathProgress = 0f;
                        break;
                    }
                    if (stateTimer >= currentWeapon.sheathDuration)
                    {
                        isSheathed = true;
                        sheathProgress = 1f;
                        state = FighterState.Sheathed;
                        stateTimer = 0f;
                    }
                    break;

                case FighterState.IaiDodge:
                    if (iaiCounterQueued && stateTimer >= 0.14f)
                    {
                        iaiCounterQueued = false;
                        StartIaiCounter(true);
                        break;
                    }
                    if (stateTimer >= iaiDodgeDuration)
                    {
                        state = wantGuard ? FighterState.IaiStance : FighterState.Sheathed;
                        stateTimer = 0f;
                    }
                    break;

                case FighterState.Attacking:
                case FighterState.IaiCounter:
                case FighterState.Kicking:
                case FighterState.Jujutsu:
                    if (!attackHasHit && IsAttackActive)
                    {
                        TryHitOpponent();
                    }

                    // 先行入力があればキャンセルタイミングで滑らかに次段へ派生！
                    if (bufferedAttackKind.HasValue && stateTimer >= currentAttack.comboCancelTime)
                    {
                        AttackKind next = bufferedAttackKind.Value;
                        SlashDirection dir = bufferedSlashDirection;
                        bool explicitDir = hasExplicitBufferedDirection;
                        ClearBuffer();

                        bool started = false;
                        switch (next)
                        {
                            case AttackKind.Slash: started = ExecuteSlash(dir, explicitDir); break;
                            case AttackKind.Thrust: started = ExecuteThrust(); break;
                            case AttackKind.Kick: started = ExecuteKick(); break;
                            case AttackKind.Jujutsu: started = ExecuteJujutsu(); break;
                        }
                        if (started) break;
                    }

                    if (stateTimer >= currentAttack.TotalDuration)
                    {
                        state = FighterState.Idle;
                        stateTimer = 0f;
                        if (wantGuard)
                        {
                            state = FighterState.Guarding;
                        }
                    }
                    break;

                case FighterState.HitStun:
                case FighterState.GuardBroken:
                    if (stateTimer >= hitstunDuration)
                    {
                        state = FighterState.Idle;
                        stateTimer = 0f;
                        if (wantGuard)
                        {
                            state = FighterState.Guarding;
                        }
                    }
                    break;

                case FighterState.Dead:
                    break;
            }
        }

        private void UpdateStamina(float dt)
        {
            if (state == FighterState.Dead) return;

            if (isDashing)
            {
                bool hitZero = stamina.Consume(dashStaminaPerSecond * dt, 0.45f);
                if (hitZero) isDashing = false;
                return;
            }

            bool allowRegen = state == FighterState.Idle ||
                              state == FighterState.Moving ||
                              state == FighterState.Sheathed ||
                              state == FighterState.IaiStance ||
                              state == FighterState.Sheathing ||
                              state == FighterState.Guarding;

            stamina.TickRecovery(
                dt,
                isSheathed,
                state == FighterState.Guarding,
                allowRegen,
                currentWeapon.staminaRegenMultiplier,
                currentWeapon.sheathedStaminaRegenMultiplier
            );
        }

        private void TryHitOpponent()
        {
            if (opponent == null || opponent.State == FighterState.Dead) return;

            Vector3 toOpp = opponent.transform.position - transform.position;
            toOpp.y = 0f;
            float dist = toOpp.magnitude;
            float effectiveRange = currentWeapon.reach * currentAttack.rangeMultiplier;
            if (dist > effectiveRange) return;

            Vector3 flatForward = transform.forward;
            flatForward.y = 0f;
            float angle = Vector3.Angle(flatForward.normalized, toOpp.normalized);
            if (angle > 64f) return;

            attackHasHit = true;

            float rawDamage = EffectiveAttackDamage * currentAttack.damageMultiplier;
            CombatResolution res = CombatResolver.Resolve(this, opponent, currentAttack, rawDamage);

            Vector3 hitPoint = (transform.position + opponent.transform.position) * 0.5f + Vector3.up * 1.25f;

            if (res.hpDamage > 0f)
            {
                opponent.Health.ApplyDamage(res.hpDamage);
            }
            if (res.defenderStaminaDrain > 0f)
            {
                opponent.Stamina.Consume(res.defenderStaminaDrain, 0.72f);
            }
            if (res.attackerStaminaDrain > 0f)
            {
                stamina.Consume(res.attackerStaminaDrain, 0.65f);
            }

            Vector3 pushDir = toOpp.sqrMagnitude > 0.001f ? toOpp.normalized : transform.forward;
            if (res.resultType == CombatResultType.GuardBreak || res.resultType == CombatResultType.JujutsuThrow || res.resultType == CombatResultType.KickGuardPierce)
            {
                opponent.AddKnockback(pushDir * 5.2f);
            }
            else if (res.resultType == CombatResultType.SlashDeflect)
            {
                AddKnockback(-pushDir * 3.0f);
                opponent.AddKnockback(pushDir * 3.0f);
            }
            else if (res.hpDamage > 0f || res.resultType == CombatResultType.Blocked)
            {
                opponent.AddKnockback(pushDir * 2.8f);
            }

            if (res.triggersIaiCounter)
            {
                opponent.iaiCounterQueued = true;
                ApplyStun(res.attackerStunDuration, false);
            }
            else
            {
                if (res.defenderStunDuration > 0f && opponent.State != FighterState.Dead)
                {
                    opponent.ApplyStun(res.defenderStunDuration, res.resultType == CombatResultType.GuardBreak);
                }
                if (res.attackerStunDuration > 0f && state != FighterState.Dead)
                {
                    ApplyStun(res.attackerStunDuration, false);
                }
            }

            if (DuelGameManager.Instance != null && res.hitstopDuration > 0f)
            {
                DuelGameManager.Instance.TriggerHitstop(res.hitstopDuration, res.resultType);
            }

            OnCombatFeedback?.Invoke(res.resultType, hitPoint, res.callout, opponent);
        }

        public void AddKnockback(Vector3 velocity)
        {
            knockbackVelocity += velocity;
        }

        public void ApplyStun(float duration, bool guardBreak)
        {
            if (state == FighterState.Dead) return;
            state = guardBreak ? FighterState.GuardBroken : FighterState.HitStun;
            stateTimer = 0f;
            hitstunDuration = duration;
            isDashing = false;
            ClearBuffer();
        }

        private void ApplyMovementAndConstraints(float dt)
        {
            Vector3 horizontalMove = Vector3.zero;

            switch (state)
            {
                case FighterState.Idle:
                case FighterState.Moving:
                case FighterState.Sheathed:
                case FighterState.Guarding:
                case FighterState.Sheathing:
                case FighterState.IaiStance:
                    horizontalMove = moveInput * EffectiveMoveSpeed;
                    break;

                case FighterState.IaiDodge:
                    float dodgeSpeed = stateTimer < iaiDodgeDuration * 0.65f ? 7.6f : 1.5f;
                    horizontalMove = lastDodgeMoveDir * dodgeSpeed;
                    break;

                case FighterState.Attacking:
                case FighterState.IaiCounter:
                case FighterState.Kicking:
                case FighterState.Jujutsu:
                    if (stateTimer >= currentAttack.windup * 0.45f && stateTimer <= currentAttack.windup + currentAttack.active)
                    {
                        horizontalMove = transform.forward * currentAttack.lungeSpeed;
                    }
                    break;
            }

            horizontalMove += knockbackVelocity;
            knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero, 10f * dt);

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            verticalVelocity += gravity * dt;

            Vector3 velocity = horizontalMove + Vector3.up * verticalVelocity;
            controller.Move(velocity * dt);

            if (opponent != null && state != FighterState.Dead)
            {
                Vector3 diff = transform.position - opponent.transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist > 0.001f && dist < minSeparation)
                {
                    Vector3 push = diff.normalized * ((minSeparation - dist) * 0.5f);
                    controller.Move(push);
                }
            }

            Vector3 flatPos = new Vector3(transform.position.x, 0f, transform.position.z);
            if (flatPos.magnitude > arenaRadius)
            {
                Vector3 clamped = flatPos.normalized * arenaRadius;
                Vector3 correction = clamped - flatPos;
                controller.Move(correction);
            }
        }
    }
}
