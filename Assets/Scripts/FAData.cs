using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum PlayerAmbitionKind { BigLeague, Championship, RetiredNumber, PlayingTime, Money }
    public sealed class PlayerAmbitionState
    {
        public PlayerAmbitionKind Kind;
        public float Satisfaction = 60f;
        public int LastReviewedSeason;
        public string LastReport = "시즌 평가 전";
        public bool Achieved;
    }

    public enum ContractExtensionKind { None, Club, Player, Mutual, Performance }
    public enum ContractMetric
    {
        Mvp, GoldenGlove, DefenseAward, TitleHolder, Championship, Games, Starts, PlateAppearances,
        Hits, HomeRuns, Rbi, Runs, StolenBases, Average, Ops, Innings, Wins, Strikeouts, Saves, Holds, Era, Whip
    }
    public sealed class ContractIncentive
    {
        public ContractMetric Metric;
        public float Threshold, AmountEok;
    }
    public sealed class ContractTerms
    {
        public bool StarterPromise, ChampionshipPromise;
        public ContractExtensionKind Extension;
        public float ExtensionSalaryEok;
        public ContractMetric ExtensionMetric = ContractMetric.Games;
        public float ExtensionThreshold = 90f;
        public readonly List<ContractIncentive> Incentives = new();
        public float IncentiveTotal => Incentives.Sum(x => x.AmountEok);
    }
    public sealed class ContractYearResult
    {
        public int Season;
        public float PaidEok;
        public string Report;
    }
    public sealed class PlayerContractDetails
    {
        public ContractTerms Terms;
        public int StartSeason, GuaranteedEndSeason, LastSettledSeason;
        public float BaseOptionEok;
        public bool ChampionshipAchieved, ExtensionResolved, ExtensionExercised;
        public int ClubOptionDecision; // 0 undecided, 1 exercise, -1 decline
        public string ExtensionReport = "";
        public readonly List<ContractYearResult> Results = new();
    }

    public static class ContractRules
    {
        private static float Clip(float x,float lo,float hi) => Math.Max(lo,Math.Min(hi,x));
        private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        public static PlayerAmbitionKind Ambition(PlayerData p)
        {
            if (p.Ambition != null) return p.Ambition.Kind;
            int hash=GameRandom.StableHash((p.Name??"")+"|"+(p.Nationality??"")+"|ambition");
            int[] weights={p.Age<=28?32:12,25, p.Teamwork>=72?27:13, p.Age<=25?36:20,25};
            int roll=(int)((uint)hash%(uint)weights.Sum());
            for(int i=0;i<weights.Length;i++){if(roll<weights[i])return (PlayerAmbitionKind)i;roll-=weights[i];}
            return PlayerAmbitionKind.Money;
        }
        public static PlayerAmbitionState EnsureAmbition(PlayerData p) =>
            p.Ambition ??= new PlayerAmbitionState { Kind=Ambition(p) };
        public static string AmbitionLabel(PlayerData p) => Ambition(p) switch
        {
            PlayerAmbitionKind.BigLeague=>"빅리그 진출", PlayerAmbitionKind.Championship=>"우승",
            PlayerAmbitionKind.RetiredNumber=>"영구결번", PlayerAmbitionKind.PlayingTime=>"꾸준한 경기 출전", _=>"금전적 보상"
        };
        public static string AmbitionStatus(PlayerData p) => p.Ambition?.Achieved == true ? "목표 달성" :
            ClubhouseData.MoraleLabel(p.Ambition?.Satisfaction ?? 60f);
        public static string ExtensionLabel(ContractExtensionKind option) => option switch
        {
            ContractExtensionKind.Club=>"구단 옵션", ContractExtensionKind.Player=>"선수 옵션",
            ContractExtensionKind.Mutual=>"상호 옵션", ContractExtensionKind.Performance=>"성과 자동 연장", _=>"없음"
        };
        public static string MetricLabel(ContractMetric m) => m switch
        {
            ContractMetric.Mvp=>"정규시즌 MVP", ContractMetric.GoldenGlove=>"골든글러브", ContractMetric.DefenseAward=>"수비상",
            ContractMetric.TitleHolder=>"개인 타이틀", ContractMetric.Championship=>"한국시리즈 우승",
            ContractMetric.Games=>"출장 경기", ContractMetric.Starts=>"선발 등판", ContractMetric.PlateAppearances=>"타석",
            ContractMetric.Hits=>"안타", ContractMetric.HomeRuns=>"홈런", ContractMetric.Rbi=>"타점", ContractMetric.Runs=>"득점",
            ContractMetric.StolenBases=>"도루", ContractMetric.Average=>"타율", ContractMetric.Ops=>"OPS",
            ContractMetric.Innings=>"투구 이닝", ContractMetric.Wins=>"승리", ContractMetric.Strikeouts=>"탈삼진",
            ContractMetric.Saves=>"세이브", ContractMetric.Holds=>"홀드", ContractMetric.Era=>"ERA", ContractMetric.Whip=>"WHIP", _=>"-"
        };
        public static bool IsAward(ContractMetric m) => (int)m <= (int)ContractMetric.Championship;
        public static bool LowIsBetter(ContractMetric m) => m==ContractMetric.Era||m==ContractMetric.Whip;
        public static bool Rate(ContractMetric m)=>m==ContractMetric.Average||m==ContractMetric.Ops||LowIsBetter(m);
        public static float DefaultThreshold(ContractMetric m,PlayerData p) => m switch
        {
            ContractMetric.Games=>p.IsPitcher?(p.PrimaryPosition=="SP"?24f:45f):100f,
            ContractMetric.Starts=>24f,ContractMetric.PlateAppearances=>400f,ContractMetric.Hits=>120f,
            ContractMetric.HomeRuns=>20f,ContractMetric.Rbi=>70f,ContractMetric.Runs=>70f,ContractMetric.StolenBases=>20f,
            ContractMetric.Average=>.300f,ContractMetric.Ops=>.800f,ContractMetric.Innings=>150f,ContractMetric.Wins=>10f,
            ContractMetric.Strikeouts=>100f,ContractMetric.Saves=>20f,ContractMetric.Holds=>20f,ContractMetric.Era=>3.5f,ContractMetric.Whip=>1.2f,_=>0f
        };
        public static bool MetricAllowed(PlayerData p, ContractMetric m)
        {
            if(!Enum.IsDefined(typeof(ContractMetric),m)) return false;
            if(m==ContractMetric.DefenseAward) return !p.IsPitcher && p.PrimaryPosition!="DH";
            if(IsAward(m)||m==ContractMetric.Games) return true;
            return p.IsPitcher ? m==ContractMetric.Starts||(int)m>=(int)ContractMetric.Innings :
                (int)m>=(int)ContractMetric.PlateAppearances&&(int)m<=(int)ContractMetric.Ops;
        }
        public static ContractMetric[] Metrics(PlayerData p) => ((ContractMetric[])Enum.GetValues(typeof(ContractMetric))).Where(m=>MetricAllowed(p,m)).ToArray();
        private static float MaxThreshold(ContractMetric m) => m switch
        {
            ContractMetric.Games=>144,ContractMetric.Starts=>60,ContractMetric.PlateAppearances=>800,
            ContractMetric.Hits=>300,ContractMetric.HomeRuns=>100,ContractMetric.Rbi=>250,ContractMetric.Runs=>250,
            ContractMetric.StolenBases=>150,ContractMetric.Average=>1,ContractMetric.Ops=>5,
            ContractMetric.Innings=>300,ContractMetric.Wins=>40,ContractMetric.Strikeouts=>400,
            ContractMetric.Saves=>70,ContractMetric.Holds=>70,ContractMetric.Era=>20,ContractMetric.Whip=>5,_=>0
        };
        public static bool ValidMetric(PlayerData p,ContractMetric m,float threshold) => MetricAllowed(p,m)&&Finite(threshold)&&
            (IsAward(m)?threshold==0f:threshold>0f&&threshold<=MaxThreshold(m)&&(Rate(m)||m==ContractMetric.Innings||threshold==(float)Math.Floor(threshold)));
        public static string ConditionLabel(ContractMetric m,float threshold) => MetricLabel(m)+(IsAward(m)?" 수상·달성":
            " "+threshold.ToString(Rate(m)?"0.000":"0.##")+(LowIsBetter(m)?" 이하":" 이상"));
        public static ContractTerms Clone(ContractTerms t)
        {
            if(t==null)return null;
            var result=new ContractTerms{StarterPromise=t.StarterPromise,ChampionshipPromise=t.ChampionshipPromise,
                Extension=t.Extension,ExtensionSalaryEok=t.ExtensionSalaryEok,ExtensionMetric=t.ExtensionMetric,ExtensionThreshold=t.ExtensionThreshold};
            foreach(var x in t.Incentives) result.Incentives.Add(new ContractIncentive{Metric=x.Metric,Threshold=x.Threshold,AmountEok=x.AmountEok});
            return result;
        }
        public static ContractTerms Recommend(PlayerData p,float salary)
        {
            var ambition=Ambition(p);
            var t=new ContractTerms{StarterPromise=ambition==PlayerAmbitionKind.PlayingTime,ChampionshipPromise=ambition==PlayerAmbitionKind.Championship};
            // AI and the initial counteroffer also use the new terms. Keep the guaranteed
            // contract primary; the option year and incentive have limited expected value.
            if(salary>=1f)
            {
                var metric=p.IsPitcher?(p.PrimaryPosition=="SP"?ContractMetric.Innings:p.PrimaryPosition=="CP"?ContractMetric.Saves:ContractMetric.Holds):ContractMetric.PlateAppearances;
                t.Incentives.Add(new ContractIncentive{Metric=metric,Threshold=DefaultThreshold(metric,p),AmountEok=(float)Math.Round(salary*.08f,2)});
                if(ambition==PlayerAmbitionKind.BigLeague||ambition==PlayerAmbitionKind.Money)t.Extension=ContractExtensionKind.Player;
                else if(ambition==PlayerAmbitionKind.RetiredNumber)t.Extension=ContractExtensionKind.Mutual;
                else if(p.Age>=32)t.Extension=ContractExtensionKind.Club;
                if(t.Extension!=ContractExtensionKind.None)t.ExtensionSalaryEok=salary;
            }
            return t;
        }
        public static string Validate(PlayerData p,ContractTerms t,float salary,float baseOption,int years,int year=LeagueEconomy.BaseYear)
        {
            if(t==null)return null;
            if(p.IsForeignPlayer)return "외국인 단년 계약은 기존 외국인 총액 규정으로 협상합니다.";
            if(!Finite(salary)||salary<LeagueEconomy.MinimumDomesticSalary(year)||years<1||years>6||!Finite(baseOption)||baseOption<0f)return "유효하지 않은 기본 계약 조건입니다.";
            if(t.Incentives.Count>6)return "연간 세부 성과급은 최대 6개까지 설정할 수 있습니다.";
            foreach(var x in t.Incentives)
                if(x==null||!ValidMetric(p,x.Metric,x.Threshold)||!Finite(x.AmountEok)||x.AmountEok<=0f)
                    return "성과급 조건과 금액을 확인하세요. 타율·ERA·WHIP 등은 규정 타석/이닝을 적용합니다.";
            if(t.Incentives.GroupBy(x=>x.Metric).Any(g=>g.Count()>1))return "동일한 성과급 지표는 하나만 지정할 수 있습니다.";
            if(baseOption+t.IncentiveTotal>salary+.0001f)return "연간 기본 옵션과 세부 성과급 합계는 연봉 이하여야 합니다.";
            if(!Enum.IsDefined(typeof(ContractExtensionKind),t.Extension))return "연장 옵션 유형이 잘못되었습니다.";
            if(t.Extension!=ContractExtensionKind.None)
            {
                if(!Finite(t.ExtensionSalaryEok)||t.ExtensionSalaryEok<LeagueEconomy.MinimumDomesticSalary(year)||t.ExtensionSalaryEok>1000f||
                    baseOption+t.IncentiveTotal>t.ExtensionSalaryEok+.0001f)return "연장 연봉은 "+LeagueEconomy.MinimumDomesticSalary(year).ToString("0.00")+"~1000억이며 연간 성과급 합계 이상이어야 합니다.";
                if(t.Extension==ContractExtensionKind.Performance&&!ValidMetric(p,t.ExtensionMetric,t.ExtensionThreshold))
                    return "자동 연장 성적 기준을 확인하세요.";
            }
            return null;
        }
        public static string TermsText(ContractTerms t)
        {
            if(t==null)return "기본 계약";
            var parts=new List<string>();
            if(t.StarterPromise)parts.Add("주전·주요 보직 약속");
            if(t.ChampionshipPromise)parts.Add("보장 기간 내 우승 약속");
            if(t.Incentives.Count>0)parts.Add("세부 성과급 "+t.Incentives.Count+"개 / 연 "+t.IncentiveTotal.ToString("0.00")+"억");
            if(t.Extension!=ContractExtensionKind.None)parts.Add(ExtensionLabel(t.Extension)+" +1년 / "+t.ExtensionSalaryEok.ToString("0.00")+"억"+
                (t.Extension==ContractExtensionKind.Performance?" ("+ConditionLabel(t.ExtensionMetric,t.ExtensionThreshold)+")":""));
            return parts.Count==0?"별도 약속 없음":string.Join(" · ",parts);
        }
        public static void Apply(PlayerData p,ContractTerms t,int start,int years,float baseOption)
        {
            EnsureAmbition(p);
            p.ContractDetails=t==null?null:new PlayerContractDetails{Terms=Clone(t),StartSeason=start,GuaranteedEndSeason=start+years-1,BaseOptionEok=baseOption};
            p.FAAnnualOptionEok=baseOption+(t?.IncentiveTotal??0f);
        }
        public static bool ActiveDetails(PlayerData p,int year) => p.ContractDetails?.Terms!=null&&p.ContractYears>0&&
            p.ContractDetails.StartSeason<=year&&year<=p.ContractDetails.GuaranteedEndSeason+(p.ContractDetails.ExtensionExercised?1:0);
        public static float PreferenceFactor(PlayerData p,FAOffer offer,bool sameClub,bool contender,bool positionNeed)
        {
            var t=offer.Terms;
            float factor=1f;
            switch(Ambition(p))
            {
                case PlayerAmbitionKind.BigLeague:
                    factor+=offer.Years<=2? .075f:offer.Years>=5?-.075f:0f;
                    if(t?.Extension==ContractExtensionKind.Player)factor+=.04f;
                    if(t?.Extension==ContractExtensionKind.Club)factor-=.04f;
                    break;
                case PlayerAmbitionKind.Championship:
                    factor+=(contender? .07f:0f)+(t?.ChampionshipPromise==true? .055f:0f);break;
                case PlayerAmbitionKind.RetiredNumber:
                    factor+=(sameClub? .07f:0f)+Math.Min(.05f,(offer.Years-1)*.01f);break;
                case PlayerAmbitionKind.PlayingTime:
                    factor+=(positionNeed? .04f:0f)+(t?.StarterPromise==true? .085f:0f);break;
                case PlayerAmbitionKind.Money:
                    factor+=.04f*offer.Guaranteed/Math.Max(.33f,offer.Maximum);break;
            }
            return Clip(factor,.87f,1.18f);
        }
        public static bool WonAward(LeagueSeason season,PlayerData p,ContractMetric m)
        {
            if(season?.Awards==null)return false;
            if(m==ContractMetric.Mvp)return season.Awards.Mvp?.Player==p;
            return season.Awards.Awards.Any(a=>a.Winners.Any(w=>w.Player==p)&&
                (m==ContractMetric.GoldenGlove?a.Category.StartsWith("골든글러브",StringComparison.Ordinal):
                 m==ContractMetric.DefenseAward?a.Category.StartsWith("수비상",StringComparison.Ordinal):
                 m==ContractMetric.TitleHolder&&TitleCategories.Contains(a.Category)));
        }
        private static readonly string[] TitleCategories={"타율","출루율","장타율","안타","홈런","타점","득점","도루","평균자책점","다승","승률","탈삼진","세이브","홀드"};
        public static float? MetricValue(LeagueSeason season,PlayerData p,int clubId,ContractMetric m)
        {
            if(season==null||!season.Complete)return null;
            var r=season.Record(p);
            if(m==ContractMetric.Championship)return season.Postseason?.Champion?.Id==clubId&&r!=null&&
                (r.LastClubId==clubId||r.ClubSplits?.ContainsKey(clubId)==true)?1f:0f;
            if(IsAward(m))return WonAward(season,p,m)?1f:0f;
            if(r==null)return null;
            var b=r.Batting;var a=r.Pitching;
            return m switch
            {
                ContractMetric.Games=>p.IsPitcher?r.PitchingGames:r.BattingGames,ContractMetric.Starts=>a.Starts,
                ContractMetric.PlateAppearances=>b.PA,ContractMetric.Hits=>b.H,ContractMetric.HomeRuns=>b.HR,
                ContractMetric.Rbi=>b.RBI,ContractMetric.Runs=>b.R,ContractMetric.StolenBases=>b.SB,
                ContractMetric.Average=>b.PA>=ChampionshipAwards.QualifiedPA?(float?)b.AVG:null,
                ContractMetric.Ops=>b.PA>=ChampionshipAwards.QualifiedPA?(float?)b.OPS:null,
                ContractMetric.Innings=>a.Outs/3f,ContractMetric.Wins=>a.W,ContractMetric.Strikeouts=>a.K,
                ContractMetric.Saves=>a.Saves,ContractMetric.Holds=>a.Holds,
                ContractMetric.Era=>a.Outs>=ChampionshipAwards.QualifiedOuts?(float?)a.ERA:null,
                ContractMetric.Whip=>a.Outs>=ChampionshipAwards.QualifiedOuts?(float?)a.WHIP:null,_=>null
            };
        }
        public static bool Met(LeagueSeason season,PlayerData p,int clubId,ContractMetric m,float threshold)
        {
            var value=MetricValue(season,p,clubId,m);
            return value.HasValue&&(IsAward(m)?value.Value>=1f:LowIsBetter(m)?value.Value<=threshold+.0001f:value.Value>=threshold-.0001f);
        }
        public static float Paid(PlayerData p,LeagueSeason season,int year,int clubId)
        {
            if(!ActiveDetails(p,year))return 0f;
            var d=p.ContractDetails;
            if(season==null||!season.Complete)return 0f;
            float amount=p.RegistrationSeason==year&&p.RegistrationDays>=RosterManagement.RegistrationDaysPerSeason?d.BaseOptionEok:0f;
            return amount+d.Terms.Incentives.Where(x=>Met(season,p,clubId,x.Metric,x.Threshold)).Sum(x=>x.AmountEok);
        }
        // Actual lineup/rotation usage, ignoring forfeits and unavailable games.
        public static bool? RoleMet(LeagueSeason season,PlayerData p,int clubId,InjuryData injuries)
        {
            if(season==null||!season.Complete||clubId<0)return null;
            var joined=p.ClubIdentity?.ClubId==clubId?p.ClubIdentity.Joined:default;
            var games=season.Schedule.Where(g=>g.Played&&!g.Forfeit&&g.Involves(clubId)&&g.Date>=joined&&
                !MilitaryRules.IsServing(p,g.Date)&&(injuries==null||!injuries.IsUnavailable(p,g.Date))).ToList();
            if(games.Count<15)return null;
            int count=0;
            foreach(var g in games)
            {
                bool home=g.Home.Id==clubId;
                if(p.IsPitcher)
                {
                    var arms=home?g.HomePitchers:g.AwayPitchers;
                    if(arms.Any(a=>a.Player==p&&(p.PrimaryPosition!="SP"||a.Starts>0)))count++;
                }
                else
                {
                    var bats=home?g.HomeBatters:g.AwayBatters;
                    if(bats.Any(b=>b.Player==p&&(b.EntryRole=="선발"||b.LineupSlot>0&&b.EntryInning==1)))count++;
                }
            }
            return count>=Math.Ceiling(games.Count*(p.IsPitcher?(p.PrimaryPosition=="SP"? .15f:.27f):.58f));
        }
        private static void Mood(PlayerData p,float satisfaction,float unrest,string concern)
        {
            var m=ClubhouseData.Profile(p);
            m.Morale=Clip(m.Morale+satisfaction,0f,100f);m.Unrest=Clip(m.Unrest+unrest,0f,100f);
            if(unrest>0f&&!string.IsNullOrEmpty(concern))m.Concern=concern;
            if(m.Unrest>=77f&&m.ManagerTrust<48f&&m.Role!=RoleExpectation.Development)m.TradeRequest=true;
        }
        public static void ReviewAmbition(PlayerData p,LeagueSeason season,int clubId,DateTime date,float bonus,InjuryData injuries)
        {
            if(season==null||!season.Complete||p.Retired||p.ContractYears<=0||MilitaryRules.IsServing(p,date))return;
            var s=EnsureAmbition(p);if(s.LastReviewedSeason>=season.Year)return;s.LastReviewedSeason=season.Year;
            var r=season.Record(p);bool champion=season.Postseason?.Champion?.Id==clubId;
            bool? satisfied=null;string report="";
            switch(s.Kind)
            {
                case PlayerAmbitionKind.BigLeague:
                    satisfied=r!=null&&(p.IsPitcher?r.Pitching.Outs>=240&&r.Pitching.ERA<=3.8f||r.Pitching.Saves>=20:r.Batting.PA>=350&&r.Batting.OPS>=.82f);
                    report=satisfied==true?"해외 진출에 유리한 성적":"빅리그 도전을 위한 성적 부족";
                    if(p.ContractYears>=4&&p.ContractDetails?.Terms?.Extension!=ContractExtensionKind.Player){satisfied=false;report+=" · 장기 계약에 부담";}
                    break;
                case PlayerAmbitionKind.Championship:
                    satisfied=champion; if(champion)s.Achieved=true;report=champion?"우승 목표 달성":"우승 목표 미달";break;
                case PlayerAmbitionKind.RetiredNumber:
                    satisfied=TeamCulture.Tenure(p,date)>=3f&&r!=null&&(p.IsPitcher?r.Pitching.Outs>=90:r.Batting.PA>=150);
                    report=satisfied==true?"구단 역사에 기여 중":"구단 기록·장기 활약 필요";break;
                case PlayerAmbitionKind.PlayingTime:
                    bool? role=RoleMet(season,p,clubId,injuries);
                    satisfied=role;report=role==true?"기대 출전 충족":role==false?"출전 기회 부족":"부상·기회 표본 부족";break;
                default:
                    satisfied=p.SalaryEok+bonus>=RosterManagement.AskingSalary(p,date.Year)*.95f;
                    report=satisfied==true?"보상 수준 만족":"보상 수준 불만";break;
            }
            if(satisfied.HasValue)
            {
                s.Satisfaction=Clip(s.Satisfaction+(satisfied.Value?9f:-11f),0f,100f);
                Mood(p,satisfied.Value?2f:-2.5f,satisfied.Value?-2f:4f,satisfied.Value?"":"야망 · "+report);
            }
            s.LastReport=report;
        }

        public static string Settle(PlayerData p,LeagueSeason season,int clubId,DateTime date,float paid,InjuryData injuries)
        {
            if(!ActiveDetails(p,date.Year))return "";
            var d=p.ContractDetails;if(d.LastSettledSeason>=date.Year)return "";
            d.LastSettledSeason=date.Year;
            var lines=new List<string>();
            if(d.BaseOptionEok>0f)lines.Add("등록 옵션 "+(p.RegistrationSeason==date.Year&&p.RegistrationDays>=RosterManagement.RegistrationDaysPerSeason?"충족":"미충족"));
            foreach(var x in d.Terms.Incentives)lines.Add(ConditionLabel(x.Metric,x.Threshold)+" "+(Met(season,p,clubId,x.Metric,x.Threshold)?"충족":"미충족"));
            if(d.Terms.StarterPromise)
            {
                var success=RoleMet(season,p,clubId,injuries);
                lines.Add("주전 약속 "+(success==true?"충족":success==false?"미충족":"표본 부족·유예"));
                if(success.HasValue)Mood(p,success.Value?3f:-8f,success.Value?-3f:14f,success.Value?"":"계약상 주전 약속 불이행");
            }
            if(d.Terms.ChampionshipPromise)
            {
                if(season?.Postseason?.Champion?.Id==clubId)d.ChampionshipAchieved=true;
                if(d.ChampionshipAchieved)lines.Add("우승 약속 충족");
                else if(p.ContractYears==1&&date.Year==d.GuaranteedEndSeason&&season?.Complete==true)
                {lines.Add("우승 약속 불이행");Mood(p,-8f,16f,"계약 기간 내 우승 약속 불이행");}
                else lines.Add("우승 약속 진행 중");
            }
            string report=string.Join(" / ",lines);
            d.Results.Add(new ContractYearResult{Season=date.Year,PaidEok=paid,Report=report});
            return report;
        }

        public static string DecisionProblem(PlayerData p,DateTime date)
        {
            var d=p.ContractDetails;
            if(p.IsForeignPlayer||d?.Terms==null||d.ExtensionResolved||
                (d.Terms.Extension!=ContractExtensionKind.Club&&d.Terms.Extension!=ContractExtensionKind.Mutual))
                return "구단이 행사할 수 있는 연장 옵션이 없습니다.";
            if(p.ContractYears!=1||d.GuaranteedEndSeason!=date.Year||date.Month==12)
                return "보장 계약의 마지막 시즌 종료 전 결정할 수 있습니다.";
            return null;
        }
        public static string Decide(PlayerData p,DateTime date,bool exercise)
        {
            string problem=DecisionProblem(p,date);if(problem!=null)return problem;
            p.ContractDetails.ClubOptionDecision=exercise?1:-1;
            return null;
        }
        public static bool TryExtension(PlayerData p,LeagueSeason season,int clubId,DateTime date,bool own,float aiPayroll,float aiBudget)
        {
            var d=p.ContractDetails;
            if(p.IsForeignPlayer||p.Retired||p.ContractYears!=1||d?.Terms==null||d.ExtensionResolved||
               d.Terms.Extension==ContractExtensionKind.None||date.Year<d.GuaranteedEndSeason)return false;
            d.ExtensionResolved=true;
            float salary=d.Terms.ExtensionSalaryEok;
            float market=RosterManagement.AskingSalary(p,date.Year+1);
            bool clubWants=own?d.ClubOptionDecision==1:
                salary<=market*1.12f&&aiPayroll-p.SalaryEok+salary<=aiBudget;
            bool playerWants=salary>=market*(Ambition(p)==PlayerAmbitionKind.BigLeague? .98f:.88f)&&
                (p.Ambition?.Satisfaction??60f)>=30f;
            bool exercised=d.Terms.Extension switch
            {
                ContractExtensionKind.Club=>clubWants,ContractExtensionKind.Player=>playerWants,
                ContractExtensionKind.Mutual=>clubWants&&playerWants,
                ContractExtensionKind.Performance=>Met(season,p,clubId,d.Terms.ExtensionMetric,d.Terms.ExtensionThreshold),_=>false
            };
            d.ExtensionReport=ExtensionLabel(d.Terms.Extension)+(exercised?" 행사 · 1년 연장":" 미행사 · 보장 계약 종료");
            if(!exercised)return false;
            d.ExtensionExercised=true;
            p.PriorSeasonSalaryEok=p.SalaryEok;p.SalaryEffectiveSeason=date.Year+1;p.SalaryEok=salary;
            p.ContractYears=1;p.RenewalPendingSeason=0;p.AnnualSigningBonusEok=0f;
            return true;
        }
    }

    public sealed class FAOffer
    {
        public int Years;
        public float SalaryEok;
        public float BonusEok;
        public float OptionEok;
        public ContractTerms Terms;
        public float AnnualOptions => OptionEok + (Terms?.IncentiveTotal ?? 0f);
        public float Guaranteed => Years * SalaryEok + BonusEok;
        public float Maximum => Guaranteed + Years * AnnualOptions + (Terms != null && Terms.Extension != ContractExtensionKind.None ? Terms.ExtensionSalaryEok + AnnualOptions : 0f);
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
        public int CounterRounds;
        public List<FABid> CounterBids = new();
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
        public PlayerData Player;
    }

    public sealed class FAMarket
    {
        private readonly RosterData _own;
        private readonly FinanceData _finance;
        private readonly TradeMarket _trade;
        private readonly Dictionary<TradeClub, int> _rivalAcquisitions = new();
        private int _ownAcquisitions;
        private int _lastSeasonClosed;
        // Achievements use confirmed owner submissions and signed base-term FA value.
        private int _ownSuperiorBids;
        private Dictionary<int, double> _ownFAContractTotals = new();
        public int OwnSuperiorBids => _ownSuperiorBids;
        public double OwnFAContractTotalEok(int season) =>
            _ownFAContractTotals != null && _ownFAContractTotals.TryGetValue(season, out double total) ? total : 0d;
        public double BestOwnFAWindowTotalEok => _ownFAContractTotals == null ? 0d : _ownFAContractTotals.Values.DefaultIfEmpty(0d).Max();

        private void AddOwnFAContractValue(int season, double value)
        {
            if (season < DynastyEnding.StartYear || value <= 0d || double.IsNaN(value) || double.IsInfinity(value)) return;
            _ownFAContractTotals ??= new Dictionary<int, double>();
            _ownFAContractTotals[season] = OwnFAContractTotalEok(season) + value;
        }

        // Pre-v54 saves never tracked bid submissions. Only signed FA deals can
        // be recovered from history; the bid counter starts from zero.
        public void BackfillOwnFAContractTotals(string ownName)
        {
            _ownFAContractTotals = new Dictionary<int, double>();
            if (string.IsNullOrWhiteSpace(ownName)) return;
            var pattern = new System.Text.RegularExpressions.Regex(
                @"(?:^| · )(\d+)년 / 연봉 ([\d.,]+)억 / 계약금 ([\d.,]+)억 / 연간 옵션(?: 최대)? ([\d.,]+)억");
            foreach (var record in History)
            {
                string headline = record.Headline ?? "";
                int sep = headline.IndexOf(" / ", StringComparison.Ordinal);
                if (sep <= 0) continue;
                string buyer = headline.Substring(sep + 3);
                if (buyer != ownName + " 이적" && buyer != ownName + " 재계약") continue;
                int season = record.Date.Month == 12 ? record.Date.Year + 1 : record.Date.Year;
                var deal = record.Player?.CareerFADeals?.LastOrDefault(d => d.Season == season &&
                    d.Signed.Date == record.Date.Date && d.ClubName == ownName);
                if (deal != null)
                {
                    AddOwnFAContractValue(season, Math.Round((double)deal.MaximumEok, 4));
                    continue;
                }
                // Legacy records contain displayed contract values, not a precise
                // ledger. Recover only the documented initial term and options.
                var match = pattern.Match(record.Detail ?? "");
                if (!match.Success || !int.TryParse(match.Groups[1].Value, out int years) || years < 1 || years > 6) continue;
                bool Number(int i, out double amount) => double.TryParse(match.Groups[i].Value,
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out amount) &&
                    amount >= 0d && !double.IsNaN(amount) && !double.IsInfinity(amount);
                if (Number(2, out double salary) && Number(3, out double bonus) && Number(4, out double options))
                    AddOwnFAContractValue(season, Math.Round(years * (salary + options) + bonus, 4));
            }
        }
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
        private static float PaidOption(PlayerData p, int year, LeagueSeason season, int clubId) =>
            p.ContractDetails != null ? ContractRules.Paid(p,season,year,clubId) :
            p.FAAnnualOptionEok > 0f && p.RegistrationSeason == year &&
            p.RegistrationDays >= RosterManagement.RegistrationDaysPerSeason && Ability(p) >= 68f ? p.FAAnnualOptionEok : 0f;
        private static float Round(float x) => (float)Math.Round(x, 1);
        private static float RankingSalary(PlayerData p) => p.FARankingSalaryHistory.Count == 0 ? p.SalaryEok : p.FARankingSalaryHistory.Average();
        private static bool IsRanked(PlayerData p) => !p.IsForeignPlayer && p.FAContractsSigned == 0;
        public string OriginName(FACandidate c, string ownName) => c.IsOwn ? ownName : c.Origin.Name;
        public static string OfferText(FAOffer offer) => offer.Years + "년 / 연봉 " + offer.SalaryEok.ToString("0.0") +
            "억 / 계약금 " + offer.BonusEok.ToString("0.0") + "억 / 연간 옵션 최대 " + offer.AnnualOptions.ToString("0.0") + "억" +
            (offer.Terms == null ? "" : " · " + ContractRules.TermsText(offer.Terms));

        public static string FirstGrade(int local, int overall)
        {
            int l = local <= 3 ? 0 : local <= 10 ? 1 : 2;
            int o = overall <= 0 ? 2 : overall <= 30 ? 0 : overall <= 60 ? 1 : 2;
            if (Math.Abs(l - o) == 2) return "B";
            int result = Math.Max(l, o);
            return result == 0 ? "A" : result == 1 ? "B" : "C";
        }

        private void Declare(List<(PlayerData Player, TradeClub Club)> selected, DateTime? expiration = null,
            LeagueSimulation league=null, Dictionary<LeagueSeason,LeagueAnalytics> batch=null)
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
            var declared = new List<FACandidate>();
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
                int years = SalaryNegotiationData.RecommendedFAYears(p);
                ContractRules.EnsureAmbition(p);
                if (ContractRules.Ambition(p) == PlayerAmbitionKind.BigLeague && p.Age <= 31) years = Math.Min(2,years);
                float annual = SalaryNegotiationData.FAAnnualSalary(p,WindowYear,years,league,batch);
                var offer = MarketOffer(p, years, annual);
                var preferences = new[] { "보장액 우선", "장기 계약", "원소속 선호", "즉시전력 대우" };
                int style = (p.Teamwork + p.Age + p.Professionalism) % preferences.Length;
                var candidate = new FACandidate { Player = p, Origin = item.Club, Grade = grade, PreviousSalaryEok = p.SalaryEok,
                    Asking = offer, Preference = preferences[style], PreviousContractEnd = expiration ?? new DateTime(WindowYear - 1, 12, 1) };
                Candidates.Add(candidate);
                declared.Add(candidate);
                // 승인 FA는 계약 대기 상태로 분리하여 이중 소속과 미계약 연봉 지출을 막는다.
                var roster = Roster(item.Club);
                roster.FirstTeam.Remove(p);
                roster.SecondTeam.Remove(p);
                p.ContractYears = 0;
                p.RenewalPendingSeason = 0;
            }
            // All expiring players must leave the rosters first. Every virtual bid
            // sees the same FA pool, free payroll and acquisition limits.
            DeclaredCount = Candidates.Count;
            foreach (var candidate in declared)
                candidate.Asking = MarketAsking(candidate, candidate.Asking.SalaryEok, 0f);
            foreach (var candidate in Candidates.Except(declared))
            {
                var revised = MarketAsking(candidate, ReferenceAnnual(candidate, league, batch), 0f);
                if (revised.SalaryEok < candidate.Asking.SalaryEok) candidate.Asking = revised;
            }
        }

        public void RestoreReturnedCandidate(FACandidate c)
        {
            if(c==null||c.Player==null||c.Player.Retired||Candidates.Any(x=>x.Player==c.Player))return;
            Candidates.Add(c);DeclaredCount=Math.Max(DeclaredCount,Candidates.Count);
        }

        public static int ProtectionLimit(FACandidate c) => c.Grade == "A" ? 20 : c.Grade == "B" ? 25 : 0;
        public List<PlayerData> ProtectionPool(TradeClub club = null)
            => Players(Roster(club)).Where(p => !p.IsForeignPlayer && !p.Retired && (p.ContractYears > 0 || p.RenewalPendingSeason > 0) && !MilitaryRules.IsServing(p) && !p.FACompensationReserved && !p.PostingNegotiation && p.DraftEntrySeason <= WindowYear && p.FAProtectionExemptSeason != WindowYear)
                .OrderByDescending(ProtectionValue).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();

        private float ProtectionValue(PlayerData p)
            => Ability(p) + Math.Max(0, 30 - p.Age) * Math.Max(0, p.Growth - 50) / 35f - p.SalaryEok / LeagueEconomy.SalaryIndex(WindowYear) * 0.7f;
        public List<PlayerData> RecommendedProtection(FACandidate entry, TradeClub club = null)
            => ProtectionPool(club).Take(ProtectionLimit(entry)).ToList();

        private float CompensationValue(PlayerData p, TradeClub origin)
        {
            int depth = Players(Roster(origin)).Count(x => !x.Retired && !MilitaryRules.IsServing(x) && x.PrimaryPosition == p.PrimaryPosition);
            return CompensationValue(p, depth);
        }
        private float CompensationValue(PlayerData p, int depth)
        {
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
        private void MoveCompensationPlayer(PlayerData player, TradeClub buyer, TradeClub origin, int season, DateTime date)
        {
            var from = Roster(buyer);
            bool wasFirst = from.FirstTeam.Remove(player);
            from.SecondTeam.Remove(player);
            player.FAProtectionExemptSeason = season;
            player.FACompensationReserved = false;
            if (wasFirst) Roster(origin).AddToFirstTeam(player);
            else Roster(origin).AddToSecondTeam(player);
            if (origin == null && buyer != null)
                JoiningCeremony.Record(_finance.DifficultySession, player, date, "FA 보상선수 · " + buyer.Name,
                    JoiningCeremony.InheritedContract(player), "새로운 팀에서 제 가치를 증명하겠습니다. 팬 여러분, 잘 부탁드립니다.");
        }
        public string ResolveCompensation(PendingFACompensation pending, PlayerData selected, DateTime date)
        {
            if (!PendingCompensations.Contains(pending)) return "이미 처리한 보상입니다.";
            if (selected != null && !CanSelectCompensation(pending, selected)) return "선택할 수 없는 선수이거나 국내 선수 정원이 부족합니다.";
            float cash = selected == null ? pending.CashOnly : pending.PlayerCash;
            _finance.ReceiveFACompensation(date,cash,pending.Entry.Player.Name);
            ChangeCash(pending.Buyer, pending.CashOnly - cash);
            if (selected != null) MoveCompensationPlayer(selected, pending.Buyer, null, pending.Season, date);
            foreach (var p in pending.EligiblePlayers) p.FACompensationReserved = false;
            PendingCompensations.Remove(pending);
            History.Add(new FARecord { Date = date, Headline = pending.Entry.Player.Name + " FA 보상 확정",
                Detail = pending.Buyer.Name + " → 우리 구단 · " + cash.ToString("0.0") + "억" + (selected == null ? " (현금)" : " + " + selected.Name) });
            var session = _finance.DifficultySession;
            if (session != null)
                session.Newsroom?.RecordFACompensation(session, History.Count - 1, date, pending.Entry.Player.Name,
                    session.ClubName, pending.Buyer.Name, cash.ToString("0.00"), selected?.Name, selected, pending.Entry.Grade);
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
            => Compensation(c,buyer,protectedPlayers,null);

        private FACompensation Compensation(FACandidate c, TradeClub buyer, IReadOnlyCollection<PlayerData> protectedPlayers, List<PlayerData> pool)
        {
            if (c.Origin == buyer) return new FACompensation();
            if (c.Grade == "C") return new FACompensation { CashEok = Round(c.PreviousSalaryEok * 1.5f) };
            var depth = Players(Roster(c.Origin)).Where(x => !x.Retired && !MilitaryRules.IsServing(x)).ToLookup(x => x.PrimaryPosition);
            var ranked = (pool ?? ProtectionPool(buyer)).Where(p => !protectedPlayers.Contains(p))
                .Select(p => (Player:p, Value:CompensationValue(p,depth[p.PrimaryPosition].Count())))
                .OrderByDescending(x=>x.Value).FirstOrDefault();
            var best = ranked.Player;
            float cashOnly = CashOnly(c);
            float playerCash = PlayerCash(c);
            // 원소속 단장이 보상선수의 가치와 추가 현금의 가치를 비교해 선택한다.
            float playerValue = ranked.Value;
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
        private float Payroll(TradeClub club) => Players(Roster(club)).Where(p => p.ContractYears > 0 && !p.Retired).Sum(p => p.SalaryEok + p.FAAnnualOptionEok);
        private static float CommittedPayroll(PlayerData p) => p != null && p.ContractYears > 0 && !p.Retired ? p.SalaryEok + p.FAAnnualOptionEok : 0f;

        private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        // Capacity is immutable only during a single bid probe. Do not carry it
        // across player actions: cash, roster, protection and payroll may change.
        private sealed class BidCapacity
        {
            public string Problem;
            public FACompensation Compensation;
            public float Cash, Payroll;
            public DomesticCapOfferProjection Cap;
            public RivalOperations.FACapPlan CapPlan;
        }

        private static float CapAnnualCost(FAOffer offer) =>
            offer.SalaryEok + offer.BonusEok / offer.Years + offer.AnnualOptions;

        private static bool FitsOfferCap(BidCapacity capacity, FAOffer offer) =>
            capacity.Cap == null || capacity.Cap.Project(CapAnnualCost(offer)) <= capacity.CapPlan.OfferLimit + .001f;

        private string Validate(FACandidate c, TradeClub buyer, FAOffer offer, IReadOnlyCollection<PlayerData> protection, BidCapacity prepared = null)
        {
            if (!Candidates.Contains(c)) return "이미 계약을 체결했거나 시장에 없는 선수입니다.";
            if (offer == null || offer.Years < 1 || offer.Years > 6 || !Finite(offer.SalaryEok) || !Finite(offer.BonusEok) ||
                !Finite(offer.OptionEok) || offer.SalaryEok < LeagueEconomy.MinimumDomesticSalary(WindowYear) || offer.SalaryEok > 1000f || offer.BonusEok < 0f || offer.BonusEok > 5000f ||
                offer.OptionEok < 0f || offer.OptionEok > offer.SalaryEok)
                return "계약은 1~6년, 연봉 " + LeagueEconomy.MinimumDomesticSalary(WindowYear).ToString("0.00") + "억 이상, 계약금 0 이상, 연간 옵션은 연봉 이하여야 합니다.";
            string termsProblem = ContractRules.Validate(c.Player,offer.Terms,offer.SalaryEok,offer.OptionEok,offer.Years,WindowYear);
            if (termsProblem != null) return termsProblem;
            var capacity = prepared ?? PrepareBidCapacity(c,buyer,protection);
            if (capacity.Problem != null) return capacity.Problem;
            var compensation = capacity.Compensation;
            if (capacity.Cash + 0.0001f < offer.BonusEok + compensation.CashEok + (buyer == null ? 0f : 10f)) return "계약금과 FA 보상금을 지불할 현금이 부족합니다.";
            if (buyer != null && capacity.Payroll + offer.SalaryEok + offer.AnnualOptions - CommittedPayroll(compensation.Player)
                > buyer.PayrollBudgetEok + 0.001f) return "상대 구단의 선수단 예산을 초과합니다.";
            if (buyer != null && capacity.Cap != null &&
                capacity.Cap.Project(CapAnnualCost(offer)) > capacity.CapPlan.HardLimit + .001f)
                return "AI 구단의 샐러리캡 투자 한도를 초과합니다.";
            return null;
        }

        private BidCapacity PrepareBidCapacity(FACandidate c, TradeClub buyer, IReadOnlyCollection<PlayerData> protection,
            List<PlayerData> pool = null, RivalOperations.FARecruitment? assessment = null)
        {
            if (buyer != null && PendingCompensations.Any(p => p.Buyer == buyer))
                return new BidCapacity{Problem="기존 FA 보상 확정 후 다음 FA를 영입할 수 있습니다."};
            if (buyer != c.Origin)
            {
                if (Acquisitions(buyer) >= ExternalLimit) return new BidCapacity{Problem="이번 FA 시장의 외부 영입 한도를 모두 사용했습니다."};
                pool ??= ProtectionPool(buyer);
                int limit = Math.Min(pool.Count, ProtectionLimit(c));
                if (limit > 0 && (protection == null || protection.Count != limit ||
                    protection.Distinct().Count() != limit || protection.Any(p => !pool.Contains(p))))
                    return new BidCapacity{Problem="보호선수 명단을 다시 확인하세요."};
            }
            var compensation = PlayerChoicePending(c, buyer) ? new FACompensation { CashEok = CashOnly(c) } :
                Compensation(c, buyer, protection ?? Array.Empty<PlayerData>(),pool);
            if (RosterManagement.DomesticCount(Roster(buyer)) + 1 - (compensation.Player == null ? 0 : 1) > RosterManagement.DomesticLimit)
                return new BidCapacity{Problem="계약 후 영입 구단의 국내 선수 정원 68명을 초과합니다."};
            if (buyer != c.Origin && compensation.Player != null && RosterManagement.DomesticCount(Roster(c.Origin)) + 1 > RosterManagement.DomesticLimit)
                return new BidCapacity{Problem="보상선수 이동 후 원소속 구단의 국내 선수 정원을 초과합니다."};
            var capacity = new BidCapacity { Compensation=compensation, Cash=Cash(buyer), Payroll=buyer==null?0f:Payroll(buyer) };
            if (buyer != null)
            {
                capacity.Cap = _finance.PrepareDomesticCapOffer(buyer.Roster, WindowYear, compensation.Player, c.Player);
                capacity.CapPlan = RivalOperations.PlanFACap(buyer, assessment ?? RivalOperations.AssessFA(buyer,c,c.Asking.Years),
                    capacity.Cap, _finance.GetDomesticCapBand(WindowYear), WindowYear);
            }
            return capacity;
        }

        private float Score(FACandidate c, TradeClub buyer, FAOffer offer)
        {
            var league = _finance.DifficultySession?.League;
            float score = offer.Guaranteed + offer.Years *
                SalaryNegotiationData.ValuedAnnualOptions(c.Player, league, WindowYear, offer.Terms, offer.OptionEok);
            score += SalaryNegotiationData.ValuedExtension(c.Player, league, WindowYear, offer.Terms, offer.SalaryEok);
            if (c.Preference == "장기 계약") score *= 1f + 0.035f * (offer.Years - 1);
            if (c.Preference == "보장액 우선") score += offer.BonusEok * 0.12f;
            if (c.Preference == "원소속 선호" && buyer == c.Origin) score *= 1.12f;
            if (c.Preference == "즉시전력 대우" && RivalOperations.IsPriorityPosition(buyer, c.Player)) score *= 1.10f;
            int id = buyer == null ? 0 : league?.Clubs.FirstOrDefault(x=>x.Rival==buyer)?.Id ?? -1;
            var ranked = league?.LastCompleted?.Ranked();
            bool contender = ranked != null && ranked.Take(4).Any(x=>x.Club.Id==id);
            bool need = buyer != null ? RivalOperations.IsPriorityPosition(buyer, c.Player) :
                Roster(buyer).FirstTeam.Count(p=>p.PrimaryPosition==c.Player.PrimaryPosition) <= 1;
            return score * ContractRules.PreferenceFactor(c.Player,offer,buyer==c.Origin,contender,need);
        }

        private FAOffer MarketOffer(PlayerData p, int years, float annual)
        {
            annual = Math.Max(LeagueEconomy.MinimumDomesticSalary(WindowYear), Math.Min(1000f, Round(annual)));
            return new FAOffer { Years = years, SalaryEok = annual,
                BonusEok = Math.Min(5000f, Round(annual * years * .32f)),
                OptionEok = Round(annual * .15f), Terms = ContractRules.Recommend(p, annual) };
        }

        private float ReferenceAnnual(FACandidate c, LeagueSimulation league, Dictionary<LeagueSeason, LeagueAnalytics> batch = null)
            => SalaryNegotiationData.FAAnnualSalary(c.Player, WindowYear, c.Asking.Years, league, batch);

        private sealed class RivalBidPlan
        {
            public FABid Opening, Ceiling;
            public List<PlayerData> Protection;
            public BidCapacity Capacity;
        }

        // Each club has its own independent, affordable ceiling. Recompute when
        // market conditions change; never reserve cash or roster slots for offers.
        private List<RivalBidPlan> RivalPlans(FACandidate c, float reference, bool includeCeiling)
        {
            var plans = new List<RivalBidPlan>();
            int years = c.Asking.Years;
            float minimum = LeagueEconomy.MinimumDomesticSalary(WindowYear);
            foreach (var club in _trade.Clubs)
            {
                if (RivalOperations.InRecovery(club, WindowYear) || club.CashEok < 10f || club.PayrollBudgetEok < minimum) continue;
                var assessment = RivalOperations.AssessFA(club, c, years);
                if (assessment.Interest <= 0f) continue;
                var pool = ProtectionPool(club);
                var protection = pool.Take(ProtectionLimit(c)).ToList();
                var capacity = PrepareBidCapacity(c, club, protection, pool, assessment);
                if (capacity.Problem != null) continue;
                float cash = capacity.Cash - capacity.Compensation.CashEok - 10f;
                float payroll = club.PayrollBudgetEok - capacity.Payroll + CommittedPayroll(capacity.Compensation.Player);
                if (cash < 0f || payroll < minimum) continue;
                // Market appraisal remains independent of the agent's asking
                // price. Allocate only a portion of both cap room and wage budget.
                var budget = capacity.CapPlan;
                float allocatedPayroll = payroll * budget.Allocation;
                float grossCapCost = capacity.Cap.MaximumIncomingCost(budget.OfferLimit);
                // A generous provisional annual bound (rounding and low-salary
                // incentives differ); exact contract validation follows every probe.
                float maxCapAnnual = (grossCapCost + .10f) / 1.47f;
                float maximum = Math.Min(reference * assessment.Interest * budget.PriceFactor,
                    Math.Min(maxCapAnnual, Math.Min((cash + .04f) / (years * .32f), (allocatedPayroll + .001f) / 1.23f)));
                if (maximum < minimum)
                {
                    // Legal minimum can be an exact non-tenth value. Only allow
                    // it when market value and actual allocated costs cover it.
                    if (reference * assessment.Interest * budget.PriceFactor < minimum) continue;
                    maximum = minimum;
                }

                FABid Probe(float annual)
                {
                    for (int attempt = 0; attempt < 8; attempt++)
                    {
                        float rounded = Math.Max(minimum, (float)Math.Floor(annual * 10d + .0001d) / 10f);
                        var offer = MarketOffer(c.Player, years, rounded);
                        if (offer.SalaryEok + offer.AnnualOptions <= allocatedPayroll + .001f &&
                            FitsOfferCap(capacity, offer) && Validate(c, club, offer, protection, capacity) == null)
                            return new FABid { Club = club, Offer = offer };
                        if (rounded <= minimum) break;
                        annual = attempt == 6 ? minimum : Math.Max(minimum, Math.Min(annual * .92f, rounded - .1f));
                    }
                    return null;
                }

                // Leave a real bargaining margin below the feasible budget ceiling.
                var ceiling = Probe(maximum);
                if (ceiling == null) continue;
                var opening = Probe(Math.Max(minimum, ceiling.Offer.SalaryEok * .88f)) ?? ceiling;
                plans.Add(new RivalBidPlan { Opening = opening, Ceiling = includeCeiling ? ceiling : opening,
                    Capacity = capacity, Protection = protection });
            }
            return plans;
        }

        private List<FABid> VirtualRivalBids(FACandidate c, float reference) =>
            RivalPlans(c, reference, false).Select(p => p.Opening).ToList();

        // Opening demand follows the highest feasible virtual bid, with a small
        // bargaining margin. If the market passes entirely, the player starts lower
        // and becomes cheaper as the deadline approaches.
        private FAOffer MarketAsking(FACandidate c, float reference, float elapsed)
        {
            var bids = VirtualRivalBids(c, reference);
            float top = bids.Count == 0 ? reference * (.55f - .20f * elapsed) :
                bids.Max(b => b.Offer.SalaryEok) * (1f + .07f * (1f - elapsed));
            return MarketOffer(c.Player, c.Asking.Years, top);
        }

        private float MarketElapsed(DateTime date)
        {
            var opening = OpeningDate(WindowYear - 1);
            var deadline = DeadlineDate(WindowYear);
            return Math.Max(0f, Math.Min(1f, (float)((date.Date - opening).TotalDays /
                Math.Max(1d, (deadline - opening).TotalDays))));
        }

        // Reprice at market milestones, including candidates carried over in old saves.
        // Idempotent for the same market conditions; never modify a signed contract.
        public void RefreshMarketQuotes(DateTime date, LeagueSimulation league = null,
            Dictionary<LeagueSeason, LeagueAnalytics> batch = null)
        {
            if (!IsOpen(date)) return;
            league ??= _finance.DifficultySession?.League;
            batch ??= new Dictionary<LeagueSeason, LeagueAnalytics>();
            float elapsed = MarketElapsed(date);
            foreach (var c in Candidates)
            {
                var revised = MarketAsking(c, ReferenceAnnual(c, league, batch), elapsed);
                if (revised.SalaryEok < c.Asking.SalaryEok) c.Asking = revised;
            }
        }

        public FABid BestRivalBid(DateTime date, FACandidate c) => RivalBids(date, c).FirstOrDefault();

        private IEnumerable<FABid> FeasibleCounterBids(FACandidate c) =>
            (c.CounterBids ?? new List<FABid>()).Where(b => b != null && b.Club != null &&
                _trade.Clubs.Contains(b.Club) &&
                Validate(c, b.Club, b.Offer, RecommendedProtection(c, b.Club)) == null);

        private List<FABid> RankedBids(FACandidate c, IEnumerable<FABid> bids) =>
            bids.GroupBy(b => b.Club).Select(g => g.OrderByDescending(b => Score(c, b.Club, b.Offer)).First())
                .OrderByDescending(b => Score(c, b.Club, b.Offer)).ToList();

        // One leading offer per club. Actual counters win ties with projections.
        // Opening the UI never advances an auction or changes saved state.
        public List<FABid> RivalBids(DateTime date, FACandidate c)
        {
            if (!IsOpen(date) || !Candidates.Contains(c)) return new List<FABid>();
            return RankedBids(c, FeasibleCounterBids(c).Concat(
                VirtualRivalBids(c, ReferenceAnnual(c, _finance.DifficultySession?.League))));
        }

        public const int MaxCounterRounds = 3;
        private const float MinimumRaise = 1.015f;

        // Find the smallest feasible winning raise, not the club's full budget.
        private FABid RaiseBid(FACandidate c, RivalBidPlan plan, float leadingScore)
        {
            var maximum = plan.Ceiling;
            float target = leadingScore * MinimumRaise;
            if (Score(c, maximum.Club, maximum.Offer) <= target) return null;
            if (Score(c, plan.Opening.Club, plan.Opening.Offer) > target) return plan.Opening;
            float lo = plan.Opening.Offer.SalaryEok, hi = maximum.Offer.SalaryEok;
            var winner = maximum.Offer;
            for (int i = 0; i < 12 && hi - lo > .05f; i++)
            {
                float mid = (lo + hi) * .5f;
                var offer = MarketOffer(c.Player, maximum.Offer.Years, mid);
                if (Score(c, maximum.Club, offer) > target &&
                    FitsOfferCap(plan.Capacity, offer) &&
                    Validate(c, maximum.Club, offer, plan.Protection, plan.Capacity) == null)
                { winner = offer; hi = mid; }
                else lo = mid;
            }
            return new FABid { Club = maximum.Club, Offer = winner };
        }

        // Lower ceilings bid first, then stronger clubs may overbid them. Each
        // club can raise at most once per sweep; a leading club never bids itself up.
        private List<FABid> CounterSweep(FACandidate c, List<RivalBidPlan> plans, float score, TradeClub leader)
        {
            var raised = new List<FABid>();
            foreach (var plan in plans.OrderBy(p => Score(c, p.Ceiling.Club, p.Ceiling.Offer)))
            {
                if (plan.Opening.Club == leader) continue;
                var bid = RaiseBid(c, plan, score);
                if (bid == null) continue;
                raised.Add(bid);
                leader = bid.Club;
                score = Score(c, bid.Club, bid.Offer);
            }
            return raised;
        }

        private List<FABid> TryCounterOffers(FACandidate c, FAOffer playerOffer)
        {
            if (c.CounterRounds >= MaxCounterRounds) return new List<FABid>();
            var plans = RivalPlans(c, ReferenceAnnual(c, _finance.DifficultySession?.League), true);
            // Review already requires beating every feasible actual offer. A
            // virtual leader can still turn its opening into a real bid here.
            var raised = CounterSweep(c, plans, Score(c, null, playerOffer), null);
            if (raised.Count == 0) return raised;
            c.CounterBids ??= new List<FABid>();
            foreach (var bid in raised)
            {
                c.CounterBids.RemoveAll(b => b != null && b.Club == bid.Club);
                c.CounterBids.Add(bid);
            }
            c.CounterRounds++;
            return raised;
        }

        // AI-only signing dates use the same auction even when the player never
        // negotiates. Start from all opening/standing bids and allow bounded sweeps.
        private FABid ResolveRivalAuction(FACandidate c, LeagueSimulation league,
            Dictionary<LeagueSeason, LeagueAnalytics> batch, out int competitors, out int raises)
        {
            var plans = RivalPlans(c, ReferenceAnnual(c, league, batch), true);
            var bids = RankedBids(c, FeasibleCounterBids(c).Concat(plans.Select(p => p.Opening)));
            competitors = bids.Count;
            raises = 0;
            var leader = bids.FirstOrDefault();
            if (leader == null || competitors < 2) return leader;
            for (int round = 0; round < MaxCounterRounds; round++)
            {
                var raised = CounterSweep(c, plans, Score(c, leader.Club, leader.Offer), leader.Club);
                if (raised.Count == 0) break;
                raises += raised.Count;
                leader = raised.Last();
            }
            return leader;
        }

        public string Review(DateTime date, FACandidate c, FAOffer offer, IReadOnlyCollection<PlayerData> protection, int negotiation, string difficulty)
            => Review(date, c, offer, protection, negotiation, difficulty, out _);

        private string Review(DateTime date, FACandidate c, FAOffer offer, IReadOnlyCollection<PlayerData> protection, int negotiation, string difficulty, out bool superiorBid)
        {
            superiorBid = false;
            if (!IsOpen(date)) return ClosedMessage;
            string problem = Validate(c, null, offer, protection);
            if (problem != null) return problem;
            var best = BestRivalBid(date, c);
            float score = Score(c, null, offer);
            float premium = DifficultyRules.FAPremium(difficulty);
            float elapsed = MarketElapsed(date);
            float concession = Math.Max(0f, negotiation - 50) * .0018f;
            // With real competition, the player's reservation price approaches the
            // best offer; without bidders the negotiating window is much wider.
            float rate = (best == null ? .80f - .15f * elapsed : .86f - .06f * elapsed)
                + premium + PlayerAgent.FAThresholdAdjustment(c.Player) - concession;
            float floor = Score(c, null, c.Asking) * Math.Max(.60f, Math.Min(.98f, rate));
            if (score < floor) return PlayerAgent.Label(c.Player) + ": 제안을 거절했습니다. 희망 보장액과 실현 가능한 성과급, 계약 기간을 함께 고려해 조정해 보세요.";
            // Negotiation discounts may soften an initial projection, never a submitted rival bid.
            float realBest = FeasibleCounterBids(c)
                .Select(b => Score(c, b.Club, b.Offer)).DefaultIfEmpty(0f).Max();
            if (realBest > 0f && score <= realBest)
                return "AI 구단의 확정 경쟁 제안보다 선수에게 유리한 조건을 제시해야 합니다.";
            float bestScore = best == null ? 0f : Score(c, best.Club, best.Offer);
            if (best != null && score < bestScore * (1f + premium * .5f - concession))
                return best.Club.Name + "의 경쟁 제안이 더 매력적입니다. 계약 조건을 개선해야 합니다.";
            superiorBid = best != null && score > bestScore + .0001f;
            return null;
        }

        public string Sign(DateTime date, string ownName, FACandidate c, FAOffer offer,
            IReadOnlyCollection<PlayerData> protection, int negotiation, string difficulty)
        {
            string problem = Review(date, c, offer, protection, negotiation, difficulty, out bool superiorBid);
            if (problem != null) return problem;
            var counters = TryCounterOffers(c, offer);
            if (counters.Count > 0)
            {
                if (superiorBid) _ownSuperiorBids++;
                var leader = counters.Last();
                return counters.Count + "개 구단 재입찰 (" + c.CounterRounds + "/" + MaxCounterRounds + ") · 최고 " + leader.Club.Name + " " +
                    OfferText(leader.Offer) + "\n" + string.Join(" · ", counters.Select(b => b.Club.Name)) + "\n계약은 아직 체결되지 않았습니다. 조건을 올리거나 다른 선수를 협상하세요.";
            }
            Complete(date, ownName, c, null, offer, protection);
            if (superiorBid) _ownSuperiorBids++;
            return null;
        }

        // The owner autopilot competes through the same validated negotiation
        // commands and counteroffers as the manual FA market.
        internal bool AutoOwnerBid(GameSession s, FACandidate c, float payrollLimit, int negotiation)
        {
            var date = s.Calendar.CurrentDate;
            if (!IsOpen(date) || !Candidates.Contains(c)) return false;
            int years = c.Asking.Years;
            float reference = ReferenceAnnual(c, s.League);
            float ceiling = Math.Min(reference * 1.18f, Math.Max(c.Asking.SalaryEok, reference) * 1.10f);
            float min = LeagueEconomy.MinimumDomesticSalary(WindowYear);
            var protection = RecommendedProtection(c);
            for (int round = 0; round < 5; round++)
            {
                float annual = Math.Max(min, c.Asking.SalaryEok * (.90f + round * .08f));
                if (annual > ceiling + .001f) break;
                var offer = MarketOffer(c.Player, years, annual);
                var comp = Compensation(c, null, protection);
                float reserve = 20f * LeagueEconomy.CostIndex(date.Year);
                if (Cash(null) - offer.BonusEok - comp.CashEok < reserve ||
                    Payroll(null) + offer.SalaryEok + offer.AnnualOptions - CommittedPayroll(comp.Player) > payrollLimit + .001f)
                    break;
                if (Sign(date, s.ClubName, c, offer, protection, negotiation, s.Difficulty) == null) return true;
            }
            return false;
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
                if(c.Origin==null)_finance.ReceiveFACompensation(date,comp.CashEok,c.Player.Name);
                else ChangeCash(c.Origin, comp.CashEok);
                if (comp.Player != null) MoveCompensationPlayer(comp.Player, buyer, c.Origin, WindowYear, date);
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
            OverseasRules.EnsureService(p);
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
            ContractRules.Apply(p,offer.Terms,WindowYear,offer.Years,offer.OptionEok);
            p.FAProtectionExemptSeason = WindowYear;
            Roster(buyer).AddToFirstTeam(p);
            Candidates.Remove(c);
            string fromName = OriginName(c, ownName);
            string buyerName = buyer == null ? ownName : buyer.Name;
            CareerPayHistory.RecordFA(p, date, WindowYear, buyerName, offer);
            if (_finance.DifficultySession is GameSession fanSession)
            {
                if (external) SettleFranchiseDeparture(fanSession, c, date);
                else if (offer.Years >= 3)
                {
                    int originId = buyer == null ? 0 : (fanSession.League.Clubs.FirstOrDefault(x => x.Rival == buyer)?.Id ?? -1);
                    if (originId >= 0 && p.ClubIdentity?.ClubId == originId && TeamCulture.FranchiseLevel(p, date) > 0)
                        fanSession.Business.RecordFranchiseHonor(originId,date,p.Name + " 프랜차이즈 장기계약",2f);
                }
            }
            if (buyer == null)
                AddOwnFAContractValue(WindowYear, Math.Round(offer.Years * ((double)offer.SalaryEok + offer.AnnualOptions) + offer.BonusEok, 4));
            History.Add(new FARecord { Date = date, Player = p, Headline = p.Name + " / " + buyerName + (external ? " 이적" : " 재계약"),
                Detail = fromName + " → " + buyerName + " · " + OfferText(offer) +
                    (manual ? " · 보상 선택 대기 (FA 시장에서 3일 이내 선택)" : external ? " · 보상금 " + comp.CashEok.ToString("0.0") + "억" +
                    (comp.Player == null ? "" : " + " + comp.Player.Name) : " · 원소속 재계약") });
            // Manual compensation is reported only once the selection is actually resolved.
            if (external && !manual && _finance.DifficultySession is GameSession session)
                session.Newsroom?.RecordFACompensation(session, History.Count - 1, date, p.Name,
                    fromName, buyerName, comp.CashEok.ToString("0.00"), comp.Player?.Name, comp.Player, c.Grade);
            if (external && buyer == null)
                JoiningCeremony.Record(_finance.DifficultySession, p, date, "FA 이적 · " + fromName,
                    WindowYear + "년부터 적용\n" + OfferText(offer),
                    "저를 믿고 선택해 주신 구단과 팬 여러분께 감사드립니다. 함께 우승을 향해 나아가겠습니다.");
        }

        private static void SettleFranchiseDeparture(GameSession session, FACandidate candidate, DateTime date)
        {
            int originId = candidate.Origin == null ? 0 : (session.League.Clubs.FirstOrDefault(t => t.Rival == candidate.Origin)?.Id ?? -1);
            var p = candidate.Player;
            if (originId < 0 || p.ClubIdentity?.ClubId != originId) return;
            int level = TeamCulture.FranchiseLevel(p,date);
            if (level > 0) session.Business.FranchiseDeparture(originId,date,level);
            // Prevent double penalties when the ordinary roster-capture runs.
            p.ClubIdentity.ClubId = -1;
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
                _finance.InitializeDomesticCapBand(date.Year, Teams().Select(Roster));
                foreach (var candidate in Candidates)
                {
                    candidate.CounterRounds = 0;
                    candidate.CounterBids = new List<FABid>();
                }
                float ownOptions = 0f;
                int ownSettled = 0, ownPaid = 0;
                var season = league?.Seasons.FirstOrDefault(x=>x.Year==date.Year);
                var renewalAnalytics = new Dictionary<LeagueSeason, LeagueAnalytics>();
                foreach (var club in Teams())
                {
                    var roster = Roster(club);
                    foreach (var player in Players(roster)) CareerPayHistory.CaptureContract(player, date.Year);
                    int clubId = club == null ? 0 : (league?.Clubs.FirstOrDefault(c => c.Rival == club)?.Id ?? -1);
                    var paidOptions = Players(roster).Distinct().ToDictionary(p=>p,p=>!p.IsForeignPlayer && !MilitaryRules.IsServing(p,date) && p.ContractYears>0 && p.SalaryEffectiveSeason<=date.Year ? PaidOption(p,date.Year,season,clubId) : 0f);
                    // Freeze the actual year-end top-40 including only paid performance options, before expired players leave.
                    FinanceData.CaptureFranchiseRegistration(roster, clubId, date);
                    _finance.SettleDomesticCap(roster, date.Year, paidOptions);
                    // Reserve two months of minimum operating liquidity. A lower-cap
                    // under-spend is partly redistributed to players, not a debt spiral.
                    float reserve = 20f * LeagueEconomy.CostIndex(date.Year);
                    float affordable = Math.Max(0f, Cash(club) - reserve);
                    var charges = _finance.SettleDomesticCapCharges(roster, date.Year, date, affordable);
                    float floorPaid = charges.Distribution;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    DevBalanceReport.RecordFloorDistribution(league, date.Year, clubId, floorPaid);
#endif
                    if (floorPaid > 0f)
                    {
                        ChangeCash(club, -floorPaid);
                        const string distribution = "국내 샐러리캡 하한 미달 선수단 분배금";
                        if (club == null)
                        {
                            _finance.Budget.Record(date, BudgetCategory.PlayerPayroll, floorPaid, distribution);
                            History.Add(new FARecord { Date = date, Headline = date.Year + "년 샐러리캡 하한 선수단 분배",
                                Detail = ownName + " · 선수단 분배금 " + floorPaid.ToString("0.00") + "억 (기존 연봉 변경 없음)" });
                        }
                        else operations?.RecordDomesticCapPenalty(date, clubId, distribution, floorPaid);
                    }
                    float domesticFine = charges.Fine;
                    if (domesticFine > 0f)
                    {
                        string kind = roster.DomesticCapUpperStreak > 0 ? "국내 샐러리캡 상한 초과 제재금" : "국내 샐러리캡 하한 미달 제재금";
                        ChangeCash(club, -domesticFine);
                        if (club == null) _finance.Budget.Record(date, BudgetCategory.PlayerPayroll, domesticFine, kind);
                        else operations?.RecordDomesticCapPenalty(date, clubId, kind, domesticFine);
                    }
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
                    foreach (var p in Players(roster).ToList())
                    {
                        if (p.DraftEntrySeason > date.Year || p.SalaryEffectiveSeason > date.Year) continue;
                        ContractRules.ReviewAmbition(p,season,clubId,date,paidOptions[p],league?.Injuries);
                        if (p.IsForeignPlayer)
                        {
                            // Every foreign (including Asian-quota) contract is for one season.
                            // A contract already signed for the upcoming year must not expire twice.
                            if (p.SalaryEffectiveSeason > date.Year) continue;
                            p.Age++;
                            p.ContractYears = 0;
                            if (career != null && league != null && career.TryRetireFromRoster(p, roster, clubId, league, date, _finance.DifficultySession)) continue;
                            if (operations != null && league != null && operations.TryNonRenewal(p, club, clubId, league, date, tryouts)) continue;
                            RosterManagement.CloseExpiredContract(p, true, WindowYear);
                            if (club == null)
                            {
                                if (roster.FirstTeam.Remove(p) && !roster.SecondTeam.Contains(p)) roster.SecondTeam.Add(p);
                            }
                            else if (RosterManagement.TryRenewRivalForeign(club, p, league, date, renewalAnalytics)) operations?.RecordRenewal(date, clubId, p);
                            else operations?.RecordRenewalDeclined(date, clubId, p);
                            continue;
                        }
                        if (MilitaryRules.IsServing(p, date))
                        {
                            if(p.ContractDetails!=null && p.ContractDetails.StartSeason<=date.Year && p.ContractYears>0) p.ContractDetails.GuaranteedEndSeason++;
                            p.Age++;
                            RosterManagement.CreditRegistrationSeason(p, date.Year);
                            continue; // preserve the remaining contract and registration record during service
                        }
                        float paid = paidOptions[p];
                        string contractReport=ContractRules.Settle(p,season,clubId,date,paid,league?.Injuries);
                        if (club == null && (!string.IsNullOrEmpty(contractReport) || paid > 0f)) ownSettled++;
                        ChangeCash(club, -paid);
                        if (club == null)
                        {
                            ownOptions += paid;
                            if (paid > 0f) ownPaid++;
                            _finance.Budget.Record(date, BudgetCategory.PlayerPayroll, paid, "선수 계약 성과급 · " + p.Name);
                        }
                        p.FARankingSalaryHistory.Add(p.SalaryEok + paid);
                        if (p.FARankingSalaryHistory.Count > 3) p.FARankingSalaryHistory.RemoveAt(0);
                        p.Age++;
                        RosterManagement.CreditRegistrationSeason(p, date.Year);
                        if (ContractRules.TryExtension(p,season,clubId,date,club==null,club==null?0f:Payroll(club),club?.PayrollBudgetEok??0f))
                        {
                            History.Add(new FARecord{Date=date,Player=p,Headline=p.Name+" 연장 옵션 행사",Detail=(club==null?ownName:club.Name)+" · "+p.ContractDetails.ExtensionReport+" / 연봉 "+p.SalaryEok.ToString("0.00")+"억"});
                            continue;
                        }
                        if (p.ContractYears==1 && p.ContractDetails?.ExtensionResolved==true && !p.ContractDetails.ExtensionExercised && club==null)
                            History.Add(new FARecord{Date=date,Player=p,Headline=p.Name+" 연장 옵션 종료",Detail=ownName+" · "+p.ContractDetails.ExtensionReport});
                        p.ContractYears = Math.Max(0, p.ContractYears - 1);
                        if (p.ContractYears > 0) continue;
                        p.FAAnnualOptionEok = 0f;
                        p.AnnualSigningBonusEok = 0f;
                        if (career != null && league != null && career.TryRetireFromRoster(p, roster, clubId, league, date, _finance.DifficultySession)) continue;
                        if (Eligible(p)) newlyEligible.Add((p, club));
                        else if (operations == null || league == null || !operations.TryNonRenewal(p, club, clubId, league, date, tryouts))
                        {
                            RosterManagement.CloseExpiredContract(p, club == null, WindowYear, league, club?.Negotiation ?? 50, renewalAnalytics,
                                club != null && RivalOperations.InRecovery(club, WindowYear));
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
                if (ownSettled > 0)
                    History.Add(new FARecord { Date = date, Headline = date.Year + "년 선수단 성과급 일괄 정산",
                        Detail = ownName + " · 정산 대상 " + ownSettled + "명 / 지급 선수 " + ownPaid +
                            "명 / 총 지급액 " + ownOptions.ToString("0.00") + "억\n선수별 계약 조건 및 달성 기록은 프로필 계약에서 확인할 수 있습니다." });
                // All ten clubs are settled before fixing the next season's band.
                _finance.InitializeDomesticCapBand(WindowYear, Teams().Select(Roster));
                Declare(newlyEligible,date,league,renewalAnalytics);
                DeclaredCount = Candidates.Count;
                close = "\n\nFA 공시 " + newlyEligible.Count + "명 / 시장 미계약 " + Candidates.Count +
                    "명\n시즌 성과 옵션 지급 " + ownOptions.ToString("0.0") + "억" +
                    "\n국내 샐러리캡 결산 " + _own.DomesticCapSettledEok.ToString("0.00") + "억 / 제재금 " + _own.DomesticCapPenaltyEok.ToString("0.00") + "억" +
                    "\n다음 시즌 샐러리캡 하한 " + _finance.GetDomesticCapBand(WindowYear).LowerEok.ToString("0.0") + "억 / 상한 " + _finance.GetDomesticCapBand(WindowYear).UpperEok.ToString("0.0") + "억" +
                    (_own.FranchiseCapSettledExemptionEok > 0f ? " · 예외 선수 " + _own.FranchiseCapSettledName +
                        " / " + _own.FranchiseCapSettledExemptionEok.ToString("0.00") + "억 제외" : "") +
                    "\n외국인 재계약 대기 " + Players(_own).Count(p => p.IsForeignPlayer && p.RenewalPendingSeason == WindowYear) +
                    "명 · 3월 24일까지 계약 또는 포기 (외국인 시장)";
            }
            else if (IsOpen(date) && (date.Date == new DateTime(date.Year, 2, 1) || date.Date == DeadlineDate(date.Year)))
            {
                var marketLeague = league ?? _finance.DifficultySession?.League;
                var marketAnalytics = new Dictionary<LeagueSeason, LeagueAnalytics>();
                RefreshMarketQuotes(date, marketLeague, marketAnalytics);
                // 진행할 때 상대 구단들이 실제 계약한다. 원소속 FA도 경쟁 대상이다.
                int limit = date.Month == 2 ? Math.Max(1, Candidates.Count / 3) : Candidates.Count;
                foreach (var c in Candidates.OrderByDescending(p => p.Asking.Guaranteed).ToList())
                {
                    if (limit <= 0) break;
                    var bid = ResolveRivalAuction(c, marketLeague, marketAnalytics, out int competitors, out int raises);
                    if (bid == null) continue;
                    if (date.Month == 2 && Score(c, bid.Club, bid.Offer) < Score(c, c.Origin, c.Asking) * 0.90f) continue;
                    Complete(date, ownName, c, bid.Club, bid.Offer, RecommendedProtection(c, bid.Club));
                    if (competitors > 1) History[History.Count - 1].Detail += " · 경쟁 " + competitors + "개 구단 / 재입찰 " + raises + "건";
                    if (operations != null && league != null)
                        operations.RecordFA(date, league.Clubs.FirstOrDefault(team => team.Rival == bid.Club)?.Id ?? -1, c, bid.Offer);
                    limit--;
                }
                if (date.Date == DeadlineDate(date.Year) && _finance.DifficultySession is GameSession fanSession)
                    foreach (var unsigned in Candidates) SettleFranchiseDeparture(fanSession,unsigned,date);
            }
            else if (IsOpen(date) && date.Day == 1)
                RefreshMarketQuotes(date, league);
            int signed = date.Month == 12 ? 0 : History.Count - before;
            return close + (signed > 0 ? "\n\nAI 구단 FA 계약 " + signed + "건 체결 (FA 거래 내역에서 확인)" : "") +
                (PendingCompensations.Count > 0 ? "\nFA 보상 직접 선택 대기 " + PendingCompensations.Count + "건 (선수수급 → FA 시장)" : "");
        }
    }
}



