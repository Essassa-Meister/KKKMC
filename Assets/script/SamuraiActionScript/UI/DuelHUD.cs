using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// ダークソウル準拠の硬派な決闘HUD。
    /// ・敵のHP / スタミナバーは非表示（疲労は白い息と動きで読み取る）
    /// ・自機のHP / スタミナは画面左上、画面解像度に比例した比率（ダークソウル同等の位置・占有率）で配置
    /// ・被弾・スタミナ消費時に遅れて縮む残像バー（ゴーストゲージ）付き
    /// ・ロックオン時のみ、敵の胸元に小さな白い玉を表示
    /// </summary>
    public class DuelHUD : MonoBehaviour
    {
        [Header("ダークソウル準拠レイアウト比率（画面サイズ比）")]
        [SerializeField, Range(0.01f, 0.12f)] private float marginLeftRatio = 0.024f;
        [SerializeField, Range(0.01f, 0.12f)] private float marginTopRatio = 0.036f;
        [SerializeField, Range(0.15f, 0.50f)] private float hpBarWidthRatio = 0.30f;
        [SerializeField, Range(0.15f, 0.50f)] private float staminaBarWidthRatio = 0.26f;
        [SerializeField, Range(0.010f, 0.035f)] private float hpBarHeightRatio = 0.018f;
        [SerializeField, Range(0.008f, 0.030f)] private float staminaBarHeightRatio = 0.014f;
        [SerializeField, Range(0.002f, 0.015f)] private float barGapRatio = 0.006f;

        private DuelGameManager manager;
        private DuelCameraController camController;
        private Font uiFont;
        private Texture2D whiteTex;
        private Texture2D lockOrbTex;

        private float hpGhostRatio = 1f;
        private float staminaGhostRatio = 1f;
        private float hpGhostDelay = 0f;
        private float staminaGhostDelay = 0f;
        private float prevHpRatio = 1f;
        private float prevStaminaRatio = 1f;

        private GUIStyle smallStyle;
        private GUIStyle titleStyle;
        private GUIStyle calloutStyle;
        private GUIStyle badgeStyle;
        private bool stylesReady = false;

        private void Awake()
        {
            manager = GetComponent<DuelGameManager>();
            uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 16);
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
            lockOrbTex = CreateLockOnOrbTexture(48);
        }

        private void OnDestroy()
        {
            if (whiteTex != null) Destroy(whiteTex);
            if (lockOrbTex != null) Destroy(lockOrbTex);
        }

        private void Update()
        {
            if (manager == null) manager = DuelGameManager.Instance;
            if (manager == null || manager.Player == null) return;

            float dt = Time.unscaledDeltaTime;
            float hpNow = manager.Player.Health.Ratio;
            float stNow = manager.Player.Stamina.Ratio;

            if (hpNow < prevHpRatio - 0.001f) hpGhostDelay = 0.35f;
            if (hpNow > hpGhostRatio) hpGhostRatio = hpNow;
            if (hpGhostDelay > 0f) hpGhostDelay -= dt;
            else hpGhostRatio = Mathf.MoveTowards(hpGhostRatio, hpNow, 0.55f * dt);
            prevHpRatio = hpNow;

            if (stNow < prevStaminaRatio - 0.001f) staminaGhostDelay = 0.25f;
            if (stNow > staminaGhostRatio) staminaGhostRatio = stNow;
            if (staminaGhostDelay > 0f) staminaGhostDelay -= dt;
            else staminaGhostRatio = Mathf.MoveTowards(staminaGhostRatio, stNow, 0.80f * dt);
            prevStaminaRatio = stNow;
        }

        private Texture2D CreateLockOnOrbTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                    float core = d < 0.28f ? 1f : Mathf.Clamp01(1f - (d - 0.28f) / 0.14f);
                    float halo = Mathf.Clamp01(1f - d) * 0.35f;
                    float a = Mathf.Clamp01(Mathf.Max(core, halo * halo));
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

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 13,
                normal = { textColor = new Color(0.84f, 0.83f, 0.78f, 0.92f) }
            };

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.96f, 0.94f, 0.86f) }
            };

            calloutStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 42,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            badgeStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.98f, 0.95f, 0.88f) }
            };
        }

        private void OnGUI()
        {
            if (manager == null) manager = DuelGameManager.Instance;
            if (manager == null || manager.Player == null || manager.Enemy == null) return;
            if (camController == null && Camera.main != null)
            {
                camController = Camera.main.GetComponent<DuelCameraController>();
            }

            EnsureStyles();

            DrawLockOnDot(manager.Enemy);
            DrawPlayerSoulsBars(manager.Player);
            DrawIncomingIaiHint(manager.Player, manager.Enemy);
            DrawCenterCallout();
            DrawControlsPanel(manager.Player);
        }

        private void DrawLockOnDot(FighterController enemy)
        {
            if (camController == null || !camController.IsLockedOn) return;
            if (enemy == null || enemy.State == FighterState.Dead || Camera.main == null) return;

            Vector3 worldCenter = enemy.transform.position + Vector3.up * 1.18f;
            Vector3 screenPos = Camera.main.WorldToScreenPoint(worldCenter);
            if (screenPos.z <= 0f) return;

            float guiX = screenPos.x;
            float guiY = Screen.height - screenPos.y;
            float orbSize = Mathf.Clamp(Screen.height * 0.022f, 14f, 26f);
            GUI.DrawTexture(new Rect(guiX - orbSize * 0.5f, guiY - orbSize * 0.5f, orbSize, orbSize), lockOrbTex);
        }

        private void DrawPlayerSoulsBars(FighterController player)
        {
            float sw = Screen.width;
            float sh = Screen.height;

            float x = Mathf.Round(sw * marginLeftRatio);
            float y = Mathf.Round(sh * marginTopRatio);
            float hpW = Mathf.Round(sw * hpBarWidthRatio);
            float stW = Mathf.Round(sw * staminaBarWidthRatio);
            float hpH = Mathf.Max(10f, Mathf.Round(sh * hpBarHeightRatio));
            float stH = Mathf.Max(8f, Mathf.Round(sh * staminaBarHeightRatio));
            float gap = Mathf.Max(3f, Mathf.Round(sh * barGapRatio));

            // 体力（ダークソウル風の深紅＋遅れて減る黄白い残像ゲージ）
            DrawSoulsBar(
                new Rect(x, y, hpW, hpH),
                player.Health.Ratio,
                hpGhostRatio,
                new Color(0.10f, 0.05f, 0.05f, 0.84f),
                new Color(0.86f, 0.72f, 0.34f, 0.88f),
                new Color(0.62f, 0.13f, 0.13f, 0.96f),
                new Color(0.46f, 0.42f, 0.36f, 0.82f)
            );

            // スタミナ（ダークソウル風の落ち着いた深緑＋疲労で少し淡く変化）
            float stY = y + hpH + gap;
            Color stFill = Color.Lerp(
                new Color(0.56f, 0.66f, 0.60f, 0.92f),
                new Color(0.19f, 0.49f, 0.24f, 0.96f),
                player.Stamina.Ratio
            );
            DrawSoulsBar(
                new Rect(x, stY, stW, stH),
                player.Stamina.Ratio,
                staminaGhostRatio,
                new Color(0.05f, 0.09f, 0.06f, 0.84f),
                new Color(0.82f, 0.78f, 0.44f, 0.82f),
                stFill,
                new Color(0.42f, 0.42f, 0.38f, 0.80f)
            );

            float infoY = stY + stH + gap;

            // 納刀進捗（納刀中のみ細く表示）
            if (player.State == FighterState.Sheathing)
            {
                DrawSoulsBar(
                    new Rect(x, infoY, stW * 0.55f, 5f),
                    player.SheathProgress,
                    0f,
                    new Color(0.06f, 0.06f, 0.08f, 0.82f),
                    Color.clear,
                    new Color(0.88f, 0.76f, 0.42f, 0.95f),
                    new Color(0.42f, 0.40f, 0.34f, 0.70f)
                );
                infoY += 9f;
            }

            // 控えめな状態・武器テキスト（背景枠なし）
            string sheatheTag = player.State == FighterState.Sheathing ? "納刀中..." :
                                player.IsSheathed ? "納刀" : "抜刀";
            string lockTag = (camController != null && camController.IsLockedOn) ? " | ロック中" : "";
            GUI.Label(new Rect(x + 1f, infoY + 1f, hpW, 20f),
                $"{SamuraiLabels.GetWeaponName(player.CurrentWeapon.weaponType)}  [{sheatheTag}]{lockTag}",
                new GUIStyle(smallStyle) { normal = { textColor = new Color(0f, 0f, 0f, 0.72f) } });
            GUI.Label(new Rect(x, infoY, hpW, 20f),
                $"{SamuraiLabels.GetWeaponName(player.CurrentWeapon.weaponType)}  [{sheatheTag}]{lockTag}",
                smallStyle);
        }

        private void DrawIncomingIaiHint(FighterController player, FighterController enemy)
        {
            if (!enemy.IsWindingUpAttack) return;
            if (!player.CurrentWeapon.supportsIaiCounter || (!player.IsSheathed && player.State != FighterState.IaiStance)) return;

            SlashDirection dir = enemy.CurrentAttack.direction;
            string dirName = SamuraiLabels.GetDirectionName(dir);
            string keyHint = dir == SlashDirection.Left ? "K長押し + A（左）" :
                             dir == SlashDirection.Right ? "K長押し + D（右）" :
                             dir == SlashDirection.Overhead ? "K長押し + S（後）" :
                             "K長押し + A（横）";

            float bw = 220f;
            float bh = 46f;
            float bx = (Screen.width - bw) * 0.5f;
            float by = 40f;

            DrawRect(new Rect(bx, by, bw, bh), new Color(0.10f, 0.07f, 0.07f, 0.72f));
            GUI.Label(new Rect(bx, by + 4, bw, 20), $"敵: {dirName}", badgeStyle);
            smallStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(bx, by + 24, bw, 18), $"見切り: {keyHint}", smallStyle);
            smallStyle.alignment = TextAnchor.UpperLeft;
        }

        private void DrawCenterCallout()
        {
            string text = manager.LatestCallout;
            if (string.IsNullOrEmpty(text)) return;

            float alpha = manager.Outcome != DuelOutcome.None ? 1f : manager.CalloutAlpha;
            Color c = manager.CalloutColor;
            c.a = alpha;

            Rect r = new Rect(0f, Screen.height * 0.34f, Screen.width, 70f);
            calloutStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.72f);
            GUI.Label(new Rect(r.x + 2, r.y + 3, r.width, r.height), text, calloutStyle);
            calloutStyle.normal.textColor = c;
            GUI.Label(r, text, calloutStyle);

            if (manager.Outcome != DuelOutcome.None)
            {
                GUI.Label(new Rect(0f, Screen.height * 0.34f + 64f, Screen.width, 30f),
                    "[Enter / P] で再戦", titleStyle);
            }
        }

        private void DrawControlsPanel(FighterController player)
        {
            float w = 315f;
            float h = 154f;
            float x = Screen.width - w - 24f;
            float y = Screen.height - h - 18f;

            DrawRect(new Rect(x - 10, y - 8, w + 20, h + 14), new Color(0.05f, 0.05f, 0.07f, 0.48f));

            string weaponRow = "";
            for (int i = 0; i < 4; i++)
            {
                WeaponType wt = (WeaponType)i;
                string n = SamuraiLabels.GetWeaponName(wt);
                weaponRow += player.CurrentWeapon.weaponType == wt ? $"[{i + 1}:{n}]* " : $"[{i + 1}:{n}] ";
            }

            GUI.Label(new Rect(x, y, w, 18), weaponRow, smallStyle);
            GUI.Label(new Rect(x, y + 22, w, 18), "マウス: 自由視点 / Q・中クリック: ロックオン", smallStyle);
            GUI.Label(new Rect(x, y + 40, w, 18), "WASD: 移動 / Shift: ダッシュ / Esc: カーソル解除", smallStyle);
            GUI.Label(new Rect(x, y + 58, w, 18), "左クリック / J: 連続斬撃（連打で3段コンボ）", smallStyle);
            GUI.Label(new Rect(x, y + 76, w, 18), "F / I: 突き（ガード貫通） | Space: 蹴り", smallStyle);
            GUI.Label(new Rect(x, y + 94, w, 18), "右クリック / K: 防御（居合時は見切り構え）", smallStyle);
            GUI.Label(new Rect(x, y + 112, w, 18), "R / Tab: 納刀・抜刀 | C / U: 柔術（片手）", smallStyle);
            GUI.Label(new Rect(x, y + 130, w, 18), "[ / ]: 敵武器 | T: 稽古 | Enter: 再戦", smallStyle);
        }

        private void DrawSoulsBar(Rect rect, float ratio, float ghostRatio, Color bg, Color ghost, Color fill, Color border)
        {
            // 外枠（ダークソウル風の極細フレーム）
            DrawRect(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), border);
            // 溝背景
            DrawRect(rect, bg);

            float innerW = rect.width - 2f;
            float innerH = rect.height - 2f;

            // 遅れて減る残像バー
            if (ghostRatio > ratio && ghost.a > 0f)
            {
                DrawRect(new Rect(rect.x + 1f, rect.y + 1f, innerW * Mathf.Clamp01(ghostRatio), innerH), ghost);
            }

            // メインバー
            DrawRect(new Rect(rect.x + 1f, rect.y + 1f, innerW * Mathf.Clamp01(ratio), innerH), fill);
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
