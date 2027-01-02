using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum DevelopmentPolicy { Balanced, Youth, Recovery }

    public sealed class RosterActionRecord
    {
        public DateTime Date;
        public string Title;
        public string Detail;
    }

    public sealed class RosterManagement
    {
        public InjuryData Injuries { get; set; }
        public FuturesLeague Futures { get; set; }
        public void ReviewMedicalRoster(LeagueClub club, DateTime date) { Review(club.Roster, club.Rival, date, club.Id == 0); }
        public const int DomesticLimit = 68;
        public const float MinimumSalaryEok = 0.33f;
        public const int RegistrationDaysPerSeason = 145;
        private readonly RosterData _own;
        private readonly TradeMarket _trade;
        private readonly StaffData _staff;
        private readonly FinanceData _finance;
        private readonly TryoutMarket _tryouts;
        public DevelopmentPolicy Policy = DevelopmentPolicy.Balanced;
        public DevelopmentData Development = new();
        public SalaryNegotiationData SalaryNegotiations = new();
        public LeagueSimulation RenewalLeague;
        public CoachingPriority PitchingPriority, HittingPriority;
        public readonly List<RosterActionRecord> History = new();

        public RosterManagement(RosterData own, TradeMarket trade, StaffData staff, FinanceData finance, TryoutMarket tryouts, DateTime start)
        {
            _own = own; _trade = trade; _staff = staff; _finance = finance; _tryouts = tryouts;
            foreach (var p in Players(_own))
            {
                EnsurePotential(p);
                // 첫 시즌의 일반 1년 계약은 시무식에서 재협상할 수 있다.
                if (!p.IsForeignPlayer && p.ContractYears == 1) p.RenewalPendingSeason = start.Year;
            }
            foreach (var club in _trade.Clubs)
                foreach (var p in Players(club.Roster)) EnsurePotential(p);
        }

        public static IEnumerable<PlayerData> Players(RosterData roster) => roster.FirstTeam.Concat(roster.SecondTeam);
        public static int DomesticCount(RosterData roster) => Players(roster).Count(p => !p.IsForeignPlayer);
        public static bool AvailableForRoster(PlayerData p, DateTime date, InjuryData injuries) =>
            p != null && !p.Retired && !MilitaryRules.IsServing(p, date) && !PlayerLifeEvents.IsSuspended(p,date) &&
            p.DraftEntrySeason <= date.Year && p.ContractYears > 0 && (injuries == null || !injuries.IsUnavailable(p, date));
        public static int FirstTeamLimit(DateTime date)
            => date.Month == 9 || (date.Month == 8 && date.Day >= 25) ? 34 : 29;
        public static string PolicyLabel(DevelopmentPolicy policy) => policy == DevelopmentPolicy.Youth ? "유망주 육성" :
            policy == DevelopmentPolicy.Recovery ? "회복 중시" : "균형 육성";
        public static string ConditionLabel(PlayerData p) => p.TrainingFatigue >= 75f ? "매우 피로" :
            p.TrainingFatigue >= 50f ? "피로" : p.TrainingFatigue >= 25f ? "보통" : "양호";
        public static string[] FocusOptions(PlayerData p) => p.IsPitcher ?
            new[] { "균형", "구위", "제구", "구속", "체력" } : new[] { "균형", "컨택", "파워", "선구안", "운동능력" };
        public static string FocusLabel(PlayerData p) => FocusOptions(p)[Math.Max(0, Math.Min(4, p.TrainingFocus))]+
            (FieldingAptitude.HasTraining(p)?" / 수비 "+p.FieldingTrainingPosition:"");
        public string SetFieldingTraining(PlayerData p,string position,DateTime date)
        {
            if(!Owns(p)||p.Retired||p.IsPitcher)return "소속 야수만 수비 훈련을 요청할 수 있습니다.";
            if(string.IsNullOrEmpty(position)){p.FieldingTrainingPosition=null;return null;}
            if(!FieldingAptitude.CanTrain(p,position))return "올바른 수비 포지션 또는 A등급 미만을 선택하세요.";
            if(p.DraftEntrySeason>date.Year)return "입단 후 수비 훈련을 요청할 수 있습니다.";
            p.FieldingTrainingPosition=position;
            return null;
        }
        public bool Owns(PlayerData p) => p != null && (_own.FirstTeam.Contains(p) || _own.SecondTeam.Contains(p));

        private static float Ability(PlayerData p) => p.IsPitcher ?
            (p.Stuff + p.Control + p.Velocity + p.Stamina) / 4f :
            (p.Contact + p.Power + p.Discipline + p.Athleticism) / 4f;
        private static float Clip(float x, float min, float max) => Math.Max(min, Math.Min(max, x));
        private static float RoundMoney(float n) => (float)Math.Round(n, 2);
        private static int[] Stats(PlayerData p) => p.IsPitcher ? new[] { p.Stuff, p.Control, p.Velocity, p.Stamina } :
            new[] { p.Contact, p.Power, p.Discipline, p.Athleticism };

        private static void SetStats(PlayerData p, int[] values)
        {
            if (p.IsPitcher) { p.Stuff = values[0]; p.Control = values[1]; p.Velocity = values[2]; p.Stamina = values[3]; }
            else { p.Contact = values[0]; p.Power = values[1]; p.Discipline = values[2]; p.Athleticism = values[3]; }
        }

        private static void EnsurePotential(PlayerData p)
        {
            if (p.PotentialOverall > 0) return;
            float remaining = Math.Max(0, 31 - p.Age) * Math.Max(0, p.Growth - 35) / 35f;
            p.PotentialOverall = Math.Min(98, Math.Max((int)Math.Ceiling(Ability(p)), (int)Math.Round(Ability(p) + remaining)));
        }

        public static void CreditRegistrationSeason(PlayerData p, int year)
        {
            OverseasRules.EnsureService(p);
            int priorService=p.ServiceSeasons;
            int days = p.RegistrationSeason == year ? p.RegistrationDays : 0;
            p.LastSeasonRegistrationDays = days;
            if (days >= RegistrationDaysPerSeason) p.ServiceSeasons++;
            else
            {
                p.ServiceCarryDays += days;
                if (p.ServiceCarryDays >= RegistrationDaysPerSeason)
                {
                    p.ServiceSeasons++;
                    p.ServiceCarryDays -= RegistrationDaysPerSeason;
                }
            }
            // Unused national-team points are banked; spend only the shortfall to 145 days.
            if (p.ServiceCarryDays > 0 && p.ServiceCarryDays < RegistrationDaysPerSeason &&
                p.NationalFAPoints >= RegistrationDaysPerSeason - p.ServiceCarryDays)
            {
                p.NationalFAPoints -= RegistrationDaysPerSeason - p.ServiceCarryDays;
                p.ServiceCarryDays = 0;
                p.ServiceSeasons++;
            }
            p.PostingServiceSeasons+=Math.Max(0,p.ServiceSeasons-priorService);
            p.RegistrationDays = 0;
            p.RegistrationSeason = year + 1;
        }

        private static void AccrueRegistration(RosterData roster, DateTime from, DateTime to)
        {
            for (int year = from.Year; year <= to.Year; year++)
            {
                DateTime start = new DateTime(year, 3, 25);
                DateTime end = new DateTime(year, 10, 1);
                DateTime low = from > start ? from : start;
                DateTime high = to < end ? to : end;
                int days = Math.Max(0, (high.Date - low.Date).Days);
                if (days == 0) continue;
                foreach (var p in roster.FirstTeam)
                {
                    if (p.IsForeignPlayer || p.DraftEntrySeason > year) continue;
                    if (p.RegistrationSeason != year) { p.RegistrationSeason = year; p.RegistrationDays = 0; }
                    p.RegistrationDays += Math.Max(0, days - MilitaryRules.ServiceDays(p, low, high) - PlayerLifeEvents.SuspendedDays(p,low,high));
                }
            }
        }

        private static int Train(PlayerData p, bool firstTeam, DevelopmentPolicy policy, int coach, int medical, float months, bool competitive, float developmentMultiplier = 1f, float recoveryBonus = 0f, float extraLoad = 0f, float calendarMonths = -1f, float injuryBurden = 0f)
        {
            EnsurePotential(p);
            int[] stats = Stats(p);
            float ageFactor = PlayerAging.GrowthFactor(p);
            float maturity = (p.Growth * 0.005f + p.Professionalism * 0.002f + coach * 0.003f);
            float potentialRoom = Math.Max(0f, p.PotentialOverall - Ability(p));
            float development = (0.18f + potentialRoom * 0.016f) * ageFactor * maturity;
            if (!firstTeam && p.Age <= 25) development *= 1.10f;
            if (policy == DevelopmentPolicy.Youth && p.Age <= 25) development *= 1.32f;
            else if (policy == DevelopmentPolicy.Recovery) development *= 0.82f;
            development *= (1f - p.TrainingFatigue * 0.005f) * developmentMultiplier * ClubhouseData.TrainingFactor(p);
            bool fielding=FieldingAptitude.TrainingAvailable(p,months);
            string fieldingTarget=p.FieldingTrainingPosition;
            if(fielding)development*=.75f; // divide practice time with defensive work
            float elapsed = calendarMonths < 0f ? months : Math.Max(months, calendarMonths);
            float rehabMonths = Math.Max(0f, elapsed - months);
            int before = stats.Sum();
            for (int i = 0; i < 4; i++)
            {
                float focus = p.TrainingFocus == 0 ? 1f : p.TrainingFocus == i + 1 ? 2.0f : 0.667f;
                float gain = development * focus * months - PlayerAging.MonthlyDecline(p, i, injuryBurden) * elapsed
                    - PlayerAging.MonthlyRehabLoss(p, i, injuryBurden) * rehabMonths;
                if (stats.Average() >= p.PotentialOverall && gain > 0f) gain = 0f;
                p.SkillTrainingProgress[i] += gain;
                while (p.SkillTrainingProgress[i] >= 1f)
                {
                    if (stats[i] >= 99 || stats.Average() >= p.PotentialOverall) { p.SkillTrainingProgress[i] = 0f; break; }
                    stats[i]++;
                    p.SkillTrainingProgress[i] -= 1f;
                }
                while (p.SkillTrainingProgress[i] <= -1f)
                {
                    stats[i] = Math.Max(35, stats[i] - 1);
                    p.SkillTrainingProgress[i] += 1f;
                }
            }
            SetStats(p, stats);
            string fieldingChange=fielding?FieldingAptitude.Advance(p,months,coach,developmentMultiplier):null;
            float load = (competitive && firstTeam ? 10f : 7f) + extraLoad + (fielding?3f:0f);
            if (policy == DevelopmentPolicy.Youth && p.Age <= 25) load += 5f;
            if (policy == DevelopmentPolicy.Recovery) load -= 7f;
            float recovery = 4f + p.Recovery * 0.08f + medical * 0.035f + recoveryBonus;
            p.TrainingFatigue = Clip(p.TrainingFatigue + (load - recovery) * months, 0f, 100f);
            int change = stats.Sum() - before;
            p.LatestTrainingReport = change > 0 ? "기량 향상 관찰" : change < 0 ? "기량 저하 관찰" :
                p.TrainingFatigue >= 50f ? "피로 관리 필요" : "기량 유지";
            if(fielding)p.LatestTrainingReport+=" · "+(fieldingChange??fieldingTarget+" 수비훈련");
            return change==0&&fieldingChange!=null?1:Math.Sign(change);
        }

        private int CoachRating(PlayerData p, bool first)
        {
            return CoachingData.Rating(_staff, _own, p, first, p.IsPitcher ? PitchingPriority : HittingPriority);
        }

        private static bool IsCompetitive(DateTime from, DateTime to) =>
            from.Month >= 4 && from.Month <= 9 || (from.Month == 3 && to.Month >= 4);

        public string AdvanceBetween(DateTime from, DateTime to)
        {
            Development.Prune(this);
            int improved = 0, declined = 0, promoted = 0, demoted = 0;
            int medical = _staff.GetByRole(StaffRole.MedicalDirector)?.Medical ?? 45;
            var cursor = from;
            while (cursor < to)
            {
                var nextMonth = new DateTime(cursor.Year, cursor.Month, 1).AddMonths(1);
                var end = nextMonth < to ? nextMonth : to;
                var expansion = new DateTime(cursor.Year, 8, 25);
                if (cursor < expansion && expansion < end) end = expansion;
                if (_finance.Facilities != null) end = _finance.Facilities.NextTrainingCompletion(cursor, end);
                // 이전 이적 등으로 엔트리가 초과되었다면 등록일수 계산 전에 정리한다.
                if (Injuries == null)
                {
                    if (_own.FirstTeam.Count > FirstTeamLimit(cursor))
                {
                    var change = Review(_own, null, cursor, true);
                    promoted += change.Promoted; demoted += change.Demoted;
                }
                foreach (var club in _trade.Clubs)
                    if (club.Roster.FirstTeam.Count > FirstTeamLimit(cursor)) Review(club.Roster, club, cursor, false);
                AccrueRegistration(_own, cursor, end);
                foreach (var club in _trade.Clubs) AccrueRegistration(club.Roster, cursor, end);
                }
                bool competitive = IsCompetitive(cursor, end);
                foreach (var p in Players(_own))
                {
                    if (p.DraftEntrySeason > cursor.Year || p.ContractYears <= 0) continue;
                    bool first = _own.FirstTeam.Contains(p);
                    float growthBoost = (_finance.Facilities?.DevelopmentMultiplier(p, first, cursor) ?? 1f) * (Futures?.DevelopmentMultiplier(p, cursor, end) ?? 1f);
                    float recovery = _finance.Facilities?.RecoveryBonus(cursor) ?? 0f;
                    int healthyDays = MilitaryRules.TrainingDays(p, cursor, end, Injuries?.HealthyDays(p, cursor, end) ?? (end - cursor).Days);
                    var intensity = Development.Effective(p);
                    var paid=Development.Support.Effect(p,cursor,end,healthyDays,Injuries);
                    bool fieldingPlan=FieldingAptitude.HasTraining(p);
                    string focus=FocusLabel(p);
                    string before = p.GetVisibleSummary()+(fieldingPlan?"\n수비 "+p.PositionSkillText:"");
                    int delta = Train(p, first, Policy, CoachRating(p, first), medical, healthyDays / 30.4375f, competitive,
                        growthBoost * DevelopmentData.GrowthFactor(intensity) * TeamCulture.TrainingFactor(_own,p,cursor,end,Injuries) * paid.Growth, recovery + paid.Recovery, DevelopmentData.LoadDelta(intensity),
                        (end - cursor).Days / 30.4375f, PlayerAging.Burden(p, Injuries, cursor));
                    if (MilitaryRules.IsServing(p, end)) p.LatestTrainingReport = p.MilitarySangmu ? "상무 복무 · 별도 육성" : "군 복무 중";
                    else if (Injuries != null && Injuries.IsUnavailable(p, end)) p.LatestTrainingReport = "치료·재활 중" + (delta < 0 ? " · 기량 저하 관찰" : "");
                    else if (healthyDays <= 0) p.LatestTrainingReport = "재활 종료 · 감독 복귀 검토" + (delta < 0 ? " · 기량 저하 관찰" : "");
                    if(paid.Applied&&healthyDays>0&&!MilitaryRules.IsServing(p,end)&&(Injuries==null||!Injuries.IsUnavailable(p,end))) p.LatestTrainingReport += " · 특별지원";
                    Development.Record(p, cursor, end, healthyDays, intensity, before,focus,fieldingPlan);
                    if (delta > 0) improved++;
                    if (delta < 0) declined++;
                }
                for (int rivalIndex = 0; rivalIndex < _trade.Clubs.Count; rivalIndex++)
                {
                    var club = _trade.Clubs[rivalIndex];
                    int clubId = rivalIndex + 1;
                    var policy = club.Strategy == "리빌딩" ? DevelopmentPolicy.Youth : DevelopmentPolicy.Balanced;
                    foreach (var p in Players(club.Roster))
                        if (p.DraftEntrySeason <= cursor.Year && p.ContractYears > 0)
                        {
                            int healthyDays = MilitaryRules.TrainingDays(p, cursor, end, Injuries?.HealthyDays(p, cursor, end) ?? (end - cursor).Days);
                            bool first = club.Roster.FirstTeam.Contains(p);
                            Train(p, first, policy, club.Negotiation, 65, healthyDays / 30.4375f, competitive,
                                (_finance.Facilities?.DevelopmentMultiplier(p, first, cursor, clubId) ?? 1f) *
                                (Futures?.DevelopmentMultiplier(p, cursor, end) ?? 1f) * TeamCulture.TrainingFactor(club.Roster,p,cursor,end,Injuries),
                                recoveryBonus: _finance.Facilities?.RecoveryBonus(cursor, clubId) ?? 0f, calendarMonths: (end - cursor).Days / 30.4375f,
                                injuryBurden: PlayerAging.Burden(p, Injuries, cursor));
                            if (MilitaryRules.IsServing(p, end)) p.LatestTrainingReport = p.MilitarySangmu ? "상무 복무 · 별도 육성" : "군 복무 중";
                            else if (Injuries != null && Injuries.IsUnavailable(p, end)) p.LatestTrainingReport = "치료·재활 중";
                        }
                }
                if (Injuries == null || end == to)
                {
                var ownChange = Review(_own, null, end, true);
                promoted += ownChange.Promoted; demoted += ownChange.Demoted;
                foreach (var club in _trade.Clubs) Review(club.Roster, club, end, false);
                }
                cursor = end;
            }
            Development.Support.Prune(to);
            int expired = 0;
            if (to.Date >= FAMarket.DeadlineDate(to.Year).AddDays(1) && to.Month < 12)
            {
                // Domestic reserve rights keep their existing GM settlement at opening.
                // Foreign contracts must be explicitly renewed; no automatic extension.
                AutoRenewAll(to);
                expired = ExpireUnsignedForeign(to);
            }
            string detail = "훈련 평가 향상 " + improved + "건 / 저하 " + declined + "건 · 승격 " + promoted + "명 / 강등 " + demoted + "명" +
                (expired > 0 ? " · 미계약 외국인 " + expired + "명 계약 종료" : "");
            if (to > from) History.Add(new RosterActionRecord { Date = to, Title = "선수단 운영 보고", Detail = detail });
            return "\n\n" + detail;
        }

        // 감독의 구상에 맞게 1군을 구성한다. 지명 후 입단 대기 신인은 제외한다.
        private (int Promoted, int Demoted) Review(RosterData roster, TradeClub club, DateTime date, bool own, PlayerData requested = null, bool promote = false)
        {
            var previous = new HashSet<PlayerData>(roster.FirstTeam);
            int limit = FirstTeamLimit(date);
            var manager = _staff.GetByRole(StaffRole.Manager);
            int evaluation = own ? manager?.PlayerEvaluation ?? 45 : club.Negotiation;
            if (own) evaluation = Math.Min(100, evaluation + (_finance.Facilities?.AnalyticsEvaluation(date) ?? 0));
            bool youth = own ? Policy == DevelopmentPolicy.Youth || ManagerTactics.Classify(manager) == ManagerPhilosophy.Development : club.Strategy == "리빌딩";
            var available = Players(roster).Where(p => AvailableForRoster(p,date,Injuries)).Distinct().ToList();
            float Score(PlayerData p)
            {
                int error = Math.Max(1, 11 - (evaluation - 45) / 5);
                var random = new Random(unchecked(GameRandom.StableHash(p.Name) + p.JerseyNumber * 31 + date.Year * 53));
                float bias = (float)(random.NextDouble() * 2 - 1) * error;
                return Ability(p) + bias - p.TrainingFatigue * 0.16f + (Futures?.PromotionBonus(p, date) ?? 0f) + (previous.Contains(p) ? 1.6f : 0f) +
                    (youth && p.Age <= 24 ? 2.5f : 0f) + (p == requested ? (promote ? 4f : -4f) : 0f);
            }
            var scored=available.Select(p=>(Player:p,Value:Score(p))).OrderByDescending(x=>x.Value).ToList();
            var sorted=scored.Select(x=>x.Player).ToList();
            var chosen = new List<PlayerData>();
            int eligiblePitchers = available.Count(p => p.IsPitcher), eligibleHitters = available.Count - eligiblePitchers;
            int normalPitchers = limit >= 34 ? 16 : 14;
            // Preserve a farm lineup and bullpen whenever the organization has depth.
            // A minimum 1군 group takes priority if fewer players are available.
            int targetPitchers = Math.Min(normalPitchers, Math.Max(9, eligiblePitchers - 8));
            int targetHitters = Math.Min(limit - normalPitchers, Math.Max(10, eligibleHitters - 11));
            // At 18 healthy hitters, 9+9 can field both teams; the former 10+8
            // guaranteed a farm forfeit despite an adequate combined roster.
            if (eligibleHitters >= 18) targetHitters = Math.Min(targetHitters, eligibleHitters - 9);
            // Preserve a farm starter when six or more healthy arms exist while
            // retaining at least five for the first team. No injured/suspended
            // player or same-day duplicate is made eligible by this change.
            if (eligiblePitchers >= 6) targetPitchers = Math.Min(targetPitchers, eligiblePitchers - 1);
            void Take(Func<PlayerData, bool> predicate, int n)
            {
                foreach (var p in sorted)
                {
                    if (n <= 0 || chosen.Count >= limit) break;
                    if (!chosen.Contains(p) && predicate(p)) { chosen.Add(p); n--; }
                }
            }
            Take(p => p.IsPitcher && p.PrimaryPosition == "SP", Math.Min(5, targetPitchers));
            Take(p => p.IsPitcher && p.PrimaryPosition == "CP", Math.Min(1, targetPitchers - chosen.Count));
            Take(p => p.IsPitcher, targetPitchers - chosen.Count);
            // Fill scarce defensive roles with any competent player. Prefer stronger
            // natural/learned positions while allowing a trained or compatible backup.
            void TakePosition(string position,int count)
            {
                for(int i=0;i<count&&chosen.Count<limit&&chosen.Count(p=>!p.IsPitcher)<targetHitters;i++)
                {
                    PlayerData best=null;float bestValue=float.NegativeInfinity;
                    foreach(var candidate in scored)
                    {
                        var p=candidate.Player;
                        if(chosen.Contains(p)||!FieldingAptitude.CanCover(p,position))continue;
                        float value=candidate.Value+FieldingAptitude.Fit(p,position)*.65f;
                        if(value>bestValue){best=p;bestValue=value;}
                    }
                    if(best==null)break;
                    chosen.Add(best);
                }
            }
            TakePosition("C",2);
            foreach(var position in new[]{"SS","2B","CF","3B","RF","LF","1B"})TakePosition(position,1);
            Take(p => !p.IsPitcher, targetHitters - chosen.Count(p => !p.IsPitcher));
            // 모든 선수 객체와 등번호, 계약은 유지한다.
            var all = Players(roster).Distinct().ToList();
            roster.FirstTeam.Clear();
            roster.FirstTeam.AddRange(chosen);
            roster.SecondTeam.Clear();
            roster.SecondTeam.AddRange(all.Where(p => !chosen.Contains(p)));
            int promoted = chosen.Count(p => !previous.Contains(p));
            int demoted = previous.Count(p => !chosen.Contains(p));
            foreach (var p in chosen.Where(p => !previous.Contains(p))) p.LastRosterMovement = date.ToString("M/d") + " 1군 승격";
            foreach (var p in previous.Where(p => !chosen.Contains(p))) p.LastRosterMovement = date.ToString("M/d") + (PlayerLifeEvents.IsSuspended(p,date) ? " 출장 정지" : Injuries != null && Injuries.IsUnavailable(p, date) ? " 부상·재활 이동" : " 2군 강등");
            return (promoted, demoted);
        }

        public string ReviewOwn(DateTime date)
        {
            var move = Review(_own, null, date, true);
            string detail = "감독 평가에 따른 승격 " + move.Promoted + "명 / 강등 " + move.Demoted + "명";
            History.Add(new RosterActionRecord { Date = date, Title = "감독 선수단 재편", Detail = detail });
            return detail;
        }

        public string RequestPlayerMove(PlayerData p, DateTime date)
        {
            if (!Owns(p)) return "우리 구단 선수가 아닙니다.";
            if (p.ContractYears <= 0) return "계약을 갱신한 후 1군 등록을 검토할 수 있습니다.";
            if (MilitaryRules.IsServing(p, date)) return "군 복무 중에는 1군 등록이 불가능합니다.";
            if (PlayerLifeEvents.IsSuspended(p,date)) return PlayerLifeEvents.DisciplineStatus(p,date);
            if (Injuries != null && Injuries.IsUnavailable(p, date)) return "재활·부상자 명단 기간 종료 후 1군 등록을 검토할 수 있습니다.";
            bool promote = !_own.FirstTeam.Contains(p);
            Review(_own, null, date, true, p, promote);
            bool moved = _own.FirstTeam.Contains(p) == promote;
            string detail = p.Name + (moved ? (promote ? " 1군 승격 승인" : " 2군 강등 승인") : " 기존 소속 유지 결정");
            History.Add(new RosterActionRecord { Date = date, Title = "감독 개별 검토", Detail = detail });
            return detail;
        }

        public void ReviewAll(DateTime date)
        {
            Review(_own, null, date, true);
            var batch = new Dictionary<LeagueSeason, LeagueAnalytics>();
            foreach (var club in _trade.Clubs)
            {
                foreach (var p in Players(club.Roster).Where(p => p.RenewalPendingSeason > 0).ToList())
                {
                    if (p.IsForeignPlayer) TryRenewRivalForeign(club, p, RenewalLeague, date, batch);
                    else CloseExpiredContract(p, false, p.RenewalPendingSeason, RenewalLeague, club.Negotiation, batch,
                        RivalOperations.InRecovery(club, p.RenewalPendingSeason));
                }
                Review(club.Roster, club, date, false);
            }
        }

        public int PendingCount => Players(_own).Count(p => p.RenewalPendingSeason > 0);

        public static float AskingSalary(PlayerData p) => AskingSalary(p, p.RenewalPendingSeason > 0 ? p.RenewalPendingSeason : Math.Max(LeagueEconomy.BaseYear, p.SalaryEffectiveSeason));

        public static float AskingSalary(PlayerData p, int season)
        {
            if (!p.IsForeignPlayer) return SalaryNegotiationData.DomesticAsking(p,season);
            float strength = Math.Max(0f, Ability(p) - 55f);
            float market = MinimumSalaryEok + strength * strength * 0.006f * (p.IsForeignPlayer ? 1f : LeagueEconomy.SalaryIndex(season));
            float use = p.LastSeasonRegistrationDays >= RegistrationDaysPerSeason ? 1.1f :
                p.LastSeasonRegistrationDays > 60 ? 0.95f : 0.82f;
            // 실제 연봉조정·감액 규칙 전까지 기존 연봉 75%를 하한으로 두는 모형이다.
            float ask = Math.Max(MinimumSalaryEok, Math.Max(p.SalaryEok * 0.75f, p.SalaryEok * 0.62f + market * 0.38f * use));
            float rounded = (float)(Math.Ceiling(ask * 100d - 0.0001d) / 100d);
            return p.IsForeignPlayer && p.IsAsianQuota ? Math.Min(rounded, ForeignPlayerMarket.AsianRenewalMaxEok(p)) : rounded;
        }

        public static void CloseExpiredContract(PlayerData p, bool user, int season, LeagueSimulation league = null, int negotiation = 50, Dictionary<LeagueSeason, LeagueAnalytics> batch = null, bool recovery = false)
        {
            if (user || p.IsForeignPlayer)
            {
                // Keep the negotiation rights, not an active contract for the new season.
                p.ContractYears = 0;
                p.RenewalPendingSeason = season;
                p.PriorSeasonSalaryEok = p.SalaryEok;
                p.SalaryEffectiveSeason = season;
                p.LastRosterMovement = "계약 만료 · 재계약 대기";
            }
            else
            {
                p.ContractYears = 1;
                p.RenewalPendingSeason = season;
                var quote = new SalaryNegotiationData().Quote(p, league, negotiation, batch);
                // A refinancing club uses the player's already-defined acceptable minimum,
                // never a retroactive cut or a forced salary below the negotiation floor.
                float next = recovery ? quote.MinimumEok : quote.CounterEok;
                p.PriorSeasonSalaryEok = p.SalaryEok; p.SalaryEffectiveSeason = season;
                p.SalaryEok = next; p.RenewalPendingSeason = 0; p.AnnualSigningBonusEok = 0f;
                p.ContractDetails = null; p.FAAnnualOptionEok = 0f;
            }
        }

        private static void ApplyForeignRenewal(PlayerData p, float salary, float bonus)
        {
            if (!p.IsForeignPlayer) return;
            if (p.IsAsianQuota) p.ForeignAsianRenewalLimitUsd = ForeignPlayerMarket.AsianRenewalLimit(p);
            p.ForeignRenewals++;
            p.ForeignContractTotalUsd = ForeignPlayerMarket.EokToUsd(salary + bonus);
        }

        public SalaryQuote RenewalQuote(PlayerData p, int negotiation) => SalaryNegotiations.Quote(p, RenewalLeague, negotiation);
        internal SalaryQuote RenewalQuote(PlayerData p, int negotiation, Dictionary<LeagueSeason, LeagueAnalytics> batch) =>
            SalaryNegotiations.Quote(p, RenewalLeague, negotiation, batch);

        private string RenewalInputProblem(PlayerData p, float salary, float bonus, DateTime date)
        {
            if (!Owns(p) || p.RenewalPendingSeason <= 0) return "현재 연봉협상 대상이 아닙니다.";
            if(p.PostingNegotiation)return "해외 계약 협상 종료 후 재계약할 수 있습니다.";
            if (p.IsForeignPlayer && !FAMarket.IsOpen(date)) return "외국인 재계약은 개막 전까지 체결해야 합니다.";
            if (p.RenewalPendingSeason < date.Year || p.RenewalPendingSeason > date.Year + (date.Month == 12 ? 1 : 0))
                return "현재 협상 가능한 시즌이 아닙니다.";
            if (float.IsNaN(salary) || float.IsInfinity(salary) || salary < (p.IsForeignPlayer ? MinimumSalaryEok : LeagueEconomy.MinimumDomesticSalary(p.RenewalPendingSeason)) || salary > 1000f)
                return "연봉은 " + (p.IsForeignPlayer ? MinimumSalaryEok : LeagueEconomy.MinimumDomesticSalary(p.RenewalPendingSeason)).ToString("0.00") + "억 이상 1000억 이하로 입력하세요.";
            if (Math.Abs(salary - RoundMoney(salary)) > 0.0001f) return "연봉은 소수 둘째 자리까지 입력하세요.";
            if (float.IsNaN(bonus) || float.IsInfinity(bonus) || bonus < 0f || bonus > 1000f || Math.Abs(bonus - RoundMoney(bonus)) > .0001f)
                return "계약금은 0~1000억 범위에서 소수 둘째 자리까지 입력하세요.";
            if (!p.IsForeignPlayer && bonus != 0f) return "국내 비FA 연봉협상에는 계약금을 제안할 수 없습니다.";
            if (p.IsForeignPlayer && p.IsAsianQuota && !ForeignPlayerMarket.CanRenewAsian(_own, p, p.RenewalPendingSeason, salary + bonus))
                return "아시아쿼터 재계약 총액 상한을 초과합니다. 연봉과 계약금 합산 최대 " + ForeignPlayerMarket.AsianRenewalMaxEok(p).ToString("0.00") + "억";
            if (p.IsForeignPlayer && bonus > _finance.CashEok + .0001f) return "계약금을 즉시 지급할 현금이 부족합니다.";
            return null;
        }

        private float RenewalOfferValue(PlayerData p, float salary, float bonus, ContractTerms terms) =>
            salary + bonus + (p.IsForeignPlayer ? 0f : SalaryNegotiationData.ValuedAnnualOptions(p, RenewalLeague, p.RenewalPendingSeason, terms)
                + SalaryNegotiationData.ValuedExtension(p, RenewalLeague, p.RenewalPendingSeason, terms, salary));

        private bool MeetsRenewalQuote(PlayerData p, float salary, float bonus, SalaryQuote quote, ContractTerms terms)
        {
            if (p.IsForeignPlayer)
                // Both salary and signing bonus are guaranteed; do not require the suggested split.
                return salary + bonus + .0001f >= quote.MinimumEok + quote.MinimumBonusEok;
            float guaranteedFloor = Math.Max(LeagueEconomy.MinimumDomesticSalary(p.RenewalPendingSeason), Math.Max(p.SalaryEok * .75f, quote.MinimumEok * .65f));
            return salary + .0001f >= guaranteedFloor &&
                RenewalOfferValue(p, salary, bonus, terms) + .0001f >= quote.MinimumEok;
        }

        private static string CounterOffer(PlayerData p, SalaryQuote quote) =>
            "선수가 제안을 거절했습니다. 역제안 연봉 " + quote.CounterEok.ToString("0.00") + "억" +
            (p.IsForeignPlayer ? " / 계약금 " + quote.CounterBonusEok.ToString("0.00") + "억 (보장 총액 기준)" :
             " · 보장액과 달성 가능한 성과급을 함께 검토합니다.") +
            (quote.Rejections >= 3 ? " / 추가 거절에 따른 신뢰도 하락 중단 · 조정된 조건으로 계속 협상 가능" : "");

        public string ReviewRenewal(PlayerData p, float salary, int negotiation, DateTime date) => ReviewRenewal(p, salary, 0f, negotiation, date);
        public string ReviewRenewal(PlayerData p, float salary, float bonus, int negotiation, DateTime date, ContractTerms terms = null)
        {
            string invalid = RenewalInputProblem(p, salary, bonus, date);
            if (invalid != null) return invalid;
            var quote = RenewalQuote(p, negotiation);
            invalid = ContractRules.Validate(p, terms, salary, 0f, 1,p.RenewalPendingSeason);
            if (invalid != null) return invalid;
            return MeetsRenewalQuote(p, salary, bonus, quote, terms) ? null : CounterOffer(p, quote);
        }

        private static void SetRenewedContract(PlayerData p, float salary, float bonus, DateTime date)
        {
            float before = p.SalaryEok;
            ApplyForeignRenewal(p, salary, bonus);
            p.AnnualSigningBonusEok = bonus;
            p.ContractDetails = null; p.FAAnnualOptionEok = 0f;
            if (p.RenewalPendingSeason > date.Year) { p.PriorSeasonSalaryEok = before; p.SalaryEffectiveSeason = p.RenewalPendingSeason; }
            else p.SalaryEffectiveSeason = date.Year;
            p.SalaryEok = salary;
            p.ContractYears = 1;
            p.RenewalPendingSeason = 0;
            p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 재계약 완료";
            CareerPayHistory.CaptureContract(p, date.Year);
        }

        // AI uses the same performance-based demand and pays the same signing bonus.
        public static bool TryRenewRivalForeign(TradeClub club, PlayerData p, LeagueSimulation league, DateTime date, Dictionary<LeagueSeason, LeagueAnalytics> batch = null)
        {
            if (!p.IsForeignPlayer || p.RenewalPendingSeason <= 0) return false;
            var quote = new SalaryNegotiationData().Quote(p, league, club.Negotiation, batch);
            if (!FAMarket.IsOpen(date) || RivalOperations.InRecovery(club, date.Year) ||
                club.CashEok - quote.AskingBonusEok < 10f * LeagueEconomy.CostIndex(date.Year) ||
                (p.IsAsianQuota && !ForeignPlayerMarket.CanRenewAsian(club.Roster, p, p.RenewalPendingSeason, quote.AskingTotalEok)))
            {
                club.Roster.FirstTeam.Remove(p); club.Roster.SecondTeam.Remove(p);
                p.ContractYears = 0; p.RenewalPendingSeason = 0; p.AnnualSigningBonusEok = 0f;
                p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 재계약 포기";
                return false;
            }
            club.CashEok -= quote.AskingBonusEok;
            SetRenewedContract(p, quote.AskingEok, quote.AskingBonusEok, date);
            return true;
        }

        private void FinishRenewal(PlayerData p, float salary, DateTime date, float bonus = 0f)
        {
            float before = p.SalaryEok;
            SetRenewedContract(p, salary, bonus, date);
            History.Add(new RosterActionRecord { Date = date, Title = p.Name + (p.IsForeignPlayer ? " 외국인 재계약" : " 연봉 재계약"),
                Detail = before.ToString("0.00") + "억 → " + salary.ToString("0.00") + "억 / 1년" +
                    (p.IsForeignPlayer ? " / 계약금 " + bonus.ToString("0.00") + "억 / 총액 " + (salary + bonus).ToString("0.00") + "억" : "") });
        }

        public string Renew(PlayerData p, float salary, int negotiation, DateTime date) => Renew(p, salary, 0f, negotiation, date);
        public string Renew(PlayerData p, float salary, float bonus, int negotiation, DateTime date, ContractTerms terms = null) =>
            RenewCore(p,salary,bonus,negotiation,date,terms,new Dictionary<LeagueSeason,LeagueAnalytics>(),true);

        private string RenewCore(PlayerData p,float salary,float bonus,int negotiation,DateTime date,ContractTerms terms,
            Dictionary<LeagueSeason,LeagueAnalytics> batch,bool reviewRoster)
        {
            string invalid = RenewalInputProblem(p, salary, bonus, date);
            if (invalid != null) return invalid;
            invalid = ContractRules.Validate(p,terms,salary,0f,1,p.RenewalPendingSeason);
            if (invalid != null) return invalid;
            int season = p.RenewalPendingSeason;
            var quote = RenewalQuote(p, negotiation, batch);
            if (!MeetsRenewalQuote(p, salary, bonus, quote, terms))
            {
                if (quote.Rejections < 3) SalaryNegotiations.Record(p, date, salary, quote, "거절", bonus, RenewalOfferValue(p, salary, bonus, terms));
                return CounterOffer(p, RenewalQuote(p, negotiation, batch));
            }
            if (p.IsForeignPlayer && !_finance.TrySpend(bonus, date, BudgetCategory.Recruitment, "외국인 재계약금 · " + p.Name))
                return "계약금을 즉시 지급할 현금이 부족합니다.";
            SalaryNegotiations.Record(p, date, salary, quote, "합의", bonus, RenewalOfferValue(p, salary, bonus, terms));
            bool wasUnsigned = p.ContractYears <= 0;
            FinishRenewal(p, salary, date, bonus);
            if(terms!=null) { ContractRules.Apply(p,terms,season,1,0f); History.Last().Detail += " · " + ContractRules.TermsText(terms); }
            // Domestic renewals restore eligibility just like foreign renewals.
            if (reviewRoster && (wasUnsigned || p.IsForeignPlayer)) ReviewOwn(date);
            return null;
        }

        // Selected batch contracts use the same individual offer/eligibility rules.
        // A preview does not submit an offer or spend money; bonuses are checked
        // cumulatively across the selection.
        public List<(PlayerData Player,float SalaryEok,float BonusEok,string BlockReason)> PreviewSelectedRenewals(
            DateTime date,IEnumerable<PlayerData> selected,int negotiation)
        {
            var plan=new List<(PlayerData Player,float SalaryEok,float BonusEok,string BlockReason)>();
            var batch=new Dictionary<LeagueSeason,LeagueAnalytics>();
            float remainingCash=_finance.CashEok;
            foreach(var p in (selected??Enumerable.Empty<PlayerData>()).Where(p=>p!=null).Distinct())
            {
                if(!Owns(p)||p.Retired||p.RenewalPendingSeason<=0)
                { plan.Add((p,0f,0f,"현재 재계약 대상이 아닙니다."));continue; }
                var quote=RenewalQuote(p,negotiation,batch);
                float salary=quote.Rejections>0?quote.CounterEok:quote.AskingEok;
                float bonus=p.IsForeignPlayer?(quote.Rejections>0?quote.CounterBonusEok:quote.AskingBonusEok):0f;
                string reason=RenewalInputProblem(p,salary,bonus,date) ??
                    ContractRules.Validate(p,null,salary,0f,1,p.RenewalPendingSeason);
                if(reason==null&&!MeetsRenewalQuote(p,salary,bonus,quote,null))reason=CounterOffer(p,quote);
                if(reason==null&&bonus>0f&&(float.IsNaN(remainingCash)||float.IsInfinity(remainingCash)||remainingCash+.0001f<bonus))
                    reason="선택한 선수의 계약금 합계에 필요한 현금이 부족합니다.";
                plan.Add((p,salary,bonus,reason));
                if(reason==null)remainingCash-=bonus;
            }
            return plan;
        }

        public int RenewSelected(DateTime date,IEnumerable<PlayerData> selected,int negotiation,
            IEnumerable<(PlayerData Player,float SalaryEok,float BonusEok,string BlockReason)> confirmed,out List<string> failures)
        {
            failures=new List<string>();
            var approved=PreviewSelectedRenewals(date,selected,negotiation).Where(x=>x.BlockReason==null).ToList();
            if(confirmed==null||!approved.SequenceEqual(confirmed))
            { failures.Add("계약 대상 또는 금액이 변경되었습니다. 다시 확인해 주세요.");return 0; }
            var batch=new Dictionary<LeagueSeason,LeagueAnalytics>();
            int count=0;bool review=false;
            foreach(var x in approved)
            {
                bool restore=x.Player.ContractYears<=0||x.Player.IsForeignPlayer;
                string error=RenewCore(x.Player,x.SalaryEok,x.BonusEok,negotiation,date,null,batch,false);
                if(error!=null){failures.Add(x.Player.Name+" · "+error);continue;}
                count++;review|=restore;
            }
            if(review)ReviewOwn(date);
            return count;
        }

        public int AutoRenewAll(DateTime date)
        {
            var pending = Players(_own).Where(p => !p.IsForeignPlayer && p.RenewalPendingSeason > 0 && p.RenewalPendingSeason <= date.Year + (date.Month == 12 ? 1 : 0)).ToList();
            bool restoredEligibility = pending.Any(p => p.ContractYears <= 0);
            int negotiation = _staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50;
            var batch = new Dictionary<LeagueSeason, LeagueAnalytics>();
            foreach (var p in pending)
            {
                var quote = RenewalQuote(p, negotiation, batch);
                SalaryNegotiations.Record(p, date, quote.CounterEok, quote, "단장 일임");
                FinishRenewal(p, quote.CounterEok, date);
            }
            if (restoredEligibility) ReviewOwn(date);
            return pending.Count;
        }

        // Old saves represented an unsigned player as a one-year contract.
        // Initial domestic salary arbitration is the sole existing signed-contract exception.
        public void NormalizeLegacyRenewals(DateTime date)
        {
            foreach (var p in Players(_own).Where(p => p.RenewalPendingSeason > 0 &&
                (p.IsForeignPlayer || date.Year > LeagueEconomy.BaseYear || date.Month == 12)).ToList())
            {
                if (p.ContractYears > 0) CloseExpiredContract(p, true, p.RenewalPendingSeason);
                if (_own.FirstTeam.Remove(p) && !_own.SecondTeam.Contains(p)) _own.SecondTeam.Add(p);
            }
            ExpireUnsignedForeign(date);
        }

        public string DeclineForeignRenewal(PlayerData p, DateTime date)
        {
            if (!Owns(p) || !p.IsForeignPlayer || p.RenewalPendingSeason <= 0)
                return "외국인 재계약 대기 선수가 아닙니다.";
            _own.FirstTeam.Remove(p);
            _own.SecondTeam.Remove(p);
            p.ContractYears = 0;
            p.RenewalPendingSeason = 0;
            p.FAAnnualOptionEok = 0f;
            p.AnnualSigningBonusEok = 0f;
            p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 재계약 포기";
            History.Add(new RosterActionRecord { Date = date, Title = p.Name + " 외국인 계약 종료", Detail = "미계약 · 추가 정산 없음 · 외국인 슬롯 해제" });
            return null;
        }

        public int ExpireUnsignedForeign(DateTime date)
        {
            if (date.Date <= FAMarket.DeadlineDate(date.Year) || date.Month == 12) return 0;
            var pending = Players(_own).Where(p => p.IsForeignPlayer && p.RenewalPendingSeason > 0 && p.RenewalPendingSeason <= date.Year).ToList();
            foreach (var p in pending) DeclineForeignRenewal(p, date);
            return pending.Count;
        }

        public float ReleaseCost(PlayerData p, DateTime date)
        {
            if (p.ContractYears <= 0 || p.RenewalPendingSeason > 0) return 0f;
            float fraction = p.DraftEntrySeason > date.Year || date.Month == 12 ? 1f :
                Math.Max(0, 13 - date.Month) / 12f;
            return RoundMoney(p.SalaryEok * (Math.Max(0, p.ContractYears - 1) + fraction));
        }

        public string CanRelease(PlayerData p, DateTime date)
            => CanReleaseFrom(p, date, Players(_own), false);

        private string CanReleaseFrom(PlayerData p, DateTime date, IEnumerable<PlayerData> roster, bool bulk)
        {
            if (!Owns(p)) return "현재 소속 선수가 아닙니다.";
            if (p.PostingNegotiation) return "해외 계약 협상 중에는 방출할 수 없습니다.";
            if (!bulk && p.IsForeignPlayer && p.RenewalPendingSeason > 0) return null;
            if (MilitaryRules.IsServing(p, date) || p.FACompensationReserved) return "군 복무 또는 FA 보상 대기 선수는 방출할 수 없습니다.";
            if (bulk && p.DraftEntrySeason > date.Year) return "입단 대기 선수는 일괄 방출 대상이 아닙니다.";
            var remaining = roster.Where(x => x != p).ToList();
            if (remaining.Count < 35 || remaining.Count(x => x.IsPitcher) < 15 || remaining.Count(x => !x.IsPitcher) < 15)
                return "최소 선수 인원 유지 (총 35명, 투수·야수 각 15명)";
            float cost = ReleaseCost(p, date);
            if (cost > 0f && _finance.CashEok + 0.0001f < cost) return "잔여 보장연봉을 지불할 현금이 부족합니다.";
            return null;
        }

        // An arbitration-pending player can still have an active one-year deal.
        // Only actually unsigned players are eligible. Preview cumulative cuts
        // against a temporary roster so a series of individually valid cuts
        // cannot bypass the roster floor.
        public List<(PlayerData Player, string BlockReason)> PreviewUnsignedReleases(DateTime date)
        {
            var remaining = Players(_own).Distinct().ToList();
            var candidates = remaining.Where(p => !p.Retired && p.ContractYears <= 0)
                .OrderBy(p => _own.FirstTeam.Contains(p) ? 1 : 0)
                .ThenBy(Ability).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
            var plan = new List<(PlayerData Player, string BlockReason)>();
            foreach (var p in candidates)
            {
                string reason = CanReleaseFrom(p, date, remaining, true);
                plan.Add((p, reason));
                if (reason == null) remaining.Remove(p);
            }
            return plan;
        }

        public int ReleaseUnsigned(DateTime date, IEnumerable<PlayerData> confirmed)
        {
            var approved = PreviewUnsignedReleases(date).Where(x => x.BlockReason == null).Select(x => x.Player).ToList();
            if (confirmed == null || !new HashSet<PlayerData>(confirmed).SetEquals(approved)) return 0;
            foreach (var p in approved) ReleaseCore(p, date);
            if (approved.Count > 0) ReviewOwn(date);
            return approved.Count;
        }

        // Unlike the existing unsigned-only shortcut, an explicit selection can
        // include active contracts. Enforce the same cumulative roster floor and
        // the combined remaining guaranteed salary before any release is made.
        public List<(PlayerData Player,float CostEok,string BlockReason)> PreviewSelectedReleases(
            DateTime date,IEnumerable<PlayerData> selected)
        {
            var remaining=Players(_own).Distinct().ToList();
            float remainingCash=_finance.CashEok;
            var plan=new List<(PlayerData Player,float CostEok,string BlockReason)>();
            foreach(var p in (selected??Enumerable.Empty<PlayerData>()).Where(p=>p!=null).Distinct())
            {
                float cost=Owns(p)?ReleaseCost(p,date):0f;
                string reason=p.Retired?"은퇴 선수입니다.":CanReleaseFrom(p,date,remaining,true);
                if(reason==null&&(float.IsNaN(cost)||float.IsInfinity(cost)||cost<0f))
                    reason="정산 금액이 유효하지 않습니다.";
                if(reason==null&&cost>0f&&(float.IsNaN(remainingCash)||float.IsInfinity(remainingCash)||remainingCash+.0001f<cost))
                    reason="선택한 선수의 정산금 합계에 필요한 현금이 부족합니다.";
                plan.Add((p,cost,reason));
                if(reason==null){remaining.Remove(p);remainingCash-=cost;}
            }
            return plan;
        }

        public int ReleaseSelected(DateTime date,IEnumerable<PlayerData> selected,
            IEnumerable<(PlayerData Player,float CostEok,string BlockReason)> confirmed)
        {
            var approved=PreviewSelectedReleases(date,selected).Where(x=>x.BlockReason==null).ToList();
            if(confirmed==null||!approved.SequenceEqual(confirmed))return 0;
            foreach(var x in approved)ReleaseCore(x.Player,date);
            if(approved.Count>0)ReviewOwn(date);
            return approved.Count;
        }

        public string Release(PlayerData p, DateTime date)
        {
            string problem = CanRelease(p, date);
            if (problem != null) return problem;
            // Foreign renewal refusal historically does not recompose the roster.
            if (p.IsForeignPlayer && p.RenewalPendingSeason > 0) return DeclineForeignRenewal(p, date);
            ReleaseCore(p, date);
            ReviewOwn(date);
            return null;
        }

        private void ReleaseCore(PlayerData p, DateTime date)
        {
            if (p.IsForeignPlayer && p.RenewalPendingSeason > 0)
            {
                DeclineForeignRenewal(p, date);
                return;
            }
            float cost = ReleaseCost(p, date);
            float lastSalary = p.SalaryEok;
            _finance.CashEok -= cost;
            _finance.Budget.Record(date, BudgetCategory.PlayerPayroll, cost, "선수 방출 보상금 · " + p.Name);
            ForeignPlayerMarket.RecordRelease(_own, p, date);
            _own.FirstTeam.Remove(p);
            _own.SecondTeam.Remove(p);
            p.ContractYears = 0;
            p.RenewalPendingSeason = 0;
            p.FAAnnualOptionEok = 0f;
            p.AnnualSigningBonusEok = 0f;
            p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 구단 방출";
            if (!p.IsForeignPlayer) _tryouts.RegisterReleased(p, lastSalary, date.Year);
            History.Add(new RosterActionRecord { Date = date, Title = p.Name + " 방출",
                Detail = "계약 정산 " + cost.ToString("0.00") + "억 / " + (p.IsForeignPlayer ? "외국인 계약 종료" : "트라이아웃 시장 이동") });
        }
    }
}



