#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyLineupSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Lineup Smoke Test")]
    public static void Run()
    {
        var s = new GameSession();
        var league = s.League;
        var date = s.Calendar.CurrentDate;
        var positions = new[] { "C", "1B", "2B", "3B", "SS", "LF", "CF", "RF", "DH" };
        Check(league.Clubs.Count == 10, "ten clubs");
        var player = league.Clubs[0].Roster.FirstTeam.First();
        player.Psychology = null;
        // Open the preview repeatedly without affecting the schedule, RNG, player state or save.
        byte[] before = GameSaveStore.Encode(s);
        foreach (var club in league.Clubs)
        {
            var view = league.PreviewLineup(club, date);
            Check(view.Club == club && !view.Actual && view.HasGame && view.Opponent != null, "upcoming fixture");
            Check(view.Complete && positions.All(p => view.At(p)?.Player != null), "all defensive positions and DH");
            Check(view.Batters.Select(b => b.Player).Distinct().Count() == 9 &&
                view.Batters.Select(b => b.Order).SequenceEqual(Enumerable.Range(1, 9)), "distinct starters and order");
            Check(view.StartingPitcher.IsPitcher && view.Batters.All(b => !b.Player.IsPitcher), "pitcher and DH lineup");
            Check(view.Batters.All(b => club.Roster.FirstTeam.Contains(b.Player) || club.Roster.SecondTeam.Contains(b.Player)), "club membership");
            Check(!league.LatestActualLineup(club, date).HasGame, "no fabricated actual lineup");
        }
        Check(player.Psychology == null && before.SequenceEqual(GameSaveStore.Encode(s)), "projection does not modify the session");

        var game = league.Current.Schedule.Where(g => g.Involves(0)).OrderBy(g => g.Date).First();
        var away = league.PreviewLineup(game.Away, game.Date);
        var home = league.PreviewLineup(game.Home, game.Date);
        Check(away.Date == game.Date && home.Date == game.Date && away.Opponent == game.Home && home.Opponent == game.Away, "same matchup");
        var beforeStarters = GameSaveStore.Encode(s);
        Check(league.GameStarter(game,false,game.Date)==away.StartingPitcher && league.GameStarter(game,true,game.Date)==home.StartingPitcher,
            "schedule next game matches lineup projection");
        var later = league.Current.Schedule.First(g=>g.Date>game.Date && g.Involves(game.Home.Id));
        Check(league.GameStarter(later,later.Home.Id==game.Home.Id,game.Date)==null,"later rotation is not invented");
        Check(beforeStarters.SequenceEqual(GameSaveStore.Encode(s)),"starter preview is read-only");
        var simulate = typeof(LeagueSimulation).GetMethod("Simulate", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(simulate != null, "simulation method");
        simulate.Invoke(league, new object[] { game, 11 });
        league.Current.ApplyResult(game);
        Check(!game.Forfeit, "normal game");
        void Compare(LineupSnapshot proposed, LineupSnapshot actual)
        {
            Check(actual.HasGame && actual.Actual && actual.KnownOrder && actual.Date == game.Date, "actual snapshot");
            Check(actual.StartingPitcher == proposed.StartingPitcher, "same AI starter");
            Check(actual.Batters.Count == proposed.Batters.Count &&
                actual.Batters.Zip(proposed.Batters, (a, b) => a.Player == b.Player && a.Position == b.Position && a.Order == b.Order).All(x => x),
                "same AI initial order and positions, excluding replacements");
        }
        Compare(away, league.LatestActualLineup(game.Away, game.Date));
        Compare(home, league.LatestActualLineup(game.Home, game.Date));
        Check(league.GameStarter(game,false,game.Date.AddDays(30))==game.AwayPitchers.First(p=>p.Starts>0).Player &&
            league.GameStarter(game,true,game.Date.AddDays(30))==game.HomePitchers.First(p=>p.Starts>0).Player,
            "played game keeps actual starters");
        Check(league.GameStarter(new BallGame { Played=true,Forfeit=true },true,date)==null,"forfeit has no starter");
        Check(!league.LatestActualLineup(game.Home, game.Date.AddDays(-1)).HasGame, "no future actual results");

        var retired = home.Batters[0].Player;
        retired.Retired = true;
        var refreshed = league.PreviewLineup(game.Home, game.Date.AddDays(1));
        Check(refreshed.Batters.All(b => b.Player != retired), "unavailable player excluded from projection");
        Check(league.LatestActualLineup(game.Home, game.Date).Batters.Any(b => b.Player == retired), "historical lineup retained");
        VerifyFieldingAptitude();
        Debug.Log("Baseball Dynasty lineup smoke test passed.");
    }

    private static void VerifyFieldingAptitude()
    {
        var lf=new PlayerData{Type=PlayerType.Batter,PrimaryPosition="LF"};
        lf.PositionSkills.Add("LF A");
        Check(FieldingAptitude.Grade(lf,"RF")==4&&FieldingAptitude.Grade(lf,"CF")==3,"corner interchange and center penalty");
        Check(FieldingAptitude.CanCover(lf,"RF")&&FieldingAptitude.CanCover(lf,"CF"),"outfield defensive substitutions");
        Check(FieldingAptitude.Fit(lf,"LF")>FieldingAptitude.Fit(lf,"RF")&&FieldingAptitude.Fit(lf,"RF")>FieldingAptitude.Fit(lf,"CF")&&
            FieldingAptitude.Fit(lf,"CF")>FieldingAptitude.Fit(lf,"SS"),"grade affects fielding and lineup");
        Check(!FieldingAptitude.CanCover(lf,"C")&&lf.PositionSkills.Count==1,"no free infield or mutating derived grade");
        lf.PositionSkills.Add("CF A");
        Check(FieldingAptitude.Grade(lf,"CF")==5&&!FieldingAptitude.Derived(lf,"CF"),"learned grade overrides compatibility");
        var cf=new PlayerData{Type=PlayerType.Batter,PrimaryPosition="CF"};
        Check(FieldingAptitude.Grade(cf,"LF")==4&&FieldingAptitude.Grade(cf,"RF")==4,"legacy center fallback");
        var inf=new PlayerData{Type=PlayerType.Batter,PrimaryPosition="SS"};
        inf.PositionSkills.Add("2B D");inf.PositionSkills.Add("3B C");
        Check(FieldingAptitude.Fit(inf,"3B")>FieldingAptitude.Fit(inf,"2B")&&FieldingAptitude.Grade(inf,"RF")==0,"explicit grade distinction without universal fielding");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Lineup test: " + message);
    }
}
#endif
