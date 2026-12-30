using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum InjuryOrigin { Training, Game, FuturesGame }
    public enum InjurySeverity { Mild, Moderate, Major }
    public enum RehabPlan { Standard, Protection, Intensive }

    public sealed class InjuryEpisode
    {
        public PlayerData Player;
        public int ClubIdAtInjury;
        public string Diagnosis;
        public InjuryOrigin Origin;
        public InjurySeverity Severity;
        public bool WasFirstTeam, Recurrence;
        public DateTime Start;
        public DateTime ExpectedMedicalReturn;
        public DateTime? MedicalReturn;
        public DateTime? ILStart, ILEnd; // exclusive end; 최대 30일 등록 인정
        public float OriginalWork, RemainingWork;
        public RehabPlan Plan = RehabPlan.Standard;
        public DateTime ExpectedReturn => ILEnd.HasValue && ILEnd.Value > ExpectedMedicalReturn ? ILEnd.Value : ExpectedMedicalReturn;
        public DateTime? ActualReturn
        {
            get
            {
                if (!MedicalReturn.HasValue) return null;
                return ILEnd.HasValue && ILEnd.Value > MedicalReturn.Value ? ILEnd.Value : MedicalReturn.Value;
            }
        }
        public bool Unavailable(DateTime date) => date >= Start && (!ActualReturn.HasValue || date < ActualReturn.Value);
        public bool OnInjuredList(DateTime date) => ILStart.HasValue && ILEnd.HasValue && date >= ILStart.Value && date < ILEnd.Value;
        public bool NeedsRehab(DateTime date) => date >= Start && (!MedicalReturn.HasValue || date < MedicalReturn.Value);
        public float Progress => OriginalWork <= 0f ? 1f : Math.Max(0f, Math.Min(1f, 1f - RemainingWork / OriginalWork));
        public int ListDays => ILStart.HasValue && ILEnd.HasValue ? (ILEnd.Value - ILStart.Value).Days : 0;
    }

    // 오리지널 경영 게임의 가상 부상·재활 모델. 수치/기간은 의료 지침이 아니다.
    public sealed class InjuryData
    {
        public readonly List<InjuryEpisode> History = new();
        private readonly Dictionary<PlayerData, List<InjuryEpisode>> _byPlayer = new();
        private readonly List<LeagueClub> _clubs;
        private readonly RosterManagement _roster;
        private readonly StaffData _staff;
        private readonly FacilityData _facilities;
        private readonly GameRandom _random = new GameRandom(17032027);
        // 다음으로 처리할 날짜. 날짜 D의 경기 직전에 D의 훈련/등록을 한 번 처리한다.
        public DateTime Cursor { get; private set; }
        public InjuryData(LeagueSimulation league, RosterManagement roster, StaffData staff, FacilityData facilities, DateTime start)
        {
            _clubs = league.Clubs; _roster = roster; _staff = staff; _facilities = facilities; Cursor = start.Date;
        }

        public static string SeverityLabel(InjurySeverity s) => s == InjurySeverity.Mild ? "경증" : s == InjurySeverity.Moderate ? "중등도" : "중증";
        public static string PlanLabel(RehabPlan p) => p == RehabPlan.Protection ? "보호 중심" : p == RehabPlan.Intensive ? "집중 재활" : "표준 재활";
        public static string OriginLabel(InjuryOrigin o) => o == InjuryOrigin.FuturesGame ? "퓨처스 경기" : o == InjuryOrigin.Game ? "1군 경기" : "훈련";
        public static bool RegularSeason(DateTime day) => day >= new DateTime(day.Year, 3, 25) && day < new DateTime(day.Year, 10, 1);
        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));

        public IReadOnlyList<InjuryEpisode> PlayerHistory(PlayerData p)
            => _byPlayer.TryGetValue(p, out var entries) ? (IReadOnlyList<InjuryEpisode>)entries : Array.Empty<InjuryEpisode>();

        public InjuryEpisode LastAt(PlayerData player, DateTime day)
        {
            if (!_byPlayer.TryGetValue(player, out var items)) return null;
            for (int i = items.Count - 1; i >= 0; i--) if (items[i].Start <= day) return items[i];
            return null;
        }
        public InjuryEpisode Active(PlayerData player, DateTime day)
        {
            var item = LastAt(player, day);
            return item != null && item.Unavailable(day) ? item : null;
        }
        public bool IsUnavailable(PlayerData player, DateTime day) => Active(player, day) != null;
        public int CurrentClubId(PlayerData p)
        {
            foreach (var club in _clubs)
                if (club.Roster.FirstTeam.Contains(p) || club.Roster.SecondTeam.Contains(p)) return club.Id;
            return -1;
        }
        public IEnumerable<InjuryEpisode> OwnActive(DateTime day)
            => History.Where(e => e.Unavailable(day) && CurrentClubId(e.Player) == 0);
        public string Status(PlayerData player, DateTime day)
        {
            var e = Active(player, day);
            if (e == null) return "출전 가능";
            if (!e.NeedsRehab(day)) return "복귀 대기";
            return e.OnInjuredList(day) ? "부상자 명단" : "치료·재활";
        }
        public int HealthyDays(PlayerData player, DateTime from, DateTime to)
        {
            int days = Math.Max(0, (to.Date - from.Date).Days);
            if (!_byPlayer.ContainsKey(player)) return days;
            for (DateTime day = from.Date; day < to.Date; day = day.AddDays(1))
                if (IsUnavailable(player, day)) days--;
            return Math.Max(0, days);
        }

        private float MedicalRating(int clubId)
            => clubId == 0 ? _staff.GetByRole(StaffRole.MedicalDirector)?.Medical ?? 45 : clubId < 0 ? 50 : 65;
        private float MedicalLevel(int clubId, DateTime day) => 1f + (_facilities?.EffectiveLevelBonus(FacilityKind.Medical, day, clubId) ?? 0f);
        private float Rate(InjuryEpisode item, int clubId, DateTime day)
        {
            var support=_facilities?.SupportAt(day,clubId)??default;
            float plan = item.Plan == RehabPlan.Protection ? 0.88f : item.Plan == RehabPlan.Intensive ? 1.16f : 1f;
            return Clamp((0.80f + item.Player.Recovery * 0.0025f + (MedicalRating(clubId) - 50f) * 0.0035f
                + (MedicalLevel(clubId, day) - 1) * 0.065f) * plan *
                PlayerAging.RehabRateMultiplier(item.Player, PlayerAging.Burden(item.Player, this, day)) * (1f+support.RehabSpeed), 0.65f, 1.65f+Math.Min(.15f,support.RehabSpeed));
        }
        private void UpdateEstimate(InjuryEpisode item, int clubId, DateTime day)
        {
            if (item.MedicalReturn.HasValue) { item.ExpectedMedicalReturn = item.MedicalReturn.Value; return; }
            int remaining = Math.Max(1, (int)Math.Ceiling(item.RemainingWork / Rate(item, clubId, day)));
            item.ExpectedMedicalReturn = day.AddDays(remaining);
        }
        public bool TrySetPlan(PlayerData player, RehabPlan plan, DateTime day, out string reason)
        {
            reason = "";
            if (day.Date != Cursor || CurrentClubId(player) != 0) { reason = "현재 우리 구단의 재활 선수만 변경할 수 있습니다."; return false; }
            if (!Enum.IsDefined(typeof(RehabPlan), plan)) { reason = "유효하지 않은 방침입니다."; return false; }
            var e = Active(player, day);
            if (e == null || e.MedicalReturn.HasValue) { reason = "치료가 끝났거나 진행 중인 부상이 없습니다."; return false; }
            e.Plan = plan; UpdateEstimate(e, 0, day); return true;
        }
        private float RecentReturnRisk(PlayerData p, DateTime day)
        {
            var previous = LastAt(p, day);
            if (previous == null || !previous.ActualReturn.HasValue || day < previous.ActualReturn.Value) return 1f;
            int days = (day - previous.ActualReturn.Value).Days;
            if (days >= 60) return 1f;
            float risk = previous.Plan == RehabPlan.Intensive ? 0.75f : previous.Plan == RehabPlan.Protection ? 0.20f : 0.40f;
            return 1f + risk * (60f - days) / 60f;
        }
        public string RecurrenceRiskLabel(PlayerData p, DateTime day)
        {
            var e = Active(p, day);
            if (e != null) return e.Plan == RehabPlan.Intensive ? "높음" : e.Plan == RehabPlan.Protection ? "낮음" : "보통";
            float risk = RecentReturnRisk(p, day);
            return risk >= 1.35f ? "높음" : risk > 1.05f ? "주의" : "기본";
        }

        // The base is per actual exposure (training day, PA/innings, or pitch workload).
        // Fatigue adds a nonlinear penalty, so resting a tired starter/regular matters.
        public static float PhysicalRiskMultiplier(PlayerData p)
        {
            float fatigue = Clamp(p.TrainingFatigue, 0f, 100f) / 100f;
            float durability = Clamp(1.55f - p.Durability * .009f, .65f, 1.35f);
            float age = 1f + Math.Max(0, p.Age - 29) * .028f + Math.Max(0, p.Age - 35) * .035f;
            return durability * ( .86f + .32f * fatigue + 1.55f * fatigue * fatigue) * age;
        }

        public static float BatterExposure(int pa, int fieldingOuts, bool pinchRunner)
            => .00265f * Clamp(pa * .145f + fieldingOuts * .018f + (pinchRunner ? .12f : 0f), .12f, 1.50f);

        public static float PitcherExposure(PlayerData p, int pitches, float recentWear)
        {
            float comfortable = p.PrimaryPosition == "SP" ? 72f + p.Stamina * .36f : 15f + p.Stamina * .24f;
            float overload = Math.Max(0f, (pitches - comfortable) / Math.Max(20f, comfortable));
            return .00325f * Clamp(pitches / 55f, .10f, 2.25f) *
                (1f + Clamp(overload * 1.45f, 0f, 1.35f) + Clamp(recentWear / 95f, 0f, 1.05f));
        }

        private float Risk(PlayerData p, int clubId, DateTime day, float baseline)
        {
            float medical = Clamp(1.04f - (MedicalRating(clubId) - 45f) * .003f - (MedicalLevel(clubId, day) - 1) * .045f, .65f, 1.1f);
            var support=_facilities?.SupportAt(day,clubId)??default;
            float recent=1f+(RecentReturnRisk(p,day)-1f)*(1f-support.RecurrenceReduction);
            return Clamp(baseline * PhysicalRiskMultiplier(p) * medical * (1f-support.InjuryReduction) * recent *
                PlayerAging.InjuryRiskMultiplier(PlayerAging.Burden(p, this, day)) * PlayerSkillRules.InjuryMultiplier(p), 0f, .055f);
        }

        private InjuryEpisode MaybeInjure(PlayerData player, LeagueClub club, DateTime day, InjuryOrigin origin, bool firstTeam, float baseline)
        {
            if (player.Retired || IsUnavailable(player, day) || player.ContractYears <= 0 || player.DraftEntrySeason > day.Year ||
                MilitaryRules.IsServing(player, day) || PlayerLifeEvents.IsSuspended(player, day)) return null;
            if (_random.NextDouble() >= Risk(player, club.Id, day, baseline)) return null;
            var previous = LastAt(player, day);
            bool recent = previous != null && previous.ActualReturn.HasValue && (day - previous.ActualReturn.Value).Days < 60;
            float recurrenceReduction=_facilities?.SupportAt(day,club.Id).RecurrenceReduction??0f;
            bool recurrence = recent && _random.NextDouble() < (previous.Plan == RehabPlan.Intensive ? 0.56f : previous.Plan == RehabPlan.Protection ? 0.18f : 0.34f)*(1f-recurrenceReduction);
            string[] diagnoses = player.IsPitcher
                ? new[] { "어깨 부상", "팔꿈치 부상", "허리 부상", "손가락 부상", "허벅지 부상" }
                : new[] { "허벅지 부상", "손목 부상", "발목 부상", "어깨 부상", "허리 부상", "무릎 부상" };
            string diagnosis = recurrence ? previous.Diagnosis : diagnoses[_random.Next(diagnoses.Length)];
            double severityRoll = _random.NextDouble() + (recurrence ? .065 : 0) +
                Math.Max(0f, player.TrainingFatigue - 65f) * .0008 + (player.IsPitcher ? .015 : 0);
            InjurySeverity severity = severityRoll < .70 ? InjurySeverity.Mild : severityRoll < .955 ? InjurySeverity.Moderate : InjurySeverity.Major;
            float work;
            if (severity == InjurySeverity.Mild) work = _random.Next(2, 10);
            else if (severity == InjurySeverity.Moderate) work = _random.Next(12, 36);
            else
            {
                // Rare season-ending injuries, rather than all major injuries having the same duration.
                bool seasonEnding = _random.NextDouble() < (player.IsPitcher ? .14 : .08);
                work = seasonEnding ? _random.Next(180, 331) : _random.Next(45, 151);
                if (seasonEnding && !recurrence)
                    diagnosis = player.IsPitcher ? (_random.Next(2) == 0 ? "팔꿈치 인대 중상" : "어깨 중상") :
                        (_random.Next(2) == 0 ? "무릎 인대 중상" : "손목·손 골절");
            }
            if (recurrence) work *= 1.16f;
            var item = new InjuryEpisode { Player = player, ClubIdAtInjury = club.Id, Diagnosis = diagnosis,
                Start = day, Origin = origin, Severity = severity, WasFirstTeam = firstTeam, Recurrence = recurrence,
                OriginalWork = work, RemainingWork = work };
            DateTime rehabStart = origin != InjuryOrigin.Training ? day.AddDays(1) : day;
            UpdateEstimate(item, club.Id, rehabStart);
            // 정규시즌 1군 선수의 등록 인정 기간. 관리자 AI가 예상 치료 기간에 맞춰 자동 선택.
            if (firstTeam && RegularSeason(day))
            {
                int days = (item.ExpectedMedicalReturn - rehabStart).Days;
                // Day-to-day injuries need not trigger a mandatory ten-day list stay.
                if (days >= 6)
                {
                    item.ILStart = rehabStart;
                    item.ILEnd = rehabStart.AddDays(days <= 10 ? 10 : days <= 15 ? 15 : 30);
                }
            }
            History.Add(item);
            if (!_byPlayer.TryGetValue(player, out var items)) { items = new List<InjuryEpisode>(); _byPlayer[player] = items; }
            items.Add(item);
            player.LatestTrainingReport = "부상 치료 시작";
            return item;
        }

        public void AdvanceTo(DateTime until)
        {
            until = until.Date;
            while (Cursor < until)
            {
                ProcessDay(Cursor);
                Cursor = Cursor.AddDays(1);
            }
            if (until == Cursor)
                foreach (var item in History.Where(e => !e.Player.Retired && !e.MedicalReturn.HasValue))
                    UpdateEstimate(item, CurrentClubId(item.Player), Cursor);
        }
        private void ProcessDay(DateTime day)
        {
            // 복귀 예정 선수를 감독이 재평가한다. 단순 복귀가 자동 1군 고정은 아니다.
            var returnees = new HashSet<int>(History.Where(e => !e.Player.Retired && e.ActualReturn.HasValue && e.ActualReturn.Value == day)
                .Select(e => CurrentClubId(e.Player)).Where(id => id >= 0));
            foreach (var club in _clubs)
            {
                if (returnees.Contains(club.Id) || club.Roster.FirstTeam.Any(p => IsUnavailable(p, day) || MilitaryRules.IsServing(p, day) || PlayerLifeEvents.IsSuspended(p,day)) ||
                    club.Roster.SecondTeam.Any(p => (p.MilitaryReturn != default && p.MilitaryReturn.Date == day) || p.Life?.SuspensionEnd == day) ||
                    club.Roster.FirstTeam.Count > RosterManagement.FirstTeamLimit(day) ||
                    (day.Month == 8 && day.Day == 25))
                    _roster.ReviewMedicalRoster(club, day);

                var first = new HashSet<PlayerData>(club.Roster.FirstTeam);
                var players = RosterManagement.Players(club.Roster).Distinct().ToList();
                float seasonLoad = day.Month == 2 || day.Month == 3 ? 1.25f : day.Month >= 11 || day.Month == 1 ? 0.38f : 1f;
                float policyLoad = club.Id == 0 && _roster.Policy == DevelopmentPolicy.Recovery ? 0.75f :
                    club.Id == 0 && _roster.Policy == DevelopmentPolicy.Youth ? 1.08f : 1f;
                bool rosterChanged = false;
                float recoveryFacility=(MedicalLevel(club.Id,day)-1)*.025f+(_facilities?.SupportAt(day,club.Id).DailyRecovery??0f);
                foreach (var player in players)
                {
                    if (MilitaryRules.IsServing(player, day)) continue;
                    if (!IsUnavailable(player, day))
                    {
                        // Rest applies to actual players day by day, not just the roster's monthly label.
                        float recovery = .33f + player.Recovery * .005f + recoveryFacility;
                        player.TrainingFatigue = Math.Max(0f,player.TrainingFatigue-recovery);
                    }
                    bool firstTeam = first.Contains(player);
                    float baseline = (firstTeam ? .00040f : .00056f) * seasonLoad * policyLoad;
                    var item = MaybeInjure(player, club, day, InjuryOrigin.Training, firstTeam, baseline);
                    rosterChanged |= item != null && firstTeam;
                }
                if (rosterChanged) _roster.ReviewMedicalRoster(club, day);
                if (RegularSeason(day)) CreditRegistration(club, day);
            }

            // 실제 회복일은 하루 재활이 끝난 다음 날. 당일 경기는 아직 출전할 수 없다.
            foreach (var injury in History.Where(e => !e.Player.Retired && !e.MedicalReturn.HasValue && e.Start <= day).ToList())
            {
                int clubId = CurrentClubId(injury.Player);
                injury.RemainingWork = Math.Max(0f, injury.RemainingWork - Rate(injury, clubId, day));
                injury.Player.TrainingFatigue = Math.Max(0f, injury.Player.TrainingFatigue - 0.32f - (MedicalLevel(clubId, day) - 1) * 0.05f);
                if (injury.RemainingWork <= 0.0001f)
                {
                    injury.MedicalReturn = day.AddDays(1);
                    injury.ExpectedMedicalReturn = injury.MedicalReturn.Value;
                    injury.Player.LatestTrainingReport = "재활 종료 · 감독 복귀 검토";
                }
                else UpdateEstimate(injury, clubId, day.AddDays(1));
            }
        }

        private void CreditRegistration(LeagueClub club, DateTime day)
        {
            var players = new HashSet<PlayerData>(club.Roster.FirstTeam.Where(p => !IsUnavailable(p, day)));
            // 명단 기간 중에는 1군 슬롯을 사용하지 않으나 등록일수는 인정. 중복 일수는 HashSet 제거.
            foreach (var item in History.Where(i => i.ClubIdAtInjury == club.Id && i.OnInjuredList(day)))
                if (club.Roster.FirstTeam.Contains(item.Player) || club.Roster.SecondTeam.Contains(item.Player)) players.Add(item.Player);
            foreach (var p in players)
            {
                if (p.IsForeignPlayer || MilitaryRules.IsServing(p, day) || PlayerLifeEvents.IsSuspended(p,day) || p.DraftEntrySeason > day.Year || p.ContractYears <= 0) continue;
                if (p.RegistrationSeason != day.Year) { p.RegistrationSeason = day.Year; p.RegistrationDays = 0; }
                p.RegistrationDays++;
            }
        }
        public void RecordGame(BallGame game, LeagueSimulation league = null)
        {
            if (game.Forfeit) return;
            // 해당 경기의 기록은 보존한다. 경기 중 노출을 바탕으로 종료 시 부상을 확정하고 다음 경기에서 제외.
            void RecordTeam(LeagueClub club, List<BattingLine> bats, List<PitchingLine> arms)
            {
                var first = new HashSet<PlayerData>(club.Roster.FirstTeam);
                bool rosterChanged = false;
                foreach (var bat in bats.Where(b => b.PA > 0 || b.FieldingOuts > 0 || b.EntryRole == "대주자"))
                {
                    bool runner = bat.EntryRole == "대주자";
                    bat.Player.TrainingFatigue = Clamp(bat.Player.TrainingFatigue + bat.PA*.18f + bat.FieldingOuts*.024f + (runner? .22f:0f),0f,100f);
                    float baseline = BatterExposure(bat.PA, bat.FieldingOuts, runner);
                    var e = MaybeInjure(bat.Player, club, game.Date, game.IsFutures ? InjuryOrigin.FuturesGame : InjuryOrigin.Game, first.Contains(bat.Player), baseline);
                    if (e != null) { game.Injuries.Add(e); rosterChanged |= e.WasFirstTeam; }
                }
                foreach (var arm in arms.Where(p => p.Pitches > 0))
                {
                    float wear = league?.Wear(arm.Player, game.Date) ?? 0f;
                    arm.Player.TrainingFatigue = Clamp(arm.Player.TrainingFatigue + arm.Pitches*.035f*(1f+Math.Min(.35f,wear*.003f)),0f,100f);
                    float baseline = PitcherExposure(arm.Player, arm.Pitches, wear);
                    var e = MaybeInjure(arm.Player, club, game.Date, game.IsFutures ? InjuryOrigin.FuturesGame : InjuryOrigin.Game, first.Contains(arm.Player), baseline);
                    if (e != null) { game.Injuries.Add(e); rosterChanged |= e.WasFirstTeam; }
                }
                if (rosterChanged) _roster.ReviewMedicalRoster(club, game.Date);
            }
            RecordTeam(game.Away, game.AwayBatters, game.AwayPitchers);
            RecordTeam(game.Home, game.HomeBatters, game.HomePitchers);
        }
    }
}
