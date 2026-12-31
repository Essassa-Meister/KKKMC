using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// キャラクターの顔・網代笠・布織り・煙（吐息）・血飛沫・火花用の高解像度プロシージャルテクスチャ生成。
    /// </summary>
    public static class SamuraiTextures
    {
        public static Texture2D CreateAnimeFaceTexture(bool fierceEyes = false)
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color skinBase = new Color(0.95f, 0.83f, 0.72f);
            Color skinShadow = new Color(0.86f, 0.69f, 0.58f);
            Color blush = new Color(0.93f, 0.68f, 0.62f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    // 顔の中心が u=0.5, v=0.5 付近に配置されるUV設計
                    float fx = (u - 0.5f) * 2f; // -1..1
                    float fy = (v - 0.5f) * 2f; // -1..1

                    // 柔らかな頬・顎・額のグラデーション
                    float edgeShade = Mathf.SmoothStep(0.32f, 0.78f, Mathf.Abs(fx));
                    float chinShade = Mathf.SmoothStep(-0.35f, -0.75f, fy);
                    Color c = Color.Lerp(skinBase, skinShadow, Mathf.Clamp01(edgeShade * 0.48f + chinShade * 0.35f));

                    // 微かな頬の血色
                    float cheekD = Vector2.Distance(new Vector2(Mathf.Abs(fx), fy), new Vector2(0.28f, -0.05f));
                    c = Color.Lerp(c, blush, Mathf.Clamp01(1f - cheekD / 0.16f) * 0.16f);

                    // 鼻筋の陰影とハイライト
                    if (Mathf.Abs(fx) < 0.042f && fy > -0.22f && fy < 0.00f)
                    {
                        float nShade = (1f - Mathf.Abs(fx) / 0.042f) * Mathf.Clamp01(1f - Mathf.Abs(fy + 0.11f) / 0.12f);
                        c = Color.Lerp(c, skinShadow, nShade * 0.35f);
                    }
                    if (fx > 0.006f && fx < 0.030f && fy > -0.19f && fy < -0.14f)
                    {
                        c = Color.Lerp(c, skinShadow * 0.80f, 0.62f);
                    }

                    // 口（きりっと閉じた線）
                    float mouthY = -0.36f + (fx * fx) * 0.09f;
                    if (Mathf.Abs(fx) < 0.130f && Mathf.Abs(fy - mouthY) < 0.012f)
                    {
                        float mAlpha = 1f - Mathf.Abs(fy - mouthY) / 0.012f;
                        c = Color.Lerp(c, new Color(0.42f, 0.22f, 0.20f), mAlpha * 0.88f);
                    }
                    if (Mathf.Abs(fx) < 0.068f && Mathf.Abs(fy + 0.395f) < 0.014f)
                    {
                        c = Color.Lerp(c, skinShadow, 0.34f);
                    }

                    // 瞳・睫毛・眉（左右対称・アニメ黄金比の中央寄り配置）
                    float ax = Mathf.Abs(fx);
                    if (ax > 0.07f && ax < 0.44f && fy > -0.12f && fy < 0.28f)
                    {
                        float eyeCenterX = 0.235f;
                        float eyeCenterY = 0.015f;
                        float ex = (ax - eyeCenterX) / 0.125f;
                        float ey = (fy - eyeCenterY) / 0.088f;

                        float tilt = fierceEyes ? 0.18f : 0.10f;
                        ey -= (ax - eyeCenterX) * tilt * 2.1f;

                        float eyeShape = ex * ex + ey * ey;
                        if (eyeShape < 1.0f && ey > -0.78f && ey < 0.86f)
                        {
                            c = new Color(0.98f, 0.97f, 0.95f);
                            if (ey > 0.30f)
                            {
                                c = Color.Lerp(c, new Color(0.74f, 0.76f, 0.82f), Mathf.SmoothStep(0.30f, 0.82f, ey));
                            }

                            float ix = (ax - eyeCenterX + 0.008f) / 0.072f;
                            float iy = (fy - (eyeCenterY - 0.004f)) / 0.076f;
                            float iDist = Mathf.Sqrt(ix * ix + iy * iy);
                            if (iDist < 1.0f)
                            {
                                Color irisTop = new Color(0.09f, 0.08f, 0.11f);
                                Color irisBot = fierceEyes ? new Color(0.62f, 0.20f, 0.15f) : new Color(0.36f, 0.28f, 0.22f);
                                float irisGrad = Mathf.Clamp01((-iy + 0.32f) * 0.78f);
                                Color iris = Color.Lerp(irisTop, irisBot, irisGrad);
                                if (iDist < 0.36f) iris = new Color(0.03f, 0.03f, 0.04f);
                                if (iy > 0.22f) iris = Color.Lerp(iris, new Color(0.04f, 0.04f, 0.06f), 0.52f);
                                c = iris;
                            }

                            // 瞳のハイライト
                            float h1 = Vector2.Distance(new Vector2(ax, fy), new Vector2(eyeCenterX - 0.028f, eyeCenterY + 0.030f));
                            if (h1 < 0.023f) c = Color.white;
                            float h2 = Vector2.Distance(new Vector2(ax, fy), new Vector2(eyeCenterX + 0.025f, eyeCenterY - 0.024f));
                            if (h2 < 0.013f) c = new Color(1f, 0.98f, 0.92f);
                        }

                        // 上睫毛（くっきりシャープ）
                        float upperLidY = eyeCenterY + 0.068f + (ax - eyeCenterX) * tilt + (1f - ex * ex) * 0.018f;
                        if (Mathf.Abs(ex) < 1.08f && fy > upperLidY - 0.012f && fy < upperLidY + 0.028f)
                        {
                            c = new Color(0.07f, 0.07f, 0.08f);
                        }

                        // 下睫毛
                        float lowerLidY = eyeCenterY - 0.060f + (ax - eyeCenterX) * tilt * 0.5f;
                        if (Mathf.Abs(ex) < 0.74f && Mathf.Abs(fy - lowerLidY) < 0.007f)
                        {
                            c = new Color(0.20f, 0.14f, 0.14f);
                        }

                        // 眉
                        float browY = (fierceEyes ? 0.165f : 0.185f) + (ax - 0.14f) * (fierceEyes ? 0.34f : 0.20f);
                        if (ax > 0.09f && ax < 0.40f && Mathf.Abs(fy - browY) < 0.018f)
                        {
                            float bFade = 1f - Mathf.InverseLerp(0.28f, 0.40f, ax);
                            c = Color.Lerp(c, new Color(0.09f, 0.08f, 0.10f), Mathf.Clamp01(bFade + 0.30f));
                        }
                    }

                    tex.SetPixel(x, y, c);
                }
            }

            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateStrawWeaveTexture()
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color strawLight = new Color(0.80f, 0.69f, 0.46f);
            Color strawMid = new Color(0.66f, 0.54f, 0.33f);
            Color strawDark = new Color(0.45f, 0.36f, 0.21f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx);

                    // 同心円状の編み目＋放射状の竹ひご
                    float ring = Mathf.Sin(r * 92f) * 0.5f + 0.5f;
                    float spoke = Mathf.Sin(angle * 36f) * 0.5f + 0.5f;
                    float noise = Mathf.PerlinNoise(u * 24f, v * 24f);
                    float rimDark = Mathf.SmoothStep(0.84f, 0.99f, r);

                    Color c = Color.Lerp(strawDark, strawLight, ring * 0.65f + noise * 0.25f);
                    c = Color.Lerp(c, strawMid, spoke * 0.28f);
                    c = Color.Lerp(c, new Color(0.32f, 0.25f, 0.14f), rimDark * 0.72f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// 胴体（着物）用のテクスチャ。前面(u=0.25付近=+Z)に白い重ね襟・濃い合わせ襟・編笠の胸紐を綺麗に描き込む。
        /// </summary>
        public static Texture2D CreateKimonoChestTexture(Color haoriColor, Color trimColor)
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color skinTone = new Color(0.94f, 0.82f, 0.71f);
            Color innerWhite = new Color(0.93f, 0.91f, 0.86f);
            Color cordColor = new Color(0.70f, 0.58f, 0.40f);
            Color cordDark = new Color(0.42f, 0.33f, 0.22f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1); // 0=腰, 1=首元
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1); // BuildTaperedTube: ang = u*2PI -> +Z は u=0.25
                    float du = u - 0.25f;
                    if (du > 0.5f) du -= 1f;
                    if (du < -0.5f) du += 1f;
                    float adu = Mathf.Abs(du);

                    float grain = Mathf.PerlinNoise(u * 28f, v * 28f);
                    float fold = Mathf.Sin(u * Mathf.PI * 16f) * 0.04f;
                    Color c = haoriColor * (0.94f + grain * 0.10f + fold);

                    // 前面 V字の合わせ襟（右前：左襟が上）
                    if (v > 0.32f && adu < 0.16f)
                    {
                        float vOpen = Mathf.InverseLerp(0.48f, 0.96f, v);
                        float collarHalf = vOpen * 0.095f;
                        // 鎖骨の肌（最上部Vの奥）
                        if (v > 0.78f && adu < collarHalf * 0.45f)
                        {
                            c = skinTone;
                        }
                        // 白い半襟
                        else if (v > 0.52f && adu < collarHalf * 0.78f)
                        {
                            c = innerWhite;
                        }
                        // 濃色の重ね襟（V字ライン）
                        else if (Mathf.Abs(adu - collarHalf) < 0.024f || (v <= 0.52f && adu < 0.026f && v > 0.05f))
                        {
                            c = trimColor;
                        }
                    }

                    // 編笠の胸紐（首元から胸の中央で交差して垂れる麻紐）
                    if (v > 0.58f && adu < 0.14f)
                    {
                        float cordTargetX = Mathf.InverseLerp(0.66f, 0.96f, v) * 0.088f;
                        float cordDist = Mathf.Abs(adu - cordTargetX);
                        if (v >= 0.66f && cordDist < 0.011f)
                        {
                            float twist = Mathf.Sin((v * 90f + du * 40f)) * 0.5f + 0.5f;
                            c = Color.Lerp(cordDark, cordColor, twist);
                        }
                        else if (v < 0.67f && v > 0.57f && adu < 0.014f)
                        {
                            c = cordColor;
                        }
                    }

                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }

            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateFabricTexture(Color baseColor, float foldContrast = 0.14f)
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float weaveX = Mathf.Sin(u * 220f) * 0.5f + 0.5f;
                    float weaveY = Mathf.Sin(v * 220f) * 0.5f + 0.5f;
                    float pleat = Mathf.Sin(u * Mathf.PI * 10f) * 0.5f + 0.5f;
                    float grain = Mathf.PerlinNoise(u * 12f, v * 12f);

                    float shade = 1f - foldContrast + pleat * foldContrast + (weaveX * weaveY - 0.25f) * 0.04f + (grain - 0.5f) * 0.05f;
                    // 裾にかけて極薄く落ち着いた汚れ・陰影
                    float hem = Mathf.SmoothStep(0.76f, 1.0f, 1f - v) * 0.12f;
                    Color c = new Color(
                        Mathf.Clamp01(baseColor.r * shade - hem * 0.3f),
                        Mathf.Clamp01(baseColor.g * shade - hem * 0.3f),
                        Mathf.Clamp01(baseColor.b * shade - hem * 0.3f),
                        1f
                    );
                    tex.SetPixel(x, y, c);
                }
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// 立方体に見えない、有機的で柔らかな多層ノイズ煙（白い吐息用）テクスチャ。
        /// </summary>
        public static Texture2D CreateWispySmokeTexture()
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);

                    // fBM ノイズで輪郭を自然に揺らがせる
                    float n1 = Mathf.PerlinNoise(u * 4.2f + 1.3f, v * 4.2f + 2.1f);
                    float n2 = Mathf.PerlinNoise(u * 8.8f + 5.7f, v * 8.8f + 3.4f) * 0.5f;
                    float n3 = Mathf.PerlinNoise(u * 16.5f + 9.2f, v * 16.5f + 7.1f) * 0.25f;
                    float fbm = (n1 + n2 + n3) / 1.75f;

                    float radial = Mathf.Clamp01(1f - d / (0.68f + fbm * 0.32f));
                    radial = radial * radial * (3f - 2f * radial);
                    float alpha = Mathf.Clamp01(radial * (0.45f + fbm * 0.72f));
                    if (d > 0.96f) alpha = 0f; // 外縁を完全ゼロにして四角の境界を根絶

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateBloodDropTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float n = Mathf.PerlinNoise(u * 6f, v * 6f) * 0.22f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - (d - n) / 0.85f);
                    a = Mathf.Pow(a, 1.35f);
                    if (d > 0.95f) a = 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateSparkStreakTexture()
        {
            const int w = 128;
            const int h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                float dy = (y / (float)(h - 1) - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float dx = (x / (float)(w - 1) - 0.5f) * 2f;
                    float core = Mathf.Clamp01(1f - Mathf.Abs(dy) / (1f - Mathf.Abs(dx) * 0.82f + 0.08f));
                    float tip = Mathf.Clamp01(1f - Mathf.Abs(dx));
                    float a = Mathf.Pow(core, 2.0f) * Mathf.Pow(tip, 0.45f);
                    if (Mathf.Abs(dx) > 0.97f || Mathf.Abs(dy) > 0.95f) a = 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            return tex;
        }
    }
}
