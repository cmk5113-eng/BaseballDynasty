#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyManagerSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Manager test: " + message);
    }

    private static void VerifyConsultation()
    {
        var s=new GameSession();
        var date=s.Calendar.CurrentDate;
        var first=s.Roster.FirstTeam.First(p=>!p.Retired&&p.ContractYears>0);
        first.Psychology=null;
        byte[] before=GameSaveStore.Encode(s);
        var meeting=new ManagerConsultation(s,date);
        var topics=(ManagerConsultTopic[])Enum.GetValues(typeof(ManagerConsultTopic));
        Check(topics.All(t=>!string.IsNullOrWhiteSpace(meeting.Answer(t))),"all manager consultation topics answer");
        Check(meeting.Answer(ManagerConsultTopic.Results).Contains("기록이 없습니다"),"no fabricated pre-season record");
        Check(meeting.PlayerAnswer(first).Contains(first.Name)&&meeting.PlayerAnswer(first).Contains("감독 추정"),"player-specific assessment");
        Check(meeting.ReviewProblem(new PlayerData{Name="외부 선수"})!=null,"outside player rejected");
        Check(first.Psychology==null&&before.SequenceEqual(GameSaveStore.Encode(s)),"meeting does not mutate state or RNG");

        var available=s.Roster.FirstTeam.First(p=>meeting.ReviewProblem(p)==null);
        available.TrainingFatigue=95f;
        meeting=new ManagerConsultation(s,date);
        Check(meeting.Answer(ManagerConsultTopic.Health).Contains(available.Name)&&
            meeting.PlayerAnswer(available).Contains("피로가 높아"),"advice responds to fatigue");
        available.DraftEntrySeason=date.Year+1;
        meeting=new ManagerConsultation(s,date);
        Check(meeting.ReviewProblem(available).Contains("입단 연도")&&meeting.PlayerAnswer(available).Contains("입단 연도"),
            "future rookie cannot request registration");
        foreach(var p in RosterManagement.Players(s.Roster).Where(p=>FieldingAptitude.CanCover(p,"C")))
            p.ContractYears=0;
        meeting=new ManagerConsultation(s,date);
        Check(meeting.Answer(ManagerConsultTopic.Depth).Contains("C · 적합한 주전 확보 필요"),"consultation detects catcher shortage");
    }

    [MenuItem("Baseball Dynasty/Tests/Manager Tactics")]
    public static void Run()
    {
        VerifyConsultation();
        var s = new GameSession();
        var small = ManagerTactics.ForStaff(new StaffMember { Name = "기동력 감독", Role = StaffRole.Manager, Style = "기동력과 스몰볼", Tactics = 75, PlayerEvaluation = 75 });
        var power = ManagerTactics.ForStaff(new StaffMember { Name = "장타 감독", Role = StaffRole.Manager, Style = "장타와 빅이닝", Tactics = 75, PlayerEvaluation = 75 });
        var youth = ManagerTactics.ForStaff(new StaffMember { Name = "육성 감독", Role = StaffRole.Manager, Style = "육성과 로테이션", Tactics = 75, PlayerEvaluation = 75 });
        Check(small.Steal > power.Steal && small.Bunt > power.Bunt && youth.RotationSize == 6 && small.RotationSize == 5, "감독 성향 차이");

        // Explicit pinch-run fixture: maintain batting order, old hits, and responsible pitcher.
        var leagueType = typeof(LeagueSimulation);
        var teamType = leagueType.GetNestedType("TeamGame", BindingFlags.NonPublic);
        var runnerType = leagueType.GetNestedType("Runner", BindingFlags.NonPublic);
        var team = Activator.CreateInstance(teamType, true);
        var slow = new PlayerData { Name = "느린 주자", PrimaryPosition = "SS", Athleticism = 48 };
        var fast = new PlayerData { Name = "빠른 후보", PrimaryPosition = "SS", Athleticism = 90 };
        var old = new BattingLine { Player = slow, Position = "SS", LineupSlot = 3, EntryInning = 1, EntryRole = "선발", PA = 2, AB = 2, H = 1 };
        var box = new List<BattingLine> { old };
        var order = new List<BattingLine> { old };
        var bench = new List<PlayerData> { fast };
        var report = new ManagerGameReport();
        teamType.GetField("Club").SetValue(team, s.League.Clubs[0]);
        teamType.GetField("Order").SetValue(team, order);
        teamType.GetField("Batters").SetValue(team, box);
        teamType.GetField("Bench").SetValue(team, bench);
        teamType.GetField("Plan").SetValue(team, small);
        teamType.GetField("Report").SetValue(team, report);
        var runner = Activator.CreateInstance(runnerType, true);
        var responsible = new PitchingLine { Player = s.League.Clubs[1].Roster.FirstTeam.First(p => p.IsPitcher) };
        runnerType.GetField("Batter").SetValue(runner, old);
        runnerType.GetField("Responsible").SetValue(runner, responsible);
        var bases = Array.CreateInstance(runnerType, 3); bases.SetValue(runner, 0);
        leagueType.GetMethod("TryPinchRun", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(s.League, new object[] { team, bases, 8, true, 0, 0 });
        Check(order[0].Player == fast && order[0].LineupSlot == old.LineupSlot && order[0].Position == old.Position &&
            order[0].EntryRole == "대주자" && box.Count == 2 && old.H == 1 && bench.Count == 0 &&
            ReferenceEquals(runnerType.GetField("Responsible").GetValue(runner), responsible) &&
            ReferenceEquals(runnerType.GetField("Batter").GetValue(runner), order[0]), "대주자 타순·안타·책임 투수 보존");
        Check(report.Events.Single().Kind == "대주자", "교체 로그");

        // Simulate scheduled games in isolation; never write the user's actual save slots.
        var season = s.League.Current;
        var simulate = leagueType.GetMethod("Simulate", BindingFlags.Instance | BindingFlags.NonPublic);
        var games = season.Schedule.Where(g => g.Involves(0)).Take(6).ToList();
        foreach (var g in games)
        {
            simulate.Invoke(s.League, new object[] { g, 11 });
            season.ApplyResult(g);
            Check(g.TacticalReport?.Away != null && g.TacticalReport.Home != null && !g.Forfeit, "감독 스냅샷");
            void Side(List<BattingLine> bat, List<PitchingLine> pitch, int runs, int allowed)
            {
                Check(bat.Select(b => b.Player).Distinct().Count() == bat.Count &&
                    bat.Select(b => b.LineupSlot).Distinct().Count() == 9, "타순 유지·재출전 금지");
                Check(bat.Sum(b => b.R) == runs && pitch.Sum(p => p.R) == allowed, "득점·실점 귀속");
                Check(bat.All(b => b.PA == b.AB + b.BB + b.HBP + b.SF + b.SH), "타석·희생번트 집계");
                foreach (var position in bat.Where(b => b.Position != "DH").GroupBy(b => b.Position))
                    Check(position.Sum(x => x.FieldingOuts) == pitch.Sum(p => p.Outs), "수비 교체 시 포지션 아웃 합산");
                Check(pitch.Select(p => p.Player).Distinct().Count() == pitch.Count, "투수 재출전 금지");
            }
            Side(g.AwayBatters, g.AwayPitchers, g.AwayRuns, g.HomeRuns);
            Side(g.HomeBatters, g.HomePitchers, g.HomeRuns, g.AwayRuns);
        }
        Check(s.League.RecentPitchWorkload.Count > 0 &&
            s.League.RecentPitchWorkload.Values.All(x => x.Select(w => w.Date).Distinct().Count() == x.Count), "불펜 투구량 원장");
        var last = games.Last();
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(s), GameSaveStore.FormatVersion);
        var restored = loaded.League.Current.Schedule.First(g => g.Date == last.Date && g.Away.Id == last.Away.Id && g.Home.Id == last.Home.Id);
        Check(restored.Played && restored.TacticalReport.Events.Count == last.TacticalReport.Events.Count &&
            restored.AwayBatters.Sum(b => b.FieldingOuts) == last.AwayBatters.Sum(b => b.FieldingOuts) &&
            loaded.League.RecentPitchWorkload.Count == s.League.RecentPitchWorkload.Count, "전술 로그·수비 아웃·투구량 저장");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV4ForTest(new GameSession()), 4);
        Check(legacy.League.RecentPitchWorkload != null && legacy.League.Current.Schedule.All(g => g.TacticalReport == null), "v4 저장 마이그레이션");
        Debug.Log("Manager tactics, pinch-running, box score consistency, workload and save tests passed.");
    }
}
#endif
