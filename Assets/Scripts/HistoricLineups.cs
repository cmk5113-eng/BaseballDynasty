using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed class HistoricWarPick
    {
        public PlayerData Player;
        public string Position;
        public float War;
        public int FirstYear, LastYear, ClubId = -1;
        public bool MultipleClubs;
    }

    public sealed class HistoricWarLineups
    {
        public readonly Dictionary<string, HistoricWarPick> Career = new();
        public readonly Dictionary<string, HistoricWarPick> SingleSeason = new();

        private sealed class Accumulated
        {
            public SeasonPlayerRecord Record;
            public float War;
            public int FirstYear, LastYear, LastClubId;
            public bool MultipleClubs;
        }

        private static readonly string[] BatterPositions = { "C", "1B", "2B", "3B", "SS", "LF", "CF", "RF", "DH" };

        // Use the historically most-played position, rather than a player's current primary position.
        // Pitching roles are inferred from recorded starts, saves and holds.
        public static string RecordedPosition(SeasonPlayerRecord record)
        {
            if (record.PitchingGames > 0 || record.Pitching.Outs > 0)
            {
                var p = record.Pitching;
                if (p.Starts > 0 && p.Starts * 2 >= record.PitchingGames) return "SP";
                if (p.Saves > 0 && p.Saves >= p.Holds && p.Saves * 3 >= record.PitchingGames - p.Starts) return "CP";
                return "RP";
            }
            return BatterPositions.Select(pos => (Pos: pos, Weight: pos == "DH" ? record.DhPA * 6 :
                    record.PositionOuts.TryGetValue(pos, out int outs) ? outs : 0))
                .Where(x => x.Weight > 0).OrderByDescending(x => x.Weight)
                .ThenBy(x => x.Pos, StringComparer.Ordinal).Select(x => x.Pos).FirstOrDefault();
        }

        // Rebuild the selected club's season from its actual box scores, including fielding,
        // park exposure and mid-year transfers. Never attribute another club's WAR to this club.
        private static Dictionary<PlayerData, SeasonPlayerRecord> ClubRecords(LeagueSeason season, int clubId)
        {
            var records = new Dictionary<PlayerData, SeasonPlayerRecord>();
            SeasonPlayerRecord Get(PlayerData p)
            {
                if (!records.TryGetValue(p, out var r))
                    records.Add(p, r = new SeasonPlayerRecord { Player = p, LastClubId = clubId });
                return r;
            }
            foreach (var game in season.Schedule)
            {
                if (!game.Played || game.Forfeit || !game.Involves(clubId)) continue;
                bool home = game.Home.Id == clubId;
                var bats = home ? game.HomeBatters : game.AwayBatters;
                var arms = home ? game.HomePitchers : game.AwayPitchers;
                int legacyOuts = arms.Sum(p => p.Outs);
                foreach (var b in bats)
                {
                    if (b.Player == null) continue;
                    var r = Get(b.Player);
                    r.BattingGames++;
                    r.Batting.Add(b);
                    r.RecordPosition(b.Position, b.LineupSlot > 0 ? b.FieldingOuts : legacyOuts, b.PA);
                    r.RecordFielding(b.Position, b.Defense);
                }
                foreach (var p in arms)
                {
                    if (p.Player == null) continue;
                    var r = Get(p.Player);
                    r.PitchingGames++;
                    r.Pitching.Add(p);
                }
            }
            return records;
        }

        private static void Consider(Dictionary<string, HistoricWarPick> picks, HistoricWarPick candidate)
        {
            if (candidate.Position == null) return;
            if (!picks.TryGetValue(candidate.Position, out var previous) || candidate.War > previous.War ||
                (candidate.War == previous.War && (candidate.FirstYear < previous.FirstYear ||
                    (candidate.FirstYear == previous.FirstYear &&
                        string.CompareOrdinal(candidate.Player.Name, previous.Player.Name) < 0))))
                picks[candidate.Position] = candidate;
        }

        public static HistoricWarLineups Build(IEnumerable<LeagueSeason> seasons, int? clubId)
        {
            var result = new HistoricWarLineups();
            var career = new Dictionary<PlayerData, Accumulated>();
            foreach (var season in seasons.Where(s => !s.IsFutures && s.Players.Count > 0).OrderBy(s => s.Year))
            {
                // Both scopes use the full league's seasonal run/replacement environment.
                var model = new LeagueWarModel(season);
                var records = clubId.HasValue ? ClubRecords(season, clubId.Value) : season.Players;
                foreach (var r in records.Values)
                {
                    if (r.Player == null || (!LeagueWarModel.HasBatting(r) && !LeagueWarModel.HasPitching(r))) continue;
                    float war = model.War(r);
                    var pos = RecordedPosition(r);
                    bool multiple = !clubId.HasValue && r.ClubSplits != null && r.ClubSplits.Count > 1;
                    Consider(result.SingleSeason, new HistoricWarPick
                    {
                        Player = r.Player, Position = pos, War = war, FirstYear = season.Year, LastYear = season.Year,
                        ClubId = r.LastClubId, MultipleClubs = multiple
                    });

                    if (!career.TryGetValue(r.Player, out var total))
                    {
                        total = new Accumulated
                        {
                            Record = new SeasonPlayerRecord { Player = r.Player },
                            FirstYear = season.Year, LastClubId = r.LastClubId
                        };
                        career.Add(r.Player, total);
                    }
                    total.War += war;
                    total.MultipleClubs |= multiple || total.LastClubId != r.LastClubId;
                    total.LastClubId = r.LastClubId;
                    total.LastYear = season.Year;
                    var aggregate = total.Record;
                    aggregate.BattingGames += r.BattingGames;
                    aggregate.PitchingGames += r.PitchingGames;
                    aggregate.Pitching.Add(r.Pitching);
                    aggregate.DhPA += r.DhPA;
                    foreach (var pair in r.PositionOuts) aggregate.RecordPosition(pair.Key, pair.Value, 0);
                }
            }
            foreach (var total in career.Values)
            {
                Consider(result.Career, new HistoricWarPick
                {
                    Player = total.Record.Player, Position = RecordedPosition(total.Record), War = total.War,
                    FirstYear = total.FirstYear, LastYear = total.LastYear, ClubId = total.LastClubId,
                    MultipleClubs = total.MultipleClubs
                });
            }
            return result;
        }
    }

    public sealed partial class BaseballDynastyApp
    {
        private int _historicLineupMode, _historicLineupClub;
        private GameSession _historicCacheSession;
        private int _historicCacheSeasonCount = -1, _historicCacheGames = -1;
        private readonly Dictionary<int, HistoricWarLineups> _historicCache = new();

        private HistoricWarLineups HistoricLineupFor(int? clubId)
        {
            var seasons = _session.League.Seasons;
            int games = seasons.LastOrDefault()?.GamesPlayed ?? 0;
            if (!ReferenceEquals(_historicCacheSession, _session) ||
                _historicCacheSeasonCount != seasons.Count || _historicCacheGames != games)
            {
                _historicCache.Clear();
                _historicCacheSession = _session;
                _historicCacheSeasonCount = seasons.Count;
                _historicCacheGames = games;
            }
            int key = clubId ?? -1;
            if (!_historicCache.TryGetValue(key, out var result))
                _historicCache[key] = result = HistoricWarLineups.Build(seasons, clubId);
            return result;
        }

        private void DrawHistoricLineup(Transform parent)
        {
            string[] modes = { "구단 통산 WAR", "구단 단일 WAR", "리그 통산 WAR", "리그 단일 WAR" };
            for (int i = 0; i < modes.Length; i++)
            {
                int mode = i;
                float x = .035f + i * .2325f;
                RuntimeUI.Button(parent, modes[i], _historicLineupMode == i ? _session.ClubColor : _panel2, _white,
                    new Vector2(x,.665f),new Vector2(x+.2225f,.73f),Vector2.zero,Vector2.zero,
                    () => { _historicLineupMode = mode; ShowLeague(); });
            }
            bool team = _historicLineupMode < 2;
            bool single = _historicLineupMode % 2 == 1;
            var clubs = _session.League.Clubs;
            _historicLineupClub = Mathf.Clamp(_historicLineupClub, 0, clubs.Count-1);
            if (team)
            {
                RuntimeUI.Button(parent,"◀",_panel2,_white,new Vector2(.035f,.60f),new Vector2(.085f,.655f),Vector2.zero,Vector2.zero,
                    () => { _historicLineupClub = (_historicLineupClub + clubs.Count - 1) % clubs.Count; ShowLeague(); });
                RuntimeUI.Button(parent,"▶",_panel2,_white,new Vector2(.345f,.60f),new Vector2(.395f,.655f),Vector2.zero,Vector2.zero,
                    () => { _historicLineupClub = (_historicLineupClub + 1) % clubs.Count; ShowLeague(); });
                TradeLabel(parent,LeagueName(clubs[_historicLineupClub]),23,_white,.10f,.60f,.34f,.655f,true);
            }
            else TradeLabel(parent,"전체 10개 구단",23,_white,.035f,.60f,.395f,.655f,true);
            TradeLabel(parent, (single ? "역대 한 시즌 최고 WAR" : "정규시즌 통산 WAR 합계") +
                " · 현역 및 은퇴 선수 포함",19,_muted,.41f,.60f,.965f,.655f);
            var history = HistoricLineupFor(team ? (int?)clubs[_historicLineupClub].Id : null);
            var picks = single ? history.SingleSeason : history.Career;
            (PlayerData Player, string Detail, Action Click) Card(string pos)
            {
                if (!picks.TryGetValue(pos, out var pick)) return (null, "기록 없음", null);
                string period = pick.FirstYear == pick.LastYear ? pick.FirstYear.ToString() : pick.FirstYear + "–" + pick.LastYear;
                string affiliation = team ? "" : " · " + (pick.MultipleClubs ? "복수 구단" : CareerClub(pick.ClubId));
                return (pick.Player, "WAR " + pick.War.ToString("0.00") + " · " + period + affiliation,
                    () => ShowCareerPlayer(pick.Player, false, CloseModal));
            }
            DrawRosterDiamond(parent, "HistoricDiamond", .035f,.10f,.725f,.595f, Card);
            TradeLabel(parent,"불펜 베스트",24,_white,.747f,.51f,.965f,.585f,true);
            DrawHistoricCard(parent,"RP",Card("RP"),.747f,.34f,.965f,.505f);
            DrawHistoricCard(parent,"CP",Card("CP"),.747f,.16f,.965f,.325f);
            TradeLabel(parent,"실제 최다 출전 포지션 기준 · 투수는 선발/세이브/홀드 기록으로 역할 분류 · 이적 선수는 구단별 경기 분리",
                17,_muted,.035f,.035f,.965f,.095f);
        }

        private void DrawRosterDiamond(Transform parent, string name, float left, float bottom, float right, float top,
            Func<string,(PlayerData Player,string Detail,Action Click)> card)
        {
            var field = RuntimeUI.Panel(parent,name,new Color(.045f,.13f,.10f),new Vector2(left,bottom),new Vector2(right,top),Vector2.zero,Vector2.zero);
            var diamond = new GameObject("BaseballDiamond",typeof(RectTransform),typeof(CanvasRenderer),typeof(LineupDiamondGraphic));
            diamond.transform.SetParent(field.transform,false);
            var rect = RuntimeUI.Rect(diamond);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            diamond.GetComponent<LineupDiamondGraphic>().raycastTarget = false;
            void Place(string pos, float x, float y)
            {
                DrawHistoricCard(field.transform,pos,card(pos),x-.157f,y-.079f,x+.157f,y+.079f);
            }
            Place("CF",.50f,.90f); Place("LF",.17f,.74f); Place("RF",.83f,.74f);
            Place("SS",.29f,.57f); Place("2B",.71f,.57f);
            Place("3B",.17f,.36f); Place("SP",.50f,.36f); Place("1B",.83f,.36f);
            Place("DH",.17f,.12f); Place("C",.50f,.12f);
        }

        private void DrawHistoricCard(Transform parent,string position,(PlayerData Player,string Detail,Action Click) card,
            float left,float bottom,float right,float top)
        {
            var color = card.Player == null ? new Color(.12f,.19f,.18f) :
                position == "SP" || position == "RP" || position == "CP" ? new Color(.12f,.30f,.43f) : new Color(.055f,.15f,.12f,.98f);
            var button = RuntimeUI.Button(parent,"",color,_white,new Vector2(left,bottom),new Vector2(right,top),Vector2.zero,Vector2.zero,card.Click);
            button.interactable = card.Player != null;
            void Label(string text,int size,float y1,float y2,Color tint,bool bold)
            {
                var label = RuntimeUI.Label(button.transform,text,size,tint,TextAnchor.MiddleCenter,bold?FontStyle.Bold:FontStyle.Normal,
                    new Vector2(.02f,y1),new Vector2(.98f,y2),Vector2.zero,Vector2.zero);
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 10; label.resizeTextMaxSize = size;
                label.raycastTarget = false;
            }
            Label(position,17,.69f,.99f,new Color(.69f,.83f,.75f),true);
            Label(card.Player?.Name ?? "미정",25,.32f,.70f,_white,true);
            Label(card.Detail ?? "",18,.02f,.33f,_muted,false);
        }

        private void DrawAllStarDiamonds(Transform parent, LeagueSeason season, List<PlayerHonor> honors)
        {
            if (honors.Count == 0)
            {
                TradeLabel(parent,"올스타 발표 예정이거나 선정 가능한 선수가 없습니다.",24,_muted,.035f,.48f,.965f,.70f);
                return;
            }
            // Existing selection is league-wide, not an East/West team assignment.
            // Alternate the already ranked players at every position; never change the selection.
            TradeLabel(parent,"포지션별 선정 순위로 1·2번 라인업 구성 · 실제 팀 구분 아님",19,_muted,.035f,.77f,.965f,.82f);
            (PlayerData Player,string Detail,Action Click) Card(string pos,int index)
            {
                var h = honors.Where(x => x.Position == pos).ElementAtOrDefault(index);
                if (h == null) return (null,"미선정",null);
                return (h.Player,CareerClub(h.ClubId),() => ShowHonorInterview(h,() => ShowPlayerHonors(season,true)));
            }
            for (int group = 0; group < 2; group++)
            {
                int side = group;
                float left = .035f + group*.47f, right = left+.455f;
                TradeLabel(parent,(group+1)+"번 올스타 라인업",24,_white,left,.715f,right,.77f,true);
                DrawRosterDiamond(parent,"AllStarDiamond"+group,left,.26f,right,.715f,pos => Card(pos,side));
                TradeLabel(parent,"추가 투수",18,_muted,left,.215f,right,.26f,true);
                string[] roles = {"SP","RP","RP","CP"};
                int[] indices = {side+2,side,side+2,side};
                for (int i = 0; i < roles.Length; i++)
                {
                    float x = left + i*.114f;
                    DrawHistoricCard(parent,roles[i],Card(roles[i],indices[i]),x,.115f,x+.109f,.215f);
                }
            }
        }
    }
}
