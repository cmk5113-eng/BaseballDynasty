using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyNegotiationSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [MenuItem("Baseball Dynasty/Tests/Negotiation and Jersey Rules")]
    public static void Run()
    {
        var session = new GameSession();
        var p = session.Roster.FirstTeam.First(x => !x.IsPitcher && !x.IsForeignPlayer);
        var league = session.League;
        var start = league.Current.Year;
        var old = new LeagueSeason(start - 1, league.Clubs);
        old.Schedule.Clear(); // complete synthetic season; only public season totals are needed.
        var record = new SeasonPlayerRecord { Player = p, LastClubId = 0, BattingGames = 120 };
        record.Batting.PA = 500; record.Batting.AB = 450; record.Batting.H = 140;
        record.Batting.HR = 20; record.Batting.R = 70;
        old.Players.Add(p, record); league.Seasons.Insert(0, old);
        var easy = new ContractTerms();
        easy.Incentives.Add(new ContractIncentive { Metric = ContractMetric.Hits, Threshold = 50, AmountEok = .5f });
        var hard = new ContractTerms();
        hard.Incentives.Add(new ContractIncentive { Metric = ContractMetric.Hits, Threshold = 250, AmountEok = .5f });
        float easyValue = SalaryNegotiationData.ExpectedAnnualOptions(p, league, start, easy);
        float hardValue = SalaryNegotiationData.ExpectedAnnualOptions(p, league, start, hard);
        Check(easyValue > hardValue * 2f && easyValue < .5f && hardValue > 0f, "Expected incentives must reward achievable terms without guaranteeing them.");
        p.RenewalPendingSeason = start; p.SalaryEok = 1f; p.ContractYears = 0;
        var quote = session.RosterManagement.RenewalQuote(p, 70);
        Check(quote.MinimumEok >= .75f && quote.AskingEok >= quote.MinimumEok, "Domestic salary floor");
        Check(session.RosterManagement.ReviewRenewal(p, quote.AskingEok, 0, 70, session.Calendar.CurrentDate) == null, "Asking salary should be accepted");
        Check(session.RosterManagement.ReviewRenewal(p, .65f, 0, 70, session.Calendar.CurrentDate, easy) != null, "Options must not bypass the guaranteed salary floor");
        var totals = new CareerTotals { Player = p, Seasons = 7 };
        totals.Batting.H = 1300;
        Check(!CareerData.JerseyMerit(totals), "Seven seasons must not qualify");
        totals.Seasons = 8; totals.Batting.H = 1199;
        Check(!CareerData.JerseyMerit(totals), "New batting threshold");
        totals.Batting.H++;
        Check(CareerData.JerseyMerit(totals), "Eight seasons and 1,200 hits");
        var split = new ClubSeasonSplit(); split.Batting.PA = 249;
        Check(!CareerData.JerseyMeaningful(split), "A short stint is not a qualifying season");
        split.Batting.PA++;
        Check(CareerData.JerseyMeaningful(split), "250 PA qualifies");
        var pitcher = session.Roster.FirstTeam.First(x => x.IsPitcher);
        var arms = new CareerTotals { Player = pitcher, Seasons = 8 };
        arms.Pitching.Saves = 80; arms.Pitching.Holds = 170;
        Check(CareerData.JerseyMerit(arms), "Mixed high-leverage reliever milestones qualify");
        var rival = session.Trades.Clubs[0];
        var target = rival.Roster.FirstTeam.First(x => !x.IsForeignPlayer);
        p.ContractYears = 2;
        var date = new DateTime(start, 6, 1);
        target.TradeBlockedUntil = date.AddDays(1);
        var rejected = session.Trades.Evaluate(date, rival, session.Roster, new[] { p }, new[] { target }, 70, session.Difficulty, league);
        Check(!rejected.Accepted && rejected.Message.Contains("교환 대상"), "Trade lock must be respected by the new model");
        Debug.Log("Negotiation and jersey rule smoke tests passed.");
    }
}
