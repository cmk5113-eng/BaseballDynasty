namespace BaseballDynasty
{
    // A single policy for the owner's difficulty. Opponent statistics and league rules are never modified.
    public static class DifficultyRules
    {
        public const string Normal = "보통";
        public const string Hard = "어려움";
        public const string Hardcore = "하드코어";

        public static int Level(string difficulty) => difficulty == Hardcore ? 2 : difficulty == Hard ? 1 : 0;
        public static string Name(string difficulty) => Level(difficulty) == 2 ? Hardcore : Level(difficulty) == 1 ? Hard : Normal;
        public static string Next(string difficulty) => Level(difficulty) == 0 ? Hard : Level(difficulty) == 1 ? Hardcore : Normal;
        public static float OpeningCash(string difficulty) => 320f - 60f * Level(difficulty);
        public static float OpeningTrust(string difficulty) => 60f - 5f * Level(difficulty);
        public static float AnnualBudget(string difficulty, int year) => (420f - 30f * Level(difficulty)) * LeagueEconomy.CostIndex(year);
        public static float SupportBase(string difficulty) => 30f - 5f * Level(difficulty);
        public static float OfficeCostMultiplier(string difficulty) => 1f + .18f * Level(difficulty);
        public static int SupportCooldownDays(string difficulty) => 90 + 15 * Level(difficulty);
        public static float SupportCashThreshold(string difficulty) => 180f - 30f * Level(difficulty);
        public static float SupportRequiredTrust(string difficulty, float amount)
            => (amount >= 20f ? 70f : amount >= 10f ? 55f : 40f) + 5f * Level(difficulty);
        public static float SupportTrustPenalty(string difficulty, float amount)
            => (amount >= 20f ? 8f : amount >= 10f ? 5f : 3f) + Level(difficulty);
        public static float NetImprovementTarget(string difficulty) => 5f * Level(difficulty);
        public static float FanGrowthPremium(string difficulty) => .01f * Level(difficulty);
        // Harder owner modes demand more ongoing fan engagement, not altered game outcomes.
        public static float FanRetentionPressure(string difficulty) => 1f + .15f * Level(difficulty);
        public static float TradePremium(string difficulty) => Level(difficulty) == 2 ? .15f : Level(difficulty) == 1 ? .08f : 0f;
        public static float FAPremium(string difficulty) => .04f * Level(difficulty);

        // Only the new-club factory sets opening resources. Loading an existing game never calls this.
        public static GameSession CreateNewSession(string difficulty, int ownerIndex = 0)
        {
            var s = new GameSession(ownerIndex) { Difficulty = Name(difficulty) };
            s.Finance.CashEok = OpeningCash(s.Difficulty);
            s.Finance.AnnualOperatingBudgetEok = AnnualBudget(s.Difficulty, s.Calendar.CurrentDate.Year);
            s.Finance.ParentCompanySupportLimitEok = SupportBase(s.Difficulty);
            s.Board.Trust = OpeningTrust(s.Difficulty);
            return s;
        }
    }
}

