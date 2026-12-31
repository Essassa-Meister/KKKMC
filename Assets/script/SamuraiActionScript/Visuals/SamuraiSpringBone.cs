using System.Collections.Generic;
using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// 原神式のリアルタイム Spring-Bone 布・髪シミュレーター。
    /// Animator の評価後（LateUpdate）に、羽織の裾・広い垂れ袖・帯の垂れ紐・ポニーテールの
    /// ボーンチェーンへ重力・夜風・移動慣性・脚コリジョン回避を滑らかに適用する。
    /// </summary>
    public class SamuraiSpringBone : MonoBehaviour
    {
        private class SpringNode
        {
            public Transform bone;
            public Vector3 localAxis;
            public float boneLength;
            public Vector3 prevTipPos;
            public Vector3 currTipPos;
            public float stiffness;
            public float drag;
            public float windFactor;
            public float phase;
            public float collisionRadius;
        }

        private readonly List<SpringNode> nodes = new List<SpringNode>();
        private readonly List<(Transform bone, float radius)> legColliders = new List<(Transform, float)>();
        private float windTimeOffset;

        public void InitializeFromRoot(Transform armatureRoot)
        {
            nodes.Clear();
            legColliders.Clear();
            windTimeOffset = Random.Range(0f, 100f);

            // 脚・腰コリジョン登録（布の貫通防止）
            RegisterCollider(armatureRoot, "Hips", 0.175f);
            RegisterCollider(armatureRoot, "UpperLeg_L", 0.150f);
            RegisterCollider(armatureRoot, "UpperLeg_R", 0.150f);
            RegisterCollider(armatureRoot, "LowerLeg_L", 0.130f);
            RegisterCollider(armatureRoot, "LowerLeg_R", 0.130f);

            // 羽織の裾チェーン（4枚 × 3節）
            RegisterChain(armatureRoot, new[] { "Coat_L_1", "Coat_L_2", "Coat_L_3" }, 0.36f, 0.24f, 1.05f, 0.04f);
            RegisterChain(armatureRoot, new[] { "Coat_R_1", "Coat_R_2", "Coat_R_3" }, 0.36f, 0.24f, 1.05f, 0.04f);
            RegisterChain(armatureRoot, new[] { "Coat_BL_1", "Coat_BL_2", "Coat_BL_3" }, 0.34f, 0.24f, 1.18f, 0.04f);
            RegisterChain(armatureRoot, new[] { "Coat_BR_1", "Coat_BR_2", "Coat_BR_3" }, 0.34f, 0.24f, 1.18f, 0.04f);

            // 帯の垂れ紐（2本 × 3節）
            RegisterChain(armatureRoot, new[] { "ObiTail_L_1", "ObiTail_L_2", "ObiTail_L_3" }, 0.32f, 0.22f, 1.30f, 0.03f);
            RegisterChain(armatureRoot, new[] { "ObiTail_R_1", "ObiTail_R_2", "ObiTail_R_3" }, 0.32f, 0.22f, 1.30f, 0.03f);

            // 広い着物袖の垂れ（左右 × 2節）
            RegisterChain(armatureRoot, new[] { "Sleeve_L_1", "Sleeve_L_2" }, 0.44f, 0.28f, 0.85f, 0.03f);
            RegisterChain(armatureRoot, new[] { "Sleeve_R_1", "Sleeve_R_2" }, 0.44f, 0.28f, 0.85f, 0.03f);

            // 高結びポニーテール（3節）
            RegisterChain(armatureRoot, new[] { "Ponytail_1", "Ponytail_2", "Ponytail_3" }, 0.46f, 0.26f, 0.95f, 0.02f);
        }

        private void RegisterCollider(Transform root, string boneName, float radius)
        {
            Transform t = FindRecursive(root, boneName);
            if (t != null) legColliders.Add((t, radius));
        }

        private void RegisterChain(Transform root, string[] names, float stiffness, float drag, float windFactor, float colRad)
        {
            float chainPhase = Random.Range(0f, 50f);
            for (int i = 0; i < names.Length; i++)
            {
                Transform b = FindRecursive(root, names[i]);
                if (b == null) continue;

                Transform next = (i + 1 < names.Length) ? FindRecursive(root, names[i + 1]) : null;
                Vector3 axis = Vector3.up;
                float len = 0.20f;
                if (next != null)
                {
                    Vector3 toNext = b.InverseTransformPoint(next.position);
                    if (toNext.magnitude > 0.01f)
                    {
                        axis = toNext.normalized;
                        len = toNext.magnitude;
                    }
                }
                else
                {
                    len = 0.16f;
                }

                Vector3 tip = b.TransformPoint(axis * len);
                nodes.Add(new SpringNode
                {
                    bone = b,
                    localAxis = axis,
                    boneLength = len,
                    prevTipPos = tip,
                    currTipPos = tip,
                    stiffness = Mathf.Lerp(stiffness * 1.25f, stiffness * 0.72f, i / (float)Mathf.Max(1, names.Length - 1)),
                    drag = drag,
                    windFactor = windFactor * (0.65f + 0.55f * i),
                    phase = chainPhase + i * 0.85f,
                    collisionRadius = colRad
                });
            }
        }

        private static Transform FindRecursive(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindRecursive(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private void LateUpdate()
        {
            if (nodes.Count == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 0.0001f) return;

            float t = Time.time + windTimeOffset;
            Vector3 baseWind = new Vector3(
                Mathf.Sin(t * 1.55f) * 0.55f + Mathf.Cos(t * 3.1f) * 0.22f,
                Mathf.Sin(t * 2.1f) * 0.10f,
                Mathf.Cos(t * 1.25f) * 0.60f - 0.25f
            );

            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                if (n.bone == null) continue;

                Vector3 origin = n.bone.position;
                Vector3 animTip = n.bone.TransformPoint(n.localAxis * n.boneLength);
                Vector3 restDir = (animTip - origin).normalized;

                Vector3 vel = (n.currTipPos - n.prevTipPos) * (1f - n.drag);
                n.prevTipPos = n.currTipPos;

                // アニメーション目標方向への復元力＋重力＋夜風のゆらぎ
                Vector3 flutter = new Vector3(
                    Mathf.Sin(t * 3.6f + n.phase) * 0.28f,
                    0f,
                    Mathf.Cos(t * 2.9f + n.phase) * 0.28f
                );
                Vector3 force = (animTip - n.currTipPos) * (n.stiffness * 48f)
                                + (Vector3.down * 1.25f + (baseWind + flutter) * (1.55f * n.windFactor));

                Vector3 nextTip = n.currTipPos + vel + force * (dt * dt);

                // 距離維持制約
                Vector3 toTip = nextTip - origin;
                if (toTip.sqrMagnitude < 1e-6f) toTip = restDir;
                nextTip = origin + toTip.normalized * n.boneLength;

                // 脚・腰コリジョン押し出し（めり込み防止）
                for (int c = 0; c < legColliders.Count; c++)
                {
                    var col = legColliders[c];
                    if (col.bone == null) continue;
                    // 羽織・帯のみ脚と判定（ポニーテールは除外）
                    if (n.bone.name.StartsWith("Ponytail") || n.bone.name.StartsWith("Sleeve")) continue;

                    Vector3 cPos = col.bone.position + Vector3.down * 0.14f;
                    Vector3 diff = nextTip - cPos;
                    float minD = col.radius + n.collisionRadius;
                    float d = diff.magnitude;
                    if (d < minD && d > 0.0001f)
                    {
                        nextTip = cPos + diff * (minD / d);
                        nextTip = origin + (nextTip - origin).normalized * n.boneLength;
                    }
                }

                // 地面めり込み防止
                if (nextTip.y < 0.05f)
                {
                    nextTip.y = 0.05f;
                    nextTip = origin + (nextTip - origin).normalized * n.boneLength;
                }

                // 極端な捻じれ防止（アニメ目標方向から最大48度以内にクランプ）
                Vector3 finalDir = (nextTip - origin).normalized;
                float angle = Vector3.Angle(restDir, finalDir);
                if (angle > 48f)
                {
                    finalDir = Vector3.Slerp(restDir, finalDir, 48f / angle);
                    nextTip = origin + finalDir * n.boneLength;
                }

                Quaternion deltaRot = Quaternion.FromToRotation(restDir, finalDir);
                n.bone.rotation = deltaRot * n.bone.rotation;
                n.currTipPos = nextTip;
            }
        }
    }
}
