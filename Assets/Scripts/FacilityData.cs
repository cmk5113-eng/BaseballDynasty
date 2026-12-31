using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum FacilityKind { Stadium, Training, Academy, Medical, Scouting, Analytics }

    public enum FacilityMaintenancePolicy { Standard, Economy, Enhanced }

    public sealed class FacilityPolicyChange
    {
        public DateTime Date;
        public FacilityMaintenancePolicy Policy;
    }
    public sealed class RivalFacilityPlan
    {
        public int ClubId;
        public int LastDecisionYear;
        public List<FacilityProject> Projects = new();
    }
    public sealed class FacilityManagement
    {
        public DateTime TrackingSince;
        public List<FacilityPolicyChange> Policies = new();
        public List<RivalFacilityPlan> Rivals = new();
        public StadiumBusinessData StadiumBusiness = new();
        public FacilityManagement() { }
        public FacilityManagement(DateTime date) { TrackingSince = date.Date; }
    }

    public sealed class FacilityDefinition
    {
        public FacilityKind Kind;
        public string Name, Description;
        // Index 0 means Lv. 1. Incremental construction cost/duration: Lv. 1 -> 2 etc.
        public readonly float[] Costs;
        public readonly int[] Days;
        public readonly float[] Maintenance;
        public FacilityDefinition(FacilityKind kind, string name, string description, float[] costs, int[] days, float[] maintenance)
        {
            Kind = kind; Name = name; Description = description;
            Costs = costs; Days = days; Maintenance = maintenance;
        }
    }

    public sealed class FacilityProject
    {
        public FacilityKind Kind;
        public int FromLevel, TargetLevel;
        public DateTime Start, Finish;
        public float CostEok;
        public bool Active(DateTime date) => date >= Start && date < Finish;
        public bool Complete(DateTime date) => date >= Finish;
        public float Progress(DateTime date)
        {
            double duration = (Finish - Start).TotalDays;
            return (float)Math.Max(0d, Math.Min(1d, (date - Start).TotalDays / Math.Max(1d, duration)));
        }
    }

    public sealed class FacilityQuote
    {
        public FacilityKind Kind;
        public int TargetLevel, BuildDays;
        public float CostEok, ExtraMonthlyEok;
    }

    public sealed class VenueProject
    {
        public string City, Name;
        public DateTime Start, Finish;
        public int Seats;
        public float CostEok, MaintenanceEok;
        public bool Relocation;
    }

    public sealed class FacilityData
    {
        public const int MaxLevel = 8;
        public const float UpgradeCostGrowth = 1.85f;
        public const int MaxConcurrentProjects = 2;
        private static readonly int[] StadiumSeats = { 24000, 27000, 31000, 35000, 40000, 45000, 51000, 58000 };
        private readonly FinanceData _finance;
        public int BaseStadiumSeats = 24000;
        public string BaseStadiumCity;
        public DateTime CurrentDate { get; private set; }
        public readonly List<FacilityProject> Projects = new();
        public List<VenueProject> Venues = new();
        public FacilityManagement Management;
        public StadiumBusinessData StadiumBusiness => Management.StadiumBusiness;
        // Keep the historical serialized field name/type; old catalogs are refreshed on load.
        public FacilityDefinition[] Definitions = CreateDefinitions();
        public void RefreshDefinitions() => Definitions = CreateDefinitions();
        private static FacilityDefinition[] CreateDefinitions() => new[]
        {
            Define(FacilityKind.Stadium,"홈구장","관중 수용 규모와 홈경기 매출 기회 확대",25f,.16f,new[]{60,90,120,180,240,330,420}),
            Define(FacilityKind.Training,"훈련센터","1·2군 훈련 효율 개선 (2군 우대)",8f,.10f,new[]{45,60,90,120,180,240,300}),
            Define(FacilityKind.Academy,"유소년 아카데미","23세 이하 계약 선수 육성 지원",6f,.08f,new[]{45,60,90,120,180,240,300}),
            Define(FacilityKind.Medical,"메디컬센터","선수 피로 회복, 부상 예방 및 재활 효율 개선",7f,.10f,new[]{45,60,90,120,180,240,300}),
            Define(FacilityKind.Scouting,"스카우팅센터","드래프트 평가 정확도 및 관찰비 개선",5f,.06f,new[]{30,45,60,90,135,180,240}),
            Define(FacilityKind.Analytics,"전력분석센터","상대 분석 및 경기 준비·선수 평가 지원",6f,.08f,new[]{30,45,60,90,135,180,240})
        };
        private static FacilityDefinition Define(FacilityKind kind,string name,string description,float baseCost,float baseMonthly,int[] days)
        {
            var costs=new float[MaxLevel-1];var upkeep=new float[MaxLevel];
            for(int i=0;i<costs.Length;i++)
            {
                costs[i]=(float)Math.Round(baseCost*Math.Pow(UpgradeCostGrowth,i),1);
                upkeep[i+1]=upkeep[i]+baseMonthly*(float)Math.Pow(1.55,i);
            }
            return new FacilityDefinition(kind,name,description,costs,days,upkeep);
        }
        // Preserve the first four steps; elite facilities have diminishing sporting returns.
        public static float NominalLevelBonus(int level)
        {
            int n=Math.Max(0,Math.Min(MaxLevel,level)-1);
            return Math.Min(4,n)+Math.Max(0,n-4)*.65f;
        }

        public FacilityData(FinanceData finance, DateTime start, int baseStadiumSeats = 24000)
        {
            _finance = finance; CurrentDate = start.Date; BaseStadiumSeats = baseStadiumSeats; Management = new FacilityManagement(start);
        }
        public FacilityDefinition Definition(FacilityKind kind) => Definitions.First(d => d.Kind == kind);
        private List<FacilityProject> ClubProjects(int clubId)
        {
            if (clubId == 0) return Projects;
            if (clubId < 0 || Management == null) return null;
            foreach (var plan in Management.Rivals) if (plan.ClubId == clubId) return plan.Projects;
            return null;
        }
        private FacilityProject LastCompleted(FacilityKind kind, DateTime date, int clubId)
        {
            var list = ClubProjects(clubId);
            if (list != null)
                for (int i = list.Count - 1; i >= 0; i--)
                    if (list[i].Kind == kind && list[i].Complete(date.Date)) return list[i];
            return null;
        }
        public int LevelAt(FacilityKind kind, DateTime date, int clubId = 0)
            => LastCompleted(kind, date, clubId)?.TargetLevel ?? 1;
        public int Level(FacilityKind kind) => LevelAt(kind, CurrentDate);
        public FacilityProject ActiveProject(FacilityKind kind, DateTime date) =>
            Projects.LastOrDefault(p => p.Kind == kind && p.Active(date.Date));
        public int ActiveCount(DateTime date) => Projects.Count(p => p.Active(date.Date)) + Venues.Count(v => v.Start <= date && date < v.Finish) + StadiumBusiness.ActiveCount(date);
        public float TotalInvestedEok => Projects.Sum(p => p.CostEok) + Venues.Sum(v=>v.CostEok) + StadiumBusiness.TotalInvested;
        public float CurrentAssetValueEok(DateTime date)
        {
            float value = 0f;
            foreach (var d in Definitions)
            {
                int level = LevelAt(d.Kind, date);
                float replacement = 0f;
                for (int i = 0; i < level - 1; i++) replacement += d.Costs[i];
                value += replacement * LeagueEconomy.CostIndex(date.Year) * ConditionAt(d.Kind,date) / 100f;
            }
            var venue = VenueAt(date);
            if (venue != null) value += venue.CostEok * ConditionAt(FacilityKind.Stadium,date)/100f;
            return value + StadiumBusiness.AssetValue(date,this);
        }
        public FacilityMaintenancePolicy MaintenancePolicyAt(DateTime date)
        {
            if (Management != null)
                for (int i = Management.Policies.Count - 1; i >= 0; i--)
                    if (Management.Policies[i].Date <= date.Date) return Management.Policies[i].Policy;
            return FacilityMaintenancePolicy.Standard;
        }
        public static string MaintenanceLabel(FacilityMaintenancePolicy policy) =>
            policy == FacilityMaintenancePolicy.Economy ? "절약" : policy == FacilityMaintenancePolicy.Enhanced ? "강화" : "표준";
        public static float MaintenanceFactor(FacilityMaintenancePolicy policy) =>
            policy == FacilityMaintenancePolicy.Economy ? .60f : policy == FacilityMaintenancePolicy.Enhanced ? 1.50f : 1f;
        public static float DeteriorationPerYear(FacilityMaintenancePolicy policy) =>
            policy == FacilityMaintenancePolicy.Economy ? 5f : policy == FacilityMaintenancePolicy.Enhanced ? .5f : 2f;
        public bool SetMaintenancePolicy(FacilityMaintenancePolicy policy, DateTime date)
        {
            if (date.Date != CurrentDate || !Enum.IsDefined(typeof(FacilityMaintenancePolicy), policy)) return false;
            if (MaintenancePolicyAt(date) == policy) return true;
            if (Management.Policies.Count > 0 && Management.Policies[Management.Policies.Count - 1].Date == date.Date)
                Management.Policies.RemoveAt(Management.Policies.Count - 1);
            if (MaintenancePolicyAt(date) != policy)
                Management.Policies.Add(new FacilityPolicyChange { Date = date.Date, Policy = policy });
            StadiumBusiness.InvalidateSupportCache();
            return true;
        }
        public DateTime LastRenewal(FacilityKind kind, DateTime date, int clubId = 0)
        {
            var since = Management?.TrackingSince ?? CurrentDate;
            var completed = LastCompleted(kind, date, clubId);
            if (completed != null && completed.Finish > since) since = completed.Finish;
            if (clubId == 0 && kind == FacilityKind.Stadium)
            {
                var venue = VenueAt(date);
                if (venue != null && venue.Finish > since) since = venue.Finish;
            }
            return since > date.Date ? date.Date : since;
        }
        public float ConditionAt(FacilityKind kind, DateTime date, int clubId = 0)
        {
            if (clubId < 0 || Management == null) return 100f;
            date = date.Date;
            var since = LastRenewal(kind, date, clubId);
            float loss = 0f;
            // Only policy boundaries since the most recent renovation matter.
            if (clubId == 0)
            {
                var policy = MaintenancePolicyAt(date);
                var end = date;
                for (int i = Management.Policies.Count - 1; i >= 0; i--)
                {
                    var change = Management.Policies[i];
                    if (change.Date > date) continue;
                    if (change.Date <= since) break;
                    loss += (float)(end - change.Date).TotalDays / 365.25f * DeteriorationPerYear(policy);
                    end = change.Date;
                    policy = i > 0 ? Management.Policies[i - 1].Policy : FacilityMaintenancePolicy.Standard;
                }
                loss += (float)(end - since).TotalDays / 365.25f * DeteriorationPerYear(policy);
            }
            else loss = (float)(date - since).TotalDays / 365.25f * DeteriorationPerYear(FacilityMaintenancePolicy.Standard);
            return Math.Max(40f, 100f - loss);
        }
        public float EffectiveLevelBonus(FacilityKind kind, DateTime date, int clubId = 0)
        {
            var p = LastCompleted(kind, date, clubId);
            if (p == null || p.TargetLevel <= 1) return 0f;
            return NominalLevelBonus(p.TargetLevel) * ConditionAt(kind, date, clubId) / 100f;
        }
        public float RivalMaintenance(int clubId, DateTime date)
        {
            float total = 0f;
            foreach (var d in Definitions) total += d.Maintenance[LevelAt(d.Kind, date, clubId) - 1];
            return total + StadiumBusiness.Maintenance(date,clubId);
        }
        public float RivalPeriodMaintenance(int clubId, int year, int month)
        {
            var projects = ClubProjects(clubId);
            if (projects == null || projects.Count == 0) return StadiumBusiness.PeriodMaintenance(year,month,clubId);
            var first = new DateTime(year,month,1); var end = first.AddMonths(1);
            float total = RivalMaintenance(clubId, first) - StadiumBusiness.Maintenance(first,clubId) + StadiumBusiness.PeriodMaintenance(year,month,clubId);
            foreach (var p in projects)
                if (p.Finish > first && p.Finish < end && p.TargetLevel > p.FromLevel)
                {
                    var d = Definition(p.Kind);
                    total += (d.Maintenance[p.TargetLevel-1]-d.Maintenance[p.FromLevel-1]) *
                        (float)(end-p.Finish).TotalDays / (end-first).Days;
                }
            return total;
        }
        public float MonthlyMaintenance(DateTime date)
        {
            float total = _finance.MonthlyFacilityExpenseEok;
            foreach (var d in Definitions) total += d.Maintenance[LevelAt(d.Kind, date) - 1];
            return (total + (VenueAt(date)?.MaintenanceEok ?? 0f) + StadiumBusiness.Maintenance(date)) * MaintenanceFactor(MaintenancePolicyAt(date));
        }
        public float PeriodMaintenance(int year, int month)
        {
            int days = DateTime.DaysInMonth(year, month);
            float total = 0f;
            // 미래 전망에도 이미 착공한 공사의 예정 완공일만 반영한다.
            for (int i = 1; i <= days; i++) total += MonthlyMaintenance(new DateTime(year, month, i)) / days;
            return total;
        }
        public float CapitalSpent(int year, int month) => Projects.Where(p => p.Start.Year == year && p.Start.Month == month).Sum(p => p.CostEok) + Venues.Where(v=>v.Start.Year==year && v.Start.Month==month).Sum(v=>v.CostEok) + StadiumBusiness.CapitalSpent(year,month);
        public float YearCapitalSpent(int year) => Projects.Where(p => p.Start.Year == year).Sum(p => p.CostEok) + Venues.Where(v=>v.Start.Year==year).Sum(v=>v.CostEok) + StadiumBusiness.CapitalSpent(year);
        public VenueProject VenueAt(DateTime date) => Venues.LastOrDefault(v=>v.Finish<=date);
        public int StadiumCapacityAt(DateTime date) => (VenueAt(date)?.Seats ?? BaseStadiumSeats) + StadiumSeats[LevelAt(FacilityKind.Stadium, date) - 1] - StadiumSeats[0];
        public int RivalStadiumCapacity(int clubId, int baseSeats, DateTime date)
            => baseSeats + StadiumSeats[LevelAt(FacilityKind.Stadium, date, clubId) - 1] - StadiumSeats[0];
        public string StartVenue(string currentCity, string city, DateTime date)
        {
            city=city?.Trim();
            if(date.Date!=CurrentDate || string.IsNullOrWhiteSpace(city) || city.Length>20) return "연고지 이름을 1~20자로 입력하세요.";
            if(StadiumBusiness.ActiveVenueCount(date)>0 || Venues.Any(v=>v.Finish>date) || ActiveProject(FacilityKind.Stadium,date)!=null || ActiveCount(date)>=MaxConcurrentProjects) return "다른 구장 공사 또는 공사 한도에 걸려 있습니다.";
            if(Venues.Count>0 && Venues.Last().Finish.AddYears(5)>date) return "신구장 완공 후 5년 동안 새 구장을 착공할 수 없습니다.";
            bool move=city!=currentCity;
            float cost=(move?220f:180f) * LeagueEconomy.CostIndex(date.Year);
            if(!_finance.TrySpend(cost)) return "신구장 착공 자금이 부족합니다.";
            Venues.Add(new VenueProject {City=city,Name=city+" 신구장",Start=date,Finish=date.AddYears(2),Seats=move?36000:34000,CostEok=cost,MaintenanceEok=move?1.5f:1.2f,Relocation=move});
            return null;
        }
        public DateTime NextTrainingCompletion(DateTime after, DateTime before)
        {
            foreach (var p in Projects)
                if ((p.Kind == FacilityKind.Training || p.Kind == FacilityKind.Academy || p.Kind == FacilityKind.Medical) && p.Finish > after && p.Finish < before)
                    before = p.Finish;
            foreach (var plan in Management.Rivals)
                foreach (var p in plan.Projects)
                    if ((p.Kind == FacilityKind.Training || p.Kind == FacilityKind.Academy || p.Kind == FacilityKind.Medical) && p.Finish > after && p.Finish < before)
                        before = p.Finish;
            return StadiumBusiness.NextSupportCompletion(after,before);
        }

        public FacilitySupportEffects SupportAt(DateTime date,int clubId=0) => StadiumBusiness.SupportAt(this,date,clubId);

        // 훈련시설은 성장분에만 적용. 잠재력과 선수 고유 능력치는 바꾸지 않는다.
        public float DevelopmentMultiplier(PlayerData player, bool firstTeam, DateTime date, int clubId = 0)
        {
            float training = EffectiveLevelBonus(FacilityKind.Training, date, clubId);
            float academy = EffectiveLevelBonus(FacilityKind.Academy, date, clubId);
            var support=SupportAt(date,clubId);
            float baseBonus=training*(firstTeam ? .025f : .065f)+(player.Age<=23?academy*.075f:0f);
            float extra=support.CampGrowth*(date.Month<=2||date.Month>=11?1f:.30f)+(firstTeam?0f:support.FarmGrowth)+
                (player.Age<=23?support.YouthGrowth:0f);
            return 1f+baseBonus+Math.Min(.18f,extra);
        }
        public float RecoveryBonus(DateTime date, int clubId = 0) => EffectiveLevelBonus(FacilityKind.Medical, date, clubId) * 1.4f + SupportAt(date,clubId).Recovery;
        public int ScoutingBonus(DateTime date) => (int)Math.Round(EffectiveLevelBonus(FacilityKind.Scouting, date) * 4);
        public float ObservationDiscount(DateTime date) => Math.Min(.40f,EffectiveLevelBonus(FacilityKind.Scouting, date) * 0.05f);
        public float AnalyticsPreparation(DateTime date, int clubId = 0) => EffectiveLevelBonus(FacilityKind.Analytics, date, clubId) * 1.25f + SupportAt(date,clubId).Preparation;
        public int AnalyticsEvaluation(DateTime date) => (int)Math.Round(EffectiveLevelBonus(FacilityKind.Analytics, date) * 3 + SupportAt(date).Evaluation);

        public string EffectLabel(FacilityKind kind, int level, bool nominal = false)
        {
            level = Math.Max(1, Math.Min(MaxLevel, level));
            int n = level - 1;
            float effective = NominalLevelBonus(level) * (nominal ? 1f : ConditionAt(kind, CurrentDate) / 100f);
            switch (kind)
            {
                case FacilityKind.Stadium: return ((VenueAt(CurrentDate)?.Seats ?? BaseStadiumSeats) + StadiumSeats[n] - StadiumSeats[0]).ToString("N0") + "석 / 굿즈 +" + (effective * 2f).ToString("0.#") + "%";
                case FacilityKind.Training: return "1군 성장 +" + (effective * 2.5f).ToString("0.#") + "% / 2군 +" + (effective * 6.5f).ToString("0.#") + "%";
                case FacilityKind.Academy: return "23세 이하 성장 +" + (effective * 7.5f).ToString("0.#") + "%";
                case FacilityKind.Medical: return "피로 회복 +" + (effective * 1.4f).ToString("0.#") + " · 부상 예방·재활 강화";
                case FacilityKind.Scouting: return "평가 보정 +" + (int)Math.Round(effective * 4) + " / 관찰비 -" + (effective * 5).ToString("0.#") + "%";
                default: return "경기 준비 +" + (effective * 1.25f).ToString("0.##") + " / 평가 보정 +" + (int)Math.Round(effective * 3);
            }
        }

        public FacilityQuote Quote(FacilityKind kind, DateTime date)
        {
            int level = LevelAt(kind, date);
            if (level >= MaxLevel) return null;
            var definition = Definition(kind);
            return new FacilityQuote { Kind = kind, TargetLevel = level + 1,
                BuildDays = definition.Days[level - 1], CostEok = definition.Costs[level - 1] * LeagueEconomy.CostIndex(date.Year),
                ExtraMonthlyEok = (definition.Maintenance[level] - definition.Maintenance[level - 1]) * MaintenanceFactor(MaintenancePolicyAt(date)) * LeagueEconomy.CostIndex(date.Year) };
        }

        public string CanStart(FacilityKind kind, DateTime date)
        {
            if (date.Date != CurrentDate) return "현재 날짜에만 착공할 수 있습니다.";
            if (!Definitions.Any(d => d.Kind == kind)) return "존재하지 않는 시설입니다.";
            if (ActiveProject(kind, date) != null || (kind == FacilityKind.Stadium && Venues.Any(v=>v.Finish>date))) return "이미 공사 중인 시설입니다.";
            var quote = Quote(kind, date);
            if (quote == null) return "최고 단계에 도달했습니다.";
            if (ActiveCount(date) >= MaxConcurrentProjects) return "동시 진행 가능한 공사는 최대 2건입니다.";
            if (_finance.CashEok + 0.0001f < quote.CostEok) return "착공 비용을 부담할 현금이 부족합니다.";
            return null;
        }

        public bool TryStart(FacilityKind kind, DateTime date, out FacilityProject project, out string reason)
        {
            project = null;
            reason = CanStart(kind, date);
            if (reason != null) return false;
            var quote = Quote(kind, date);
            if (!_finance.TrySpend(quote.CostEok)) { reason = "현금이 부족합니다."; return false; }
            project = new FacilityProject { Kind = kind, FromLevel = quote.TargetLevel - 1, TargetLevel = quote.TargetLevel,
                Start = date.Date, Finish = date.Date.AddDays(quote.BuildDays), CostEok = quote.CostEok };
            Projects.Add(project);StadiumBusiness.InvalidateSupportCache();
            return true;
        }

        public FacilityQuote RenovationQuote(FacilityKind kind, DateTime date, int clubId = 0)
        {
            int level = LevelAt(kind, date, clubId);
            var d = Definition(kind);
            return new FacilityQuote { Kind = kind, TargetLevel = level, BuildDays = kind == FacilityKind.Stadium ? 90 : 60,
                CostEok = Math.Max(2f, d.Costs[Math.Min(level - 1, d.Costs.Length - 1)] * .45f) * LeagueEconomy.CostIndex(date.Year) };
        }
        public string CanRenovate(FacilityKind kind, DateTime date)
        {
            if (date.Date != CurrentDate) return "현재 날짜에만 착공할 수 있습니다.";
            if (ActiveProject(kind, date) != null || (kind == FacilityKind.Stadium && Venues.Any(v => v.Finish > date))) return "이미 공사 중입니다.";
            if (ActiveCount(date) >= MaxConcurrentProjects) return "동시 공사 한도에 도달했습니다.";
            if (ConditionAt(kind, date) >= 95f) return "시설 상태가 양호합니다 (95% 이상).";
            if (_finance.CashEok < RenovationQuote(kind, date).CostEok) return "공사 자금 부족";
            return null;
        }
        public bool TryRenovate(FacilityKind kind, DateTime date, out string reason)
        {
            reason = CanRenovate(kind, date);
            if (reason != null) return false;
            var q = RenovationQuote(kind, date);
            if (!_finance.TrySpend(q.CostEok)) { reason = "공사 자금 부족"; return false; }
            Projects.Add(new FacilityProject { Kind = kind, FromLevel = q.TargetLevel, TargetLevel = q.TargetLevel, Start = date.Date,
                Finish = date.Date.AddDays(q.BuildDays), CostEok = q.CostEok });
            StadiumBusiness.InvalidateSupportCache();return true;
        }

        // Annual AI capital allocation. Prioritize a role suited to the club strategy,
        // reserve operating cash, and never build merely because funds are available.
        public FacilityProject InvestRival(LeagueClub club, DateTime date, float occupancy, float capitalLimit = float.PositiveInfinity, float annualMaintenanceLimit = float.PositiveInfinity)
        {
            if (club == null || club.Id <= 0 || club.Rival == null) return null;
            var plan = Management.Rivals.Find(p => p.ClubId == club.Id);
            if (plan == null) { plan = new RivalFacilityPlan { ClubId = club.Id }; Management.Rivals.Add(plan); }
            if (plan.LastDecisionYear == date.Year) return null;
            plan.LastDecisionYear = date.Year;
            float index = LeagueEconomy.CostIndex(date.Year);
            float reserve = 100f * index + RivalOperations.Payroll(club.Rival) * .30f;
            if (club.Rival.CashEok < reserve || plan.Projects.Any(p => p.Active(date))) return null;
            var priority = club.Rival.Strategy == "리빌딩"
                ? new[] { FacilityKind.Academy, FacilityKind.Training, FacilityKind.Medical, FacilityKind.Analytics, FacilityKind.Scouting, FacilityKind.Stadium }
                : new[] { FacilityKind.Medical, FacilityKind.Analytics, FacilityKind.Training, FacilityKind.Academy, FacilityKind.Scouting, FacilityKind.Stadium };
            // Protect existing assets before expanding. Stadium expansion requires sustained demand.
            var ordered = priority.OrderByDescending(k => ConditionAt(k, date, club.Id) < 72f && LevelAt(k, date, club.Id) > 1)
                .ThenBy(k => LevelAt(k, date, club.Id)).ToArray();
            foreach (var k in ordered)
            {
                int level = LevelAt(k, date, club.Id);
                bool repair = ConditionAt(k, date, club.Id) < 72f && (level > 1 || k == FacilityKind.Stadium);
                if (!repair && (level >= MaxLevel || (k == FacilityKind.Stadium && occupancy < .87f))) continue;
                var d = Definition(k);
                var q = repair ? RenovationQuote(k, date, club.Id) : new FacilityQuote { Kind = k, TargetLevel = level + 1,
                    BuildDays = d.Days[level - 1], CostEok = d.Costs[level - 1] * index };
                float addedAnnual = repair ? 0f : (d.Maintenance[level] - d.Maintenance[level - 1]) * index * 12f;
                if (club.Rival.CashEok - q.CostEok < reserve || q.CostEok > capitalLimit || addedAnnual > annualMaintenanceLimit) continue;
                var p = new FacilityProject { Kind = k, FromLevel = level, TargetLevel = q.TargetLevel,
                    Start = date.Date, Finish = date.Date.AddDays(q.BuildDays), CostEok = q.CostEok };
                club.Rival.CashEok -= q.CostEok; plan.Projects.Add(p); StadiumBusiness.InvalidateSupportCache();return p;
            }
            return null;
        }
        public List<FacilityProject> AdvanceTo(DateTime date)
        {
            date = date.Date;
            if (date <= CurrentDate) return new List<FacilityProject>();
            var completed = Projects.Where(p => p.Finish > CurrentDate && p.Finish <= date).OrderBy(p => p.Finish).ToList();
            CurrentDate = date;
            return completed;
        }
    }
}

