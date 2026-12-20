#if UNITY_EDITOR
using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyTutorialSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Tutorial Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        var guide = s.Tutorial;
        var date = s.Calendar.CurrentDate;
        float cash = s.Finance.CashEok;
        int players = s.Roster.FirstTeam.Count + s.Roster.SecondTeam.Count;
        Check(!guide.Active && !guide.HintsEnabled && guide.IsValid(), "no implicit tutorial on programmatic session");
        Check(!guide.Queue(TutorialTip.Injury), "tips opt in");
        guide.Start();
        Check(guide.Active && guide.Current.Title == "구단주 취임" && guide.Ready, "welcome");
        Check(!guide.Record(TutorialAction.Finance), "unrelated action ignored");
        Check(guide.Next(), "advance intro");
        Check(!guide.Next() && guide.Missing == TutorialAction.StaffDetail, "action required");
        Check(guide.Record(TutorialAction.StaffDetail) && !guide.Record(TutorialAction.StaffDetail), "action deduplication");
        Check(guide.Next() && guide.Record(TutorialAction.Finance) && guide.Next(), "finance page");
        Check(guide.Record(TutorialAction.PotentialSort) && !guide.Ready, "multi-action step");
        Check(guide.Queue(TutorialTip.Injury) && !guide.Queue(TutorialTip.Injury) && guide.NextTip == null, "defer context while basic guide active");

        var clone = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(clone.Tutorial.Active && clone.Tutorial.Step == guide.Step && clone.Tutorial.Actions == guide.Actions &&
            clone.Tutorial.PendingTips == TutorialTip.Injury && clone.Tutorial.IsValid(), "resume partial lesson and pending hint");
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV22ForTest(s), 22);
        Check(old.Tutorial != null && !old.Tutorial.Active && !old.Tutorial.HintsEnabled && old.Tutorial.IsValid(), "v22 saves opt in without disruption");

        Check(guide.Record(TutorialAction.PlayerDetail) && guide.Record(TutorialAction.RecentGames) && guide.Record(TutorialAction.Career), "roster objectives");
        Check(guide.Next(), "roster completed");
        while (guide.Active)
        {
            var missing = guide.Missing;
            foreach (TutorialAction action in Enum.GetValues(typeof(TutorialAction)))
                if (action != TutorialAction.None && (missing & action) != 0)
                {
                    Check(!string.IsNullOrEmpty(TutorialCatalog.Goal(action)), "objective text");
                    Check(guide.Record(action), "record objective " + action);
                }
            Check(guide.Ready && guide.Next(), "step completion");
        }
        Check(guide.Completed && guide.Step == TutorialCatalog.Lessons.Length && guide.NextTip.Id == TutorialTip.Injury, "guide completed; tip shown");
        Check(guide.Acknowledge(TutorialTip.Injury) && !guide.Queue(TutorialTip.Injury), "seen tip never repeats");
        Check(s.Calendar.CurrentDate == date && s.Finance.CashEok == cash &&
            s.Roster.FirstTeam.Count + s.Roster.SecondTeam.Count == players, "guide state does not mutate gameplay");
        guide.Start();
        Check(guide.Next() && guide.Next(true) && guide.Skipped && guide.Active, "optional step skip");
        guide.Skip();
        Check(!guide.Active && !guide.HintsEnabled && guide.PendingTips == TutorialTip.None && guide.IsValid(), "global skip");
        guide.Start();
        Check(guide.Active && guide.Step == 0 && (guide.SeenTips & TutorialTip.Injury) != 0, "replay preserves seen hints");
        guide.Skip(); guide.SetHints(true);
        TutorialTrigger.AfterTurn(s, new SeasonTurnResult
        {
            PreviousDate = date, Milestone = new SeasonMilestone(SeasonPhase.Draft, date.AddMonths(8), "신인 드래프트", "")
        });
        Check((guide.PendingTips & TutorialTip.Draft) != 0, "phase-based contextual hint");
        Check(NavigationCatalog.Sections(MainSection.Settings).Contains("튜토리얼 및 도움말"), "help menu routing");
        Debug.Log("Baseball Dynasty tutorial progression, tips and save migration smoke test passed.");
    }

    private static void Check(bool ok, string label)
    { if (!ok) throw new InvalidOperationException("Tutorial test: " + label); }
}
#endif
