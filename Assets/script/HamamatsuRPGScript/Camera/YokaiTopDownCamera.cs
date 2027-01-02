using UnityEngine;
using UnityEngine.InputSystem;

namespace HamamatsuRPG
{
    /// <summary>
    /// 妖怪ウォッチ2風の斜め見下ろし3D RPGカメラ。
    /// ・約40度の心地よい斜め見下ろし俯角で、日本の街並みと坂道の奥行きを立体的に映す
    /// ・Q / E（または右ドラッグ）で360度水平回転、マウスホイールで街歩き近景〜広域鳥瞰ズーム
    /// </summary>
    public class YokaiTopDownCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float distance = 32f;
        [SerializeField] private float minDistance = 12f;
        [SerializeField] private float maxDistance = 140f;
        [SerializeField] private float pitchAngle = 36f;
        [SerializeField] private float yawAngle = 0f;
        [SerializeField] private float lookHeightOffset = 1.2f;
        [SerializeField] private float followSmooth = 9.0f;
        [SerializeField] private float yawRotateSpeed = 78f;

        public float YawAngle => yawAngle;

        public void SetTarget(Transform t)
        {
            target = t;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SnapImmediate();
        }

        public void SnapImmediate()
        {
            if (target == null) return;
            Quaternion rot = Quaternion.Euler(pitchAngle, yawAngle, 0f);
            Vector3 pivot = target.position + Vector3.up * lookHeightOffset;
            transform.position = pivot + rot * (Vector3.back * distance);
            transform.LookAt(pivot);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            float dt = Time.deltaTime;

            if (kb != null)
            {
                if (kb.qKey.isPressed) yawAngle -= yawRotateSpeed * dt;
                if (kb.eKey.isPressed) yawAngle += yawRotateSpeed * dt;
                if (kb.rKey.wasPressedThisFrame) yawAngle = 0f; // 北向きリセット
            }

            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    yawAngle += delta.x * 0.28f;
                    pitchAngle = Mathf.Clamp(pitchAngle - delta.y * 0.18f, 22f, 68f);
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * (distance * 0.12f + 1.5f), minDistance, maxDistance);
                }
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            Quaternion rot = Quaternion.Euler(pitchAngle, yawAngle, 0f);
            Vector3 pivot = target.position + Vector3.up * lookHeightOffset;
            Vector3 desired = pivot + rot * (Vector3.back * distance);

            transform.position = Vector3.Lerp(transform.position, desired, followSmooth * Time.deltaTime);
            transform.LookAt(pivot);
        }
    }
}
