using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyRookieSmokeTest
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    private static float Ability(PlayerData p) => p.IsPitcher ?
        (p.Stuff + p.Control + p.Velocity + p.Stamina) / 4f :
        (p.Contact + p.Power + p.Discipline + p.Athleticism) / 4f;

    private static string Signature(DraftMarket market) => string.Join("|", market.Prospects.Select(c =>
    {
        var p = c.Player;
        return string.Join(":", c.PublicRank, p.Name, p.Age, p.PrimaryPosition, p.PotentialOverall,
            p.Contact, p.Power, p.Discipline, p.Athleticism, p.Stuff, p.Control, p.Velocity, p.Stamina,
            c.ScoutSeed, c.AmateurStats, p.PitchSkillText);
    }));

    private static void CheckPotentialQuotas(DraftMarket market)
    {
        int Between(int low, int high) => market.Prospects.Count(c =>
            c.Player.PotentialOverall >= low && c.Player.PotentialOverall <= high);
        int s = Between(88, 98), aPlus = Between(83, 87), a = Between(78, 82), bPlus = Between(73, 77);
        Check(s >= 3 && s <= 4, "S potential: 3-4 per class");
        Check(aPlus >= 8 && aPlus <= 9, "A+ potential: 8-9 per class");
        Check(a >= 20 && a <= 30, "A potential: 20-30 per class");
        Check(bPlus >= 60 && bPlus <= 70, "B+ potential: 60-70 per class");
        Check(market.Prospects.All(c => c.Player.PotentialOverall >= Ability(c.Player)), "Current ability cannot exceed ceiling");
    }

    [MenuItem("Baseball Dynasty/Tests/Rookie Generation")]
    public static void Run()
    {
        var s = new GameSession();
        var repeat = new DraftMarket(s.Roster, s.Trades, s.Finance, s.Calendar.CurrentDate);
        Check(Signature(s.Draft) == Signature(repeat), "Same-year deterministic generation");
        var strengths = new System.Collections.Generic.HashSet<int>();
        var pitcherCounts = new System.Collections.Generic.HashSet<int>();
        int elite = 0, total = 0, closers = 0, totalPitchers = 0;
        for (int year = 2027; year < 2047; year++)
        {
            var market = new DraftMarket(s.Roster, s.Trades, s.Finance, new DateTime(year, 1, 1));
            var list = market.Prospects;
            Check(list.Count == DraftMarket.ProspectCount, "Class size");
            CheckPotentialQuotas(market);
            Check(list.Select(c => c.Player.Name).Distinct().Count() == list.Count, "Unique names");
            Check(list.Select(c => c.PublicRank).SequenceEqual(Enumerable.Range(1, list.Count)), "Ranks");
            Check(list.All(c => c.Player.PotentialOverall >= Ability(c.Player) &&
                c.Player.PotentialOverall <= 98 && c.Player.PotentialOverall >= 52), "Ceiling bounds");
            Check(list.All(c => c.Player.IsCollegeGraduate ? c.Player.Age >= 21 && c.Player.Age <= 23 : c.Player.Age == 18), "Draft-year age");
            Check(list.Where(c => c.Player.IsPitcher).All(c => c.Player.PitchSkills.Count >= 2 &&
                c.Player.PitchSkills.Select(x => x.Split(' ')[0]).Distinct().Count() == c.Player.PitchSkills.Count), "Unique repertoire");
            Check(list.Any(c => c.Player.PotentialOverall >= 78 && Ability(c.Player) < 65), "Raw upside");
            Check(list.Any(c => c.Player.IsCollegeGraduate && c.Player.PotentialOverall < 68), "College depth");
            int stars = list.Count(c => c.Player.PotentialOverall >= 88);
            int pitchers = list.Count(c => c.Player.IsPitcher);
            var classClosers = list.Where(c => c.Player.PrimaryPosition == "CP").Select(c => c.Player).ToList();
            Check(classClosers.All(p => p.IsPitcher && p.PositionSkills.Contains("CP A")), "Closer prospect position and type");
            closers += classClosers.Count; totalPitchers += pitchers;
            strengths.Add(stars); pitcherCounts.Add(pitchers);
            elite += stars; total += list.Count;
        }
        Check(strengths.Count > 1 && pitcherCounts.Count > 1, "Annual class variation");
        Check(closers >= totalPitchers * .06 && closers <= totalPitchers * .14, "Long-term closer supply (target 10% of pitchers)");
        Check(elite >= total * .015 && elite <= total * .02, "Bounded elite distribution");
        Check(s.Draft.RemainingClassReport(70).Contains("현재 기량 추정") && !s.Draft.RemainingClassReport(70).Contains("잠재력 추정"), "Current-only scouting report");
        var prospect = s.Draft.Prospects[0];
        Check(s.Draft.Observe(prospect) == null && prospect.ObservationLevel == 1, "Observation");
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(Signature(loaded.Draft) == Signature(s.Draft), "Save preserves generated players");
        Check(loaded.Draft.Prospects[0].ObservationLevel == 1, "Save preserves observation");
        LegacyFamilyMarket();
        VerifyBatchContracts();
        Debug.Log("Rookie generation smoke test passed.");
    }

    private static void VerifyBatchContracts()
    {
        var s=new GameSession();
        var draft=s.Draft;
        var date=DraftMarket.EventDate(draft.ClassYear-1);
        draft.Start(date);
        for(int i=0;i<3;i++)
            Check(draft.IsOwnTurn&&draft.SelectOwn(draft.Prospects.First())==null,"batch draft fixture");
        var picks=draft.History.Where(p=>p.IsOwn&&p.Status==DraftPickStatus.Pending).OrderBy(p=>p.Overall).ToArray();
        Check(picks.Length==3&&DraftMarket.DomesticCount(s.Roster)<=DraftMarket.DomesticRosterLimit-2,"batch slots fixture");
        picks[0].AskingBonusEok=1f; picks[1].AskingBonusEok=3f; picks[2].AskingBonusEok=.75f;
        s.Finance.CashEok=2f;
        int count=DraftMarket.DomesticCount(s.Roster);
        var plan=draft.PlanOwnBatch(50,date);
        Check(plan.Count==3&&plan[0].Problem==null&&plan[1].Problem!=null&&plan[2].Problem==null,"batch cumulative cash and priority");
        Check(picks.All(p=>p.Status==DraftPickStatus.Pending)&&Math.Abs(s.Finance.CashEok-2f)<.001f&&DraftMarket.DomesticCount(s.Roster)==count,"read-only batch preview");
        Check(draft.PlanOwnBatch(50,picks[0].RightsDeadline.AddDays(1)).All(x=>x.Problem!=null),"expired draft rights");
        var approved=plan.Where(x=>x.Problem==null).Select(x=>x.Pick).ToList();
        var result=draft.SignOwnBatch(approved.Concat(approved),50,date);
        Check(result.Count==2&&result.All(x=>x.Problem==null)&&picks[1].Status==DraftPickStatus.Pending,"batch signs approved players exactly once");
        Check(Math.Abs(s.Finance.CashEok-.25f)<.001f&&DraftMarket.DomesticCount(s.Roster)==count+2&&
            approved.All(p=>p.Status==DraftPickStatus.Signed&&s.Roster.SecondTeam.Contains(p.Prospect.Player)&&
                Math.Abs(p.PaidBonusEok-p.AskingBonusEok)<.001f),"batch preserves fees, contracts, roster");
        Check(draft.SignOwnBatch(approved,50,date).All(x=>x.Problem!=null)&&Math.Abs(s.Finance.CashEok-.25f)<.001f,"duplicate batch rejected");
        Check(draft.PlanOwnBatch(50,date).Single().Problem!=null,"unaffordable player remains pending");
        s.Finance.CashEok=10f;
        // Reach the cap using fixture players; no contract or balance should be changed by preflight.
        while(DraftMarket.DomesticCount(s.Roster)<DraftMarket.DomesticRosterLimit)
            s.Roster.SecondTeam.Add(new PlayerData { Name="정원 테스트", ContractYears=1 });
        Check(draft.PlanOwnBatch(50,date).Single().Problem!=null&&draft.SignOwnBatch(new[]{picks[1]},50,date).Single().Problem!=null&&
            picks[1].Status==DraftPickStatus.Pending&&Math.Abs(s.Finance.CashEok-10f)<.001f,"domestic roster limit");
    }

    private static void FinishDraft(DraftMarket draft)
    {
        draft.Start(DraftMarket.EventDate(draft.ClassYear - 1));
        while (draft.IsOwnTurn) draft.PassOwn();
        Check(draft.Complete, "Draft completion for family test");
    }

    private static void LegacyFamilyMarket()
    {
        var s = new GameSession();
        var date = s.Calendar.CurrentDate;
        int nextClass = s.Draft.ClassYear + 1;
        var fathers = RosterManagement.Players(s.Roster).Where(p => !p.IsForeignPlayer &&
            p.DraftEntrySeason <= date.Year).Take(4).ToArray();
        Check(fathers.Length == 4, "Legacy fixture");
        for (int index = 0; index < fathers.Length; index++)
        {
            var father = fathers[index];
            father.Age = 44;
            father.ContractYears = 0;
            father.PostingNegotiation = false;
            father.Titles.Clear();
            // Choose a deterministic eligible draw, without exposing a forced-production code path.
            bool selected = false;
            for (int seed = 1; seed < 10000; seed++)
            {
                father.Appearance = AppearanceRules.Generate(seed + index * 10000);
                if (DraftMarket.LegacySonDraw(father, nextClass) < DraftMarket.LegacySonAnnualChance)
                { selected = true; break; }
            }
            Check(selected, "Legacy draw fixture");
            Check(s.Career.TryRetireFromRoster(father, s.Roster, 0, s.League, date, s), "Retire legacy fixture");
            if (index < 3) s.Career.HallOfFame.Add(new HallInduction
                { Player = father, Date = date, Achievement = "테스트 레전드" });
        }

        FinishDraft(s.Draft);
        s.Draft.Advance(new DateTime(nextClass - 1, 1, 1), s.Tryouts, s);
        CheckPotentialQuotas(s.Draft);
        var children = s.Draft.Prospects.Where(c => c.Player.LegacyFather != null).Select(c => c.Player).ToList();
        Check(s.Draft.Prospects.Count == DraftMarket.ProspectCount &&
            s.Draft.Prospects.Select(c => c.Player.Name).Distinct().Count() == DraftMarket.ProspectCount, "Legacy class size and names");
        Check(children.Count == DraftMarket.AnnualLegacySonLimit && children.All(p => !p.IsCollegeGraduate && p.Age == 18 &&
            p.LegacyFather != fathers[3] && p.LegacyFather.LegacySon == p && p.LegacyDraftClassYear == nextClass &&
            p.Name[0] == p.LegacyFather.Name[0] && p.Name != p.LegacyFather.Name &&
            p.PotentialOverall >= Ability(p) && p.PotentialOverall <= 98 &&
            p.Appearance != p.LegacyFather.Appearance && p.Appearance.Eyes == p.LegacyFather.Appearance.Eyes &&
            p.Appearance.Nose == p.LegacyFather.Appearance.Nose && p.Appearance.IsValid()), "Legacy eligibility, age, identity and inheritance");
        Check(s.Newsroom.Articles.Count(a => a.Headline.Contains("레전드의 아들")) == children.Count, "Legacy draft news");

        var saved = GameSaveStore.Decode(GameSaveStore.Encode(s));
        foreach (var c in saved.Draft.Prospects.Where(c => c.Player.LegacyFather != null))
        {
            var son = c.Player;
            Check(son.LegacyFather.LegacySon == son && saved.Career.Retirement(son.LegacyFather) != null &&
                !string.IsNullOrEmpty(son.LegacyFatherAchievement), "Legacy family reference roundtrip");
        }
        Check(saved.Draft.Prospects.Count(c => c.Player.LegacyFather != null) == children.Count, "Legacy family save count");
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV39ForTest(s), 39);
        Check(old.Draft.Prospects.All(c => c.Player.LegacyFather == null) &&
            old.Career.Retirements.All(r => r.Player.LegacySon == null), "v39 migration");

        FinishDraft(s.Draft);
        s.Draft.Advance(new DateTime(nextClass, 1, 1), s.Tryouts, s);
        Check(children.All(p => p.LegacyFather.LegacySon == p) &&
            !s.Draft.Prospects.Any(c => children.Any(p => p.LegacyFather == c.Player.LegacyFather)),
            "No duplicate son in later classes");
    }
}
