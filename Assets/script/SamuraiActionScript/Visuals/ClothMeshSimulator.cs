using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// リアルタイム Verlet 布シミュレーション（羽織の裾・広い袖・帯の垂れ紐用）。
    /// ・重力＋夜風のゆらぎ＋移動・回転・斬撃時の慣性ドラッグで本当に布らしく翻る
    /// ・脚・腰カプセルとの簡易衝突判定で身体へのめり込みを防止
    /// ・毎フレーム滑らかな法線を再計算し、光沢と陰影が自然に波打つ
    /// </summary>
    public class ClothMeshSimulator : MonoBehaviour
    {
        private int cols;
        private int rows;
        private float width;
        private float height;
        private float curveFlare;
        private Transform anchor;
        private Mesh mesh;
        private Vector3[] posWorld;
        private Vector3[] prevWorld;
        private Vector3[] localVerts;
        private Vector3[] restLocal;
        private float stepX;
        private float stepY;

        private float gravity = -6.8f;
        private float damping = 0.965f;
        private float windStrength = 0.72f;
        private float windPhaseOffset;
        private int constraintIterations = 5;

        private Transform legColliderA;
        private Transform legColliderB;
        private Transform kneeColliderA;
        private Transform kneeColliderB;
        private float legRadius = 0.175f;
        private Transform hipCollider;
        private float hipRadius = 0.21f;
        private bool initialized = false;
        private Vector3 outwardBiasLocal = Vector3.zero;

        public void Initialize(
            Transform parentAnchor,
            Material material,
            int columns,
            int rowCount,
            float panelWidth,
            float panelHeight,
            float bottomFlare,
            Vector3 outwardBias,
            float windMul = 1.0f)
        {
            anchor = parentAnchor;
            cols = Mathf.Max(3, columns);
            rows = Mathf.Max(4, rowCount);
            width = panelWidth;
            height = panelHeight;
            curveFlare = bottomFlare;
            outwardBiasLocal = outwardBias;
            windStrength = 0.75f * windMul;
            windPhaseOffset = Random.Range(0f, 100f);

            stepX = width / (cols - 1);
            stepY = height / (rows - 1);

            int total = cols * rows;
            posWorld = new Vector3[total];
            prevWorld = new Vector3[total];
            localVerts = new Vector3[total];
            restLocal = new Vector3[total];
            var uvs = new Vector2[total];
            var tris = new int[(cols - 1) * (rows - 1) * 6];

            for (int r = 0; r < rows; r++)
            {
                float v = r / (float)(rows - 1);
                float rowWidthScale = Mathf.Lerp(1.0f, 1.0f + curveFlare, v);
                for (int c = 0; c < cols; c++)
                {
                    float u = c / (float)(cols - 1);
                    int idx = r * cols + c;
                    float x = (u - 0.5f) * width * rowWidthScale;
                    float y = -v * height;
                    float z = Mathf.Sin(u * Mathf.PI) * 0.025f + outwardBiasLocal.z * v * v;
                    Vector3 lp = new Vector3(x + outwardBiasLocal.x * v, y, z);
                    restLocal[idx] = lp;
                    localVerts[idx] = lp;
                    Vector3 wp = anchor.TransformPoint(lp);
                    posWorld[idx] = wp;
                    prevWorld[idx] = wp;
                    uvs[idx] = new Vector2(u, 1f - v);
                }
            }

            int ti = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int a = r * cols + c;
                    int b = a + 1;
                    int d = a + cols;
                    int e = d + 1;
                    tris[ti++] = a; tris[ti++] = d; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = e;
                }
            }

            mesh = new Mesh { name = $"ClothGrid_{gameObject.name}" };
            mesh.MarkDynamic();
            mesh.vertices = localVerts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;

            initialized = true;
        }

        public void SetColliders(Transform hip, float hipR, Transform legA, Transform legB, float legR, Transform kneeA = null, Transform kneeB = null)
        {
            hipCollider = hip;
            hipRadius = hipR;
            legColliderA = legA;
            legColliderB = legB;
            legRadius = legR;
            kneeColliderA = kneeA;
            kneeColliderB = kneeB;
        }

        private void LateUpdate()
        {
            if (!initialized || anchor == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 0.0001f) return;

            float time = Time.time + windPhaseOffset;
            Vector3 windBase = new Vector3(
                Mathf.Sin(time * 1.45f) * 0.55f + Mathf.Cos(time * 2.8f) * 0.25f,
                Mathf.Sin(time * 2.1f) * 0.14f,
                Mathf.Cos(time * 1.15f) * 0.65f - 0.35f
            ) * windStrength;

            // 上端行(row=0)はアンカーに固定
            for (int c = 0; c < cols; c++)
            {
                Vector3 wp = anchor.TransformPoint(restLocal[c]);
                posWorld[c] = wp;
                prevWorld[c] = wp;
            }

            float dtSq = dt * dt;
            for (int r = 1; r < rows; r++)
            {
                float v = r / (float)(rows - 1);
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    Vector3 cur = posWorld[idx];
                    Vector3 vel = (cur - prevWorld[idx]) * damping;

                    // 頂点ごとの風位相で波打つ布らしさを演出
                    float flutter = Mathf.Sin(time * 3.8f + c * 1.1f + r * 0.7f) * 0.42f * v;
                    Vector3 wind = windBase + anchor.right * flutter + anchor.TransformDirection(outwardBiasLocal) * (1.8f * v);

                    Vector3 acc = new Vector3(0f, gravity, 0f) + wind;
                    prevWorld[idx] = cur;
                    posWorld[idx] = cur + vel + acc * dtSq;
                }
            }

            // 距離制約 + 身体カプセル衝突回避
            for (int it = 0; it < constraintIterations; it++)
            {
                for (int r = 0; r < rows; r++)
                {
                    float v = r / (float)(rows - 1);
                    float targetRowScale = Mathf.Lerp(1.0f, 1.0f + curveFlare, v);
                    float rowStepX = stepX * targetRowScale;

                    for (int c = 0; c < cols; c++)
                    {
                        int idx = r * cols + c;
                        if (c < cols - 1)
                        {
                            SolveDistance(idx, idx + 1, rowStepX, r == 0, r == 0);
                        }
                        if (r < rows - 1)
                        {
                            SolveDistance(idx, idx + cols, stepY, r == 0, false);
                        }
                    }
                }

                // めり込み防止（腰・太もも〜膝）
                for (int r = 1; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int idx = r * cols + c;
                        Vector3 p = posWorld[idx];
                        if (hipCollider != null) p = PushOutsideSphere(p, hipCollider.position, hipRadius);
                        if (legColliderA != null) p = PushOutsideSphere(p, legColliderA.position + Vector3.down * 0.20f, legRadius);
                        if (legColliderB != null) p = PushOutsideSphere(p, legColliderB.position + Vector3.down * 0.20f, legRadius);
                        if (kneeColliderA != null) p = PushOutsideSphere(p, kneeColliderA.position + Vector3.down * 0.08f, legRadius * 0.92f);
                        if (kneeColliderB != null) p = PushOutsideSphere(p, kneeColliderB.position + Vector3.down * 0.08f, legRadius * 0.92f);
                        if (p.y < 0.04f) p.y = 0.04f;
                        posWorld[idx] = p;
                    }
                }
            }

            // ローカル座標へ戻して法線を更新
            for (int i = 0; i < posWorld.Length; i++)
            {
                localVerts[i] = transform.InverseTransformPoint(posWorld[i]);
            }

            mesh.vertices = localVerts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private void SolveDistance(int a, int b, float restLen, bool pinA, bool pinB)
        {
            Vector3 pa = posWorld[a];
            Vector3 pb = posWorld[b];
            Vector3 delta = pb - pa;
            float dist = delta.magnitude;
            if (dist < 0.0001f) return;

            float diff = (dist - restLen) / dist;
            if (pinA && pinB) return;
            if (pinA)
            {
                posWorld[b] -= delta * diff;
            }
            else if (pinB)
            {
                posWorld[a] += delta * diff;
            }
            else
            {
                Vector3 corr = delta * (diff * 0.5f);
                posWorld[a] += corr;
                posWorld[b] -= corr;
            }
        }

        private Vector3 PushOutsideSphere(Vector3 point, Vector3 center, float radius)
        {
            Vector3 d = point - center;
            float mag = d.magnitude;
            if (mag < radius && mag > 0.0001f)
            {
                return center + d * (radius / mag);
            }
            return point;
        }
    }
}
