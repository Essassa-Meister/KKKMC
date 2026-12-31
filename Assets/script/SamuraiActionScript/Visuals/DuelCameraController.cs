using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// SEKIRO / ダークソウル風の張り詰めた決闘カメラ。
    /// プレイヤーのやや後方・右肩越しから両者の間合いと呼吸を捉え、
    /// 弾きや居合一閃でシェイク＆わずかなズーム演出を入れる。
    /// </summary>
    public class DuelCameraController : MonoBehaviour
    {
        [SerializeField] private FighterController player;
        [SerializeField] private FighterController enemy;
        [SerializeField] private float backDistance = 4.35f;
        [SerializeField] private float heightOffset = 2.35f;
        [SerializeField] private float sideOffset = 1.05f;
        [SerializeField] private float followSmooth = 7.5f;
        [SerializeField] private float lookSmooth = 10.5f;

        private float shakeMagnitude = 0f;
        private float zoomPulse = 0f;

        public void SetTargets(FighterController p, FighterController e)
        {
            player = p;
            enemy = e;
        }

        private void Start()
        {
            if (DuelGameManager.Instance != null)
            {
                DuelGameManager.Instance.OnImpactPulse += HandleImpact;
            }
        }

        private void OnDestroy()
        {
            if (DuelGameManager.Instance != null)
            {
                DuelGameManager.Instance.OnImpactPulse -= HandleImpact;
            }
        }

        private void HandleImpact(CombatResultType type, Vector3 hitPoint)
        {
            switch (type)
            {
                case CombatResultType.IaiPerfectDodge:
                case CombatResultType.IaiCounterHit:
                    shakeMagnitude = 0.28f;
                    zoomPulse = 0.72f;
                    break;
                case CombatResultType.GuardBreak:
                case CombatResultType.JujutsuThrow:
                    shakeMagnitude = 0.22f;
                    zoomPulse = 0.35f;
                    break;
                case CombatResultType.SlashDeflect:
                    shakeMagnitude = 0.14f;
                    zoomPulse = 0.22f;
                    break;
                default:
                    shakeMagnitude = 0.09f;
                    break;
            }
        }

        private void LateUpdate()
        {
            if (player == null || enemy == null) return;

            float dt = Time.unscaledDeltaTime;
            Vector3 pPos = player.transform.position;
            Vector3 ePos = enemy.transform.position;
            Vector3 axis = ePos - pPos;
            axis.y = 0f;
            if (axis.sqrMagnitude < 0.01f) axis = Vector3.forward;
            axis.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, axis);
            float dist = Vector3.Distance(pPos, ePos);
            float dynamicBack = Mathf.Clamp(backDistance + (dist - 4f) * 0.20f - zoomPulse, 2.85f, 6.0f);

            Vector3 desiredPos = pPos - axis * dynamicBack + right * sideOffset + Vector3.up * heightOffset;
            Vector3 lookTarget = Vector3.Lerp(pPos, ePos, 0.56f) + Vector3.up * 1.25f;

            if (shakeMagnitude > 0.001f)
            {
                desiredPos += Random.insideUnitSphere * shakeMagnitude;
                shakeMagnitude = Mathf.Lerp(shakeMagnitude, 0f, 12f * dt);
            }
            zoomPulse = Mathf.Lerp(zoomPulse, 0f, 5.5f * dt);

            transform.position = Vector3.Lerp(transform.position, desiredPos, followSmooth * dt);
            Quaternion targetRot = Quaternion.LookRotation(lookTarget - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, lookSmooth * dt);
        }
    }
}
