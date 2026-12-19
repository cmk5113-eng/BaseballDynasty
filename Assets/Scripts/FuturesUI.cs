using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenFutures()
        {
            _viewFutures = true;
            _leagueSeasonIndex = _session.League.Futures.Seasons.Count - 1;
            _leagueTab = 4; _leagueMonth = 0; _leagueOwnOnly = true;
            ShowLeague();
        }
        private static string FuturesRecordSummary(SeasonPlayerRecord record)
        {
            if (record == null) return "경기 기록 없음";
            if (record.Player.IsPitcher)
            {
                var p = record.Pitching;
                return record.PitchingGames + "G / " + p.IP + "IP / ERA " + (p.Outs == 0 ? "-" : p.ERA.ToString("0.00")) +
                    " / WHIP " + (p.Outs == 0 ? "-" : p.WHIP.ToString("0.00"));
            }
            var b = record.Batting;
            return record.BattingGames + "G / " + b.PA + "PA / OPS " + b.OPS.ToString("0.000") + " / HR " + b.HR;
        }
        private string FuturesRosterSummary(PlayerData player)
        {
            var season = _session.League.Futures.Current;
            var record = season.Record(player);
            string summary = record == null ? "경기 기록 없음" : player.IsPitcher ?
                record.Pitching.IP + "IP / ERA " + (record.Pitching.Outs == 0 ? "-" : record.Pitching.ERA.ToString("0.00")) :
                record.Batting.PA + "PA / OPS " + record.Batting.OPS.ToString("0.000");
            return summary + " · " + _session.League.Futures.FormLabel(player, _session.Calendar.CurrentDate);
        }
        private void DrawFuturesProspects(Transform parent, LeagueSeason season)
        {
            bool current = season == _session.League.Futures.Current;
            var date = _session.Calendar.CurrentDate;
            TradeLabel(parent, current ? "우리 2군 유망주 (25세 이하) · 최근 60일 경기 성적 기반 감독 참고 평가" :
                "당시 우리 구단 25세 이하 선수의 시즌 기록", 22, _muted, 0.035f, 0.66f, 0.965f, 0.72f);
            var players = current ? _session.Roster.SecondTeam.Where(p => p.Age <= 25 && p.DraftEntrySeason <= season.Year)
                    .OrderByDescending(p => !_session.Injuries.IsUnavailable(p, date))
                    .ThenByDescending(p => _session.League.Futures.PromotionBonus(p, date)).ToList() :
                season.Players.Values.Where(r => r.LastClubId == 0 && r.FirstAge <= 25).OrderByDescending(r => r.Batting.PA + r.Pitching.Outs).Select(r => r.Player).ToList();
            string[] headers = { "선수", "POS", "나이", "실전 성적", "감독 평가" };
            float[] bounds = { 0f, 0.18f, 0.27f, 0.36f, 0.82f, 1f };
            var content = LeagueTable(parent, headers, bounds, players.Count, 0.65f);
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                var record = season.Record(p);
                string status = current ? (_session.Injuries.IsUnavailable(p, date) ? "재활 중" :
                    _session.League.Futures.FormLabel(p, date)) : "과거 기록";
                var row = LeagueRow(content, i, status == "승격 후보", current ? (Action)(() => ShowPlayerDetail(p)) : null);
                LeagueColumns(row.transform, new[] { p.Name, p.PrimaryPosition, (current ? p.Age : record.FirstAge) + "세",
                    FuturesRecordSummary(record), status }, bounds, false, status == "승격 후보" ? _green : _white);
            }
            if (players.Count == 0) TradeLabel(content, "대상 유망주가 없습니다.", 24, _muted, 0.025f, 0.83f, 0.95f, 0.99f);
        }
    }
}
