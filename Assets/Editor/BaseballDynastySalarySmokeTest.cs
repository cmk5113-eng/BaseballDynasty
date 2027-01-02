using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastySalarySmokeTest
{
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

    [MenuItem("Baseball Dynasty/Tests/Unsigned Bulk Release")]
    public static void RunUnsignedBulkRelease()
    {
        var s=new GameSession();
        var date=s.Calendar.CurrentDate;
        var management=s.RosterManagement;
        var all=RosterManagement.Players(s.Roster).ToList();
        // Give the test a controlled mix of signed, unsigned and protected players.
        foreach(var p in all)
        {
            p.ContractYears=1;p.RenewalPendingSeason=date.Year;
            p.PostingNegotiation=false;p.FACompensationReserved=false;
            p.DraftEntrySeason=date.Year;
            p.MilitaryState=MilitaryDuty.Completed;p.MilitaryStart=p.MilitaryReturn=default;
        }
        var signed=all.First();
        var domestic=all.Where(p=>p!=signed&&!p.IsForeignPlayer).Take(6).ToList();
        var releaseA=domestic[0];var releaseB=domestic[1];var protectedPosting=domestic[2];var protectedFA=domestic[3];var protectedMilitary=domestic[4];var entryPending=domestic[5];
        foreach(var p in domestic)p.ContractYears=0;
        protectedPosting.PostingNegotiation=true;
        protectedFA.FACompensationReserved=true;
        protectedMilitary.MilitaryState=MilitaryDuty.Serving;protectedMilitary.MilitaryStart=date.AddDays(-1);protectedMilitary.MilitaryReturn=date.AddMonths(12);
        entryPending.DraftEntrySeason=date.Year+1;
        var foreign=new PlayerData { Name="Bulk foreign fixture",Type=PlayerType.Pitcher,PrimaryPosition="SP",
            IsForeignPlayer=true,ContractYears=0,RenewalPendingSeason=date.Year,DraftEntrySeason=date.Year,Age=29 };
        s.Roster.AddToSecondTeam(foreign);
        float cash=s.Finance.CashEok;
        var plan=management.PreviewUnsignedReleases(date);
        var allowed=plan.Where(x=>x.BlockReason==null).Select(x=>x.Player).ToList();
        Check(allowed.Count==3 && allowed.Contains(releaseA) && allowed.Contains(releaseB) && allowed.Contains(foreign),"unsigned preview excludes protected and active arbitration players");
        Check(plan.Any(x=>x.Player==protectedPosting&&x.BlockReason!=null)&&plan.Any(x=>x.Player==protectedFA&&x.BlockReason!=null)&&
            plan.Any(x=>x.Player==protectedMilitary&&x.BlockReason!=null)&&plan.Any(x=>x.Player==entryPending&&x.BlockReason!=null),"protected preview reasons");
        Check(management.ReleaseUnsigned(date,new[]{releaseA})==0 && management.Owns(releaseA),"stale/incomplete confirmation must not mutate data");
        Check(management.ReleaseUnsigned(date,allowed)==3 && !management.Owns(foreign)&&management.Owns(signed)&&management.Owns(protectedPosting)&&management.Owns(protectedFA),"execute exactly confirmed cuts");
        Check(!management.Owns(releaseA)&&!management.Owns(releaseB)&&s.Finance.CashEok==cash,"no settlement for unsigned contracts");
        Check(s.Tryouts.Candidates.Count(c=>c.Player==releaseA)==1 && s.Tryouts.Candidates.Count(c=>c.Player==releaseB)==1 && !s.Tryouts.Candidates.Any(c=>c.Player==foreign),"domestic tryouts and foreign slot handling");
        Check(management.ReleaseUnsigned(date,allowed)==0,"no repeated release");

        // With all remaining eligible players unsigned, the simulated cuts must
        // stop at the cumulative minimum, not just check each cut in isolation.
        foreach(var p in RosterManagement.Players(s.Roster))p.ContractYears=0;
        var limited=management.PreviewUnsignedReleases(date).Where(x=>x.BlockReason==null).Select(x=>x.Player).ToList();
        var kept=RosterManagement.Players(s.Roster).Except(limited).ToList();
        Check(kept.Count>=35&&kept.Count(p=>p.IsPitcher)>=15&&kept.Count(p=>!p.IsPitcher)>=15,"cumulative roster protection");
        Check(management.ReleaseUnsigned(date,limited)==limited.Count,"execute roster-limited batch");
        Check(RosterManagement.Players(s.Roster).Count()==kept.Count,"minimum roster remains");
        Debug.Log("Unsigned bulk release preview, confirmation, zero cost and protection passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Selected Roster Batch")]
    public static void RunSelectedRosterBatch()
    {
        var s=new GameSession();
        var date=s.Calendar.CurrentDate;
        var m=s.RosterManagement;
        var all=RosterManagement.Players(s.Roster).ToList();
        foreach(var p in all)
        {
            p.ContractYears=1;p.RenewalPendingSeason=0;p.DraftEntrySeason=date.Year;
            p.PostingNegotiation=false;p.FACompensationReserved=false;p.MilitaryState=MilitaryDuty.Completed;
            p.MilitaryStart=p.MilitaryReturn=default;p.SalaryEok=4f;
        }
        var a=s.Roster.FirstTeam.First(p=>!p.IsForeignPlayer);
        var b=s.Roster.SecondTeam.First(p=>!p.IsForeignPlayer);
        var keep=all.First(p=>p!=a&&p!=b);
        var selected=new[]{a,b};
        s.Finance.CashEok=5f;
        var release=m.PreviewSelectedReleases(date,selected);
        var approved=release.Where(x=>x.BlockReason==null).ToList();
        Check(approved.Count==1&&approved[0].Player==a&&approved[0].CostEok==4f&&
            release[1].BlockReason!=null,"selected release considers combined settlement");
        Check(m.Owns(a)&&m.Owns(b)&&s.Finance.CashEok==5f,"release preview is non-mutating");
        s.Finance.CashEok=10f;
        Check(m.ReleaseSelected(date,selected,approved)==0&&m.Owns(a)&&m.Owns(b),"changed preview must not commit");
        approved=m.PreviewSelectedReleases(date,selected).Where(x=>x.BlockReason==null).ToList();
        Check(approved.Count==2&&m.ReleaseSelected(date,selected,approved)==2&&m.Owns(keep)&&!m.Owns(a)&&!m.Owns(b),
            "only approved selected players released");
        Check(Math.Abs(s.Finance.CashEok-2f)<.001f&&s.Tryouts.Candidates.Any(c=>c.Player==a)&&s.Tryouts.Candidates.Any(c=>c.Player==b),
            "exact cumulative settlement and tryout registration");
        Check(m.ReleaseSelected(date,selected,approved)==0,"duplicate batch release denied");
        foreach(var p in RosterManagement.Players(s.Roster)){p.ContractYears=0;p.RenewalPendingSeason=date.Year;}
        var remainder=RosterManagement.Players(s.Roster).ToList();
        var allowed=m.PreviewSelectedReleases(date,remainder).Where(x=>x.BlockReason==null).Select(x=>x.Player).ToList();
        var retained=remainder.Except(allowed).ToList();
        Check(retained.Count>=35&&retained.Count(p=>p.IsPitcher)>=15&&retained.Count(p=>!p.IsPitcher)>=15,
            "selected release preserves cumulative roster limits");

        var n=new GameSession();
        var renew=n.RosterManagement;
        var candidates=RosterManagement.Players(n.Roster).Where(p=>!p.IsForeignPlayer&&p.RenewalPendingSeason>0).Take(4).ToList();
        foreach(var p in candidates){p.ContractYears=0;p.PostingNegotiation=false;p.RenewalPendingSeason=date.Year;}
        candidates[2].PostingNegotiation=true;
        var chosen=candidates.Take(3).ToList();
        int offers=renew.SalaryNegotiations.Offers.Count;
        var plan=renew.PreviewSelectedRenewals(date,chosen,70);
        var accepted=plan.Where(x=>x.BlockReason==null).ToList();
        Check(accepted.Count==2&&plan[2].BlockReason!=null&&renew.SalaryNegotiations.Offers.Count==offers,
            "renewal preview shows valid and blocked players without offering");
        Check(renew.RenewSelected(date,chosen,70,accepted.Take(1),out _)==0&&candidates[0].ContractYears==0,
            "partial confirmation is rejected");
        Check(renew.RenewSelected(date,chosen,70,accepted,out var failures)==2&&failures.Count==0&&
            candidates[0].RenewalPendingSeason==0&&candidates[1].RenewalPendingSeason==0&&
            candidates[2].RenewalPendingSeason>0&&candidates[3].RenewalPendingSeason>0,
            "renew exactly confirmed eligible selected players");
        Check(renew.SalaryNegotiations.Offers.Count==offers+2,"batch records each successful individual contract");

        var foreignSession=new GameSession();
        foreignSession.Finance.CashEok=100f;
        var foreignManagement=foreignSession.RosterManagement;
        var foreignPlayers=new System.Collections.Generic.List<PlayerData>();
        for(int i=0;i<2;i++)
        {
            var foreign=foreignSession.ForeignMarket.Candidates.First(c=>!c.IsAsianQuota&&
                foreignSession.ForeignMarket.CanSign(c,foreignSession.Roster,out _));
            Check(PlayerRecruitment.SignForeign(foreignSession,foreign,out _)==null,"foreign renewal fixture");
            foreignPlayers.Add(foreign.Player);
        }
        foreach(var p in foreignPlayers){p.ContractYears=0;p.RenewalPendingSeason=date.Year;}
        var foreignPlan=foreignManagement.PreviewSelectedRenewals(date,foreignPlayers,70);
        Check(foreignPlan.All(x=>x.BlockReason==null&&x.BonusEok>0f),"foreign contract quote ready");
        foreignSession.Finance.CashEok=foreignPlan.Max(x=>x.BonusEok);
        float initialCash=foreignSession.Finance.CashEok;
        foreignPlan=foreignManagement.PreviewSelectedRenewals(date,foreignPlayers,70);
        var payable=foreignPlan.Where(x=>x.BlockReason==null).ToList();
        Check(payable.Count==1&&foreignPlan[1].BlockReason!=null,"foreign renewals respect combined bonus budget");
        Check(foreignManagement.RenewSelected(date,foreignPlayers,70,payable,out var foreignFailures)==1&&foreignFailures.Count==0&&
            Math.Abs(foreignSession.Finance.CashEok-(initialCash-payable[0].BonusEok))<.001f,
            "foreign renewal debits exactly the confirmed bonus");
        Debug.Log("Selected roster batch release and renewal passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Annual Foreign Contract Expiry")]
    public static void RunForeignExpiry()
    {
        var s = new GameSession();
        var market = s.ForeignMarket;
        var management = s.RosterManagement;
        int year = s.Calendar.CurrentDate.Year;
        var close = FAMarket.OpeningDate(year);
        var deadline = FAMarket.DeadlineDate(year + 1);
        var opening = deadline.AddDays(1);
        PlayerData Sign(bool asian)
        {
            var candidate = market.Candidates.First(c => c.IsAsianQuota == asian);
            Check(PlayerRecruitment.SignForeign(s, candidate, out _) == null, "new foreign contract");
            Check(candidate.Player.ContractYears == 1, "foreign contract always one year");
            return candidate.Player;
        }
        var keep = Sign(true);
        var decline = Sign(false);
        var expire = Sign(false);
        // Strong AI player whose club should choose to offer another one-year contract.
        var aiClub = s.Trades.Clubs[0];
        var aiCandidate = market.Candidates.First(c => !c.IsAsianQuota);
        var ai = aiCandidate.Player;
        ai.IsForeignPlayer = true; ai.IsAsianQuota = false; ai.ContractYears = 1; ai.SalaryEffectiveSeason = year;
        ai.ForeignContractTotalUsd = aiCandidate.AskingTotalUsd; ai.SalaryEok = ForeignPlayerMarket.UsdToEok(ai.ForeignContractTotalUsd);
        ai.Stuff = ai.Control = ai.Velocity = ai.Stamina = 95;
        ai.Contact = ai.Power = ai.Discipline = ai.Athleticism = 95;
        aiClub.Roster.AddToFirstTeam(ai); market.Remove(aiCandidate);
        int aiRenewals = ai.ForeignRenewals;
        var domestic = RosterManagement.Players(s.Roster).First(p => !p.IsForeignPlayer && p.ContractYears == 1 && p.ServiceSeasons < FAMarket.RequiredService(p));
        float oldSalary = keep.SalaryEok;
        s.FreeAgents.Advance(close, s.ClubName, league: s.League, operations: s.Rivals, tryouts: s.Tryouts);
        foreach (var p in new[] { keep, decline, expire })
        {
            Check(p.ContractYears == 0 && p.RenewalPendingSeason == year + 1, "foreign expiry creates unsigned renewal");
            Check(!s.Roster.GetPlayers(RosterLevel.FirstTeam).Contains(p) && !s.Roster.GetPlayers(RosterLevel.SecondTeam).Contains(p), "unsigned foreign excluded from both registered squads");
            Check(FinanceData.SalaryForSeason(p, year + 1) == 0f, "no unsigned annual payroll");
        }
        Check(domestic.ContractYears == 0 && domestic.RenewalPendingSeason == year + 1, "expired non-FA contract is pending, not silently extended");
        Check(FinanceData.SalaryForSeason(keep, year) == oldSalary && ForeignPlayerMarket.UsedUsd(s.Roster, year + 1, false) == 0 &&
            ForeignPlayerMarket.UsedUsd(s.Roster, year + 1, true) == 0, "prior salary retained but new cap excludes unsigned contracts");
        Check(ai.ContractYears == 1 && ai.ForeignRenewals == aiRenewals + 1 &&
            s.Rivals.Moves.Any(m => m.Player == ai && m.Kind == "외국인 재계약"), "AI makes a separate annual renewal");
        management.AutoRenewAll(close);
        Check(domestic.ContractYears == 1 && keep.ContractYears == 0 && expire.ContractYears == 0, "domestic delegation never auto-renews foreigners");

        int renewalCount = keep.ForeignRenewals;
        var renewal = management.RenewalQuote(keep, 70);
        float offer = renewal.AskingEok, bonus = renewal.AskingBonusEok;
        float beforeCash = s.Finance.CashEok;
        Check(bonus > 0f && management.Renew(keep, offer, bonus, 70, opening) != null, "foreign renewal closed at opening");
        Check(management.ReviewRenewal(keep, (float)Math.Round(renewal.MinimumEok + renewal.MinimumBonusEok - .01f, 2), 0f, 70, deadline) != null && s.Finance.CashEok == beforeCash, "insufficient guaranteed total rejected without payment");
        Check(management.Renew(keep, offer, bonus, 70, deadline) == null && keep.ContractYears == 1 &&
            keep.RenewalPendingSeason == 0 && keep.ForeignRenewals == renewalCount + 1, "explicit Asian-quota renewal for one season");
        Check(Math.Abs(s.Finance.CashEok - (beforeCash - bonus)) < .001f &&
            Math.Abs(keep.AnnualSigningBonusEok - bonus) < .001f &&
            ForeignPlayerMarket.UsedUsd(s.Roster, year + 1, true) == ForeignPlayerMarket.EokToUsd(offer + bonus), "signing bonus paid once and included in cap");
        Check(management.Renew(keep, offer, bonus, 70, deadline) != null && Math.Abs(s.Finance.CashEok - (beforeCash - bonus)) < .001f, "cannot pay twice");
        var roundtrip = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(roundtrip.RosterManagement.SalaryNegotiations.Offers.Any(o => o.Player.Name == keep.Name && o.Outcome == "합의" &&
            Math.Abs(o.OfferedBonusEok - bonus) < .001f), "bonus negotiation survives save roundtrip");
        var v26 = GameSaveStore.Decode(GameSaveStore.EncodeV26ForTest(s), 26);
        Check(v26.RosterManagement.SalaryNegotiations.Offers.Any(o => o.Player.Name == keep.Name && o.OfferedBonusEok == 0f), "v26 history migrates with no bonus fields");
        float cash = s.Finance.CashEok;
        int slots = s.Roster.GetRegularForeignCount();
        Check(management.DeclineForeignRenewal(decline, close) == null && !management.Owns(decline) &&
            s.Roster.GetRegularForeignCount() == slots - 1 && s.Finance.CashEok == cash, "decline frees slot without penalty");
        Check(management.ExpireUnsignedForeign(deadline) == 0 && management.Owns(expire), "last day permits negotiation");
        Check(management.ExpireUnsignedForeign(opening) == 1 && !management.Owns(expire) &&
            management.Owns(keep) && keep.ContractYears == 1 && s.Roster.GetRegularForeignCount() == 0, "opening releases only unsigned foreign players");
        Check(management.ExpireUnsignedForeign(opening) == 0, "expiry is idempotent");

        s.FreeAgents.Advance(FAMarket.OpeningDate(year + 1), s.ClubName);
        Check(keep.ContractYears == 0 && keep.RenewalPendingSeason == year + 2, "renewed foreign must renew again next year");

        var legacy = new GameSession();
        var legacyCandidate = legacy.ForeignMarket.Candidates.First(c => !c.IsAsianQuota);
        Check(PlayerRecruitment.SignForeign(legacy, legacyCandidate, out _) == null, "legacy fixture");
        legacyCandidate.Player.RenewalPendingSeason = year; // previous save encoded pending as 1 year
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(legacy));
        var pending = RosterManagement.Players(restored.Roster).Single(p => p.IsForeignPlayer && p.Name == legacyCandidate.Player.Name);
        Check(pending.ContractYears == 0 && pending.RenewalPendingSeason == year &&
            !restored.Roster.FirstTeam.Contains(pending), "legacy pending foreign restored as unsigned");
        Debug.Log("Annual foreign contract expiry, renewal, release, cap and save migration passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Domestic Salary Aging and Raise Limits")]
    public static void RunDomesticAgeSalaryQuotes()
    {
        var s = new GameSession();
        var season = s.League.Current;
        season.Schedule.Clear();
        int year = season.Year + 1;
        PlayerData Fixture(string name, int age, float salary, int pa, int hits)
        {
            var p = new PlayerData { Name = name, Type = PlayerType.Batter, PrimaryPosition = "1B",
                Age = age, SalaryEok = salary, RenewalPendingSeason = year, DraftEntrySeason = season.Year,
                Contact = 95, Power = 95, Discipline = 95, Athleticism = 95 };
            var record = new SeasonPlayerRecord { Player = p };
            record.Batting.PA = pa; record.Batting.AB = pa * 9 / 10;
            record.Batting.BB = pa / 10; record.Batting.H = hits; record.Batting.HR = hits / 5; record.Batting.R = hits / 2;
            season.Players.Add(p, record);
            return p;
        }
        var young = Fixture("전성기", 28, 5f, 500, 170);
        var old = Fixture("고령", 40, 5f, 500, 170);
        var inactive = Fixture("미출전", 28, 5f, 0, 0);
        var weak = Fixture("부진", 28, 5f, 500, 65);
        var breakout = Fixture("저연봉 활약", 25, .5f, 550, 220);
        var data = new SalaryNegotiationData();
        SalaryQuote Quote(PlayerData p) => data.Quote(p, s.League, 70);
        Check(SalaryNegotiationData.AgeValue(young) == 1f &&
            SalaryNegotiationData.AgeValue(old) < .60f, "Age value declines beyond peak");
        Check(Quote(young).AskingEok > Quote(old).AskingEok &&
            Quote(young).AskingEok > Quote(weak).AskingEok, "Production and age matter for identical ability and prior pay");
        Check(Quote(young).AskingEok <= 5.90f && Quote(old).AskingEok >= 3.75f &&
            Quote(inactive).AskingEok <= 5f, "Raise caps, no-play freeze and existing cut floor");
        Check(Quote(breakout).AskingEok > .5f && Quote(breakout).AskingEok <= 1.50f + .001f,
            "Low-pay breakout remains bounded");
        Check(SalaryNegotiationData.DomesticAsking(young, year) <= 5.25f, "Missing league history caps rise at 5%");
        Check(SalaryNegotiationData.RecommendedFAYears(young) == 4 && SalaryNegotiationData.RecommendedFAYears(old) == 1 &&
            SalaryNegotiationData.FAAnnualSalary(young, year, 4, s.League) >
                SalaryNegotiationData.FAAnnualSalary(old, year, 1, s.League), "FA term and projected contract value");
        Check(SalaryNegotiationData.AgeValue(old, 3) < SalaryNegotiationData.AgeValue(old), "Future years age");
        float before = SalaryNegotiationData.AgeValue(old);
        PlayerTitles.GrantMajorLeaguer(old, new DateTime(season.Year, 1, 1), 0);
        Check(SalaryNegotiationData.AgeValue(old) > before, "MLB longevity title is respected");
        Check(young.SalaryEok == 5f && old.SalaryEok == 5f && breakout.SalaryEok == .5f && data.Offers.Count == 0,
            "Quotes never rewrite existing contracts");
        var negotiated = Quote(breakout);
        Check(negotiated.MinimumEok >= breakout.SalaryEok && negotiated.MinimumEok < negotiated.AskingEok && negotiated.CounterEok <= negotiated.AskingEok,
            "A low-paid breakout leaves genuine room below the asking price");
        var easy = new ContractTerms();
        easy.Incentives.Add(new ContractIncentive { Metric = ContractMetric.Hits, Threshold = 100f, AmountEok = 1f });
        var hard = new ContractTerms();
        hard.Incentives.Add(new ContractIncentive { Metric = ContractMetric.Hits, Threshold = 300f, AmountEok = 1f });
        float easyValue = SalaryNegotiationData.ValuedAnnualOptions(young, s.League, year, easy);
        float hardValue = SalaryNegotiationData.ValuedAnnualOptions(young, s.League, year, hard);
        Check(easyValue > .75f && easyValue > hardValue * 2f && easyValue <= 1f,
            "Achievable incentives are credited close to their actual value but unlikely ones are discounted");
        var extension = new ContractTerms { Extension = ContractExtensionKind.Player, ExtensionSalaryEok = 5f };
        float playerValue = SalaryNegotiationData.ValuedExtension(young, s.League, year, extension, 5f);
        extension.Extension = ContractExtensionKind.Club;
        Check(playerValue > 4f && SalaryNegotiationData.ValuedExtension(young, s.League, year, extension, 5f) < 2f,
            "Player-controlled extension matters more than the club's unilateral option");
        Debug.Log("Domestic salary aging, market values, negotiation and raise limits passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Rookie Salary Breakout")]
    public static void RunRookieSalaryBreakout()
    {
        var s = new GameSession();
        var season = s.League.Current;
        season.Schedule.Clear();
        season.Players.Clear();
        int year = season.Year + 1;
        float prior = LeagueEconomy.MinimumDomesticSalary(season.Year);
        float indexedMin = LeagueEconomy.MinimumDomesticSalary(year);
        PlayerData Fixture(string name, PlayerType type, string position, float salary)
        {
            var p = new PlayerData { Name = name, Type = type, PrimaryPosition = position,
                Age = 21, DraftEntrySeason = season.Year, SalaryEok = salary,
                ServiceSeasons = 1, PostingServiceSeasons = 1, RenewalPendingSeason = year,
                Contact = 72, Power = 72, Discipline = 72, Athleticism = 72,
                Stuff = 72, Control = 72, Velocity = 72, Stamina = 72 };
            season.Players.Add(p, new SeasonPlayerRecord { Player = p });
            return p;
        }
        void Bat(PlayerData p, int pa, int hits, int hr, int doubles, int runs)
        {
            var b = season.Players[p].Batting;
            b.PA = pa; b.AB = pa * 9 / 10; b.BB = pa / 10;
            b.H = hits; b.HR = hr; b.Doubles = doubles; b.R = runs;
        }
        void Pitch(PlayerData p, int outs, int er)
        {
            var line = season.Players[p].Pitching;
            line.Outs = outs; line.ER = er;
        }
        // Fixed background players make the wRC+ and ERA- bands reproducible.
        for (int i = 0; i < 24; i++)
        {
            Bat(Fixture("기준 타자" + i, PlayerType.Batter, "CF", 3f), 500, 120, 10, 25, 60);
            Pitch(Fixture("기준 투수" + i, PlayerType.Pitcher, "SP", 3f), 450, 75);
        }
        var regular = Fixture("신인 주전", PlayerType.Batter, "CF", prior);
        var good = Fixture("신인 우수", PlayerType.Batter, "1B", prior);
        var elite = Fixture("신인 특급", PlayerType.Batter, "SS", prior);
        var tiny = Fixture("신인 소표본", PlayerType.Batter, "RF", prior);
        var inactive = Fixture("신인 미출전", PlayerType.Batter, "RF", prior);
        var ace = Fixture("신인 선발 에이스", PlayerType.Pitcher, "SP", prior);
        var reliever = Fixture("신인 불펜 에이스", PlayerType.Pitcher, "RP", prior);
        var established = Fixture("고액 주전", PlayerType.Batter, "SS", 5f);
        established.Age = 29; established.PostingServiceSeasons = 8;
        Bat(regular, 500, 120, 10, 25, 60);
        Bat(good, 500, 142, 16, 25, 72);
        Bat(elite, 500, 170, 30, 25, 90);
        Bat(established, 500, 170, 30, 25, 90);
        Bat(tiny, 20, 14, 5, 2, 12);
        Pitch(ace, 450, 30);
        Pitch(reliever, 150, 10);
        var data = new SalaryNegotiationData();
        SalaryQuote Quote(PlayerData p) => data.Quote(p, s.League, 70);
        Check(Quote(regular).AskingEok >= prior * 1.45f && Quote(regular).AskingEok <= prior * 1.6f + .011f,
            "Average full-season rookie earns a moderate increase");
        Check(Quote(good).AskingEok >= prior * 1.9f && Quote(good).AskingEok <= prior * 2f + .011f,
            "Strong rookie can nearly double the initial salary");
        foreach (var p in new[] { elite, ace, reliever })
        {
            var q = Quote(p);
            Check(q.AskingEok >= prior * 2.9f && q.AskingEok <= prior * 3f + .011f &&
                q.CounterEok >= prior * 2.5f && q.CounterEok <= q.AskingEok,
                "Elite rookie hitter, starter and reliever can reach triple demand and negotiate");
            Check(q.Evidence.Contains("1군 활약 보상"), "Breakout reason is visible in the renewal quote");
        }
        Check(Quote(tiny).AskingEok < prior * 1.5f && Quote(inactive).AskingEok == indexedMin,
            "Tiny sample and no major-league appearance cannot trigger breakout");
        Check(Quote(established).AskingEok <= 5f * 1.18f + .001f, "High salary keeps the ordinary increase ceiling");
        float aiSalary = Quote(ace).CounterEok;
        RosterManagement.CloseExpiredContract(ace, false, year, s.League, 70);
        Check(Math.Abs(ace.SalaryEok - aiSalary) < .001f && ace.RenewalPendingSeason == 0 &&
            ace.ContractYears == 1, "Rival renewals apply the same breakout formula");
        Check(Quote(elite).AskingEok > elite.SalaryEok && elite.SalaryEok == prior,
            "Calculating an owner quote does not change an existing contract");
        Debug.Log("Rookie salary breakout, samples, pitcher roles and AI renewal passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Low-paid Roster Salary Catch-up")]
    public static void RunLowPaidRosterSalaryCatchUp()
    {
        var s = new GameSession();
        var major = s.League.Current;
        var farm = s.League.Futures.ForYear(major.Year);
        major.Schedule.Clear(); major.Players.Clear();
        farm.Schedule.Clear(); farm.Players.Clear();
        int year = major.Year + 1;
        PlayerData Fixture(string name, PlayerType type, string position, float salary = .6f)
        {
            return new PlayerData { Name = name, Type = type, PrimaryPosition = position,
                Age = 28, ServiceSeasons = 5, PostingServiceSeasons = 5, DraftEntrySeason = major.Year - 5,
                SalaryEok = salary, RenewalPendingSeason = year, Contact = 62, Power = 62,
                Discipline = 62, Athleticism = 62, Stuff = 62, Control = 62, Velocity = 62, Stamina = 62 };
        }
        void Bat(LeagueSeason season, PlayerData player, int pa, int hits, int hr, int doubles, int runs)
        {
            var r = new SeasonPlayerRecord { Player = player };
            r.Batting.PA = pa; r.Batting.AB = pa * 9 / 10; r.Batting.BB = pa / 10;
            r.Batting.H = hits; r.Batting.HR = hr; r.Batting.Doubles = doubles; r.Batting.R = runs;
            season.Players.Add(player, r);
        }
        void Pitch(LeagueSeason season, PlayerData player, int outs, int er, bool starter)
        {
            var r = new SeasonPlayerRecord { Player = player, PitchingGames = starter ? 20 : 40 };
            r.Pitching.Outs = outs; r.Pitching.ER = er; r.Pitching.Starts = starter ? 20 : 0;
            season.Players.Add(player, r);
        }
        for (int i = 0; i < 20; i++)
        {
            Bat(major, Fixture("1군 기준" + i, PlayerType.Batter, "CF"), 500, 120, 10, 25, 60);
            Bat(farm, Fixture("2군 기준" + i, PlayerType.Batter, "CF"), 350, 84, 7, 17, 42);
            Pitch(farm, Fixture("2군 투수 기준" + i, PlayerType.Pitcher, "SP"), 300, 50, true);
        }
        var regular = Fixture("저연봉 1군 주전", PlayerType.Batter, "1B");
        var backup = Fixture("저연봉 1군 백업", PlayerType.Batter, "LF");
        var reserve = Fixture("2군 주전", PlayerType.Batter, "SS");
        var farmStarter = Fixture("2군 선발", PlayerType.Pitcher, "SP");
        var farmReliever = Fixture("2군 불펜", PlayerType.Pitcher, "RP");
        var weak = Fixture("2군 부진", PlayerType.Batter, "RF");
        var tiny = Fixture("2군 소표본", PlayerType.Batter, "2B");
        var inactive = Fixture("미출전", PlayerType.Batter, "RF");
        var expensive = Fixture("기존 고액 연봉", PlayerType.Batter, "1B", 5f);
        Bat(major, regular, 500, 120, 10, 25, 60);
        Bat(major, backup, 250, 60, 5, 12, 30);
        Bat(major, expensive, 500, 120, 10, 25, 60);
        Bat(farm, reserve, 350, 84, 7, 17, 42);
        Bat(farm, weak, 350, 35, 1, 3, 10);
        Bat(farm, tiny, 15, 9, 3, 2, 7);
        Pitch(farm, farmStarter, 300, 50, true);
        Pitch(farm, farmReliever, 120, 20, false);
        var data = new SalaryNegotiationData();
        SalaryQuote Quote(PlayerData p) => data.Quote(p, s.League, 70);
        Check(Quote(regular).AskingEok >= .80f && Quote(regular).AskingEok <= .95f &&
            Quote(backup).AskingEok >= .72f, "Underpaid veteran regulars and backups catch up gradually");
        foreach (var p in new[] { reserve, farmStarter, farmReliever })
        {
            var q = Quote(p);
            Check(q.AskingEok >= .72f && q.AskingEok <= .82f &&
                q.CounterEok > p.SalaryEok && q.Evidence.Contains("2군"),
                "Full farm season earns meaningful raises for both hitter and pitcher roles");
        }
        Check(Quote(weak).AskingEok <= .64f && Quote(tiny).AskingEok <= .64f && Quote(inactive).AskingEok <= .60f,
            "Weak, tiny or absent record cannot trigger catch-up");
        Check(Quote(expensive).AskingEok <= 5f * 1.08f + .001f, "Normal salary still uses normal limits");
        float counter = Quote(reserve).CounterEok;
        RosterManagement.CloseExpiredContract(reserve, false, year, s.League, 70);
        Check(Math.Abs(counter - reserve.SalaryEok) < .0001f, "Same farm catch-up for AI clubs");
        Debug.Log("Low-paid roster salary catch-up passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/FA Market Price Discovery")]
    public static void RunFAMarketPriceDiscovery()
    {
        var s = new GameSession();
        var market = s.FreeAgents;
        var date = new DateTime(market.WindowYear, 1, 1);
        var club = s.Trades.Clubs[0];
        club.Roster.FirstTeam.Clear(); club.Roster.SecondTeam.Clear();
        club.PriorityPosition = "1B"; club.CashEok = 200f; club.PayrollBudgetEok = 100f;
        foreach (var other in s.Trades.Clubs.Skip(1)) other.PayrollBudgetEok = 0f;
        var p = new PlayerData { Name = "FA 시장 테스트", Type = PlayerType.Batter, PrimaryPosition = "1B",
            Age = 28, SalaryEok = 4f, ContractYears = 0, Contact = 95, Power = 95, Discipline = 95, Athleticism = 95,
            LastSeasonRegistrationDays = RosterManagement.RegistrationDaysPerSeason,
            Ambition = new PlayerAmbitionState { Kind = PlayerAmbitionKind.Money } };
        var candidate = new FACandidate { Player = p, Grade = "C", Origin = null, PreviousSalaryEok = p.SalaryEok,
            Asking = new FAOffer { Years = 3, SalaryEok = 20f, BonusEok = 15f }, Preference = "보장액 우선",
            PreviousContractEnd = FAMarket.OpeningDate(market.WindowYear - 1) };
        market.RestoreReturnedCandidate(candidate);
        int count = market.Candidates.Count;
        var bid = market.BestRivalBid(date, candidate);
        Check(bid != null && bid.Club == club && bid.Offer.SalaryEok <= SalaryNegotiationData.FAAnnualSalary(p,market.WindowYear,3,s.League)*1.55f + .001f, "Only the funded, interested club submits a bid");
        float initialBid = bid.Offer.SalaryEok;
        candidate.Asking.SalaryEok = 50f;
        Check(market.BestRivalBid(date, candidate).Offer.SalaryEok == initialBid,
            "AI bids do not rise in response to an inflated agent demand");
        market.RefreshMarketQuotes(date, s.League);
        float competitiveAsk = candidate.Asking.SalaryEok;
        Check(competitiveAsk >= initialBid && competitiveAsk < 50f, "Opening demand tracks the competing bid");
        market.RefreshMarketQuotes(date, s.League);
        Check(candidate.Asking.SalaryEok == competitiveAsk, "Repeated market refresh does not compound price cuts");
        club.PayrollBudgetEok = 0f;
        market.RefreshMarketQuotes(FAMarket.DeadlineDate(market.WindowYear), s.League);
        Check(market.BestRivalBid(date, candidate) == null && candidate.Asking.SalaryEok < competitiveAsk,
            "No affordable rival offer reduces an unsigned player's demand");
        Check(market.Candidates.Count == count && p.ContractYears == 0 && p.SalaryEok == 4f &&
            club.Roster.FirstTeam.Count == 0 && club.CashEok == 200f && market.OwnAcquisitions == 0,
            "Virtual price discovery does not consume cash, roster slots or acquisitions");
        // A higher player proposal is no longer guaranteed to be the final bid.
        club.PayrollBudgetEok = 100f;
        bid = market.BestRivalBid(date, candidate);
        var playerOffer = new FAOffer { Years = bid.Offer.Years, SalaryEok = bid.Offer.SalaryEok,
            BonusEok = bid.Offer.BonusEok + .10f, OptionEok = bid.Offer.OptionEok, Terms = bid.Offer.Terms };
        float ownCash = s.Finance.CashEok;
        Check(market.Review(date, candidate, playerOffer, Array.Empty<PlayerData>(), 100, s.Difficulty) == null &&
            candidate.CounterRounds == 0 && market.OwnSuperiorBids == 0, "Offer preview does not submit a counter or count as a bid");
        string result = market.Sign(date, s.ClubName, candidate, playerOffer, Array.Empty<PlayerData>(), 100, s.Difficulty);
        Check(result != null && result.Contains("재입찰") && candidate.CounterRounds == 1 &&
            market.Candidates.Contains(candidate) && club.CashEok == 200f && s.Finance.CashEok == ownCash,
            "AI can counter a valid user offer without spending money or signing");
        Check(market.BestRivalBid(date, candidate) == candidate.CounterBids.Single() &&
            market.Review(date, candidate, playerOffer, Array.Empty<PlayerData>(), 100, s.Difficulty) != null,
            "Actual counter remains on the table and cannot be bypassed");
        Check(market.OwnSuperiorBids == 1 && market.BestOwnFAWindowTotalEok == 0d,
            "Actual superior submission counts, but a counter is not a signed contract");
        Check(market.Sign(date, s.ClubName, candidate, playerOffer, Array.Empty<PlayerData>(), 100, s.Difficulty) != null &&
            market.OwnSuperiorBids == 1, "Rejected duplicate does not count");
        var restoredCounter = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var restoredCandidate = restoredCounter.FreeAgents.Candidates.Single(x => x.Player.Name == p.Name);
        Check(restoredCounter.FreeAgents.OwnSuperiorBids == 1 &&
            restoredCandidate.CounterRounds == 1 && restoredCandidate.CounterBids.Count == 1 &&
            ReferenceEquals(restoredCandidate.CounterBids[0].Club, restoredCounter.Trades.Clubs[0]),
            "Counteroffer and its rival club reference survive save/load");
        // A large but financially valid voluntary bid exceeds every AI ceiling.
        var final = new FAOffer { Years = 3, SalaryEok = 100f };
        Check(market.Sign(date, s.ClubName, candidate, final, Array.Empty<PlayerData>(), 100, s.Difficulty) == null &&
            !market.Candidates.Contains(candidate), "AI cannot raise indefinitely beyond willingness");
        Check(market.OwnSuperiorBids == 2 && Math.Abs(market.OwnFAContractTotalEok(market.WindowYear) - 300d) < .001d,
            "Winning upper bid and signed base-term contract counted once");
        Debug.Log("Independent FA bids, falling unsigned demand, counteroffers and pure price discovery passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Multi Club FA Auction")]
    public static void RunMultiClubFAAuction()
    {
        var s = new GameSession();
        var market = s.FreeAgents;
        var date = new DateTime(market.WindowYear, 1, 1);
        var rivals = s.Trades.Clubs.Take(3).ToArray();
        foreach (var club in s.Trades.Clubs) club.PayrollBudgetEok = 0f;
        foreach (var club in rivals)
        {
            club.Roster.FirstTeam.Clear(); club.Roster.SecondTeam.Clear();
            club.PriorityPosition = "1B"; club.Strategy = "우승 도전";
            club.CashEok = 200f; club.PayrollBudgetEok = 150f;
        }
        var p = new PlayerData { Name = "복수 FA 경쟁 테스트", Type = PlayerType.Batter, PrimaryPosition = "1B",
            Age = 28, SalaryEok = 4f, ContractYears = 0, Contact = 95, Power = 95, Discipline = 95, Athleticism = 95,
            LastSeasonRegistrationDays = RosterManagement.RegistrationDaysPerSeason,
            Ambition = new PlayerAmbitionState { Kind = PlayerAmbitionKind.Money } };
        var c = new FACandidate { Player = p, Grade = "C", Origin = null, PreviousSalaryEok = p.SalaryEok,
            Asking = new FAOffer { Years = 3, SalaryEok = 50f }, Preference = "보장액 우선",
            PreviousContractEnd = FAMarket.OpeningDate(market.WindowYear - 1) };
        market.Candidates.Clear();
        market.RestoreReturnedCandidate(c);
        float winNow = RivalOperations.FAInterest(rivals[0],c,3);
        rivals[0].Strategy = "리빌딩";
        float rebuild = RivalOperations.FAInterest(rivals[0],c,3);
        rivals[0].Strategy = "우승 도전"; rivals[0].PriorityPosition = "SS";
        float nonPriority = RivalOperations.FAInterest(rivals[0],c,3);
        rivals[0].PriorityPosition = "1B";
        Check(winNow > rebuild && winNow > nonPriority, "Win-now and priority position independently increase bidding ceiling");
        market.RefreshMarketQuotes(date,s.League);
        var bids = market.RivalBids(date,c);
        Check(bids.Count == 3 && bids.Select(b => b.Club).Distinct().Count() == 3 &&
            bids.All(b => rivals.Contains(b.Club)), "Three funded competitors; six excluded");
        Check(c.CounterRounds == 0 && c.CounterBids.Count == 0, "Opening bid review is non-binding");
        var bid = bids.First();
        var offer = new FAOffer { Years = bid.Offer.Years, SalaryEok = bid.Offer.SalaryEok,
            BonusEok = bid.Offer.BonusEok + .10f, OptionEok = bid.Offer.OptionEok, Terms = bid.Offer.Terms };
        float cash = s.Finance.CashEok;
        string result = market.Sign(date,s.ClubName,c,offer,Array.Empty<PlayerData>(),100,s.Difficulty);
        Check(result != null && result.Contains("재입찰") && c.CounterRounds == 1 &&
            c.CounterBids.Select(b => b.Club).Distinct().Count() >= 2 &&
            c.CounterBids.Count == c.CounterBids.Select(b => b.Club).Distinct().Count(),
            "Multiple independent clubs can overbid in the same player submission");
        Check(market.Candidates.Contains(c) && p.ContractYears == 0 && rivals.All(r => r.CashEok == 200f) &&
            s.Finance.CashEok == cash, "No funds or player reserved before final signing");
        var copy = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var restored = copy.FreeAgents.Candidates.Single(x => x.Player.Name == p.Name);
        Check(restored.CounterRounds == 1 && restored.CounterBids.Count == c.CounterBids.Count &&
            restored.CounterBids.All(b => copy.Trades.Clubs.Contains(b.Club)), "Multi-club standing bids survive save/load");
        // Standing bids survive the owner passing and are eligible for the closing auction.
        copy.FreeAgents.Advance(FAMarket.DeadlineDate(copy.FreeAgents.WindowYear),copy.ClubName,league:copy.League);
        Check(!copy.FreeAgents.Candidates.Contains(restored) &&
            copy.Trades.Clubs.Count(r => RosterManagement.Players(r.Roster).Contains(restored.Player)) == 1,
            "Restored standing bids can settle into one contract");
        // Fresh, untouched negotiation: AI must also raise against AI without an owner bid.
        c.CounterRounds = 0; c.CounterBids.Clear();
        market.Advance(FAMarket.DeadlineDate(market.WindowYear),s.ClubName,league:s.League);
        Check(!market.Candidates.Contains(c) && rivals.Count(r => RosterManagement.Players(r.Roster).Contains(p)) == 1 &&
            p.ContractYears == 3 && market.History.Any(h => h.Player == p &&
                h.Detail.Contains("경쟁 3개 구단") && !h.Detail.Contains("재입찰 0건")) &&
            p.SalaryEok > bid.Offer.SalaryEok,
            "AI-only date generates real raises, awards exactly one contract and records competition");
        Debug.Log("Multi-club FA auction and strategy preferences passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/FA Cap Budget Pricing")]
    public static void RunFACapBudgetPricing()
    {
        var s = new GameSession();
        var market = s.FreeAgents;
        int year = market.WindowYear;
        var date = new DateTime(year, 1, 1);
        market.Candidates.Clear();
        foreach (var rival in s.Trades.Clubs) rival.PayrollBudgetEok = 0f;
        var club = s.Trades.Clubs[0];
        club.Roster.FirstTeam.Clear(); club.Roster.SecondTeam.Clear();
        club.Roster.FranchiseCapChoice = null;
        club.Roster.DomesticCapUpperStreak = 0;
        club.Strategy = "균형 운영"; club.PriorityPosition = "1B";
        club.CashEok = 1000f; club.PayrollBudgetEok = 1000f;
        s.Finance.DomesticCapBands[year] = new DomesticCapBand
            { Year = year, UpperEok = 100f, LowerEok = 65f, AverageEok = 83.33f };
        PlayerData Reserve(int i, float salary) => new PlayerData {
            Name = "캡 검증 " + i, Type = PlayerType.Batter, PrimaryPosition = "SS",
            Age = 26, SalaryEok = salary, ContractYears = 1, DraftEntrySeason = 0,
            Contact = 65, Power = 65, Discipline = 65, Athleticism = 65 };
        for (int i = 0; i < 20; i++) club.Roster.SecondTeam.Add(Reserve(i, 1f));
        var p = new PlayerData { Name = "FA 캡 테스트", Type = PlayerType.Batter, PrimaryPosition = "1B",
            Age = 28, SalaryEok = 4f, ContractYears = 0, DraftEntrySeason = 0,
            Contact = 95, Power = 95, Discipline = 95, Athleticism = 95,
            Ambition = new PlayerAmbitionState { Kind = PlayerAmbitionKind.Money },
            LastSeasonRegistrationDays = RosterManagement.RegistrationDaysPerSeason };
        var c = new FACandidate { Player = p, Grade = "C", Origin = null, PreviousSalaryEok = p.SalaryEok,
            Asking = new FAOffer { Years = 3, SalaryEok = 50f }, Preference = "보장액 우선",
            PreviousContractEnd = FAMarket.OpeningDate(year - 1) };
        market.RestoreReturnedCandidate(c);
        float Cost(FAOffer o) => o.SalaryEok + o.BonusEok / o.Years + o.AnnualOptions;
        float Cap(FAOffer o) => s.Finance.GetDomesticCapPayroll(club.Roster, year, true, null, Cost(o), p);
        var loose = market.BestRivalBid(date, c);
        Check(loose != null && loose.Club == club && Cap(loose.Offer) <= 100.001f, "Funded club can bid within cap");
        club.PriorityPosition = "SS";
        var secondary = market.BestRivalBid(date, c);
        Check(secondary != null && secondary.Offer.SalaryEok < loose.Offer.SalaryEok,
            "Priority changes salary independently of cash, cap and player ability");
        club.PriorityPosition = "1B";
        foreach (var reserve in club.Roster.SecondTeam) reserve.SalaryEok = 4.9f;
        var tight = market.BestRivalBid(date, c);
        Check(tight != null && tight.Offer.SalaryEok < loose.Offer.SalaryEok && Cap(tight.Offer) <= 100.002f,
            "Tight cap reduces bid including signing bonus and potential options");
        Check(club.CashEok == 1000f && p.ContractYears == 0 && club.Roster.SecondTeam.Count == 20,
            "Virtual price probes leave cash and roster unchanged");
        foreach (var reserve in club.Roster.SecondTeam) reserve.SalaryEok = 4.99f;
        Check(market.BestRivalBid(date, c) == null, "Ordinary club cannot worsen the cap to sign");
        club.Strategy = "우승 도전";
        var urgent = market.BestRivalBid(date, c);
        Check(urgent != null && Cap(urgent.Offer) > 100f && Cap(urgent.Offer) <= 104.002f,
            "Funded urgent contender can spend only a bounded over-cap allowance");
        club.Roster.DomesticCapUpperStreak = 2;
        Check(market.BestRivalBid(date, c) == null, "Repeated cap penalties prevent further speculative overage");

        // Compare the fast projection against the authoritative top-40 cap, including
        // an outgoing compensation player, cutoff ties and franchise exemptions.
        club.Roster.SecondTeam.Clear();
        club.Roster.FranchiseCapClubId = 1;
        for (int i = 0; i < 45; i++) club.Roster.SecondTeam.Add(Reserve(i, 1f + i / 5));
        var outgoing = club.Roster.SecondTeam[44];
        var veteran = club.Roster.SecondTeam[39];
        for (int y = year - 7; y < year; y++)
        {
            FinanceData.RegisterClubSeason(p, 1, y);
            FinanceData.RegisterClubSeason(veteran, 1, y);
            FinanceData.RegisterClubSeason(outgoing, 1, y);
        }
        foreach (var chosen in new PlayerData[] { null, veteran, p, outgoing })
        {
            club.Roster.FranchiseCapChoiceSeason = year;
            club.Roster.FranchiseCapChoice = chosen;
            var projection = s.Finance.PrepareDomesticCapOffer(club.Roster, year, outgoing, p);
            foreach (float cost in new[] { .3f, 1f, 2f, 4f, 8f, 9f, 20f })
            {
                var actual = s.Finance.GetDomesticCapPayroll(club.Roster, year, true, outgoing, cost, p);
                Check(Math.Abs(projection.Project(cost) - actual) <= .002f, "Projection agrees with authoritative cap");
                Check(projection.MaximumIncomingCost(actual + .1f) + .002f >= cost, "Projected budget inverts cap");
            }
        }
        Debug.Log("FA cap, need, risk and franchise projection passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Foreign Performance Contract Quotes")]
    public static void RunForeignPerformanceQuotes()
    {
        var s = new GameSession();
        var season = s.League.Current;
        season.Schedule.Clear(); // synthetic completed season; controlled league baselines
        PlayerData Fixture(string name, PlayerType type, string position, bool asian = false)
        {
            var p = new PlayerData { Name = name, Type = type, PrimaryPosition = position, Age = 29, IsForeignPlayer = true, IsAsianQuota = asian,
                SalaryEok = asian ? 2f : 10f, ForeignContractTotalUsd = asian ? 200000 : 900000, RenewalPendingSeason = season.Year + 1 };
            season.Players.Add(p, new SeasonPlayerRecord { Player = p });
            return p;
        }
        var star = Fixture("우수 외국인 타자", PlayerType.Batter, "1B");
        var weak = Fixture("부진 외국인 타자", PlayerType.Batter, "1B");
        var tiny = Fixture("소표본 외국인 타자", PlayerType.Batter, "1B");
        var asian = Fixture("우수 아시아쿼터 타자", PlayerType.Batter, "1B", true);
        void Bat(PlayerData p, int pa, int ab, int hits, int hr, int walks, int runs)
        {
            var b = season.Players[p].Batting;
            b.PA = pa; b.AB = ab; b.H = hits; b.HR = hr; b.BB = walks; b.R = runs;
        }
        Bat(star, 500, 440, 160, 35, 60, 90);
        Bat(weak, 500, 470, 85, 4, 30, 25);
        Bat(tiny, 10, 9, 5, 2, 1, 4);
        Bat(asian, 500, 440, 160, 35, 60, 90);
        var ace = Fixture("우수 외국인 투수", PlayerType.Pitcher, "SP");
        var poor = Fixture("부진 외국인 투수", PlayerType.Pitcher, "SP");
        var reliever = Fixture("우수 외국인 불펜", PlayerType.Pitcher, "RP");
        void Pitch(PlayerData p, int outs, int er) { var line = season.Players[p].Pitching; line.Outs = outs; line.ER = er; }
        Pitch(ace, 450, 40); Pitch(poor, 450, 100); Pitch(reliever, 150, 13);
        var data = new SalaryNegotiationData();
        SalaryQuote Quote(PlayerData p) => data.Quote(p, s.League, 70);
        // Compare batters/pitchers of every contract category in one completed-season batch.
        var batch = new System.Collections.Generic.Dictionary<LeagueSeason, LeagueAnalytics>();
        void CheckBatch(PlayerData p)
        {
            var single = Quote(p);
            var cached = data.Quote(p, s.League, 70, batch);
            Check(single.AskingEok == cached.AskingEok && single.MinimumEok == cached.MinimumEok &&
                single.CounterEok == cached.CounterEok && single.AskingBonusEok == cached.AskingBonusEok &&
                single.MinimumBonusEok == cached.MinimumBonusEok && single.CounterBonusEok == cached.CounterBonusEok &&
                single.Rejections == cached.Rejections && single.Evidence == cached.Evidence,
                "Batch quote equals uncached quote: " + p.Name);
        }
        foreach (var p in new[] { star, weak, tiny, asian, ace, poor, reliever }) CheckBatch(p);
        weak.IsForeignPlayer = poor.IsForeignPlayer = false;
        CheckBatch(weak); CheckBatch(poor);
        weak.IsForeignPlayer = poor.IsForeignPlayer = true;
        Check(batch.Count == 1, "Reuse a single completed-season league baseline");
        var good = Quote(star); var bad = Quote(weak);
        Check(good.AskingTotalEok > bad.AskingTotalEok && good.AskingBonusEok > bad.AskingBonusEok &&
            good.AskingBonusEok > Quote(tiny).AskingBonusEok && good.Evidence.Contains("wRC+"), "batting performance and playing time influence bonus");
        Check(Quote(ace).AskingBonusEok > Quote(poor).AskingBonusEok && Quote(ace).Evidence.Contains("ERA") &&
            Quote(reliever).AskingBonusEok > Quote(poor).AskingBonusEok, "ERA and role-adjusted innings influence bonus");
        var asianQuote = Quote(asian);
        Check(ForeignPlayerMarket.EokToUsd(asianQuote.AskingTotalEok) <= ForeignPlayerMarket.AsianRenewalLimit(asian) &&
            asianQuote.AskingBonusEok > 0f, "Asian total cap includes signing bonus");
        Check(good.MinimumBonusEok <= good.CounterBonusEok && good.CounterBonusEok <= good.AskingBonusEok && good.MinimumBonusEok > 0f,
            "bonus negotiation bounds");
        var club = new TradeClub { Name = "AI 재계약 테스트", Roster = new RosterData(), CashEok = 100f, Negotiation = 70 };
        club.Roster.AddToSecondTeam(star);
        Check(RosterManagement.TryRenewRivalForeign(club, star, s.League, FAMarket.OpeningDate(season.Year)) &&
            Math.Abs(club.CashEok - (100f - good.AskingBonusEok)) < .001f &&
            star.ForeignContractTotalUsd == ForeignPlayerMarket.EokToUsd(good.AskingTotalEok) &&
            star.ContractYears == 1, "AI pays the same observed-performance contract demand");
        Debug.Log("Foreign performance-sensitive renewal quotes passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Roster Renewal Visibility")]
    public static void RunRosterRenewalVisibility()
    {
        var s = new GameSession();
        var management = s.RosterManagement;
        var roster = s.Roster;
        var date = s.Calendar.CurrentDate;
        var all = RosterManagement.Players(roster).Distinct().ToList();
        var eligible = all.Where(p => !p.IsForeignPlayer && !p.Retired && p.ContractYears > 0 &&
            !MilitaryRules.IsServing(p, date) && p.DraftEntrySeason <= date.Year && !s.Injuries.IsUnavailable(p, date)).ToList();
        Check(eligible.Count >= RosterManagement.FirstTeamLimit(date), "renewal test starts with enough eligible domestic players");
        var keep = eligible.Take(4).ToList();
        var pending = eligible.Skip(4).ToList();
        foreach (var p in all.Where(p => !keep.Contains(p) && !p.IsForeignPlayer))
            RosterManagement.CloseExpiredContract(p, true, date.Year);
        management.ReviewOwn(date);
        Check(roster.FirstTeam.Count == 4, "only four eligible players remain registered");
        Check(pending.All(p => roster.GetRosterDisplayPlayers(RosterLevel.SecondTeam).Contains(p)), "all unsigned players remain visible to the owner");
        Check(pending.All(p => !roster.GetPlayers(RosterLevel.SecondTeam).Contains(p)), "unsigned players are not registered for games");
        var single = pending[0];
        var quote = management.RenewalQuote(single, 70);
        Check(management.Renew(single, quote.AskingEok, 70, date) == null && roster.FirstTeam.Contains(single) &&
            roster.FirstTeam.Count == 5, "individual domestic renewal immediately restores registration");
        management.AutoRenewAll(date);
        Check(roster.FirstTeam.Count <= RosterManagement.FirstTeamLimit(date) &&
            roster.FirstTeam.Count(p=>!p.IsPitcher) >= 9 && roster.FirstTeam.Any(p=>p.IsPitcher),
            "batch renewal restores a playable first team while preserving farm depth");
        Check(!roster.UnsignedRenewals().Any() && all.All(management.Owns) &&
            RosterManagement.Players(roster).Distinct().Count() == all.Count, "renewal never loses or duplicates player objects");
        Debug.Log("Roster renewal visibility and immediate registration passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Salary Negotiation Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        var m = s.RosterManagement;
        var date = s.Calendar.CurrentDate;
        var p = RosterManagement.Players(s.Roster).First(x => x.RenewalPendingSeason > 0);
        p.SalaryEok = 4f;
        var agent = PlayerAgent.Style(p);
        int age = p.Age;
        p.Age++;
        Check(PlayerAgent.Style(p) == agent, "agent identity stable with age");
        p.Age = age;
        var quote = m.RenewalQuote(p, 70);
        Check(quote.MinimumEok <= quote.CounterEok && quote.CounterEok <= quote.AskingEok, "agent quote bounds");
        Check(m.RenewalQuote(p, 90).MinimumEok <= quote.MinimumEok, "GM negotiation advantage");
        float cash = s.Finance.CashEok;
        float morale = ClubhouseData.Profile(p).Morale;
        Check(m.Renew(p, float.NaN, 70, date) != null && m.SalaryNegotiations.Offers.Count == 0, "invalid offer");
        Check(m.ReviewRenewal(p, 0.33f, 70, date) != null && m.SalaryNegotiations.Offers.Count == 0, "preview is pure");
        Check(m.Renew(p, 0.33f, 70, date) != null, "low offer rejected");
        Check(m.Renew(p, 0.33f, 70, date) != null && m.SalaryNegotiations.Offers.Count == 1, "duplicate rejection");
        Check(ClubhouseData.Profile(p).Morale < morale && p.SalaryEok == 4f, "rejection effects");
        m.Renew(p, 0.34f, 70, date);
        m.Renew(p, 0.35f, 70, date);
        Check(m.RenewalQuote(p, 70).Rejections == 3, "three rejections");
        Check(m.Renew(p, quote.AskingEok, 70, date) == null, "accept asking");
        Check(p.RenewalPendingSeason == 0 && p.ContractYears == 1 && p.SalaryEok == quote.AskingEok && s.Finance.CashEok == cash, "renewal settlement");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.RosterManagement.SalaryNegotiations.Offers.Count == 4, "history roundtrip");
        Check(PlayerAgent.Style(restored.RosterManagement.SalaryNegotiations.Offers[0].Player) == agent, "agent roundtrip");
        Check(ReferenceEquals(restored.RosterManagement.RenewalLeague, restored.League), "league reference");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV11ForTest(s));
        Check(legacy.RosterManagement.SalaryNegotiations.Offers.Count == 0 && ReferenceEquals(legacy.RosterManagement.RenewalLeague, legacy.League), "v11 migration");
        RunDomesticAgeSalaryQuotes();
        RunRookieSalaryBreakout();
        RunLowPaidRosterSalaryCatchUp();
        RunFAMarketPriceDiscovery();
        RunMultiClubFAAuction();
        RunFACapBudgetPricing();
        RunForeignPerformanceQuotes();
        RunSelectedRosterBatch();
        RunForeignExpiry();
        RunRosterRenewalVisibility();
        Debug.Log("Salary negotiation smoke test passed.");
    }
}

