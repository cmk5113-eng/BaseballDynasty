using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // 트레이드된 선수의 시즌 누계를 원소속/이적 구단별로 따로 집계한다.
    public sealed class ClubSeasonSplit
    {
        public int ClubId, BattingGames, PitchingGames, LastJerseyNumber;
        public DateTime LastGameDate;
        public readonly BattingLine Batting = new();
        public readonly PitchingLine Pitching = new();
        public void AddBatting(BattingLine line, DateTime date, int number)
        {
            Batting.Player = line.Player; BattingGames++; Batting.Add(line); Note(date, number);
        }
        public void AddPitching(PitchingLine line, DateTime date, int number)
        {
            Pitching.Player = line.Player; PitchingGames++; Pitching.Add(line); Note(date, number);
        }
        private void Note(DateTime date, int number)
        {
            if (date < LastGameDate) return;
            LastGameDate = date;
            if (number > 0) LastJerseyNumber = number;
        }
    }

    // 공개 기록의 계산값. 평균은 시즌별 평균의 평균이 아니라 합산 분자/분모로 계산된다.
    public sealed class CareerTotals
    {
        public PlayerData Player;
        public int Seasons, FirstYear, LastYear, BattingGames, PitchingGames, MvpAwards, RookieAwards;
        public int LastClubId = -1, LastJerseyNumber;
        public DateTime LastGameDate;
        public readonly BattingLine Batting = new();
        public readonly PitchingLine Pitching = new();
        public int Games => Player.IsPitcher ? PitchingGames : BattingGames;
        public bool Played => Seasons > 0;
        public string Brief => Player.IsPitcher ?
            PitchingGames + "G / " + Pitching.IP + "IP / " + Pitching.W + "승 / " + Pitching.Saves + "SV / ERA " +
                (Pitching.Outs == 0 ? "-" : Pitching.ERA.ToString("0.00")) :
            BattingGames + "G / " + Batting.H + "H / " + Batting.HR + "HR / " + Batting.RBI + "RBI / OPS " +
                (Batting.PA == 0 ? "-" : Batting.OPS.ToString("0.000"));
    }
    public sealed class RetirementRecord
    {
        public PlayerData Player;
        public DateTime Date;
        public int Age, LastClubId = -1, LastJerseyNumber;
        public string Reason;
        public AppearanceSnapshot LastAppearance;
        public UniformSnapshot LastUniform;
    }
    public sealed class HallInduction
    {
        public PlayerData Player;
        public DateTime Date;
        public string Achievement;
    }
    public sealed class JerseyHonor
    {
        public PlayerData Player;
        public int ClubId, Number;
        public DateTime Date;
    }

    public sealed class CareerData
    {
        public readonly List<RetirementRecord> Retirements = new();
        public readonly List<HallInduction> HallOfFame = new();
        public readonly List<JerseyHonor> JerseyHonors = new();
        public int LastProcessedSeason;
        public LegendSuccessionData Successions = new();

        public static IEnumerable<PlayerData> KnownPlayers(LeagueSimulation league) =>
            league.Seasons.Concat(league.Futures.Seasons).SelectMany(s => s.Players.Keys).Distinct();

        public static CareerTotals Totals(LeagueSimulation league, PlayerData player, int? clubId = null, bool futures = false)
        {
            var result = new CareerTotals { Player = player };
            result.Batting.Player = player; result.Pitching.Player = player;
            var seasons = futures ? league.Futures.Seasons : league.Seasons;
            foreach (var season in seasons)
            {
                var record = season.Record(player);
                if (record == null) continue;
                if (clubId.HasValue)
                {
                    if (record.ClubSplits == null || !record.ClubSplits.TryGetValue(clubId.Value, out var split)) continue;
                    result.Batting.Add(split.Batting); result.Pitching.Add(split.Pitching);
                    result.BattingGames += split.BattingGames; result.PitchingGames += split.PitchingGames;
                    result.LastClubId = split.ClubId; result.LastGameDate = split.LastGameDate;
                    if (split.LastJerseyNumber > 0) result.LastJerseyNumber = split.LastJerseyNumber;
                }
                else
                {
                    result.Batting.Add(record.Batting); result.Pitching.Add(record.Pitching);
                    result.BattingGames += record.BattingGames; result.PitchingGames += record.PitchingGames;
                    if (result.LastClubId != record.LastClubId) result.LastJerseyNumber = 0;
                    result.LastClubId = record.LastClubId;
                    if (record.ClubSplits != null && record.ClubSplits.TryGetValue(record.LastClubId, out var split))
                    {
                        result.LastGameDate = split.LastGameDate;
                        if (split.LastJerseyNumber > 0) result.LastJerseyNumber = split.LastJerseyNumber;
                    }
                }
                if (result.Seasons++ == 0) result.FirstYear = season.Year;
                result.LastYear = season.Year;
                if (!futures)
                {
                    var mvp = season.Awards?.Mvp;
                    if (mvp?.Player == player && (!clubId.HasValue || mvp.LastClubId == clubId.Value)) result.MvpAwards++;
                    var rookie = season.Awards?.Rookie;
                    if (rookie?.Player == player && (!clubId.HasValue || rookie.LastClubId == clubId.Value)) result.RookieAwards++;
                }
            }
            return result;
        }
        public RetirementRecord Retirement(PlayerData player) => Retirements.LastOrDefault(r => r.Player == player);
        public HallInduction Induction(PlayerData player) => HallOfFame.FirstOrDefault(h => h.Player == player);

        private static float Ability(PlayerData p) => p.IsPitcher ?
            (p.Stuff + p.Control + p.Velocity + p.Stamina) / 4f : (p.Contact + p.Power + p.Discipline + p.Athleticism) / 4f;
        public static bool RetirementDecision(PlayerData p, LeagueSimulation league, DateTime date, bool unattached)
        {
            if (p.Retired || p.Age < 30 || p.DraftEntrySeason > date.Year) return false;
            if (p.Age >= 44) return true;
            var season = league.Seasons.LastOrDefault(s => s.Year == date.Year);
            var record = season?.Record(p);
            bool littlePlay = record == null || (p.IsPitcher ? record.Pitching.Outs < 60 : record.Batting.PA < 90);
            float chance = PlayerAging.RetirementChance(p, Ability(p), littlePlay, unattached,
                PlayerAging.Burden(p, league.Injuries, date), league.Injuries?.IsUnavailable(p, date) ?? false);
            // 날짜와 동일 선수 정보에서 결정적 난수를 생성해 저장/불러오기로 재추첨하지 못한다.
            var random = new GameRandom(unchecked(GameRandom.StableHash(p.Name) + p.Age * 1009 + date.Year * 313 + p.JerseyNumber * 37));
            return random.NextDouble() < chance;
        }

        private bool Retire(PlayerData p, int clubId, int number, DateTime date, string reason, UniformDesign uniform = null)
        {
            if (p.Retired || Retirement(p) != null) return false;
            Retirements.Add(new RetirementRecord { Player = p, Date = date, Age = p.Age, LastClubId = clubId,
                LastJerseyNumber = number >= 1 && number <= 99 ? number : 0, Reason = reason,
                LastAppearance = AppearanceRules.Capture(p),
                LastUniform = uniform == null ? null : new UniformSnapshot { Design = uniform.Copy(), PlayerName = p.Name, JerseyNumber = number } });
            p.Retired = true; p.ContractYears = 0; p.RenewalPendingSeason = 0; p.FAAnnualOptionEok = 0f;
            p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " 은퇴"; p.LatestTrainingReport = "은퇴";
            return true;
        }
        // 계약 만료 후 호출된다. 해당 시즌 연봉·등록일수·성과급은 이미 결산된 상태다.
        public bool TryRetireFromRoster(PlayerData p, RosterData roster, int clubId, LeagueSimulation league, DateTime date, GameSession session = null)
        {
            if (p.ContractYears > 0 || p.PostingNegotiation || !RetirementDecision(p, league, date, false)) return false;
            // 최소 뎁스를 지키되 44세 이상 계약 만료 선수는 은퇴를 보장한다.
            var remaining = RosterManagement.Players(roster).Where(x => x != p && !x.Retired && x.DraftEntrySeason <= date.Year + 1).ToList();
            if (p.Age < 44 && (remaining.Count < 35 || remaining.Count(x => x.IsPitcher) < 15 || remaining.Count(x => !x.IsPitcher) < 15)) return false;
            var uniform = session != null && ReferenceEquals(session.League,league) && clubId >= 0 && clubId < league.Clubs.Count
                ? UniformCatalog.ForClub(session,clubId).Home : null;
            if (!Retire(p, clubId, p.JerseyNumber, date, p.Age >= 44 ? "고령 · 계약 만료" :
                PlayerAging.Burden(p, league.Injuries, date) >= 1.5f ? "계약 만료 · 부상 누적" : "계약 만료 · 선수 은퇴", uniform)) return false;
            if (session != null && ReferenceEquals(session.League,league)) LegendSuccession.QueueRetirement(session,Retirement(p));
            roster.FirstTeam.Remove(p); roster.SecondTeam.Remove(p);
            return true;
        }
        public bool TryRetireUnattached(PlayerData p, int lastClubId, int knownNumber, LeagueSimulation league, DateTime date)
        {
            if (!RetirementDecision(p, league, date, true)) return false;
            if (lastClubId < 0)
            {
                var regular = Totals(league, p);
                var minor = Totals(league, p, null, true);
                var last = minor.LastGameDate > regular.LastGameDate ? minor : regular;
                lastClubId = last.LastClubId;
                knownNumber = last.LastJerseyNumber;
            }
            return Retire(p, lastClubId, knownNumber, date, p.IsForeignPlayer ? "리그 활동 종료" :
                PlayerAging.Burden(p, league.Injuries, date) >= 1.5f ? "미계약 · 부상 누적" : "미계약 · 선수 은퇴");
        }

        public static string HallAchievement(CareerTotals total)
        {
            if (total.Seasons < 8) return null;
            if (total.Player.IsPitcher)
            {
                if (total.Pitching.W >= 120) return total.Pitching.W + "승";
                if (total.Pitching.Saves >= 200) return total.Pitching.Saves + "세이브";
                if (total.Pitching.K >= 1200 && total.Pitching.Outs > 0 && total.Pitching.ERA <= 3.50f) return total.Pitching.K + "탈삼진 / ERA " + total.Pitching.ERA.ToString("0.00");
                if (total.MvpAwards >= 2 && total.Pitching.Outs >= 2100) return "MVP " + total.MvpAwards + "회";
            }
            else
            {
                if (total.Batting.H >= 1500) return total.Batting.H + "안타";
                if (total.Batting.HR >= 250) return total.Batting.HR + "홈런";
                if (total.Batting.H >= 1000 && total.MvpAwards >= 2) return "MVP " + total.MvpAwards + "회 / " + total.Batting.H + "안타";
            }
            return null;
        }
        public string HallStatus(PlayerData p, LeagueSimulation league, DateTime date)
        {
            if (Induction(p) != null) return "헌액";
            var retired = Retirement(p);
            if (retired == null) return p.Retired ? "은퇴" : "현역";
            if (date.Year - retired.Date.Year < 3) return "은퇴 후 3년 대기";
            return HallAchievement(Totals(league, p)) != null ? "헌액 심사 대상" : "기준 미달";
        }
        private static bool JerseyMerit(CareerTotals t)
        {
            if (t.Seasons < 5) return false;
            return t.Player.IsPitcher ? t.Pitching.W >= 60 || t.Pitching.Saves >= 100 || t.Pitching.K >= 600 :
                t.Batting.H >= 600 || t.Batting.HR >= 100;
        }
        public string JerseyProblem(PlayerData p, int clubId, LeagueSimulation league, out int number)
        {
            number = 0;
            var retired = Retirement(p);
            if (retired == null) return "은퇴 선수만 지정할 수 있습니다.";
            if (clubId < 0 || clubId >= league.Clubs.Count) return "구단 정보가 없습니다.";
            if (JerseyHonors.Any(h => h.Player == p && h.ClubId == clubId)) return "이미 이 구단의 영구결번입니다.";
            var totals = Totals(league, p, clubId);
            if (!JerseyMerit(totals)) return "구단 5시즌 + 타자 600안타/100HR 또는 투수 60승/100SV/600K 기준 미달";
            number = retired.LastClubId == clubId && retired.LastJerseyNumber > 0 ? retired.LastJerseyNumber : totals.LastJerseyNumber;
            if (number < 1 || number > 99) return "이 구단에서 사용한 과거 등번호 기록이 없습니다.";
            if (!league.Clubs[clubId].Roster.CanRetireNumber(number)) return "해당 등번호는 사용 중이거나 이미 영구결번입니다.";
            return null;
        }
        public string HonorJersey(PlayerData p, int clubId, LeagueSimulation league, DateTime date)
        {
            string error = JerseyProblem(p, clubId, league, out int number);
            if (error != null) return error;
            if (!league.Clubs[clubId].Roster.ReserveRetiredNumber(number)) return "등번호 상태가 변경되었습니다.";
            JerseyHonors.Add(new JerseyHonor { Player = p, ClubId = clubId, Number = number, Date = date });
            if (ContractRules.Ambition(p)==PlayerAmbitionKind.RetiredNumber) { var ambition=ContractRules.EnsureAmbition(p); ambition.Achieved=true; ambition.Satisfaction=100f; ambition.LastReport="영구결번 목표 달성"; }
            return null;
        }

        // FA 결산 직후. 미계약·방출 선수도 해마다 한 번만 나이와 은퇴 여부를 처리한다.
        public string ProcessSeasonEnd(GameSession session, DateTime date)
        {
            if (date.Month != 12 || date.Year <= LastProcessedSeason) return "";
            LastProcessedSeason = date.Year;
            var league = session.League;
            foreach (var candidate in session.Tryouts.Candidates.Where(c => c.Source == "구단 방출").ToList())
            {
                var p = candidate.Player;
                if (p.Retired) { session.Tryouts.Candidates.Remove(candidate); continue; }
                var release = session.Rivals.LastRelease(p);
                if (release?.Date == date) continue; // FA closing already aged this player today.
                p.Age++;
                if (TryRetireUnattached(p, release?.ClubId ?? 0, p.JerseyNumber, league, date)) session.Tryouts.Candidates.Remove(candidate);
            }
            var employed = new HashSet<PlayerData>(league.Clubs.SelectMany(c => RosterManagement.Players(c.Roster)));
            foreach (var c in session.FreeAgents.Candidates) employed.Add(c.Player);
            foreach (var c in session.Tryouts.Candidates) employed.Add(c.Player);
            foreach (var c in session.ForeignMarket.Candidates) employed.Add(c.Player);
            foreach(var c in session.Overseas.Cases.Where(x=>x.Away))employed.Add(c.Player);
            foreach (var p in KnownPlayers(league).Where(p => !p.Retired && !employed.Contains(p)).ToList())
            {
                if (session.Rivals.LastRelease(p)?.Date == date) continue;
                p.Age++;
                TryRetireUnattached(p, -1, 0, league, date);
            }
            // Resolve actual year-end retirees before AI clubs may retire their jersey numbers.
            LegendSuccession.ResolveRetirements(session,date);
            int inducted = 0, jersey = 0;
            foreach (var entry in Retirements)
            {
                if (date.Year - entry.Date.Year >= 3 && Induction(entry.Player) == null)
                {
                    string achievement = HallAchievement(Totals(league, entry.Player));
                    if (achievement != null)
                    {
                        HallOfFame.Add(new HallInduction { Player = entry.Player, Date = date, Achievement = achievement }); inducted++;
                    }
                }
                // 상대 구단은 구단 성적 기준을 충족하는 선수의 번호를 자동으로 영구결번한다.
                for (int id = 1; id < league.Clubs.Count; id++)
                    if (HonorJersey(entry.Player, id, league, date) == null) jersey++;
            }
            session.Staff.SyncRetiredCandidates(this, date);
            var ownRetired = Retirements.Where(r => r.Date == date && (r.LastClubId == 0 || Totals(league, r.Player, 0).Played)).ToList();
            int total = Retirements.Count(r => r.Date == date);
            string summary = "\n\n커리어 결산: 리그 은퇴 " + total + "명 / 명예의 전당 헌액 " + inducted + "명 / 타 구단 영구결번 " + jersey + "건";
            if (ownRetired.Count > 0) summary += "\n우리 구단 출신 은퇴: " + string.Join(", ", ownRetired.Take(5).Select(r => r.Player.Name)) + (ownRetired.Count > 5 ? " 외 " + (ownRetired.Count - 5) + "명" : "");
            return summary;
        }
    }
}
