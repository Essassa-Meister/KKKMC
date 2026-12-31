using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// 日本語OSフォント（Yu Gothic UI / Meiryo / MS Gothic）を動的に読み込む硬派な決闘HUD。
    /// 外部フォントアセット不要で文字化けなく表示される。
    /// </summary>
    public class DuelHUD : MonoBehaviour
    {
        private DuelGameManager manager;
        private Font uiFont;
        private Texture2D whiteTex;

        private GUIStyle labelStyle;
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
        }

        private void OnDestroy()
        {
            if (whiteTex != null) Destroy(whiteTex);
        }

        private void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.93f, 0.92f, 0.88f) }
            };

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 12,
                normal = { textColor = new Color(0.82f, 0.83f, 0.80f) }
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
                fontSize = 44,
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

            EnsureStyles();

            DrawEnemyPanel(manager.Enemy);
            DrawIncomingTelegraph(manager.Player, manager.Enemy);
            DrawCenterCallout();
            DrawPlayerPanel(manager.Player);
            DrawControlsPanel(manager.Player);
        }

        private void DrawEnemyPanel(FighterController enemy)
        {
            float w = 420f;
            float x = (Screen.width - w) * 0.5f;
            float y = 24f;

            DrawRect(new Rect(x - 10, y - 6, w + 20, 62), new Color(0.05f, 0.05f, 0.07f, 0.62f));

            string fatigueNote = enemy.Stamina.Fatigue > 0.65f ? "  [白い息: 疲労大]" :
                                 enemy.Stamina.Fatigue > 0.35f ? "  [白い息: 疲労]" : "";
            GUI.Label(new Rect(x, y - 2, w, 20),
                $"{enemy.FighterName}  [{SamuraiLabels.GetWeaponName(enemy.CurrentWeapon.weaponType)}]  {SamuraiLabels.GetStateName(enemy.State)}{fatigueNote}",
                smallStyle);

            // 敵HPバー
            DrawBar(new Rect(x, y + 20, w, 14), enemy.Health.Ratio,
                new Color(0.15f, 0.08f, 0.08f, 0.88f),
                new Color(0.76f, 0.18f, 0.18f, 0.95f));

            // 敵スタミナバー（硬派に細め・疲れるほど白く滲む）
            Color eStamCol = Color.Lerp(new Color(0.78f, 0.88f, 0.95f, 0.85f), new Color(0.72f, 0.68f, 0.32f, 0.9f), enemy.Stamina.Ratio);
            DrawBar(new Rect(x, y + 38, w, 6), enemy.Stamina.Ratio,
                new Color(0.09f, 0.10f, 0.12f, 0.80f), eStamCol);
        }

        private void DrawIncomingTelegraph(FighterController player, FighterController enemy)
        {
            if (!enemy.IsWindingUpAttack) return;

            SlashDirection dir = enemy.CurrentAttack.direction;
            string arrow = SamuraiLabels.GetDirectionArrow(dir);
            string dirName = SamuraiLabels.GetDirectionName(dir);
            bool showIaiHint = player.CurrentWeapon.supportsIaiCounter && (player.IsSheathed || player.State == FighterState.IaiStance);

            float bw = showIaiHint ? 270f : 150f;
            float bh = showIaiHint ? 54f : 36f;
            float bx = (Screen.width - bw) * 0.5f;
            float by = 102f;

            DrawRect(new Rect(bx, by, bw, bh), new Color(0.28f, 0.06f, 0.05f, 0.82f));
            GUI.Label(new Rect(bx, by + 4, bw, 24), $"敵予備動作: {arrow} {dirName}", badgeStyle);

            if (showIaiHint)
            {
                string keyHint = dir == SlashDirection.Left ? "K長押し + A（左）で居合見切り" :
                                 dir == SlashDirection.Right ? "K長押し + D（右）で居合見切り" :
                                 dir == SlashDirection.Overhead ? "K長押し + S（後）で居合見切り" :
                                 "K長押し + A（横）で居合見切り";
                smallStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(bx, by + 28, bw, 20), keyHint, smallStyle);
                smallStyle.alignment = TextAnchor.UpperLeft;
            }
        }

        private void DrawCenterCallout()
        {
            string text = manager.LatestCallout;
            if (string.IsNullOrEmpty(text)) return;

            float alpha = manager.Outcome != DuelOutcome.None ? 1f : manager.CalloutAlpha;
            Color c = manager.CalloutColor;
            c.a = alpha;

            Rect r = new Rect(0f, Screen.height * 0.34f, Screen.width, 72f);
            calloutStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.72f);
            GUI.Label(new Rect(r.x + 2, r.y + 3, r.width, r.height), text, calloutStyle);
            calloutStyle.normal.textColor = c;
            GUI.Label(r, text, calloutStyle);

            if (manager.Outcome != DuelOutcome.None)
            {
                GUI.Label(new Rect(0f, Screen.height * 0.34f + 66f, Screen.width, 30f),
                    "[Enter / P] で再戦", titleStyle);
            }
        }

        private void DrawPlayerPanel(FighterController player)
        {
            float w = 360f;
            float x = 24f;
            float y = Screen.height - 134f;

            DrawRect(new Rect(x - 10, y - 10, w + 20, 120), new Color(0.05f, 0.05f, 0.07f, 0.68f));

            string sheatheTag = player.State == FighterState.Sheathing ? " [納刀中...]" :
                                player.IsSheathed ? " [納刀: 速・回復UP]" : " [抜刀]";
            GUI.Label(new Rect(x, y - 2, w, 22),
                $"{player.FighterName}  {SamuraiLabels.GetWeaponName(player.CurrentWeapon.weaponType)}{sheatheTag}",
                labelStyle);

            // 体力
            DrawBar(new Rect(x, y + 24, w, 16), player.Health.Ratio,
                new Color(0.16f, 0.09f, 0.09f, 0.90f),
                new Color(0.72f, 0.16f, 0.16f, 0.95f));
            GUI.Label(new Rect(x + 8, y + 22, 120, 18), $"体力 {Mathf.CeilToInt(player.Health.CurrentHealth)}", smallStyle);

            // スタミナ（減るほど白く冷える）
            Color stamColor = Color.Lerp(new Color(0.84f, 0.92f, 0.98f, 0.95f), new Color(0.26f, 0.64f, 0.42f, 0.95f), player.Stamina.Ratio);
            DrawBar(new Rect(x, y + 46, w, 13), player.Stamina.Ratio,
                new Color(0.10f, 0.11f, 0.13f, 0.90f), stamColor);
            GUI.Label(new Rect(x + 8, y + 43, 180, 16), $"スタミナ {Mathf.CeilToInt(player.Stamina.CurrentStamina)}", smallStyle);

            // 納刀進捗
            if (player.State == FighterState.Sheathing)
            {
                DrawBar(new Rect(x, y + 63, w, 5), player.SheathProgress,
                    new Color(0.12f, 0.12f, 0.14f, 0.9f),
                    new Color(0.92f, 0.80f, 0.45f, 0.95f));
            }

            // スタミナ低下ペナルティの可視化
            int movePct = Mathf.RoundToInt(player.Stamina.MoveSpeedMultiplier * 100f);
            int spdPct = Mathf.RoundToInt(player.Stamina.AttackSpeedMultiplier * 100f);
            int atkPct = Mathf.RoundToInt(player.Stamina.AttackDamageMultiplier * 100f);
            string breathStr = player.Stamina.Fatigue > 0.65f ? "白い息: 濃" :
                               player.Stamina.Fatigue > 0.30f ? "白い息: 弱" : "呼吸: 静";
            GUI.Label(new Rect(x, y + 72, w, 18),
                $"状態: {SamuraiLabels.GetStateName(player.State)} | {breathStr}",
                smallStyle);
            GUI.Label(new Rect(x, y + 90, w, 18),
                $"疲労補正 → 移動 {movePct}% / 攻撃速度 {spdPct}% / 攻撃力 {atkPct}%",
                smallStyle);
        }

        private void DrawControlsPanel(FighterController player)
        {
            float w = 310f;
            float h = 152f;
            float x = Screen.width - w - 24f;
            float y = Screen.height - h - 18f;

            DrawRect(new Rect(x - 10, y - 8, w + 20, h + 14), new Color(0.05f, 0.05f, 0.07f, 0.65f));

            string weaponRow = "";
            for (int i = 0; i < 4; i++)
            {
                WeaponType wt = (WeaponType)i;
                string n = SamuraiLabels.GetWeaponName(wt);
                if (player.CurrentWeapon.weaponType == wt) weaponRow += $"[{i + 1}:{n}]* ";
                else weaponRow += $"[{i + 1}:{n}] ";
            }

            GUI.Label(new Rect(x, y, w, 18), weaponRow, smallStyle);
            GUI.Label(new Rect(x, y + 22, w, 18), "WASD: 移動 / Shift: ダッシュ", smallStyle);
            GUI.Label(new Rect(x, y + 40, w, 18), "左クリック / J: 斬撃（A/D/Wで方向）", smallStyle);
            GUI.Label(new Rect(x, y + 58, w, 18), "F / I / 中クリック: 突き（ガード貫通）", smallStyle);
            GUI.Label(new Rect(x, y + 76, w, 18), "右クリック / K: 防御（居合時は見切り構え）", smallStyle);
            GUI.Label(new Rect(x, y + 94, w, 18), "Space: 蹴り（ガード貫通・スタミナ削り大）", smallStyle);
            GUI.Label(new Rect(x, y + 112, w, 18), "R / Tab: 納刀・抜刀 | C / U: 柔術（片手）", smallStyle);
            GUI.Label(new Rect(x, y + 130, w, 18), "[ / ]: 敵武器切替 | T: 稽古 | Enter: 再戦", smallStyle);
        }

        private void DrawBar(Rect rect, float ratio, Color bg, Color fg)
        {
            DrawRect(rect, bg);
            Rect fill = new Rect(rect.x + 1, rect.y + 1, Mathf.Max(0f, (rect.width - 2) * Mathf.Clamp01(ratio)), rect.height - 2);
            DrawRect(fill, fg);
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
