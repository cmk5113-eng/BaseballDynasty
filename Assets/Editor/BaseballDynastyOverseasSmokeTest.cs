using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyOverseasSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Overseas Posting Smoke Test")]
    public static void Run()
    {
        Check(OverseasRules.PostingFeeUsd(25000000)==5000000,"first bracket");
        Check(OverseasRules.PostingFeeUsd(50000000)==9375000,"second bracket");
        Check(OverseasRules.PostingFeeUsd(113000000)==18825000,"third bracket");
        Check(OverseasRules.PostingFeeUsd(900000,600000,true)==150000,"minor bonus");
        var s=new GameSession();var date=new DateTime(s.Calendar.CurrentDate.Year,11,1);
        var p=s.Roster.FirstTeam.First(x=>!x.IsForeignPlayer);
        p.Age=27;p.ServiceSeasons=6;p.PostingServiceSeasons=6;p.RegistrationSeason=date.Year;p.RegistrationDays=145;
        p.ContractYears=2;p.MilitaryState=MilitaryDuty.Completed;p.FACompensationReserved=false;
        Check(OverseasRules.Projected(p,date)==7,"current registration projected");
        RosterManagement.CreditRegistrationSeason(p,date.Year);
        Check(OverseasRules.Credited(p)==7,"lifetime service credited");
        p.ServiceSeasons=0;p.FAContractsSigned=1;
        Check(OverseasRules.Credited(p)==7,"FA reset independent");
        Check(s.Overseas.RequestProblem(s,p,0,date.AddDays(-1))!=null,"closed dates");
        Check(s.Overseas.Request(s,p,0,date,OverseasRoute.Posting,out var c)==null,"request");
        Check(s.Overseas.Request(s,p,0,date,OverseasRoute.Posting,out _ )!=null,"duplicate request");
        c.Merit=95;
        Check(s.Overseas.Approve(s,c,date)==null&&c.Offers.Count>0&&p.PostingNegotiation,"approve");
        foreach(var offer in c.Offers)offer.Acceptance=100;
        Check(c.Deadline==date.AddDays(30),"30 days");
        float cash=s.Finance.CashEok;
        s.Overseas.Advance(s,date,c.Deadline.AddDays(-1));
        Check(c.Status==OverseasStatus.Negotiating&&Math.Abs(s.Finance.CashEok-cash)<.001f,"no early fee");
        Check(!PlayerTitles.HasMajorLeaguer(p),"no MLB title before accepted contract");
        s.Overseas.Advance(s,c.Deadline.AddDays(-1),c.Deadline);
        Check(c.Status==OverseasStatus.Abroad&&c.Accepted!=null&&c.FeeEok>0&&!s.RosterManagement.Owns(p),"departure");
        Check(!p.PostingNegotiation&&!p.Retired&&p.ContractYears==0,"overseas not retired or paid domestically");
        VerifySearch(s,p,c);
        Check(c.Accepted.League==OverseasLeague.Major&&PlayerTitles.HasMajorLeaguer(p),"MLB posting grants title");
        var title=p.Titles.Single(x=>x.Id==PlayerTitles.MajorLeaguerId);
        Check(title.Name==PlayerTitles.MajorLeaguerName&&title.Date==c.Resolved,"new MLB title name and date");
        Check(s.Scouting.ToggleWatch(p)&&s.Scouting.Targets(s,6).Single(t=>t.Player==p).Overseas==c,"overseas watchlist");
        Check(Math.Abs(s.Finance.CashEok-cash-c.FeeEok)<.001f,"fee paid once");
        Check(s.Overseas.RequestProblem(s,p,0,c.Deadline)!=null,"departed player cannot apply again");
        cash=s.Finance.CashEok;
        s.Overseas.Advance(s,c.Deadline.AddDays(-1),c.Deadline);
        Check(Math.Abs(s.Finance.CashEok-cash)<.001f,"no double fee");
        // Emulate old saves using the stable ID with the former label.
        title.Name="빅리그 진출";title.Reason="MLB 보장 계약 체결";
        var clone=GameSaveStore.Decode(GameSaveStore.Encode(s));
        var saved=clone.Overseas.Cases.Single(x=>x.Player.Name==p.Name&&x.OriginClubId==0);
        Check(saved.Away&&saved.Accepted!=null&&!clone.RosterManagement.Owns(saved.Player)&&Math.Abs(saved.FeeEok-c.FeeEok)<.001f,"save restore overseas state");
        Check(clone.Overseas.Valid(clone),"valid ownership graph");
        var migrated=saved.Player.Titles.Single(x=>x.Id==PlayerTitles.MajorLeaguerId);
        Check(migrated.Name==PlayerTitles.MajorLeaguerName&&migrated.Date==title.Date&&migrated.ClubId==title.ClubId&&
            migrated.Reason.Contains(PlayerTitles.MajorLeaguerEffect),"legacy MLB title migration");
        saved.Player.Titles.Remove(migrated);
        PlayerTitles.BackfillMajorLeaguers(clone);
        PlayerTitles.BackfillMajorLeaguers(clone);
        Check(saved.Player.Titles.Count(x=>x.Id==PlayerTitles.MajorLeaguerId)==1,"history backfill and idempotence");
        PlayerTitles.GrantMajorLeaguer(p,c.Resolved,c.OriginClubId);
        VerifySearch(clone,saved.Player,saved);
        Check(clone.Scouting.Targets(clone,6).Any(t=>t.Player==saved.Player&&t.Overseas==saved),"saved watchlist overseas identity");
        var firstYear=new DateTime(c.Offseason+1,12,1);
        s.Overseas.Advance(s,c.Deadline,firstYear,false);
        Check(c.MajorSeasons.Count==1&&c.MajorSeasons[0].Season==firstYear.Year,"annual major league outcome");
        s.Overseas.Advance(s,firstYear.AddDays(-1),firstYear,false);
        Check(c.MajorSeasons.Count==1,"annual outcome is idempotent");
        var annualSave=GameSaveStore.Decode(GameSaveStore.Encode(s));
        var annualCase=annualSave.Overseas.Cases.Single(x=>x.Player.Name==p.Name&&x.OriginClubId==0);
        Check(annualCase.MajorSeasons.Single().Summary==c.MajorSeasons[0].Summary,"overseas season save roundtrip");
        var old45=GameSaveStore.Decode(GameSaveStore.EncodeV45ForTest(s),45);
        Check(old45.Overseas.Cases.All(x=>x.MajorSeasons!=null&&x.MajorSeasons.Count==0),"v45 overseas history migration");
        FinishOverseasContract(s,c,firstYear);
        Check(c.Status==OverseasStatus.AwaitingReturn&&!s.RosterManagement.Owns(p),"return rights");
        VerifySearch(s,p,c);
        Check(s.Overseas.ReturnToClub(s,c,c.ContractEnd)==null&&s.RosterManagement.Owns(p)&&p.ContractYears==1,"reserved return");
        Check(PlayerTitles.HasMajorLeaguer(p)&&p.Titles.Single(x=>x.Id==PlayerTitles.MajorLeaguerId).Date==c.Resolved,"permanent MLB title after return");
        Check(s.Scouting.Targets(s,7).Single(t=>t.Player==p).Market==0,"return to domestic search");
        Check(!s.Scouting.Targets(s,ScoutingData.OverseasMarket).Any(t=>t.Player==p),"returned removed from overseas filter");
        var previous=new GameSession();var old=GameSaveStore.Decode(GameSaveStore.EncodeV34ForTest(previous));
        Check(old.Overseas!=null&&old.Overseas.Cases.Count==0&&old.Roster.FirstTeam.All(x=>x.PostingServiceSeasons==-1),"v34 migration");
        VerifyFA();
        VerifyConcurrentPostings();
        VerifyNonMajorTitle();
        VerifyDepthTuning();
        Debug.Log("Baseball Dynasty overseas posting smoke test passed.");
    }

    private static void VerifyConcurrentPostings()
    {
        var s=new GameSession();
        var date=new DateTime(s.Calendar.CurrentDate.Year,11,1);
        var players=RosterManagement.Players(s.Roster).Where(p=>!p.IsForeignPlayer).Take(5).ToArray();
        Check(players.Length==5,"concurrent posting fixture has five players");
        foreach(var p in players)
        {
            p.Age=28;p.PostingServiceSeasons=7;p.ContractYears=2;
            p.MilitaryState=MilitaryDuty.Completed;p.FACompensationReserved=false;
        }
        OverseasCase Start(int index,OverseasRoute route,int acceptance,DateTime opened)
        {
            Check(s.Overseas.Request(s,players[index],0,opened,route,out var c)==null,"request "+index);
            c.Merit=95;
            Check(s.Overseas.Approve(s,c,opened)==null&&c.Offers.Count>0,"approve "+index);
            foreach(var offer in c.Offers)offer.Acceptance=acceptance;
            return c;
        }
        var failed=Start(0,OverseasRoute.Posting,0,date);
        var first=Start(1,OverseasRoute.Posting,100,date);
        var second=Start(2,OverseasRoute.Posting,100,date);
        var japan=Start(3,OverseasRoute.JapanTransfer,100,date);
        Check(s.Overseas.RequestProblem(s,players[4],0,date,OverseasRoute.JapanTransfer)!=null&&
            s.Overseas.RequestProblem(s,players[4],0,date,OverseasRoute.Posting)==null,
            "Japan-only active slot does not block MLB posting");
        Check(s.Overseas.Request(s,players[1],0,date,OverseasRoute.Posting,out _)!=null,"same player cannot be posted twice");
        Check(s.Overseas.Valid(s),"multiple pending postings are valid");
        var saved=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(saved.Overseas.Valid(saved)&&saved.Overseas.Cases.Count(c=>c.OriginClubId==0&&c.Status==OverseasStatus.Negotiating)==4,
            "save/load preserves concurrent posting and Japan negotiations");
        float cash=s.Finance.CashEok;
        var deadline=first.Deadline;
        s.Overseas.Advance(s,date,deadline,false);
        Check(failed.Status==OverseasStatus.Failed&&!failed.Player.PostingNegotiation&&s.RosterManagement.Owns(failed.Player),
            "failed negotiation preserves player and releases individual flag");
        Check(first.Status==OverseasStatus.Abroad&&second.Status==OverseasStatus.Abroad&&japan.Status==OverseasStatus.Abroad,
            "multiple MLB transfers and independent Japan transfer resolve on the same day");
        Check(!s.RosterManagement.Owns(first.Player)&&!s.RosterManagement.Owns(second.Player)&&
            Math.Abs(s.Finance.CashEok-cash-first.FeeEok-second.FeeEok-japan.FeeEok)<.01f,
            "each completed transfer pays its own fee once");
        Check(s.Overseas.RequestProblem(s,players[4],0,deadline,OverseasRoute.JapanTransfer)!=null&&
            s.Overseas.RequestProblem(s,players[4],0,deadline,OverseasRoute.Posting)==null,
            "completed Japan and MLB transfers do not consume new MLB opportunities");
        var later=Start(4,OverseasRoute.Posting,100,deadline);
        s.Overseas.Advance(s,deadline,later.Deadline,false);
        Check(later.Status==OverseasStatus.Abroad&&s.Overseas.Valid(s),"subsequent posting remains valid after prior success");
    }

    private static void FinishOverseasContract(GameSession s,OverseasCase c,DateTime from)
    {
        for(int i=0;i<18&&c.Status==OverseasStatus.Abroad;i++)
        {
            var due=c.ContractEnd;
            s.Overseas.Advance(s,from,due,false);
            from=due;
        }
        Check(c.Status!=OverseasStatus.Abroad,"overseas contract eventually ends");
        Check(c.MajorSeasons.Select(x=>x.Season).Distinct().Count()==c.MajorSeasons.Count,"no duplicate US seasons");
    }

    private static void VerifyDepthTuning()
    {
        var p=new PlayerData { Name="테스트",Age=27,Contact=90,Power=90,Discipline=90,Athleticism=90,
            Stuff=90,Control=90,Velocity=90,Stamina=75,Durability=75,Consistency=65,Adaptability=75,Professionalism=75,
            PrimaryPosition="SP",TrainingFatigue=10 };
        float major=OverseasRules.MajorSuccessChance(p,90,false);
        Check(major>.25f&&major<.8f,"elite US success not guaranteed");
        Check(OverseasRules.MajorSuccessChance(p,90,true)<major,"minor entry pathway is harder");
        Check(OverseasRules.MajorSuccessChance(p,90,false,2f,90)<major,"injuries affect US performance");
        p.Age=35;
        Check(OverseasRules.MajorSuccessChance(p,90,false)<major,"age affects US performance");
        p.Age=27;
        float healthy=InjuryData.PhysicalRiskMultiplier(p);
        p.TrainingFatigue=90;
        Check(InjuryData.PhysicalRiskMultiplier(p)>healthy*1.5f,"fatigue increases injury hazard");
        Check(InjuryData.PitcherExposure(p,110,80)>InjuryData.PitcherExposure(p,65,0),"pitch load raises hazard");
        Check(InjuryData.BatterExposure(4,27,false)>InjuryData.BatterExposure(1,0,false),"full game raises exposure");
        var d=new DateTime(2028,3,25);
        var annual=Enumerable.Range(0,730).Select(n=>PlayerForm.Modifier(p,d.AddDays(n))).ToArray();
        var forms=Enumerable.Range(0,8).SelectMany(i=>Enumerable.Range(0,365).Select(n=>PlayerForm.Modifier(new PlayerData { Name="폼 테스트"+i,Age=27,Consistency=65,Professionalism=65 },d.AddDays(n)))).ToArray();
        Check(forms.Any(x=>x< -2f)&&forms.Any(x=>x>1f),"form varies over seasons");
        Check(annual.SequenceEqual(Enumerable.Range(0,730).Select(n=>PlayerForm.Modifier(p,d.AddDays(n)))),"stable form across repeated evaluations");
        Check(annual.Zip(annual.Skip(1),(x,y)=>Math.Abs(x-y)).Count(x=>x<.001f)>365,"form is sustained rather than rolled daily");
    }

    private static void VerifySearch(GameSession s,PlayerData p,OverseasCase c)
    {
        var target=s.Scouting.Targets(s,7).Single(t=>t.Player==p);
        Check(target.Overseas==c&&target.Market==ScoutingData.OverseasMarket,"all search includes overseas player");
        Check(s.Scouting.Targets(s,ScoutingData.OverseasMarket).Any(t=>t.Player==p),"overseas search filter");
        Check(ScoutingData.Matches(target,p.Name)&&ScoutingData.Matches(target,c.Accepted.Club)&&
            ScoutingData.Matches(target,c.Accepted.LeagueLabel)&&ScoutingData.Matches(target,s.League.Clubs[c.OriginClubId].Name(s.ClubName)),"search name, overseas club, league and origin");
        float cash=s.Finance.CashEok;
        Check(s.Scouting.CanObserve(s,p)!=null&&s.Scouting.Observe(s,p)!=null&&Math.Abs(s.Finance.CashEok-cash)<.001f,"no paid overseas observations");
    }

    private static void VerifyNonMajorTitle()
    {
        var s=new GameSession();
        var players=s.Roster.FirstTeam.Where(p=>!p.IsForeignPlayer).Take(3).ToArray();
        s.Overseas.Cases.Add(new OverseasCase{Player=players[0],Status=OverseasStatus.Returned,
            Accepted=new OverseasOffer{League=OverseasLeague.Minor}});
        s.Overseas.Cases.Add(new OverseasCase{Player=players[1],Status=OverseasStatus.Returned,
            Accepted=new OverseasOffer{League=OverseasLeague.Japan}});
        s.Overseas.Cases.Add(new OverseasCase{Player=players[2],Status=OverseasStatus.Negotiating,
            Accepted=new OverseasOffer{League=OverseasLeague.Major}});
        PlayerTitles.BackfillMajorLeaguers(s);
        Check(players.All(p=>!PlayerTitles.HasMajorLeaguer(p)),"minor, Japan, and unconfirmed deals are not MLB titles");
    }

    private static void VerifyFA()
    {
        var s=new GameSession();var date=s.Calendar.CurrentDate.AddDays(1);
        var p=s.Roster.FirstTeam.First(x=>!x.IsForeignPlayer);
        s.Roster.FirstTeam.Remove(p);p.ContractYears=0;p.Age=27;p.MilitaryState=MilitaryDuty.Completed;
        p.Contact=p.Power=p.Discipline=p.Athleticism=p.Stuff=p.Control=p.Velocity=p.Stamina=99;
        p.Ambition=new PlayerAmbitionState{Kind=PlayerAmbitionKind.BigLeague};
        var fa=new FACandidate{Player=p,Grade="A",Origin=null,PreviousSalaryEok=3,PreviousContractEnd=date.AddMonths(-1),
            Asking=new FAOffer{Years=2,SalaryEok=4},Preference="보장액 우선"};
        s.FreeAgents.Candidates.Add(fa);
        float cash=s.Finance.CashEok;
        s.Overseas.Advance(s,date.AddDays(-1),date);
        var c=s.Overseas.Cases.Single(x=>x.Player==p&&x.Route==OverseasRoute.FreeAgency);
        Check(c.Status==OverseasStatus.Negotiating&&c.Offers.All(o=>o.FeeUsd==0),"free agency zero fee");
        foreach(var o in c.Offers)o.Acceptance=100;
        s.Overseas.Advance(s,date,c.Deadline);
        Check(c.Status==OverseasStatus.Abroad&&!s.FreeAgents.Candidates.Contains(fa)&&Math.Abs(s.Finance.CashEok-cash)<.001f,"FA departure");
        VerifySearch(s,p,c);
        Check(PlayerTitles.HasMajorLeaguer(p)==(c.Accepted.League==OverseasLeague.Major),"FA path honors only MLB contracts");
        FinishOverseasContract(s,c,c.Deadline);
        Check(c.Status==OverseasStatus.Returned&&s.FreeAgents.Candidates.Contains(fa)&&fa.Grade=="A","FA market return");
        Check(s.Scouting.Targets(s,7).Single(t=>t.Player==p).Market==3,"FA return search");
    }

    private static void Check(bool value,string message)
    {if(!value)throw new InvalidOperationException("Overseas smoke: "+message);}
}
