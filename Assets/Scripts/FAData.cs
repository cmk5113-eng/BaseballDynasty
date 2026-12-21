using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class FAOffer
    {
        public int Years;
        public float SalaryEok;
        public float BonusEok;
        public float OptionEok;
        public float Guaranteed => Years * SalaryEok + BonusEok;
        public float Maximum => Guaranteed + Years * OptionEok;
    }

    public sealed class FACandidate
    {
        public PlayerData Player;
        public TradeClub Origin; // null = 사용자 구단
        public string Grade;
        public float PreviousSalaryEok;
        public DateTime PreviousContractEnd;
        public FAOffer Asking;
        public string Preference;
        public bool IsOwn => Origin == null;
    }

    public sealed class FABid
    {
        public TradeClub Club;
        public FAOffer Offer;
    }

    public sealed class FACompensation
    {
        public float CashEok;
        public PlayerData Player;
    }

    // Buying AI club deposits the cash-only amount until our club selects compensation.
    public sealed class PendingFACompensation
    {
        public FACandidate Entry;
        public TradeClub Buyer;
        public DateTime Date, Deadline;
        public int Season;
        public float CashOnly, PlayerCash;
        public List<PlayerData> EligiblePlayers = new();
    }

    public sealed class FARecord
    {
        public DateTime Date;
        public string Headline;
        public string Detail;
    }

    public sealed class FAMarket
    {
        private readonly RosterData _own;
        private readonly FinanceData _finance;
        private readonly TradeMarket _trade;
        private readonly Dictionary<TradeClub, int> _rivalAcquisitions = new();
        private int _ownAcquisitions;
        private int _lastSeasonClosed;
        public const string ClosedMessage = "FA 계약 기간이 아닙니다. 12월 1일~다음 해 3월 24일에만 계약할 수 있습니다.";
        public static DateTime OpeningDate(int year) => new DateTime(year, 12, 1);
        public static DateTime DeadlineDate(int year) => new DateTime(year, 3, 24);
        public static bool IsOpen(DateTime date) => date.Date >= OpeningDate(date.Year) || date.Date <= DeadlineDate(date.Year);
        public int WindowYear { get; private set; }
        public int DeclaredCount { get; private set; }
        public int ExternalLimit => DeclaredCount <= 10 ? 1 : DeclaredCount <= 20 ? 2 : DeclaredCount <= 30 ? 3 : 4;
        public int OwnAcquisitions => _ownAcquisitions;
        public readonly List<FACandidate> Candidates = new();
        public readonly List<FARecord> History = new();
        public List<PendingFACompensation> PendingCompensations = new();

        public FAMarket(RosterData own, FinanceData finance, TradeMarket trade, DateTime start, int ownerIndex = 0)
        {
            _own = own; _finance = finance; _trade = trade;
            WindowYear = start.Year;
            _lastSeasonClosed = start.Year - 1;
            var rng = new Random(20261201);
            var selected = new List<(PlayerData Player, TradeClub Club)>();
            // Initial free agents and service histories are generated in
            // permanent club order, not human-owner slot order.
            for (int original = 0; original < StartingClubCatalog.All.Count; original++)
            {
                int slot = StartingClubCatalog.SwapSlot(original, ownerIndex);
                var club = slot == 0 ? null : _trade.Clubs[slot - 1];
                var roster = Roster(club);
                foreach (var p in Players(roster))
                {
                    p.IsCollegeGraduate = p.Age >= 23 && rng.NextDouble() < 0.30;
                    int debutAge = p.IsCollegeGraduate ? 22 : 19;
                    p.ServiceSeasons = Math.Max(0, p.Age - debutAge - (roster.FirstTeam.Contains(p) ? rng.Next(0, 3) : rng.Next(3, 8)));
                    p.FARankingSalaryHistory.Add(p.SalaryEok);
                }
                // 2027년 1월 시작 시 직전 시즌 종료를 이미 마친 소수의 FA를 설정한다.
                var eligible = roster.FirstTeam.Where(p => p.ContractYears == 1 && Eligible(p))
                    .OrderByDescending(p => p.SalaryEok * (0.6 + rng.NextDouble() * 0.8)).Take(3);
                selected.AddRange(eligible.Select(p => (p, club)));
            }
            Declare(selected);
            DeclaredCount = Candidates.Count;
        }

        public static int RequiredService(PlayerData p) => p.FAContractsSigned > 0 ? 4 : p.IsCollegeGraduate ? 7 : 8;
        private static bool Eligible(PlayerData p) => !p.IsForeignPlayer && !MilitaryRules.IsServing(p) && !p.FACompensationReserved && p.ServiceSeasons >= RequiredService(p);
        private IEnumerable<TradeClub> Teams()
        {
            yield return null;
            foreach (var club in _trade.Clubs) yield return club;
        }
        private RosterData Roster(TradeClub club) => club == null ? _own : club.Roster;
        private static IEnumerable<PlayerData> Players(RosterData roster) => roster.FirstTeam.Concat(roster.SecondTeam);
        private static float Ability(PlayerData p) => p.IsPitcher
            ? (p.Stuff + p.Control + p.Velocity + p.Stamina) / 4f
            : (p.Contact + p.Power + p.Discipline + p.Athleticism) / 4f;
        private static float PaidOption(PlayerData p, int year) =>
            p.FAAnnualOptionEok > 0f && p.RegistrationSeason == year &&
            p.RegistrationDays >= RosterManagement.RegistrationDaysPerSeason && Ability(p) >= 68f ? p.FAAnnualOptionEok : 0f;
        private static float Round(float x) => (float)Math.Round(x, 1);
        private static float RankingSalary(PlayerData p) => p.FARankingSalaryHistory.Count == 0 ? p.SalaryEok : p.FARankingSalaryHistory.Average();
        private static bool IsRanked(PlayerData p) => !p.IsForeignPlayer && p.FAContractsSigned == 0;
        public string OriginName(FACandidate c, string ownName) => c.IsOwn ? ownName : c.Origin.Name;
        public static string OfferText(FAOffer offer) => offer.Years + "년 / 연봉 " + offer.SalaryEok.ToString("0.0") +
            "억 / 계약금 " + offer.BonusEok.ToString("0.0") + "억 / 연간 옵션 " + offer.OptionEok.ToString("0.0") + "억";

        public static string FirstGrade(int local, int overall)
        {
            int l = local <= 3 ? 0 : local <= 10 ? 1 : 2;
            int o = overall <= 0 ? 2 : overall <= 30 ? 0 : overall <= 60 ? 1 : 2;
            if (Math.Abs(l - o) == 2) return "B";
            int result = Math.Max(l, o);
            return result == 0 ? "A" : result == 1 ? "B" : "C";
        }

        private void Declare(List<(PlayerData Player, TradeClub Club)> selected, DateTime? expiration = null)
        {
            var leagueRanks = Teams().SelectMany(c => Players(Roster(c))).Where(IsRanked)
                .OrderByDescending(RankingSalary).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
            var localRanks = new Dictionary<PlayerData, int>();
            foreach (var club in Teams())
            {
                var ranked = Players(Roster(club)).Where(IsRanked).OrderByDescending(RankingSalary)
                    .ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
                for (int i = 0; i < ranked.Count; i++) localRanks[ranked[i]] = i + 1;
            }
            foreach (var item in selected)
            {
                var p = item.Player;
                string grade;
                if (p.FAContractsSigned >= 2 || p.FirstFAGrade == "C" || (p.FAContractsSigned == 0 && p.Age >= 35)) grade = "C";
                else if (p.FAContractsSigned == 1) grade = "B";
                else
                {
                    int overall = leagueRanks.IndexOf(p) + 1;
                    int local = localRanks.TryGetValue(p, out int rank) ? rank : int.MaxValue;
                    grade = FirstGrade(local, overall);
                }
                float wageIndex = LeagueEconomy.SalaryIndex(WindowYear);
                float annual = Round(Math.Max(0.8f * wageIndex, p.SalaryEok * 0.8f + Math.Max(0f, Ability(p) - 55f) * 0.20f * wageIndex));
                int years = p.Age >= 35 ? 2 : p.Age >= 32 ? 3 : 4;
                var offer = new FAOffer { Years = years, SalaryEok = annual, BonusEok = Round(annual * years * 0.32f), OptionEok = Round(annual * 0.15f) };
                var preferences = new[] { "보장액 우선", "장기 계약", "원소속 선호", "즉시전력 대우" };
                int style = (p.Teamwork + p.Age + p.Professionalism) % preferences.Length;
                Candidates.Add(new FACandidate { Player = p, Origin = item.Club, Grade = grade, PreviousSalaryEok = p.SalaryEok,
                    Asking = offer, Preference = preferences[style], PreviousContractEnd = expiration ?? new DateTime(WindowYear - 1, 12, 1) });
                // 승인 FA는 계약 대기 상태로 분리하여 이중 소속과 미계약 연봉 지출을 막는다.
                var roster = Roster(item.Club);
                roster.FirstTeam.Remove(p);
                roster.SecondTeam.Remove(p);
                p.ContractYears = 0;
                p.RenewalPendingSeason = 0;
            }
        }

        public static int ProtectionLimit(FACandidate c) => c.Grade == "A" ? 20 : c.Grade == "B" ? 25 : 0;
        public List<PlayerData> ProtectionPool(TradeClub club = null)
            => Players(Roster(club)).Where(p => !p.IsForeignPlayer && !p.Retired && (p.ContractYears > 0 || p.RenewalPendingSeason > 0) && !MilitaryRules.IsServing(p) && !p.FACompensationReserved && p.DraftEntrySeason <= WindowYear && p.FAProtectionExemptSeason != WindowYear)
                .OrderByDescending(ProtectionValue).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();

        private static float ProtectionValue(PlayerData p)
            => Ability(p) + Math.Max(0, 30 - p.Age) * Math.Max(0, p.Growth - 50) / 35f - p.SalaryEok * 0.7f;
        public List<PlayerData> RecommendedProtection(FACandidate entry, TradeClub club = null)
            => ProtectionPool(club).Take(ProtectionLimit(entry)).ToList();

        private float CompensationValue(PlayerData p, TradeClub origin)
        {
            int depth = Players(Roster(origin)).Count(x => !x.Retired && !MilitaryRules.IsServing(x) && x.PrimaryPosition == p.PrimaryPosition);
            float need = depth <= 1 ? 8f : depth == 2 ? 4f : 0f;
            return Math.Max(0f, ProtectionValue(p) - 48f + need) * .22f;
        }
        private bool PlayerChoicePending(FACandidate c, TradeClub buyer) => c.IsOwn && buyer != null && ProtectionLimit(c) > 0;
        private static float CashOnly(FACandidate c) => Round(c.PreviousSalaryEok * (c.Grade == "A" ? 3f : c.Grade == "B" ? 2f : 1.5f));
        private static float PlayerCash(FACandidate c) => Round(c.PreviousSalaryEok * (c.Grade == "A" ? 2f : 1f));
        public bool CanSelectCompensation(PendingFACompensation pending, PlayerData p)
            => PendingCompensations.Contains(pending) && p != null && pending.EligiblePlayers.Contains(p) &&
                p.FACompensationReserved && !p.Retired && !MilitaryRules.IsServing(p) && (p.ContractYears > 0 || p.RenewalPendingSeason > 0) &&
                Players(pending.Buyer.Roster).Contains(p) && RosterManagement.DomesticCount(_own) < RosterManagement.DomesticLimit;
        private void MoveCompensationPlayer(PlayerData player, TradeClub buyer, TradeClub origin, int season)
        {
            var from = Roster(buyer);
            bool wasFirst = from.FirstTeam.Remove(player);
            from.SecondTeam.Remove(player);
            player.FAProtectionExemptSeason = season;
            player.FACompensationReserved = false;
            if (wasFirst) Roster(origin).AddToFirstTeam(player);
            else Roster(origin).AddToSecondTeam(player);
        }
        public string ResolveCompensation(PendingFACompensation pending, PlayerData selected, DateTime date)
        {
            if (!PendingCompensations.Contains(pending)) return "이미 처리한 보상입니다.";
            if (selected != null && !CanSelectCompensation(pending, selected)) return "선택할 수 없는 선수이거나 국내 선수 정원이 부족합니다.";
            float cash = selected == null ? pending.CashOnly : pending.PlayerCash;
            ChangeCash(null, cash);
            ChangeCash(pending.Buyer, pending.CashOnly - cash);
            if (selected != null) MoveCompensationPlayer(selected, pending.Buyer, null, pending.Season);
            foreach (var p in pending.EligiblePlayers) p.FACompensationReserved = false;
            PendingCompensations.Remove(pending);
            History.Add(new FARecord { Date = date, Headline = pending.Entry.Player.Name + " FA 보상 확정",
                Detail = pending.Buyer.Name + " → 우리 구단 · " + cash.ToString("0.0") + "억" + (selected == null ? " (현금)" : " + " + selected.Name) });
            return null;
        }
        public string ResolveDue(DateTime date)
        {
            int count = 0;
            foreach (var pending in PendingCompensations.Where(x => x.Deadline <= date).ToList())
            {
                var best = pending.EligiblePlayers.Where(p => CanSelectCompensation(pending,p)).OrderByDescending(p => CompensationValue(p,null)).FirstOrDefault();
                if (best != null && CompensationValue(best,null) <= pending.CashOnly - pending.PlayerCash) best = null;
                ResolveCompensation(pending, best, pending.Deadline); count++;
            }
            return count == 0 ? "" : "\n\nFA 보상 기한 만료 · 단장 자동 선택 " + count + "건";
        }

        public FACompensation Compensation(FACandidate c, TradeClub buyer, IReadOnlyCollection<PlayerData> protectedPlayers)
        {
            if (c.Origin == buyer) return new FACompensation();
            if (c.Grade == "C") return new FACompensation { CashEok = Round(c.PreviousSalaryEok * 1.5f) };
            var best = ProtectionPool(buyer).Where(p => !protectedPlayers.Contains(p)).OrderByDescending(p => CompensationValue(p, c.Origin)).FirstOrDefault();
            float cashOnly = CashOnly(c);
            float playerCash = PlayerCash(c);
            // 원소속 단장이 보상선수의 가치와 추가 현금의 가치를 비교해 선택한다.
            float playerValue = best == null ? 0f : CompensationValue(best, c.Origin);
            if (best != null && RosterManagement.DomesticCount(Roster(c.Origin)) < RosterManagement.DomesticLimit && playerValue > cashOnly - playerCash)
                return new FACompensation { CashEok = playerCash, Player = best };
            return new FACompensation { CashEok = cashOnly };
        }

        private int Acquisitions(TradeClub club) => club == null ? _ownAcquisitions :
            (_rivalAcquisitions.TryGetValue(club, out int n) ? n : 0);
        private float Cash(TradeClub club) => club == null ? _finance.CashEok : club.CashEok;
        private void ChangeCash(TradeClub club, float amount)
        {
            if (club == null) _finance.CashEok += amount;
            else club.CashEok += amount;
        }
        private float Payroll(TradeClub club) => Players(Roster(club)).Sum(p => p.SalaryEok + p.FAAnnualOptionEok);

        private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        private string Validate(FACandidate c, TradeClub buyer, FAOffer offer, IReadOnlyCollection<PlayerData> protection)
        {
            if (!Candidates.Contains(c)) return "이미 계약을 체결했거나 시장에 없는 선수입니다.";
            if (offer == null || offer.Years < 1 || offer.Years > 6 || !Finite(offer.SalaryEok) || !Finite(offer.BonusEok) ||
                !Finite(offer.OptionEok) || offer.SalaryEok < RosterManagement.MinimumSalaryEok || offer.SalaryEok > 1000f || offer.BonusEok < 0f || offer.BonusEok > 5000f ||
                offer.OptionEok < 0f || offer.OptionEok > offer.SalaryEok)
                return "계약은 1~6년, 연봉 0.33억 이상, 계약금 0 이상, 연간 옵션은 연봉 이하여야 합니다.";
            if (buyer != null && PendingCompensations.Any(p => p.Buyer == buyer)) return "기존 FA 보상 확정 후 다음 FA를 영입할 수 있습니다.";
            if (buyer != c.Origin)
            {
                if (Acquisitions(buyer) >= ExternalLimit) return "이번 FA 시장의 외부 영입 한도를 모두 사용했습니다.";
                var pool = ProtectionPool(buyer);
                int limit = Math.Min(pool.Count, ProtectionLimit(c));
                if (limit > 0 && (protection == null || protection.Count != limit ||
                    protection.Distinct().Count() != limit || protection.Any(p => !pool.Contains(p))))
                    return "보호선수 명단을 다시 확인하세요.";
            }
            var compensation = PlayerChoicePending(c, buyer) ? new FACompensation { CashEok = CashOnly(c) } : Compensation(c, buyer, protection ?? Array.Empty<PlayerData>());
            if (RosterManagement.DomesticCount(Roster(buyer)) + 1 - (compensation.Player == null ? 0 : 1) > RosterManagement.DomesticLimit)
                return "계약 후 영입 구단의 국내 선수 정원 68명을 초과합니다.";
            if (buyer != c.Origin && compensation.Player != null && RosterManagement.DomesticCount(Roster(c.Origin)) + 1 > RosterManagement.DomesticLimit)
                return "보상선수 이동 후 원소속 구단의 국내 선수 정원을 초과합니다.";
            if (Cash(buyer) + 0.0001f < offer.BonusEok + compensation.CashEok + (buyer == null ? 0f : 10f)) return "계약금과 FA 보상금을 지불할 현금이 부족합니다.";
            if (buyer != null && Payroll(buyer) + offer.SalaryEok + offer.OptionEok - (compensation.Player?.SalaryEok ?? 0f)
                > buyer.PayrollBudgetEok + 0.001f) return "상대 구단의 선수단 예산을 초과합니다.";
            return null;
        }

        private float Score(FACandidate c, TradeClub buyer, FAOffer offer)
        {
            float score = offer.Guaranteed + offer.Years * offer.OptionEok * PlayerAgent.OptionWeight(c.Player);
            if (c.Preference == "장기 계약") score *= 1f + 0.035f * (offer.Years - 1);
            if (c.Preference == "보장액 우선") score += offer.BonusEok * 0.12f;
            if (c.Preference == "원소속 선호" && buyer == c.Origin) score *= 1.12f;
            if (c.Preference == "즉시전력 대우" && buyer != null && buyer.PriorityPosition == c.Player.PrimaryPosition) score *= 1.10f;
            return score;
        }

        public FABid BestRivalBid(DateTime date, FACandidate c)
        {
            if (!IsOpen(date)) return null;
            FABid best = null;
            float bestScore = -1f;
            foreach (var club in _trade.Clubs)
            {
                float interest = RivalOperations.FAInterest(club, c);
                interest += (club.Negotiation - 70) * 0.002f;
                var offer = new FAOffer
                {
                    Years = c.Asking.Years,
                    SalaryEok = Round(c.Asking.SalaryEok * interest),
                    BonusEok = Round(c.Asking.BonusEok * interest),
                    OptionEok = c.Asking.OptionEok
                };
                if (Validate(c, club, offer, RecommendedProtection(c, club)) != null) continue;
                float score = Score(c, club, offer);
                if (score > bestScore) { bestScore = score; best = new FABid { Club = club, Offer = offer }; }
            }
            return best;
        }

        public string Review(DateTime date, FACandidate c, FAOffer offer, IReadOnlyCollection<PlayerData> protection, int negotiation, string difficulty)
        {
            if (!IsOpen(date)) return ClosedMessage;
            string problem = Validate(c, null, offer, protection);
            if (problem != null) return problem;
            var best = BestRivalBid(date, c);
            float score = Score(c, null, offer);
            float premium = DifficultyRules.FAPremium(difficulty);
            float floor = Score(c, c.Origin, c.Asking) * (0.93f + premium + PlayerAgent.FAThresholdAdjustment(c.Player) - Math.Max(0, negotiation - 50) * 0.0015f);
            if (score < floor) return PlayerAgent.Label(c.Player) + ": 제안을 거절했습니다. 희망 계약 조건을 고려해 조정해 보세요.";
            if (best != null && score < Score(c, best.Club, best.Offer) * (1f + premium * 0.5f - Math.Max(0, negotiation - 50) * 0.0007f))
                return best.Club.Name + "의 경쟁 제안이 더 매력적입니다. 계약 조건을 개선해야 합니다.";
            return null;
        }

        public string Sign(DateTime date, string ownName, FACandidate c, FAOffer offer,
            IReadOnlyCollection<PlayerData> protection, int negotiation, string difficulty)
        {
            string problem = Review(date, c, offer, protection, negotiation, difficulty);
            if (problem != null) return problem;
            Complete(date, ownName, c, null, offer, protection);
            return null;
        }

        private void Complete(DateTime date, string ownName, FACandidate c, TradeClub buyer, FAOffer offer,
            IReadOnlyCollection<PlayerData> protection)
        {
            if (!IsOpen(date)) throw new InvalidOperationException(ClosedMessage);
            bool manual = PlayerChoicePending(c, buyer);
            var eligible = manual ? ProtectionPool(buyer).Where(candidatePlayer => !(protection ?? Array.Empty<PlayerData>()).Contains(candidatePlayer)).ToList() : null;
            // If no player can be offered, cash-only can be settled immediately.
            manual = manual && eligible.Count > 0;
            var comp = manual ? new FACompensation { CashEok = CashOnly(c) } : Compensation(c, buyer, protection ?? Array.Empty<PlayerData>());
            ChangeCash(buyer, -offer.BonusEok - comp.CashEok);
            if (buyer == null) _finance.Budget.Record(date, BudgetCategory.Recruitment, offer.BonusEok + comp.CashEok, "FA 계약금·보상금 · " + c.Player.Name);
            if (manual)
            {
                foreach (var reservedPlayer in eligible) reservedPlayer.FACompensationReserved = true;
                PendingCompensations.Add(new PendingFACompensation
                {
                    Entry = c, Buyer = buyer, Date = date, Deadline = date.AddDays(3), Season = WindowYear,
                    CashOnly = comp.CashEok, PlayerCash = PlayerCash(c), EligiblePlayers = eligible
                });
            }
            else
            {
                ChangeCash(c.Origin, comp.CashEok);
                if (comp.Player != null) MoveCompensationPlayer(comp.Player, buyer, c.Origin, WindowYear);
            }
            bool external = buyer != c.Origin;
            if (external)
            {
                if (buyer == null) _ownAcquisitions++;
                else _rivalAcquisitions[buyer] = Acquisitions(buyer) + 1;
                c.Player.TradeBlockedUntil = date.AddYears(1);
            }
            var p = c.Player;
            if (p.FAContractsSigned == 0) p.FirstFAGrade = c.Grade;
            p.FAContractsSigned++;
            p.ServiceSeasons = 0;
            p.ServiceCarryDays = 0;
            p.RegistrationDays = 0;
            p.RenewalPendingSeason = 0;
            p.ContractYears = offer.Years;
            p.SalaryEffectiveSeason = WindowYear;
            p.PriorSeasonSalaryEok = 0f;
            p.AnnualSigningBonusEok = offer.BonusEok / offer.Years;
            p.SalaryEok = offer.SalaryEok;
            p.FAAnnualOptionEok = offer.OptionEok;
            p.FAProtectionExemptSeason = WindowYear;
            Roster(buyer).AddToFirstTeam(p);
            Candidates.Remove(c);
            string fromName = OriginName(c, ownName);
            string buyerName = buyer == null ? ownName : buyer.Name;
            History.Add(new FARecord { Date = date, Headline = p.Name + " / " + buyerName + (external ? " 이적" : " 재계약"),
                Detail = fromName + " → " + buyerName + " · " + OfferText(offer) +
                    (manual ? " · 보상 선택 대기 (FA 시장에서 3일 이내 선택)" : external ? " · 보상금 " + comp.CashEok.ToString("0.0") + "억" +
                    (comp.Player == null ? "" : " + " + comp.Player.Name) : " · 원소속 재계약") });
        }

        public string Advance(DateTime date, string ownName, CareerData career = null, LeagueSimulation league = null, RivalOperations operations = null, TryoutMarket tryouts = null)
        {
            int before = History.Count;
            string close = "";
            if (date.Month == 12 && date.Year > _lastSeasonClosed)
            {
                _lastSeasonClosed = date.Year;
                WindowYear = date.Year + 1;
                _ownAcquisitions = 0; _rivalAcquisitions.Clear();
                var newlyEligible = new List<(PlayerData Player, TradeClub Club)>();
                float ownOptions = 0f;
                foreach (var club in Teams())
                {
                    var roster = Roster(club);
                    // Freeze the actual year-end top-40 including only paid performance options, before expired players leave.
                    roster.DomesticCapSettledSeason = date.Year;
                    roster.DomesticCapSettledEok = Players(roster).Where(p => FinanceData.DomesticCapEligible(p, date.Year))
                        .Select(p => FinanceData.DomesticCapAmount(p, date.Year) + PaidOption(p, date.Year))
                        .OrderByDescending(amount => amount).Take(40).Sum();
                    // First, second and subsequent consecutive foreign soft-cap violations.
                    int excess = Math.Max(0, ForeignPlayerMarket.UsedUsd(roster, date.Year, false) -
                        ForeignPlayerMarket.LimitUsd(roster, date.Year, false));
                    roster.ForeignCapViolationStreak = excess > 0 ? roster.ForeignCapViolationStreak + 1 : 0;
                    if (excess > 0)
                    {
                        float fine = ForeignPlayerMarket.UsdToEok(excess) * Math.Min(3, roster.ForeignCapViolationStreak) * .5f;
                        ChangeCash(club, -fine);
                        if (club == null) _finance.Budget.Record(date, BudgetCategory.PlayerPayroll, fine, "외국인 샐러리캡 초과 제재금");
                    }
                    int clubId = club == null ? 0 : (league?.Clubs.FirstOrDefault(c => c.Rival == club)?.Id ?? -1);
                    foreach (var p in Players(roster).ToList())
                    {
                        if (p.DraftEntrySeason > date.Year) continue;
                        if (p.IsForeignPlayer)
                        {
                            // Every foreign (including Asian-quota) contract is for one season.
                            // A contract already signed for the upcoming year must not expire twice.
                            if (p.SalaryEffectiveSeason > date.Year) continue;
                            p.Age++;
                            p.ContractYears = 0;
                            if (career != null && league != null && career.TryRetireFromRoster(p, roster, clubId, league, date)) continue;
                            if (operations != null && league != null && operations.TryNonRenewal(p, club, clubId, league, date, tryouts)) continue;
                            RosterManagement.CloseExpiredContract(p, true, WindowYear);
                            if (club == null)
                            {
                                if (roster.FirstTeam.Remove(p) && !roster.SecondTeam.Contains(p)) roster.SecondTeam.Add(p);
                            }
                            else if (RosterManagement.TryRenewRivalForeign(club, p, league, date)) operations?.RecordRenewal(date, clubId, p);
                            else operations?.RecordRenewalDeclined(date, clubId, p);
                            continue;
                        }
                        if (MilitaryRules.IsServing(p, date))
                        {
                            p.Age++;
                            RosterManagement.CreditRegistrationSeason(p, date.Year);
                            continue; // preserve the remaining contract and registration record during service
                        }
                        float paid = PaidOption(p, date.Year);
                        ChangeCash(club, -paid);
                        if (club == null)
                        {
                            ownOptions += paid;
                            _finance.Budget.Record(date, BudgetCategory.PlayerPayroll, paid, "FA 성과급 · " + p.Name);
                        }
                        p.FARankingSalaryHistory.Add(p.SalaryEok + paid);
                        if (p.FARankingSalaryHistory.Count > 3) p.FARankingSalaryHistory.RemoveAt(0);
                        p.Age++;
                        RosterManagement.CreditRegistrationSeason(p, date.Year);
                        p.ContractYears = Math.Max(0, p.ContractYears - 1);
                        if (p.ContractYears > 0) continue;
                        p.FAAnnualOptionEok = 0f;
                        p.AnnualSigningBonusEok = 0f;
                        if (career != null && league != null && career.TryRetireFromRoster(p, roster, clubId, league, date)) continue;
                        if (Eligible(p)) newlyEligible.Add((p, club));
                        else if (operations == null || league == null || !operations.TryNonRenewal(p, club, clubId, league, date, tryouts))
                        {
                            RosterManagement.CloseExpiredContract(p, club == null, WindowYear);
                            if (club == null && roster.FirstTeam.Remove(p) && !roster.SecondTeam.Contains(p))
                                roster.SecondTeam.Add(p);
                        }
                    }
                }
                foreach (var c in Candidates.ToList())
                {
                    c.Player.Age++;
                    int originId = c.Origin == null ? 0 : (league?.Clubs.FirstOrDefault(team => team.Rival == c.Origin)?.Id ?? -1);
                    if (career != null && league != null && career.TryRetireUnattached(c.Player, originId, c.Player.JerseyNumber, league, date)) Candidates.Remove(c);
                }
                Declare(newlyEligible, date);
                DeclaredCount = Candidates.Count;
                close = "\n\nFA 공시 " + newlyEligible.Count + "명 / 시장 미계약 " + Candidates.Count +
                    "명\n시즌 성과 옵션 지급 " + ownOptions.ToString("0.0") + "억" +
                    "\n외국인 재계약 대기 " + Players(_own).Count(p => p.IsForeignPlayer && p.RenewalPendingSeason == WindowYear) +
                    "명 · 3월 24일까지 계약 또는 포기 (외국인 시장)";
            }
            else if (IsOpen(date) && (date.Date == new DateTime(date.Year, 2, 1) || date.Date == DeadlineDate(date.Year)))
            {
                // 진행할 때 상대 구단들이 실제 계약한다. 원소속 FA도 경쟁 대상이다.
                int limit = date.Month == 2 ? Math.Max(1, Candidates.Count / 3) : Candidates.Count;
                foreach (var c in Candidates.OrderByDescending(p => p.Asking.Guaranteed).ToList())
                {
                    if (limit <= 0) break;
                    var bid = BestRivalBid(date, c);
                    if (bid == null) continue;
                    if (date.Month == 2 && Score(c, bid.Club, bid.Offer) < Score(c, c.Origin, c.Asking) * 0.90f) continue;
                    Complete(date, ownName, c, bid.Club, bid.Offer, RecommendedProtection(c, bid.Club));
                    if (operations != null && league != null)
                        operations.RecordFA(date, league.Clubs.FirstOrDefault(team => team.Rival == bid.Club)?.Id ?? -1, c, bid.Offer);
                    limit--;
                }
            }
            int signed = History.Count - before;
            return close + (signed > 0 ? "\n\nAI 구단 FA 계약 " + signed + "건 체결 (FA 거래 내역에서 확인)" : "") +
                (PendingCompensations.Count > 0 ? "\nFA 보상 직접 선택 대기 " + PendingCompensations.Count + "건 (선수수급 → FA 시장)" : "");
        }
    }
}
