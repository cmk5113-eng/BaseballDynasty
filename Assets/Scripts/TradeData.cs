using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class TradeClub
    {
        public string Name;
        public string Strategy;
        public string PriorityPosition;
        public int Negotiation;
        public float PayrollBudgetEok;
        public float CashEok = 320f;
        // Recoverable emergency capital, not operating income.
        public float RecoveryDebtEok;
        public RosterData Roster;
    }

    public sealed class TradeRecord
    {
        public DateTime Date;
        public string ClubName;
        public string Sent;
        public string Received;
        public float PayrollChangeEok;
    }

    public sealed class TradeDecision
    {
        public bool Accepted;
        public string Message;
    }

    public sealed class TradeMarket
    {
        public InjuryData Injuries { get; set; }
        public const int MaxPlayersPerSide = 3;
        public readonly List<TradeClub> Clubs = new();
        public readonly List<TradeRecord> History = new();

        public TradeMarket() : this(0) { }

        public TradeMarket(int ownerIndex)
        {
            StartingClubCatalog.Get(ownerIndex);
            string[] priorities = { "SP", "SS", "RP", "CF", "C", "1B", "SP", "3B", "RF" };
            for (int slot = 1; slot < StartingClubCatalog.All.Count; slot++)
            {
                int original = StartingClubCatalog.SwapSlot(slot, ownerIndex);
                var identity = StartingClubCatalog.Get(original);
                var roster = identity.GenerateRoster();
                int i = original - 1;
                Clubs.Add(new TradeClub
                {
                    Name = identity.Name, Roster = roster, PriorityPosition = original == 0 ? "SP" : priorities[i],
                    Strategy = original == 0 ? "균형 운영" : i % 3 == 0 ? "우승 도전" : i % 3 == 1 ? "리빌딩" : "균형 운영",
                    Negotiation = original == 0 ? 65 : 58 + (i * 11) % 30,
                    PayrollBudgetEok = Payroll(roster) + 10f + (original == 0 ? 0 : (i % 3) * 5f)
                });
            }
        }

        // 실제 포스트시즌 종료일이 생기면 11월 1일 대신 해당 일정을 사용한다.
        public static bool IsOpen(DateTime date) => date.Month <= 7 || date.Month >= 11;

        public static float PayrollDelta(IReadOnlyList<PlayerData> sent, IReadOnlyList<PlayerData> received)
            => received.Sum(p => p.SalaryEok) - sent.Sum(p => p.SalaryEok);

        public static string PlayerNames(IEnumerable<PlayerData> players)
            => string.Join(", ", players.Select(p => p.Name + "(" + p.PrimaryPosition + ")"));

        public static string ScoutSummary(PlayerData player, int scoutEvaluation)
        {
            // 같은 선수의 반복 조회로 평가 수치가 바뀌지 않도록 안정적인 오차를 적용한다.
            int error = Math.Max(2, Math.Min(14, 15 - (scoutEvaluation - 40) / 5));
            int seed = 17;
            unchecked
            {
                foreach (char c in player.Name) seed = seed * 31 + c;
                seed = seed * 31 + player.Age;
            }
            var random = new Random(seed);
            int[] stats = player.IsPitcher
                ? new[] { player.Stuff, player.Control, player.Velocity, player.Stamina }
                : new[] { player.Contact, player.Power, player.Discipline, player.Athleticism };
            string[] labels = player.IsPitcher
                ? new[] { "구위", "제구", "구속", "체력" }
                : new[] { "컨택", "파워", "선구", "운동" };
            for (int i = 0; i < stats.Length; i++)
                labels[i] += " " + player.GetGrade(stats[i] + random.Next(-error, error + 1));
            return string.Join("  ", labels);
        }

        public TradeDecision Evaluate(DateTime date, TradeClub club, RosterData own,
            IReadOnlyList<PlayerData> sent, IReadOnlyList<PlayerData> received, int negotiation, string difficulty, LeagueSimulation league = null)
        {
            if (!IsOpen(date)) return Reject("트레이드 기간이 아닙니다. 11월에 시장이 다시 열립니다.");
            if (club == null || !Clubs.Contains(club)) return Reject("상대 구단을 선택하세요.");
            if (sent == null || received == null || sent.Count == 0 || received.Count == 0)
                return Reject("양쪽에서 최소 한 명씩 선택하세요.");
            if (sent.Count > MaxPlayersPerSide || received.Count > MaxPlayersPerSide)
                return Reject("한 구단당 최대 3명까지 제안할 수 있습니다.");
            if (!ValidSelection(own, sent, date) || !ValidSelection(club.Roster, received, date))
                return Reject("선수 소속이 변경되었거나 교환 대상이 아닙니다.");
            if (Injuries != null && sent.Concat(received).Any(p => Injuries.Active(p, date) != null || Injuries.IsUnavailable(p, date)))
                return Reject("부상·재활 중인 선수는 현재 트레이드할 수 없습니다.");
            if (RosterManagement.DomesticCount(own) - sent.Count + received.Count > RosterManagement.DomesticLimit ||
                RosterManagement.DomesticCount(club.Roster) - received.Count + sent.Count > RosterManagement.DomesticLimit)
                return Reject("교환 후 국내 선수 정원 68명을 초과합니다.");
            if (!HasDepthAfter(own, sent, received) || !HasDepthAfter(club.Roster, received, sent))
                return Reject("교환 후 한 구단의 투수 또는 야수 인원이 지나치게 부족합니다.");
            float beforePayroll = RivalOperations.Payroll(club);
            float projected = beforePayroll + ContractCost(sent) - ContractCost(received);
            if (projected > Math.Max(club.PayrollBudgetEok, beforePayroll) + .001f)
                return Reject("상대 구단의 선수단 예산을 초과합니다. 연봉과 연간 최대 성과급을 포함한 부담을 줄여야 합니다.");

            var batch = new Dictionary<LeagueSeason, LeagueAnalytics>();
            float incoming = PackageValue(sent, club, received, date, league, batch, false);
            float outgoing = PackageValue(received, club, sent, date, league, batch, true);
            float difficultyPremium = DifficultyRules.TradePremium(difficulty);
            float requiredRatio = Math.Max(1f, Math.Min(1.30f,
                1.06f + difficultyPremium + (club.Negotiation - negotiation) * .002f));
            if (incoming >= outgoing * requiredRatio)
                return new TradeDecision { Accepted = true, Message = "상대 단장이 전력·계약 가치와 교환 후 전력 구성을 검토해 제안을 수락했습니다." };

            bool franchise = received.Any(p => RetentionPremium(p, club, date, league) >= 1.22f);
            bool core = received.Any(p => ReplacementPremium(p, club.Roster, received) >= 1.20f);
            string reason = franchise ? "구단 간판 선수는 성적 이상의 프랜차이즈 가치가 있습니다." :
                core ? "받으려는 선수의 보직을 대체할 자원이 부족합니다." :
                club.Strategy == "리빌딩" ? "상대는 저연봉·장기 보유 가능한 유망주를 선호합니다." :
                club.Strategy == "우승 도전" ? "상대는 최근 1군 성적과 즉시전력을 중시합니다." :
                "상대는 계약 대비 전력과 선수단 균형을 중시합니다.";
            string need = " 보강 희망: " + club.PriorityPosition + ".";
            if (incoming >= outgoing * requiredRatio * .88f)
                return Reject("합의에 근접했습니다. " + reason + need + " 소폭 개선된 제안을 원합니다.");
            if (incoming >= outgoing * requiredRatio * .65f)
                return Reject("조건 차이가 큽니다. " + reason + need + " 추가 전력 또는 더 좋은 핵심 선수를 요구합니다.");
            return Reject("교환 가치 차이가 매우 큽니다. " + reason + need + " 주축 선수를 중심으로 제안을 다시 구성하세요.");
        }

        public TradeDecision Execute(DateTime date, TradeClub club, RosterData own,
            IReadOnlyList<PlayerData> sent, IReadOnlyList<PlayerData> received, int negotiation, string difficulty, GameSession session = null)
        {
            var decision = Evaluate(date, club, own, sent, received, negotiation, difficulty, session?.League);
            if (!decision.Accepted) return decision;

            var record = new TradeRecord
            {
                Date = date, ClubName = club.Name, Sent = PlayerNames(sent), Received = PlayerNames(received),
                PayrollChangeEok = PayrollDelta(sent, received)
            };
            // 검증 완료 후 양쪽 선수를 먼저 제거한다. 계약은 유지하고 등번호만 새로 배정한다.
            var sentFirst = sent.Select(p => own.FirstTeam.Contains(p)).ToArray();
            var receivedFirst = received.Select(p => club.Roster.FirstTeam.Contains(p)).ToArray();
            foreach (var p in sent) { own.FirstTeam.Remove(p); own.SecondTeam.Remove(p); }
            foreach (var p in received) { club.Roster.FirstTeam.Remove(p); club.Roster.SecondTeam.Remove(p); }
            for (int i = 0; i < sent.Count; i++) AddPlayer(club.Roster, sent[i], sentFirst[i]);
            for (int i = 0; i < received.Count; i++) AddPlayer(own, received[i], receivedFirst[i]);
            string ownName = session?.ClubName ?? "사용자 구단";
            foreach (var p in sent) p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 트레이드 → " + club.Name;
            foreach (var p in received) p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 트레이드 → " + ownName;
            History.Add(record);
            if (session != null && ReferenceEquals(session.Roster, own))
                foreach (var player in received)
                    JoiningCeremony.Record(session, player, date, "트레이드 · " + club.Name,
                        JoiningCeremony.InheritedContract(player), "새 유니폼을 입고 동료들과 함께 최선을 다하겠습니다.");
            return decision;
        }

        // AI-to-AI trades share the normal roster, injury and budget rules, without touching the owner's trade history.
        public bool TryRivalSwap(DateTime date, TradeClub left, TradeClub right, PlayerData outgoing, PlayerData incoming, LeagueSimulation league = null, Dictionary<LeagueSeason, LeagueAnalytics> batch = null)
        {
            if (!IsOpen(date) || left == null || right == null || left == right || !Clubs.Contains(left) || !Clubs.Contains(right) ||
                outgoing == null || incoming == null || outgoing.Retired || incoming.Retired || outgoing.ContractYears <= 0 || incoming.ContractYears <= 0 ||
                outgoing.DraftEntrySeason > date.Year || incoming.DraftEntrySeason > date.Year) return false;
            var sent = new[] { outgoing }; var received = new[] { incoming };
            if (!ValidSelection(left.Roster, sent, date) || !ValidSelection(right.Roster, received, date)) return false;
            if (Injuries != null && (Injuries.Active(outgoing, date) != null || Injuries.Active(incoming, date) != null || Injuries.IsUnavailable(outgoing, date) || Injuries.IsUnavailable(incoming, date))) return false;
            if (!HasDepthAfter(left.Roster, sent, received) || !HasDepthAfter(right.Roster, received, sent)) return false;
            float delta = incoming.SalaryEok + incoming.FAAnnualOptionEok - outgoing.SalaryEok - outgoing.FAAnnualOptionEok;
            float leftCost = RivalOperations.Payroll(left), rightCost = RivalOperations.Payroll(right);
            if (leftCost + delta > Math.Max(left.PayrollBudgetEok, leftCost) + .001f ||
                rightCost - delta > Math.Max(right.PayrollBudgetEok, rightCost) + .001f) return false;
            // Position/age fit can justify a modest value difference but never a one-sided giveaway.
            batch ??= new Dictionary<LeagueSeason, LeagueAnalytics>();
            if (PackageValue(received, left, sent, date, league, batch, false) < PackageValue(sent, left, received, date, league, batch, true) * .92f ||
                PackageValue(sent, right, received, date, league, batch, false) < PackageValue(received, right, sent, date, league, batch, true) * .92f) return false;
            bool leftFirst = left.Roster.FirstTeam.Remove(outgoing); left.Roster.SecondTeam.Remove(outgoing);
            bool rightFirst = right.Roster.FirstTeam.Remove(incoming); right.Roster.SecondTeam.Remove(incoming);
            AddPlayer(left.Roster, incoming, rightFirst); AddPlayer(right.Roster, outgoing, leftFirst);
            outgoing.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 트레이드 → " + right.Name;
            incoming.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 트레이드 → " + left.Name;
            return true;
        }

        private static bool ValidSelection(RosterData roster, IReadOnlyList<PlayerData> players, DateTime date)
        {
            var distinct = new HashSet<PlayerData>();
            foreach (var p in players)
                if (p == null || p.Retired || p.DraftEntrySeason > date.Year || p.ContractYears <= 0 || p.IsForeignPlayer || MilitaryRules.IsServing(p, date) || p.FACompensationReserved || p.PostingNegotiation || date < p.TradeBlockedUntil || !distinct.Add(p) ||
                    (!roster.FirstTeam.Contains(p) && !roster.SecondTeam.Contains(p))) return false;
            return true;
        }

        private static IEnumerable<PlayerData> AllPlayers(RosterData roster) => roster.FirstTeam.Concat(roster.SecondTeam);
        private static float Payroll(RosterData roster) => AllPlayers(roster).Where(p => p.ContractYears > 0).Sum(p => p.SalaryEok);
        private static bool HasDepthAfter(RosterData roster, IReadOnlyList<PlayerData> outgoing, IReadOnlyList<PlayerData> incoming)
        {
            var after = AllPlayers(roster).Except(outgoing).Concat(incoming).ToList();
            return after.Count >= 35 && after.Count(p => p.IsPitcher) >= 15 && after.Count(p => !p.IsPitcher) >= 15;
        }

        private static void AddPlayer(RosterData roster, PlayerData player, bool first)
        {
            if (first) roster.AddToFirstTeam(player);
            else roster.AddToSecondTeam(player);
        }

        private static float Clip(float value, float low, float high) => Math.Max(low, Math.Min(high, value));
        private static float ContractCost(IEnumerable<PlayerData> players) =>
            players.Sum(p => p.SalaryEok + Math.Max(0f, p.FAAnnualOptionEok));
        private static float Ability(PlayerData p) => p.IsPitcher
            ? p.Stuff * .35f + p.Control * .30f + p.Velocity * .20f + p.Stamina * .15f
            : p.Contact * .35f + p.Power * .30f + p.Discipline * .20f + p.Athleticism * .15f;
        private static string Role(PlayerData p) => p.IsPitcher && p.PrimaryPosition != "SP" ? "RP" : p.PrimaryPosition;
        private static bool SameRole(PlayerData a, PlayerData b) => Role(a) == Role(b);
        private static int TargetDepth(PlayerData p) => Role(p) == "SP" ? 6 : Role(p) == "RP" ? 10 : 3;

        private static float ReplacementPremium(PlayerData p, RosterData roster, IReadOnlyList<PlayerData> departing)
        {
            var remaining = AllPlayers(roster).Where(x => x != p && !departing.Contains(x) &&
                !x.Retired && x.ContractYears > 0 && SameRole(x, p)).ToList();
            float best = remaining.Count == 0 ? 45f : remaining.Max(Ability);
            return 1f + (remaining.Count < TargetDepth(p) ? .12f : 0f) +
                Clip((Ability(p) - best - 3f) * .012f, 0f, .23f);
        }

        private static float RetentionPremium(PlayerData p, TradeClub club, DateTime date, LeagueSimulation league)
        {
            int clubId = league?.Clubs.FirstOrDefault(x => x.Rival == club)?.Id ?? -1;
            // Use actual club games, not service years spent with other organizations.
            int seasons = 0;
            if (clubId >= 0)
                foreach (var season in league.Seasons)
                {
                    if (season.Year > date.Year) continue;
                    var r = season.Record(p);
                    if (r?.ClubSplits != null && r.ClubSplits.TryGetValue(clubId, out var split) &&
                        (split.Batting.PA >= 150 || split.Pitching.Outs >= 120 || split.PitchingGames >= 25)) seasons++;
                }
            float popularity = PlayerPopularity.Score(p);
            float premium = Clip((popularity - 65f) * .005f, 0f, .16f) +
                Clip((seasons - 3) * .035f, 0f, .25f) +
                .12f * PlayerSkillRules.Scale(p, PlayerSpecialSkill.FranchiseStar);
            if (p.Psychology?.TradeRequest == true) premium *= .25f;
            return 1f + premium;
        }

        private static float PackageValue(IReadOnlyList<PlayerData> players, TradeClub club,
            IReadOnlyList<PlayerData> otherSide, DateTime date, LeagueSimulation league,
            Dictionary<LeagueSeason, LeagueAnalytics> batch, bool outgoing)
        {
            var values = players.Select(p =>
            {
                float value = Value(p, club, date, league, batch);
                if (outgoing)
                {
                    // A comparable replacement included in the same deal can cover a departing starter.
                    float replacement = ReplacementPremium(p, club.Roster, players);
                    if (otherSide.Any(x => SameRole(p, x) && Ability(x) >= Ability(p) - 5f))
                        replacement = 1f + (replacement - 1f) * .30f;
                    value *= replacement * RetentionPremium(p, club, date, league);
                    if (p.Psychology?.TradeRequest == true) value *= .90f;
                }
                else
                {
                    int depth = AllPlayers(club.Roster).Count(x => !otherSide.Contains(x) && !x.Retired &&
                        x.ContractYears > 0 && SameRole(x, p));
                    if (depth < TargetDepth(p)) value *= 1.15f;
                    else if (depth >= TargetDepth(p) + 3 && p.PrimaryPosition != club.PriorityPosition) value *= .90f;
                }
                return value;
            }).OrderByDescending(v => v).ToArray();
            float sum = 0f;
            float[] weights = { 1f, .70f, .48f };
            for (int i = 0; i < values.Length; i++) sum += values[i] * weights[i];
            return sum;
        }

        private static float Value(PlayerData p, TradeClub club, DateTime date, LeagueSimulation league,
            Dictionary<LeagueSeason, LeagueAnalytics> batch)
        {
            float ability = Ability(p);
            float strength = Math.Max(0f, (ability - 42f) / 12f);
            float value = 1f + strength * strength;
            bool rebuild = club.Strategy == "리빌딩", contender = club.Strategy == "우승 도전";
            float potential = p.PotentialOverall > 0 ? p.PotentialOverall : ability + Math.Max(0, p.Growth - 50) * .35f;
            float upside = Clip(potential - ability, 0f, 35f) * Clip((32f - p.Age) / 12f, 0f, 1f) * .19f;
            value += upside * (rebuild ? 1.55f : contender ? .65f : 1f);
            float form = SalaryNegotiationData.RecentPerformance(p, league, date.Year, batch, true);
            value *= Clip(1f + form * (contender ? .40f : rebuild ? .18f : .28f), .65f, 1.55f);
            if (contender) value += strength * .55f;
            float salary = ContractCost(new[] { p }) / LeagueEconomy.SalaryIndex(date.Year);
            // Cheap controlled seasons increase value; expensive multiyear liabilities do the opposite.
            float market = Math.Max(.33f, RosterManagement.AskingSalary(p, date.Year)) / LeagueEconomy.SalaryIndex(date.Year);
            float surplus = Clip(market - salary, -6f, 6f);
            value += Clip(p.ContractYears - 1, 0f, 5f) * (.25f + surplus * .20f);
            value += (p.Durability - 65) * .04f;
            value -= salary * (rebuild ? .47f : .32f);
            value *= Math.Max(.45f, 1f - Math.Max(0, p.Age - 29) * (rebuild ? .075f : .05f));
            if (p.PrimaryPosition == club.PriorityPosition || (club.PriorityPosition == "RP" && Role(p) == "RP")) value *= 1.15f;
            return Math.Max(.4f, value);
        }

        private static TradeDecision Reject(string message) => new TradeDecision { Accepted = false, Message = message };
    }
}


