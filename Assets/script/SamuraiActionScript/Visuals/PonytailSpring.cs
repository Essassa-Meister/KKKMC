using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// 後ろ結びの髷／ポニーテールを揺らす軽量スプリングボーン。
    /// </summary>
    public class PonytailSpring : MonoBehaviour
    {
        private Vector3 prevWorldTip;
        private Quaternion baseLocalRot;
        private float springStiffness = 14f;
        private float swayStrength = 1.6f;
        private bool ready = false;

        public void Initialize()
        {
            baseLocalRot = transform.localRotation;
            prevWorldTip = transform.position - transform.forward * 0.25f;
            ready = true;
        }

        private void LateUpdate()
        {
            if (!ready) return;
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 0.0001f) return;

            Vector3 desiredTip = transform.TransformPoint(new Vector3(0f, -0.06f, -0.26f));
            float breeze = Mathf.Sin(Time.time * 2.2f) * 0.035f;
            desiredTip += transform.right * breeze;

            prevWorldTip = Vector3.Lerp(prevWorldTip, desiredTip, springStiffness * dt);
            Vector3 offset = transform.InverseTransformVector(prevWorldTip - desiredTip) * swayStrength;

            float yaw = Mathf.Clamp(offset.x * 160f, -38f, 38f);
            float pitch = Mathf.Clamp(-offset.y * 120f, -26f, 26f);

            transform.localRotation = Quaternion.Slerp(
                transform.localRotation,
                baseLocalRot * Quaternion.Euler(pitch, yaw, 0f),
                12f * dt
            );
        }
    }
}
