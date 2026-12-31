using UnityEngine;
using UnityEngine.InputSystem;

namespace SamuraiAction
{
    /// <summary>
    /// New Input System（activeInputHandler = 1）専用プレイヤー操作スクリプト。
    /// ・WASD: 移動（カメラ基準）
    /// ・Shift: ダッシュ（スタミナ消費）
    /// ・左クリック / J: 斬撃（A/D/W と組み合わせで方向指定可能）
    /// ・F / I / 中クリック: 突き（ガードを一部貫通）
    /// ・右クリック / K: ガード（居合刀・納刀時は居合構え → 方向入力で居合見切り）
    /// ・Space: キック（低威力・ガード貫通・相手のスタミナ大幅削減）
    /// ・C / U: 柔術（片手持ち専用・崩し投げ）
    /// ・R / Tab: 納刀 / 抜刀
    /// ・1～4: 武器切替（通常刀 / 居合刀 / 二刀流 / 片手持ち）
    /// ・[ / ]: 敵の武器切替
    /// ・T: 稽古モード切替
    /// ・Enter / P: 再戦リセット
    /// </summary>
    [RequireComponent(typeof(FighterController))]
    public class PlayerCombatInput : MonoBehaviour
    {
        private FighterController fighter;
        private Transform cameraTransform;
        private int neutralSlashCycle = 0;

        private void Awake()
        {
            fighter = GetComponent<FighterController>();
            if (Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null) return;

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            // 再戦
            if (kb.enterKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
            {
                DuelGameManager.Instance?.ResetDuel();
                return;
            }

            // 武器切替（1〜4）
            if (kb.digit1Key.wasPressedThisFrame) DuelGameManager.Instance?.SwitchPlayerWeapon(WeaponType.Katana);
            if (kb.digit2Key.wasPressedThisFrame) DuelGameManager.Instance?.SwitchPlayerWeapon(WeaponType.IaiKatana);
            if (kb.digit3Key.wasPressedThisFrame) DuelGameManager.Instance?.SwitchPlayerWeapon(WeaponType.DualBlades);
            if (kb.digit4Key.wasPressedThisFrame) DuelGameManager.Instance?.SwitchPlayerWeapon(WeaponType.OneHanded);

            // 敵武器切替 & 稽古モード
            if (kb.leftBracketKey.wasPressedThisFrame) DuelGameManager.Instance?.CycleEnemyWeapon(-1);
            if (kb.rightBracketKey.wasPressedThisFrame) DuelGameManager.Instance?.CycleEnemyWeapon(1);
            if (kb.tKey.wasPressedThisFrame) DuelGameManager.Instance?.ToggleTrainingDummy();

            if (DuelGameManager.Instance != null && !DuelGameManager.Instance.IsFighting)
            {
                fighter.SetMoveInput(Vector3.zero, false);
                fighter.SetGuardHeld(false);
                return;
            }

            // 移動入力
            float h = 0f;
            float v = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;

            Vector3 moveDir = GetCameraRelativeMove(h, v);
            bool dashHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            fighter.SetMoveInput(moveDir, dashHeld);

            // ガード / 居合構え
            bool guardHeld = kb.kKey.isPressed || (mouse != null && mouse.rightButton.isPressed);
            fighter.SetGuardHeld(guardHeld);

            // 納刀 / 抜刀
            if (kb.rKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
            {
                fighter.TryToggleSheathe();
            }

            // 居合刀・納刀中の方向入力による「居合見切り」
            if (fighter.CurrentWeapon.supportsIaiCounter && (fighter.State == FighterState.IaiStance || (fighter.State == FighterState.Sheathed && guardHeld)))
            {
                if (kb.aKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                {
                    fighter.TryIaiDodge(SlashDirection.Left);
                    return;
                }
                if (kb.dKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                {
                    fighter.TryIaiDodge(SlashDirection.Right);
                    return;
                }
                if (kb.sKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                {
                    fighter.TryIaiDodge(SlashDirection.Overhead);
                    return;
                }
            }

            // 斬撃（方向付き）
            bool slashPressed = kb.jKey.wasPressedThisFrame || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (slashPressed)
            {
                SlashDirection dir = ResolveSlashDirection(kb, h, v);
                fighter.TrySlash(dir);
            }

            // 突き
            bool thrustPressed = kb.fKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame || (mouse != null && mouse.middleButton.wasPressedThisFrame);
            if (thrustPressed)
            {
                fighter.TryThrust();
            }

            // キック（低攻撃力・ガード貫通・相手のスタミナ削り大）
            if (kb.spaceKey.wasPressedThisFrame)
            {
                fighter.TryKick();
            }

            // 柔術（片手持ち専用）
            if (kb.cKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame)
            {
                fighter.TryJujutsu();
            }
        }

        private SlashDirection ResolveSlashDirection(Keyboard kb, float h, float v)
        {
            if (kb.qKey.isPressed || h < -0.2f) return SlashDirection.Left;
            if (kb.eKey.isPressed || h > 0.2f) return SlashDirection.Right;
            if (v > 0.2f) return SlashDirection.Overhead;

            SlashDirection dir = (SlashDirection)(neutralSlashCycle % 3);
            neutralSlashCycle++;
            return dir;
        }

        private Vector3 GetCameraRelativeMove(float h, float v)
        {
            Vector3 fwd = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;
            fwd.y = 0f;
            right.y = 0f;
            fwd.Normalize();
            right.Normalize();
            return fwd * v + right * h;
        }
    }
}
