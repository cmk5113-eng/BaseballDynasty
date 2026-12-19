using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastySalarySmokeTest
{
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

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
        Debug.Log("Salary negotiation smoke test passed.");
    }
}
