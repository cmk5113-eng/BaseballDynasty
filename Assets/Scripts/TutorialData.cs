using System;
using System.Linq;

namespace BaseballDynasty
{
    [Flags]
    public enum TutorialAction
    {
        None = 0, StaffDetail = 1 << 0, Finance = 1 << 1, PotentialSort = 1 << 2,
        PlayerDetail = 1 << 3, RecentGames = 1 << 4, Lineup = 1 << 5, RivalLineup = 1 << 6,
        Market = 1 << 7, Foreign = 1 << 8, FA = 1 << 9, Training = 1 << 10,
        Medical = 1 << 11, Facilities = 1 << 12, Schedule = 1 << 13, News = 1 << 14, Standings = 1 << 15,
        Career = 1 << 16
    }

    [Flags]
    public enum TutorialTip
    {
        None = 0, Renewal = 1 << 0, ForeignContract = 1 << 1, FirstGame = 1 << 2,
        Injury = 1 << 3, Draft = 1 << 4, FreeAgency = 1 << 5, Deficit = 1 << 6,
        CapExceeded = 1 << 7, Postseason = 1 << 8, Retirement = 1 << 9, SeasonEnd = 1 << 10
    }

    public sealed class TutorialLesson
    {
        public readonly string Title, Speaker, Text;
        public readonly TutorialAction Required;
        public TutorialLesson(string title, string speaker, string text, TutorialAction required = TutorialAction.None)
        { Title = title; Speaker = speaker; Text = text; Required = required; }
    }

    public sealed class TutorialTipInfo
    {
        public readonly TutorialTip Id;
        public readonly string Title, Text;
        public TutorialTipInfo(TutorialTip id, string title, string text)
        { Id = id; Title = title; Text = text; }
    }

    public static class TutorialCatalog
    {
        public static readonly TutorialLesson[] Lessons =
        {
            new("구단주 취임", "단장", "취임을 축하합니다. 감독은 경기와 기용을 맡고, 구단주는 예산·인사·영입·육성 방향을 결정합니다. 지금부터 우리 구단의 업무를 살펴보시죠."),
            new("프런트 업무 보고", "운영팀장", "단장·감독·코치·지원부서의 능력과 계약 기간을 확인하세요. 인사 관리에서 채용·해고·연수를 할 수 있지만 지금 결정할 필요는 없습니다.", TutorialAction.StaffDetail),
            new("재정 보고", "재무팀장", "현금은 실제 지출 재원, 예산은 연간 운영 계획입니다. 국내 샐러리캡은 외국인·신인을 제외한 상위 40명 기준이며 전체 인건비와 다릅니다.", TutorialAction.Finance),
            new("선수단 파악", "스카우트팀장", "종합 기량과 잠재력은 반 별부터 5별(S)까지의 스카우터 추정치입니다. 잠재력순으로 정렬하고 선수 상세·최근 경기·커리어 기록을 확인하세요.", TutorialAction.PotentialSort | TutorialAction.PlayerDetail | TutorialAction.RecentGames | TutorialAction.Career),
            new("전력분석 회의", "전력분석팀장", "라인업은 감독의 예상 기용입니다. 우리 팀의 다이아몬드와 경쟁 구단의 예상 주전을 비교해 취약 포지션을 찾을 수 있습니다.", TutorialAction.Lineup | TutorialAction.RivalLineup),
            new("선수 영입 시장", "스카우트팀장", "신인 드래프트, 트라이아웃, 트레이드, FA, 외국인 영입 방식이 있습니다. 외국인 3+1 슬롯은 별도 한도이며 FA는 계약 만료일과 보상 규정을 확인하세요.", TutorialAction.Market | TutorialAction.Foreign | TutorialAction.FA),
            new("선수 육성", "육성팀장", "개인별 집중 훈련과 회복은 성장·피로에 영향을 줍니다. 훈련 강도와 컨디션을 살펴보고, 실제 변경은 구단주님의 판단에 맡깁니다.", TutorialAction.Training),
            new("지원 환경", "메디컬팀장", "부상 선수의 진단·복귀 예정일을 확인할 수 있습니다. 시설 투자는 비용과 기간이 필요하므로 현금과 우선순위를 고려하세요.", TutorialAction.Medical | TutorialAction.Facilities),
            new("시즌 진행", "단장", "일반진행은 다음 1군 경기 또는 주요 일정까지 진행하고 경기 결과를 3이닝씩 중계합니다. 빠른진행이나 상단 날짜를 눌러 달력에서 도착 날짜를 선택할 수 있습니다. 드래프트에서는 지명을 완료해야 합니다.", TutorialAction.Schedule),
            new("시즌 운영", "운영팀장", "뉴스에서 구단 이슈와 대응 사항을, 리그에서 팀 순위와 개인 기록을 확인합니다. 개막 전에는 경기 기록이 없는 것이 정상입니다.", TutorialAction.News | TutorialAction.Standings),
            new("구단 경영 시작", "단장", "기본 업무를 모두 살펴봤습니다. 즉시전력과 장기 육성 사이의 선택은 구단주님 몫입니다. 첫 부상, 드래프트 등 주요 상황에는 추가 안내를 드리겠습니다.")
        };

        public static readonly TutorialTipInfo[] Tips =
        {
            new(TutorialTip.Renewal, "연봉 협상", "만료된 비FA 계약은 선수단 운영의 연봉 협상에서 갱신합니다. 국내 선수는 일임할 수 있으며 외국인은 3월 24일까지 직접 갱신해야 합니다."),
            new(TutorialTip.ForeignContract, "외국인 계약", "일반 외국인 3명과 아시아쿼터 1명은 국내 샐러리캡과 별도입니다. 외국인은 매년 1년 계약을 갱신합니다. 직전 시즌 성적으로 산정한 연봉·계약금을 협상하며, 개막 전까지 계약하지 않으면 슬롯이 해제됩니다."),
            new(TutorialTip.FirstGame, "첫 경기 결과", "홈의 최근 경기 결과에서 경기별 기록을 열 수 있습니다. 리그의 팀 순위와 선수순위는 실제 경기 이후 누적됩니다."),
            new(TutorialTip.Injury, "첫 부상 발생", "메디컬에서 부상 유형, 예상 복귀일 및 재활 상태를 확인합니다. 출전 여부와 승격·강등은 감독의 판단을 반영합니다."),
            new(TutorialTip.Draft, "신인 드래프트", "11라운드 지명은 순서대로 진행됩니다. 스카우터의 현재 기량과 잠재력 추정, 포지션 수요를 함께 고려하세요. 지명을 마쳐야 일정을 진행할 수 있습니다."),
            new(TutorialTip.FreeAgency, "FA 시장 개장", "FA 계약은 12월 1일부터 다음 해 3월 24일까지 가능합니다. 공시 선수의 만료일, 계약 조건, 보상 등급과 샐러리캡을 비교하세요."),
            new(TutorialTip.Deficit, "월간 적자", "월별 재무보고에서 수익과 비용을 비교하고 운영예산, 인건비, 시설 투자 및 모기업 지원 여부를 검토하세요. 적자 자체가 즉시 파산을 뜻하지는 않습니다."),
            new(TutorialTip.CapExceeded, "샐러리캡 주의", "국내 경쟁균형세 기준과 외국인 샐러리캡은 별도입니다. 외국인 소프트캡을 넘으면 연말 제재금이 발생할 수 있습니다. 영입·갱신 전에 현재 한도를 확인하세요."),
            new(TutorialTip.Postseason, "포스트시즌", "리그 일정에서 포스트시즌 대진과 결과를 확인하세요. 정규시즌 성적에 따라 진출 팀이 정해집니다."),
            new(TutorialTip.Retirement, "선수 은퇴", "선수의 통산 기록과 수상 경력은 기록실에서 볼 수 있습니다. 명예의 전당과 영구결번은 해당 메뉴에서 확인하세요."),
            new(TutorialTip.SeasonEnd, "시즌 결산", "시즌 종료 후 수상 기록과 재정, FA·재계약 대상, 다음 시즌 선수 수급 계획을 종합적으로 검토하세요.")
        };

        public static readonly TutorialAction AllActions = Lessons.Aggregate(TutorialAction.None, (mask, lesson) => mask | lesson.Required);
        public static readonly TutorialTip AllTips = Tips.Aggregate(TutorialTip.None, (mask, tip) => mask | tip.Id);
        public static TutorialAction FirstMissing(TutorialAction missing)
        {
            foreach (TutorialAction action in Enum.GetValues(typeof(TutorialAction)))
                if (action != TutorialAction.None && (missing & action) != 0) return action;
            return TutorialAction.None;
        }

        public static string Goal(TutorialAction action) => action switch
        {
            TutorialAction.StaffDetail => "구단 > 프런트 > 직원 선택",
            TutorialAction.Finance => "구단 > 재정 확인",
            TutorialAction.PotentialSort => "선수단 > 1군 또는 2군 > 잠재 열 선택",
            TutorialAction.PlayerDetail => "선수단 > 선수 선택",
            TutorialAction.RecentGames => "선수 상세 > 최근 경기",
            TutorialAction.Career => "선수 창으로 돌아가기 > 커리어",
            TutorialAction.Lineup => "선수단 > 라인업",
            TutorialAction.RivalLineup => "선수단 > 전력분석실 > 상대 구단 선택",
            TutorialAction.Market => "선수단 > 선수수급",
            TutorialAction.Foreign => "선수수급 > 외국인 선수 시장",
            TutorialAction.FA => "선수수급 > FA 시장",
            TutorialAction.Training => "선수단 > 훈련 > 선수 선택",
            TutorialAction.Medical => "선수단 > 메디컬",
            TutorialAction.Facilities => "구단 > 시설",
            TutorialAction.Schedule => "리그 > 일정 (진행은 선택)",
            TutorialAction.News => "뉴스 > 최근소식",
            TutorialAction.Standings => "리그 > 팀순위",
            _ => "안내를 읽고 다음을 선택하세요."
        };
    }

    // Only primitive fields are persisted; lessons and UI state are never serialized.
    public sealed class TutorialProgress
    {
        public bool Active, Completed, Skipped, HintsEnabled;
        public int Step;
        public TutorialAction Actions;
        public TutorialTip PendingTips, SeenTips;

        public TutorialLesson Current => Active && Step >= 0 && Step < TutorialCatalog.Lessons.Length
            ? TutorialCatalog.Lessons[Step] : null;
        public TutorialAction Missing => Current == null ? TutorialAction.None : Current.Required & ~Actions;
        public bool Ready => Current != null && Missing == TutorialAction.None;
        public TutorialTipInfo NextTip => !Active && HintsEnabled
            ? TutorialCatalog.Tips.FirstOrDefault(t => (PendingTips & t.Id) != 0) : null;

        public void Start()
        {
            Active = true; Completed = false; Skipped = false; HintsEnabled = true;
            Step = 0; Actions = TutorialAction.None;
        }

        public bool Record(TutorialAction action)
        {
            if (!Active || Current == null) return false;
            var next = Actions | (Current.Required & action);
            if (next == Actions) return false;
            Actions = next; return true;
        }

        public bool Next(bool skipStep = false)
        {
            if (Current == null || (!Ready && !skipStep)) return false;
            if (skipStep && !Ready) Skipped = true;
            Step++; Actions = TutorialAction.None;
            if (Step == TutorialCatalog.Lessons.Length) { Active = false; Completed = true; }
            return true;
        }

        public void Skip()
        {
            Active = false; Completed = false; Skipped = true; HintsEnabled = false;
            Actions = TutorialAction.None; PendingTips = TutorialTip.None;
        }

        public void SetHints(bool enabled)
        {
            HintsEnabled = enabled;
            if (!enabled) PendingTips = TutorialTip.None;
        }

        public bool Queue(TutorialTip tip)
        {
            if (!HintsEnabled) return false;
            var next = PendingTips | (tip & TutorialCatalog.AllTips & ~SeenTips);
            if (next == PendingTips) return false;
            PendingTips = next; return true;
        }

        public bool Acknowledge(TutorialTip tip)
        {
            var visible = PendingTips & tip;
            if (visible == TutorialTip.None) return false;
            SeenTips |= visible; PendingTips &= ~visible; return true;
        }

        public bool IsValid() => Step >= 0 && Step <= TutorialCatalog.Lessons.Length &&
            (!Active || (!Completed && Step < TutorialCatalog.Lessons.Length)) &&
            (!Completed || Step == TutorialCatalog.Lessons.Length) &&
            (Actions & ~TutorialCatalog.AllActions) == 0 &&
            (PendingTips & ~TutorialCatalog.AllTips) == 0 && (SeenTips & ~TutorialCatalog.AllTips) == 0 &&
            (PendingTips & SeenTips) == 0;
    }
    public static class TutorialTrigger
    {
        public static bool CheckCap(GameSession s)
        {
            int year = ForeignPlayerMarket.ContractSeason(s.Calendar.CurrentDate);
            bool domestic = s.Finance.GetDomesticCapPayroll(s.Roster, year) > s.Finance.GetDomesticCapBand(year).UpperEok;
            bool regular = ForeignPlayerMarket.UsedUsd(s.Roster, year, false) > ForeignPlayerMarket.LimitUsd(s.Roster, year, false);
            bool asian = ForeignPlayerMarket.UsedUsd(s.Roster, year, true) > ForeignPlayerMarket.LimitUsd(s.Roster, year, true);
            return (domestic || regular || asian) && s.Tutorial.Queue(TutorialTip.CapExceeded);
        }

        public static void AfterTurn(GameSession s, SeasonTurnResult result)
        {
            var guide = s.Tutorial;
            if (!guide.HintsEnabled) return;
            var date = result.Milestone.Date;
            var before = result.PreviousDate;
            if (s.RosterManagement.PendingCount > 0) guide.Queue(TutorialTip.Renewal);
            if (result.LeagueReport != null && result.LeagueReport.OwnGames > 0) guide.Queue(TutorialTip.FirstGame);
            if (s.Injuries.History.Any(e => e.ClubIdAtInjury == 0 && e.Start >= before && e.Start < date))
                guide.Queue(TutorialTip.Injury);
            if (result.SettledMonths > 0 && s.Finance.GetLatestReport()?.NetIncomeEok < 0f)
                guide.Queue(TutorialTip.Deficit);
            CheckCap(s);
            if (result.Milestone.Phase == SeasonPhase.Draft) guide.Queue(TutorialTip.Draft);
            if (result.Milestone.Phase == SeasonPhase.PostSeason) guide.Queue(TutorialTip.Postseason);
            if (result.Milestone.Phase == SeasonPhase.StoveLeague)
            {
                guide.Queue(TutorialTip.FreeAgency);
                guide.Queue(TutorialTip.SeasonEnd);
            }
            if (s.Career.Retirements.Any(r => r.LastClubId == 0 && r.Date >= before && r.Date <= date))
                guide.Queue(TutorialTip.Retirement);
        }
    }
}
