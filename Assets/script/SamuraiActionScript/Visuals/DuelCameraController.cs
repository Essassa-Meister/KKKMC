using UnityEngine;
using UnityEngine.InputSystem;

namespace SamuraiAction
{
    /// <summary>
    /// 自由視点（マウス回転）＋ ゼルダの伝説 BotW 風ロックオンカメラ。
    /// ・ロックオン開始時に敵が画面左なら自機を右寄り（敵が右なら自機を左寄り）に配置
    /// ・自機の画面中央からのオフセットは控えめに保ち、敵の視認性を最優先
    /// ・一度決まった左右の位置関係はロックオン解除まで入れ替わらない
    /// ・近距離では横から回り込む低い決闘アングル、遠距離では上から覗き込む俯瞰アングルへ滑らかに遷移
    /// </summary>
    public class DuelCameraController : MonoBehaviour
    {
        [SerializeField] private FighterController player;
        [SerializeField] private FighterController enemy;

        [Header("自由視点設定")]
        [SerializeField] private float freeDistance = 4.6f;
        [SerializeField] private float pivotHeight = 1.48f;
        [SerializeField] private float freeShoulderOffset = 0.40f;
        [SerializeField] private float mouseSensitivity = 0.16f;
        [SerializeField] private float minPitch = -18f;
        [SerializeField] private float maxPitch = 58f;

        [Header("BotW風ロックオン設定")]
        [SerializeField] private float closeDistThreshold = 2.0f;
        [SerializeField] private float farDistThreshold = 8.5f;
        [SerializeField] private float closeOrbitAngle = 32f;    // 近距離：横から見せる角度
        [SerializeField] private float farOrbitAngle = 11f;      // 遠距離：やや背面寄り
        [SerializeField] private float closeCamHeight = 1.55f;   // 近距離：低め
        [SerializeField] private float farCamHeight = 3.85f;     // 遠距離：上から覗き込む高さ
        [SerializeField] private float closeCamDistance = 4.15f;
        [SerializeField] private float farCamDistance = 5.55f;
        [SerializeField] private float smoothSpeed = 10.5f;

        private float yaw = 0f;
        private float pitch = 14f;
        private bool isLockedOn = false;
        /// <summary>+1 = 自機をやや右・敵を左に映す / -1 = 自機をやや左・敵を右に映す（ロック解除まで不変）</summary>
        private float lockPlayerSide = 1f;
        private float shakeMagnitude = 0f;
        private float zoomPulse = 0f;
        private bool cursorLocked = true;

        public bool IsLockedOn => isLockedOn;
        public float LockPlayerSide => lockPlayerSide;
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
            bool nextState = locked && enemy != null && enemy.State != FighterState.Dead;

            // ロックオン開始の瞬間だけ左右位置を決定し、解除するまで絶対に入れ替えない
            if (nextState && !isLockedOn && player != null && enemy != null)
            {
                Camera cam = GetComponent<Camera>();
                if (cam != null)
                {
                    Vector3 vp = cam.WorldToViewportPoint(enemy.transform.position + Vector3.up * 1.15f);
                    if (vp.z > 0.01f && Mathf.Abs(vp.x - 0.5f) > 0.015f)
                    {
                        // 敵が画面左側(vp.x < 0.5)なら自機を右(+1)、敵が右側なら自機を左(-1)
                        lockPlayerSide = vp.x < 0.5f ? 1f : -1f;
                    }
                    else
                    {
                        Vector3 toEnemy = (enemy.transform.position - player.transform.position).normalized;
                        float sideDot = Vector3.Dot(transform.right, toEnemy);
                        lockPlayerSide = sideDot <= 0f ? 1f : -1f;
                    }
                }
                else
                {
                    lockPlayerSide = 1f;
                }
            }

            isLockedOn = nextState;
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
                    shakeMagnitude = 0.20f;
                    zoomPulse = 0.45f;
                    break;
                case CombatResultType.GuardBreak:
                case CombatResultType.JujutsuThrow:
                    shakeMagnitude = 0.14f;
                    zoomPulse = 0.22f;
                    break;
                case CombatResultType.SlashDeflect:
                    shakeMagnitude = 0.09f;
                    break;
                default:
                    shakeMagnitude = 0.045f;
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

            if (isLockedOn && (enemy == null || enemy.State == FighterState.Dead))
            {
                SetLockedOn(false);
            }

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
            Vector3 pPos = player.transform.position;
            Vector3 desiredPos;
            Vector3 lookTarget;

            if (isLockedOn && enemy != null && enemy.State != FighterState.Dead)
            {
                Vector3 ePos = enemy.transform.position;
                Vector3 toEnemy = ePos - pPos;
                toEnemy.y = 0f;
                float dist = toEnemy.magnitude;
                Vector3 axis = dist > 0.01f ? toEnemy / dist : player.transform.forward;
                Vector3 right = Vector3.Cross(Vector3.up, axis);

                // 距離比率：0 = 近距離（横から低いアングル）、1 = 遠距離（上から覗き込む俯瞰）
                float distT = Mathf.Clamp01(Mathf.InverseLerp(closeDistThreshold, farDistThreshold, dist));
                float orbitAngle = Mathf.Lerp(closeOrbitAngle, farOrbitAngle, distT);
                float camHeight = Mathf.Lerp(closeCamHeight, farCamHeight, distT);
                float camDist = Mathf.Lerp(closeCamDistance, farCamDistance, distT) - zoomPulse;

                // lockPlayerSide = +1（自機右・敵左）のとき、カメラは P→E 軸の左へ回り込む
                Vector3 backSwung = Quaternion.AngleAxis(orbitAngle * lockPlayerSide, Vector3.up) * (-axis);
                // 自機のセンターラインからのオフセットを控えめにするため、カメラ起点と注視点を微調整
                Vector3 anchorPos = Vector3.Lerp(pPos, ePos, Mathf.Lerp(0.18f, 0.24f, distT));
                desiredPos = anchorPos + backSwung * Mathf.Max(2.6f, camDist) + Vector3.up * camHeight;

                // 注視点：自機が画面端へ寄りすぎず、かつ敵が自機に隠れない絶妙な割合
                float lookBlend = Mathf.Lerp(0.46f, 0.56f, distT);
                float subtleCenterPull = Mathf.Lerp(0.18f, 0.08f, distT) * lockPlayerSide;
                lookTarget = Vector3.Lerp(pPos, ePos, lookBlend) + right * subtleCenterPull + Vector3.up * Mathf.Lerp(1.18f, 1.05f, distT);

                // 解除時に視点が飛ばないよう yaw / pitch を追跡同期
                Vector3 lookDir = (lookTarget - desiredPos).normalized;
                float targetYaw = Mathf.Atan2(lookDir.x, lookDir.z) * Mathf.Rad2Deg;
                float targetPitch = -Mathf.Asin(Mathf.Clamp(lookDir.y, -0.95f, 0.95f)) * Mathf.Rad2Deg;
                yaw = Mathf.LerpAngle(yaw, targetYaw, 10f * dt);
                pitch = Mathf.Lerp(pitch, Mathf.Clamp(targetPitch, minPitch, maxPitch), 10f * dt);
            }
            else
            {
                Vector3 pivot = pPos + Vector3.up * pivotHeight;
                Quaternion orbitRot = Quaternion.Euler(pitch, yaw, 0f);
                Vector3 backDir = orbitRot * Vector3.back;
                Vector3 rightDir = orbitRot * Vector3.right;
                float dist = Mathf.Max(2.5f, freeDistance - zoomPulse);

                desiredPos = pivot + backDir * dist + rightDir * (freeShoulderOffset * 0.55f);
                lookTarget = pivot + rightDir * (freeShoulderOffset * 0.20f) + (orbitRot * Vector3.forward) * 1.5f;
            }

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
