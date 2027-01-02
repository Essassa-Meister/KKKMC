using UnityEngine;

namespace HamamatsuRPG
{
    /// <summary>
    /// 妖怪ウォッチ2風の日本語タウンRPG HUD。
    /// ・左上：現在の地区プレート（半田山3丁目・浜松日体高前 等）＋実標高（m）＋徒歩／自転車表示
    /// ・右上：浜松市半田山周辺のリアル衛星ミニマップ（主人公現在地・主要ランドマークピン付き）
    /// ・左下：操作＆[1-5]ファストトラベル案内
    /// </summary>
    public class HamamatsuRPGHUD : MonoBehaviour
    {
        [SerializeField] private HamamatsuPlayerController player;
        [SerializeField] private Texture2D minimapTexture;

        private Font uiFont;
        private Texture2D whiteTex;
        private Texture2D dotTex;
        private GUIStyle bannerStyle;
        private GUIStyle subStyle;
        private GUIStyle pinStyle;
        private GUIStyle helpStyle;
        private bool stylesReady = false;

        public void Configure(HamamatsuPlayerController p, Texture2D mapTex)
        {
            player = p;
            minimapTexture = mapTex;
        }

        private void Awake()
        {
            uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 16);
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
            dotTex = CreateCircleTex(24);
        }

        private void OnDestroy()
        {
            if (whiteTex != null) Destroy(whiteTex);
            if (dotTex != null) Destroy(dotTex);
        }

        private Texture2D CreateCircleTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float h = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(h, h)) / h;
                    float a = d < 0.72f ? 1f : Mathf.Clamp01(1f - (d - 0.72f) / 0.22f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;

            bannerStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.20f, 0.14f, 0.08f) }
            };

            subStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.32f, 0.24f, 0.16f) }
            };

            pinStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            helpStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 12,
                normal = { textColor = new Color(0.96f, 0.95f, 0.90f) }
            };
        }

        private void OnGUI()
        {
            if (player == null) return;
            var wd = HamamatsuWorldData.Instance;
            if (wd == null) return;

            EnsureStyles();

            DrawAreaBanner(wd);
            DrawMinimap(wd);
            DrawControls();
        }

        private void DrawAreaBanner(HamamatsuWorldData wd)
        {
            string district = wd.GetCurrentDistrictName(player.transform.position);
            float elev = wd.GetRealElevationMeters(player.transform.position);
            string mode = player.IsOnBike ? "自転車" : "徒歩";

            Rect outer = new Rect(18f, 16f, 355f, 64f);
            DrawRect(new Rect(outer.x - 3, outer.y - 3, outer.width + 6, outer.height + 6), new Color(0.86f, 0.56f, 0.18f, 0.96f));
            DrawRect(outer, new Color(0.98f, 0.95f, 0.86f, 0.95f));
            DrawRect(new Rect(outer.x, outer.y, 10f, outer.height), new Color(0.90f, 0.24f, 0.18f, 0.95f));

            GUI.Label(new Rect(outer.x + 20f, outer.y + 8f, outer.width - 26f, 26f), district, bannerStyle);
            GUI.Label(new Rect(outer.x + 20f, outer.y + 36f, outer.width - 26f, 22f),
                $"静岡県浜松市中央区 | 標高 {elev:F1}m | {mode}", subStyle);
        }

        private void DrawMinimap(HamamatsuWorldData wd)
        {
            float mapW = 285f;
            float mapH = 190f;
            float x = Screen.width - mapW - 18f;
            float y = 16f;

            DrawRect(new Rect(x - 4, y - 4, mapW + 8, mapH + 28), new Color(0.14f, 0.16f, 0.20f, 0.88f));
            DrawRect(new Rect(x - 2, y - 2, mapW + 4, mapH + 4), new Color(0.92f, 0.72f, 0.24f, 0.95f));

            Rect mapRect = new Rect(x, y, mapW, mapH);
            if (minimapTexture != null)
            {
                GUI.DrawTexture(mapRect, minimapTexture);
            }
            else
            {
                DrawRect(mapRect, new Color(0.24f, 0.34f, 0.26f, 0.95f));
            }

            // ランドマークピン
            if (wd.Landmarks != null)
            {
                for (int i = 0; i < wd.Landmarks.Length; i++)
                {
                    var lm = wd.Landmarks[i];
                    Vector2 uv = wd.WorldToNormalizedMapUV(lm.worldPosition);
                    float px = mapRect.x + uv.x * mapRect.width;
                    float py = mapRect.y + (1f - uv.y) * mapRect.height;

                    Color pinCol = i == 0 ? new Color(0.16f, 0.44f, 0.92f) :
                                   i == 1 ? new Color(0.96f, 0.76f, 0.08f) :
                                   i == 2 ? new Color(0.92f, 0.22f, 0.24f) :
                                   i == 3 ? new Color(0.12f, 0.68f, 0.36f) :
                                   i == 4 ? new Color(0.14f, 0.72f, 0.92f) :
                                   new Color(0.88f, 0.48f, 0.22f);
                    DrawDot(px, py, 10f, pinCol);

                    if (!string.IsNullOrEmpty(lm.shortPin))
                    {
                        DrawRect(new Rect(px - 22f, py - 21f, 44f, 15f), new Color(0.08f, 0.10f, 0.14f, 0.78f));
                        GUI.Label(new Rect(px - 22f, py - 22f, 44f, 16f), lm.shortPin, pinStyle);
                    }
                }
            }

            // 主人公の現在地（赤い縁取り＋明るい黄色のマーカー）
            Vector2 puv = wd.WorldToNormalizedMapUV(player.transform.position);
            float ux = mapRect.x + puv.x * mapRect.width;
            float uy = mapRect.y + (1f - puv.y) * mapRect.height;
            DrawDot(ux, uy, 14f, new Color(0.92f, 0.14f, 0.14f));
            DrawDot(ux, uy, 9f, new Color(1.0f, 0.96f, 0.28f));

            GUI.Label(new Rect(x, y + mapH + 3f, mapW, 18f), "半田山周辺マップ（北↑）  実寸1:1・国土地理院5m標高", pinStyle);
        }

        private void DrawControls()
        {
            float w = 445f;
            float h = 68f;
            float x = 18f;
            float y = Screen.height - h - 16f;

            DrawRect(new Rect(x - 6, y - 6, w + 12, h + 10), new Color(0.10f, 0.12f, 0.16f, 0.72f));
            GUI.Label(new Rect(x, y, w, 20f), "WASD: 移動 | Shift: ダッシュ | B: 自転車 ON/OFF | Space: ジャンプ", helpStyle);
            GUI.Label(new Rect(x, y + 21f, w, 20f), "Q/E・右ドラッグ: 視点回転 | ホイール: ズーム | R: 北向きリセット", helpStyle);
            GUI.Label(new Rect(x, y + 42f, w, 20f), "ワープ: [1]日体高 [2]ドンキ [3]浜松医大 [4]DCM [5]染地川(坂下)", helpStyle);
        }

        private void DrawDot(float cx, float cy, float size, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size), dotTex);
            GUI.color = prev;
        }

        private void DrawRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, whiteTex);
            GUI.color = prev;
        }
    }
}
