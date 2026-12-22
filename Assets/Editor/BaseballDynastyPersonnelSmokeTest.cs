using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyPersonnelSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Personnel Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        var p = s.Staff.Members.First();
        var date = s.Calendar.CurrentDate;
        float cash = s.Finance.CashEok;
        float cost = StaffData.RewardCost(p);
        float before = StaffData.RenewalSalary(p, date.Year);
        if (s.Staff.Reward(p,s.Finance,date) != null || p.LastRewardYear != date.Year ||
            Math.Abs(s.Finance.CashEok - (cash-cost)) > .001f || StaffData.RenewalSalary(p,date.Year) > before)
            throw new Exception("staff reward");
        if (s.Staff.Reward(p,s.Finance,date) == null) throw new Exception("duplicate reward");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        if (restored.Staff.GetByRole(p.Role).LastRewardYear != date.Year) throw new Exception("reward roundtrip");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV12ForTest(s));
        if (legacy.Staff.GetByRole(p.Role).LastRewardYear != 0) throw new Exception("legacy reward migration");
        RetiredPlayerStaffMarket();
        Debug.Log("Personnel smoke test passed.");
    }

    private static void RetiredPlayerStaffMarket()
    {
        var s = new GameSession();
        var date = s.Calendar.CurrentDate;
        var pitcher = RosterManagement.Players(s.Roster).First(p => p.IsPitcher && p.DraftEntrySeason <= date.Year);
        var rival = s.League.Clubs[1].Roster;
        var hitter = RosterManagement.Players(rival).First(p => !p.IsPitcher && p.DraftEntrySeason <= date.Year);
        foreach (var player in new[] { pitcher, hitter })
        {
            player.Age = 44;
            player.ContractYears = 0;
            player.PostingNegotiation = false;
            player.Teamwork = 60;
            player.Professionalism = 60;
            player.Adaptability = 60;
            player.SpecialSkills = PlayerSpecialSkill.None;
        }
        if (!s.Career.TryRetireFromRoster(pitcher, s.Roster, 0, s.League, date, s) ||
            !s.Career.TryRetireFromRoster(hitter, rival, 1, s.League, date, s))
            throw new Exception("retired staff fixture");

        // A pre-feature save should populate the market from its existing retirement archive.
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV38ForTest(s), 38);
        if (legacy.Career.Retirements.Any(r => legacy.Staff.Candidates.Count(c => c.FormerPlayer == r.Player) != 1))
            throw new Exception("retired staff legacy migration");

        s.Staff.SyncRetiredCandidates(s.Career, date);
        var coach = s.Staff.Candidates.Single(c => c.FormerPlayer == pitcher);
        var battingCoach = s.Staff.Candidates.Single(c => c.FormerPlayer == hitter);
        if (coach.Role != StaffRole.PitchingCoach || battingCoach.Role != StaffRole.HittingCoach ||
            coach.Name != pitcher.Name || coach.Age != pitcher.Age || coach.ContractYears <= 0 || coach.SalaryEok <= 0)
            throw new Exception("retired staff identity or role");
        s.Staff.RefreshCandidates();
        s.Staff.SyncRetiredCandidates(s.Career, date);
        s.Staff.SyncRetiredCandidates(s.Career, date);
        if (s.Staff.Candidates.Single(c => c.FormerPlayer == pitcher) != coach ||
            s.Staff.Candidates.Single(c => c.FormerPlayer == hitter) != battingCoach)
            throw new Exception("retired staff duplicate or changed profile");

        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var restoredPlayer = restored.Career.Retirements.First(r => r.Player.IsPitcher).Player;
        var restoredCoach = restored.Staff.Candidates.Single(c => c.FormerPlayer == restoredPlayer);
        if (restoredCoach.Development != coach.Development || restoredCoach.SalaryEok != coach.SalaryEok ||
            restoredPlayer.Appearance.Seed != pitcher.Appearance.Seed)
            throw new Exception("retired staff candidate roundtrip");

        s.Staff.HireCandidate(coach, s.Staff.GetNegotiatedSalary(coach));
        s.Staff.RefreshCandidates();
        s.Staff.SyncRetiredCandidates(s.Career, date);
        if (s.Staff.GetByRole(coach.Role) != coach || s.Staff.Candidates.Any(c => c.FormerPlayer == pitcher))
            throw new Exception("retired staff hired duplicate");
        var hired = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var hiredPlayer = hired.Career.Retirements.First(r => r.Player.IsPitcher).Player;
        var hiredCoach = hired.Staff.GetByRole(coach.Role);
        if (hiredCoach.FormerPlayer != hiredPlayer || hired.Staff.Candidates.Any(c => c.FormerPlayer == hiredPlayer))
            throw new Exception("retired staff member roundtrip");

        s.Staff.Fire(coach);
        s.Staff.SyncRetiredCandidates(s.Career, date);
        if (s.Staff.Candidates.Single(c => c.FormerPlayer == pitcher) != coach)
            throw new Exception("retired staff rehire");
        s.Staff.SyncRetiredCandidates(s.Career, date.AddYears(1));
        if (coach.Age != pitcher.Age + 1) throw new Exception("retired staff age");
        s.Staff.SyncRetiredCandidates(s.Career, date.AddYears(6));
        if (s.Staff.Candidates.Any(c => c.FormerPlayer != null)) throw new Exception("retired staff candidate window");
    }
}
