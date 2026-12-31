using UnityEngine;
using UnityEngine.InputSystem;

namespace SamuraiAction
{
    /// <summary>
    /// 自由視点（マウスで回転）＆ロックオン切替対応カメラ。
    /// ・通常時はマウス移動で自由にプレイヤー周囲を見渡せる
    /// ・Q / 中クリックで敵にロックオン／解除（ダークソウル風）
    /// ・ロックオン解除時に視点が飛ばないようyaw/pitchを連続同期
    /// </summary>
    public class DuelCameraController : MonoBehaviour
    {
        [SerializeField] private FighterController player;
        [SerializeField] private FighterController enemy;

        [Header("距離・高さ")]
        [SerializeField] private float freeDistance = 4.5f;
        [SerializeField] private float lockDistance = 4.3f;
        [SerializeField] private float pivotHeight = 1.55f;
        [SerializeField] private float shoulderOffset = 0.55f;

        [Header("マウス感度・ピッチ制限")]
        [SerializeField] private float mouseSensitivity = 0.16f;
        [SerializeField] private float minPitch = -18f;
        [SerializeField] private float maxPitch = 58f;
        [SerializeField] private float smoothSpeed = 12f;

        private float yaw = 0f;
        private float pitch = 14f;
        private bool isLockedOn = false;
        private float shakeMagnitude = 0f;
        private float zoomPulse = 0f;
        private bool cursorLocked = true;

        public bool IsLockedOn => isLockedOn;
        public FighterController LockedTarget => isLockedOn ? enemy : null;

        public void SetTargets(FighterController p, FighterController e)
        {
            player = p;
            enemy = e;
            if (p != null)
            {
                yaw = p.transform.eulerAngles.y;
            }
        }

        private void Start()
        {
            if (player != null)
            {
                yaw = player.transform.eulerAngles.y;
                player.SetLockedOn(false);
            }

            if (DuelGameManager.Instance != null)
            {
                DuelGameManager.Instance.OnImpactPulse += HandleImpact;
                DuelGameManager.Instance.OnDuelReset += HandleDuelReset;
            }

            SetCursorLocked(true);
        }

        private void OnDestroy()
        {
            if (DuelGameManager.Instance != null)
            {
                DuelGameManager.Instance.OnImpactPulse -= HandleImpact;
                DuelGameManager.Instance.OnDuelReset -= HandleDuelReset;
            }
            SetCursorLocked(false);
        }

        public void ToggleLockOn()
        {
            if (enemy == null || enemy.State == FighterState.Dead)
            {
                SetLockedOn(false);
                return;
            }
            SetLockedOn(!isLockedOn);
        }

        public void SetLockedOn(bool locked)
        {
            isLockedOn = locked && enemy != null && enemy.State != FighterState.Dead;
            if (player != null)
            {
                player.SetLockedOn(isLockedOn);
            }
        }

        public void SetCursorLocked(bool locked)
        {
            cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleDuelReset()
        {
            SetLockedOn(false);
            if (player != null)
            {
                yaw = player.transform.eulerAngles.y;
                pitch = 14f;
            }
        }

        private void HandleImpact(CombatResultType type, Vector3 hitPoint)
        {
            switch (type)
            {
                case CombatResultType.IaiPerfectDodge:
                case CombatResultType.IaiCounterHit:
                    shakeMagnitude = 0.22f;
                    zoomPulse = 0.55f;
                    break;
                case CombatResultType.GuardBreak:
                case CombatResultType.JujutsuThrow:
                    shakeMagnitude = 0.16f;
                    zoomPulse = 0.26f;
                    break;
                case CombatResultType.SlashDeflect:
                    shakeMagnitude = 0.10f;
                    break;
                default:
                    shakeMagnitude = 0.05f;
                    break;
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(!cursorLocked);
            }
            else if (!cursorLocked && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
            }

            // 敵が死亡したら自動解除
            if (isLockedOn && (enemy == null || enemy.State == FighterState.Dead))
            {
                SetLockedOn(false);
            }

            // 非ロックオン時のみマウスで自由にカメラ回転
            if (!isLockedOn && cursorLocked && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * mouseSensitivity;
                pitch -= delta.y * mouseSensitivity;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }
        }

        private void LateUpdate()
        {
            if (player == null) return;

            float dt = Time.unscaledDeltaTime;
            Vector3 pivot = player.transform.position + Vector3.up * pivotHeight;
            Vector3 desiredPos;
            Vector3 lookTarget;

            if (isLockedOn && enemy != null && enemy.State != FighterState.Dead)
            {
                Vector3 toEnemy = enemy.transform.position - player.transform.position;
                toEnemy.y = 0f;
                if (toEnemy.sqrMagnitude < 0.01f) toEnemy = player.transform.forward;
                Vector3 axis = toEnemy.normalized;
                Vector3 right = Vector3.Cross(Vector3.up, axis);

                float dist = Vector3.Distance(player.transform.position, enemy.transform.position);
                float dynamicBack = Mathf.Clamp(lockDistance + (dist - 4f) * 0.18f - zoomPulse, 2.9f, 6.2f);

                desiredPos = pivot - axis * dynamicBack + right * shoulderOffset + Vector3.up * 0.72f;
                lookTarget = Vector3.Lerp(player.transform.position, enemy.transform.position, 0.62f) + Vector3.up * 1.18f;

                // 解除時に視点が飛ばないよう yaw / pitch を追跡同期
                Vector3 lookDir = (lookTarget - desiredPos).normalized;
                float targetYaw = Mathf.Atan2(lookDir.x, lookDir.z) * Mathf.Rad2Deg;
                float targetPitch = -Mathf.Asin(Mathf.Clamp(lookDir.y, -0.95f, 0.95f)) * Mathf.Rad2Deg;
                yaw = Mathf.LerpAngle(yaw, targetYaw, 10f * dt);
                pitch = Mathf.Lerp(pitch, Mathf.Clamp(targetPitch, minPitch, maxPitch), 10f * dt);
            }
            else
            {
                Quaternion orbitRot = Quaternion.Euler(pitch, yaw, 0f);
                Vector3 backDir = orbitRot * Vector3.back;
                Vector3 rightDir = orbitRot * Vector3.right;
                float dist = Mathf.Max(2.5f, freeDistance - zoomPulse);

                desiredPos = pivot + backDir * dist + rightDir * (shoulderOffset * 0.55f);
                lookTarget = pivot + rightDir * (shoulderOffset * 0.25f) + (orbitRot * Vector3.forward) * 1.5f;
            }

            // 床にめり込まない最低高さガード
            if (desiredPos.y < 0.55f) desiredPos.y = 0.55f;

            if (shakeMagnitude > 0.001f)
            {
                desiredPos += Random.insideUnitSphere * shakeMagnitude;
                shakeMagnitude = Mathf.Lerp(shakeMagnitude, 0f, 12f * dt);
            }
            zoomPulse = Mathf.Lerp(zoomPulse, 0f, 6f * dt);

            transform.position = Vector3.Lerp(transform.position, desiredPos, smoothSpeed * dt);
            Quaternion targetRot = Quaternion.LookRotation(lookTarget - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, (smoothSpeed + 2f) * dt);
        }
    }
}
