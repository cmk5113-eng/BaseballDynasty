using System;
namespace BaseballDynasty
{
    // Deterministic nominal economy; no stored state or random draws.
    public static class LeagueEconomy
    {
        public const int BaseYear = 2027;
        public const float AnnualCostGrowth = .025f;
        public const float AnnualRevenueGrowth = .020f;
        public const float AnnualSalaryGrowth = .035f;
        private static float Index(int year, float growth)
            => (float)Math.Pow(1d + growth, Math.Max(0, Math.Min(100, year - BaseYear)));
        public static float CostIndex(int year) => Index(year, AnnualCostGrowth);
        public static float RevenueIndex(int year) => Index(year, AnnualRevenueGrowth);
        public static float SalaryIndex(int year) => Index(year, AnnualSalaryGrowth);
        public static float PayrollThreshold(int year)
        {
            if (year <= 2025) return 137.1165f;
            if (year == 2026) return 143.9723f;
            if (year == 2027) return FinanceData.CompetitiveBalanceThresholdEok;
            // Published through 2028; extrapolate the game economy thereafter.
            return 158.7294f * (float)Math.Pow(1d + AnnualSalaryGrowth, Math.Max(0, Math.Min(100, year - 2028)));
        }
        public static float PayrollFloor(int year) => FinanceData.CompetitiveBalanceFloorEok * SalaryIndex(year);
    }
}
