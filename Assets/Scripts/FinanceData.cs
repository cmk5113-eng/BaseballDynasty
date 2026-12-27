using System;
using System.Collections.Generic;

namespace BaseballDynasty
{
    [Serializable]
    public sealed class MonthlyFinanceReport
    {
        public int Year;
        public int Month;

        public float TicketRevenueEok;
        public float BroadcastingRevenueEok;
        public float SponsorshipRevenueEok;
        public float MerchandiseRevenueEok;
        public float SponsorFixedRevenueEok, SponsorBonusRevenueEok;
        public int HomeGames, AwayGames, Attendance, AverageAttendance, Sellouts;
        public float Occupancy;
        public int FansEnd;
        public float PopularityEnd, LoyaltyEnd;

        public float PlayerPayrollExpenseEok;
        public float FrontOfficeExpenseEok;
        public float FacilityExpenseEok;
        public float MarketingExpenseEok;
        public float TravelExpenseEok;
        public float CampaignExpenseEok, MatchdayExpenseEok;
        public float FacilityCapitalInvestmentEok; // 착공 시 이미 현금에서 지출. 영업비용에 재합산하지 않는다.

        public float TotalRevenueEok;
        public float TotalExpenseEok;
        public float NetIncomeEok;
        public float CashAfterEok;

        public string MonthLabel => Year + "년 " + Month + "월";
    }

    [Serializable]
    public sealed class FinanceData
    {
        // 2027 프로토타입 기준값. 실제 리그 규정/연도 시스템은 이후 데이터화한다.
        public const float CompetitiveBalanceThresholdEok = 151.1709f;
        public const float CompetitiveBalanceFloorEok = 60.6538f;

        public float CashEok = 320f;
        public float AnnualOperatingBudgetEok = 420f;
        public float ParentCompanySupportLimitEok = 30f;

        public float MonthlyFrontOfficeExpenseEok = 2.2f;
        public float MonthlyFacilityExpenseEok = 2.0f;
        public float MonthlyMarketingExpenseEok = 1.8f;

        public readonly List<MonthlyFinanceReport> Reports = new();
        public BudgetData Budget = new();
        // Runtime-only link; restored after reading a save (the saved GameSession.Difficulty is authoritative).
        [NonSerialized] internal GameSession DifficultySession;
        public BusinessData Business { get; set; }
        public FacilityData Facilities { get; set; }
        public float GetFacilityMonthlyExpense(DateTime date) => (Facilities?.MonthlyMaintenance(date) ?? MonthlyFacilityExpenseEok) * LeagueEconomy.CostIndex(date.Year);

        public float GetAnnualPlayerPayroll(RosterData roster)
        {
            float total = 0f;

            foreach (var player in roster.FirstTeam)
                if (player.ContractYears > 0) total += player.SalaryEok;

            foreach (var player in roster.SecondTeam)
                if (player.ContractYears > 0) total += player.SalaryEok;

            return total;
        }

        // The full wage bill above is still used for cash/operating budgets.
        // Competitive balance is a separate top-40 domestic calculation.
        public static bool DomesticCapEligible(PlayerData p, int year) =>
            !p.Retired && !p.IsForeignPlayer && p.ContractYears > 0 &&
            (p.DraftEntrySeason == 0 || p.DraftEntrySeason < year);

        public static float DomesticCapAmount(PlayerData p, int year, bool includePotentialOptions = false) =>
            (p.SalaryEffectiveSeason > year ? p.PriorSeasonSalaryEok : p.SalaryEok) +
            Math.Max(0f, p.AnnualSigningBonusEok) +
            (includePotentialOptions ? Math.Max(0f, p.FAAnnualOptionEok) : 0f);

        public float GetDomesticCapPayroll(RosterData roster, int year, bool includePotentialOptions = false,
            PlayerData outgoing = null, float incomingAnnualCost = 0f)
        {
            if (!includePotentialOptions && outgoing == null && incomingAnnualCost == 0f && roster.DomesticCapSettledSeason == year)
                return roster.DomesticCapSettledEok;
            var costs = new List<float>();
            foreach (var player in RosterManagement.Players(roster))
                if (player != outgoing && DomesticCapEligible(player, year))
                    costs.Add(DomesticCapAmount(player, year, includePotentialOptions));
            if (incomingAnnualCost > 0f) costs.Add(incomingAnnualCost);
            costs.Sort((a, b) => b.CompareTo(a));
            float total = 0f;
            for (int i = 0; i < Math.Min(40, costs.Count); i++) total += costs[i];
            return total;
        }

        public static float SalaryForSeason(PlayerData p, int year)
        {
            if (p.Retired || p.DraftEntrySeason > year) return 0f;
            // Prior-season obligations survive December expiry; no new-season wage until signed.
            if (p.SalaryEffectiveSeason > year) return p.PriorSeasonSalaryEok;
            return p.ContractYears > 0 ? p.SalaryEok : 0f;
        }

        private float GetPlayerPayrollForYear(RosterData roster, int year)
        {
            float total = 0f;
            foreach (var player in roster.FirstTeam)
                total += SalaryForSeason(player, year);
            foreach (var player in roster.SecondTeam)
                total += SalaryForSeason(player, year);
            return total;
        }

        public bool TrySpend(float amountEok)
        {
            if (float.IsNaN(amountEok) || float.IsInfinity(amountEok) || amountEok < 0f ||
                float.IsNaN(CashEok) || float.IsInfinity(CashEok)) return false;
            if (amountEok == 0f) return true;

            if (CashEok + 0.0001f < amountEok)
                return false;

            CashEok -= amountEok;
            return true;
        }

        public bool TrySpend(float amountEok, DateTime date, BudgetCategory category, string description)
        {
            if (float.IsNaN(amountEok) || float.IsInfinity(amountEok) || amountEok < 0f || !TrySpend(amountEok)) return false;
            Budget.Record(date, category, amountEok, description);
            return true;
        }

        public MonthlyFinanceReport ForecastReport(int year, int month, RosterData roster, StaffData staff) => CalculateMonth(year, month, roster, staff, false);

        public MonthlyFinanceReport GetLatestReport()
        {
            if (Reports.Count == 0)
                return null;

            return Reports[Reports.Count - 1];
        }

        public MonthlyFinanceReport GetReport(int year, int month)
        {
            foreach (var report in Reports)
                if (report.Year == year && report.Month == month) return report;
            return null;
        }

        // Derived from settled monthly reports only; no new saved fields, cash changes,
        // or forecast values. Month=0 identifies the transient annual aggregate.
        public MonthlyFinanceReport GetAnnualReport(int year, out int settledMonths)
        {
            var total = new MonthlyFinanceReport { Year = year, Month = 0 };
            settledMonths = 0;
            int lastMonth = 0;
            var seen = new HashSet<int>();
            foreach (var r in Reports)
            {
                if (r.Year != year || r.Month < 1 || r.Month > 12 || !seen.Add(r.Month)) continue;
                settledMonths++;
                total.TicketRevenueEok += r.TicketRevenueEok;
                total.BroadcastingRevenueEok += r.BroadcastingRevenueEok;
                total.SponsorshipRevenueEok += r.SponsorshipRevenueEok;
                total.MerchandiseRevenueEok += r.MerchandiseRevenueEok;
                total.SponsorFixedRevenueEok += r.SponsorFixedRevenueEok;
                total.SponsorBonusRevenueEok += r.SponsorBonusRevenueEok;
                total.PlayerPayrollExpenseEok += r.PlayerPayrollExpenseEok;
                total.FrontOfficeExpenseEok += r.FrontOfficeExpenseEok;
                total.FacilityExpenseEok += r.FacilityExpenseEok;
                total.MarketingExpenseEok += r.MarketingExpenseEok;
                total.TravelExpenseEok += r.TravelExpenseEok;
                total.CampaignExpenseEok += r.CampaignExpenseEok;
                total.MatchdayExpenseEok += r.MatchdayExpenseEok;
                total.FacilityCapitalInvestmentEok += r.FacilityCapitalInvestmentEok;
                total.TotalRevenueEok += r.TotalRevenueEok;
                total.TotalExpenseEok += r.TotalExpenseEok;
                total.NetIncomeEok += r.NetIncomeEok;
                total.HomeGames += r.HomeGames;
                total.AwayGames += r.AwayGames;
                total.Attendance += r.Attendance;
                total.Sellouts += r.Sellouts;
                // A balance is a snapshot, never a sum of monthly balances.
                if (r.Month > lastMonth)
                {
                    lastMonth = r.Month;
                    total.CashAfterEok = r.CashAfterEok;
                    total.FansEnd = r.FansEnd;
                    total.PopularityEnd = r.PopularityEnd;
                    total.LoyaltyEnd = r.LoyaltyEnd;
                }
            }
            total.AverageAttendance = total.HomeGames > 0 ? (int)Math.Round((double)total.Attendance / total.HomeGames) : 0;
            return settledMonths == 0 ? null : total;
        }

        public float GetYearNetIncome(int year)
        {
            float total = 0f;
            foreach (var report in Reports)
            {
                if (report.Year == year)
                    total += report.NetIncomeEok;
            }

            return total;
        }

        public float GetMonthlyStaffAndFrontOfficeExpense(StaffData staff, int year = LeagueEconomy.BaseYear)
        {
            return MonthlyFrontOfficeExpenseEok * LeagueEconomy.CostIndex(year) *
                DifficultyRules.OfficeCostMultiplier(DifficultySession?.Difficulty) + staff.GetAnnualPayrollEok() / 12f;
        }

        public float GetProjectedAnnualNet(RosterData roster, StaffData staff, int year = 2027)
        {
            float total = 0f;
            for (int month = 1; month <= 12; month++)
                total += (GetReport(year, month) ?? CalculateMonth(year, month, roster, staff, false)).NetIncomeEok;

            return total;
        }

        public int SettleBetween(DateTime fromDate, DateTime toDate, RosterData roster, StaffData staff)
        {
            int settled = 0;
            DateTime boundary = new DateTime(fromDate.Year, fromDate.Month, 1).AddMonths(1);

            while (boundary <= toDate)
            {
                DateTime settledMonth = boundary.AddMonths(-1);

                if (!HasReport(settledMonth.Year, settledMonth.Month))
                {
                    var report = CalculateMonth(settledMonth.Year, settledMonth.Month, roster, staff, true);
                    Reports.Add(report);
                    settled++;
                }

                boundary = boundary.AddMonths(1);
            }

            return settled;
        }

        private bool HasReport(int year, int month)
        {
            foreach (var report in Reports)
            {
                if (report.Year == year && report.Month == month)
                    return true;
            }

            return false;
        }

        private MonthlyFinanceReport CalculateMonth(int year, int month, RosterData roster, StaffData staff, bool applyCash)
        {
            bool regularSeason = month >= 3 && month <= 10;
            bool peakSeason = month >= 4 && month <= 9;

            float revenueIndex = LeagueEconomy.RevenueIndex(year), costIndex = LeagueEconomy.CostIndex(year);
            float ticketRevenue = (regularSeason ? (peakSeason ? 11.5f : 7.0f) : 0.8f) * revenueIndex;
            float broadcastingRevenue = 6.5f * revenueIndex + (Business?.LocalMediaMonthly(year) ?? 0f);
            float sponsorshipRevenue = 5.5f * revenueIndex;
            float merchandiseRevenue = (regularSeason ? 3.5f : 2.2f) * revenueIndex;

            float payroll = GetPlayerPayrollForYear(roster, year) / 12f;
            float travel = (regularSeason ? 1.9f : 0.4f) * costIndex;
            // 실제 월은 원장에 기록된 발생액, 전망은 확정 일정과 현재 가격/계약 조건으로 추정.
            BusinessMonth business = Business == null ? null : applyCash ? Business.ActualMonth(year, month) : Business.ForecastMonth(year, month);
            if (business != null)
            {
                ticketRevenue = business.TicketRevenueEok;
                sponsorshipRevenue = business.SponsorshipRevenueEok;
                merchandiseRevenue = business.MerchandiseRevenueEok;
                travel = business.TravelExpenseEok;
            }

            var report = new MonthlyFinanceReport
            {
                Year = year,
                Month = month,

                TicketRevenueEok = ticketRevenue,
                BroadcastingRevenueEok = broadcastingRevenue,
                SponsorshipRevenueEok = sponsorshipRevenue,
                MerchandiseRevenueEok = merchandiseRevenue,
                SponsorFixedRevenueEok = business?.SponsorFixedEok ?? sponsorshipRevenue,
                SponsorBonusRevenueEok = business?.SponsorBonusEok ?? 0f,
                HomeGames = business?.HomeGames ?? 0, AwayGames = business?.AwayGames ?? 0,
                Attendance = business?.Attendance ?? 0, AverageAttendance = business?.AverageAttendance ?? 0,
                Sellouts = business?.Sellouts ?? 0, Occupancy = business?.Occupancy ?? 0f,
                FansEnd = business?.FansEnd ?? 0, PopularityEnd = business?.PopularityEnd ?? 0f, LoyaltyEnd = business?.LoyaltyEnd ?? 0f,

                PlayerPayrollExpenseEok = payroll,
                FrontOfficeExpenseEok = GetMonthlyStaffAndFrontOfficeExpense(staff, year),
                FacilityExpenseEok = (Facilities?.PeriodMaintenance(year, month) ?? MonthlyFacilityExpenseEok) * costIndex,
                FacilityCapitalInvestmentEok = Facilities?.CapitalSpent(year, month) ?? 0f,
                MarketingExpenseEok = business?.MarketingExpenseEok ?? MonthlyMarketingExpenseEok,
                CampaignExpenseEok = business?.CampaignExpenseEok ?? 0f,
                MatchdayExpenseEok = business?.MatchdayExpenseEok ?? 0f,
                TravelExpenseEok = travel
            };

            report.TotalRevenueEok =
                report.TicketRevenueEok +
                report.BroadcastingRevenueEok +
                report.SponsorshipRevenueEok +
                report.MerchandiseRevenueEok;

            report.TotalExpenseEok =
                report.PlayerPayrollExpenseEok +
                report.FrontOfficeExpenseEok +
                report.FacilityExpenseEok +
                report.MarketingExpenseEok +
                report.CampaignExpenseEok + report.MatchdayExpenseEok +
                report.TravelExpenseEok;

            report.NetIncomeEok = report.TotalRevenueEok - report.TotalExpenseEok;

            if (applyCash)
                CashEok += report.NetIncomeEok;

            report.CashAfterEok = applyCash ? CashEok : CashEok + report.NetIncomeEok;
            return report;
        }
    }
}
