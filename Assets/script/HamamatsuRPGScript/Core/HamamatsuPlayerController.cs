using UnityEngine;
using UnityEngine.InputSystem;

namespace HamamatsuRPG
{
    /// <summary>
    /// 妖怪ウォッチ2風の3DタウンRPG主人公コントローラー（New Input System対応）。
    /// ・WASD / 矢印キー: カメラ基準移動
    /// ・Shift: ダッシュ
    /// ・B: 自転車 ON/OFF（広い半田山〜DCM〜ドンキ〜染地川を爽快に走れる！）
    /// ・Space: ジャンプ
    /// ・1〜5: ランドマークへファストトラベル（1:日体高 / 2:ドンキ / 3:浜松医大 / 4:DCM / 5:染地川）
    /// </summary>
    [RequireComponent(typeof(UnityEngine.CharacterController))]
    public class HamamatsuPlayerController : MonoBehaviour
    {
        [Header("移動速度（実寸1mスケール準拠）")]
        [SerializeField] private float walkSpeed = 6.5f;
        [SerializeField] private float runSpeed = 12.5f;
        [SerializeField] private float bikeSpeed = 24.0f;
        [SerializeField] private float turnSpeed = 14f;
        [SerializeField] private float jumpSpeed = 7.2f;
        [SerializeField] private float gravity = -22f;

        [Header("モデル参照")]
        [SerializeField] private Animator heroAnimator;
        [SerializeField] private GameObject bicycleMesh;

        private UnityEngine.CharacterController controller;
        private Transform camTransform;
        private float verticalVelocity = 0f;
        private bool isOnBike = false;
        private string currentAnim = "";

        public bool IsOnBike => isOnBike;
        public float CurrentSpeed { get; private set; }

        private void Awake()
        {
            controller = GetComponent<UnityEngine.CharacterController>();
            AutoBind();
        }

        public void AutoBind()
        {
            if (heroAnimator == null) heroAnimator = GetComponentInChildren<Animator>(true);
            if (bicycleMesh == null && heroAnimator != null)
            {
                Transform bike = FindRecursive(heroAnimator.transform, "RPG_Hero_Bicycle");
                if (bike != null) bicycleMesh = bike.gameObject;
            }
            if (bicycleMesh != null) bicycleMesh.SetActive(isOnBike);
        }

        private static Transform FindRecursive(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindRecursive(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        private void Start()
        {
            if (Camera.main != null) camTransform = Camera.main.transform;
            if (bicycleMesh != null) bicycleMesh.SetActive(isOnBike);
            SnapToGround();
        }

        public void WarpToLandmark(int index)
        {
            var wd = HamamatsuWorldData.Instance;
            if (wd == null || wd.Landmarks == null || index < 0 || index >= wd.Landmarks.Length) return;

            Vector3 target = wd.Landmarks[index].worldPosition;
            Teleport(target + Vector3.up * 3.0f);
            SnapToGround();

            if (Camera.main != null)
            {
                var topCam = Camera.main.GetComponent<YokaiTopDownCamera>();
                if (topCam != null) topCam.SnapImmediate();
            }
        }

        public void Teleport(Vector3 pos)
        {
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.position = pos;
            verticalVelocity = 0f;
            controller.enabled = wasEnabled;
        }

        public void SnapToGround()
        {
            Vector3 origin = transform.position + Vector3.up * 80f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 240f))
            {
                Teleport(hit.point + Vector3.up * 0.15f);
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (camTransform == null && Camera.main != null) camTransform = Camera.main.transform;

            // 自転車切替
            if (kb.bKey.wasPressedThisFrame)
            {
                isOnBike = !isOnBike;
                if (bicycleMesh != null) bicycleMesh.SetActive(isOnBike);
            }

            // ファストトラベル（1〜5）
            if (kb.digit1Key.wasPressedThisFrame) WarpToLandmark(0);
            if (kb.digit2Key.wasPressedThisFrame) WarpToLandmark(1);
            if (kb.digit3Key.wasPressedThisFrame) WarpToLandmark(2);
            if (kb.digit4Key.wasPressedThisFrame) WarpToLandmark(3);
            if (kb.digit5Key.wasPressedThisFrame) WarpToLandmark(4);

            // カメラ基準移動
            float h = 0f;
            float v = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;

            Vector3 fwd = camTransform != null ? camTransform.forward : Vector3.forward;
            Vector3 right = camTransform != null ? camTransform.right : Vector3.right;
            fwd.y = 0f; right.y = 0f;
            fwd.Normalize(); right.Normalize();

            Vector3 moveDir = fwd * v + right * h;
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            bool dash = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            float targetSpeed = isOnBike ? (dash ? bikeSpeed * 1.25f : bikeSpeed) : (dash ? runSpeed : walkSpeed);
            Vector3 horizVel = moveDir * targetSpeed;
            CurrentSpeed = horizVel.magnitude;

            if (moveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
            }

            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -3.5f;
                if (kb.spaceKey.wasPressedThisFrame)
                {
                    verticalVelocity = jumpSpeed;
                }
            }
            verticalVelocity += gravity * Time.deltaTime;

            controller.Move((horizVel + Vector3.up * verticalVelocity) * Time.deltaTime);

            // マップ境界クランプ
            var wd = HamamatsuWorldData.Instance;
            if (wd != null)
            {
                Vector3 p = transform.position;
                float cx = Mathf.Clamp(p.x, wd.MinX + 8f, wd.MaxX - 8f);
                float cz = Mathf.Clamp(p.z, wd.MinZ + 8f, wd.MaxZ - 8f);
                if (Mathf.Abs(cx - p.x) > 0.01f || Mathf.Abs(cz - p.z) > 0.01f)
                {
                    Teleport(new Vector3(cx, p.y, cz));
                }
            }

            UpdateAnimation(moveDir.sqrMagnitude > 0.02f, dash);
        }

        private void UpdateAnimation(bool isMoving, bool dash)
        {
            if (heroAnimator == null || heroAnimator.runtimeAnimatorController == null) return;

            string desired;
            if (isOnBike)
            {
                desired = "Bike_Ride";
                heroAnimator.speed = isMoving ? (dash ? 1.55f : 1.15f) : 0.08f;
            }
            else if (isMoving)
            {
                desired = dash ? "Run" : "Walk";
                heroAnimator.speed = dash ? 1.25f : 1.10f;
            }
            else
            {
                desired = "Idle";
                heroAnimator.speed = 1.0f;
            }

            if (desired != currentAnim)
            {
                int hash = Animator.StringToHash(desired);
                if (heroAnimator.HasState(0, hash))
                {
                    heroAnimator.CrossFadeInFixedTime(hash, 0.12f, 0);
                    currentAnim = desired;
                }
            }
        }
    }
}
