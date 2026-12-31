namespace SamuraiAction
{
    public enum WeaponType
    {
        Katana = 0,      // 通常刀
        IaiKatana = 1,   // 居合刀
        DualBlades = 2,  // 二刀流
        OneHanded = 3    // 片手持ち
    }

    public enum SlashDirection
    {
        Left = 0,      // 左斬り（相手からは右から来る -> 右へ回避）
        Right = 1,     // 右斬り（相手からは左から来る -> 左へ回避）
        Overhead = 2,  // 兜割り・上段斬り（後ろ/斜め後ろへ回避）
        Thrust = 3     // 突き（横へ回避 / ガードを一部貫通）
    }

    public enum AttackKind
    {
        Slash = 0,
        Thrust = 1,
        Kick = 2,
        Jujutsu = 3,
        IaiCounter = 4
    }

    public enum FighterState
    {
        Idle = 0,
        Moving = 1,
        Attacking = 2,
        Guarding = 3,
        Sheathing = 4,
        Sheathed = 5,
        IaiStance = 6,
        IaiDodge = 7,
        IaiCounter = 8,
        Kicking = 9,
        Jujutsu = 10,
        HitStun = 11,
        GuardBroken = 12,
        Dead = 13
    }

    public enum DuelOutcome
    {
        None = 0,
        PlayerVictory = 1,
        PlayerDefeat = 2
    }

    public enum CombatResultType
    {
        None = 0,
        CleanHit = 1,
        SlashDeflect = 2,
        Blocked = 3,
        ThrustChipBlock = 4,
        GuardBreak = 5,
        KickGuardPierce = 6,
        JujutsuThrow = 7,
        IaiPerfectDodge = 8,
        IaiWrongDirection = 9,
        IaiCounterHit = 10
    }

    public static class SamuraiLabels
    {
        public static string GetWeaponName(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Katana: return "通常刀";
                case WeaponType.IaiKatana: return "居合刀";
                case WeaponType.DualBlades: return "二刀流";
                case WeaponType.OneHanded: return "片手持ち";
                default: return "刀";
            }
        }

        public static string GetDirectionName(SlashDirection dir)
        {
            switch (dir)
            {
                case SlashDirection.Left: return "左斬";
                case SlashDirection.Right: return "右斬";
                case SlashDirection.Overhead: return "上段";
                case SlashDirection.Thrust: return "突き";
                default: return "";
            }
        }

        public static string GetDirectionArrow(SlashDirection dir)
        {
            switch (dir)
            {
                case SlashDirection.Left: return "←";
                case SlashDirection.Right: return "→";
                case SlashDirection.Overhead: return "↓";
                case SlashDirection.Thrust: return "◎";
                default: return "";
            }
        }

        public static string GetStateName(FighterState state)
        {
            switch (state)
            {
                case FighterState.Idle: return "構え";
                case FighterState.Moving: return "歩法";
                case FighterState.Attacking: return "斬撃";
                case FighterState.Guarding: return "防御";
                case FighterState.Sheathing: return "納刀中";
                case FighterState.Sheathed: return "納刀";
                case FighterState.IaiStance: return "居合構え";
                case FighterState.IaiDodge: return "居合見切り";
                case FighterState.IaiCounter: return "居合一閃";
                case FighterState.Kicking: return "蹴り";
                case FighterState.Jujutsu: return "柔術";
                case FighterState.HitStun: return "硬直";
                case FighterState.GuardBroken: return "崩れ";
                case FighterState.Dead: return "戦闘不能";
                default: return "";
            }
        }

        /// <summary>
        /// 攻撃方向に対して居合回避で正解となる方向を返す。
        /// </summary>
        public static SlashDirection GetRequiredIaiDodgeDirection(SlashDirection incomingAttack)
        {
            switch (incomingAttack)
            {
                case SlashDirection.Left: return SlashDirection.Left;
                case SlashDirection.Right: return SlashDirection.Right;
                case SlashDirection.Overhead: return SlashDirection.Overhead;
                case SlashDirection.Thrust: return SlashDirection.Left; // 横への回避
                default: return SlashDirection.Overhead;
            }
        }
    }
}
