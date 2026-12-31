#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace BaseballDynasty
{
    // Diagnostics only: no persisted fields, game rules, RNG calls or user slots.
    // Registered solely for the isolated balance benchmark's LeagueSimulation.
    internal sealed class DevBalanceReport : IDisposable
    {
        private static readonly ConditionalWeakTable<LeagueSimulation, DevBalanceReport> Active = new();
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly string[] BlockNames = { "retired", "military", "suspended", "future_draft", "unsigned", "injured", "played_today" };
        private LeagueSimulation _league;
        private readonly bool _forfeitsOnly;
        private readonly List<StreamWriter> _writers = new();
        private StreamWriter _leagueRows, _playerRows, _salaryRows, _clubRows, _rosterRows, _forfeits, _faRows, _rivalFinance;
        private readonly Dictionary<int, int> _lastRivalFinanceMonth = new();
        private readonly Dictionary<PlayerData, int> _ids = new();
        private readonly Dictionary<PlayerData, int> _observedAge = new();
        private Dictionary<PlayerData, float> _previousWar = new();
        private readonly Dictionary<(int Year, int Club, string Scope), int> _failedSides = new();
        private readonly Dictionary<(int Year, int Club), float> _floorDistributions = new();
        public static void RecordFloorDistribution(LeagueSimulation league, int year, int clubId, float amount)
        {
            if (league != null && Active.TryGetValue(league, out var report))
                report._floorDistributions[(year, clubId)] = amount;
        }
        private int _nextId;
        private bool _disposed;

        public DevBalanceReport(string folder, GameSession s, bool forfeitsOnly = false)
        {
            _league = s.League; _forfeitsOnly = forfeitsOnly; _clubName = s.ClubName;
            try
            {
                if (!forfeitsOnly)
                {
                _leagueRows = Open(folder, "balance_league.csv",
                    "year,scope,scheduled_games,played_games,forfeits,competitive_games,competitive_team_games,runs_per_team_game,hr_per_team_game,pa,ab,h,hr,bb,hbp,k,sb,cs,avg,obp,slg,ops,babip,k_pct,bb_pct,pitch_outs,er,era,whip,k9,bb9,hr9,qualified_pa,qualified_outs,qualified_hitters,qualified_pitchers,avg_p10,avg_median,avg_p90,ops_p10,ops_median,ops_p90,ops_max,era_p10,era_median,era_p90,era_min,war_total,bat_war_total,pitch_war_total,max_war");
                _playerRows = Open(folder, "balance_players.csv",
                    "year,player_id,name,is_pitcher,is_foreign,age_first_observed,position_at_report,draft_year,retired_at_report,last_regular_club,last_futures_club,annual_rate_eok,paid_salary_eok,paid_months,prior_rate_eok,rate_change_pct,salary_index,rate_base_year_eok,prior_regular_war,regular_batting_games,regular_pitching_games,pa,ab,h,hr,r,rbi,bb,k,sb,cs,avg,obp,slg,ops,wrc_plus,pitch_outs,pitch_starts,pitch_w,pitch_l,pitch_k,pitch_bb,pitch_hr,pitch_er,pitch_sv,pitch_holds,era,whip,fip,era_minus,qualified_hitter,qualified_pitcher,regular_war,bat_war,pitch_war,futures_pa,futures_outs,futures_war,sangmu_pa,sangmu_outs");
                _salaryRows = Open(folder, "balance_salary.csv",
                    "year,group,players_with_rate,mean_rate_eok,median_rate_eok,p90_rate_eok,p99_rate_eok,max_rate_eok,total_paid_eok,consecutive_rate_count,median_change_pct,p90_change_pct,raises_over_50_pct,cuts_over_20_pct,salary_war_sample,salary_war_pearson,prior_war_raise_sample,prior_war_raise_pearson,base_year_median_rate_eok,major_regular_count,major_regular_base_year_median_eok,farm_regular_count,farm_regular_base_year_median_eok,other_count,other_base_year_median_eok,domestic_minimum_rate_share");
                _clubRows = Open(folder, "balance_clubs.csv",
                    "year,report_date,club_id,club_name,regular_w,regular_l,regular_t,standing_runs,standing_runs_allowed,regular_rank,champion,runner_up,regular_failed_sides,futures_failed_sides,postseason_failed_sides,monthly_report_count,paid_payroll_eok,monthly_revenue_eok,monthly_net_eok,cash_at_report_eok,cap_lower_eok,cap_upper_eok,settled_cap_eok,cap_shortfall_eok,cap_excess_eok,cap_penalty_eok,cap_floor_distribution_eok,fans,popularity,loyalty,owner_trust,core_fans,regular_fans,light_fans,home_attendance,home_occupancy,stadium_seats,mean_facility_level,mean_facility_condition,facility_capital_eok,venue_revenue_eok,venue_service_expense_eok,venue_amenity_level_sum,memorial_count,theme_park_revenue_eok,mall_revenue_eok,hotel_revenue_eok,resort_revenue_eok,amenity_installed_count,facility_injury_risk_reduction,facility_rehab_bonus,facility_farm_growth,facility_mentor_speed,facility_discipline_reduction,facility_analytics_prep");
                }
                _rosterRows = Open(folder, forfeitsOnly ? "rosters.csv" : "balance_rosters.csv",
                    "date,club_id,club_name,first_total,second_total,first_hitters,first_pitchers,second_hitters,second_pitchers,first_eligible_hitters,first_eligible_pitchers,second_eligible_hitters,second_eligible_pitchers,contracted,unsigned,injured,military,suspended,foreign,mean_age,annual_payroll_eok,cap_base_eok,cap_with_options_eok,cap_lower_eok,cap_upper_eok,cash_eok,ai_payroll_budget_eok,own_operating_budget_eok");
                _forfeits = Open(folder, forfeitsOnly ? "forfeits.csv" : "balance_forfeits.csv",
                    "date,scope,club_id,club_name,opponent_id,both_failed,lineup_slots,starter_present,engine_available_arms,raw_hitters,raw_pitchers,eligible_hitters,eligible_pitchers," +
                    string.Join(",", BlockNames.Select(n => "hit_" + n).Concat(BlockNames.Select(n => "pitch_" + n))));
                _rivalFinance = Open(folder, "ai_finance.csv",
                    "year,month,club_id,club_name,ticket_eok,merchandise_eok,venue_eok,sponsor_eok,media_eok,revenue_eok,payroll_eok,facilities_eok,marketing_eok,other_eok,expense_eok,operating_net_eok,settlement_bridge_eok,debt_repayment_eok,cash_after_settlement_eok,debt_after_settlement_eok,cash_at_snapshot_eok,debt_at_snapshot_eok,annual_payroll_budget_eok,ticket_price_won");
                if (!forfeitsOnly) _faRows = Open(folder, "balance_fa.csv",
                    "signed_date,contract_season,player_id,name,club_name,years,annual_salary_eok,guaranteed_eok,maximum_eok,maximum_options_eok");
                Active.Add(_league, this);
            }
            catch { Dispose(); throw; }
        }

        internal void RebindAfterCheckpoint(GameSession restored)
        {
            if (!_forfeitsOnly) throw new InvalidOperationException("Full balance report cannot rebind player identities.");
            Active.Remove(_league);
            _league = restored.League;
            _clubName = restored.ClubName;
            Active.Add(_league, this);
        }

        private StreamWriter Open(string folder, string name, string header)
        {
            var writer = new StreamWriter(Path.Combine(folder, name), false, new UTF8Encoding(true));
            _writers.Add(writer); writer.WriteLine(header);
            return writer;
        }
        private static string Cell(object x)
        {
            if (x == null) return "";
            if (x is double d && (double.IsNaN(d) || double.IsInfinity(d))) return "";
            if (x is float f && (float.IsNaN(f) || float.IsInfinity(f))) return "";
            string s = x is DateTime date ? date.ToString("yyyy-MM-dd", Inv) :
                x is bool b ? (b ? "1" : "0") :
                x is double dd ? dd.ToString("0.######", Inv) :
                x is float ff ? ff.ToString("0.######", Inv) :
                x is IFormattable formattable ? formattable.ToString(null, Inv) : x.ToString();
            return s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        private static void Row(StreamWriter w, params object[] cells) => w.WriteLine(string.Join(",", cells.Select(Cell)));
        private int Id(PlayerData p)
        {
            if (!_ids.TryGetValue(p, out int id)) _ids.Add(p, id = ++_nextId);
            return id;
        }
        private void Observe(PlayerData p)
        {
            if (!_forfeitsOnly && p != null && !_observedAge.ContainsKey(p)) { _observedAge.Add(p, p.Age); Id(p); }
        }
        private static double? Div(double n, double d) => d > 0 ? n / d : (double?)null;
        // Linear interpolation; blank samples rather than fabricated zeroes.
        private static double? Percentile(IEnumerable<double> source, double fraction)
        {
            var xs = source.Where(x => !double.IsNaN(x) && !double.IsInfinity(x)).OrderBy(x => x).ToArray();
            if (xs.Length == 0) return null;
            double pos = (xs.Length - 1) * fraction;
            int i = (int)pos;
            return xs[i] + (xs[Math.Min(i + 1, xs.Length - 1)] - xs[i]) * (pos - i);
        }
        private static double? Pearson(List<(double X, double Y)> pairs)
        {
            if (pairs.Count < 2) return null;
            double mx = pairs.Average(p => p.X), my = pairs.Average(p => p.Y);
            double xx = 0, yy = 0, xy = 0;
            foreach (var p in pairs) { double x = p.X - mx, y = p.Y - my; xx += x*x; yy += y*y; xy += x*y; }
            return xx > 0 && yy > 0 ? xy / Math.Sqrt(xx * yy) : (double?)null;
        }
        private static int PaidMonths(int mask)
        {
            int n = 0;
            for (int i = 0; i < 12; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }

        // Match the eligibility checks in LeagueSimulation.Available. For monthly
        // snapshots playedToday is null; in a failed game it is the real engine state.
        private static int Block(PlayerData p, LeagueSimulation league, DateTime date, Func<PlayerData, bool> playedToday)
        {
            if (p.Retired) return 0;
            if (MilitaryRules.IsServing(p, date)) return 1;
            if (PlayerLifeEvents.IsSuspended(p, date)) return 2;
            if (p.DraftEntrySeason > date.Year) return 3;
            if (p.ContractYears <= 0) return 4;
            if (league.Injuries != null && league.Injuries.IsUnavailable(p, date)) return 5;
            if (playedToday != null && playedToday(p)) return 6;
            return -1;
        }
        internal static void Forfeit(LeagueSimulation league, BallGame game, int awaySlots, bool awayStarter, int awayArms,
            int homeSlots, bool homeStarter, int homeArms, Func<PlayerData, bool> playedToday)
        {
            if (!Active.TryGetValue(league, out var report)) return;
            bool af = awaySlots != 9 || !awayStarter, hf = homeSlots != 9 || !homeStarter;
            if (af) report.Failed(game, game.Away, game.Home, af && hf, awaySlots, awayStarter, awayArms, playedToday);
            if (hf) report.Failed(game, game.Home, game.Away, af && hf, homeSlots, homeStarter, homeArms, playedToday);
        }
        private void Failed(BallGame game, LeagueClub club, LeagueClub opponent, bool both, int slots, bool starter,
            int arms, Func<PlayerData, bool> playedToday)
        {
            string scope = game.IsFutures ? "futures" : game.PostseasonStage == -1 ? "regular" : "postseason";
            var raw = (game.IsFutures ? club.Roster.SecondTeam.AsEnumerable() : RosterManagement.Players(club.Roster)).Distinct().ToList();
            int[] hitBlocks = new int[BlockNames.Length], pitchBlocks = new int[BlockNames.Length];
            int hits = 0, pitches = 0;
            foreach (var p in raw)
            {
                Observe(p);
                int block = Block(p, _league, game.Date, playedToday);
                if (block < 0) { if (p.IsPitcher) pitches++; else hits++; }
                else if (p.IsPitcher) pitchBlocks[block]++;
                else hitBlocks[block]++;
            }
            var key = (game.Date.Year, club.Id, scope);
            _failedSides.TryGetValue(key, out int previous); _failedSides[key] = previous + 1;
            var cells = new List<object> { game.Date, scope, club.Id, club.Name(_clubName), opponent.Id, both, slots, starter, arms,
                raw.Count(p => !p.IsPitcher), raw.Count(p => p.IsPitcher), hits, pitches };
            cells.AddRange(hitBlocks.Cast<object>()); cells.AddRange(pitchBlocks.Cast<object>());
            Row(_forfeits, cells.ToArray());
        }
        private string _clubName = "";
        private int Failures(int year, int club, string scope) => _failedSides.TryGetValue((year, club, scope), out int n) ? n : 0;

        public void SnapshotRoster(GameSession s, DateTime date)
        {
            _clubName = s.ClubName;
            var band = s.Finance.GetDomesticCapBand(date.Year);
            foreach (var team in s.League.Clubs.Skip(1))
            {
                var report = s.Rivals.Latest(team.Id);
                if (report == null) continue;
                int key = report.Year * 12 + report.Month;
                if (_lastRivalFinanceMonth.TryGetValue(team.Id, out int last) && key <= last) continue;
                _lastRivalFinanceMonth[team.Id] = key;
                Row(_rivalFinance, report.Year, report.Month, team.Id, team.Name(s.ClubName),
                    report.DetailTicketEok, report.DetailMerchandiseEok, report.DetailVenueEok, report.DetailSponsorEok,
                    report.DetailMediaEok, report.RevenueEok, report.PayrollEok, report.DetailFacilityEok, report.DetailMarketingEok,
                    report.DetailOtherEok, report.PayrollEok + report.OtherExpenseEok, report.NetEok, report.DetailRecoveryFundingEok,
                    report.DetailDebtRepaymentEok, report.CashAfterEok, report.DetailDebtAfterEok, team.Rival.CashEok,
                    team.Rival.RecoveryDebtEok, team.Rival.PayrollBudgetEok, s.Business.Clubs[team.Id].TicketPriceWon);
            }
            foreach (var club in s.League.Clubs)
            {
                var r = club.Roster;
                var first = r.FirstTeam.Distinct().ToList(); var second = r.SecondTeam.Distinct().ToList();
                var all = first.Concat(second).Distinct().ToList();
                foreach (var p in all) Observe(p);
                int Elig(List<PlayerData> roster, bool arm) => roster.Count(p => p.IsPitcher == arm && Block(p, _league, date, null) < 0);
                Row(_rosterRows, date, club.Id, club.Name(s.ClubName), first.Count, second.Count,
                    first.Count(p => !p.IsPitcher), first.Count(p => p.IsPitcher), second.Count(p => !p.IsPitcher), second.Count(p => p.IsPitcher),
                    Elig(first, false), Elig(first, true), Elig(second, false), Elig(second, true),
                    all.Count(p => p.ContractYears > 0), all.Count(p => p.ContractYears <= 0),
                    all.Count(p => _league.Injuries != null && _league.Injuries.IsUnavailable(p, date)),
                    all.Count(p => MilitaryRules.IsServing(p, date)), all.Count(p => PlayerLifeEvents.IsSuspended(p, date)),
                    all.Count(p => p.IsForeignPlayer), all.Count == 0 ? (double?)null : all.Average(p => p.Age),
                    s.Finance.GetAnnualPlayerPayroll(r), s.Finance.GetDomesticCapPayroll(r, date.Year),
                    s.Finance.GetDomesticCapPayroll(r, date.Year, true), band.LowerEok, band.UpperEok,
                    club.Id == 0 ? s.Finance.CashEok : club.Rival.CashEok, club.Rival?.PayrollBudgetEok,
                    club.Id == 0 ? (float?)s.Finance.AnnualOperatingBudgetEok : null);
            }
            Flush();
        }

        private sealed class SalarySample
        {
            public PlayerData Player;
            public double Rate, Paid;
            public double? Change, PriorWar, War;
            public float MajorWorkload, FarmWorkload;
        }
        private static int QualPA(LeagueSeason season) => (int)Math.Ceiling((season.IsFutures ? FuturesLeague.GamesPerTeam : LeagueSeason.GamesPerTeam) * 3.1);
        private static int QualOuts(LeagueSeason season) => (season.IsFutures ? FuturesLeague.GamesPerTeam : LeagueSeason.GamesPerTeam) * 3;

        private (BattingLine Bat, PitchingLine Arm, int Forfeits) WriteLeague(LeagueSeason season, LeagueWarModel war)
        {
            var records = season.Players.Values.ToList();
            var bat = new BattingLine(); var arm = new PitchingLine();
            foreach (var r in records) { bat.Add(r.Batting); arm.Add(r.Pitching); }
            int played = season.Schedule.Count(g => g.Played), forfeits = season.Schedule.Count(g => g.Played && g.Forfeit);
            int competitive = played - forfeits, teams = competitive * 2;
            int runs = season.Schedule.Where(g => g.Played && !g.Forfeit).Sum(g => g.HomeRuns + g.AwayRuns);
            int pa = QualPA(season), outs = QualOuts(season);
            var hitters = records.Where(r => r.Batting.PA >= pa).ToList();
            var pitchers = records.Where(r => r.Pitching.Outs >= outs).ToList();
            var avgs = hitters.Select(r => (double)r.Batting.AVG);
            var ops = hitters.Select(r => (double)r.Batting.OPS);
            var eras = pitchers.Select(r => (double)r.Pitching.ERA);
            Row(_leagueRows, season.Year, season.IsFutures ? "futures" : "regular", season.Schedule.Count, played, forfeits, competitive, teams,
                Div(runs, teams), Div(bat.HR, teams), bat.PA, bat.AB, bat.H, bat.HR, bat.BB, bat.HBP, bat.K, bat.SB, bat.CS,
                bat.AB > 0 ? (double?)bat.AVG : null, bat.PA > 0 ? (double?)bat.OBP : null, bat.AB > 0 ? (double?)bat.SLG : null,
                bat.PA > 0 ? (double?)bat.OPS : null, Div(bat.H - bat.HR, LeagueAnalytics.BallsInPlay(bat)),
                Div(bat.K * 100d, bat.PA), Div(bat.BB * 100d, bat.PA), arm.Outs, arm.ER,
                arm.Outs > 0 ? (double?)arm.ERA : null, arm.Outs > 0 ? (double?)arm.WHIP : null,
                Div(arm.K * 27d, arm.Outs), Div(arm.BB * 27d, arm.Outs), Div(arm.HR * 27d, arm.Outs),
                pa, outs, hitters.Count, pitchers.Count, Percentile(avgs, .1), Percentile(avgs, .5), Percentile(avgs, .9),
                Percentile(ops, .1), Percentile(ops, .5), Percentile(ops, .9), Percentile(ops, 1),
                Percentile(eras, .1), Percentile(eras, .5), Percentile(eras, .9), Percentile(eras, 0),
                records.Sum(r => war.War(r)), records.Sum(r => war.BattingWar(r)), records.Sum(r => war.PitchingWar(r)),
                Percentile(records.Select(r => (double)war.War(r)), 1));
            return (bat, arm, forfeits);
        }

        public string RecordSeason(GameSession s, int year, DateTime reportDate)
        {
            var regular = s.League.Seasons.Single(y => y.Year == year);
            var futures = s.League.Futures.ForYear(year);
            if (futures == null || !regular.Complete || !futures.Complete)
                throw new InvalidDataException("밸런스 연간 보고서: 완료 시즌 기록이 없습니다.");
            var analytics = new LeagueAnalytics(regular);
            var model = new LeagueWarModel(regular, analytics);
            var farmModel = new LeagueWarModel(futures);
            var majors = WriteLeague(regular, model); var minors = WriteLeague(futures, farmModel);
            // Include non-playing but paid roster members and players released midyear.
            var players = _observedAge.Keys.Concat(regular.Players.Keys).Concat(futures.Players.Keys)
                .Concat(futures.SangmuPlayers == null ? Enumerable.Empty<PlayerData>() : futures.SangmuPlayers.Keys.AsEnumerable())
                .Concat(s.Career.Retirements.Where(r => r.Date.Year == year).Select(r => r.Player))
                .Concat(s.FreeAgents.History.Where(r => r.Date.Year == year).Select(r => r.Player))
                .Concat(s.Rivals.Moves.Where(r => r.Date.Year == year).SelectMany(r => new[] { r.Player, r.OtherPlayer }))
                .Where(p => p != null).Distinct().ToList();
            var samples = new List<SalarySample>();
            var thisWar = new Dictionary<PlayerData, float>();
            double salaryIndex = LeagueEconomy.SalaryIndex(year);
            foreach (var p in players)
            {
                var r = regular.Record(p); var f = futures.Record(p); var sangmu = futures.SangmuPlayers == null ? null : futures.SangmuRecord(p);
                var pay = p.CareerPayYears?.FirstOrDefault(x => x.Year == year);
                var prior = p.CareerPayYears?.FirstOrDefault(x => x.Year == year - 1);
                bool seen = _observedAge.TryGetValue(p, out int age);
                var deals = p.CareerFADeals?.Where(x => x.Signed.Year == year).ToList();
                if (r == null && f == null && sangmu == null && pay == null && !seen && (deals == null || deals.Count == 0)) continue;
                if (r != null && r.FirstAge > 0) age = r.FirstAge;
                else if (f != null && f.FirstAge > 0) age = f.FirstAge;
                else if (!seen) age = p.Age;
                double? rate = pay != null && pay.AnnualSalaryEok > 0 ? (double?)pay.AnnualSalaryEok : null;
                double? previous = prior != null && prior.AnnualSalaryEok > 0 ? (double?)prior.AnnualSalaryEok : null;
                double? change = rate.HasValue && previous.HasValue ? (rate.Value / previous.Value - 1d) * 100d : (double?)null;
                double? lastWar = _previousWar.TryGetValue(p, out float pw) ? pw : (double?)null;
                var b = r?.Batting; var a = r?.Pitching;
                float totalWar = r == null ? 0f : model.War(r);
                // A season with no first-team record has no recorded WAR; report
                // zero for the salary comparison, and preserve PA/outs as zero.
                thisWar[p] = totalWar;
                if (rate.HasValue) samples.Add(new SalarySample { Player = p, Rate = rate.Value, Paid = pay.PaidSalaryEok,
                    Change = change, PriorWar = lastWar, War = totalWar,
                    MajorWorkload = SalaryNegotiationData.MajorWorkload(p, r),
                    FarmWorkload = SalaryNegotiationData.FarmWorkload(p, f) });
                Row(_playerRows, year, Id(p), p.Name, p.IsPitcher, p.IsForeignPlayer, age, p.PrimaryPosition, p.DraftEntrySeason,
                    p.Retired, r?.LastClubId, f?.LastClubId, rate, pay?.PaidSalaryEok, pay == null ? (int?)null : PaidMonths(pay.PaidMonthMask),
                    previous, change, salaryIndex, rate.HasValue ? Div(rate.Value, salaryIndex) : null, lastWar,
                    r?.BattingGames ?? 0, r?.PitchingGames ?? 0, b?.PA ?? 0, b?.AB ?? 0, b?.H ?? 0, b?.HR ?? 0, b?.R ?? 0, b?.RBI ?? 0,
                    b?.BB ?? 0, b?.K ?? 0, b?.SB ?? 0, b?.CS ?? 0, b != null && b.AB > 0 ? (double?)b.AVG : null,
                    b != null && b.PA > 0 ? (double?)b.OBP : null, b != null && b.AB > 0 ? (double?)b.SLG : null,
                    b != null && b.PA > 0 ? (double?)b.OPS : null, b != null && b.PA > 0 ? (int?)analytics.WrcPlus(b) : null,
                    a?.Outs ?? 0, a?.Starts ?? 0, a?.W ?? 0, a?.L ?? 0, a?.K ?? 0, a?.BB ?? 0, a?.HR ?? 0, a?.ER ?? 0,
                    a?.Saves ?? 0, a?.Holds ?? 0, a != null && a.Outs > 0 ? (double?)a.ERA : null,
                    a != null && a.Outs > 0 ? (double?)a.WHIP : null, a != null && a.Outs > 0 ? (double?)analytics.Fip(a) : null,
                    a != null && a.Outs > 0 ? (double?)analytics.EraMinus(a) : null,
                    b != null && b.PA >= QualPA(regular), a != null && a.Outs >= QualOuts(regular),
                    totalWar, r == null ? 0f : model.BattingWar(r), r == null ? 0f : model.PitchingWar(r),
                    f?.Batting.PA ?? 0, f?.Pitching.Outs ?? 0, f == null ? 0f : farmModel.War(f), sangmu?.Batting.PA ?? 0, sangmu?.Pitching.Outs ?? 0);
                if (deals != null)
                    foreach (var deal in deals)
                        Row(_faRows, deal.Signed, deal.Season, Id(p), p.Name, deal.ClubName, deal.Years, deal.SalaryEok,
                            deal.GuaranteedEok, deal.MaximumEok, Math.Max(0f, deal.MaximumEok - deal.GuaranteedEok));
            }
            WriteSalary(year, "all", samples);
            WriteSalary(year, "domestic", samples.Where(x => !x.Player.IsForeignPlayer).ToList());
            WriteSalary(year, "domestic_hitters", samples.Where(x => !x.Player.IsForeignPlayer && !x.Player.IsPitcher).ToList());
            WriteSalary(year, "domestic_pitchers", samples.Where(x => !x.Player.IsForeignPlayer && x.Player.IsPitcher).ToList());
            WriteSalary(year, "foreign", samples.Where(x => x.Player.IsForeignPlayer).ToList());
            WriteClubs(s, regular, year, reportDate);
            _previousWar = thisWar;
            _observedAge.Clear();
            foreach (var key in _failedSides.Keys.Where(k => k.Year <= year).ToList()) _failedSides.Remove(key);
            Flush();
            double? medianPay = Percentile(samples.Where(x => !x.Player.IsForeignPlayer).Select(x => x.Rate), .5);
            return "1군 AVG " + majors.Bat.AVG.ToString("0.000", Inv) + " / ERA " + majors.Arm.ERA.ToString("0.00", Inv) +
                " / 국내 연봉 중앙값 " + (medianPay?.ToString("0.00", Inv) ?? "-") + "억 / 몰수 " + majors.Forfeits + "+" + minors.Forfeits + "경기";
        }

        private void WriteSalary(int year, string group, List<SalarySample> xs)
        {
            var rates = xs.Select(x => x.Rate);
            var changes = xs.Where(x => x.Change.HasValue).Select(x => x.Change.Value).ToList();
            var salaryWar = xs.Where(x => x.War.HasValue).Select(x => (x.Rate, x.War.Value)).ToList();
            var priorRaise = xs.Where(x => x.PriorWar.HasValue && x.Change.HasValue).Select(x => (x.PriorWar.Value, x.Change.Value)).ToList();
            double index = LeagueEconomy.SalaryIndex(year);
            double min = LeagueEconomy.MinimumDomesticSalary(year);
            var majors = xs.Where(x => x.MajorWorkload >= .65f).ToList();
            var farm = xs.Where(x => x.MajorWorkload < .65f && x.FarmWorkload >= .5f).ToList();
            var other = xs.Where(x => x.MajorWorkload < .65f && x.FarmWorkload < .5f).ToList();
            var domestic = xs.Where(x => !x.Player.IsForeignPlayer).ToList();
            Row(_salaryRows, year, group, xs.Count, xs.Count > 0 ? (double?)xs.Average(x => x.Rate) : null,
                Percentile(rates, .5), Percentile(rates, .9), Percentile(rates, .99), Percentile(rates, 1), xs.Sum(x => x.Paid),
                changes.Count, Percentile(changes, .5), Percentile(changes, .9), changes.Count(x => x > 50d), changes.Count(x => x < -20d),
                salaryWar.Count, Pearson(salaryWar), priorRaise.Count, Pearson(priorRaise),
                Percentile(rates.Select(x => x / index), .5),
                majors.Count, Percentile(majors.Select(x => x.Rate / index), .5),
                farm.Count, Percentile(farm.Select(x => x.Rate / index), .5),
                other.Count, Percentile(other.Select(x => x.Rate / index), .5),
                Div(domestic.Count(x => x.Rate <= min + .001d), domestic.Count));
        }
        private void WriteClubs(GameSession s, LeagueSeason regular, int year, DateTime date)
        {
            var band = s.Finance.GetDomesticCapBand(year);
            var ownMonths = s.Finance.Reports.Where(r => r.Year == year).ToList();
            var rivalMonths = s.Rivals.Reports.Where(r => r.Year == year).ToLookup(r => r.ClubId);
            var ranks = regular.FinalSeasonOrder();
            foreach (var club in s.League.Clubs)
            {
                var r = club.Roster; var st = regular.Standings[club.Id]; var months = rivalMonths[club.Id].ToList();
                bool own = club.Id == 0;
                bool settled = r.DomesticCapSettledSeason == year;
                double? cap = settled ? (double?)r.DomesticCapSettledEok : null;
                var fan = s.Business.Clubs[club.Id];
                var attendance = s.Business.YearTotals(year,club.Id);
                var facilities = s.Facilities;
                int seats = own ? facilities.StadiumCapacityAt(date) : facilities.RivalStadiumCapacity(club.Id,fan.Capacity,date);
                float capital = own ? facilities.YearCapitalSpent(year) :
                    facilities.Management.Rivals.FirstOrDefault(x=>x.ClubId==club.Id)?.Projects.Where(p=>p.Start.Year==year).Sum(p=>p.CostEok) ?? 0f;
                if(!own)capital+=facilities.StadiumBusiness.CapitalSpent(year,clubId:club.Id);
                var support=facilities.SupportAt(date,club.Id);
                Row(_clubRows, year, date, club.Id, club.Name(s.ClubName), st.Wins, st.Losses, st.Ties, st.Runs, st.RunsAllowed,
                    ranks.FindIndex(x => x.Club.Id == club.Id) + 1, regular.Postseason?.Champion?.Id == club.Id, regular.Postseason?.RunnerUp?.Id == club.Id,
                    Failures(year, club.Id, "regular"), Failures(year, club.Id, "futures"), Failures(year, club.Id, "postseason"),
                    own ? ownMonths.Count : months.Count,
                    own ? ownMonths.Sum(m => m.PlayerPayrollExpenseEok) : months.Sum(m => m.PayrollEok),
                    own ? ownMonths.Sum(m => m.TotalRevenueEok) : months.Sum(m => m.RevenueEok),
                    own ? ownMonths.Sum(m => m.NetIncomeEok) : months.Sum(m => m.NetEok), own ? s.Finance.CashEok : club.Rival.CashEok,
                    band.LowerEok, band.UpperEok, cap, cap.HasValue ? Math.Max(0d, band.LowerEok - cap.Value) : (double?)null,
                    cap.HasValue ? Math.Max(0d, cap.Value - band.UpperEok) : (double?)null,
                    r.DomesticCapPenaltySeason == year ? (float?)r.DomesticCapPenaltyEok : null,
                    _floorDistributions.TryGetValue((year, club.Id), out var distribution) ? (float?)distribution : null,
                    fan.FanCount,fan.Popularity,fan.Loyalty,fan.Community.OwnerTrust,
                    fan.Community.Core,fan.Community.Regular,fan.Community.Light,attendance.Attendance,attendance.Occupancy,seats,
                    facilities.Definitions.Average(d=>facilities.LevelAt(d.Kind,date,club.Id)),
                    facilities.Definitions.Average(d=>facilities.ConditionAt(d.Kind,date,club.Id)),capital,
                    attendance.VenueRevenueEok,attendance.VenueServiceExpenseEok,
                    StadiumBusinessData.Definitions.Sum(d=>facilities.StadiumBusiness.LevelAt(d.Kind,date,club.Id)),
                    facilities.StadiumBusiness.MemorialCount(club.Id),
                    attendance.VenueThemeParkEok,attendance.VenueMallEok,attendance.VenueHotelEok,attendance.VenueResortEok,
                    StadiumBusinessData.Definitions.Count(d=>facilities.StadiumBusiness.LevelAt(d.Kind,date,club.Id)>0),
                    support.InjuryReduction,support.RehabSpeed,support.FarmGrowth,support.MentorSpeed,support.DisciplineReduction,support.Preparation);
                _floorDistributions.Remove((year, club.Id));
            }
        }

        public void Flush() { foreach (var writer in _writers) writer.Flush(); }
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true; Active.Remove(_league);
            foreach (var writer in _writers)
                try { writer.Dispose(); } catch (Exception ex) { UnityEngine.Debug.LogWarning(ex.Message); }
            _writers.Clear();
        }
    }
}
#endif


