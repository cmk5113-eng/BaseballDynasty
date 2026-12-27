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
        VerifyFranchiseCap();
        Debug.Log("Baseball Dynasty budget and income statement smoke tests passed.");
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
