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
        public static float PayrollThreshold(int year) => FinanceData.CompetitiveBalanceThresholdEok * SalaryIndex(year);
        public static float PayrollFloor(int year) => FinanceData.CompetitiveBalanceFloorEok * SalaryIndex(year);
    }
}
