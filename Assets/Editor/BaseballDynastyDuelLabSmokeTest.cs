#if UNITY_EDITOR
using System;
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

    // Coach/fielding/handedness fixed. Each scenario tests a single change
    // against the 70-rated neutral opponent, both team labels and two seeds.
    [MenuItem("Baseball Dynasty/Tests/DEV Ability Balance Matrix")]
    public static void RunAbilityMatrix()
    {
        string root = Path.Combine(Application.persistentDataPath, "Diagnostics", "AbilityMatrix",
            DateTime.Now.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(root);
        string[] names = { "neutral", "contact", "power", "discipline", "athleticism", "stuff", "control",
            "velocity", "stamina", "all-hitting", "all-pitching", "stamina-fatigue", "hitting-vs-pitching", "neutral-fatigue" };
        const int gamesPerLeg = 250;
        int completed = 0, total = names.Length * 4;
        try
        {
            using var writer = new StreamWriter(Path.Combine(root, "matrix.csv"), false, new UTF8Encoding(true));
            writer.WriteLine("scenario,seed,boosted_team,games,wins,losses,ties,runs,runs_allowed,avg,ops,era,whip,bb,k,hr");
            for (int scenario = 0; scenario < names.Length; scenario++)
            for (int seed = 0; seed < 2; seed++)
            for (int mirror = 0; mirror < 2; mirror++)
            {
                var config = new DevDuelConfig { Games = gamesPerLeg, Seed = 20270325 + seed * 103,
                    CarryFatigue = scenario == 11 || scenario == 13, UseForm = false };
                var boosted = mirror == 0 ? config.A : config.B;
                var other = mirror == 0 ? config.B : config.A;
                if (scenario >= 1 && scenario <= 8 || scenario == 11)
                {
                    int index = scenario == 11 ? 7 : scenario - 1;
                    var values = new[] { 70, 70, 70, 70 };
                    values[index % 4] = 90;
                    boosted.SetGroup(index >= 4, values[0], values[1], values[2], values[3]);
                }
                if (scenario == 9 || scenario == 12) boosted.SetGroup(false, 90, 90, 90, 90);
                if (scenario == 10) boosted.SetGroup(true, 90, 90, 90, 90);
                if (scenario == 12) other.SetGroup(true, 90, 90, 90, 90);
                string path = Path.Combine(root, names[scenario] + "-" + seed + "-" + mirror);
                using var lab = new DevDuelLab(config, path);
                while (!lab.Finished)
                {
                    if (!Application.isBatchMode && lab.Played % 25 == 0 && EditorUtility.DisplayCancelableProgressBar(
                        "DEV 투타 능력치 검증", names[scenario], (completed + lab.Played / (float)gamesPerLeg) / total))
                        throw new OperationCanceledException("Ability matrix cancelled; completed reports remain at " + root);
                    lab.Step();
                }
                Check(lab.Status == "COMPLETE" && lab.FixedRosterIntact(), "Ability matrix completion and fixed ratings");
                var t = mirror == 0 ? lab.A : lab.B;
                writer.WriteLine(string.Join(",", new object[] { names[scenario], config.Seed, mirror == 0 ? "A" : "B",
                    t.Games, t.Wins, t.Losses, t.Ties, t.Runs, t.RunsAllowed,
                    t.Batting.AVG.ToString("F4", CultureInfo.InvariantCulture),
                    t.Batting.OPS.ToString("F4", CultureInfo.InvariantCulture),
                    t.Pitching.ERA.ToString("F4", CultureInfo.InvariantCulture),
                    (t.Pitching.Outs == 0 ? 0d : 3d * (t.Pitching.H + t.Pitching.BB) / t.Pitching.Outs).ToString("F4", CultureInfo.InvariantCulture),
                    t.Batting.BB, t.Batting.K, t.Batting.HR }));
                writer.Flush();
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
            foreach(var item in new[]{("games.csv",145),("teams.csv",3),("players.csv",53)})
            {
                var rows=File.ReadAllLines(Path.Combine(directory,item.Item1));
                int columns=rows[0].Split(',').Length;
                Check(rows.Length==item.Item2&&rows.All(x=>x.Split(',').Length==columns),"CSV record count/shape: "+item.Item1);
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


