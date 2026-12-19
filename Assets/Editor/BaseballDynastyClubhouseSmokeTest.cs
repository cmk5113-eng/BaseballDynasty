#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyClubhouseSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Clubhouse test: " + message);
    }

    [MenuItem("Baseball Dynasty/Tests/Clubhouse and Morale")]
    public static void Run()
    {
        var s = new GameSession();
        var from = s.Calendar.CurrentDate;
        var to = from.AddMonths(1);
        var batters = s.Roster.FirstTeam.Where(p => !p.IsPitcher).Take(3).ToArray();
        var overlooked = batters[0]; var used = batters[1]; var injured = batters[2];
        var a = ClubhouseData.Profile(overlooked); var b = ClubhouseData.Profile(used); var c = ClubhouseData.Profile(injured);
        a.Role = b.Role = c.Role = RoleExpectation.Core;
        a.Unrest = 74f; a.ManagerTrust = 40f; a.Morale = b.Morale = c.Morale = 63f;
        // Synthetic medical fixture: a healthy-opportunity denominator must exclude this player.
        var episode = new InjuryEpisode { Player = injured, Start = from, ClubIdAtInjury = 0,
            ExpectedMedicalReturn = to.AddDays(3), Diagnosis = "test", OriginalWork = 30, RemainingWork = 30 };
        var field = typeof(InjuryData).GetField("_byPlayer", BindingFlags.Instance | BindingFlags.NonPublic);
        var index = (Dictionary<PlayerData, List<InjuryEpisode>>)field.GetValue(s.Injuries);
        index[injured] = new List<InjuryEpisode> { episode };
        s.Injuries.History.Add(episode);

        for (int i = 0; i < 20; i++)
        {
            var game = new BallGame { Date = from.AddDays(i), Home = s.League.Clubs[0], Away = s.League.Clubs[1], HomeRuns = 3, AwayRuns = 2 };
            game.HomeBatters.Add(new BattingLine { Player = used, PA = 4, AB = 4, H = 2 });
            ClubhouseData.RecordGame(game, s.Injuries);
        }
        Check(a.HealthyFirstGames == 20 && a.FirstAppearances == 0 && b.FirstAppearances == 20, "실제 경기 기회와 출전 집계");
        Check(c.HealthyFirstGames == 0, "부상 결장 기회 제외");
        ClubhouseData.RecordGame(new BallGame { Date = from, Home = s.League.Clubs[0], Away = s.League.Clubs[1], Forfeit = true }, s.Injuries);
        Check(a.HealthyFirstGames == 20, "몰수 경기 제외");
        int contact = overlooked.Contact;
        s.Clubhouse.Advance(s, from, to);
        Check(a.TradeRequest && a.Unrest >= 77f && b.Unrest < 35f && c.Unrest < 35f, "지속적 출전 불만/요청과 재활 보호");
        Check(a.LastFirstGames == 20 && b.LastFirstAppearances == 20 && a.FirstAppearances == 0, "평가 후 기간 집계 초기화");
        Check(ClubhouseData.PerformanceModifier(overlooked) >= -2.4f && ClubhouseData.TrainingFactor(overlooked) >= .88f &&
            overlooked.Contact == contact, "제한된 심리 효과 및 기초 능력 불변");
        float before = a.Unrest;
        s.Clubhouse.Advance(s, from, to);
        Check(a.Unrest == before, "정기 결산 멱등성");
        var ownRoster = RosterManagement.Players(s.Roster).ToArray();
        string error = s.Clubhouse.Talk(s, overlooked, to, ClubhouseTalk.DiscussRole, out var result);
        Check(error == null && a.Unrest < before && s.Clubhouse.TalksRemaining(to) == 3, "면담 효과");
        Check(s.Clubhouse.Talk(s, overlooked, to, ClubhouseTalk.DiscussRole, out _) != null, "개별 면담 재사용 대기");
        Check(ownRoster.SequenceEqual(RosterManagement.Players(s.Roster)), "감독 기용 권한 보존");
        Check(s.Clubhouse.TeamMeeting(s, to) == null && s.Clubhouse.TeamMeeting(s, to) != null, "팀 간담회 재사용 대기");

        var clone = GameSaveStore.Decode(GameSaveStore.Encode(s), GameSaveStore.FormatVersion);
        var copied = clone.Roster.FirstTeam.First(p => p.JerseyNumber == overlooked.JerseyNumber);
        var copiedMood = ClubhouseData.Profile(copied);
        Check(Mathf.Abs(copiedMood.Unrest - a.Unrest) < .001f && clone.Clubhouse.History.Count == s.Clubhouse.History.Count &&
            copiedMood.LastConversation == to && clone.Clubhouse.History.Any(e => e.Player == copied), "심리·면담 공유 참조와 저장");
        clone.Roster.FirstTeam.Remove(copied);
        clone.Trades.Clubs[0].Roster.AddToSecondTeam(copied);
        clone.Clubhouse.CaptureRosters(clone, to);
        Check(copiedMood.ClubId == 1 && copiedMood.Unrest == 0 && !copiedMood.TradeRequest, "이적 후 새 구단 관계");

        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV3ForTest(new GameSession()), 3);
        Check(legacy.Clubhouse != null && legacy.Clubhouse.Cursor == legacy.Calendar.CurrentDate &&
            legacy.Roster.FirstTeam.All(p => p.Psychology != null && p.Psychology.ClubId == 0), "v3 저장본 심리 초기화");
        Debug.Log("Clubhouse, role expectations, long-term concern, injury exclusion, talks and save migration tests passed.");
    }
}
#endif
