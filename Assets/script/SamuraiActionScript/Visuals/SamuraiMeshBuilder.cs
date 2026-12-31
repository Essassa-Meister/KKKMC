using System.Collections.Generic;
using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// 原神のような滑らかな曲面・シルエットを目指す高分割プロシージャルメッシュ生成群。
    /// 全メッシュで外向き法線（Unity左手系・時計回り表）を厳密に保証する。
    /// </summary>
    public static class SamuraiMeshBuilder
    {
        /// <summary>
        /// アニメ調の整った顎ライン・頬・頭蓋・鼻筋を備えた滑らかな頭部メッシュ（外向き法線・前面顔UV最適化）。
        /// </summary>
        public static Mesh BuildAnimeHead(int uSegs = 40, int vSegs = 32)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float height = 0.240f;
            float baseRadiusX = 0.094f;
            float baseRadiusZ = 0.104f;

            for (int iv = 0; iv <= vSegs; iv++)
            {
                float v = iv / (float)vSegs; // 0 = 顎先, 1 = 頭頂
                float phi = Mathf.Lerp(-Mathf.PI * 0.495f, Mathf.PI * 0.495f, v);
                float sinP = Mathf.Sin(phi);
                float cosP = Mathf.Cos(phi);

                float jawTaper = v < 0.44f ? Mathf.Lerp(0.30f, 1.0f, Mathf.Pow(v / 0.44f, 0.70f)) : 1.0f;
                float rx = baseRadiusX * cosP * jawTaper;
                float rz = baseRadiusZ * cosP * (v < 0.36f ? Mathf.Lerp(0.58f, 1.0f, v / 0.36f) : 1.0f);
                float y = (sinP * 0.5f + 0.5f) * height;

                for (int iu = 0; iu <= uSegs; iu++)
                {
                    float u = iu / (float)uSegs; // 0.5 が顔の中心(+Z)
                    float theta = (u - 0.5f) * Mathf.PI * 2f;
                    float sinT = Mathf.Sin(theta);
                    float cosT = Mathf.Cos(theta);

                    float x = sinT * rx;
                    float z = cosT * rz;

                    if (cosT > 0.15f)
                    {
                        float front = Mathf.SmoothStep(0.15f, 1f, cosT);
                        z *= Mathf.Lerp(1.0f, 0.92f, front * Mathf.Clamp01(Mathf.Abs(v - 0.44f) * 2.2f));
                        if (Mathf.Abs(sinT) < 0.12f && v > 0.32f && v < 0.52f)
                        {
                            float bridge = (1f - Mathf.Abs(sinT) / 0.12f) * Mathf.Sin(Mathf.InverseLerp(0.32f, 0.52f, v) * Mathf.PI);
                            z += bridge * 0.013f;
                        }
                        if (v < 0.24f)
                        {
                            z += (1f - v / 0.24f) * front * 0.010f;
                        }
                    }

                    verts.Add(new Vector3(x, y, z));

                    float faceU = Mathf.Clamp01(Mathf.InverseLerp(0.28f, 0.72f, u));
                    float faceV = Mathf.Clamp01(Mathf.InverseLerp(0.06f, 0.86f, v));
                    uvs.Add(new Vector2(faceU, faceV));
                }
            }

            int row = uSegs + 1;
            for (int iv = 0; iv < vSegs; iv++)
            {
                for (int iu = 0; iu < uSegs; iu++)
                {
                    int a = iv * row + iu;
                    int b = a + 1;
                    int c = a + row;
                    int d = c + 1;
                    // +X × +Y = +Z（外向き）
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "AnimeHeadMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 顔の前面を開けたまま頭頂・側頭・後頭部を滑らかに包む髪キャップメッシュ（顔へめり込まない）。
        /// </summary>
        public static Mesh BuildOpenFaceHairCap(int uSegs = 36, int vSegs = 24)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float height = 0.258f;
            float rxBase = 0.104f;
            float rzBase = 0.114f;

            for (int iv = 0; iv <= vSegs; iv++)
            {
                float v = iv / (float)vSegs; // 0 = 襟足(0.18), 1 = 頭頂(1.0)
                float vv = Mathf.Lerp(0.22f, 1.0f, v);
                float phi = Mathf.Lerp(-Mathf.PI * 0.42f, Mathf.PI * 0.495f, vv);
                float sinP = Mathf.Sin(phi);
                float cosP = Mathf.Cos(phi);

                float y = (sinP * 0.5f + 0.5f) * height + 0.005f;
                float rx = rxBase * cosP;
                float rz = rzBase * cosP;

                for (int iu = 0; iu <= uSegs; iu++)
                {
                    float u = iu / (float)uSegs; // 0.5 が正面(+Z)
                    float theta = (u - 0.5f) * Mathf.PI * 2f;
                    float sinT = Mathf.Sin(theta);
                    float cosT = Mathf.Cos(theta);

                    float x = sinT * rx;
                    float z = cosT * rz - 0.008f;

                    // 前面（顔窓）の頂点を上（額ライン）へ引き上げて顔を完全に露出させる
                    float frontMask = Mathf.SmoothStep(0.35f, 0.85f, cosT);
                    if (frontMask > 0.001f && vv < 0.78f)
                    {
                        float liftY = Mathf.Lerp(y, height * 0.82f, frontMask * (1f - Mathf.InverseLerp(0.50f, 0.78f, vv)));
                        y = liftY;
                        z = Mathf.Min(z, 0.088f);
                    }

                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int row = uSegs + 1;
            for (int iv = 0; iv < vSegs; iv++)
            {
                for (int iu = 0; iu < uSegs; iu++)
                {
                    int a = iv * row + iu;
                    int b = a + 1;
                    int c = a + row;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "OpenFaceHairCapMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// カーブした滑らかな毛束（前髪・サイド髪・ポニーテール用）。
        /// </summary>
        public static Mesh BuildHairLock(float length, float width, float thickness, float curveDown, float curveSide, int segs = 12, int radial = 10)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = t * length;
                float y = -t * t * curveDown;
                float x = t * t * curveSide;

                float profile = Mathf.Sin(Mathf.Pow(t, 0.65f) * Mathf.PI);
                if (t < 0.2f) profile = Mathf.Lerp(0.75f, 0.98f, t / 0.2f);
                if (t > 0.96f) profile = 0.01f;

                float rx = width * 0.5f * profile;
                float ry = thickness * 0.5f * profile;

                Vector3 center = new Vector3(x, y, z);
                Vector3 tangent = new Vector3(2f * t * curveSide, -2f * t * curveDown, length).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, tangent);
                if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
                right.Normalize();
                Vector3 up = Vector3.Cross(tangent, right).normalized;

                for (int r = 0; r <= radial; r++)
                {
                    float u = r / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    Vector3 p = center + right * (Mathf.Cos(ang) * rx) + up * (Mathf.Sin(ang) * ry);
                    verts.Add(p);
                    uvs.Add(new Vector2(u, t));
                }
            }

            int row = radial + 1;
            for (int i = 0; i < segs; i++)
            {
                for (int r = 0; r < radial; r++)
                {
                    int a = i * row + r;
                    int b = a + 1;
                    int c = a + row;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "HairLockMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 背中に背負う編笠（網代笠）。滑らかな曲面円錐・外向き法線。
        /// </summary>
        public static Mesh BuildAmigasa(float radius = 0.245f, float height = 0.125f, int radial = 48, int rings = 16)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int ir = 0; ir <= rings; ir++)
            {
                float t = ir / (float)rings;
                float r = Mathf.Lerp(0.004f, radius, t);
                float y = height * (1f - Mathf.Pow(t, 0.88f));

                for (int ia = 0; ia <= radial; ia++)
                {
                    float u = ia / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    float x = Mathf.Cos(ang) * r;
                    float z = Mathf.Sin(ang) * r;
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(ang) * t * 0.48f, 0.5f + Mathf.Sin(ang) * t * 0.48f));
                }
            }

            int row = radial + 1;
            for (int ir = 0; ir < rings; ir++)
            {
                for (int ia = 0; ia < radial; ia++)
                {
                    int a = ir * row + ia;
                    int b = a + 1;
                    int c = a + row;
                    int d = c + 1;
                    // +Z × (+dr, -dy) = (+dy, +dr, 0) 外向き上
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "AmigasaMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 断面が滑らかに変化する有機的ロフトチューブ（腕・脚・胴体・袴・首・帯用、外向き法線）。
        /// </summary>
        public static Mesh BuildTaperedTube(float length, Vector3[] radiiProfile, int radial = 24, bool startAtOrigin = true, bool capEnds = true)
        {
            int rings = radiiProfile.Length - 1;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float yStart = startAtOrigin ? 0f : -length * 0.5f;

            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                float y = yStart + t * length;
                float rx = radiiProfile[i].x;
                float rz = radiiProfile[i].z;
                float zOffset = radiiProfile[i].y;

                for (int r = 0; r <= radial; r++)
                {
                    float u = r / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(ang) * rx, y, Mathf.Sin(ang) * rz + zOffset));
                    uvs.Add(new Vector2(u, t));
                }
            }

            int row = radial + 1;
            for (int i = 0; i < rings; i++)
            {
                for (int r = 0; r < radial; r++)
                {
                    int a = i * row + r;
                    int b = a + 1;
                    int c = a + row;
                    int d = c + 1;
                    // +Y × +Z = +X（厳密に外向き）
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            if (capEnds)
            {
                int botCenter = verts.Count;
                verts.Add(new Vector3(0f, yStart, radiiProfile[0].y));
                uvs.Add(new Vector2(0.5f, 0f));
                for (int r = 0; r < radial; r++)
                {
                    // -Y（下向き外法線）
                    tris.Add(botCenter); tris.Add(r); tris.Add(r + 1);
                }

                int topCenter = verts.Count;
                verts.Add(new Vector3(0f, yStart + length, radiiProfile[rings].y));
                uvs.Add(new Vector2(0.5f, 1f));
                int topStart = rings * row;
                for (int r = 0; r < radial; r++)
                {
                    // +Y（上向き外法線）
                    tris.Add(topCenter); tris.Add(topStart + r + 1); tris.Add(topStart + r);
                }
            }

            var mesh = new Mesh { name = "TaperedTubeMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 反りと鎬（しのぎ）、切先（きっさき）を備えた滑らかな日本刀の刀身メッシュ。
        /// </summary>
        public static Mesh BuildCurvedKatanaBlade(float length = 1.48f, float baseHeight = 0.042f, float baseThick = 0.011f, float curveSori = 0.042f, int segs = 18)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = t * length;
                float yCurve = t * t * curveSori;
                float h = t < 0.88f ? Mathf.Lerp(baseHeight, baseHeight * 0.78f, t / 0.88f) : Mathf.Lerp(baseHeight * 0.78f, 0.002f, (t - 0.88f) / 0.12f);
                float w = Mathf.Lerp(baseThick, baseThick * 0.45f, t);

                float spineY = yCurve + h * 0.5f;
                float edgeY = t < 0.88f ? yCurve - h * 0.5f : Mathf.Lerp(yCurve - h * 0.5f, spineY - 0.001f, (t - 0.88f) / 0.12f);
                float midY = (spineY + edgeY) * 0.5f;

                verts.Add(new Vector3(0f, spineY, z));
                verts.Add(new Vector3(w * 0.5f, midY, z));
                verts.Add(new Vector3(0f, edgeY, z));
                verts.Add(new Vector3(-w * 0.5f, midY, z));

                uvs.Add(new Vector2(0.0f, t));
                uvs.Add(new Vector2(0.3f, t));
                uvs.Add(new Vector2(0.6f, t));
                uvs.Add(new Vector2(0.9f, t));
            }

            for (int i = 0; i < segs; i++)
            {
                int a = i * 4;
                int b = (i + 1) * 4;
                for (int s = 0; s < 4; s++)
                {
                    int n = (s + 1) % 4;
                    tris.Add(a + s); tris.Add(b + s); tris.Add(a + n);
                    tris.Add(a + n); tris.Add(b + s); tris.Add(b + n);
                }
            }

            var mesh = new Mesh { name = "KatanaBladeMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 滑らかに反った鞘メッシュ。
        /// </summary>
        public static Mesh BuildCurvedScabbard(float length = 1.54f, float height = 0.056f, float width = 0.030f, float curveSori = 0.044f, int segs = 16, int radial = 12)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = -t * length;
                float yCenter = t * t * curveSori;
                float scale = t > 0.96f ? 0.65f : 1.0f;

                for (int r = 0; r <= radial; r++)
                {
                    float u = r / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(ang) * width * 0.5f * scale, yCenter + Mathf.Sin(ang) * height * 0.5f * scale, z));
                    uvs.Add(new Vector2(u, t));
                }
            }

            int row = radial + 1;
            for (int i = 0; i < segs; i++)
            {
                for (int r = 0; r < radial; r++)
                {
                    int a = i * row + r;
                    int b = a + 1;
                    int c = a + row;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            var mesh = new Mesh { name = "CurvedSayaMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
