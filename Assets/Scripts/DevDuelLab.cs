#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace BaseballDynasty
{
    // Pure DEV configuration, never serialized into a live GameSession.
    public sealed class DevDuelPlayerSpec
    {
        public string Position, Slot;
        public int One = 70, Two = 70, Three = 70, Four = 70, FieldingGrade = 5;
        public bool Pitcher => Position == "SP" || Position == "RP" || Position == "CP";
        public float Average => (One + Two + Three + Four) / 4f;
        public void Set(int a, int b, int c, int d, int grade)
        {
            One = Rating(a); Two = Rating(b); Three = Rating(c); Four = Rating(d);
            FieldingGrade = Math.Max(1, Math.Min(6, grade));
        }
        private static int Rating(int x) => Math.Max(1, Math.Min(99, x));
        internal DevDuelPlayerSpec Copy()
        {
            var spec = new DevDuelPlayerSpec { Position = Position, Slot = Slot };
            spec.Set(One, Two, Three, Four, FieldingGrade);
            return spec;
        }
    }

    public sealed class DevDuelRoster
    {
        // 13 hitters, 13 pitchers; matching slots on A and B carry identical
        // identity/handedness so scouting error and optional form are symmetric.
        private static readonly string[] Positions = {
            "C","1B","2B","3B","SS","LF","CF","RF","DH","C","SS","CF","1B",
            "SP","SP","SP","SP","SP","RP","RP","RP","RP","RP","RP","RP","CP"
        };
        public readonly List<DevDuelPlayerSpec> Players = new();
        public DevDuelRoster()
        {
            var counts = new Dictionary<string, int>();
            foreach (string position in Positions)
            {
                int number = counts.TryGetValue(position, out int count) ? count + 1 : 1;
                counts[position] = number;
                Players.Add(new DevDuelPlayerSpec { Position = position, Slot = position + "-" + number });
            }
        }
        public void SetGroup(bool pitchers, int a, int b, int c, int d, int grade = 5)
        {
            foreach (var p in Players.Where(x => x.Pitcher == pitchers)) p.Set(a,b,c,d,grade);
        }
        public void Uniform(int rating, int grade = 5)
        {
            SetGroup(false,rating,rating,rating,rating,grade);
            SetGroup(true,rating,rating,rating,rating,grade);
        }
        public void Mixed()
        {
            // Spread ability through each group, not just the starting lineup.
            int[] ratings = { 55,60,65,70,75,80,85 };
            int hit = 0, arm = 0;
            foreach (var p in Players)
            {
                int rating = ratings[(p.Pitcher ? arm++ : hit++) % ratings.Length];
                p.Set(rating,rating,rating,rating,5);
            }
        }
        internal DevDuelRoster Copy()
        {
            var result = new DevDuelRoster();
            result.Players.Clear();
            result.Players.AddRange(Players.Select(p => p.Copy()));
            return result;
        }
        internal RosterData Build()
        {
            var roster = new RosterData();
            for (int i = 0; i < Players.Count; i++)
            {
                var spec = Players[i];
                var player = new PlayerData
                {
                    // Same slot name in both clubs: result CSV separately records the team.
                    Name = spec.Slot, JerseyNumber = i + 1, PrimaryPosition = spec.Position,
                    Age = 27, Type = spec.Pitcher ? PlayerType.Pitcher : PlayerType.Batter,
                    ContractYears = 1, SalaryEok = 1f, Nationality = "한국",
                    ThrowHand = "우", BatSide = spec.Pitcher ? "우" : (i % 2 == 0 ? "좌" : "우"),
                    MilitaryState = MilitaryDuty.Completed, DraftEntrySeason = 0,
                    Contact = spec.Pitcher ? 70 : spec.One, Power = spec.Pitcher ? 70 : spec.Two,
                    Discipline = spec.Pitcher ? 70 : spec.Three, Athleticism = spec.Pitcher ? 70 : spec.Four,
                    Stuff = spec.Pitcher ? spec.One : 70, Control = spec.Pitcher ? spec.Two : 70,
                    Velocity = spec.Pitcher ? spec.Three : 70, Stamina = spec.Pitcher ? spec.Four : 70,
                    Durability = 70, Recovery = 70, Professionalism = 70, Growth = 70,
                    Consistency = 70, Clutch = 70, Teamwork = 64, Adaptability = 70,
                    Mental = 100, TrainingFatigue = 0f,
                    Psychology = new PlayerPsychology { Personality = PlayerPersonality.Calm, Morale = 63f, ManagerTrust = 62f }
                };
                if (!spec.Pitcher && spec.Position != "DH")
                    player.PositionSkills.Add(spec.Position + " " + FieldingAptitude.Label(spec.FieldingGrade));
                roster.FirstTeam.Add(player);
            }
            return roster;
        }
    }

    public sealed class DevDuelConfig
    {
        public int Games = 1000, Seed = 20270325;
        public bool CarryFatigue, UseForm;
        public readonly DevDuelRoster A = new(), B = new();
        public void Preset(int preset)
        {
            A.Uniform(70); B.Uniform(70);
            switch (preset)
            {
                case 1: A.Uniform(80); break;
                case 2: A.SetGroup(false,90,90,90,90); B.SetGroup(true,90,90,90,90); break;
                case 3: A.Mixed(); break;
                case 4: A.Uniform(99); B.Uniform(40); break;
                case 5: A.SetGroup(false,70,70,70,70,6); B.SetGroup(false,70,70,70,70,3); break;
            }
        }
        internal DevDuelConfig Copy()
        {
            if (Games < 1 || Games > 10000) throw new ArgumentOutOfRangeException(nameof(Games), "경기 수는 1~10,000입니다.");
            var config = new DevDuelConfig { Games = Games, Seed = Seed, CarryFatigue = CarryFatigue, UseForm = UseForm };
            config.A.Players.Clear(); config.A.Players.AddRange(A.Copy().Players);
            config.B.Players.Clear(); config.B.Players.AddRange(B.Copy().Players);
            return config;
        }
    }

    // No GameSession, TradeMarket, schedule, economy, aging, player supply,
    // news or disk saves. Reuse the *same* first-team game simulation.
    public sealed partial class LeagueSimulation
    {
        // SessionGraph reflects even nonserialized instance fields. Keep all
        // experiment-only state in a static weak table so no save layout changes,
        // and live leagues never acquire an experiment context.
        private sealed class DevDuelContext
        {
            public bool UseForm;
            public GameRandom Random;
        }
        private static readonly ConditionalWeakTable<LeagueSimulation, DevDuelContext> DevDuelContexts = new();
        private bool IsDevDuel => Seasons.Count == 0 && DevDuelContexts.TryGetValue(this, out _);

        private LeagueSimulation(DevDuelConfig config)
        {
            DevDuelContexts.Add(this, new DevDuelContext { UseForm = config.UseForm });
            _staff = null;
            Futures = null;
            MatchSupport = null;
            Clubs.Add(new LeagueClub { Id = 0, Roster = config.A.Build() });
            var second = config.B.Build();
            Clubs.Add(new LeagueClub { Id = 1, Roster = second,
                Rival = new TradeClub { Name = "B", Roster = second, Strategy = "균형 운영", Negotiation = 70 } });
        }

        internal static LeagueSimulation CreateDevDuel(DevDuelConfig config) => new LeagueSimulation(config);

        internal BallGame PlayDevDuel(int index, int seed, bool carryFatigue)
        {
            if (!DevDuelContexts.TryGetValue(this, out var context)) throw new InvalidOperationException("실험 전용 엔진이 아닙니다.");
            // Seed each game independently: a changed result in an earlier game
            // cannot shift the random stream of every following comparison game.
            context.Random = new GameRandom(unchecked(seed + index * 1640531527));
            if (!carryFatigue)
            {
                _lastPitch.Clear(); _lastPitches.Clear(); RecentPitchWorkload.Clear();
                // Still keep last-start dates for a real five-man rotation.
            }
            var home = Clubs[index % 2];
            var game = new BallGame { Home = home, Away = Clubs[1 - index % 2],
                Date = new DateTime(2027,3,25).AddDays(index) };
            var manager = new StaffMember { Name = "공통 실험 감독", Style = "균형형", Role = StaffRole.Manager,
                Tactics = 70, PlayerEvaluation = 70 };
            var neutral = new GameEnvironment { ParkName = "중립 실험구장", City = "가상 도시", Dome = true,
                Weather = GameWeather.Clear, TemperatureC = 22f, ParkRuns = 1f, ParkHR = 1f, ParkHits = 1f,
                ParkDoubles = 1f, ParkTriples = 1f, EffectiveRuns = 1f, EffectiveHR = 1f, EffectiveHits = 1f,
                EffectiveDoubles = 1f, EffectiveTriples = 1f, WalkFactor = 1f, FatigueFactor = 1f };
            SimulateWithOverrides(game, 11, neutral, ManagerTactics.ForStaff(manager), ManagerTactics.ForStaff(manager));
            if (game.Forfeit) throw new InvalidOperationException("실험 선수단의 라인업/투수 부족으로 몰수 경기가 발생했습니다.");
            game.Played = true;
            // Keep eligibility/rest bookkeeping, not league statistics or injuries.
            foreach (var b in game.AwayBatters.Concat(game.HomeBatters)) _lastGame[b.Player] = game.Date;
            foreach (var p in game.AwayPitchers.Concat(game.HomePitchers)) _lastGame[p.Player] = game.Date;
            return game;
        }
    }

    public sealed class DevDuelPlayerResult
    {
        public string Slot;
        public DevDuelPlayerSpec Spec;
        public int BattingGames, PitchingGames;
        public readonly BattingLine Batting = new();
        public readonly PitchingLine Pitching = new();
    }

    public sealed class DevDuelTeamResult
    {
        public string Name;
        public int Games, Wins, Losses, Ties, Runs, RunsAllowed, HomeGames, HomeWins, HomeTies, OneRunWins, OneRunLosses;
        public readonly BattingLine Batting = new();
        public readonly PitchingLine Pitching = new();
        public readonly List<DevDuelPlayerResult> Players = new();
        internal readonly Dictionary<PlayerData, DevDuelPlayerResult> ByPlayer = new();
        public double WinRate => Ratio(Wins, Wins + Losses);
        public double RunsPerGame => Ratio(Runs, Games);
        public double AllowedPerGame => Ratio(RunsAllowed, Games);
        public double KPer9 => Ratio(27d * Pitching.K, Pitching.Outs);
        public double BBPer9 => Ratio(27d * Pitching.BB, Pitching.Outs);
        public double HRPer9 => Ratio(27d * Pitching.HR, Pitching.Outs);
        public double FieldConversion => Ratio(Batting.Defense?.Converted ?? 0, Batting.Defense?.Chances ?? 0);
        public static double Ratio(double numerator, double denominator) => denominator > 0 ? numerator / denominator : 0d;

        internal DevDuelTeamResult(string name, DevDuelRoster config, RosterData roster)
        {
            Name = name;
            for (int i = 0; i < roster.FirstTeam.Count; i++)
            {
                var player = roster.FirstTeam[i];
                var result = new DevDuelPlayerResult { Slot = player.Name, Spec = config.Players[i].Copy() };
                Players.Add(result); ByPlayer.Add(player, result);
            }
        }
        internal void Add(BallGame game, bool home)
        {
            int r = home ? game.HomeRuns : game.AwayRuns, ra = home ? game.AwayRuns : game.HomeRuns;
            Games++; Runs += r; RunsAllowed += ra;
            if (r > ra) Wins++; else if (r < ra) Losses++; else Ties++;
            if (home) { HomeGames++; if (r > ra) HomeWins++; if (r == ra) HomeTies++; }
            if (r - ra == 1) OneRunWins++; else if (ra - r == 1) OneRunLosses++;
            foreach (var b in home ? game.HomeBatters : game.AwayBatters)
            {
                Batting.Add(b); var p = ByPlayer[b.Player]; p.Batting.Add(b); p.BattingGames++;
            }
            foreach (var arm in home ? game.HomePitchers : game.AwayPitchers)
            {
                Pitching.Add(arm); var p = ByPlayer[arm.Player]; p.Pitching.Add(arm); p.PitchingGames++;
            }
        }
    }

    // Constant-sized cumulative stats; one game at a time, never retain the
    // full game log or its tactical events in memory. CSV is optional.
    public sealed class DevDuelLab : IDisposable
    {
        private readonly DevDuelConfig _config;
        private readonly LeagueSimulation _engine;
        private readonly Stopwatch _watch = Stopwatch.StartNew();
        private StreamWriter _games;
        public readonly DevDuelTeamResult A, B;
        public string DirectoryName { get; }
        public int RequestedGames => _config.Games;
        public int Seed => _config.Seed;
        public int Played => A.Games;
        public bool Finished { get; private set; }
        public string Status { get; private set; } = "RUNNING";
        public string Error { get; private set; }
        public double Seconds => _watch.Elapsed.TotalSeconds;

        public DevDuelLab(DevDuelConfig config, string directory = null)
        {
            _config = config.Copy();
            _engine = LeagueSimulation.CreateDevDuel(_config);
            A = new DevDuelTeamResult("A",_config.A,_engine.Clubs[0].Roster);
            B = new DevDuelTeamResult("B",_config.B,_engine.Clubs[1].Roster);
            DirectoryName = directory;
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
                try
                {
                    _games = new StreamWriter(Path.Combine(directory,"games.csv"),false,new UTF8Encoding(true));
                    _games.WriteLine("game,home,a_runs,b_runs,a_hits,b_hits,a_hr,b_hr,a_bb,b_bb,a_k,b_k");
                    WriteSettings();
                }
                catch { _games?.Dispose(); _games = null; throw; }
            }
        }

        public void Step()
        {
            if (Finished) return;
            var game = _engine.PlayDevDuel(Played, Seed, _config.CarryFatigue);
            bool aHome = game.Home.Id == 0;
            var ab = aHome ? game.HomeBatters : game.AwayBatters;
            var bb = aHome ? game.AwayBatters : game.HomeBatters;
            A.Add(game,aHome); B.Add(game,!aHome);
            _games?.WriteLine(Row(Played,aHome ? "A" : "B",aHome ? game.HomeRuns : game.AwayRuns,
                aHome ? game.AwayRuns : game.HomeRuns,ab.Sum(x=>x.H),bb.Sum(x=>x.H),ab.Sum(x=>x.HR),bb.Sum(x=>x.HR),
                ab.Sum(x=>x.BB),bb.Sum(x=>x.BB),ab.Sum(x=>x.K),bb.Sum(x=>x.K)));
            if (Played % 100 == 0) _games?.Flush();
            if (Played >= RequestedGames) Finish("COMPLETE");
        }

        public void Finish(string status, Exception error = null)
        {
            if (Finished) return;
            Finished = true; Status = status; Error = error?.Message; _watch.Stop();
            try { _games?.Dispose(); }
            finally { _games = null; }
            if (string.IsNullOrEmpty(DirectoryName)) return;
            WriteResults();
        }

        private static string Cell(object value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        private static string Row(params object[] values) => string.Join(",",values.Select(Cell));
        private static string Num(double value) => value.ToString("0.0000", CultureInfo.InvariantCulture);
        private void WriteSettings()
        {
            File.WriteAllLines(Path.Combine(DirectoryName,"settings.csv"),new[] {
                "key,value",Row("balance_revision",PlateAppearanceModel.BalanceRevision),Row("seed",Seed),Row("requested_games",RequestedGames),
                Row("carry_fatigue",_config.CarryFatigue),Row("use_form",_config.UseForm),
                "fixed_age,27","home_away,alternate","park_factor,1","manager_tactics,70","manager_evaluation,70",
                "between_game_aging,false","injuries,false","special_skills,false","max_innings,11"
            },new UTF8Encoding(true));
        }

        private void WriteResults()
        {
            using (var team = new StreamWriter(Path.Combine(DirectoryName,"teams.csv"),false,new UTF8Encoding(true)))
            {
                team.WriteLine("team,games,wins,losses,ties,win_pct,runs,runs_allowed,runs_per_game,allowed_per_game,home_games,home_wins,home_ties,one_run_wins,one_run_losses,pa,ab,h,2b,3b,hr,bb,hbp,k,sb,cs,avg,obp,slg,ops,pitch_outs,er,era,whip,k9,bb9,hr9,field_chances,field_outs,field_conversion");
                foreach (var t in new[] { A,B })
                {
                    var b = t.Batting; var p = t.Pitching;
                    team.WriteLine(Row(t.Name,t.Games,t.Wins,t.Losses,t.Ties,Num(t.WinRate),t.Runs,t.RunsAllowed,
                        Num(t.RunsPerGame),Num(t.AllowedPerGame),t.HomeGames,t.HomeWins,t.HomeTies,t.OneRunWins,t.OneRunLosses,
                        b.PA,b.AB,b.H,b.Doubles,b.Triples,b.HR,b.BB,b.HBP,b.K,b.SB,b.CS,Num(b.AVG),Num(b.OBP),Num(b.SLG),Num(b.OPS),
                        p.Outs,p.ER,Num(p.ERA),Num(p.WHIP),Num(t.KPer9),Num(t.BBPer9),Num(t.HRPer9),
                        b.Defense?.Chances ?? 0,b.Defense?.Converted ?? 0,Num(t.FieldConversion)));
                }
            }
            using (var player = new StreamWriter(Path.Combine(DirectoryName,"players.csv"),false,new UTF8Encoding(true)))
            {
                player.WriteLine("team,slot,position,contact,power,discipline,athleticism,stuff,control,velocity,stamina,field_grade,batting_games,pitching_games,pa,ab,h,2b,3b,hr,bb,hbp,k,sb,cs,avg,obp,slg,ops,starts,outs,er,pitch_h,pitch_hr,pitch_bb,pitch_k,pitches,era,whip,field_chances,field_outs");
                foreach (var t in new[] { A,B })
                    foreach (var x in t.Players)
                    {
                        var s = x.Spec; var b = x.Batting; var p = x.Pitching;
                        player.WriteLine(Row(t.Name,x.Slot,s.Position,s.Pitcher ? 70 : s.One,s.Pitcher ? 70 : s.Two,
                            s.Pitcher ? 70 : s.Three,s.Pitcher ? 70 : s.Four,s.Pitcher ? s.One : 70,s.Pitcher ? s.Two : 70,
                            s.Pitcher ? s.Three : 70,s.Pitcher ? s.Four : 70,s.Pitcher || s.Position == "DH" ? "-" : FieldingAptitude.Label(s.FieldingGrade),
                            x.BattingGames,x.PitchingGames,b.PA,b.AB,b.H,b.Doubles,b.Triples,b.HR,b.BB,b.HBP,b.K,b.SB,b.CS,
                            Num(b.AVG),Num(b.OBP),Num(b.SLG),Num(b.OPS),p.Starts,p.Outs,p.ER,p.H,p.HR,p.BB,p.K,p.Pitches,Num(p.ERA),Num(p.WHIP),
                            b.Defense?.Chances ?? 0,b.Defense?.Converted ?? 0));
                    }
            }
            File.WriteAllLines(Path.Combine(DirectoryName,"summary.txt"),new[] {
                "status="+Status,"seed="+Seed,"games="+Played+"/"+RequestedGames,"seconds="+Num(Seconds),
                "A="+A.Wins+"-"+A.Losses+"-"+A.Ties+" win_pct="+Num(A.WinRate),
                "B="+B.Wins+"-"+B.Losses+"-"+B.Ties+" win_pct="+Num(B.WinRate),
                "error="+(Error??""),"No WAR/wRC+/ERA+: two-team test has no independent league reference."
            },new UTF8Encoding(true));
        }

        // Smoke tests verify that the actual players never age or learn skills.
        public bool FixedRosterIntact()
        {
            foreach (var team in new[] { A,B })
                foreach (var pair in team.ByPlayer)
                {
                    var p = pair.Key; var s = pair.Value.Spec;
                    if (p.Age != 27 || p.Retired || p.TrainingFatigue != 0f || p.ContractYears != 1 || p.SpecialSkills != default) return false;
                    if (s.Pitcher ? p.Stuff != s.One || p.Control != s.Two || p.Velocity != s.Three || p.Stamina != s.Four :
                        p.Contact != s.One || p.Power != s.Two || p.Discipline != s.Three || p.Athleticism != s.Four) return false;
                    if (!s.Pitcher && s.Position != "DH" && FieldingAptitude.ExplicitGrade(p,s.Position) != s.FieldingGrade) return false;
                }
            return true;
        }
        public void Dispose()
        {
            if (!Finished) Finish("CANCELLED");
            _games?.Dispose(); _games = null;
        }
    }
}
#endif

