using System;
using UnityEngine;

namespace SamuraiAction
{
    public class DuelGameManager : MonoBehaviour
    {
        public static DuelGameManager Instance { get; private set; }

        [Header("対戦相手参照")]
        [SerializeField] private FighterController player;
        [SerializeField] private FighterController enemy;
        [SerializeField] private SamuraiAIController enemyAI;

        [Header("武器アセット（任意）")]
        [SerializeField] private WeaponData[] weaponCatalog = new WeaponData[4];

        private DuelOutcome outcome = DuelOutcome.None;
        private float hitstopTimer = 0f;
        private string latestCallout = "";
        private float calloutTimer = 0f;
        private Color calloutColor = Color.white;
        private bool trainingDummyMode = false;

        public FighterController Player => player;
        public FighterController Enemy => enemy;
        public DuelOutcome Outcome => outcome;
        public bool IsFighting => outcome == DuelOutcome.None;
        public string LatestCallout => calloutTimer > 0f ? latestCallout : "";
        public float CalloutAlpha => Mathf.Clamp01(calloutTimer / 0.35f);
        public Color CalloutColor => calloutColor;
        public bool TrainingDummyMode => trainingDummyMode;

        public event Action<DuelOutcome> OnDuelEnded;
        public event Action OnDuelReset;
        public event Action<CombatResultType, Vector3> OnImpactPulse;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (player != null)
            {
                player.OnDied += HandleFighterDied;
                player.OnCombatFeedback += HandleCombatFeedback;
            }
            if (enemy != null)
            {
                enemy.OnDied += HandleFighterDied;
                enemy.OnCombatFeedback += HandleCombatFeedback;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (player != null)
            {
                player.OnDied -= HandleFighterDied;
                player.OnCombatFeedback -= HandleCombatFeedback;
            }
            if (enemy != null)
            {
                enemy.OnDied -= HandleFighterDied;
                enemy.OnCombatFeedback -= HandleCombatFeedback;
            }
            Time.timeScale = 1f;
        }

        public void SetReferences(FighterController p, FighterController e, SamuraiAIController ai, WeaponData[] weapons)
        {
            player = p;
            enemy = e;
            enemyAI = ai;
            weaponCatalog = weapons;
        }

        private void Update()
        {
            if (hitstopTimer > 0f)
            {
                hitstopTimer -= Time.unscaledDeltaTime;
                if (hitstopTimer <= 0f)
                {
                    Time.timeScale = 1f;
                }
            }

            if (calloutTimer > 0f)
            {
                calloutTimer -= Time.unscaledDeltaTime;
            }
        }

        public void TriggerHitstop(float duration, CombatResultType resultType)
        {
            float scale = resultType == CombatResultType.IaiPerfectDodge || resultType == CombatResultType.IaiCounterHit ? 0.08f : 0.12f;
            Time.timeScale = scale;
            hitstopTimer = Mathf.Max(hitstopTimer, duration);
        }

        private void HandleCombatFeedback(CombatResultType type, Vector3 hitPoint, string callout, FighterController target)
        {
            if (!string.IsNullOrEmpty(callout))
            {
                latestCallout = callout;
                calloutTimer = type == CombatResultType.IaiPerfectDodge || type == CombatResultType.IaiCounterHit ? 1.35f : 0.85f;
                calloutColor = GetColorForResult(type);
            }

            OnImpactPulse?.Invoke(type, hitPoint);
        }

        private Color GetColorForResult(CombatResultType type)
        {
            switch (type)
            {
                case CombatResultType.IaiPerfectDodge:
                case CombatResultType.IaiCounterHit:
                    return new Color(1.0f, 0.88f, 0.42f);
                case CombatResultType.SlashDeflect:
                    return new Color(1.0f, 0.94f, 0.72f);
                case CombatResultType.GuardBreak:
                case CombatResultType.KickGuardPierce:
                case CombatResultType.JujutsuThrow:
                    return new Color(1.0f, 0.56f, 0.30f);
                case CombatResultType.ThrustChipBlock:
                    return new Color(0.95f, 0.38f, 0.35f);
                case CombatResultType.IaiWrongDirection:
                    return new Color(0.95f, 0.25f, 0.25f);
                default:
                    return new Color(0.90f, 0.90f, 0.92f);
            }
        }

        private void HandleFighterDied(FighterController deadFighter)
        {
            if (outcome != DuelOutcome.None) return;

            outcome = deadFighter == enemy ? DuelOutcome.PlayerVictory : DuelOutcome.PlayerDefeat;
            if (player != null) player.SetInputLocked(true);
            if (enemy != null) enemy.SetInputLocked(true);

            latestCallout = outcome == DuelOutcome.PlayerVictory ? "一本" : "敗北";
            calloutColor = outcome == DuelOutcome.PlayerVictory ? new Color(1.0f, 0.86f, 0.45f) : new Color(0.9f, 0.28f, 0.26f);
            calloutTimer = 99f;

            OnDuelEnded?.Invoke(outcome);
        }

        public void ResetDuel()
        {
            Time.timeScale = 1f;
            hitstopTimer = 0f;
            outcome = DuelOutcome.None;
            latestCallout = "";
            calloutTimer = 0f;

            if (player != null) player.ResetFighter();
            if (enemy != null) enemy.ResetFighter();
            if (enemyAI != null) enemyAI.ResetAI();

            OnDuelReset?.Invoke();
        }

        public void SwitchPlayerWeapon(WeaponType type)
        {
            if (player == null) return;
            WeaponData data = FindWeaponData(type);
            player.EquipWeapon(data, type);
            ShowBanner($"武器変更: {SamuraiLabels.GetWeaponName(type)}", new Color(0.88f, 0.90f, 0.95f), 0.9f);
        }

        public void CycleEnemyWeapon(int delta)
        {
            if (enemy == null) return;
            int count = Enum.GetValues(typeof(WeaponType)).Length;
            int next = ((int)enemy.CurrentWeapon.weaponType + delta + count) % count;
            WeaponType type = (WeaponType)next;
            WeaponData data = FindWeaponData(type);
            enemy.EquipWeapon(data, type);
            ShowBanner($"敵武器: {SamuraiLabels.GetWeaponName(type)}", new Color(0.92f, 0.72f, 0.62f), 0.9f);
        }

        public void ToggleTrainingDummy()
        {
            trainingDummyMode = !trainingDummyMode;
            if (enemyAI != null)
            {
                enemyAI.SetTrainingMode(trainingDummyMode);
            }
            ShowBanner(trainingDummyMode ? "稽古モード（敵は防御・定期斬撃）" : "真剣勝負AI", new Color(0.76f, 0.92f, 0.86f), 1.2f);
        }

        private void ShowBanner(string text, Color color, float duration)
        {
            latestCallout = text;
            calloutColor = color;
            calloutTimer = duration;
        }

        private WeaponData FindWeaponData(WeaponType type)
        {
            if (weaponCatalog == null) return null;
            for (int i = 0; i < weaponCatalog.Length; i++)
            {
                if (weaponCatalog[i] != null && weaponCatalog[i].weaponType == type)
                    return weaponCatalog[i];
            }
            return null;
        }
    }
}
