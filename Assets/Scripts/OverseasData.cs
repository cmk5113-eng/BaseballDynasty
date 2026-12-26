using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum OverseasRoute { Posting, JapanTransfer, FreeAgency }
    public enum OverseasLeague { Major, Minor, Japan }
    public enum OverseasStatus { Requested, Negotiating, Rejected, Failed, Cancelled, Abroad, AwaitingReturn, Returned, Retired }

    public sealed class OverseasOffer
    {
        public string Club;
        public OverseasLeague League;
        public int Years, GuaranteedUsd, SigningBonusUsd, FeeUsd;
        public int Acceptance; // fixed estimate, not a fresh random roll
        public float FeeEok => ForeignPlayerMarket.UsdToEok(FeeUsd);
        public string LeagueLabel => League==OverseasLeague.Major?"MLB":League==OverseasLeague.Minor?"미국 마이너":"일본 프로리그";
        public string Summary => Club+" ("+LeagueLabel+") · "+Years+"년 / 보장 "+GuaranteedUsd.ToString("N0")+" USD"+(League==OverseasLeague.Minor?" (계약금)":"")+
            " / 이적료 "+FeeEok.ToString("N2")+"억 / 선수 수락 전망 "+Acceptance+"%";
    }

    public sealed class OverseasCase
    {
        public PlayerData Player;
        public int OriginClubId, Offseason, LastAgedSeason;
        public OverseasRoute Route;
        public OverseasStatus Status;
        public DateTime Requested, Opened, Deadline, Resolved, ContractEnd;
        public readonly List<OverseasOffer> Offers=new();
        public OverseasOffer Accepted;
        public FACandidate OriginalFA; // domestic FA rights/compensation restored upon return
        public float PreviousSalaryEok, FeeEok;
        public int Merit;
        public string Detail="";
        // A player's accepted overseas club is distinct from the domestic club retaining return rights.
        public string SearchClubLabel => Status==OverseasStatus.AwaitingReturn
            ? "복귀 협상 · "+(Accepted?.Club??"해외 구단")
            : (Accepted==null?"해외 활동 중":Accepted.LeagueLabel+" · "+Accepted.Club);
        public bool Pending => Status==OverseasStatus.Requested||Status==OverseasStatus.Negotiating;
        public bool Away => Status==OverseasStatus.Abroad||Status==OverseasStatus.AwaitingReturn;
        public string RouteLabel => Route==OverseasRoute.Posting?"MLB 포스팅":Route==OverseasRoute.JapanTransfer?"일본 구단 양도":"해외 FA";
        public string StatusLabel => Status switch
        {
            OverseasStatus.Requested=>"구단 승인 대기", OverseasStatus.Negotiating=>"해외 계약 협상", OverseasStatus.Rejected=>"구단 거절",
            OverseasStatus.Failed=>"협상 결렬", OverseasStatus.Cancelled=>"취소", OverseasStatus.Abroad=>"해외 활동 중",
            OverseasStatus.AwaitingReturn=>"원소속 복귀 협상", OverseasStatus.Returned=>"국내 복귀", _=>"현역 은퇴"
        };
    }

    public static class OverseasRules
    {
        public const int RequiredSeasons=7;
        public static int Offseason(DateTime date)=>date.Month>=11?date.Year:date.Year-1;
        public static DateTime Opening(int year)=>new DateTime(year,11,1);
        public static DateTime Closing(int year)=>new DateTime(year,12,5);
        public static bool PostingOpen(DateTime date)=>date.Date>=Opening(date.Year)&&date.Date<=Closing(date.Year);

        // Domestic FA registration time is reset when a new FA contract is signed.
        // Keep an independent lifetime count using the same registration-credit rules.
        public static int Credited(PlayerData p)=>p.PostingServiceSeasons>=0?p.PostingServiceSeasons:
            Math.Max(0,p.ServiceSeasons)+(p.FAContractsSigned>0?(p.IsCollegeGraduate?7:8)+4*(p.FAContractsSigned-1):0);
        public static void EnsureService(PlayerData p) { if(p.PostingServiceSeasons<0)p.PostingServiceSeasons=Credited(p); }
        public static int Projected(PlayerData p,DateTime date)
        {
            int service=Credited(p),carry=p.ServiceCarryDays;
            int days=p.RegistrationSeason==date.Year?p.RegistrationDays:0;
            int required=RosterManagement.RegistrationDaysPerSeason;
            if(days>=required)service++;
            else {carry+=days;if(carry>=required){service++;carry-=required;}}
            if(carry>0&&carry<required&&p.NationalFAPoints>=required-carry)service++;
            return service;
        }
        // MLB guaranteed-contract release fee, in USD. No future contingent bonuses
        // assumed, and no payment for a true unrestricted FA.
        public static int PostingFeeUsd(int guaranteed,int minorSigningBonus=0,bool minor=false)
        {
            if(minor)return (int)Math.Round(Math.Max(0,minorSigningBonus)*.25d,MidpointRounding.AwayFromZero);
            double g=Math.Max(0,guaranteed);
            return (int)Math.Round(Math.Min(g,25000000d)*.20d+Math.Min(Math.Max(0d,g-25000000d),25000000d)*.175d+
                Math.Max(0d,g-50000000d)*.15d,MidpointRounding.AwayFromZero);
        }
        public static bool MilitaryAvailable(PlayerData p)=>p.MilitaryState==MilitaryDuty.Completed||p.MilitaryState==MilitaryDuty.Exempt;
        public static int Merit(GameSession s,PlayerData p,int year)
        {
            var record=s.League.Seasons.Where(y=>y.Year<=year).OrderByDescending(y=>y.Year).Take(2)
                .Select(y=>y.Record(p)).FirstOrDefault(r=>r!=null&&(p.IsPitcher?r.Pitching.Outs>=90:r.Batting.PA>=120));
            float value;
            if(record==null)
            {
                // Opening rosters have no pre-start game history. Their existing
                // player-level scouting estimate is deliberately conservative.
                value=p.IsPitcher?(p.Stuff+p.Control+p.Velocity+p.Stamina)/4f:(p.Contact+p.Power+p.Discipline+p.Athleticism)/4f;
                value-=4f;
            }
            else if(p.IsPitcher)
            {
                var a=record.Pitching;
                value=48f+(4.5f-a.ERA)*7f+a.K*.065f+a.W*.55f+a.Saves*.30f+a.Holds*.15f+Math.Min(6f,a.Outs/75f);
                if(a.Outs<150)value-=7f;
            }
            else
            {
                var b=record.Batting;
                value=48f+(b.OPS-.65f)*65f+b.HR*.36f+b.SB*.13f+Math.Min(8f,b.PA/65f);
                if(b.PA<250)value-=8f;
            }
            value-=Math.Max(0,p.Age-30)*2.2f;
            return (int)Math.Round(Math.Max(0f,Math.Min(100f,value)));
        }
    }

    public sealed class OverseasData
    {
        public readonly List<OverseasCase> Cases=new();
        private static readonly string[] US={"뉴욕 메트로스","보스턴 하버스","시카고 릴레이스","로스앤젤레스 스타스","샌프란시스코 골든스","시애틀 노스윈드","텍사스 롱혼스","애틀랜타 피치스","덴버 서밋스","샌디에이고 웨이브스"};
        private static readonly string[] JP={"도쿄 팔콘즈","오사카 웨이브스","나고야 드래곤플라이","후쿠오카 블레이즈","삿포로 스노우캣츠","요코하마 블루웨일즈"};
        public OverseasCase Active(PlayerData player)=>Cases.LastOrDefault(x=>x.Player==player&&(x.Pending||x.Away));
        public bool IsAway(PlayerData player)=>Cases.Any(x=>x.Player==player&&x.Away);
        public float Income(int club,int year)=>Cases.Where(x=>x.OriginClubId==club&&x.Accepted!=null&&x.Resolved.Year==year).Sum(x=>x.FeeEok);
        public float TotalIncome(int club)=>Cases.Where(x=>x.OriginClubId==club&&x.Accepted!=null).Sum(x=>x.FeeEok);
        public int OwnPending=>Cases.Count(x=>x.OriginClubId==0&&x.Status==OverseasStatus.Requested);
        public DateTime? NextBoundary(DateTime date)
        {
            // Requested expiry is the day after the inclusive posting deadline.
            return Cases.Where(x=>x.Pending||x.Status==OverseasStatus.Abroad)
                .Select(x=>x.Status==OverseasStatus.Requested?OverseasRules.Closing(x.Offseason).AddDays(1):x.Status==OverseasStatus.Negotiating?x.Deadline:x.ContractEnd)
                .Where(d=>d>date).Select(d=>(DateTime?)d).Min();
        }
        private static bool Owned(GameSession s,int club,PlayerData p)=>club>=0&&club<s.League.Clubs.Count&&RosterManagement.Players(s.League.Clubs[club].Roster).Contains(p);
        private static string Name(GameSession s,int club)=>club>=0&&club<s.League.Clubs.Count?s.League.Clubs[club].Name(s.ClubName):"리그";
        private bool SlotUsed(int club,int offseason)=>Cases.Any(x=>x.OriginClubId==club&&x.Offseason==offseason&&x.Route!=OverseasRoute.FreeAgency&&x.Accepted!=null);
        private bool SlotBusy(int club,int offseason,OverseasCase except=null)=>Cases.Any(x=>x!=except&&x.OriginClubId==club&&x.Offseason==offseason&&x.Route!=OverseasRoute.FreeAgency&&x.Status==OverseasStatus.Negotiating);
        private void News(GameSession s,OverseasCase c,DateTime date,string headline,string detail)
            =>s.Newsroom.Publish(date,NewsCategory.Market,headline,detail,c.OriginClubId,c.OriginClubId==0,player:c.Player);

        public string RequestProblem(GameSession s,PlayerData p,int club,DateTime date)
        {
            if(p==null||p.Retired||p.IsForeignPlayer||!Owned(s,club,p))return "국내 구단 소속 내국인 선수만 신청할 수 있습니다.";
            if(!OverseasRules.PostingOpen(date))return "구단 양도/포스팅 신청 기간은 11월 1일~12월 5일입니다.";
            if(p.DraftEntrySeason>date.Year||p.ContractYears<=0&&p.RenewalPendingSeason<=0||p.FACompensationReserved||!OverseasRules.MilitaryAvailable(p))
                return "현재 계약·보상선수 상태 또는 군필/면제 조건을 충족하지 않습니다.";
            if(OverseasRules.Projected(p,date)<OverseasRules.RequiredSeasons)return "해외 진출 인정연수 7시즌 미충족.";
            if(Active(p)!=null||Cases.Any(x=>x.Player==p&&(x.Offseason==date.Year&&x.Route!=OverseasRoute.FreeAgency||x.Status==OverseasStatus.Returned&&x.ContractEnd.Year==date.Year)))
                return "해당 선수의 이번 오프시즌 신청 내역이 있습니다.";
            if(SlotUsed(club,date.Year)||SlotBusy(club,date.Year))return "구단당 1명 양도 한도 또는 협상 중인 선수가 있습니다.";
            var season=s.League.Seasons.LastOrDefault(x=>x.Year==date.Year);
            if(season?.Postseason!=null&&!season.Postseason.Complete)return "포스트시즌 종료 후 신청할 수 있습니다.";
            return null;
        }
        public string Request(GameSession s,PlayerData p,int club,DateTime date,OverseasRoute route,out OverseasCase request)
        {
            request=null;
            if(route==OverseasRoute.FreeAgency)return "FA 해외 오퍼는 FA 시장에서 별도로 발생합니다.";
            string problem=RequestProblem(s,p,club,date);
            if(problem!=null)return problem;
            request=new OverseasCase { Player=p, OriginClubId=club, Offseason=date.Year, Route=route, Status=OverseasStatus.Requested,
                Requested=date.Date, Deadline=OverseasRules.Closing(date.Year), Merit=OverseasRules.Merit(s,p,date.Year), PreviousSalaryEok=p.SalaryEok,
                Detail="해외 구단 관심 또는 선수·구단의 진출 검토. 정식 계약은 승인 후 협상." };
            Cases.Add(request);
            News(s,request,date,p.Name+" 해외 진출 검토",Name(s,club)+" · "+request.RouteLabel+" · 인정연수 "+OverseasRules.Projected(p,date)+"시즌. 구단 승인 여부를 검토합니다.");
            return null;
        }
        public string ApprovalProblem(GameSession s,OverseasCase c,DateTime date)
        {
            if(c==null||!Cases.Contains(c)||c.Status!=OverseasStatus.Requested)return "승인 대기 신청이 아닙니다.";
            if(!OverseasRules.PostingOpen(date)||date.Year!=c.Offseason)return "신청 기한이 종료되었습니다.";
            if(!Owned(s,c.OriginClubId,c.Player)||c.Player.Retired||c.Player.FACompensationReserved||!OverseasRules.MilitaryAvailable(c.Player))
                return "선수의 원소속·계약 또는 병역 상태가 바뀌었습니다.";
            if(c.Player.ContractYears<=0&&c.Player.RenewalPendingSeason<=0)return "보류권이 있는 선수만 승인할 수 있습니다.";
            if(OverseasRules.Projected(c.Player,date)<7)return "인정연수 부족.";
            if(SlotUsed(c.OriginClubId,c.Offseason)||SlotBusy(c.OriginClubId,c.Offseason,c))return "구단당 1명 양도 한도 또는 진행 중인 협상.";
            return null;
        }
        public string Approve(GameSession s,OverseasCase c,DateTime date)
        {
            string problem=ApprovalProblem(s,c,date);if(problem!=null)return problem;
            c.Status=OverseasStatus.Negotiating;c.Opened=date.Date;c.Deadline=date.Date.AddDays(30);
            c.Player.PostingNegotiation=true;BuildOffers(c,date);
            c.Detail=c.Offers.Count+"건의 정식 계약 제안 · 선수와 해외 구단이 직접 협상합니다.";
            News(s,c,date,c.Player.Name+" "+c.RouteLabel+" 승인",Name(s,c.OriginClubId)+"의 승인으로 해외 계약 협상을 시작합니다. 협상 종료 "+c.Deadline.ToString("yyyy.MM.dd")+".\n"+string.Join("\n",c.Offers.Select(o=>o.Summary)));
            return null;
        }
        private static void Disappointment(OverseasCase c)
        {
            if(ContractRules.Ambition(c.Player)!=PlayerAmbitionKind.BigLeague)return;
            var ambition=ContractRules.EnsureAmbition(c.Player);
            if(ambition.Achieved)return;
            ambition.Satisfaction=Math.Max(0f,ambition.Satisfaction-12f);ambition.LastReport="해외 진출 승인 거절";
            var mood=ClubhouseData.Profile(c.Player);
            mood.Morale=Math.Max(0f,mood.Morale-4f);mood.Unrest=Math.Min(100f,mood.Unrest+6f);
        }
        public string Reject(GameSession s,OverseasCase c,DateTime date)
        {
            if(c==null||!Cases.Contains(c)||c.Status!=OverseasStatus.Requested)return "이미 처리한 신청입니다.";
            c.Status=OverseasStatus.Rejected;c.Resolved=date.Date;c.Detail="구단이 이번 오프시즌 해외 양도를 승인하지 않음";
            Disappointment(c);
            News(s,c,date,c.Player.Name+" 해외 진출 보류",c.Detail+". 기존 소속·계약 유지.");
            return null;
        }

        private static GameRandom RandomFor(OverseasCase c,int salt)
            =>new GameRandom(unchecked(GameRandom.StableHash((c.Player.Name??"")+"|"+c.Player.JerseyNumber+"|"+c.OriginClubId+"|"+c.Offseason+"|"+(int)c.Route)+salt));
        private static int IntMoney(double usd)=> (int)Math.Max(0d,Math.Min(200000000d,Math.Round(usd/10000d)*10000d));
        private static int Acceptance(OverseasCase c,OverseasOffer o)
        {
            var p=c.Player;var ambition=ContractRules.Ambition(p);
            double annual=(double)o.GuaranteedUsd/Math.Max(1,o.Years);
            double domestic=Math.Max(40000,ForeignPlayerMarket.EokToUsd(Math.Max(c.PreviousSalaryEok,.6f)));
            double score=54d+Math.Max(-25d,Math.Min(27d,Math.Log(Math.Max(.05d,annual/domestic))*20d));
            if(ambition==PlayerAmbitionKind.BigLeague)score+=o.League==OverseasLeague.Major?24:o.League==OverseasLeague.Minor?6:0;
            if(ambition==PlayerAmbitionKind.Money&&annual>=domestic*1.5d)score+=10;
            if(ambition==PlayerAmbitionKind.PlayingTime&&o.League==OverseasLeague.Minor)score-=18;
            if(ambition==PlayerAmbitionKind.RetiredNumber)score-=15;
            if(ambition==PlayerAmbitionKind.Championship)score-=5;
            if(o.League==OverseasLeague.Minor)score-=14;
            score-=Math.Max(0,p.Age-33)*3;
            return (int)Math.Max(5d,Math.Min(98d,Math.Round(score)));
        }
        private static void BuildOffers(OverseasCase c,DateTime date)
        {
            if(c.Offers.Count>0)return;
            var rng=RandomFor(c,1757);
            int merit=c.Merit;bool japan=c.Route==OverseasRoute.JapanTransfer;
            if(merit<(japan?58:65))return; // approval does not guarantee interest
            int count=merit>=88?3:merit>=76?2:1;
            var used=new HashSet<string>();
            for(int i=0;i<count;i++)
            {
                OverseasLeague league=japan?OverseasLeague.Japan:
                    c.Route==OverseasRoute.FreeAgency&&i==count-1&&merit<86?OverseasLeague.Japan:
                    (c.Player.Age<25||merit<75?OverseasLeague.Minor:OverseasLeague.Major);
                var clubs=league==OverseasLeague.Japan?JP:US;
                string club=clubs[rng.Next(0,clubs.Length)];
                while(!used.Add(club))club=clubs[rng.Next(0,clubs.Length)];
                double scale=.77d+rng.NextDouble()*.52d;
                int years=league==OverseasLeague.Minor?1:league==OverseasLeague.Japan?(merit>=80?3:2):
                    Math.Min(6,Math.Max(1,1+(merit-72)/6));
                years=Math.Max(1,Math.Min(years,Math.Max(1,38-c.Player.Age)));
                int guarantee=league==OverseasLeague.Minor?IntMoney((.25d+Math.Max(0,merit-60)*.075d)*1000000d*scale):
                    league==OverseasLeague.Japan?IntMoney((.45d+Math.Max(0,merit-58)*.105d)*1000000d*years*scale):
                    IntMoney((1.2d+Math.Pow(Math.Max(0,merit-70),1.65d)*.083d)*1000000d*years*scale);
                var o=new OverseasOffer { Club=club,League=league,Years=years,GuaranteedUsd=guarantee,
                    SigningBonusUsd=league==OverseasLeague.Minor?guarantee:0 };
                o.FeeUsd=c.Route==OverseasRoute.FreeAgency?0:league==OverseasLeague.Japan?
                    IntMoney(guarantee*.20d):OverseasRules.PostingFeeUsd(guarantee,o.SigningBonusUsd,league==OverseasLeague.Minor);
                o.Acceptance=Acceptance(c,o);
                c.Offers.Add(o);
            }
        }
        private void Fail(GameSession s,OverseasCase c,DateTime date,OverseasStatus status,string detail)
        {
            c.Player.PostingNegotiation=false;c.Status=status;c.Resolved=date.Date;c.Detail=detail;
            News(s,c,date,c.Player.Name+" 해외 진출 "+c.StatusLabel,detail+" · 이적료 없음.");
        }
        private void Resolve(GameSession s,OverseasCase c,DateTime date)
        {
            if(c.Status!=OverseasStatus.Negotiating)return;
            var p=c.Player;
            var fa=s.FreeAgents.Candidates.FirstOrDefault(x=>x.Player==p);
            bool free=c.Route==OverseasRoute.FreeAgency;
            if(p.Retired||!OverseasRules.MilitaryAvailable(p)||p.FACompensationReserved||
                (free?fa==null:!Owned(s,c.OriginClubId,p)||fa!=null||p.ContractYears<=0&&p.RenewalPendingSeason<=0)||
                (!free&&SlotUsed(c.OriginClubId,c.Offseason)))
            { Fail(s,c,date,OverseasStatus.Cancelled,"국내 소속·FA 자격·병역 또는 구단 양도 한도가 변경되어 종료");return; }
            if(date<c.Deadline)return;
            var best=c.Offers.OrderByDescending(x=>x.Acceptance).ThenByDescending(x=>x.GuaranteedUsd).ThenBy(x=>x.Club,StringComparer.Ordinal).FirstOrDefault();
            if(best==null||RandomFor(c,91283).Next(0,100)>=best.Acceptance)
            { Fail(s,c,c.Deadline,OverseasStatus.Failed,best==null?"해외 구단의 계약 제안이 없었습니다":"선수와 해외 구단이 계약 조건에 합의하지 못했습니다");return; }

            // In November, the 30-day window cannot complete before Dec 1.
            // Season-end contract/payroll settlement therefore runs first.
            var origin=s.League.Clubs[c.OriginClubId];
            OverseasRules.EnsureService(p);
            if(free){c.OriginalFA=fa;s.FreeAgents.Candidates.Remove(fa);}
            else {origin.Roster.FirstTeam.Remove(p);origin.Roster.SecondTeam.Remove(p);}
            p.PostingNegotiation=false;p.ContractYears=0;p.RenewalPendingSeason=0;
            p.FAAnnualOptionEok=0;p.AnnualSigningBonusEok=0;p.PriorSeasonSalaryEok=0;p.SalaryEffectiveSeason=0;p.ContractDetails=null;
            p.LastRosterMovement=c.Deadline.ToString("yyyy-MM-dd")+" 해외 이적 · "+best.Club;
            s.Tryouts.Candidates.RemoveAll(x=>x.Player==p);
            c.Accepted=best;c.Status=OverseasStatus.Abroad;c.Resolved=c.Deadline;
            c.ContractEnd=new DateTime(c.Offseason+best.Years,12,1);c.LastAgedSeason=c.Offseason;
            c.FeeEok=free?0f:best.FeeEok;
            if(origin.Id==0)s.Finance.CashEok+=c.FeeEok;else origin.Rival.CashEok+=c.FeeEok;
            c.Detail="해외 계약 체결 · "+best.Summary;
            var ambition=ContractRules.EnsureAmbition(p);
            if(ambition.Kind==PlayerAmbitionKind.BigLeague&&best.League==OverseasLeague.Major)
            { ambition.Achieved=true;ambition.Satisfaction=100f;ambition.LastReport="MLB 계약 체결"; }
            if(best.League==OverseasLeague.Major)
            {
                PlayerTitles.GrantMajorLeaguer(p,c.Resolved,c.OriginClubId);
                PlayerPopularity.Change(p,5f,c.Resolved,"빅리그 계약 체결");
            }
            else PlayerPopularity.Change(p,2f,c.Resolved,"해외 계약 체결");
            News(s,c,c.Resolved,p.Name+", "+best.Club+" 해외 계약 확정",best.Summary+"\n원소속 구단 수입 "+c.FeeEok.ToString("N2")+"억 · "+
                (free?"FA 해외 진출로 이적료 및 국내 FA 보상 없음.":"이적료 즉시 현금 반영.")+"\n계약 종료 예정 "+c.ContractEnd.ToString("yyyy.MM.dd")+
                "\nKBO 등록에서 제외하고 해외 경력 이력에 보존합니다."+(best.League==OverseasLeague.Major?"\n칭호: "+PlayerTitles.MajorLeaguerName+" · "+PlayerTitles.MajorLeaguerEffect:""));
        }

        public float ReturnSalary(OverseasCase c)=> (float)Math.Round(Math.Max(.33f,c.PreviousSalaryEok*Math.Max(.45f,1.12f-Math.Max(0,c.Player.Age-32)*.07f)),2);
        public string ReturnProblem(GameSession s,OverseasCase c,DateTime date)
        {
            if(c==null||!Cases.Contains(c)||c.Status!=OverseasStatus.AwaitingReturn||c.Route==OverseasRoute.FreeAgency)return "원소속 복귀 협상 대상이 아닙니다.";
            if(!FAMarket.IsOpen(date))return "복귀 계약은 게임 내 스토브리그에 체결합니다.";
            if(c.Player.Retired||!OverseasRules.MilitaryAvailable(c.Player))return "선수가 복귀 계약을 체결할 수 없습니다.";
            var roster=s.League.Clubs[c.OriginClubId].Roster;
            if(RosterManagement.DomesticCount(roster)>=RosterManagement.DomesticLimit)return "국내 선수 정원이 가득 찼습니다.";
            if(s.League.Clubs.Any(x=>RosterManagement.Players(x.Roster).Contains(c.Player))||s.FreeAgents.Candidates.Any(x=>x.Player==c.Player))
                return "이미 국내 소속 또는 FA 시장에 등록된 선수입니다.";
            return null;
        }
        public string ReturnToClub(GameSession s,OverseasCase c,DateTime date)
        {
            string problem=ReturnProblem(s,c,date);if(problem!=null)return problem;
            var p=c.Player;var roster=s.League.Clubs[c.OriginClubId].Roster;
            p.ContractYears=1;p.SalaryEok=ReturnSalary(c);p.SalaryEffectiveSeason=date.Month==12?date.Year+1:date.Year;
            p.PriorSeasonSalaryEok=0;p.RenewalPendingSeason=0;p.RegistrationDays=0;p.RegistrationSeason=p.SalaryEffectiveSeason;
            p.LastRosterMovement=date.ToString("yyyy-MM-dd")+" 해외 활동 후 국내 복귀";
            roster.AddToSecondTeam(p);c.Status=OverseasStatus.Returned;c.Detail="원소속 구단 1년 복귀 계약";
            News(s,c,date,p.Name+", "+Name(s,c.OriginClubId)+" 복귀",c.Detail+" · 연봉 "+p.SalaryEok.ToString("0.00")+"억. 해외 활동 기간은 KBO FA 인정연수에 미포함.");
            return null;
        }
        private void AdvanceReturns(GameSession s,DateTime date)
        {
            foreach(var c in Cases.Where(x=>x.Away).ToList())
            {
                int lastSeason=date.Month==12?date.Year:date.Year-1;
                if(lastSeason>c.LastAgedSeason)
                { c.Player.Age+=lastSeason-c.LastAgedSeason;c.LastAgedSeason=lastSeason; }
                if(c.Status==OverseasStatus.Abroad&&date>=c.ContractEnd)
                {
                    if(c.Player.Age>=44&&s.Career.TryRetireUnattached(c.Player,c.OriginClubId,c.Player.JerseyNumber,s.League,date))
                    { c.Status=OverseasStatus.Retired;c.Detail="해외 계약 종료 후 은퇴";continue; }
                    if(c.Route==OverseasRoute.FreeAgency)
                    {
                        // No reserve-club restriction was imposed by the initial
                        // free-agent deal; use original domestic FA grade/rights.
                        var fa=c.OriginalFA;
                        fa.PreviousContractEnd=c.ContractEnd;
                        s.FreeAgents.RestoreReturnedCandidate(fa);
                        c.Status=OverseasStatus.Returned;c.Detail="해외 계약 종료 · 국내 FA 시장 복귀";
                        News(s,c,date,c.Player.Name+", 국내 FA 시장 복귀",c.Detail+" · 원소속 FA 등급 "+fa.Grade+" 유지.");
                    }
                    else
                    {
                        c.Status=OverseasStatus.AwaitingReturn;c.Detail="해외 계약 종료 · 원소속 복귀 협상 대상";
                        News(s,c,date,c.Player.Name+", 국내 복귀 협상",c.Detail+". 선수수급 > 해외 진출 현황에서 계약을 검토할 수 있습니다.");
                    }
                }
                if(c.Status==OverseasStatus.AwaitingReturn&&c.OriginClubId!=0)ReturnToClub(s,c,date);
                if(c.Status==OverseasStatus.AwaitingReturn&&c.Player.Age>=44&&s.Career.TryRetireUnattached(c.Player,c.OriginClubId,c.Player.JerseyNumber,s.League,date))
                { c.Status=OverseasStatus.Retired;c.Detail="복귀 협상 종료 · 은퇴"; }
            }
        }

        private void ScoutPostings(GameSession s,DateTime date)
        {
            if(!OverseasRules.PostingOpen(date))return;
            foreach(var club in s.League.Clubs)
            {
                // At most one proactive story per club/offseason. The human
                // owner may initiate another eligible player manually.
                if(Cases.Any(c=>c.OriginClubId==club.Id&&c.Offseason==date.Year&&c.Route!=OverseasRoute.FreeAgency))continue;
                var best=RosterManagement.Players(club.Roster).Where(p=>p.Age>=23&&p.Age<=35&&RequestProblem(s,p,club.Id,date)==null)
                    .Select(p=>new { Player=p, Merit=OverseasRules.Merit(s,p,date.Year),Dream=ContractRules.Ambition(p)==PlayerAmbitionKind.BigLeague })
                    .Where(x=>x.Merit>=80||x.Merit>=70&&x.Dream).OrderByDescending(x=>x.Merit+(x.Dream?6:0))
                    .ThenBy(x=>x.Player.Name,StringComparer.Ordinal).FirstOrDefault();
                if(best==null)continue;
                var route=best.Merit>=76?OverseasRoute.Posting:OverseasRoute.JapanTransfer;
                if(Request(s,best.Player,club.Id,date,route,out var c)!=null)continue;
                if(club.Id!=0)
                {
                    bool allow=best.Dream||club.Rival.CashEok<80f||best.Player.Age>=31;
                    if(allow)Approve(s,c,date);else Reject(s,c,date);
                }
            }
        }
        private void ScoutFreeAgents(GameSession s,DateTime date)
        {
            if(!FAMarket.IsOpen(date)||date.Month==3&&date.Day>10)return;
            int offseason=OverseasRules.Offseason(date);
            var best=s.FreeAgents.Candidates.Where(x=>x.Player!=null&&!x.Player.IsForeignPlayer&&!x.Player.Retired&&x.Player.Age<=35&&OverseasRules.MilitaryAvailable(x.Player)&&
                    Active(x.Player)==null&&!Cases.Any(c=>c.Player==x.Player&&(c.Offseason==offseason&&c.Route==OverseasRoute.FreeAgency||c.Status==OverseasStatus.Returned&&c.ContractEnd.Year==offseason)))
                .Select(x=>new {Entry=x,Merit=OverseasRules.Merit(s,x.Player,offseason)})
                .Where(x=>x.Merit>=79||x.Merit>=70&&ContractRules.Ambition(x.Entry.Player)==PlayerAmbitionKind.BigLeague)
                .OrderByDescending(x=>x.Merit).ThenBy(x=>x.Entry.Player.Name,StringComparer.Ordinal)
                .Take(Math.Max(0,6-Cases.Count(c=>c.Offseason==offseason&&c.Route==OverseasRoute.FreeAgency))).ToList();
            foreach(var x in best)
            {
                var fa=x.Entry;
                int id=fa.IsOwn?0:s.League.Clubs.FindIndex(c=>c.Rival==fa.Origin);
                if(id<0)continue;
                var c=new OverseasCase { Player=fa.Player,OriginClubId=id,Offseason=offseason,Route=OverseasRoute.FreeAgency,
                    Status=OverseasStatus.Negotiating,Requested=date.Date,Opened=date.Date,Deadline=date.Date.AddDays(20),
                    PreviousSalaryEok=fa.PreviousSalaryEok,OriginalFA=fa,Merit=x.Merit,Detail="FA 선수 직접 협상 · 구단 동의 불필요" };
                BuildOffers(c,date);if(c.Offers.Count==0)continue;
                Cases.Add(c);
                News(s,c,date,c.Player.Name+" 해외 FA 오퍼",c.Detail+" · "+c.Deadline.ToString("yyyy.MM.dd")+"까지 계약 검토. 국내 계약도 가능합니다.\n"+string.Join("\n",c.Offers.Select(o=>o.Summary)));
            }
        }

        // Prepare existing FA offers before the first advance/AI domestic signing.
        public void Prepare(GameSession s,DateTime date)
        {
            ScoutFreeAgents(s,date);
        }

        // Called after year-end domestic FA/option/cap settlement and before
        // retirement/AI operations. No extra simulation of foreign games.
        public string Advance(GameSession s,DateTime from,DateTime date,bool scoutNew = true)
        {
            int initial=Cases.Count;int pending=Cases.Count(x=>x.Pending);
            AdvanceReturns(s,date);
            foreach(var c in Cases.Where(x=>x.Pending).ToList())
            {
                if(c.Status==OverseasStatus.Negotiating)Resolve(s,c,date);
                else if(date>OverseasRules.Closing(c.Offseason)||!Owned(s,c.OriginClubId,c.Player))
                    Fail(s,c,date,OverseasStatus.Cancelled,"신청 기한 경과 또는 소속 변경");
            }
            if(scoutNew) { ScoutPostings(s,date); ScoutFreeAgents(s,date); }
            if(Cases.Count==initial&&pending==Cases.Count(x=>x.Pending)&&OwnPending==0)return "";
            return "\n\n해외 진출: 구단 승인 대기 "+OwnPending+"건 / 우리 구단 협상 "+
                Cases.Count(x=>x.OriginClubId==0&&x.Status==OverseasStatus.Negotiating)+"건 / 이적료 누적 "+TotalIncome(0).ToString("N2")+"억";
        }
        public string PlayerSummary(PlayerData p,DateTime date)
        {
            var c=Active(p)??Cases.LastOrDefault(x=>x.Player==p);
            return "해외 진출 인정연수 "+OverseasRules.Projected(p,date)+"/7시즌"+
                (c==null?"":"\n"+c.RouteLabel+" · "+c.StatusLabel+(c.Accepted==null?"":" · "+c.Accepted.Club+" / 계약 종료 "+c.ContractEnd.ToString("yyyy.MM.dd")));
        }
        public bool Valid(GameSession s)
        {
            var away=Cases.Where(x=>x.Away).ToList();
            if(Cases.Any(c=>c.Player==null||c.OriginClubId<0||c.OriginClubId>=s.League.Clubs.Count||float.IsNaN(c.FeeEok)||float.IsInfinity(c.FeeEok)||c.FeeEok<0))return false;
            if(away.Select(c=>c.Player).Distinct().Count()!=away.Count)return false;
            var roster=new HashSet<PlayerData>(s.League.Clubs.SelectMany(c=>RosterManagement.Players(c.Roster)));
            var posted=Cases.Where(c=>c.Status==OverseasStatus.Negotiating&&c.Route!=OverseasRoute.FreeAgency).ToList();
            if(posted.Any(c=>!c.Player.PostingNegotiation||!roster.Contains(c.Player)))return false;
            if(roster.Any(p=>p.PostingNegotiation&&!posted.Any(c=>c.Player==p)))return false;
            return away.All(c=>c.Accepted!=null&&!c.Player.Retired&&!roster.Contains(c.Player)&&!s.FreeAgents.Candidates.Any(x=>x.Player==c.Player));
        }
    }
}
