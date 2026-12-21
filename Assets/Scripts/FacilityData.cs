using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum FacilityKind { Stadium, Training, Academy, Medical, Scouting, Analytics }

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
        public const int MaxLevel = 5;
        public const int MaxConcurrentProjects = 2;
        private static readonly int[] StadiumSeats = { 24000, 27000, 31000, 35000, 40000 };
        private readonly FinanceData _finance;
        public int BaseStadiumSeats = 24000;
        public string BaseStadiumCity;
        public DateTime CurrentDate { get; private set; }
        public readonly List<FacilityProject> Projects = new();
        public List<VenueProject> Venues = new();
        public readonly FacilityDefinition[] Definitions =
        {
            new FacilityDefinition(FacilityKind.Stadium, "홈구장", "관중 수용 규모와 홈경기 매출 기회 확대",
                new[] { 25f, 45f, 75f, 110f }, new[] { 60, 90, 120, 180 }, new[] { 0f, 0.16f, 0.35f, 0.60f, 0.95f }),
            new FacilityDefinition(FacilityKind.Training, "훈련센터", "1·2군 훈련 효율 개선 (2군 우대)",
                new[] { 8f, 15f, 25f, 40f }, new[] { 45, 60, 90, 120 }, new[] { 0f, 0.10f, 0.22f, 0.38f, 0.60f }),
            new FacilityDefinition(FacilityKind.Academy, "유소년 아카데미", "23세 이하 계약 선수 육성 지원",
                new[] { 6f, 12f, 20f, 32f }, new[] { 45, 60, 90, 120 }, new[] { 0f, 0.08f, 0.18f, 0.32f, 0.50f }),
            new FacilityDefinition(FacilityKind.Medical, "메디컬센터", "선수 피로 회복, 부상 예방 및 재활 효율 개선",
                new[] { 7f, 14f, 23f, 36f }, new[] { 45, 60, 90, 120 }, new[] { 0f, 0.10f, 0.21f, 0.36f, 0.56f }),
            new FacilityDefinition(FacilityKind.Scouting, "스카우팅센터", "드래프트 평가 정확도 및 관찰비 개선",
                new[] { 5f, 10f, 17f, 27f }, new[] { 30, 45, 60, 90 }, new[] { 0f, 0.06f, 0.13f, 0.23f, 0.38f }),
            new FacilityDefinition(FacilityKind.Analytics, "전력분석센터", "상대 분석 및 경기 준비·선수 평가 지원",
                new[] { 6f, 12f, 20f, 32f }, new[] { 30, 45, 60, 90 }, new[] { 0f, 0.08f, 0.18f, 0.30f, 0.48f })
        };

        public FacilityData(FinanceData finance, DateTime start, int baseStadiumSeats = 24000)
        {
            _finance = finance; CurrentDate = start.Date; BaseStadiumSeats = baseStadiumSeats;
        }
        public FacilityDefinition Definition(FacilityKind kind) => Definitions.First(d => d.Kind == kind);
        public int LevelAt(FacilityKind kind, DateTime date) =>
            Math.Min(MaxLevel, 1 + Projects.Count(p => p.Kind == kind && p.Complete(date.Date)));
        public int Level(FacilityKind kind) => LevelAt(kind, CurrentDate);
        public FacilityProject ActiveProject(FacilityKind kind, DateTime date) =>
            Projects.LastOrDefault(p => p.Kind == kind && p.Active(date.Date));
        public int ActiveCount(DateTime date) => Projects.Count(p => p.Active(date.Date)) + Venues.Count(v => v.Start <= date && date < v.Finish);
        public float TotalInvestedEok => Projects.Sum(p => p.CostEok) + Venues.Sum(v=>v.CostEok);
        public float MonthlyMaintenance(DateTime date)
        {
            float total = _finance.MonthlyFacilityExpenseEok;
            foreach (var d in Definitions) total += d.Maintenance[LevelAt(d.Kind, date) - 1];
            return total + (VenueAt(date)?.MaintenanceEok ?? 0f);
        }
        public float PeriodMaintenance(int year, int month)
        {
            int days = DateTime.DaysInMonth(year, month);
            float total = 0f;
            // 미래 전망에도 이미 착공한 공사의 예정 완공일만 반영한다.
            for (int i = 1; i <= days; i++) total += MonthlyMaintenance(new DateTime(year, month, i)) / days;
            return total;
        }
        public float CapitalSpent(int year, int month) => Projects.Where(p => p.Start.Year == year && p.Start.Month == month).Sum(p => p.CostEok) + Venues.Where(v=>v.Start.Year==year && v.Start.Month==month).Sum(v=>v.CostEok);
        public float YearCapitalSpent(int year) => Projects.Where(p => p.Start.Year == year).Sum(p => p.CostEok) + Venues.Where(v=>v.Start.Year==year).Sum(v=>v.CostEok);
        public VenueProject VenueAt(DateTime date) => Venues.LastOrDefault(v=>v.Finish<=date);
        public int StadiumCapacityAt(DateTime date) => (VenueAt(date)?.Seats ?? BaseStadiumSeats) + StadiumSeats[LevelAt(FacilityKind.Stadium, date) - 1] - StadiumSeats[0];
        public string StartVenue(string currentCity, string city, DateTime date)
        {
            city=city?.Trim();
            if(date.Date!=CurrentDate || string.IsNullOrWhiteSpace(city) || city.Length>20) return "연고지 이름을 1~20자로 입력하세요.";
            if(Venues.Any(v=>v.Finish>date) || ActiveProject(FacilityKind.Stadium,date)!=null || ActiveCount(date)>=MaxConcurrentProjects) return "다른 구장 공사 또는 공사 한도에 걸려 있습니다.";
            if(Venues.Count>0 && Venues.Last().Finish.AddYears(5)>date) return "신구장 완공 후 5년 동안 새 구장을 착공할 수 없습니다.";
            bool move=city!=currentCity;
            float cost=move?220f:180f;
            if(!_finance.TrySpend(cost)) return "신구장 착공 자금이 부족합니다.";
            Venues.Add(new VenueProject {City=city,Name=city+" 신구장",Start=date,Finish=date.AddYears(2),Seats=move?36000:34000,CostEok=cost,MaintenanceEok=move?1.5f:1.2f,Relocation=move});
            return null;
        }
        public DateTime NextTrainingCompletion(DateTime after, DateTime before)
        {
            var dates = Projects.Where(p => (p.Kind == FacilityKind.Training || p.Kind == FacilityKind.Academy || p.Kind == FacilityKind.Medical) &&
                p.Finish > after && p.Finish < before).Select(p => p.Finish);
            return dates.Any() ? dates.Min() : before;
        }

        // 훈련시설은 성장분에만 적용. 잠재력과 선수 고유 능력치는 바꾸지 않는다.
        public float DevelopmentMultiplier(PlayerData player, bool firstTeam, DateTime date)
        {
            int training = LevelAt(FacilityKind.Training, date) - 1;
            int academy = LevelAt(FacilityKind.Academy, date) - 1;
            return 1f + training * (firstTeam ? 0.025f : 0.065f) + (player.Age <= 23 ? academy * 0.075f : 0f);
        }
        public float RecoveryBonus(DateTime date) => (LevelAt(FacilityKind.Medical, date) - 1) * 1.4f;
        public int ScoutingBonus(DateTime date) => (LevelAt(FacilityKind.Scouting, date) - 1) * 4;
        public float ObservationDiscount(DateTime date) => (LevelAt(FacilityKind.Scouting, date) - 1) * 0.05f;
        public float AnalyticsPreparation(DateTime date) => (LevelAt(FacilityKind.Analytics, date) - 1) * 1.25f;
        public int AnalyticsEvaluation(DateTime date) => (LevelAt(FacilityKind.Analytics, date) - 1) * 3;

        public string EffectLabel(FacilityKind kind, int level)
        {
            level = Math.Max(1, Math.Min(MaxLevel, level));
            int n = level - 1;
            switch (kind)
            {
                case FacilityKind.Stadium: return ((VenueAt(CurrentDate)?.Seats ?? BaseStadiumSeats) + StadiumSeats[n] - StadiumSeats[0]).ToString("N0") + "석";
                case FacilityKind.Training: return "1군 성장 +" + (n * 2.5f).ToString("0.#") + "% / 2군 +" + (n * 6.5f).ToString("0.#") + "%";
                case FacilityKind.Academy: return "23세 이하 성장 +" + (n * 7.5f).ToString("0.#") + "%";
                case FacilityKind.Medical: return "피로 회복 +" + (n * 1.4f).ToString("0.#") + " · 부상 예방·재활 강화";
                case FacilityKind.Scouting: return "평가 보정 +" + n * 4 + " / 관찰비 -" + n * 5 + "%";
                default: return "경기 준비 +" + (n * 1.25f).ToString("0.##") + " / 평가 보정 +" + n * 3;
            }
        }

        public FacilityQuote Quote(FacilityKind kind, DateTime date)
        {
            int level = LevelAt(kind, date);
            if (level >= MaxLevel) return null;
            var definition = Definition(kind);
            return new FacilityQuote { Kind = kind, TargetLevel = level + 1,
                BuildDays = definition.Days[level - 1], CostEok = definition.Costs[level - 1],
                ExtraMonthlyEok = definition.Maintenance[level] - definition.Maintenance[level - 1] };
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
            Projects.Add(project);
            return true;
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
