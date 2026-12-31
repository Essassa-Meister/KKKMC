using UnityEngine;
using UnityEngine.InputSystem;

namespace SamuraiAction
{
    /// <summary>
    /// New Input System 専用プレイヤー操作（自由視点・ロックオン切替・連続攻撃対応）。
    /// ・マウス移動: 自由視点カメラ回転（非ロックオン時）
    /// ・Q / 中クリック: 敵ロックオン ON/OFF
    /// ・WASD: 移動（カメラ基準）
    /// ・Shift: ダッシュ
    /// ・左クリック / J: 連続斬撃（連打で3段コンボに滑らかに派生）
    /// ・F / I: 突き（ガードを一部貫通）
    /// ・右クリック / K: ガード（居合刀・納刀時は居合構え → 方向入力で居合見切り）
    /// ・Space: キック（ガード貫通・相手のスタミナ削り大）
    /// ・C / U: 柔術（片手持ち専用）
    /// ・R / Tab: 納刀 / 抜刀
    /// ・1～4: 武器切替 / [ / ]: 敵武器切替 / T: 稽古モード / Enter / P: 再戦
    /// </summary>
    [RequireComponent(typeof(FighterController))]
    public class PlayerCombatInput : MonoBehaviour
    {
        private FighterController fighter;
        private DuelCameraController camController;
        private Transform cameraTransform;

        private void Awake()
        {
            fighter = GetComponent<FighterController>();
            RefreshCamera();
        }

        private void RefreshCamera()
        {
            if (Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
                camController = Camera.main.GetComponent<DuelCameraController>();
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null) return;

            if (cameraTransform == null || camController == null)
            {
                RefreshCamera();
            }

            // 再戦
            if (kb.enterKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
            {
                DuelGameManager.Instance?.ResetDuel();
                return;
            }

            // ロックオン切替（Q / 中クリック）
            bool lockPressed = kb.qKey.wasPressedThisFrame || (mouse != null && mouse.middleButton.wasPressedThisFrame);
            if (lockPressed && camController != null)
            {
                camController.ToggleLockOn();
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

            // 移動入力（カメラ基準）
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
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                {
                    fighter.TryIaiDodge(SlashDirection.Left);
                    return;
                }
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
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

            // 連続斬撃（連打で滑らかに3段コンボ、ロックオン中かつA/D/Wと同時入力時のみ方向指定可）
            bool slashPressed = kb.jKey.wasPressedThisFrame || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (slashPressed)
            {
                fighter.TrySlash(SlashDirection.Right, false);
            }

            // 突き
            bool thrustPressed = kb.fKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame;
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
