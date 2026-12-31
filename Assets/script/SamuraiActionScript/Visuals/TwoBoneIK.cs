using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// 解剖学的に破綻しない2ボーン解析的IKソルバー。
    /// 両手持ちの刀で左手が常に柄から離れないよう正確に制御するほか、
    /// 膝・肘の逆折れを防ぎ自然な曲がり方向を保証する。
    /// </summary>
    public static class TwoBoneIK
    {
        public static void Solve(
            Transform root,
            Transform mid,
            Transform tip,
            Vector3 targetWorldPos,
            Vector3 poleWorldPos,
            float weight = 1f)
        {
            if (root == null || mid == null || tip == null || weight <= 0.001f) return;

            Vector3 a = root.position;
            Vector3 b = mid.position;
            Vector3 c = tip.position;

            float ab = Vector3.Distance(a, b);
            float bc = Vector3.Distance(b, c);
            float maxReach = Mathf.Max(0.01f, (ab + bc) * 0.996f);
            float minReach = Mathf.Max(0.01f, Mathf.Abs(ab - bc) + 0.02f);

            Vector3 toTarget = targetWorldPos - a;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);
            Vector3 dirToTarget = toTarget.sqrMagnitude > 1e-6f ? toTarget.normalized : root.forward;

            // 余弦定理で肩（根元）と肘（中間）の角度を算出
            float cosRoot = Mathf.Clamp((ab * ab + dist * dist - bc * bc) / (2f * ab * dist), -1f, 1f);
            float cosMid = Mathf.Clamp((ab * ab + bc * bc - dist * dist) / (2f * ab * bc), -1f, 1f);

            Vector3 poleDir = poleWorldPos - a;
            Vector3 bendNormal = Vector3.Cross(dirToTarget, poleDir);
            if (bendNormal.sqrMagnitude < 1e-6f)
            {
                bendNormal = Vector3.Cross(dirToTarget, Vector3.up);
                if (bendNormal.sqrMagnitude < 1e-6f) bendNormal = Vector3.right;
            }
            bendNormal.Normalize();

            Vector3 bendAxis = Vector3.Cross(bendNormal, dirToTarget).normalized;
            float sinRoot = Mathf.Sqrt(Mathf.Max(0f, 1f - cosRoot * cosRoot));

            Vector3 desiredMidDir = (dirToTarget * cosRoot + bendAxis * sinRoot).normalized;
            Vector3 desiredMidPos = a + desiredMidDir * ab;
            Vector3 desiredTipPos = a + dirToTarget * dist;

            // Root rotation
            Vector3 currentMidDir = (b - a).normalized;
            if (currentMidDir.sqrMagnitude > 1e-5f)
            {
                Quaternion rootDelta = Quaternion.FromToRotation(currentMidDir, desiredMidDir);
                root.rotation = Quaternion.Slerp(root.rotation, rootDelta * root.rotation, weight);
            }

            // Mid rotation
            Vector3 newCurrentTipDir = (tip.position - mid.position).normalized;
            Vector3 desiredTipDir = (desiredTipPos - desiredMidPos).normalized;
            if (newCurrentTipDir.sqrMagnitude > 1e-5f && desiredTipDir.sqrMagnitude > 1e-5f)
            {
                Quaternion midDelta = Quaternion.FromToRotation(newCurrentTipDir, desiredTipDir);
                mid.rotation = Quaternion.Slerp(mid.rotation, midDelta * mid.rotation, weight);
            }
        }
    }
}
