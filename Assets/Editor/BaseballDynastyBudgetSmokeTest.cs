#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyBudgetSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Budget Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        var date = s.Calendar.CurrentDate;
        s.Board.Ensure(s, date);
        var f = s.Finance; var b = f.Budget; var plan = b.Plan(date.Year);
        Check(Math.Abs(plan.Allocations.Sum() - plan.TotalEok) < .001f, "initial allocation");
        float cash = f.CashEok;
        Check(b.Transfer(f, date, BudgetCategory.Reserve, BudgetCategory.Recruitment, 5f) == null, "transfer");
        Check(f.CashEok == cash && Math.Abs(plan.Allocations.Sum() - plan.TotalEok) < .001f, "cash and total unchanged");
        Check(b.Transfer(f, date, BudgetCategory.Reserve, BudgetCategory.Recruitment, 100f) != null, "oversized transfer rejected");
        Check(f.TrySpend(1f, date, BudgetCategory.Recruitment, "test"), "direct payment");
        Check(Math.Abs(b.Actual(f, date.Year, date)[1] - 1f) < .001f && Math.Abs(f.CashEok - cash + 1f) < .001f, "record exactly once");
        Check(f.TrySpend(float.NaN, date, BudgetCategory.Recruitment, "invalid") == false, "invalid amount rejected");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Finance.Budget.Transfers.Count == 1 && restored.Finance.Budget.Payments.Count == 1, "save round trip");
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV7ForTest(s), 7);
        Check(old.Finance.Budget.Plan(date.Year) != null && old.Finance.Budget.Payments.Count == 0, "v7 migration");
        VerifyIncomeStatements();
        VerifyPeriodBreakdown();
        VerifyTradeCapProjection();
        VerifyFranchiseCap();
        Debug.Log("Baseball Dynasty budget and income statement smoke tests passed.");
    }
    [MenuItem("Baseball Dynasty/Tests/Finance Breakdown and Trade Cap")]
    public static void RunBreakdown()
    {
        VerifyPeriodBreakdown();
        VerifyTradeCapProjection();
        Debug.Log("Finance breakdown and both-side projected caps passed.");
    }

    private static void VerifyPeriodBreakdown()
    {
        var s=new GameSession();
        var f=s.Finance;
        var first=s.Calendar.CurrentDate;
        var feb=first.AddMonths(1);
        s.Business.AdvanceTo(feb);
        s.Calendar.AdvanceThrough(feb);
        Check(f.SettleBetween(first,feb,s.Roster,s.Staff)==1,"close first month");
        var report=f.GetReport(first.Year,first.Month);
        var target=feb.AddDays(3);
        s.Business.AdvanceTo(target);
        s.Calendar.AdvanceThrough(target);
        var now=s.Calendar.CurrentDate;
        s.Facilities.AdvanceTo(now);
        s.Injuries.AdvanceTo(now);
        var actual=s.Business.ActualMonth(now.Year,now.Month);
        f.CashEok=1000f;
        Check(f.TrySpend(3f,now,BudgetCategory.Recruitment,"FA 계약금·보상금 · 테스트"),"contract payment");
        Check(f.TrySpend(2f,now,BudgetCategory.GameOperations,"경기 특별지원 · 테스트"),"match preparation");
        Check(s.Facilities.TryStart(FacilityKind.Training,now,out var construction,out _),"facility investment");
        f.ReceiveFACompensation(now,4f,"테스트 FA");
        float cash=f.CashEok;
        var result=f.PeriodBreakdown(s,first,now,true);
        Check(result.SettledMonths==1&&result.IncludesUnsettled,"closed months plus actual business accrual");
        Check(Math.Abs(result.OperatingRevenue-report.TotalRevenueEok-actual.TicketRevenueEok-
            actual.SponsorshipRevenueEok-actual.MerchandiseRevenueEok)<.01f,"operating income from real ledger and report");
        Check(Math.Abs(result.OperatingExpense-report.TotalExpenseEok-actual.MarketingExpenseEok-
            actual.CampaignExpenseEok-actual.MatchdayExpenseEok-actual.TravelExpenseEok)<.01f,"operating cost excluding direct payments");
        Check(Math.Abs(result.CashExpense-(5f+construction.CostEok))<.001f&&Math.Abs(result.CashIncome-4f)<.001f,
            "direct payments and capital costs counted once; FA receipt separate");
        Check(result.DirectExpense.Any(x=>x.Label=="FA 계약금·보상금"&&x.AmountEok==3f)&&
            result.DirectExpense.Any(x=>x.Label=="경기 특별지원"&&x.AmountEok==2f),"cause groups preserve exact payment amounts");
        var closed=f.PeriodBreakdown(s,first,now,false,true);
        Check(!closed.IncludesUnsettled&&Math.Abs(closed.OperatingRevenue-report.TotalRevenueEok)<.01f&&
            closed.CashIncome==0f&&closed.CashExpense==0f,"closed-month history excludes open month");
        Check(f.CashEok==cash&&f.Reports.Count==1&&f.FACompensationReceipts.Count==1,"read-only summary");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(restored.Finance.FACompensationReceipts.Count==1&&restored.Finance.FACompensationReceipts[0].AmountEok==4f&&
            restored.Finance.CashEok==cash,"receipt and cash saved");
        var old=GameSaveStore.Decode(GameSaveStore.EncodeV49ForTest(s),49);
        Check(old.Finance.FACompensationReceipts.Count==0&&old.Finance.FACompensationTrackingSince==old.Calendar.CurrentDate.Date&&
            old.Finance.CashEok==cash,"v49 migration preserves cash without inventing historic receipts");
    }

    private static void VerifyTradeCapProjection()
    {
        const int year=2035;
        var f=new FinanceData();
        var own=new RosterData{FranchiseCapClubId=0};
        var rival=new RosterData{FranchiseCapClubId=1};
        // A 41-player roster must pull the 41st salary into the top 40
        // when two highly paid players depart and only one is received.
        var veteran=new PlayerData{Name="Veteran",SalaryEok=20f,AnnualSigningBonusEok=2f,ContractYears=1};
        var second=new PlayerData{Name="Second",SalaryEok=10f,ContractYears=1};
        var incoming=new PlayerData{Name="Incoming",SalaryEok=8f,ContractYears=1};
        own.FirstTeam.Add(veteran);own.FirstTeam.Add(second);
        for(int i=0;i<38;i++)own.SecondTeam.Add(new PlayerData{SalaryEok=1f,ContractYears=1});
        own.SecondTeam.Add(new PlayerData{SalaryEok=.5f,ContractYears=1});
        rival.FirstTeam.Add(incoming);
        for(int y=year-6;y<year;y++)FinanceData.RegisterClubSeason(veteran,0,y);
        float before=f.GetDomesticCapPayroll(own,year);
        var sent=new[]{veteran,second};var received=new[]{incoming};
        var ownAfter=f.GetDomesticCapAfterTrade(own,year,sent,received);
        var rivalAfter=f.GetDomesticCapAfterTrade(rival,year,received,sent);
        Check(Math.Abs(before-59f)<.001f&&Math.Abs(ownAfter.TotalEok-46.5f)<.001f&&ownAfter.ExemptPlayer==null,
            "top-40 cutoff and lost own franchise exemption in multiple-player trade");
        Check(Math.Abs(rivalAfter.TotalEok-32f)<.001f&&rivalAfter.ExemptPlayer==null,
            "rival cap receives full compensation with no other-club exemption");
        Check(own.FirstTeam.Contains(veteran)&&own.FirstTeam.Contains(second)&&rival.FirstTeam.Contains(incoming)&&
            f.GetDomesticCapPayroll(own,year)==before,"projection does not mutate either roster");
    }

    private static void VerifyFranchiseCap()
    {
        const int year = 2035;
        var finance = new FinanceData();
        var roster = new RosterData { FranchiseCapClubId = 0 };
        var a = new PlayerData { Name = "Franchise A", SalaryEok = 20f, AnnualSigningBonusEok = 2f, FAAnnualOptionEok = 4f, ContractYears = 2 };
        var b = new PlayerData { Name = "Franchise B", SalaryEok = 12f, ContractYears = 1 };
        var newcomer = new PlayerData { Name = "Returning FA", ContractYears = 0 };
        foreach (var p in new[] { a,b,newcomer })
            for (int y = year-6; y < year; y++) FinanceData.RegisterClubSeason(p, 0, y);
        FinanceData.RegisterClubSeason(a,0,year-1);
        Check(FinanceData.FranchiseRegisteredSeasons(a,0,year)==6 &&
              FinanceData.FranchiseRegisteredSeasons(a,1,year,true)==1, "no duplicate or interclub accumulation");
        roster.FirstTeam.Add(a); roster.FirstTeam.Add(b);
        for(int i=0;i<38;i++) roster.SecondTeam.Add(new PlayerData{SalaryEok=1f,ContractYears=1});
        roster.SecondTeam.Add(new PlayerData{SalaryEok=.5f,ContractYears=1});
        roster.SecondTeam.Add(new PlayerData{SalaryEok=50f,ContractYears=1,IsForeignPlayer=true});
        roster.SecondTeam.Add(new PlayerData{SalaryEok=50f,ContractYears=1,DraftEntrySeason=year});
        var result = finance.GetDomesticCapSummary(roster,year);
        Check(result.ExemptPlayer==a && Math.Abs(result.GrossEok-72f)<.001f &&
            Math.Abs(result.ExemptEok-11f)<.001f && Math.Abs(result.TotalEok-61f)<.001f,
            "gross top 40; one registered veteran; half including annual bonus");
        Check(Math.Abs(finance.GetDomesticCapPayroll(roster,year,true)-63f)<.001f,"maximum options estimate");
        roster.FranchiseCapChoiceSeason=year; roster.FranchiseCapChoice=b;
        Check(Math.Abs(finance.GetDomesticCapPayroll(roster,year)-66f)<.001f,"manual choice overrides automatic");
        var actualPay=finance.GetAnnualPlayerPayroll(roster);
        var cash=finance.CashEok;
        roster.FranchiseCapChoice=null;
        var settlement=finance.SettleDomesticCap(roster,year,new Dictionary<PlayerData,float>{{a,3f}});
        Check(Math.Abs(settlement.TotalEok-62.5f)<.001f && Math.Abs(settlement.ExemptEok-12.5f)<.001f &&
            finance.GetAnnualPlayerPayroll(roster)==actualPay && finance.CashEok==cash,"actual paid options; no reduction in spend");
        Check(Math.Abs(finance.GetDomesticCapPayroll(roster,year)-62.5f)<.001f,"settlement retained");
        var proposal=finance.GetDomesticCapSummary(roster,year,true,a,30f,newcomer);
        Check(proposal.ExemptPlayer==newcomer && Math.Abs(proposal.ExemptEok-15f)<.001f,"returning FA with club-specific history");
        var other=new RosterData{FranchiseCapClubId=1};
        other.FirstTeam.Add(a);
        Check(finance.GetDomesticCapSummary(other,year).ExemptPlayer==null,"transferred player does not bring other club's exemption");

        var game=new GameSession();
        var player=game.Roster.FirstTeam.First(p=>!p.IsForeignPlayer);
        int gameYear=game.Calendar.CurrentDate.Year;
        for(int y=gameYear-6;y<=gameYear;y++) FinanceData.RegisterClubSeason(player,0,y);
        game.Roster.FranchiseCapChoiceSeason=gameYear; game.Roster.FranchiseCapChoice=player;
        var decoded=GameSaveStore.Decode(GameSaveStore.Encode(game));
        Check(decoded.Roster.FranchiseCapClubId==0 && decoded.Roster.FranchiseCapChoice==decoded.Roster.FirstTeam.First(p=>p.Name==player.Name && p.JerseyNumber==player.JerseyNumber) &&
            FinanceData.FranchiseRegisteredSeasons(decoded.Roster.FranchiseCapChoice,0,gameYear)>=7,"v48 designation and history survive load");
        var old=GameSaveStore.Decode(GameSaveStore.EncodeV47ForTest(game),47);
        Check(old.Roster.FranchiseCapClubId==0 && old.Roster.FranchiseCapChoice==null &&
            old.League.Clubs.All(c=>c.Roster.FranchiseCapClubId==c.Id),"v47 migration assigns club identities");
    }
    private static void VerifyIncomeStatements()
    {
        var f=new FinanceData();
        f.CashEok=123.45f;
        // Insert reports out of order to prove the annual cash snapshot uses the
        // latest settled month, not insertion order or the sum of cash balances.
        f.Reports.Add(new MonthlyFinanceReport { Year=2031,Month=2,TicketRevenueEok=15f,BroadcastingRevenueEok=5f,
            SponsorshipRevenueEok=4f,SponsorFixedRevenueEok=3f,SponsorBonusRevenueEok=1f,MerchandiseRevenueEok=6f,
            PlayerPayrollExpenseEok=8f,FrontOfficeExpenseEok=2f,FacilityExpenseEok=3f,MarketingExpenseEok=1f,
            CampaignExpenseEok=1f,MatchdayExpenseEok=2f,TravelExpenseEok=1f,FacilityCapitalInvestmentEok=40f,
            TotalRevenueEok=30f,TotalExpenseEok=18f,NetIncomeEok=12f,CashAfterEok=210f });
        f.Reports.Add(new MonthlyFinanceReport { Year=2031,Month=1,TicketRevenueEok=10f,BroadcastingRevenueEok=4f,
            SponsorshipRevenueEok=3f,SponsorFixedRevenueEok=2f,SponsorBonusRevenueEok=1f,MerchandiseRevenueEok=3f,
            PlayerPayrollExpenseEok=7f,FrontOfficeExpenseEok=1f,FacilityExpenseEok=1f,MarketingExpenseEok=1f,
            CampaignExpenseEok=1f,MatchdayExpenseEok=1f,TravelExpenseEok=1f,FacilityCapitalInvestmentEok=50f,
            TotalRevenueEok=20f,TotalExpenseEok=13f,NetIncomeEok=7f,CashAfterEok=200f });
        f.Reports.Add(new MonthlyFinanceReport { Year=2030,Month=12,TotalRevenueEok=999f,NetIncomeEok=999f,CashAfterEok=999f });
        var y=f.GetAnnualReport(2031,out int months);
        Check(y!=null&&months==2&&y.Year==2031&&y.Month==0,"settled months only");
        Check(y.TicketRevenueEok==25f&&y.BroadcastingRevenueEok==9f&&y.SponsorshipRevenueEok==7f&&
            y.SponsorFixedRevenueEok==5f&&y.SponsorBonusRevenueEok==2f&&y.MerchandiseRevenueEok==9f,"annual revenue breakdown");
        Check(y.PlayerPayrollExpenseEok==15f&&y.FrontOfficeExpenseEok==3f&&y.FacilityExpenseEok==4f&&
            y.MarketingExpenseEok==2f&&y.CampaignExpenseEok==2f&&y.MatchdayExpenseEok==3f&&y.TravelExpenseEok==2f,"annual expense breakdown");
        Check(y.TotalRevenueEok==50f&&y.TotalExpenseEok==31f&&y.NetIncomeEok==19f&&y.FacilityCapitalInvestmentEok==90f,
            "capital expenditure not double-counted in profit");
        Check(y.CashAfterEok==210f&&f.CashEok==123.45f&&f.Reports.Count==3,"latest cash snapshot and read-only query");
        Check(f.GetAnnualReport(2032,out int missing)==null&&missing==0,"no fabricated data for unclosed years");
    }
    private static void Check(bool ok, string label)
    { if (!ok) throw new InvalidOperationException("Budget test: " + label); }
}
#endif
