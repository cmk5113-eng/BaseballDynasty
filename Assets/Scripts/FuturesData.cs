using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // 10개 가상 구단을 2개 권역으로 편성한다. 실제 2026 KBO의 12개 팀과 다른 게임용 일정.
    public sealed class FuturesLeague
    {
        public const int GamesPerTeam = 110;
        private const int ScheduleDays = 130;
        // Not a runtime club index: only used by isolated Sangmu career splits.
        public const int SangmuClubId = -2;
        private DateTime _lastSangmuDay;
        private static readonly int[] North = { 0, 3, 6, 8, 9 };
        private static readonly int[] South = { 1, 2, 4, 5, 7 };
        public static int Division(int originalIndex) => North.Contains(originalIndex) ? 0 : 1;
        public static int Division(LeagueClub club) => Division(club.OriginalIndex >= 0 ? club.OriginalIndex : club.Id);
        public static string DivisionName(int division) => division == 0 ? "북부" : "남부";
        public readonly List<LeagueSeason> Seasons = new();
        public LeagueSeason Current => Seasons[Seasons.Count - 1];
        private readonly IReadOnlyList<LeagueClub> _clubs;
        private sealed class Appearance
        {
            public DateTime Date;
            public BattingLine Bat;
            public PitchingLine Pitch;
        }
        private readonly Dictionary<PlayerData, List<Appearance>> _appearances = new();
        public FuturesLeague(IReadOnlyList<LeagueClub> clubs, int year)
        {
            _clubs = clubs; StartSeason(year);
        }
        public void StartSeason(int year)
        {
            if (Seasons.Count > 0 && Current.Year >= year) return;
            Seasons.Add(new LeagueSeason(year, _clubs, null, true));
            _appearances.Clear();
        }
        public LeagueSeason ForYear(int year) => Seasons.FirstOrDefault(s => s.Year == year);

        internal static List<BallGame> BuildSchedule(int year, IReadOnlyList<LeagueClub> clubs)
        {
            // 동일 권역 20차전, 교류전 6차전. 각각 홈/원정 절반.
            const int daysNeeded = ScheduleDays;
            var eligible = new List<DateTime>();
            for (DateTime d = new DateTime(year, 3, 20); d <= new DateTime(year, 9, 20); d = d.AddDays(1))
                if (d.DayOfWeek != DayOfWeek.Tuesday) eligible.Add(d);
            if (eligible.Count < daysNeeded) throw new InvalidOperationException("퓨처스 경기 가능일 부족");
            var dates = Enumerable.Range(0, daysNeeded).Select(i => eligible[i * (eligible.Count - 1) / (daysNeeded - 1)]).ToList();
            List<List<(int A, int B)>> Rounds(int[] ids)
            {
                var wheel = ids.Concat(new[] { -1 }).ToList(); // 5팀 중 한 팀은 휴식
                var rounds = new List<List<(int A, int B)>>();
                for (int r = 0; r < 5; r++)
                {
                    var pairs = new List<(int A, int B)>();
                    for (int i = 0; i < 3; i++)
                        if (wheel[i] >= 0 && wheel[5 - i] >= 0) pairs.Add((wheel[i], wheel[5 - i]));
                    rounds.Add(pairs);
                    int last = wheel[5]; wheel.RemoveAt(5); wheel.Insert(1, last);
                }
                return rounds;
            }
            // Translate permanent divisions to the current runtime slots.
            int[] north = clubs.Where(c => Division(c) == 0).OrderBy(c => c.OriginalIndex >= 0 ? c.OriginalIndex : c.Id).Select(c => c.Id).ToArray();
            int[] south = clubs.Where(c => Division(c) == 1).OrderBy(c => c.OriginalIndex >= 0 ? c.OriginalIndex : c.Id).Select(c => c.Id).ToArray();
            var n = Rounds(north); var s = Rounds(south);
            int dayIndex = 0;
            var games = new List<BallGame>(GamesPerTeam * 5);
            void Add(int a, int b, bool aHome, DateTime date)
            {
                games.Add(new BallGame { Date = date, IsFutures = true, Home = clubs[aHome ? a : b], Away = clubs[aHome ? b : a] });
            }
            void Interleague(int cycle)
            {
                for (int round = 0; round < 5; round++)
                    for (int repeat = 0; repeat < 3; repeat++)
                    {
                        DateTime date = dates[dayIndex++];
                        for (int i = 0; i < 5; i++)
                            Add(north[i], south[(i + round) % 5], (i + round + cycle) % 2 == 0, date);
                    }
            }
            for (int cycle = 0; cycle < 10; cycle++)
            {
                if (cycle == 3 || cycle == 7) Interleague(cycle == 3 ? 0 : 1);
                for (int round = 0; round < 5; round++)
                    for (int repeat = 0; repeat < 2; repeat++)
                    {
                        DateTime date = dates[dayIndex++];
                        int i = 0;
                        foreach (var pair in n[round].Concat(s[round]))
                            Add(pair.A, pair.B, (round + i++ + cycle) % 2 == 0, date);
                    }
            }
            return games;
        }

        private void AddAppearance(PlayerData p, Appearance value)
        {
            if (!_appearances.TryGetValue(p, out var list)) { list = new List<Appearance>(); _appearances.Add(p, list); }
            list.Add(value);
        }
        public void ApplyResult(BallGame game)
        {
            if (game.Played) return;
            Current.ApplyResult(game);
            if (game.Forfeit) return;
            foreach (var line in game.AwayBatters.Concat(game.HomeBatters).Where(l => l.PA > 0))
            {
                AddAppearance(line.Player, new Appearance { Date = game.Date, Bat = line });
                line.Player.TrainingFatigue = Math.Min(100f, line.Player.TrainingFatigue + line.PA * 0.055f);
            }
            foreach (var line in game.AwayPitchers.Concat(game.HomePitchers).Where(l => l.Pitches > 0))
            {
                AddAppearance(line.Player, new Appearance { Date = game.Date, Pitch = line });
                line.Player.TrainingFatigue = Math.Min(100f, line.Player.TrainingFatigue + line.Pitches * 0.006f);
            }
        }
        // The 10-club schedule is unchanged. A lightweight individual game model
        // records actual service-date opportunities, not fictional team standings.
        // The same date may contain multiple farm games; process it only once.
        public void RecordSangmuDay(DateTime date, InjuryData injuries = null)
        {
            date = date.Date;
            if (date.Year != Current.Year || date < new DateTime(date.Year, 3, 20) ||
                date > new DateTime(date.Year, 9, 20) || date <= _lastSangmuDay) return;
            _lastSangmuDay = date;
            // Take 110 of the ordinary league's 130 match dates, leaving the
            // remaining dates as rest days for the independent military team.
            int matchDay = 0, lastDay = -1, selected = -1;
            foreach (var game in Current.Schedule)
            {
                int d = game.Date.DayOfYear;
                if (d == lastDay) continue;
                lastDay = d;
                if (game.Date.Date == date) { selected = matchDay; break; }
                matchDay++;
            }
            if (selected < 0 || (selected + 1) * GamesPerTeam / ScheduleDays == selected * GamesPerTeam / ScheduleDays) return;
            foreach (var p in _clubs.SelectMany(c => RosterManagement.Players(c.Roster)).Distinct())
            {
                if (p.Retired || p.IsForeignPlayer || !p.MilitarySangmu || !MilitaryRules.IsServing(p, date) ||
                    p.DraftEntrySeason > date.Year || PlayerLifeEvents.IsSuspended(p, date) ||
                    (injuries != null && injuries.IsUnavailable(p, date))) continue;
                var r = Current.SangmuRecord(p);
                var rng = new GameRandom(unchecked(GameRandom.StableHash(p.Name) * 31 + p.MilitaryStart.Year * 137 + p.MilitaryStart.DayOfYear * 11 +
                    date.Year * 7919 + date.DayOfYear * 101 + p.Growth * 17 + p.DraftOverall * 53 + p.JerseyNumber * 7));
                float fatigue = Math.Max(0f, p.TrainingFatigue - 50f) / 100f;
                if (p.IsPitcher)
                {
                    bool starter = p.PrimaryPosition == "SP";
                    if (starter && r != null && (date - r.ClubSplit(SangmuClubId).LastGameDate).Days < 5) continue;
                    if (rng.NextDouble() >= (starter ? .48 : .33) * (1 - fatigue * .45f)) continue;
                    var line = SangmuPitch(p, rng, starter);
                    r = r ?? NewSangmuRecord(p);
                    r.PitchingGames++; r.Pitching.Add(line);
                    r.ClubSplit(SangmuClubId).AddPitching(line, date, 0);
                    AddAppearance(p, new Appearance { Date = date, Pitch = line });
                    p.TrainingFatigue = Math.Min(100f, p.TrainingFatigue + line.Pitches * .006f);
                }
                else
                {
                    double chance = Clamp(.69 + (p.Contact * .5 + p.Power * .3 + p.Discipline * .2 - 60) * .004 - fatigue * .3, .42, .87);
                    if (rng.NextDouble() >= chance) continue;
                    var line = SangmuBat(p, rng);
                    r = r ?? NewSangmuRecord(p);
                    r.BattingGames++; r.Batting.Add(line);
                    r.ClubSplit(SangmuClubId).AddBatting(line, date, 0);
                    AddAppearance(p, new Appearance { Date = date, Bat = line });
                    p.TrainingFatigue = Math.Min(100f, p.TrainingFatigue + line.PA * .055f);
                }
            }
        }
        private SeasonPlayerRecord NewSangmuRecord(PlayerData p)
        {
            var r = new SeasonPlayerRecord { Player = p, FirstAge = p.Age, FirstServiceSeasons = p.ServiceSeasons, LastClubId = SangmuClubId };
            r.Batting.Player = p; r.Pitching.Player = p;
            Current.SangmuPlayers.Add(p, r);
            return r;
        }
        private static double Clamp(double value, double low, double high) => Math.Max(low, Math.Min(high, value));
        private static BattingLine SangmuBat(PlayerData p, GameRandom rng)
        {
            var b = new BattingLine { Player = p, Position = p.PrimaryPosition };
            double walk = Clamp(.08 + (p.Discipline - 60) * .0019, .025, .19);
            double hit = Clamp(.27 + (p.Contact - 60) * .0032, .15, .42);
            double homer = Clamp(.08 + (p.Power - 60) * .003, .015, .22); // per hit
            double strikeout = Clamp(.22 - (p.Contact - 60) * .002, .08, .36);
            int pa = rng.Next(3, 6);
            for (int i = 0; i < pa; i++)
            {
                b.PA++;
                if (rng.NextDouble() < walk) { b.BB++; if (rng.NextDouble() < .24) b.R++; continue; }
                if (rng.NextDouble() < .008) { b.HBP++; if (rng.NextDouble() < .24) b.R++; continue; }
                b.AB++;
                if (rng.NextDouble() >= hit)
                {
                    if (rng.NextDouble() < strikeout / (1 - hit)) b.K++;
                    continue;
                }
                b.H++;
                double extra = rng.NextDouble();
                if (extra < homer) { b.HR++; b.R++; b.RBI += 1 + (rng.NextDouble() < .38 ? 1 : 0) + (rng.NextDouble() < .12 ? 1 : 0); }
                else
                {
                    if (extra < homer + .025 && p.Athleticism >= 60) b.Triples++;
                    else if (extra < homer + .22) b.Doubles++;
                    if (rng.NextDouble() < .33) b.R++;
                    if (rng.NextDouble() < .32) b.RBI++;
                    if (extra >= homer + .22 && rng.NextDouble() < Clamp((p.Athleticism - 45) * .0025, .005, .15))
                    {
                        if (rng.NextDouble() < .74) b.SB++; else b.CS++;
                    }
                }
            }
            return b;
        }
        private static PitchingLine SangmuPitch(PlayerData p, GameRandom rng, bool starter)
        {
            var a = new PitchingLine { Player = p, Starts = starter ? 1 : 0 };
            int target = starter ? Math.Max(6, Math.Min(24, 12 + (p.Stamina - 55) / 7 + rng.Next(-5, 7))) : rng.Next(2, 7);
            double walk = Clamp(.085 - (p.Control - 60) * .0016, .027, .17);
            double hit = Clamp(.245 - (p.Stuff * .65 + p.Velocity * .35 - 60) * .0019, .15, .34);
            double strikeout = Clamp(.28 + (p.Stuff * .7 + p.Velocity * .3 - 60) * .003, .12, .50); // per out
            double homer = Clamp(.09 - (p.Stuff - 60) * .001, .035, .14); // per hit
            for (int bf = 0; bf < 48 && a.Outs < target; bf++)
            {
                a.Pitches += rng.Next(3, 6);
                double outcome = rng.NextDouble();
                if (outcome < walk) a.BB++;
                else if (outcome < walk + .008) a.HBP++;
                else if (outcome < walk + .008 + hit)
                {
                    a.H++; if (rng.NextDouble() < homer) a.HR++;
                }
                else { a.Outs++; if (rng.NextDouble() < strikeout) a.K++; }
            }
            a.R = a.HR;
            for (int i = 0; i < a.H + a.BB + a.HBP - a.HR; i++)
                if (rng.NextDouble() < .24) a.R++;
            a.ER = a.R;
            if (starter)
            {
                double result = rng.NextDouble();
                if (a.Outs >= 15 && result < Clamp(.45 - (a.ERA - 4) * .05, .12, .72)) a.W = 1;
                else if (result > Clamp(.70 - (a.ERA - 4) * .05, .35, .90)) a.L = 1;
            }
            else
            {
                double result = rng.NextDouble();
                if (p.PrimaryPosition == "CP" && a.Outs >= 3 && a.ER == 0 && result < .38) a.Saves = 1;
                else if (a.ER == 0 && result < .24) a.Holds = 1;
                else if (result < .07) a.W = 1;
                else if (a.ER > 0 && result > .87) a.L = 1;
            }
            return a;
        }
        private IEnumerable<Appearance> Appearances(PlayerData p, DateTime from, DateTime through)
        {
            if (!_appearances.TryGetValue(p, out var list)) return Enumerable.Empty<Appearance>();
            return list.Where(a => a.Date >= from && a.Date <= through);
        }
        private float RecentForm(PlayerData p, DateTime date, out int samples)
        {
            var entries = Appearances(p, date.AddDays(-59), date);
            if (p.IsPitcher)
            {
                var record = new PitchingLine();
                foreach (var a in entries) if (a.Pitch != null) record.Add(a.Pitch);
                samples = record.Outs;
                if (record.Outs == 0) return 0f;
                // 소표본을 강하게 축소한다. 리그 기록과 프로토타입의 기준 ERA/WHIP 비교.
                float score = (4.30f - record.ERA) * 1.20f + (1.40f - record.WHIP) * 2.5f;
                return Math.Max(-3f, Math.Min(6f, score)) * Math.Min(1f, record.Outs / 90f);
            }
            var bat = new BattingLine();
            foreach (var a in entries) if (a.Bat != null) bat.Add(a.Bat);
            samples = bat.PA;
            if (bat.PA == 0) return 0f;
            return Math.Max(-3f, Math.Min(6f, (bat.OPS - 0.730f) * 16f)) * Math.Min(1f, bat.PA / 120f);
        }
        // 감독은 공개 경기 성적을 참고하되 기존 포지션·피로도·기량 평가도 유지한다.
        public float PromotionBonus(PlayerData p, DateTime date) => RecentForm(p, date, out _);
        public string FormLabel(PlayerData p, DateTime date)
        {
            float score = RecentForm(p, date, out int samples);
            if (samples < (p.IsPitcher ? 30 : 45)) return "표본 부족";
            return score >= 2f ? "승격 후보" : score <= -1.5f ? "추가 육성" : "관찰 중";
        }
        // 실전 노출은 젊은 선수의 기존 잠재력 제한 내 월간 훈련 효율에 최대 20% 가산.
        public float DevelopmentMultiplier(PlayerData p, DateTime from, DateTime to)
        {
            if (p.Age > 25 || to <= from) return 1f;
            var entries = Appearances(p, from, to.AddDays(-1));
            float volume = p.IsPitcher ? entries.Sum(a => a.Pitch?.Outs ?? 0) / 75f : entries.Sum(a => a.Bat?.PA ?? 0) / 120f;
            float monthEquivalent = Math.Max(0.2f, (float)(to - from).TotalDays / 30.4375f);
            return 1f + 0.20f * Math.Min(1f, volume / monthEquivalent);
        }
    }
}
