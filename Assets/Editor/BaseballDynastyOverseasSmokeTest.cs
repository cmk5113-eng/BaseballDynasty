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
        Check(s.Overseas.RequestProblem(s,s.Roster.FirstTeam.First(x=>!x.IsForeignPlayer),0,c.Deadline)!=null,"annual cap");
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
        s.Overseas.Advance(s,c.Deadline,c.ContractEnd);
        Check(c.Status==OverseasStatus.AwaitingReturn&&!s.RosterManagement.Owns(p),"return rights");
        VerifySearch(s,p,c);
        Check(s.Overseas.ReturnToClub(s,c,c.ContractEnd)==null&&s.RosterManagement.Owns(p)&&p.ContractYears==1,"reserved return");
        Check(PlayerTitles.HasMajorLeaguer(p)&&p.Titles.Single(x=>x.Id==PlayerTitles.MajorLeaguerId).Date==c.Resolved,"permanent MLB title after return");
        Check(s.Scouting.Targets(s,7).Single(t=>t.Player==p).Market==0,"return to domestic search");
        Check(!s.Scouting.Targets(s,ScoutingData.OverseasMarket).Any(t=>t.Player==p),"returned removed from overseas filter");
        var previous=new GameSession();var old=GameSaveStore.Decode(GameSaveStore.EncodeV34ForTest(previous));
        Check(old.Overseas!=null&&old.Overseas.Cases.Count==0&&old.Roster.FirstTeam.All(x=>x.PostingServiceSeasons==-1),"v34 migration");
        VerifyFA();
        VerifyNonMajorTitle();
        Debug.Log("Baseball Dynasty overseas posting smoke test passed.");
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
        s.Overseas.Advance(s,c.Deadline,c.ContractEnd);
        Check(c.Status==OverseasStatus.Returned&&s.FreeAgents.Candidates.Contains(fa)&&fa.Grade=="A","FA market return");
        Check(s.Scouting.Targets(s,7).Single(t=>t.Player==p).Market==3,"FA return search");
    }

    private static void Check(bool value,string message)
    {if(!value)throw new InvalidOperationException("Overseas smoke: "+message);}
}
