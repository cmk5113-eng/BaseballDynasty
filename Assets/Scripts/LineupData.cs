using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // A view-only starting assignment: no live batting lines or mutable game records.
    public sealed class LineupSlotView
    {
        public readonly PlayerData Player;
        public readonly string Position;
        public readonly int Order;
        public LineupSlotView(PlayerData player, string position, int order)
        { Player = player; Position = position; Order = order; }
    }

    public sealed class LineupSnapshot
    {
        public readonly LeagueClub Club, Opponent;
        public readonly DateTime Date;
        public readonly bool Actual, HasGame, Postseason, KnownOrder;
        public readonly PlayerData StartingPitcher;
        public readonly IReadOnlyList<LineupSlotView> Batters;
        public readonly string ManagerName, ManagerStyle;
        public LineupSnapshot(LeagueClub club, LeagueClub opponent, DateTime date, bool actual, bool hasGame,
            bool postseason, bool knownOrder, PlayerData pitcher, IEnumerable<LineupSlotView> batters, ManagerPlan manager)
        {
            Club = club; Opponent = opponent; Date = date; Actual = actual; HasGame = hasGame;
            Postseason = postseason; KnownOrder = knownOrder; StartingPitcher = pitcher;
            Batters = Array.AsReadOnly(batters.ToArray());
            ManagerName = manager?.ManagerName ?? ""; ManagerStyle = manager?.StyleLabel ?? "";
        }
        public LineupSlotView At(string position) => Batters.FirstOrDefault(b => b.Position == position);
        public bool Complete => StartingPitcher != null && Batters.Count == 9 && Batters.Select(x => x.Position).Distinct().Count() == 9;
    }

    public sealed partial class LeagueSimulation
    {
        private ManagerPlan LineupPlan(LeagueClub club, DateTime date)
            => ManagerTactics.ForClub(club, _staff, false, club.Id == 0 ? Facilities?.AnalyticsPreparation(date) ?? 0f : 0f);

        // Actual starters come from the immutable pitching lines, even after a trade or retirement.
        // For future fixtures, only project each club's next game: later rotations depend on intervening games.
        public PlayerData GameStarter(BallGame game, bool home, DateTime today)
        {
            if (game == null || game.Forfeit) return null;
            if (game.Played) return (home ? game.HomePitchers : game.AwayPitchers).FirstOrDefault(p => p.Starts > 0)?.Player;
            var season = game.IsFutures ? Futures.Current : Current;
            var club = home ? game.Home : game.Away;
            if (club == null || season == null || game.Date.Year != season.Year || game.Date.Date < today.Date) return null;
            var schedule = season.Schedule.AsEnumerable();
            var bracket = season.Postseason;
            if (bracket != null)
            {
                if (bracket.NextTiebreaker != null) schedule = schedule.Append(bracket.NextTiebreaker);
                if (bracket.Current?.NextGame != null) schedule = schedule.Append(bracket.Current.NextGame);
            }
            if (schedule.Any(g => !g.Played && g.Date.Date >= today.Date && g.Date < game.Date && g.Involves(club.Id))) return null;
            var plan = ManagerTactics.ForClub(club, _staff, game.IsFutures,
                club.Id == 0 ? Facilities?.AnalyticsPreparation(game.Date) ?? 0f : 0f);
            return Starter(club, game.Date, game.IsFutures, plan, true);
        }

        public LineupSnapshot PreviewLineup(LeagueClub club, DateTime today)
        {
            // Only include actual scheduled fixtures; never manufacture a next opponent.
            var schedule = Current.Schedule.AsEnumerable();
            var bracket = Current.Postseason;
            if (bracket != null)
            {
                if (bracket.NextTiebreaker != null) schedule = schedule.Append(bracket.NextTiebreaker);
                if (bracket.Current?.NextGame != null) schedule = schedule.Append(bracket.Current.NextGame);
            }
            var next = schedule.Where(g => !g.Played && g.Date.Date >= today.Date && g.Involves(club.Id))
                .OrderBy(g => g.Date).FirstOrDefault();
            var date = next?.Date ?? today.Date;
            var opponent = next == null ? null : next.Home.Id == club.Id ? next.Away : next.Home;
            var plan = LineupPlan(club, date);
            var otherStarter = opponent == null ? null : Starter(opponent, date, false, LineupPlan(opponent, date), true);
            var pitcher = Starter(club, date, false, plan, true);
            var order = SelectStartingOrder(Available(club, false, date, false), otherStarter, date, false, plan, true);
            return new LineupSnapshot(club, opponent, date, false, next != null, next != null && next.PostseasonStage != -1,
                true, pitcher, order.Select(b => new LineupSlotView(b.Player, b.Position, b.LineupSlot)), plan);
        }

        public LineupSnapshot LatestActualLineup(LeagueClub club, DateTime today)
        {
            foreach (var season in Seasons.Where(s => s.Year <= today.Year).OrderByDescending(s => s.Year))
            {
                var games = season.Schedule.AsEnumerable();
                if (season.Postseason != null)
                    games = games.Concat(season.Postseason.Tiebreakers).Concat(season.Postseason.Series.SelectMany(s => s.Games));
                var game = games.Where(g => g.Played && !g.Forfeit && g.Date.Date <= today.Date && g.Involves(club.Id))
                    .OrderByDescending(g => g.Date).FirstOrDefault();
                if (game == null) continue;
                bool home = game.Home.Id == club.Id;
                var hitters = home ? game.HomeBatters : game.AwayBatters;
                var arms = home ? game.HomePitchers : game.AwayPitchers;
                bool knownOrder = hitters.Any(b => b.LineupSlot > 0);
                IEnumerable<BattingLine> starters = knownOrder
                    ? hitters.Where(b => b.LineupSlot > 0 && b.EntryInning == 1 && b.EntryRole == "선발")
                        .OrderBy(b => b.LineupSlot)
                    // Older saves carry position data but not explicit batting-order slots.
                    : hitters.Where(b => b.Player != null && !string.IsNullOrEmpty(b.Position))
                        .GroupBy(b => b.Position).Where(g => g.Count() == 1).Select(g => g.First());
                var slots = starters.Select(b => new LineupSlotView(b.Player, b.Position, knownOrder ? b.LineupSlot : 0)).ToList();
                var pitcher = arms.FirstOrDefault(p => p.Starts > 0)?.Player;
                return new LineupSnapshot(club, home ? game.Away : game.Home, game.Date, true, true, game.PostseasonStage != -1,
                    knownOrder, pitcher, slots, home ? game.TacticalReport?.Home : game.TacticalReport?.Away);
            }
            return new LineupSnapshot(club, null, today.Date, true, false, false, false, null,
                Array.Empty<LineupSlotView>(), null);
        }
    }
}
