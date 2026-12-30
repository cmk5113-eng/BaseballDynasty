using System;
namespace BaseballDynasty
{
    // Nominal inflation indices and legacy/default references. Actual caps are saved per league season.
    public sealed class DomesticCapBand
    {
        public int Year;
        public float AverageEok, LowerEok, UpperEok;
        public bool Estimated; // opening roster estimate or legacy reference, rather than a full settlement

        public float Excess(float payroll) => Math.Max(0f, payroll - UpperEok);
        public float Shortfall(float payroll) => Math.Max(0f, LowerEok - payroll);
        public float Penalty(float payroll, int upperStreak, int lowerStreak)
        {
            // Independent consecutive-season streaks; a compliant year resets both.
            return (float)Math.Round(Excess(payroll) * (upperStreak <= 1 ? .50f : upperStreak == 2 ? 1f : 1.50f) +
                Math.Min(LowerEok * .10f, Shortfall(payroll) * (lowerStreak <= 1 ? .10f : lowerStreak == 2 ? .15f : .20f)), 2);
        }

        public static DomesticCapBand FromAverage(int year, float average, bool estimated = false) =>
            new DomesticCapBand { Year = year, AverageEok = average, Estimated = estimated,
                LowerEok = (float)Math.Round(average * LeagueEconomy.DomesticCapLowerRatio, 2),
                UpperEok = (float)Math.Round(average * LeagueEconomy.DomesticCapUpperRatio, 2) };
    }

    public static class LeagueEconomy
    {
        public const int BaseYear = 2027;
        public const float DomesticCapUpperRatio = 1.20f;
        public const float DomesticCapLowerRatio = .75f;

        public const float AnnualCostGrowth = .025f;
        public const float AnnualRevenueGrowth = .025f;
        public const float AnnualSalaryGrowth = .025f;
        // Applied only to new domestic contracts; never rewrite signed terms retroactively.
        public static float MinimumDomesticSalary(int year) =>
            (float)(Math.Ceiling(RosterManagement.MinimumSalaryEok * (double)SalaryIndex(year) * 100d - .0001d) / 100d);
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

