#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Text;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyDuelLabSmokeTest
{
    private static void Check(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }

    private sealed class MatrixCase
    {
        public string Name, Baseline;
        public PlayerSpecialSkill Skill;
        public SpecialSkillGrade Grade;
        public Action<DevDuelConfig,DevDuelRoster,DevDuelRoster,int> Setup;
    }

    private static readonly PlayerSpecialSkill[] OperationSkills = { PlayerSpecialSkill.FranchiseStar,
        PlayerSpecialSkill.Mentor, PlayerSpecialSkill.BoxOfficeStar, PlayerSpecialSkill.IronMan };
    // C/B/A/S order is semantic; enum numeric order is B/C/A/S for save compatibility.
    private static readonly SpecialSkillGrade[] Grades = { SpecialSkillGrade.C, SpecialSkillGrade.B,
        SpecialSkillGrade.A, SpecialSkillGrade.S };

    private static List<MatrixCase> MatrixCases()
    {
        var cases = new List<MatrixCase>();
        void Add(string name, Action<DevDuelConfig,DevDuelRoster,DevDuelRoster,int> setup = null,
            string baseline = "neutral", PlayerSpecialSkill skill = PlayerSpecialSkill.None, SpecialSkillGrade grade = SpecialSkillGrade.B)
            => cases.Add(new MatrixCase { Name = name, Setup = setup, Baseline = baseline, Skill = skill, Grade = grade });
        // Preserve the original 14 scenarios and their seeds/rosters.
        Add("neutral");
        string[] abilities = { "contact", "power", "discipline", "athleticism", "stuff", "control", "velocity", "stamina" };
        for (int i = 0; i < abilities.Length; i++)
        {
            int index = i;
            Add(abilities[i], (c,a,b,club) =>
            {
                var v = new[] { 70,70,70,70 }; v[index%4] = 90;
                a.SetGroup(index >= 4,v[0],v[1],v[2],v[3]);
            });
        }
        Add("all-hitting",(c,a,b,club)=>a.SetGroup(false,90,90,90,90));
        Add("all-pitching",(c,a,b,club)=>a.SetGroup(true,90,90,90,90));
        Add("stamina-fatigue",(c,a,b,club)=>{ c.CarryFatigue=true; a.SetGroup(true,70,70,70,90); },"neutral-fatigue");
        Add("hitting-vs-pitching",(c,a,b,club)=>{ a.SetGroup(false,90,90,90,90); b.SetGroup(true,90,90,90,90); });
        Add("neutral-fatigue",(c,a,b,club)=>c.CarryFatigue=true);

        // Fielding ability is independent of athleticism. All hit/pitch ratings remain 70.
        foreach (int fieldGrade in new[] { 6,4,3,2,1 })
        {
            int capturedGrade = fieldGrade;
            Add("fielding-" + FieldingAptitude.Label(capturedGrade),
                (c,a,b,club)=>a.SetGroup(false,70,70,70,70,capturedGrade));
        }
        Add("neutral-fielding-C",(c,a,b,club)=>{ a.SetGroup(false,70,70,70,70,3); b.SetGroup(false,70,70,70,70,3); });
        // Change only the specified position in both rosters (including its backups).
        foreach (string position in FieldingAptitude.Positions)
        {
            string capturedPosition = position;
            Add("fielding-S-vs-C-" + capturedPosition,(c,a,b,club)=>
            {
                foreach (var p in a.Players.Where(x=>x.Position==capturedPosition)) p.FieldingGrade=6;
                foreach (var p in b.Players.Where(x=>x.Position==capturedPosition)) p.FieldingGrade=3;
            },"same-game-opponent");
        }
        Add("athleticism-offense-only",(c,a,b,club)=>
        {
            c.FixDefensiveAthleticism=true; a.SetGroup(false,70,70,70,90);
        });
        Add("hitting-vs-pitching-fixed-defense",(c,a,b,club)=>
        {
            c.FixDefensiveAthleticism=true; a.SetGroup(false,90,90,90,90); b.SetGroup(true,90,90,90,90);
        });
        // Context-matched controls: do not attribute platoon or workload effects to the skill.
        Add("neutral-left-pitchers",(c,a,b,club)=>{ a.PitcherHand(true); b.PitcherHand(true); });
        Add("neutral-rivalry",(c,a,b,club)=>c.Rivalry=true);
        Add("neutral-postseason",(c,a,b,club)=>c.Postseason=true);
        Add("neutral-higher-rank",(c,a,b,club)=>c.HigherRankOpponentForClub=club);

        foreach (PlayerSpecialSkill skill in Enum.GetValues(typeof(PlayerSpecialSkill)))
        {
            if (skill == PlayerSpecialSkill.None || OperationSkills.Contains(skill)) continue;
            foreach (SpecialSkillGrade grade in Grades)
            {
                var capturedSkill = skill; var capturedGrade = grade;
                string baseline = skill switch
                {
                    PlayerSpecialSkill.LeftPitcherKiller => "neutral-left-pitchers",
                    PlayerSpecialSkill.GiantKiller => "neutral-higher-rank",
                    PlayerSpecialSkill.RivalrySpirit => "neutral-rivalry",
                    PlayerSpecialSkill.BigGamePlayer => "neutral-postseason",
                    PlayerSpecialSkill.InningsEater => "neutral-fatigue",
                    PlayerSpecialSkill.Utility => "neutral-fielding-C",
                    _ => "neutral"
                };
                Add("skill-" + capturedSkill + "-" + capturedGrade,(c,a,b,club)=>
                {
                    // Real conditional rules, measured over naturally occurring plate appearances.
                    switch (capturedSkill)
                    {
                        case PlayerSpecialSkill.LeftPitcherKiller: a.PitcherHand(true); b.PitcherHand(true); break;
                        case PlayerSpecialSkill.GiantKiller: c.HigherRankOpponentForClub=club; break;
                        case PlayerSpecialSkill.RivalrySpirit: c.Rivalry=true; break;
                        case PlayerSpecialSkill.BigGamePlayer: c.Postseason=true; break;
                        case PlayerSpecialSkill.InningsEater: c.CarryFatigue=true; break;
                        case PlayerSpecialSkill.Utility:
                            a.SetGroup(false,70,70,70,70,3); b.SetGroup(false,70,70,70,70,3); break;
                    }
                    Check(a.GiveSkill(capturedSkill,capturedGrade)>0,"Skill has eligible players: "+capturedSkill);
                },baseline,capturedSkill,capturedGrade);
            }
        }
        Check(cases.Select(x=>x.Name).Distinct().Count()==cases.Count,"Unique matrix scenarios.");
        return cases;
    }

    private static string F(double value) => value.ToString("F4",CultureInfo.InvariantCulture);
    private static string Row(params object[] values) => string.Join(",",values.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture)));
    private static bool Near(float x,float y) => Math.Abs(x-y)<.0001f;

    // Operating/growth/injury skills are not meaningful in a frozen match lab.
    // Exercise the actual production rule functions with one eligible player per grade.
    private static void VerifyOperationSkills(StreamWriter writer = null)
    {
        writer?.WriteLine("skill,skill_name,grade,metric,neutral,value,scale");
        foreach (PlayerSpecialSkill skill in OperationSkills)
            foreach (SpecialSkillGrade grade in Grades)
            {
                var date = new DateTime(2027,4,1);
                var player = new PlayerData { Name="DEV veteran", PrimaryPosition="SS", Type=PlayerType.Batter, Age=32,
                    ContractYears=1, MilitaryState=MilitaryDuty.Completed };
                var pupil = new PlayerData { PrimaryPosition="SS", Type=PlayerType.Batter, Age=22 };
                var roster = new RosterData(); roster.FirstTeam.Add(player);
                float scale = grade == SpecialSkillGrade.C ? .7f : grade == SpecialSkillGrade.A ? 1.3f :
                    grade == SpecialSkillGrade.S ? 1.6f : 1f;
                void Measure(string metric,float neutral,float actual,float expected)
                {
                    Check(Near(actual,expected),skill+"/"+grade+"/"+metric);
                    writer?.WriteLine(Row(skill,PlayerSkillRules.Name(skill),grade,metric,F(neutral),F(actual),F(scale)));
                }
                Check(PlayerSkillRules.TryLearn(player,skill,grade),"Operation skill assigned.");
                switch (skill)
                {
                    case PlayerSpecialSkill.FranchiseStar:
                        Measure("loyalty_rule_per_day",0f,PlayerSkillRules.FranchiseLoyalty(roster,date),.012f*scale); break;
                    case PlayerSpecialSkill.Mentor:
                        Measure("same_position_growth_bonus",0f,PlayerSkillRules.MentorBonus(player,pupil),.10f*scale); break;
                    case PlayerSpecialSkill.BoxOfficeStar:
                        Measure("attendance_demand_bonus",0f,PlayerSkillRules.BoxOfficeAttendance(roster,date),.02f*scale);
                        Measure("merchandise_multiplier",1f,PlayerSkillRules.BoxOfficeMerchandise(roster,date),1f+.08f*scale); break;
                    case PlayerSpecialSkill.IronMan:
                        Measure("injury_risk_multiplier",1f,PlayerSkillRules.InjuryMultiplier(player),1f-.20f*scale); break;
                }
            }
    }

    [MenuItem("Baseball Dynasty/Tests/DEV Ability Balance Matrix")]
    public static void RunAbilityMatrix()
    {
        string root = Path.Combine(Application.persistentDataPath, "Diagnostics", "AbilityMatrix",
            DateTime.Now.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(root);
        var cases = MatrixCases();
        const int gamesPerLeg = 250;
        int completed = 0, total = cases.Count * 4;
        try
        {
            using (var operations = new StreamWriter(Path.Combine(root,"operation_skills.csv"),false,new UTF8Encoding(true)))
                VerifyOperationSkills(operations);
            using var writer = new StreamWriter(Path.Combine(root, "matrix.csv"), false, new UTF8Encoding(true));
            using var defense = new StreamWriter(Path.Combine(root,"matrix_fielding.csv"),false,new UTF8Encoding(true));
            writer.WriteLine("scenario,seed,boosted_team,games,wins,losses,ties,runs,runs_allowed,avg,ops,era,whip,bb,k,hr,baseline,skill,skill_name,grade,skill_players,opponent_avg,opponent_ops,opponent_era,opponent_whip,field_chances,field_outs,field_conversion,field_expected_outs,field_range_runs,secondary_chances,secondary_successes,secondary_runs,sb,cs,gidp,opp_sb,opp_cs,opp_gidp,pitches,pitch_outs,pitcher_appearances,starts,saves,holds,pinch_hit_first_pa,batting_rating_boost_pa,pitching_rating_boost_pa");
            defense.WriteLine("scenario,seed,boosted_team,team,position,defensive_inning_outs,range_chances,range_outs,conversion,expected_outs,outs_above_expected,range_runs,secondary_chances,secondary_successes,secondary_rate,secondary_runs");
            foreach (var scenario in cases)
            for (int seed = 0; seed < 2; seed++)
            for (int mirror = 0; mirror < 2; mirror++)
            {
                var config = new DevDuelConfig { Games = gamesPerLeg, Seed = 20270325 + seed * 103, UseForm = false };
                var boosted = mirror == 0 ? config.A : config.B;
                var other = mirror == 0 ? config.B : config.A;
                scenario.Setup?.Invoke(config,boosted,other,mirror);
                string path = Path.Combine(root, scenario.Name + "-" + seed + "-" + mirror);
                using var lab = new DevDuelLab(config, path);
                while (!lab.Finished)
                {
                    if (!Application.isBatchMode && lab.Played % 25 == 0 && EditorUtility.DisplayCancelableProgressBar(
                        "DEV 투타·수비·특수능력 검증", scenario.Name, (completed + lab.Played / (float)gamesPerLeg) / total))
                        throw new OperationCanceledException("Ability matrix cancelled; completed reports remain at " + root);
                    lab.Step();
                }
                Check(lab.Status == "COMPLETE" && lab.FixedRosterIntact(), "Ability matrix completion and fixed ratings");
                var t = mirror == 0 ? lab.A : lab.B;
                var o = mirror == 0 ? lab.B : lab.A;
                var f = t.Batting.Defense ?? new FieldingLine();
                if (scenario.Skill == PlayerSpecialSkill.GiantKiller || scenario.Skill == PlayerSpecialSkill.RivalrySpirit ||
                    scenario.Skill == PlayerSpecialSkill.BigGamePlayer || scenario.Skill == PlayerSpecialSkill.LeftPitcherKiller)
                    Check(t.BattingBoostPA+t.PitchingBoostPA>0,"Forced context produced no measured rating boosts: "+scenario.Name);
                writer.WriteLine(Row(scenario.Name,config.Seed,t.Name,t.Games,t.Wins,t.Losses,t.Ties,t.Runs,t.RunsAllowed,
                    F(t.Batting.AVG),F(t.Batting.OPS),F(t.Pitching.ERA),F(t.Pitching.WHIP),t.Batting.BB,t.Batting.K,t.Batting.HR,
                    scenario.Baseline,scenario.Skill,scenario.Skill==PlayerSpecialSkill.None?"-":PlayerSkillRules.Name(scenario.Skill),
                    scenario.Skill==PlayerSpecialSkill.None?"-":scenario.Grade.ToString(),
                    boosted.Players.Count(p=>p.Skill!=PlayerSpecialSkill.None),F(o.Batting.AVG),F(o.Batting.OPS),F(o.Pitching.ERA),F(o.Pitching.WHIP),
                    f.Chances,f.Converted,F(t.FieldConversion),F(f.ExpectedOuts),F(f.RangeRuns),f.SecondaryChances,f.SecondarySuccesses,F(f.SecondaryRuns),
                    t.Batting.SB,t.Batting.CS,t.Batting.GIDP,o.Batting.SB,o.Batting.CS,o.Batting.GIDP,t.Pitching.Pitches,t.Pitching.Outs,
                    t.PitcherAppearances,t.Pitching.Starts,t.Pitching.Saves,t.Pitching.Holds,t.PinchHitFirstPA,t.BattingBoostPA,t.PitchingBoostPA));
                foreach (var team in new[] { t,o })
                    foreach (string position in FieldingAptitude.Positions)
                    {
                        var d = team.FieldingByPosition[position];
                        defense.WriteLine(Row(scenario.Name,config.Seed,t.Name,team.Name,position,team.FieldingOutsByPosition[position],
                            d.Chances,d.Converted,F(DevDuelTeamResult.Ratio(d.Converted,d.Chances)),F(d.ExpectedOuts),F(d.OutsAboveExpected),
                            F(d.RangeRuns),d.SecondaryChances,d.SecondarySuccesses,F(DevDuelTeamResult.Ratio(d.SecondarySuccesses,d.SecondaryChances)),F(d.SecondaryRuns)));
                    }
                writer.Flush(); defense.Flush();
                completed++;
            }
            Debug.Log("DEV Ability Matrix complete: " + (completed * gamesPerLeg) + " games, " + root);
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    [MenuItem("Baseball Dynasty/Tests/DEV 2-Club Duel Lab")]
    public static void Run()
    {
        string directory=Path.Combine(Path.GetTempPath(),"BaseballDynastyDuel-"+Guid.NewGuid().ToString("N"));
        try
        {
            Check(!typeof(LeagueSimulation).GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
                .Any(f=>f.Name.IndexOf("duel",StringComparison.OrdinalIgnoreCase)>=0),
                "DEV-only state must never alter the reflective save layout.");
            VerifyOperationSkills();
            var cases=MatrixCases();
            Check(cases.Count(x=>x.Skill!=PlayerSpecialSkill.None)==
                (Enum.GetValues(typeof(PlayerSpecialSkill)).Length-1-OperationSkills.Length)*Grades.Length,
                "Every on-field skill has four grade scenarios.");
            foreach (var name in new[] { "skill-GiantKiller-S","skill-RivalrySpirit-S","skill-BigGamePlayer-S","skill-LeftPitcherKiller-S",
                "skill-Utility-S","fielding-E","athleticism-offense-only" })
            {
                var scenario=cases.Single(x=>x.Name==name);
                var testConfig=new DevDuelConfig { Games=4,Seed=17 };
                scenario.Setup(testConfig,testConfig.B,testConfig.A,1);
                using var contextLab=new DevDuelLab(testConfig);
                while(!contextLab.Finished)contextLab.Step();
                Check(contextLab.Status=="COMPLETE"&&contextLab.FixedRosterIntact(),"Context scenario: "+name);
                Check(contextLab.A.BattingBoostPA==0 && contextLab.A.PitchingBoostPA==0,"No skill leaks to opposing club.");
                if (name=="skill-GiantKiller-S" || name=="skill-RivalrySpirit-S" || name=="skill-BigGamePlayer-S" || name=="skill-LeftPitcherKiller-S")
                    Check(contextLab.B.BattingBoostPA+contextLab.B.PitchingBoostPA>0,"Configured context reached actual gameplay: "+name);
                foreach(var team in new[]{contextLab.A,contextLab.B})
                    Check(team.FieldingByPosition.Values.Sum(d=>d.Chances)==(team.Batting.Defense?.Chances??0)&&
                        team.FieldingByPosition.Values.Sum(d=>d.Converted)==(team.Batting.Defense?.Converted??0)&&
                        team.FieldingByPosition.Values.Sum(d=>d.SecondaryChances)==(team.Batting.Defense?.SecondaryChances??0),
                        "Position defense statistics reconcile.");
            }
            var config=new DevDuelConfig { Games=144,Seed=20270325 };
            using var first=new DevDuelLab(config,directory);
            using var repeated=new DevDuelLab(config);
            // A running experiment snapshots the input; changing the UI config
            // cannot silently alter the roster or seed midway through a run.
            config.A.Players[0].Set(99,99,99,99,6);config.Seed=1;config.Games=1;
            while(!first.Finished)first.Step();
            while(!repeated.Finished)repeated.Step();
            Check(first.Status=="COMPLETE"&&first.Played==144&&first.A.Players.Count==26&&first.B.Players.Count==26,
                "Two complete 26-player virtual clubs.");
            Check(first.A.Players[0].Spec.One==70&&first.Seed==20270325&&first.RequestedGames==144,
                "Configuration snapshot must be immutable during a run.");
            Check(first.FixedRosterIntact()&&repeated.FixedRosterIntact(),"No aging, training, injury, skill or contract mutation.");
            Check(first.A.HomeGames==72&&first.B.HomeGames==72,"Balanced home/away assignments.");
            Check(first.A.Wins==first.B.Losses&&first.A.Losses==first.B.Wins&&first.A.Ties==first.B.Ties&&
                first.A.Wins+first.A.Losses+first.A.Ties==144&&first.A.Runs==first.B.RunsAllowed&&first.B.Runs==first.A.RunsAllowed,
                "Game totals and opposing results reconcile.");
            Check(first.A.Batting.H==first.B.Pitching.H&&first.B.Batting.H==first.A.Pitching.H&&
                first.A.Batting.HR==first.B.Pitching.HR&&first.B.Batting.K==first.A.Pitching.K&&
                first.A.Players.Sum(x=>x.Batting.PA)==first.A.Batting.PA&&
                first.B.Players.Sum(x=>x.Pitching.Outs)==first.B.Pitching.Outs,
                "Player and team box-score totals reconcile.");
            Check(first.A.Players.Where(p=>p.Spec.Position=="SP").All(p=>p.Pitching.Starts>0)&&
                first.B.Players.Where(p=>p.Spec.Position=="SP").All(p=>p.Pitching.Starts>0),
                "Actual five-man rotation is used.");
            foreach(var pair in new[]{(first.A,repeated.A),(first.B,repeated.B)})
            {
                Check(pair.Item1.Wins==pair.Item2.Wins&&pair.Item1.Runs==pair.Item2.Runs&&
                    pair.Item1.Batting.PA==pair.Item2.Batting.PA&&pair.Item1.Batting.HR==pair.Item2.Batting.HR&&
                    pair.Item1.Pitching.Outs==pair.Item2.Pitching.Outs&&pair.Item1.Pitching.ER==pair.Item2.Pitching.ER,
                    "Identical seed and configuration reproduce exact match statistics.");
                for(int i=0;i<pair.Item1.Players.Count;i++)
                {
                    var a=pair.Item1.Players[i];var b=pair.Item2.Players[i];
                    Check(a.Batting.PA==b.Batting.PA&&a.Batting.H==b.Batting.H&&
                        a.Pitching.Outs==b.Pitching.Outs&&a.Pitching.K==b.Pitching.K,"Repeatable individual statistics.");
                }
            }
            Check(File.ReadAllText(Path.Combine(directory,"summary.txt")).Contains("status=COMPLETE")&&
                File.ReadAllText(Path.Combine(directory,"settings.csv")).Contains("balance_revision," + PlateAppearanceModel.BalanceRevision),
                "Experiment report written with balance revision.");
            foreach(var item in new[]{("games.csv",145),("teams.csv",3),("players.csv",53),("fielding.csv",17)})
            {
                var rows=File.ReadAllLines(Path.Combine(directory,item.Item1));
                int columns=rows[0].Split(',').Length;
                Check(rows.Length==item.Item2&&rows.All(x=>x.Split(',').Length==columns),"CSV record count/shape: "+item.Item1);
            }

            // Regression for 300-inning seasons with elite stamina and InningsEater.
            // The 144-game lab has a healthy five-man rotation and eight relief arms.
            var workload = new DevDuelConfig { Games=144, Seed=20270325, CarryFatigue=true };
            workload.A.SetGroup(true, 90, 90, 90, 99);
            workload.A.GiveSkill(PlayerSpecialSkill.InningsEater, SpecialSkillGrade.S);
            using var workloadLab = new DevDuelLab(workload);
            while (!workloadLab.Finished) workloadLab.Step();
            Check(workloadLab.Status=="COMPLETE", "144-game workload regression completed.");
            foreach (var team in new[] { workloadLab.A, workloadLab.B })
            {
                var starters = team.Players.Where(p => p.Spec.Position=="SP").ToList();
                Check(starters.All(p => p.Pitching.Starts >= 26 && p.Pitching.Starts <= 30),
                    "Healthy five-man rotation shares starts.");
                Check(starters.All(p => p.PitchingGames <= p.Pitching.Starts + 3),
                    "Healthy bullpen protects the rotation from frequent relief outings.");
                Check(starters.All(p => p.Pitching.Outs < 235 * 3),
                    "No extreme full-season starter innings with a healthy roster.");
                Check(team.Players.Where(p => p.Spec.Position!="SP").Sum(p => p.Pitching.Outs)>0,
                    "RP/CP still carry relief innings.");
            }

            var extreme=new DevDuelConfig { Games=48,Seed=17,CarryFatigue=true,UseForm=true };
            extreme.Preset(4);
            using var stronger=new DevDuelLab(extreme);
            while(!stronger.Finished)stronger.Step();
            Check(stronger.FixedRosterIntact()&&stronger.A.Wins>stronger.B.Wins&&stronger.A.Runs>stronger.B.Runs,
                "Large raw ability difference must favor stronger roster, even with fatigue and form enabled.");
            string cancelled=Path.Combine(directory,"cancelled");
            using var partial=new DevDuelLab(new DevDuelConfig { Games=144 },cancelled);
            partial.Step();partial.Finish("CANCELLED");
            Check(partial.Played==1&&partial.Status=="CANCELLED"&&
                File.ReadAllLines(Path.Combine(cancelled,"games.csv")).Length==2&&
                File.ReadAllText(Path.Combine(cancelled,"summary.txt")).Contains("status=CANCELLED"),
                "Cancelled experiment preserves completed games and summary.");
            Debug.Log("DEV 2-club duel: isolated 144-game reproducibility, rotation, aggregation, CSV and extreme-ability tests passed.");
        }
        finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
    }
}
#endif


