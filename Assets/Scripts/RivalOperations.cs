using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class RivalMonthReport
    {
        public int ClubId, Year, Month;
        public float RevenueEok, PayrollEok, OtherExpenseEok, NetEok, CashAfterEok;
        public float DetailTicketEok, DetailMerchandiseEok, DetailVenueEok, DetailSponsorEok, DetailMediaEok;
        public float DetailFacilityEok, DetailMarketingEok, DetailOtherEok, DetailRecoveryFundingEok, DetailDebtRepaymentEok, DetailDebtAfterEok;
    }

    public sealed class RivalMove
    {
        public DateTime Date;
        public int ClubId, OtherClubId = -1;
        public string Kind, Detail;
        public PlayerData Player, OtherPlayer;
    }

    // The owner controls only club 0. Rivals run their own finances and recruitment.
    public sealed class RivalOperations
    {
        public readonly List<RivalMonthReport> Reports = new();
        public readonly List<RivalMove> Moves = new();
        public DateTime LastSettledThrough;
        public int LastActionMonth, LastStrategySeason;
        private static readonly string[] Roles = { "SP", "RP", "C", "1B", "2B", "3B", "SS", "LF", "CF", "RF" };
        private const float Reserve = 10f;

        public static DateTime MonthStart(DateTime date) => new DateTime(date.Year, date.Month, 1);
        private static IEnumerable<PlayerData> Players(TradeClub club) => RosterManagement.Players(club.Roster);
        public static float Payroll(TradeClub club) => Players(club).Where(p => p.ContractYears > 0).Sum(p => p.SalaryEok + p.FAAnnualOptionEok);
        public RivalMonthReport Latest(int clubId) => Reports.LastOrDefault(x => x.ClubId == clubId);
        public static float MeanAge(TradeClub club) => club.Roster.FirstTeam.Count == 0 ? 0f : (float)club.Roster.FirstTeam.Average(p => p.Age);
        public static int RoleCount(TradeClub club, string role) => Players(club).Count(p => !p.Retired && Role(p) == role);
        private static string Role(PlayerData p) => p.PrimaryPosition == "CP" ? "RP" : p.PrimaryPosition;
        private static int MinRole(string role) => role == "SP" ? 6 : role == "RP" ? 9 : 3;
        private static int StarterSlots(string role) => role == "SP" ? 5 : role == "RP" ? 7 : 1;
        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
        private static float Ability(PlayerData p) => p.IsPitcher ?
            p.Stuff * .35f + p.Control * .30f + p.Velocity * .20f + p.Stamina * .15f :
            p.Contact * .35f + p.Power * .30f + p.Discipline * .20f + p.Athleticism * .15f;

        // Stable imperfect scouting; no hidden numbers are shown in the owner's report.
        public static float Estimate(PlayerData player, TradeClub club)
        {
            var rng = new GameRandom(unchecked(GameRandom.StableHash(player.Name) + GameRandom.StableHash(club.Name) * 31));
            float error = Math.Max(3f, 13f - (club.Negotiation - 45) * .22f);
            return Ability(player) + (float)(rng.NextDouble() * 2d - 1d) * error;
        }

        public void Initialize(DateTime date)
        {
            // Legacy cash is the opening balance; never charge previous months retroactively.
            LastSettledThrough = MonthStart(date);
            LastActionMonth = 0; LastStrategySeason = date.Year - 1;
        }

        // A distressed club receives a repayable liquidity bridge, never an income windfall.
        // The principal survives save/load and must be repaid before discretionary investment.
        private float BridgeLiquidity(TradeClub club, int clubId, DateTime date, float minimumCash)
        {
            float amount = Math.Max(0f, minimumCash - club.CashEok);
            if (amount <= .001f) return 0f;
            club.CashEok += amount;
            club.RecoveryDebtEok += amount;
            club.Strategy = "리빌딩";
            Record(date, clubId, "구단 회생 지원", amount.ToString("0.00") + "억 / 상환 잔액 " + club.RecoveryDebtEok.ToString("0.00") + "억");
            return amount;
        }

        public static bool InRecovery(TradeClub club, int year) =>
            club.RecoveryDebtEok > .01f || club.CashEok < 35f * LeagueEconomy.CostIndex(year);

        private List<RivalMonthReport> RecentReports(int clubId)
        {
            var recent = new List<RivalMonthReport>(12);
            for (int i = Reports.Count - 1; i >= 0 && recent.Count < 12; i--)
                if (Reports[i].ClubId == clubId) recent.Add(Reports[i]);
            return recent;
        }

        private float AnnualMargin(TradeClub club, int clubId, int year, List<RivalMonthReport> history = null)
        {
            var recent = history ?? RecentReports(clubId);
            if (recent.Count == 0) return Math.Max(Payroll(club) * 1.1f, 105f * LeagueEconomy.RevenueIndex(year));
            // Annualizing a January/February low gate alone would cause false insolvency.
            float baseline = Math.Max(Payroll(club) * 1.05f, 105f * LeagueEconomy.RevenueIndex(year));
            return recent.Sum(r => (r.RevenueEok - r.OtherExpenseEok) * LeagueEconomy.RevenueIndex(year) /
                LeagueEconomy.RevenueIndex(r.Year)) + baseline * (12 - recent.Count) / 12f;
        }

        // Called before any contract or draft changes for the new date.
        public void SettleBetween(GameSession session, DateTime from, DateTime to)
        {
            if (LastSettledThrough == default) Initialize(from);
            var boundary = MonthStart(to);
            while (LastSettledThrough < boundary)
            {
                var month = LastSettledThrough;
                foreach (var team in session.League.Clubs.Skip(1))
                {
                    var club = team.Rival;
                    var business = session.Business.ActualMonth(month.Year, month.Month, team.Id);
                    float index = LeagueEconomy.CostIndex(month.Year);
                    float sponsor = business.SponsorshipRevenueEok, media = business.RivalMediaRevenueEok;
                    // v60 saves may have an already-simulated, not-yet-settled month.
                    if (sponsor <= 0f && media <= 0f)
                    {
                        float popularity = business.PopularityEnd > 0 ? business.PopularityEnd : session.Business.Clubs[team.Id].Popularity;
                        sponsor = (3.8f + popularity * .035f) * LeagueEconomy.RevenueIndex(month.Year);
                        media = 6.5f * LeagueEconomy.RevenueIndex(month.Year);
                    }
                    float revenue = business.TicketRevenueEok + business.MerchandiseRevenueEok + business.VenueRevenueEok + sponsor + media;
                    float payroll = Players(club).Sum(p => FinanceData.SalaryForSeason(p, month.Year)) / 12f;
                    CareerPayHistory.RecordMonth(club.Roster, month.Year, month.Month);
                    float facilities = session.Facilities.RivalPeriodMaintenance(team.Id, month.Year, month.Month) * index;
                    float marketing = business.MarketingExpenseEok + business.CampaignExpenseEok;
                    float general = 4.2f * index + business.TravelExpenseEok + business.MatchdayExpenseEok + business.VenueServiceExpenseEok;
                    float other = facilities + marketing + general;
                    float net = revenue - payroll - other;
                    club.CashEok += net;
                    float minimum = Reserve * index;
                    float repayment = Math.Min(club.RecoveryDebtEok, Math.Min(Math.Max(0f, net) * .40f,
                        Math.Max(0f, club.CashEok - Math.Max(60f * index, (payroll + other) * 3f))));
                    club.CashEok -= repayment; club.RecoveryDebtEok -= repayment;
                    float support = BridgeLiquidity(club, team.Id, month.AddMonths(1), minimum);
                    Reports.Add(new RivalMonthReport { ClubId = team.Id, Year = month.Year, Month = month.Month,
                        RevenueEok = revenue, PayrollEok = payroll, OtherExpenseEok = other, NetEok = net, CashAfterEok = club.CashEok,
                        DetailTicketEok = business.TicketRevenueEok, DetailMerchandiseEok = business.MerchandiseRevenueEok,
                        DetailVenueEok = business.VenueRevenueEok, DetailSponsorEok = sponsor, DetailMediaEok = media,
                        DetailFacilityEok = facilities, DetailMarketingEok = marketing, DetailOtherEok = general,
                        DetailRecoveryFundingEok = support, DetailDebtRepaymentEok = repayment, DetailDebtAfterEok = club.RecoveryDebtEok });
                }
                LastSettledThrough = month.AddMonths(1);
            }
        }

        private void Record(DateTime date, int id, string kind, string detail, PlayerData player = null, int otherId = -1, PlayerData other = null)
            => Moves.Add(new RivalMove { Date = date, ClubId = id, Kind = kind, Detail = detail, Player = player, OtherClubId = otherId, OtherPlayer = other });

        public RivalMove LastRelease(PlayerData p) => Moves.LastOrDefault(x => x.Player == p && x.Kind == "재계약 포기" &&
            p.LastRosterMovement == x.Date.ToString("yyyy-MM-dd") + " 재계약 포기");

        // Decisions use public standings, estimated talent and cash, not the owner's hidden player ratings.
        // A season with fewer than 40 games is too noisy for a competitive strategy change.
        public static string ChooseStrategy(string current, float cash, int games, int rank,
            float gamesBehindFifth, float winPct, float runDiffPerGame, bool seasonEnd)
        {
            if (cash < 30f) return "리빌딩";
            if (seasonEnd)
                return rank >= 8 ? "리빌딩" : rank <= 4 ? "우승 도전" : "균형 운영";
            if (games < 40) return current;
            // Separate entry and exit thresholds reduce monthly strategy oscillation.
            if (current == "우승 도전" && rank <= 6 && gamesBehindFifth <= 3f && winPct >= .46f)
                return current;
            if (current == "리빌딩" && (gamesBehindFifth > 3f || winPct < .48f || cash < 45f))
                return current;
            if (rank <= 4 && winPct >= .52f && runDiffPerGame >= -.15f && cash >= 55f)
                return "우승 도전";
            if (rank >= 8 && gamesBehindFifth >= 7f && winPct < .44f && runDiffPerGame < -.30f)
                return "리빌딩";
            return "균형 운영";
        }

        public static string FinancialHealth(TradeClub club)
        {
            if (club.RecoveryDebtEok > .01f || club.CashEok < Reserve) return "위기";
            if (club.CashEok < 30f) return "긴축";
            if (club.CashEok < 55f) return "주의";
            return "안정";
        }

        public static float PayrollTarget(TradeClub club, float annualMargin, float recentMonthlyNet, int year = LeagueEconomy.BaseYear, DomesticCapBand band = null)
        {
            float index = LeagueEconomy.CostIndex(year);
            float flexibility = Clamp((club.CashEok - 55f * index) * .10f, -22f * index, 35f * index);
            bool winNow = club.Strategy == "우승 도전";
            float target = annualMargin * (winNow && club.CashEok >= 55f * index ? .94f : .86f) + flexibility +
                (winNow ? 18f : club.Strategy == "리빌딩" ? -10f : 2f) * index;
            // Keep a buffer for upcoming operating losses; never cancel existing contracts.
            float projectedCash = club.CashEok + Math.Min(0f, recentMonthlyNet) * 3f;
            if (projectedCash < 30f) target -= Clamp(30f - projectedCash, 0f, 30f);
            bool recovery = InRecovery(club, year);
            if (recovery) target = Math.Min(target, Math.Max(0f, annualMargin * .70f));
            float fullPayroll = Payroll(club);
            float capPayroll = new FinanceData().GetDomesticCapPayroll(club.Roster, year, true);
            // The AI's operational budget covers all players, so add wages outside the domestic cap.
            float outsideCap = Math.Max(0f, fullPayroll - capPayroll);
            float upper = band?.UpperEok ?? LeagueEconomy.PayrollThreshold(year);
            // Well-funded contenders can deliberately approach (not exceed) a higher
            // budget, while a rebuilding club retains a meaningful cash reserve.
            float reinvest = club.CashEok > 150f * index && recentMonthlyNet > 0f ?
                Math.Min(upper * .12f, (club.CashEok - 150f * index) * .03f) : 0f;
            // The floor remains enforceable by the existing lower-cap sanction, but is
            // not a license to promise unaffordable wages. Essential depth is funded separately.
            float adequate = 47f * LeagueEconomy.MinimumDomesticSalary(year);
            float affordable = Math.Max(adequate, Math.Max(0f, annualMargin) * (recovery ? .78f : .94f) +
                Math.Max(0f, club.CashEok - 120f * index) * (recovery ? 0f : .025f));
            return Math.Max(fullPayroll, Math.Min(affordable, Clamp(target + (recovery ? 0f : reinvest),
                adequate, Math.Max(adequate, upper + outsideCap))));
        }

        private static int AvailableDepth(GameSession s, TradeClub club, string role, DateTime date)
            => Players(club).Count(p => Role(p) == role && RosterManagement.AvailableForRoster(p,date,s.Injuries));

        private void Replan(GameSession session, DateTime date)
        {
            var season = session.League.Seasons.LastOrDefault(x => x.Postseason?.Complete == true);
            int completedYear = season?.Year ?? date.Year - 1;
            bool newSeason = completedYear > LastStrategySeason;
            var ranking = season?.FinalSeasonOrder();
            var current = session.League.Current;
            var liveRanking = current != null && current.Year == date.Year ? current.Ranked() : null;
            foreach (var team in session.League.Clubs.Skip(1))
            {
                var club = team.Rival;
                if (newSeason && season != null)
                {
                    int rank = ranking.FindIndex(x => x.Club.Id == team.Id) + 1;
                    string strategy = ChooseStrategy(club.Strategy, club.CashEok, 144, rank, 0f, 0f, 0f, true);
                    if (strategy != club.Strategy)
                    {
                        Record(date, team.Id, "전략 변경", club.Strategy + " → " + strategy + " (" + rank + "위)");
                        club.Strategy = strategy;
                    }
                    // Existing deficit is refinanced, not erased; monthly repayments remain obligatory.
                    BridgeLiquidity(club, team.Id, date, Reserve * LeagueEconomy.CostIndex(date.Year));
                }

                BridgeLiquidity(club, team.Id, date, Reserve * LeagueEconomy.CostIndex(date.Year));
                // Reassess during the season, but not immediately after the final annual review.
                if ((!newSeason || season == null) && liveRanking != null && date.Month >= 5 && date.Month <= 8)
                {
                    var standing = current.Standings[team.Id];
                    var fifth = liveRanking[Math.Min(4, liveRanking.Count - 1)];
                    int rank = liveRanking.FindIndex(x => x.Club.Id == team.Id) + 1;
                    float gap = ((fifth.Wins - standing.Wins) + (standing.Losses - fifth.Losses)) / 2f;
                    float diff = standing.RunDiff / (float)Math.Max(1, standing.Games);
                    string next = ChooseStrategy(club.Strategy, club.CashEok, standing.Games, rank, gap, standing.WinPct, diff, false);
                    if (next != club.Strategy)
                    {
                        Record(date, team.Id, "시즌 중 전략 변경", club.Strategy + " → " + next +
                            " / " + rank + "위, 5위와 " + gap.ToString("+0.0;-0.0;0.0") + "경기");
                        club.Strategy = next;
                    }
                }
                else if (club.CashEok < 30f && club.Strategy != "리빌딩")
                {
                    Record(date, team.Id, "재정 긴축", club.Strategy + " → 리빌딩 / 현금 부족");
                    club.Strategy = "리빌딩";
                }

                var history = RecentReports(team.Id);
                float annualMargin = AnnualMargin(club, team.Id, date.Year, history);
                if (InRecovery(club, date.Year)) club.Strategy = "리빌딩";
                session.Business.PlanRivalBusiness(team, date, InRecovery(club, date.Year) || annualMargin < Payroll(club),
                    annualMargin - Payroll(club));
                float recentNet = history.Count == 0 ? 0f : history.Take(3).Average(r => r.NetEok);
                int capYear = ForeignPlayerMarket.ContractSeason(date);
                club.PayrollBudgetEok = PayrollTarget(club, annualMargin, recentNet, capYear, session.Finance.GetDomesticCapBand(capYear));

                // Rank weakness using active depth and estimated quality of rotation/starting roles.
                club.PriorityPosition = Roles.OrderBy(role =>
                {
                    var fitting = Players(club).Where(p => Role(p) == role && RosterManagement.AvailableForRoster(p,date,session.Injuries)).ToList();
                    int slots = StarterSlots(role);
                    var scores = fitting.Select(p => Estimate(p, club)).OrderByDescending(x => x).Take(slots).ToList();
                    float quality = (scores.Sum() + Math.Max(0, slots - scores.Count) * 42f) / slots;
                    float shortage = Math.Max(0, MinRole(role) - fitting.Count) * 4.5f;
                    float youth = club.Strategy == "리빌딩" && fitting.Count > 0 ?
                        Math.Max(0f, (float)fitting.Average(p => p.Age) - 28f) * 1.2f : 0f;
                    return quality - shortage - youth;
                }).First();
            }
            if (newSeason) LastStrategySeason = completedYear;
        }

        // Maximum willingness relative to an independent performance-based benchmark,
        // never the agent's asking price. An AI with no role for the player can pass.
        public static bool IsPriorityPosition(TradeClub club, PlayerData player) =>
            club != null && Role(player) == (club.PriorityPosition == "CP" ? "RP" : club.PriorityPosition);

        public static float FAInterest(TradeClub club, FACandidate candidate) =>
            FAInterest(club, candidate, candidate.Asking.Years);

        public static float FAInterest(TradeClub club, FACandidate candidate, int years) =>
            AssessFA(club, candidate, years).Interest;

        internal readonly struct FARecruitment
        {
            public readonly float Interest, Need;
            public readonly bool Priority;
            public FARecruitment(float interest, float need, bool priority)
            { Interest = interest; Need = need; Priority = priority; }
        }

        internal static FARecruitment AssessFA(TradeClub club, FACandidate candidate, int years)
        {
            var p = candidate.Player;
            string role = Role(p);
            var depth = Players(club).Where(x => !x.Retired && !MilitaryRules.IsServing(x) &&
                (x.ContractYears > 0 || x.RenewalPendingSeason > 0) && Role(x) == role)
                .Select(x => Estimate(x, club)).OrderByDescending(x => x).ToList();
            bool shortage = depth.Count < MinRole(role);
            bool priority = IsPriorityPosition(club, p);
            bool need = priority || shortage;
            bool original = club == candidate.Origin;
            int slots = StarterSlots(role);
            float incumbent = depth.Count == 0 ? 50f : depth[Math.Min(slots, depth.Count) - 1];
            float upgrade = Estimate(p, club) - incumbent;
            if (!need && upgrade < (original ? -8f : -3f)) return default;
            if (shortage && upgrade < -12f && !original) return default;
            bool winNow = club.Strategy == "우승 도전";
            bool rebuild = club.Strategy == "리빌딩";
            float interest = .82f + (original ? .14f : 0f) + (priority ? .18f : 0f);
            interest += Clamp(upgrade * .012f, -.18f, .22f);
            if (shortage) interest += .10f;
            if (winNow) interest += .13f + (priority ? .12f : 0f);
            else if (rebuild) interest += p.Age <= 28 ? .05f : p.Age >= 33 ? -.18f : -.05f;
            else interest += .03f;
            if (club.CashEok < 45f) interest -= .10f;
            if (rebuild && p.Age >= 32 && years >= 3) interest -= .10f;
            float ceiling = winNow ? 1.55f : rebuild ? 1.18f : 1.36f;
            bool starterVacancy = depth.Count < slots;
            // Separate urgency from the player's market value. An excellent
            // bench luxury is still less urgent than an empty starting position.
            float urgency = .12f + (priority ? .25f : 0f) +
                (starterVacancy ? .32f : shortage ? .15f : 0f) +
                .30f * Clamp((upgrade + 3f) / 30f, 0f, 1f) + (original ? .12f : 0f);
            urgency -= Clamp((-upgrade - 3f) / 25f, 0f, .25f);
            return new FARecruitment(Clamp(interest + (club.Negotiation - 70) * .001f, .45f, ceiling),
                Clamp(urgency, .05f, 1f), priority);
        }

        internal readonly struct FACapPlan
        {
            public readonly float HardLimit, OfferLimit, PriceFactor, Allocation;
            public FACapPlan(float hard, float offer, float price, float allocation)
            { HardLimit=hard; OfferLimit=offer; PriceFactor=price; Allocation=allocation; }
        }

        internal static FACapPlan PlanFACap(TradeClub club, FARecruitment recruitment,
            DomesticCapOfferProjection cap, DomesticCapBand band, int year)
        {
            float upper = Math.Max(1f, band.UpperEok);
            float room = Math.Max(0f, upper - cap.AfterRemovalEok);
            float pressure = Clamp(room / (upper * .25f), 0f, 1f);
            float need = recruitment.Need;
            // Reserve discretionary cap/payroll for other needs instead of
            // allocating all available money to the first player evaluated.
            float allocation = Clamp(.25f + .75f * need, .25f, 1f);
            float tightPrice = .62f + .34f * need;
            float price = (.72f + .28f * need) * (tightPrice + (1f - tightPrice) * pressure);
            bool fundedContender = club.Strategy == "우승 도전" &&
                club.CashEok >= 75f * LeagueEconomy.CostIndex(year) && club.Roster.DomesticCapUpperStreak < 2;
            // An urgent win-now target may consume a small, bounded overage.
            // Ordinary market bids never increase an existing over-cap deficit.
            bool urgent = need >= .78f && (recruitment.Priority || need >= .90f);
            float risk = fundedContender && urgent ? upper * .04f : 0f;
            float hardLimit = Math.Max(cap.BeforeEok, upper + risk);
            float extra = room <= upper * .15f ? risk : 0f;
            float offerLimit = Math.Min(hardLimit, cap.AfterRemovalEok + room * allocation + extra);
            return new FACapPlan(hardLimit, offerLimit, price, allocation);
        }

        // Called only after the player's current contract and prior-season obligations have expired.
        public bool TryNonRenewal(PlayerData p, TradeClub club, int clubId, LeagueSimulation league, DateTime date, TryoutMarket tryouts)
        {
            if (club == null || clubId <= 0 || p.ContractYears > 0 || p.Retired || p.PostingNegotiation || p.DraftEntrySeason > date.Year) return false;
            var roster = Players(club).ToList();
            if (roster.Count < 46 || roster.Count(x => x != p && x.IsPitcher == p.IsPitcher && !x.Retired &&
                !MilitaryRules.IsServing(x,date) && !PlayerLifeEvents.IsSuspended(x,date) && x.DraftEntrySeason <= date.Year &&
                (league.Injuries == null || !league.Injuries.IsUnavailable(x,date))) < (p.IsPitcher ? 22 : 25)) return false;
            if (Moves.Count(m => m.Date == date && m.ClubId == clubId && m.Kind == "재계약 포기") >= (InRecovery(club, date.Year) ? 10 : 6)) return false;
            if (league.Injuries != null && league.Injuries.IsUnavailable(p, date)) return false;
            float estimate = Estimate(p, club);
            var season = league.Seasons.LastOrDefault(s => s.Year == date.Year);
            var record = season?.Record(p);
            bool spare = record == null || (p.IsPitcher ? record.Pitching.Outs < 120 : record.Batting.PA < 130);
            bool weak = record != null && (p.IsPitcher ? record.Pitching.Outs >= 120 && record.Pitching.ERA > 5.8f : record.Batting.PA >= 130 && record.Batting.OPS < .61f);
            bool rebuilding = club.Strategy == "리빌딩";
            bool draftSpace = !p.IsForeignPlayer && RosterManagement.DomesticCount(club.Roster) >= 61 && spare && p.Age >= 24 && estimate < 62f;
            bool poorValue = p.IsForeignPlayer ? (weak || spare && estimate < 66f) :
                (spare && estimate < (rebuilding ? 61f : 57f) && (p.Age >= 27 || club.CashEok < 35f)) ||
                (rebuilding && p.Age >= 33 && estimate < 70f && (spare || weak)) || draftSpace;
            // In recovery, expensive surplus veterans are not automatically re-signed.
            if (InRecovery(club, date.Year) && p.Age >= 29 && (spare || weak) &&
                p.SalaryEok > LeagueEconomy.MinimumDomesticSalary(date.Year) * 4f) poorValue = true;
            // Avoid leaving a position uncovered, except a foreign contract whose slot can be replaced.
            if (!poorValue || (!p.IsForeignPlayer && RoleCount(club, Role(p)) <= MinRole(Role(p)))) return false;
            if (!p.IsForeignPlayer && tryouts == null) return false;
            club.Roster.FirstTeam.Remove(p); club.Roster.SecondTeam.Remove(p);
            p.ContractYears = 0; p.RenewalPendingSeason = 0; p.FAAnnualOptionEok = 0f; p.AnnualSigningBonusEok = 0f;
            p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 재계약 포기";
            if (!p.IsForeignPlayer) tryouts.RegisterReleased(p, p.SalaryEok, date.Year);
            Record(date, clubId, "재계약 포기", p.Name + " · " + p.PrimaryPosition + (p.IsForeignPlayer ? " / 외국인 계약 종료" : " / 트라이아웃"), p);
            return true;
        }

        // The September draft precedes the December contract settlement. Make
        // room before picking, without treating a release as a free cancellation.
        public int PrepareDraft(GameSession session, DateTime date)
        {
            if (session == null || session.Draft.Started || date != DraftMarket.EventDate(session.Draft.ClassYear - 1))
                return 0;
            var season = session.League.Seasons.LastOrDefault(s => s.Year == date.Year);
            var previous = session.League.Seasons.LastOrDefault(s => s.Year == date.Year - 1);
            var futures = session.League.Futures.Seasons.LastOrDefault(s => s.Year == date.Year);
            if (season == null || season.GamesPlayed < 200) return 0;
            int released = 0;
            foreach (var team in session.League.Clubs.Skip(1))
            {
                var club = team.Rival;
                // Aim for eight picks (ten for rebuilding clubs), not a mandatory cut quota.
                int target = DraftMarket.DomesticRosterLimit - (club.Strategy == "리빌딩" ? 10 : 8);
                int needed = Math.Max(0, RosterManagement.DomesticCount(club.Roster) - target);
                if (needed == 0) continue;
                float budgetFloor = Reserve + 10f * LeagueEconomy.SalaryIndex(date.Year);
                bool Available(PlayerData p) => RosterManagement.AvailableForRoster(p,date,session.Injuries);
                bool PoorMajor(PlayerData p)
                {
                    var rec = season.Record(p);
                    return p.IsPitcher ? rec == null || rec.Pitching.Outs < 90 || rec.Pitching.ERA > 6f :
                        rec == null || rec.Batting.PA < 100 || rec.Batting.OPS < .60f;
                }
                bool Proven(PlayerData p, LeagueSeason year, bool minor)
                {
                    var rec = year?.Record(p);
                    if (rec == null) return false;
                    return p.IsPitcher ? rec.Pitching.Outs >= (minor ? 75 : 180) && rec.Pitching.ERA <= 4.5f :
                        rec.Batting.PA >= (minor ? 100 : 200) && rec.Batting.OPS >= .72f;
                }
                bool Candidate(PlayerData p)
                {
                    if (p.IsForeignPlayer || !Available(p) || p.Age < 24 || p.ContractYears > 1 ||
                        p.FACompensationReserved || p.PostingNegotiation ||
                        (p.DraftEntrySeason > 0 && p.DraftEntrySeason > date.Year - 2) ||
                        (p.Age <= 26 && (p.PotentialOverall >= 75 || p.PotentialOverall - Estimate(p, club) >= 12f)))
                        return false;
                    return PoorMajor(p) && !Proven(p, futures, true) && !Proven(p, previous, false) &&
                        Estimate(p, club) < (club.Strategy == "리빌딩" ? 69f : 65f);
                }
                var candidates = Players(club).Where(Candidate)
                    .OrderBy(p => Estimate(p, club) + .20f * p.PotentialOverall - .65f * Math.Max(0, p.Age - 26) +
                        (club.Roster.FirstTeam.Contains(p) ? 8f : 0f)).ToList();
                foreach (var p in candidates)
                {
                    if (needed <= 0) break;
                    // Count only eligible remaining players for the position/depth floor.
                    var remaining = Players(club).Where(x => x != p && Available(x)).ToList();
                    if (remaining.Count < 35 || remaining.Count(x => x.IsPitcher == p.IsPitcher) < (p.IsPitcher ? 22 : 25) ||
                        remaining.Count(x => Role(x) == Role(p)) < MinRole(Role(p))) continue;
                    float cost = session.RosterManagement.ReleaseCost(p, date);
                    if (club.CashEok - cost < budgetFloor) continue;
                    float lastSalary = p.SalaryEok;
                    club.CashEok -= cost;
                    club.Roster.FirstTeam.Remove(p); club.Roster.SecondTeam.Remove(p);
                    p.ContractYears = 0; p.RenewalPendingSeason = 0;
                    p.FAAnnualOptionEok = 0f; p.AnnualSigningBonusEok = 0f;
                    p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 드래프트 대비 방출";
                    session.Tryouts.RegisterReleased(p, lastSalary, date.Year);
                    Record(date, team.Id, "드래프트 대비 방출", p.Name + " · " + p.PrimaryPosition +
                        " / 성적 및 육성 평가 / 계약 정산 " + cost.ToString("0.00") + "억 / 트라이아웃", p);
                    needed--; released++;
                }
            }
            return released;
        }

        public void RecordRenewal(DateTime date, int clubId, PlayerData player)
        {
            if (clubId <= 0) return;
            Record(date, clubId, "외국인 재계약", player.Name + " · 1년 / 연봉 " + player.SalaryEok.ToString("0.00") + "억 / 계약금 " + player.AnnualSigningBonusEok.ToString("0.00") + "억 / 총액 $" + player.ForeignContractTotalUsd.ToString("N0"), player);
        }

        public void RecordRenewalDeclined(DateTime date, int clubId, PlayerData player)
        {
            if (clubId <= 0) return;
            Record(date, clubId, "재계약 포기", player.Name + " · 외국인 재계약 조건 미충족 / 계약 종료", player);
        }

        public void RecordDomesticCapPenalty(DateTime date, int clubId, string kind, float amount)
            => Record(date, clubId, kind, amount.ToString("0.00") + "억");

        public void RecordFA(DateTime date, int clubId, FACandidate candidate, FAOffer offer)
        {
            if (clubId <= 0) return;
            Record(date, clubId, "FA 계약", candidate.Player.Name + " · " + offer.Years + "년 / 연봉 " + offer.SalaryEok.ToString("0.0") + "억", candidate.Player);
        }

        private static bool CanAfford(TradeClub club, float salary, float bonus, int year) =>
            club.CashEok - bonus >= Reserve * LeagueEconomy.CostIndex(year) && Payroll(club) + salary <= club.PayrollBudgetEok + .001f;

        private static float Fit(PlayerData p, TradeClub club, int year = LeagueEconomy.BaseYear)
        {
            float quality = Estimate(p, club);
            // An unsettled player may be a reasonable outgoing candidate; new teams do not inherit that dispute.
            if (Players(club).Contains(p) && ClubhouseData.Profile(p).TradeRequest) quality -= 3f;
            float age = club.Strategy == "리빌딩" ? (29 - p.Age) * .65f : (p.Age <= 32 ? 0f : -(p.Age - 32) * .4f);
            float costWeight = club.Strategy == "리빌딩" || club.CashEok < 55f ? 1.5f : .65f;
            float cost = (p.SalaryEok + p.FAAnnualOptionEok) / LeagueEconomy.SalaryIndex(year) * costWeight;
            return quality + age - cost + (Role(p) == club.PriorityPosition ? 6f : 0f) +
                Math.Max(0, MinRole(Role(p)) - RoleCount(club, Role(p))) * 2.5f;
        }

        private bool SignDomestic(GameSession s, LeagueClub team, DateTime date)
        {
            var club = team.Rival;
            int count = RosterManagement.DomesticCount(club.Roster);
            int target = date.Month <= 3 ? (club.Strategy == "리빌딩" ? 57 : 59) : 55;
            var usable = Players(club).Where(p => RosterManagement.AvailableForRoster(p,date,s.Injuries)).ToList();
            int hitGap = Math.Max(0, 25 - usable.Count(p => !p.IsPitcher));
            int armGap = Math.Max(0, 22 - usable.Count(p => p.IsPitcher));
            bool depthNeed = hitGap > 0 || armGap > 0;
            bool emergency = depthNeed || AvailableDepth(s, club, club.PriorityPosition, date) < StarterSlots(club.PriorityPosition);
            if (count >= RosterManagement.DomesticLimit || (date.Month > 7 && !depthNeed) || (!emergency && count >= target) || s.Tryouts.Candidates.Count <= 4) return false;
            var c = s.Tryouts.Candidates.Where(x => !x.Player.Retired && !x.Player.IsForeignPlayer && x.Player.DraftEntrySeason <= date.Year &&
                (!MilitaryRules.IsServing(x.Player,date) && !PlayerLifeEvents.IsSuspended(x.Player,date)) &&
                (depthNeed ? (x.Player.IsPitcher ? armGap > 0 : hitGap > 0) : count < target || Role(x.Player) == club.PriorityPosition) &&
                (s.Injuries == null || !s.Injuries.IsUnavailable(x.Player, date)))
                .Select(x => new { Candidate = x, Salary = s.Tryouts.GetNegotiatedSalary(x, club.Negotiation, date.Year) })
                .Where(x => CanAfford(club, x.Salary, x.Salary * .2f, date.Year) &&
                    (!InRecovery(club, date.Year) || x.Salary <= LeagueEconomy.MinimumDomesticSalary(date.Year) * 2f))
                .OrderByDescending(x => Fit(x.Candidate.Player, club, date.Year) - x.Salary / LeagueEconomy.SalaryIndex(date.Year) * 4f + (x.Candidate.Player.IsPitcher ? armGap : hitGap) * 3f).FirstOrDefault();
            if (c == null) return false;
            var p = c.Candidate.Player;
            club.CashEok -= c.Salary * .2f;
            p.SalaryEok = c.Salary; p.PriorSeasonSalaryEok = 0f; p.SalaryEffectiveSeason = date.Year;
            p.ContractYears = 1; p.RenewalPendingSeason = 0; p.FAAnnualOptionEok = 0f; p.ContractDetails = null;
            p.AnnualSigningBonusEok = c.Salary * .2f;
            p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 트라이아웃 영입";
            club.Roster.AddToSecondTeam(p); s.Tryouts.Supply.MarkSigned(p, date); s.Tryouts.Remove(c.Candidate);
            Record(date, team.Id, "트라이아웃 영입", p.Name + " · " + p.PrimaryPosition + " / 연봉 " + c.Salary.ToString("0.00") + "억", p);
            return true;
        }

        private bool SignForeign(GameSession s, LeagueClub team, DateTime date)
        {
            var club = team.Rival;
            if (InRecovery(club, date.Year)) return false;
            if (club.Roster.GetRegularForeignCount() >= 3 && club.Roster.GetAsianQuotaCount() >= 1) return false;
            var market = s.ForeignMarket;
            int regular = market.Candidates.Count(x => !x.IsAsianQuota), asian = market.Candidates.Count(x => x.IsAsianQuota);
            var c = market.Candidates.Where(x => !x.Player.Retired && (x.IsAsianQuota ? asian > 2 : regular > 3) )
                .Select(x => new { Candidate = x, Total = market.GetNegotiatedTotalUsd(x, club.Negotiation) })
                .Where(x => market.CanSign(x.Candidate, club.Roster, ForeignPlayerMarket.ContractSeason(date), x.Total, out _))
                .Select(x => new { x.Candidate, x.Total, Bonus = (int)Math.Round(x.Total * .20) })
                .Where(x => CanAfford(club, ForeignPlayerMarket.UsdToEok(x.Total - x.Bonus), ForeignPlayerMarket.UsdToEok(x.Bonus), date.Year))
                .OrderByDescending(x => Fit(x.Candidate.Player, club, date.Year) - ForeignPlayerMarket.UsdToEok(x.Total) / LeagueEconomy.SalaryIndex(date.Year) * .75f).FirstOrDefault();
            if (c == null) return false;
            var p = c.Candidate.Player;
            club.CashEok -= ForeignPlayerMarket.UsdToEok(c.Bonus);
            p.SalaryEok = ForeignPlayerMarket.UsdToEok(c.Total - c.Bonus);
            p.SalaryEffectiveSeason = date.Year; p.PriorSeasonSalaryEok = 0f;
            p.ContractYears = 1; p.RenewalPendingSeason = 0; p.FAAnnualOptionEok = 0f; p.ContractDetails = null;
            p.IsForeignPlayer = true; p.IsAsianQuota = c.Candidate.IsAsianQuota; p.ForeignContractTotalUsd = c.Total;
            p.ForeignRenewals = 0; p.ForeignAsianRenewalLimitUsd = 0; p.AnnualSigningBonusEok = 0f;
            p.SalaryEffectiveSeason = ForeignPlayerMarket.ContractSeason(date);
            p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 외국인 계약";
            club.Roster.AddToFirstTeam(p); market.Remove(c.Candidate);
            Record(date, team.Id, "외국인 계약", p.Name + " · " + c.Candidate.QuotaLabel + " / 총액 $" + c.Total.ToString("N0"), p);
            return true;
        }

        private bool TrySwap(GameSession session, DateTime date)
        {
            if (!TradeMarket.IsOpen(date)) return false;
            var tradeAnalytics = new Dictionary<LeagueSeason, LeagueAnalytics>();
            var recentTradePlayers = new HashSet<PlayerData>();
            var cutoff = date.AddMonths(-3);
            foreach (var move in Moves)
                if (move.Date > cutoff && move.Kind == "구단 간 트레이드")
                { if (move.Player != null) recentTradePlayers.Add(move.Player); if (move.OtherPlayer != null) recentTradePlayers.Add(move.OtherPlayer); }
            var teams = session.League.Clubs.Skip(1).ToList();
            for (int i = 0; i < teams.Count; i++)
            for (int j = i + 1; j < teams.Count; j++)
            {
                var a = teams[(i + date.Month) % teams.Count]; var b = teams[(j + date.Month) % teams.Count];
                if (a.Rival.PriorityPosition == b.Rival.PriorityPosition) continue;
                bool Eligible(PlayerData p) => !p.Retired && !p.IsForeignPlayer && p.ContractYears > 0 &&
                    p.DraftEntrySeason <= date.Year && !recentTradePlayers.Contains(p) && p.TradeBlockedUntil <= date &&
                    (session.Injuries == null || !session.Injuries.IsUnavailable(p, date));
                var fromA = Players(a.Rival).Where(p => Eligible(p) && Role(p) == b.Rival.PriorityPosition &&
                    RoleCount(a.Rival, Role(p)) > MinRole(Role(p))).OrderBy(p => Fit(p, a.Rival, date.Year)).Take(5).ToList();
                var fromB = Players(b.Rival).Where(p => Eligible(p) && Role(p) == a.Rival.PriorityPosition &&
                    RoleCount(b.Rival, Role(p)) > MinRole(Role(p))).OrderBy(p => Fit(p, b.Rival, date.Year)).Take(5).ToList();
                foreach (var p in fromA)
                foreach (var q in fromB)
                {
                    // Both organizations must independently improve their strategic fit.
                    if (InRecovery(a.Rival, date.Year) && q.SalaryEok + q.FAAnnualOptionEok > p.SalaryEok + p.FAAnnualOptionEok + .001f ||
                        InRecovery(b.Rival, date.Year) && p.SalaryEok + p.FAAnnualOptionEok > q.SalaryEok + q.FAAnnualOptionEok + .001f) continue;
                    if (Fit(q, a.Rival, date.Year) - Fit(p, a.Rival, date.Year) < 2f || Fit(p, b.Rival, date.Year) - Fit(q, b.Rival, date.Year) < 2f) continue;
                    if (!session.Trades.TryRivalSwap(date, a.Rival, b.Rival, p, q, session.League, tradeAnalytics)) continue;
                    Record(date, a.Id, "구단 간 트레이드", a.Rival.Name + " " + p.Name + " ↔ " + b.Rival.Name + " " + q.Name, p, b.Id, q);
                    return true;
                }
            }
            return false;
        }

        // Safety net for both squads, before the next scheduled game as well as at
        // normal recruitment boundaries. No injured, suspended or unsigned player
        // is declared eligible; no scheduled result or roster maximum is bypassed.
        public void EnsureMinimumRosters(GameSession session, DateTime date)
        {
            if (date.Month >= 11) return;
            HashSet<string> reserved = null;
            foreach (var team in session.League.Clubs.Skip(1))
            {
                var club = team.Rival;
                int hitters = 0, pitchers = 0;
                foreach (var p in Players(club))
                    if (RosterManagement.AvailableForRoster(p, date, session.Injuries))
                    {
                        if (p.IsPitcher) pitchers++; else hitters++;
                    }
                // Enough for two lineups and reserve players even after a few injuries.
                const int minimumHitters = 22, minimumPitchers = 14;
                if (hitters >= minimumHitters && pitchers >= minimumPitchers) continue;
                bool added = false;
                while ((hitters < minimumHitters || pitchers < minimumPitchers) &&
                    RosterManagement.DomesticCount(club.Roster) < RosterManagement.DomesticLimit)
                {
                    bool pitcher = pitchers < minimumPitchers &&
                        (hitters >= minimumHitters || pitchers / (float)minimumPitchers <= hitters / (float)minimumHitters);
                    float salary = LeagueEconomy.MinimumDomesticSalary(date.Year);
                    string role = Roles.Where(r => (r == "SP" || r == "RP") == pitcher)
                        .OrderBy(r => AvailableDepth(session, club, r, date) / (float)MinRole(r)).First();
                    // Prefer existing low-cost independents, but leave the owner's observed
                    // candidate pool alone when emergency supply is exhausted.
                    var candidate = session.Tryouts.Candidates.Where(c => c.Player != null && c.Player.IsPitcher == pitcher &&
                        Role(c.Player) == role && !c.Player.Retired && !c.Player.IsForeignPlayer &&
                        c.Player.DraftEntrySeason <= date.Year && !MilitaryRules.IsServing(c.Player, date) &&
                        !PlayerLifeEvents.IsSuspended(c.Player, date) && c.ObservationLevel == 0 &&
                        (session.Injuries == null || !session.Injuries.IsUnavailable(c.Player, date)) &&
                        session.Tryouts.GetNegotiatedSalary(c, club.Negotiation, date.Year) <= salary * 1.15f)
                        .OrderBy(c => c.AskingSalaryEok).FirstOrDefault();
                    PlayerData p;
                    if (candidate != null && session.Tryouts.Candidates.Count > 4)
                    {
                        p = candidate.Player;
                        salary = session.Tryouts.GetNegotiatedSalary(candidate, club.Negotiation, date.Year);
                        session.Tryouts.Supply.MarkSigned(p, date); session.Tryouts.Remove(candidate);
                    }
                    else
                    {
                        reserved ??= new HashSet<string>(CareerData.KnownPlayers(session.League).Select(x => x.Name)
                            .Concat(session.FreeAgents.Candidates.Select(x => x.Player.Name))
                            .Concat(session.Career.Retirements.Select(x => x.Player.Name))
                            .Concat(session.Tryouts.Candidates.Select(x => x.Player.Name)));
                        reserved.UnionWith(session.League.Clubs.SelectMany(x => RosterManagement.Players(x.Roster)).Select(x => x.Name));
                        p = session.Tryouts.CreateEmergencyPlayer(role, team.Id, date, reserved);
                    }
                    float bonus = salary * .2f;
                    BridgeLiquidity(club, team.Id, date, Reserve * LeagueEconomy.CostIndex(date.Year) + bonus);
                    club.CashEok -= bonus;
                    p.SalaryEok = salary; p.PriorSeasonSalaryEok = 0f; p.SalaryEffectiveSeason = date.Year;
                    p.ContractYears = 1; p.RenewalPendingSeason = 0; p.FAAnnualOptionEok = 0f; p.ContractDetails = null;
                    p.AnnualSigningBonusEok = bonus; p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 긴급 선수 계약";
                    club.Roster.AddToSecondTeam(p);
                    if (pitcher) pitchers++; else hitters++;
                    added = true;
                    Record(date, team.Id, "긴급 선수 계약", p.Name + " / " + role + " / 연봉 " + salary.ToString("0.00") + "억", p);
                }
                if (added)
                {
                    club.PayrollBudgetEok = Math.Max(club.PayrollBudgetEok, Payroll(club));
                    session.RosterManagement.ReviewMedicalRoster(team, date);
                }
            }
        }

        public string Advance(GameSession session, DateTime date)
        {
            int month = date.Year * 12 + date.Month;
            if (LastActionMonth == month) return "";
            LastActionMonth = month;
            Replan(session, date);
            if (date.Month == 1)
            {
                foreach (var team in session.League.Clubs.Skip(1))
                {
                    var club = team.Rival;
                    float annualSurplus = AnnualMargin(club, team.Id, date.Year) - Payroll(club);
                    float index = LeagueEconomy.CostIndex(date.Year);
                    if (InRecovery(club, date.Year) || annualSurplus <= 12f * index) continue;
                    // Allow investments only from sustainable operating surplus, not historical
                    // accumulated cash. Reserve headroom for wage inflation and renewals.
                    float capitalLimit = Math.Min(annualSurplus * .65f, Math.Max(0f, club.CashEok - Payroll(club) * .5f - 100f * index));
                    float maintenanceLimit = annualSurplus * .20f;
                    var previous = session.Business.YearTotals(date.Year - 1, team.Id);
                    var amenity = date.Year % 3 == team.Id % 3
                        ? session.Facilities.StadiumBusiness.InvestRival(team,date,previous,capitalLimit,maintenanceLimit) : null;
                    if(amenity!=null)
                    {
                        Record(date,team.Id,"부대시설 투자",StadiumBusinessData.Definition(amenity.Kind).Name+
                            " Lv."+amenity.TargetLevel+" · "+amenity.CostEok.ToString("0.0")+"억");
                        continue;
                    }
                    var investment = session.Facilities.InvestRival(team, date, previous.Occupancy, capitalLimit, maintenanceLimit);
                    if (investment != null)
                        Record(date, team.Id, "시설 투자", session.Facilities.Definition(investment.Kind).Name +
                            (investment.FromLevel == investment.TargetLevel ? " 개보수" : " Lv." + investment.TargetLevel + " 증축") +
                            " · " + investment.CostEok.ToString("0.0") + "억");
                }
            }
            if (date.Month <= 9)
            {
                // Shared recruitment market: leave a minimum assortment available for the owner's club.
                HashSet<string> usedNames = null;
                void Restock()
                {
                    usedNames ??= new HashSet<string>(CareerData.KnownPlayers(session.League).Select(p => p.Name)
                        .Concat(session.FreeAgents.Candidates.Select(c => c.Player.Name))
                        .Concat(session.Career.Retirements.Select(r => r.Player.Name)));
                    usedNames.UnionWith(session.League.Clubs.SelectMany(x => RosterManagement.Players(x.Roster)).Select(p => p.Name));
                    session.Tryouts.Restock(usedNames, date.Year);
                }
                if (session.Tryouts.Candidates.Count < 10) Restock();
                if ((date.Month <= 3 || date.Month == 7) && session.ForeignMarket.NeedsRestock())
                    session.ForeignMarket.Restock(ForeignPlayerMarket.UnavailableNames(session));
                var teams = session.League.Clubs.Skip(1).OrderBy(t => (t.Id + month) % 9).ToList();
                foreach (var team in teams)
                {
                    var eligible = Players(team.Rival).Where(p =>
                        RosterManagement.AvailableForRoster(p, date, session.Injuries)).ToList();
                    bool shortRoster = eligible.Count(p => !p.IsPitcher) < 22 || eligible.Count(p => p.IsPitcher) < 15;
                    int signLimit = shortRoster ? 6 : 3;
                    for (int i = 0; i < signLimit; i++)
                    {
                        if (session.Tryouts.Candidates.Count < 10)
                            Restock();
                        if (!SignDomestic(session, team, date)) break;
                    }
                    if (date.Month <= 3 && team.Rival.CashEok >= 30f) SignForeign(session, team, date);
                }
            }
            EnsureMinimumRosters(session, date);
            if (date.Month <= 7 || date.Month == 11) TrySwap(session, date);
            var current = Moves.Where(m => m.Date == date).ToList();
            return current.Count == 0 ? "" : "\n\n상대 구단 운영: " + current.Count + "건 (이적시장 → 상대 구단 운영 센터)";
        }
    }
}



