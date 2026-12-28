using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum SupportService { Recovery, Training }
    public enum CampScope { FirstTeam, SecondTeam, All, Prospects }

    public sealed class SupportEnrollment
    {
        public DateTime LastRecovery, TrainingStart, TrainingEnd;
        public int RecoveryTier, TrainingTier;
    }

    public sealed class CampEnrollment
    {
        public int Season, Tier, OriginalCount;
        public CampScope Scope;
        public DateTime Start, End;
        public float CostEok;
        // The booked squad is fixed at payment. Value tracks the one-time
        // morale award; neither transfers nor repeated turns duplicate it.
        public readonly Dictionary<PlayerData,bool> Participants = new();
    }

    public sealed class SupportQuote
    {
        public float CostEok, Effect, Discount;
        public string Error;
        public DateTime Start, End;
        public List<PlayerData> Players;
        public bool Available => string.IsNullOrEmpty(Error);
    }

    // Paid support augments existing development, never changes potential or
    // injury return dates. Only active own-roster participants are evaluated.
    public sealed class PremiumSupportData
    {
        public static readonly string[] RecoveryNames = { "기본 마사지", "전문 스포츠 마사지", "종합 회복 프로그램", "프리미엄 회복 프로그램", "최상급 맞춤 회복 프로그램" };
        public static readonly string[] TrainingNames = { "개인 레슨", "전문 코칭", "맞춤형 데이터 분석", "해외 전문가 초빙", "최상급 개인 육성 프로그램" };
        public static readonly string[] CampNames = { "국내 구단 훈련장", "제주도", "대만", "일본 오키나와", "미국 애리조나", "해외 전용 훈련 리조트" };
        public static readonly string[] CampLevels = { "일반", "고급", "프리미엄", "최상급", "VIP", "초호화" };
        public static readonly string[] ScopeNames = { "1군", "2군", "전체", "23세 이하" };
        private static readonly float[] RecoveryPrices = { .01f, .05f, .25f, 1.25f, 6.25f };
        private static readonly float[] TrainingPrices = { .02f, .10f, .50f, 2.50f, 12.50f };
        private static readonly float[] CampPrices = { 1f, 5f, 25f, 125f, 625f, 3125f };

        public readonly Dictionary<PlayerData,SupportEnrollment> Personal = new();
        public CampEnrollment Camp;
        public const int RecoveryCooldownDays = 7;
        public const int ProgramDays = 30;

        public static bool IsTier(SupportService kind,int tier) =>
            Enum.IsDefined(typeof(SupportService),kind)&&tier>=1&&tier<=5;
        public static string ServiceName(SupportService kind,int tier) =>
            (kind==SupportService.Recovery?RecoveryNames:TrainingNames)[tier-1];
        public static float RecoveryAmount(int tier) => tier*5f;
        // Youth and work ethic affect the realized coaching benefit, within
        // the advertised maximum, without exposing hidden skills in the UI.
        public static float TrainingBonus(PlayerData p,int tier)
        {
            float age=p.Age<=25?1f:p.Age<=32?.92f:.85f;
            var personality=ClubhouseData.ReadProfile(p).Personality;
            float motivation=personality==PlayerPersonality.Diligent||personality==PlayerPersonality.Professional?1f:.95f;
            return tier*.05f*age*motivation;
        }
        public static float CampGrowth(int tier) => (tier-1)*.10f;
        public static float CampRecovery(int tier) => 3f+(tier-1)*2f;
        private static float Clamp(float n,float low,float high) => Math.Max(low,Math.Min(high,n));
        private static string Money(float eok) => (eok*10000f).ToString("N0")+"만원";
        private SupportEnrollment GetOrAdd(PlayerData p)
        {
            if(!Personal.TryGetValue(p,out var e)) Personal[p]=e=new SupportEnrollment();
            return e;
        }
        private static bool Contracted(PlayerData p,DateTime date) =>
            p!=null&&!p.Retired&&p.ContractYears>0&&p.DraftEntrySeason<=date.Year;
        private static bool AvailableOn(PlayerData p,DateTime date,InjuryData injuries) =>
            Contracted(p,date)&&!MilitaryRules.IsServing(p,date)&&!PlayerLifeEvents.IsSuspended(p,date)&&
            (injuries==null||!injuries.IsUnavailable(p,date));
        private static string Availability(GameSession s,PlayerData p,DateTime date)
        {
            if(!s.RosterManagement.Owns(p)||!Contracted(p,date))return "입단 및 계약이 완료된 우리 구단 선수만 이용 가능합니다.";
            if(MilitaryRules.IsServing(p,date))return "군 복무 중에는 이용할 수 없습니다.";
            if(PlayerLifeEvents.IsSuspended(p,date))return "징계 기간에는 이용할 수 없습니다.";
            if(s.Injuries.IsUnavailable(p,date))return "부상·재활 중에는 메디컬팀의 치료 지침을 따릅니다.";
            return null;
        }

        public SupportQuote QuotePersonal(GameSession s,PlayerData p,SupportService kind,int tier)
        {
            var date=s.Calendar.CurrentDate.Date;
            var q=new SupportQuote{Start=date,End=date};
            if(!IsTier(kind,tier)){q.Error="잘못된 서비스 등급입니다.";return q;}
            bool recovery=kind==SupportService.Recovery;
            int level=s.Facilities.LevelAt(recovery?FacilityKind.Medical:FacilityKind.Training,date);
            q.Discount=Clamp((level-1)*.05f,0f,.20f);
            q.CostEok=(float)Math.Round((recovery?RecoveryPrices:TrainingPrices)[tier-1]*(1f-q.Discount),3,MidpointRounding.AwayFromZero);
            q.Error=Availability(s,p,date);
            if(p==null)return q;
            Personal.TryGetValue(p,out var e);
            if(recovery)
            {
                q.Effect=Math.Min(Math.Max(0f,p.TrainingFatigue),RecoveryAmount(tier));
                if(q.Error==null&&e!=null&&e.LastRecovery!=default&&date<e.LastRecovery.AddDays(RecoveryCooldownDays))
                    q.Error="다음 이용: "+e.LastRecovery.AddDays(RecoveryCooldownDays).ToString("yyyy.MM.dd");
                if(q.Error==null&&q.Effect<=.001f)q.Error="이미 피로도가 0입니다.";
            }
            else
            {
                q.Effect=TrainingBonus(p,tier);q.End=date.AddDays(ProgramDays);
                if(q.Error==null&&e!=null&&date<e.TrainingEnd)q.Error="진행 중 · "+e.TrainingEnd.ToString("yyyy.MM.dd")+" 이후 이용 가능";
            }
            if(q.Error==null&&s.Finance.CashEok+.0001f<q.CostEok)q.Error="보유 현금이 부족합니다.";
            return q;
        }

        private static void Encourage(PlayerData p,float gain)
        {
            var m=ClubhouseData.Profile(p);
            m.Morale=Clamp(m.Morale+gain,0f,100f);
            // A paid program cannot cancel existing role grievances/trade requests.
        }

        public string BuyPersonal(GameSession s,PlayerData p,SupportService kind,int tier,out string result)
        {
            result=null;
            var q=QuotePersonal(s,p,kind,tier);
            if(!q.Available)return q.Error;
            string name=ServiceName(kind,tier);
            if(!s.Finance.TrySpend(q.CostEok,q.Start,BudgetCategory.Facilities,name+" · "+p.Name))
                return "보유 현금이 부족합니다.";
            var e=GetOrAdd(p);
            if(kind==SupportService.Recovery)
            {
                p.TrainingFatigue=Clamp(p.TrainingFatigue-q.Effect,0f,100f);
                e.LastRecovery=q.Start;e.RecoveryTier=tier;
                result=p.Name+" · 피로도 "+q.Effect.ToString("0.#")+" 감소 (현재 "+p.TrainingFatigue.ToString("0.#")+")";
            }
            else
            {
                e.TrainingStart=q.Start;e.TrainingEnd=q.End;e.TrainingTier=tier;
                result=p.Name+" · 30일간 성장 효율 최대 +"+(q.Effect*100f).ToString("0.#")+"%";
            }
            Encourage(p,1f+.4f*tier);
            result+=" · "+Money(q.CostEok)+" 지출";
            return null;
        }

        // Dec bookings apply to the next season; Jan/Feb bookings to this
        // season. A full 30-day camp must finish before opening day.
        public static int CampSeason(DateTime date)=>date.Month>=3?date.Year+1:date.Year;
        public SupportQuote QuoteCamp(GameSession s,int tier,CampScope scope)
        {
            var date=s.Calendar.CurrentDate.Date;int year=CampSeason(date);
            DateTime feb=new DateTime(year,2,1);
            DateTime start=date>feb?date:feb;
            var q=new SupportQuote{Start=start,End=start.AddDays(ProgramDays),Players=new List<PlayerData>()};
            if(tier<1||tier>CampPrices.Length||!Enum.IsDefined(typeof(CampScope),scope)){q.Error="잘못된 전지훈련 패키지입니다.";return q;}
            q.CostEok=CampPrices[tier-1];q.Effect=CampGrowth(tier);
            if((date.Month!=12&&date.Month!=1&&date.Month!=2)||q.End>FAMarket.DeadlineDate(year).AddDays(1))
                q.Error="예약 가능: 12월~2월 (개막 전 30일 확보 필요)";
            else if(Camp!=null&&Camp.Season==year)q.Error="이번 시즌 전지훈련은 이미 예약했습니다.";
            IEnumerable<PlayerData> roster=scope==CampScope.FirstTeam?s.Roster.FirstTeam:
                scope==CampScope.SecondTeam?s.Roster.SecondTeam:RosterManagement.Players(s.Roster);
            // Injured players can be booked in advance and receive benefits
            // only on actual eligible camp days after return.
            q.Players=roster.Distinct().Where(p=>Contracted(p,start)&&
                !MilitaryRules.IsServing(p,start)&&!PlayerLifeEvents.IsSuspended(p,start)&&
                (scope!=CampScope.Prospects||p.Age<=23)).ToList();
            if(q.Error==null&&q.Players.Count==0)q.Error="참가 가능한 계약 선수가 없습니다.";
            if(q.Error==null&&s.Finance.CashEok+.0001f<q.CostEok)q.Error="보유 현금이 부족합니다.";
            return q;
        }
        public string BuyCamp(GameSession s,int tier,CampScope scope,out string result)
        {
            result=null;
            var q=QuoteCamp(s,tier,scope);if(!q.Available)return q.Error;
            var date=s.Calendar.CurrentDate.Date;
            if(!s.Finance.TrySpend(q.CostEok,date,BudgetCategory.GameOperations,"전지훈련 · "+CampNames[tier-1]))
                return "보유 현금이 부족합니다.";
            Camp=new CampEnrollment{Season=q.Start.Year,Tier=tier,Scope=scope,OriginalCount=q.Players.Count,Start=q.Start,End=q.End,CostEok=q.CostEok};
            foreach(var p in q.Players)Camp.Participants[p]=false;
            result=CampNames[tier-1]+" · "+ScopeNames[(int)scope]+" "+q.Players.Count+"명 · "+
                q.Start.ToString("yyyy.MM.dd")+" ~ "+q.End.AddDays(-1).ToString("MM.dd")+
                "\n훈련 효율 +"+(q.Effect*100f).ToString("0")+"% · "+Money(q.CostEok)+" 지출";
            s.Newsroom.Publish(date,NewsCategory.Club,"전지훈련 패키지 확정 · "+CampNames[tier-1],result,0,true);
            return null;
        }

        public string Status(PlayerData p,DateTime date,SupportService kind)
        {
            if(Personal.TryGetValue(p,out var e))
            {
                if(kind==SupportService.Recovery&&e.LastRecovery!=default&&date<e.LastRecovery.AddDays(RecoveryCooldownDays))
                    return "다음 "+e.LastRecovery.AddDays(RecoveryCooldownDays).ToString("MM.dd");
                if(kind==SupportService.Training&&date>=e.TrainingStart&&date<e.TrainingEnd)
                    return "진행 중 · "+e.TrainingEnd.ToString("MM.dd")+" 종료";
            }
            return "미이용";
        }

        public bool HasTraining(PlayerData p,DateTime date) => Personal.TryGetValue(p,out var e)&&
            e.TrainingTier>=1&&e.TrainingTier<=5&&date>=e.TrainingStart&&date<e.TrainingEnd;
        public bool HasCamp(PlayerData p,DateTime date) => Camp!=null&&date>=Camp.Start&&date<Camp.End&&Camp.Participants.ContainsKey(p);

        private static int EligibleDays(PlayerData p,DateTime from,DateTime to,DateTime start,DateTime end,InjuryData injuries)
        {
            var low=from>start?from:start;var high=to<end?to:end;
            int count=0;
            for(var date=low;date<high;date=date.AddDays(1))
                if(AvailableOn(p,date,injuries))count++;
            return count;
        }
        // Weight only real eligible days inside each training interval; no
        // calendar splitting or repeated payment in fast-forward.
        public (float Growth,float Recovery,bool Applied) Effect(PlayerData p,DateTime from,DateTime to,int healthyDays,InjuryData injuries)
        {
            if(healthyDays<=0)return (1f,0f,false);
            float growth=1f,recovery=0f;bool applied=false;
            if(Personal.TryGetValue(p,out var e)&&e.TrainingTier>=1&&e.TrainingTier<=5&&e.TrainingStart<to&&e.TrainingEnd>from)
            {
                int days=Math.Min(healthyDays,EligibleDays(p,from,to,e.TrainingStart,e.TrainingEnd,injuries));
                growth+=TrainingBonus(p,e.TrainingTier)*days/healthyDays;
                applied|=days>0;
            }
            if(Camp!=null&&Camp.Start<to&&Camp.End>from&&Camp.Participants.TryGetValue(p,out bool awarded))
            {
                int days=Math.Min(healthyDays,EligibleDays(p,from,to,Camp.Start,Camp.End,injuries));
                if(days>0)
                {
                    growth+=CampGrowth(Camp.Tier)*days/healthyDays;
                    recovery+=CampRecovery(Camp.Tier)*days/healthyDays;
                    applied=true;
                    if(!awarded){Encourage(p,1f+Camp.Tier*.6f);Camp.Participants[p]=true;}
                }
            }
            return (growth,recovery,applied);
        }

        public void Prune(DateTime through)
        {
            if(Personal.Count>0)foreach(var p in Personal.Where(pair=>(pair.Value.LastRecovery==default||pair.Value.LastRecovery.AddDays(RecoveryCooldownDays)<=through)
                &&pair.Value.TrainingEnd<=through).Select(pair=>pair.Key).ToList())Personal.Remove(p);
            // Retain last booking for the season lock and summary, not old roster references.
            if(Camp!=null&&Camp.End<=through)Camp.Participants.Clear();
        }
    }

    // A prepaid legal preparation programme: scouting, mental coaching, rest
    // and nutrition. It never edits a player's ratings, contracts or injuries.
    public sealed class MatchSupportEnrollment
    {
        public int Season, Stage, Tier, GameLimit;
        public DateTime Start;
        public float CostEok;
        public readonly List<BallGame> RegularGames = new();
        public readonly List<BallGame> AppliedGames = new();
    }

    public sealed class MatchSupportQuote
    {
        public int Season, Stage, Tier, GameLimit;
        public DateTime Start;
        public float CostEok, TargetMargin;
        public string Scope, Error;
        public List<BallGame> RegularGames = new();
        public bool Available => string.IsNullOrEmpty(Error);
    }

    public sealed class MatchSupportData
    {
        private static readonly float[] Prices = { 1f, 3f, 5f, 10f, 15f };
        private static readonly float[] Targets = { .7f, 1.4f, 2.1f, 2.7f, 3f };
        public static readonly string[] Names = { "집중 분석", "경기 준비 강화", "종합 컨디션 지원", "프리미엄 시리즈 지원", "최정예 시리즈 지원" };
        public MatchSupportEnrollment Plan;
        public static float Target(int tier) => tier>=1&&tier<=5?Targets[tier-1]:0f;
        public static float Strength(int tier) => Target(tier)/3f;
        private static int SeriesLimit(int stage) => stage==3?7:stage==0?2:5;

        public MatchSupportQuote Quote(GameSession s, int tier)
        {
            var date=s.Calendar.CurrentDate.Date;
            var season=s.League.Current;
            var q=new MatchSupportQuote{Season=season.Year,Stage=-1,Tier=tier,Start=date,Scope="다음 정규시즌 경기"};
            if(tier<1||tier>5){q.Error="잘못된 지원 단계입니다.";return q;}
            var series=season.Postseason?.Current;
            if(season.Complete)
            {
                if(series==null||series.Complete||series.NextGame==null||!series.NextGame.Involves(0)||series.NextGame.Date<date)
                {q.Error="현재 우리 구단의 확정된 포스트시즌 시리즈가 없습니다.";return q;}
                q.Stage=series.Stage;q.Scope=series.Name;q.Start=series.NextGame.Date;
                q.GameLimit=Math.Max(1,SeriesLimit(series.Stage)-series.Games.Count);
                if(Plan!=null&&Plan.Season==q.Season&&Plan.Stage==q.Stage)
                    q.Error="이 시리즈의 특별지원은 이미 신청했습니다.";
            }
            else
            {
                q.RegularGames=season.Schedule.Where(g=>!g.Played&&!g.IsFutures&&g.Involves(0)&&g.Date>=date)
                    .OrderBy(g=>g.Date).Take(7).ToList();
                q.GameLimit=q.RegularGames.Count;
                if(q.GameLimit==0){q.Error="지원 가능한 정규시즌 경기가 없습니다.";return q;}
                q.Start=q.RegularGames[0].Date;
                if(Plan!=null&&Plan.Season==q.Season&&Plan.Stage==-1&&Plan.RegularGames.Any(g=>!g.Played))
                    q.Error="이미 예약된 경기 특별지원이 진행 중입니다.";
            }
            // Shortened series / late bookings use the same per-game price,
            // but there is no refund if a series ends early.
            q.CostEok=(float)Math.Round(Prices[tier-1]*q.GameLimit/7f,2,MidpointRounding.AwayFromZero);
            q.TargetMargin=Targets[tier-1]*q.GameLimit/7f;
            if(q.Error==null&&s.Finance.CashEok+.0001f<q.CostEok)q.Error="보유 현금이 부족합니다.";
            return q;
        }

        public string Buy(GameSession s,int tier,out string result)
        {
            result=null;
            var q=Quote(s,tier);
            if(!q.Available)return q.Error;
            if(!s.Finance.TrySpend(q.CostEok,s.Calendar.CurrentDate,BudgetCategory.GameOperations,"경기 특별지원 · "+q.Scope+" · "+Names[tier-1]))
                return "보유 현금이 부족합니다.";
            Plan=new MatchSupportEnrollment{Season=q.Season,Stage=q.Stage,Tier=tier,Start=q.Start,
                GameLimit=q.GameLimit,CostEok=q.CostEok};
            Plan.RegularGames.AddRange(q.RegularGames);
            result=q.Scope+" · 최대 "+q.GameLimit+"경기 · "+Names[tier-1]+" · "+q.CostEok.ToString("0.00")+"억 지출";
            return null;
        }

        // Regular games are booked by reference. Postseason games are generated
        // one at a time, so bind them to the current season and series stage.
        public float ForGame(BallGame game)
        {
            var p=Plan;
            if(p==null||game==null||game.Played||game.IsFutures||!game.Involves(0)||
                game.Date.Year!=p.Season||game.Date<p.Start||game.PostseasonStage!=p.Stage||
                p.AppliedGames.Count>=p.GameLimit||p.AppliedGames.Contains(game))return 0f;
            if(p.Stage==-1&&!p.RegularGames.Contains(game))return 0f;
            return Strength(p.Tier);
        }

        public float Consume(BallGame game)
        {
            float strength=ForGame(game);
            if(strength>0f)Plan.AppliedGames.Add(game);
            return strength;
        }

        // Max-tier target is ~3 runs of net margin over seven full games, not
        // awarded runs. Close late innings and runners in scoring position get
        // a modest extra preparation benefit; blowouts get less.
        public static float Pressure(int inning,int lead,bool scoringPosition)
        {
            int gap=Math.Abs(lead);
            if(gap>=5)return .55f;
            return (inning>=7&&gap<=1?1.35f:.85f)+(scoringPosition&&gap<=2?.10f:0f);
        }
        public static float SingleShift(float offense,float defense,int inning,int lead,bool scoringPosition) =>
            .0065f*(offense-defense)*Pressure(inning,lead,scoringPosition);
        public static float WalkShift(float offense,float defense,int inning,int lead,bool scoringPosition) =>
            .0007f*(offense-defense)*Pressure(inning,lead,scoringPosition);

        public string Status(GameSession s)
        {
            var p=Plan;
            if(p==null||p.Season!=s.League.Current.Year)return "신청 내역 없음";
            string scope=p.Stage<0?"정규시즌":p.Stage==0?"와일드카드":p.Stage==1?"준플레이오프":p.Stage==2?"플레이오프":"한국시리즈";
            var series=s.League.Current.Postseason?.Current;
            bool ended=p.Stage<0?!p.RegularGames.Any(g=>!g.Played):series==null||series.Complete||series.Stage!=p.Stage;
            return scope+" · "+Names[p.Tier-1]+" · "+p.AppliedGames.Count+"/"+p.GameLimit+"경기 적용"+(ended||p.AppliedGames.Count>=p.GameLimit?" · 종료":" · 예약/진행 중");
        }
    }

}
