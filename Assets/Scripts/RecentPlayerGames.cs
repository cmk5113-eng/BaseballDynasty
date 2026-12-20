using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class PlayerGameAppearance
    {
        public BallGame Game;
        public bool Home;
        public BattingLine Batting;
        public PitchingLine Pitching;
        public LeagueClub Club => Home ? Game.Home : Game.Away;
        public LeagueClub Opponent => Home ? Game.Away : Game.Home;
        public int Result => Game.ResultFor(Club.Id);
    }

    public static class RecentPlayerGames
    {
        // scope: 0 all, 1 first-team regular season, 2 futures, 3 playoffs/tiebreakers.
        public static List<PlayerGameAppearance> Find(LeagueSimulation league, PlayerData player, DateTime date, int scope = 0, int limit = 10)
        {
            var found = new List<PlayerGameAppearance>();
            if (limit <= 0) return found;
            var years = league.Seasons.Select(s => s.Year).Concat(league.Futures.Seasons.Select(s => s.Year))
                .Distinct().Where(y => y <= date.Year).OrderByDescending(y => y);
            foreach (int year in years)
            {
                var first = league.Seasons.FirstOrDefault(s => s.Year == year);
                var second = league.Futures.ForYear(year);
                var games = new List<BallGame>();
                if ((scope == 0 || scope == 1) && first != null) games.AddRange(first.Schedule);
                if ((scope == 0 || scope == 2) && second != null) games.AddRange(second.Schedule);
                if ((scope == 0 || scope == 3) && first?.Postseason != null)
                {
                    games.AddRange(first.Postseason.Tiebreakers);
                    foreach (var series in first.Postseason.Series) games.AddRange(series.Games);
                }
                foreach (var game in games.Where(g => g.Played && g.Date <= date).Distinct().OrderByDescending(g => g.Date))
                {
                    var appearance = FromGame(game, player);
                    if (appearance == null) continue;
                    found.Add(appearance);
                    if (found.Count >= limit) return found;
                }
            }
            return found;
        }

        public static PlayerGameAppearance FromGame(BallGame game, PlayerData player)
        {
            if (game == null || !game.Played || player == null) return null;
            var awayBat = game.AwayBatters.Where(b => ReferenceEquals(b.Player, player)).ToList();
            var awayPitch = game.AwayPitchers.Where(p => ReferenceEquals(p.Player, player)).ToList();
            var homeBat = game.HomeBatters.Where(b => ReferenceEquals(b.Player, player)).ToList();
            var homePitch = game.HomePitchers.Where(p => ReferenceEquals(p.Player, player)).ToList();
            bool home = homeBat.Count > 0 || homePitch.Count > 0;
            var bats = home ? homeBat : awayBat;
            var pitchers = home ? homePitch : awayPitch;
            if (bats.Count == 0 && pitchers.Count == 0) return null;
            BattingLine batting = null; PitchingLine pitching = null;
            if (bats.Count > 0)
            {
                batting = new BattingLine { Player = player };
                foreach (var b in bats) batting.Add(b);
            }
            if (pitchers.Count > 0)
            {
                pitching = new PitchingLine { Player = player };
                foreach (var p in pitchers) pitching.Add(p);
            }
            return new PlayerGameAppearance { Game = game, Home = home, Batting = batting, Pitching = pitching };
        }
    }
}
