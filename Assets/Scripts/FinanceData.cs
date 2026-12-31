using System;
using System.Collections.Generic;
using System.Linq;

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
        public float VenuePremiumEok, VenueSkyboxEok, VenueShopEok, VenueFoodEok, VenueAdsEok, VenueMuseumEok, VenueServiceExpenseEok;
        public float VenueThemeParkEok, VenueMallEok, VenueHotelEok, VenueResortEok;
        public float VenueRevenueEok => VenuePremiumEok+VenueSkyboxEok+VenueShopEok+VenueFoodEok+VenueAdsEok+VenueMuseumEok+VenueThemeParkEok+VenueMallEok+VenueHotelEok+VenueResortEok;
        public float FacilityCapitalInvestmentEok; // 착공 시 이미 현금에서 지출. 영업비용에 재합산하지 않는다.

        public float TotalRevenueEok;
        public float TotalExpenseEok;
        public float NetIncomeEok;
        public float CashAfterEok;

        public string MonthLabel => Year + "년 " + Month + "월";
    }

    // Calculation snapshot; not part of the serialized game graph.
    public sealed class DomesticCapSummary
    {
        public float GrossEok, ExemptEok;
        public float TotalEok => GrossEok - ExemptEok;
        public PlayerData ExemptPlayer;
        public string ExemptName;
        public bool Manual;
    }

    // Runtime-only snapshot of the exact top-40 cap for repeated FA price probes.
    // Re-rank one incoming contract without sorting the roster for each counterbid.
    public sealed class DomesticCapOfferProjection
    {
        public float BeforeEok { get; internal set; }
        public float AfterRemovalEok { get; internal set; }
        internal float GrossEok, CutoffEok, ExemptCost;
        internal bool FullTop40, ExemptAtCutoff, ManualExisting, ManualIncoming, IncomingEligible;

        public float Project(float annualCost)
        {
            if (annualCost <= 0f) return AfterRemovalEok;
            bool enters = !FullTop40 || annualCost > CutoffEok;
            float gross = GrossEok + (enters ? annualCost - CutoffEok : 0f);
            float exempt = enters && ExemptAtCutoff ? 0f : ExemptCost;
            if (ManualIncoming) exempt = enters ? annualCost : 0f;
            else if (!ManualExisting && enters && IncomingEligible) exempt = Math.Max(exempt, annualCost);
            return gross - exempt * FinanceData.FranchiseExemptionRate;
        }

        // Invert the entering-top-40 segment. Below the cutoff a new player
        // often consumes no cap room; a franchise exemption can create a jump.
        public float MaximumIncomingCost(float target)
        {
            float rate = FinanceData.FranchiseExemptionRate;
            float room = target - (GrossEok - CutoffEok);
            float exemption = ExemptAtCutoff ? 0f : ExemptCost;
            float entering = ManualIncoming ? room / (1f - rate) : room + exemption * rate;
            if (!ManualIncoming && !ManualExisting && IncomingEligible)
                entering = Math.Max(entering, room / (1f - rate));
            float below = FullTop40 && Project(CutoffEok) <= target + .001f ? CutoffEok : 0f;
            return Math.Max(below, entering > CutoffEok ? entering : 0f);
        }
    }

    // Only this receipt is new save data. Other direct cash flows already have
    // authoritative ledgers (budget, facilities, owner board and overseas cases).
    public sealed class FACompensationReceipt
    {
        public DateTime Date;
        public float AmountEok;
        public string PlayerName;
    }

    public sealed class FinanceBreakdownLine
    {
        public string Label;
        public float AmountEok;
    }

    // Derived display snapshot; never persisted and never settles a month.
    public sealed class FinancePeriodBreakdown
    {
        public readonly List<FinanceBreakdownLine> Revenue = new(), Expense = new(), DirectIncome = new(), DirectExpense = new();
        public int SettledMonths;
        public bool IncludesUnsettled;
        public bool IncompleteReceiptHistory;
        public float OperatingRevenue => Revenue.Sum(x=>x.AmountEok);
        public float OperatingExpense => Expense.Sum(x=>x.AmountEok);
        public float OperatingNet => OperatingRevenue-OperatingExpense;
        public float CashIncome => DirectIncome.Sum(x=>x.AmountEok);
        public float CashExpense => DirectExpense.Sum(x=>x.AmountEok);

        internal static void Add(List<FinanceBreakdownLine> rows,string label,float amount)
        {
            if(float.IsNaN(amount)||float.IsInfinity(amount)||Math.Abs(amount)<.000001f)return;
            var row=rows.FirstOrDefault(x=>x.Label==label);
            if(row==null)rows.Add(new FinanceBreakdownLine{Label=label,AmountEok=amount});
            else row.AmountEok+=amount;
        }

        internal void AddOperating(MonthlyFinanceReport r)
        {
            Add(Revenue,"입장권 수익",r.TicketRevenueEok);
            Add(Revenue,"중계권 수익",r.BroadcastingRevenueEok);
            Add(Revenue,"스폰서 고정 수익",r.SponsorFixedRevenueEok);
            Add(Revenue,"스폰서 성과 수익",r.SponsorBonusRevenueEok);
            float sponsorOther=r.SponsorshipRevenueEok-r.SponsorFixedRevenueEok-r.SponsorBonusRevenueEok;
            if(Math.Abs(sponsorOther)>.005f)Add(Revenue,"스폰서 기타 수익",sponsorOther);
            Add(Revenue,"상품·굿즈 수익",r.MerchandiseRevenueEok);
            Add(Revenue,"프리미엄 좌석",r.VenuePremiumEok);
            Add(Revenue,"스카이박스",r.VenueSkyboxEok);
            Add(Revenue,"공식 스토어",r.VenueShopEok);
            Add(Revenue,"식음료 매장",r.VenueFoodEok);
            Add(Revenue,"전광판 광고",r.VenueAdsEok);
            Add(Revenue,"역사관",r.VenueMuseumEok);
            Add(Revenue,"테마파크",r.VenueThemeParkEok);
            Add(Revenue,"쇼핑몰",r.VenueMallEok);
            Add(Revenue,"호텔",r.VenueHotelEok);
            Add(Revenue,"리조트",r.VenueResortEok);
            float otherRevenue=r.TotalRevenueEok-(r.TicketRevenueEok+r.BroadcastingRevenueEok+r.SponsorshipRevenueEok+r.MerchandiseRevenueEok+r.VenueRevenueEok);
            if(Math.Abs(otherRevenue)>.005f)Add(Revenue,"기타 영업수익 (이전 기록)",otherRevenue);
            Add(Expense,"선수 급여",r.PlayerPayrollExpenseEok);
            Add(Expense,"프런트·직원 급여",r.FrontOfficeExpenseEok);
            Add(Expense,"시설 유지비",r.FacilityExpenseEok);
            Add(Expense,"마케팅",r.MarketingExpenseEok);
            Add(Expense,"캠페인·팬 행사",r.CampaignExpenseEok);
            Add(Expense,"홈경기 운영비",r.MatchdayExpenseEok);
            Add(Expense,"이동·원정비",r.TravelExpenseEok);
            Add(Expense,"부대시설 사업 운영비",r.VenueServiceExpenseEok);
            float otherExpense=r.TotalExpenseEok-(r.PlayerPayrollExpenseEok+r.FrontOfficeExpenseEok+r.FacilityExpenseEok+
                r.MarketingExpenseEok+r.CampaignExpenseEok+r.MatchdayExpenseEok+r.TravelExpenseEok+r.VenueServiceExpenseEok);
            if(Math.Abs(otherExpense)>.005f)Add(Expense,"기타 영업비용 (이전 기록)",otherExpense);
        }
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
        public List<FACompensationReceipt> FACompensationReceipts = new();
        public DateTime FACompensationTrackingSince;
        public DateTime CareerPayTrackingSince;
        public Dictionary<int, DomesticCapBand> DomesticCapBands = new();

        // A band is fixed once per season. Future years are not forecast as actual policy.
        public DomesticCapBand GetDomesticCapBand(int year)
        {
            if (DomesticCapBands != null && DomesticCapBands.TryGetValue(year, out var band)) return band;
            return new DomesticCapBand { Year = year, AverageEok = LeagueEconomy.PayrollThreshold(year) / LeagueEconomy.DomesticCapUpperRatio,
                LowerEok = LeagueEconomy.PayrollFloor(year), UpperEok = LeagueEconomy.PayrollThreshold(year), Estimated = true };
        }

        public void InitializeDomesticCapBand(int year, IEnumerable<RosterData> rosters)
        {
            DomesticCapBands ??= new Dictionary<int, DomesticCapBand>();
            if (DomesticCapBands.ContainsKey(year)) return;
            var teams = rosters.ToList();
            bool settled = teams.Count > 0 && teams.All(r => r.DomesticCapSettledSeason == year - 1);
            // Gross top-40 pay is the league reference, before each team's franchise exemption.
            var values = teams.Select(r => settled ? r.DomesticCapSettledEok + r.FranchiseCapSettledExemptionEok :
                GetDomesticCapSummary(r, year).GrossEok).OrderBy(x => x).ToList();
            float average = values.Count == 0 ? 0f : values.Average();
            if (DomesticCapBands.TryGetValue(year - 1, out var previous) && previous.AverageEok > 0f && values.Count >= 4)
            {
                // A collapsed roster is not a market wage reference. Preserve league-relative
                // payrolls, but prevent a cascade of upper-cap violations from a sudden collapse.
                float floor = previous.AverageEok * .65f;
                var functioning = values.Where(x => x >= floor).ToList();
                if (functioning.Count >= 4 && values.Any(x => x < previous.AverageEok * .50f)) average = functioning.Average();
                average = Math.Max(previous.AverageEok * .95f, Math.Min(previous.AverageEok * 1.15f, average));
            }
            DomesticCapBands[year] = average > 0f ? DomesticCapBand.FromAverage(year, average, !settled) : GetDomesticCapBand(year);
        }

        public float SettleDomesticCapPenalty(RosterData roster, int year, float affordableLowerFine = float.PositiveInfinity)
        {
            if (roster.DomesticCapSettledSeason != year || roster.DomesticCapPenaltySeason >= year) return 0f;
            var band = GetDomesticCapBand(year);
            // A missing intervening year is not a consecutive violation.
            if (roster.DomesticCapPenaltySeason != year - 1)
                roster.DomesticCapUpperStreak = roster.DomesticCapLowerStreak = 0;
            float payroll = roster.DomesticCapSettledEok;
            roster.DomesticCapUpperStreak = band.Excess(payroll) > .001f ? roster.DomesticCapUpperStreak + 1 : 0;
            roster.DomesticCapLowerStreak = band.Shortfall(payroll) > .001f ? roster.DomesticCapLowerStreak + 1 : 0;
            roster.DomesticCapPenaltySeason = year;
            float fine = band.Penalty(payroll, roster.DomesticCapUpperStreak, roster.DomesticCapLowerStreak);
            // Do not finance a lower-floor sanction with debt. Upper-cap overspending
            // retains its existing compulsory penalties.
            if (band.Shortfall(payroll) > .001f)
                fine = Math.Min(fine, Math.Max(0f, affordableLowerFine));
            roster.DomesticCapPenaltyEok = fine;
            return roster.DomesticCapPenaltyEok;
        }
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

        public const int FranchiseRegistrationMinimum = 7;
        public const float FranchiseExemptionRate = .50f;

        public static void RegisterClubSeason(PlayerData p, int clubId, int year)
        {
            if (p == null || p.IsForeignPlayer || clubId < 0 || year <= 0 ||
                (p.DraftEntrySeason > 0 && p.DraftEntrySeason > year)) return;
            p.CapRegistrationSeasons ??= new Dictionary<int, List<int>>();
            if (!p.CapRegistrationSeasons.TryGetValue(clubId, out var years))
                p.CapRegistrationSeasons.Add(clubId, years = new List<int>());
            if (!years.Contains(year)) years.Add(year);
        }

        public static int FranchiseRegisteredSeasons(PlayerData p, int clubId, int year, bool projectedRegistration = false)
        {
            if (p == null || p.IsForeignPlayer || clubId < 0) return 0;
            List<int> years = null;
            p.CapRegistrationSeasons?.TryGetValue(clubId, out years);
            int count = years == null ? 0 : years.Count(y => y <= year);
            // A contracted player (or proposed FA signing) is assumed registered
            // for the projected season. Never carry another club's service.
            if (projectedRegistration && (years == null || !years.Contains(year)) &&
                (p.DraftEntrySeason == 0 || p.DraftEntrySeason <= year)) count++;
            return count;
        }

        public static void CaptureFranchiseRegistration(RosterData roster, int clubId, DateTime date)
        {
            if (clubId < 0) return;
            roster.FranchiseCapClubId = clubId;
            foreach (var p in RosterManagement.Players(roster).Distinct())
            {
                if (p.Retired || p.IsForeignPlayer || p.ContractYears <= 0 || p.DraftEntrySeason > date.Year ||
                    p.SalaryEffectiveSeason > date.Year) continue;
                // Opening fictional rosters use the existing conservative estimate
                // of previous tenure, not total FA service from other clubs.
                if (p.CapRegistrationSeasons == null && p.ClubIdentity?.ClubId == clubId &&
                    p.ClubIdentity.Joined != default && p.ClubIdentity.Joined.Year < DynastyEnding.StartYear)
                    for (int y = p.ClubIdentity.Joined.Year; y < DynastyEnding.StartYear; y++)
                        RegisterClubSeason(p, clubId, y);
                // January is the pre-registration period; contract forecasts still
                // include the prospective season. A December signing is for next year.
                if (date.Month == 1) continue;
                if (date.Month == 12 && p.ClubIdentity?.ClubId == clubId &&
                    p.ClubIdentity.Joined.Year == date.Year && p.ClubIdentity.Joined.Month == 12) continue;
                // Ordinary contract and military reserve both retain club-registration history.
                RegisterClubSeason(p, clubId, date.Year);
            }
        }

        public static void BackfillFranchiseRegistration(GameSession session)
        {
            // Legacy saves have no registration ledger. Recover evidenced club
            // splits (including ordinary 2군) and the current uninterrupted tenure.
            var league = session.League;
            foreach (var season in league.Seasons.Concat(league.Futures.Seasons))
                foreach (var r in season.Players.Values)
                {
                    if (r.ClubSplits != null && r.ClubSplits.Count > 0)
                    {
                        foreach (var id in r.ClubSplits.Keys)
                            if (id >= 0 && id < league.Clubs.Count) RegisterClubSeason(r.Player, id, season.Year);
                    }
                    else if (r.LastClubId >= 0 && r.LastClubId < league.Clubs.Count)
                        RegisterClubSeason(r.Player, r.LastClubId, season.Year);
                }
            var date = session.Calendar.CurrentDate;
            foreach (var club in league.Clubs)
            {
                foreach (var p in RosterManagement.Players(club.Roster).Distinct())
                {
                    var identity = p.ClubIdentity;
                    if (p.IsForeignPlayer || identity?.ClubId != club.Id || identity.Joined == default) continue;
                    int first = identity.Joined.Year + (identity.Joined.Month == 12 ? 1 : 0);
                    for (int y = first; y < date.Year; y++) RegisterClubSeason(p, club.Id, y);
                }
                CaptureFranchiseRegistration(club.Roster, club.Id, date);
            }
        }

        private static bool FranchiseEligible(RosterData roster, PlayerData p, int year) =>
            p != null && !p.Retired && !p.IsForeignPlayer &&
            (p.DraftEntrySeason == 0 || p.DraftEntrySeason < year) &&
            FranchiseRegisteredSeasons(p, roster.FranchiseCapClubId, year, true) >= FranchiseRegistrationMinimum;

        public static List<PlayerData> FranchiseCapCandidates(RosterData roster, int year) =>
            RosterManagement.Players(roster).Distinct().Where(p => DomesticCapEligible(p, year) && FranchiseEligible(roster, p, year))
                .OrderByDescending(p => DomesticCapAmount(p, year, true)).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();

        private static DomesticCapSummary CalculateDomesticCap(RosterData roster, int year,
            Func<PlayerData, float> amount, PlayerData outgoing = null, float incomingAnnualCost = 0f, PlayerData incomingPlayer = null)
        {
            var costs = new List<(PlayerData Player, float Cost)>();
            foreach (var player in RosterManagement.Players(roster).Distinct())
                if (player != outgoing && player != incomingPlayer && DomesticCapEligible(player, year))
                    costs.Add((player, Math.Max(0f, amount(player))));
            if (incomingAnnualCost > 0f) costs.Add((incomingPlayer, incomingAnnualCost));
            return SummarizeDomesticCosts(roster,year,costs);
        }

        private static DomesticCapSummary SummarizeDomesticCosts(RosterData roster,int year,List<(PlayerData Player,float Cost)> costs,
            List<(PlayerData Player,float Cost)> top = null)
        {
            // The highest-paid 40 are selected by gross compensation first.
            top ??= costs.OrderByDescending(x => x.Cost).Take(40).ToList();
            var result = new DomesticCapSummary { GrossEok = top.Sum(x => x.Cost) };
            var preferred = roster.FranchiseCapChoiceSeason == year ? roster.FranchiseCapChoice : null;
            // A chosen player must still belong to this projected roster. If he
            // leaves, auto-designate an eligible replacement for the year-end calculation.
            bool manual = preferred != null && costs.Any(x => x.Player == preferred) && FranchiseEligible(roster, preferred, year);
            var chosen = manual ? top.FirstOrDefault(x => x.Player == preferred) :
                top.FirstOrDefault(x => FranchiseEligible(roster, x.Player, year));
            result.Manual = manual;
            result.ExemptPlayer = manual ? preferred : chosen.Player;
            result.ExemptName = result.ExemptPlayer?.Name;
            result.ExemptEok = chosen.Cost * FranchiseExemptionRate;
            return result;
        }

        public DomesticCapSummary GetDomesticCapSummary(RosterData roster, int year, bool includePotentialOptions = false,
            PlayerData outgoing = null, float incomingAnnualCost = 0f, PlayerData incomingPlayer = null)
        {
            if (!includePotentialOptions && outgoing == null && incomingAnnualCost == 0f && roster.DomesticCapSettledSeason == year)
                return new DomesticCapSummary { GrossEok = roster.DomesticCapSettledEok + roster.FranchiseCapSettledExemptionEok,
                    ExemptEok = roster.FranchiseCapSettledExemptionEok, ExemptName = roster.FranchiseCapSettledName };
            return CalculateDomesticCap(roster, year, p => DomesticCapAmount(p, year, includePotentialOptions), outgoing, incomingAnnualCost, incomingPlayer);
        }

        public float GetDomesticCapPayroll(RosterData roster, int year, bool includePotentialOptions = false,
            PlayerData outgoing = null, float incomingAnnualCost = 0f, PlayerData incomingPlayer = null) =>
            GetDomesticCapSummary(roster, year, includePotentialOptions, outgoing, incomingAnnualCost, incomingPlayer).TotalEok;

        public DomesticCapOfferProjection PrepareDomesticCapOffer(RosterData roster, int year,
            PlayerData outgoing, PlayerData incoming)
        {
            var all = RosterManagement.Players(roster).Distinct()
                .Where(p => DomesticCapEligible(p, year))
                .Select(p => (Player:p, Cost:Math.Max(0f, DomesticCapAmount(p, year, true)))).ToList();
            var remaining = all.Where(x => x.Player != outgoing && x.Player != incoming).ToList();
            var top = remaining.OrderByDescending(x => x.Cost).Take(40).ToList();
            var baseline = SummarizeDomesticCosts(roster, year, remaining, top);
            var preferred = roster.FranchiseCapChoiceSeason == year ? roster.FranchiseCapChoice : null;
            bool full = top.Count == 40;
            bool incomingEligible = FranchiseEligible(roster, incoming, year);
            return new DomesticCapOfferProjection
            {
                BeforeEok = remaining.Count == all.Count ? baseline.TotalEok : SummarizeDomesticCosts(roster, year, all).TotalEok,
                AfterRemovalEok = baseline.TotalEok,
                GrossEok = baseline.GrossEok, CutoffEok = full ? top[top.Count - 1].Cost : 0f,
                FullTop40 = full, ExemptCost = baseline.ExemptEok / FranchiseExemptionRate,
                ExemptAtCutoff = full && baseline.ExemptEok > 0f && top[top.Count - 1].Player == baseline.ExemptPlayer,
                ManualExisting = baseline.Manual, ManualIncoming = preferred == incoming && incomingEligible,
                IncomingEligible = incomingEligible
            };
        }

        // Re-rank the destination roster after swapping up to three players each.
        // Do not subtract full annual payroll: the top-40 cutoff and one club-
        // specific franchise exemption can change on both sides.
        public DomesticCapSummary GetDomesticCapAfterTrade(RosterData roster,int year,
            IEnumerable<PlayerData> outgoing,IEnumerable<PlayerData> incoming,bool includePotentialOptions=false)
        {
            var removed=new HashSet<PlayerData>(outgoing??Enumerable.Empty<PlayerData>());
            var players=RosterManagement.Players(roster).Where(p=>!removed.Contains(p))
                .Concat(incoming??Enumerable.Empty<PlayerData>()).Distinct().Where(p=>DomesticCapEligible(p,year));
            var costs=players.Select(p=>(Player:p,Cost:Math.Max(0f,DomesticCapAmount(p,year,includePotentialOptions)))).ToList();
            return SummarizeDomesticCosts(roster,year,costs);
        }

        public DomesticCapSummary SettleDomesticCap(RosterData roster, int year, IReadOnlyDictionary<PlayerData, float> paidOptions)
        {
            var result = CalculateDomesticCap(roster, year, p => DomesticCapAmount(p, year) +
                (paidOptions != null && paidOptions.TryGetValue(p, out float paid) ? Math.Max(0f, paid) : 0f));
            roster.DomesticCapSettledSeason = year;
            roster.DomesticCapSettledEok = result.TotalEok;
            roster.FranchiseCapSettledName = result.ExemptName;
            roster.FranchiseCapSettledExemptionEok = result.ExemptEok;
            return result;
        }

        public (float Fine, float Distribution) SettleDomesticCapCharges(RosterData roster, int year, DateTime date, float affordable)
        {
            if (roster.DomesticCapSettledSeason != year || roster.DomesticCapPenaltySeason >= year) return (0f, 0f);
            var distributed = DistributeDomesticFloor(roster, year, date, affordable);
            return (SettleDomesticCapPenalty(roster, year, Math.Max(0f, affordable - distributed)), distributed);
        }

        private float DistributeDomesticFloor(RosterData roster, int year, DateTime date, float affordable)
        {
            if (roster.DomesticCapSettledSeason != year || roster.DomesticCapPenaltySeason >= year) return 0f;
            var eligible = RosterManagement.Players(roster).Distinct().Where(p => !p.IsForeignPlayer &&
                !MilitaryRules.IsServing(p, date) && SalaryForSeason(p, year) > 0f).ToList();
            if (eligible.Count == 0) return 0f;
            float gap = GetDomesticCapBand(year).Shortfall(roster.DomesticCapSettledEok);
            int cents = (int)Math.Floor(Math.Max(0f, Math.Min(gap * .50f, affordable)) * 100d + .0001d);
            if (cents <= 0) return 0f;
            int share = cents / eligible.Count, remainder = cents % eligible.Count;
            for (int i = 0; i < eligible.Count; i++)
                CareerPayHistory.RecordSupplement(eligible[i], year, (share + (i < remainder ? 1 : 0)) / 100f);
            return cents / 100f;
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

        public void ReceiveFACompensation(DateTime date,float amount,string playerName)
        {
            if(float.IsNaN(amount)||float.IsInfinity(amount)||amount<=0f)return;
            CashEok+=amount;
            if(FACompensationTrackingSince==default)FACompensationTrackingSince=date.Date;
            FACompensationReceipts.Add(new FACompensationReceipt{Date=date.Date,AmountEok=amount,PlayerName=playerName});
        }

        // from/through are inclusive. Closed months use the settled report; the
        // open month contributes only recorded day/match business accruals, not
        // invented pro-rated salaries or media income. Direct payments have
        // already moved cash and are kept separate from operating accruals.
        public FinancePeriodBreakdown PeriodBreakdown(GameSession s,DateTime from,DateTime through,bool includeOpenMonth=true,bool closedMonthsOnly=false)
        {
            from=from.Date;through=through.Date;
            var result=new FinancePeriodBreakdown();
            if(through<from)return result;
            var now=s.Calendar.CurrentDate.Date;
            if(through>now)through=now;
            if(through<from)return result;
            var periods=new HashSet<(int Year,int Month)>();
            foreach(var report in Reports.OrderBy(r=>r.Year).ThenBy(r=>r.Month))
            {
                if(report.Month<1||report.Month>12)continue;
                var month=new DateTime(report.Year,report.Month,1);
                if(month<new DateTime(from.Year,from.Month,1)||month>through||!periods.Add((report.Year,report.Month)))continue;
                result.AddOperating(report);result.SettledMonths++;
            }
            if(includeOpenMonth&&Business!=null&&now>=from&&now<=through&&GetReport(now.Year,now.Month)==null)
            {
                var m=Business.ActualMonth(now.Year,now.Month);
                result.IncludesUnsettled=true;
                var accrued=new MonthlyFinanceReport{Year=now.Year,Month=now.Month,TicketRevenueEok=m.TicketRevenueEok,
                    SponsorshipRevenueEok=m.SponsorshipRevenueEok,SponsorFixedRevenueEok=m.SponsorFixedEok,SponsorBonusRevenueEok=m.SponsorBonusEok,
                    MerchandiseRevenueEok=m.MerchandiseRevenueEok,MarketingExpenseEok=m.MarketingExpenseEok,
                    CampaignExpenseEok=m.CampaignExpenseEok,MatchdayExpenseEok=m.MatchdayExpenseEok,TravelExpenseEok=m.TravelExpenseEok,
                    VenuePremiumEok=m.VenuePremiumEok, VenueSkyboxEok=m.VenueSkyboxEok, VenueShopEok=m.VenueShopEok, VenueFoodEok=m.VenueFoodEok, VenueAdsEok=m.VenueAdsEok, VenueMuseumEok=m.VenueMuseumEok, VenueServiceExpenseEok=m.VenueServiceExpenseEok,
                    VenueThemeParkEok=m.VenueThemeParkEok, VenueMallEok=m.VenueMallEok, VenueHotelEok=m.VenueHotelEok, VenueResortEok=m.VenueResortEok,
                    TotalRevenueEok=m.TicketRevenueEok+m.SponsorshipRevenueEok+m.MerchandiseRevenueEok+m.VenueRevenueEok,
                    TotalExpenseEok=m.MarketingExpenseEok+m.CampaignExpenseEok+m.MatchdayExpenseEok+m.TravelExpenseEok+m.VenueServiceExpenseEok};
                result.AddOperating(accrued);
            }
            bool InPeriod(DateTime d)=>d.Date>=from&&d.Date<=through&&(!closedMonthsOnly||periods.Contains((d.Year,d.Month)));
            foreach(var p in Budget.Payments.Where(p=>InPeriod(p.Date)))
            {
                // Existing transaction descriptions have a stable cause before
                // the player/staff name or package details (" · " or ": ").
                string label=string.IsNullOrWhiteSpace(p.Description)?BudgetData.Label(p.Category):
                    p.Description.Split(new[]{" · ",": "},StringSplitOptions.None)[0].Trim();
                FinancePeriodBreakdown.Add(result.DirectExpense,label,p.AmountEok);
            }
            if(Facilities!=null)
            {
                foreach(var p in Facilities.Projects.Where(p=>InPeriod(p.Start)))
                    FinancePeriodBreakdown.Add(result.DirectExpense,Facilities.Definition(p.Kind).Name+(p.FromLevel == p.TargetLevel ? " 개보수" : " 증축"),p.CostEok);
                foreach(var p in Facilities.Venues.Where(p=>InPeriod(p.Start)))
                    FinancePeriodBreakdown.Add(result.DirectExpense,"신구장 착공",p.CostEok);
                foreach(var p in Facilities.StadiumBusiness.Projects(0).Where(p=>InPeriod(p.Start)))
                    FinancePeriodBreakdown.Add(result.DirectExpense,StadiumBusinessData.Definition(p.Kind).Name+" 시설 투자",p.CostEok);
                foreach(var m in Facilities.StadiumBusiness.Memorials.Where(m=>m.ClubId==0&&InPeriod(m.Date)))
                    FinancePeriodBreakdown.Add(result.DirectExpense,StadiumBusinessData.MemorialLabel(m.Kind)+" 기념사업",m.CostEok);
            }
            else foreach(var r in Reports.Where(r=>periods.Contains((r.Year,r.Month))))
                FinancePeriodBreakdown.Add(result.DirectExpense,"시설 투자",r.FacilityCapitalInvestmentEok);
            foreach(var c in s.Board.Contributions.Where(c=>InPeriod(c.Date)))
                FinancePeriodBreakdown.Add(result.DirectIncome,"모기업 자본지원",c.AmountEok);
            foreach(var c in s.Overseas.Cases.Where(c=>c.OriginClubId==0&&c.Accepted!=null&&InPeriod(c.Resolved)))
                FinancePeriodBreakdown.Add(result.DirectIncome,"해외 이적료",c.FeeEok);
            foreach(var c in FACompensationReceipts.Where(c=>InPeriod(c.Date)))
                FinancePeriodBreakdown.Add(result.DirectIncome,"FA 보상금",c.AmountEok);
            result.IncompleteReceiptHistory=FACompensationTrackingSince!=default&&from<FACompensationTrackingSince ||
                Budget.TrackingSince!=default&&Budget.TrackingSince>from&&Budget.TrackingSince.Year>DynastyEnding.StartYear&&Budget.TrackingSince<=through;
            return result;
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
                total.VenuePremiumEok+=r.VenuePremiumEok;
                total.VenueSkyboxEok+=r.VenueSkyboxEok;
                total.VenueShopEok+=r.VenueShopEok;
                total.VenueFoodEok+=r.VenueFoodEok;
                total.VenueAdsEok+=r.VenueAdsEok;
                total.VenueMuseumEok+=r.VenueMuseumEok;
                total.VenueThemeParkEok+=r.VenueThemeParkEok;
                total.VenueMallEok+=r.VenueMallEok;
                total.VenueHotelEok+=r.VenueHotelEok;
                total.VenueResortEok+=r.VenueResortEok;
                total.VenueServiceExpenseEok+=r.VenueServiceExpenseEok;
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
                    CareerPayHistory.RecordMonth(roster, settledMonth.Year, settledMonth.Month);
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
                VenuePremiumEok=business?.VenuePremiumEok??0f,
                VenueSkyboxEok=business?.VenueSkyboxEok??0f,
                VenueShopEok=business?.VenueShopEok??0f,
                VenueFoodEok=business?.VenueFoodEok??0f,
                VenueAdsEok=business?.VenueAdsEok??0f,
                VenueMuseumEok=business?.VenueMuseumEok??0f,
                VenueServiceExpenseEok=business?.VenueServiceExpenseEok??0f,
                VenueThemeParkEok=business?.VenueThemeParkEok??0f,
                VenueMallEok=business?.VenueMallEok??0f,
                VenueHotelEok=business?.VenueHotelEok??0f,
                VenueResortEok=business?.VenueResortEok??0f,
                TravelExpenseEok = travel
            };

            report.TotalRevenueEok =
                report.TicketRevenueEok +
                report.BroadcastingRevenueEok +
                report.SponsorshipRevenueEok +
                report.MerchandiseRevenueEok + report.VenueRevenueEok;

            report.TotalExpenseEok =
                report.PlayerPayrollExpenseEok +
                report.FrontOfficeExpenseEok +
                report.FacilityExpenseEok +
                report.MarketingExpenseEok +
                report.CampaignExpenseEok + report.MatchdayExpenseEok +
                report.TravelExpenseEok + report.VenueServiceExpenseEok;

            report.NetIncomeEok = report.TotalRevenueEok - report.TotalExpenseEok;

            if (applyCash)
                CashEok += report.NetIncomeEok;

            report.CashAfterEok = applyCash ? CashEok : CashEok + report.NetIncomeEok;
            return report;
        }
    }
}


