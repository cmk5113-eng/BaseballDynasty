using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed partial class NewsroomData
    {
        private void Promotion(GameSession s, DateTime date, int club, string headline, string body, BallGame game = null)
        {
            var article = Publish(date, NewsCategory.Club, headline, body, club, game != null && game.Involves(0), game: game);
            article.Source = Club(s, club) + " 홍보실";
        }

        // The existing persisted offsets and keys are reused. Upgraded saves begin
        // reporting from their current date without replaying years of old PR.
        private void SynchronizePromotion(GameSession s, DateTime date)
        {
            var b = s.Business;
            var f = s.Facilities;
            if (_keys.Add("feature:promotion:init"))
            {
                _offsets["promo:campaign"] = b.CampaignHistory.Count(x => x.Start.Date < date.Date);
                _offsets["promo:sponsor"] = b.Contracts.Count(x => x.Start.Date < date.Date);
                _offsets["promo:facility"] = f.Projects.Count(x => x.Start.Date < date.Date);
                _offsets["promo:venue"] = f.Venues.Count(x => x.Start.Date < date.Date);
                _offsets["promo:media"] = b.MediaRights.Count;
                for (int i = 0; i < f.Projects.Count; i++)
                    if (f.Projects[i].Finish.Date < date.Date) _keys.Add("promo:facility:done:" + i);
                for (int i = 0; i < f.Venues.Count; i++)
                    if (f.Venues[i].Finish.Date < date.Date) _keys.Add("promo:venue:done:" + i);
            }
            foreach (var c in NewRows("promo:campaign", b.CampaignHistory))
                Promotion(s, c.Start, 0, s.ClubName + ", " + c.Terms.Name + " 개최",
                    "팬과 함께하는 " + c.Terms.Name + "가 시작됐다. 이번 캠페인은 " + c.Start.ToString("M월 d일") + "부터 " +
                    c.End.AddDays(-1).ToString("M월 d일") + "까지 진행된다.\n\n행사 내용: " + c.Terms.Description +
                    ". 홈경기와 구단 사업 메뉴에서 진행 상황을 확인할 수 있다.");
            foreach (var c in NewRows("promo:sponsor", b.Contracts).Where(x => x.Terms.Strategy != "기존 계약"))
                Promotion(s, c.Start, 0, s.ClubName + "–" + c.Terms.Brand + ", 새 후원 계약",
                    s.ClubName + "이 " + c.Terms.Brand + "와 " + BusinessData.SlotName(c.Terms.Slot) + " 계약을 체결했다. 계약 기간은 " +
                    c.Terms.Months + "개월이며 " + c.End.AddDays(-1).ToString("yyyy년 M월 d일") + "까지 이어진다.\n\n구단의 새 파트너십이 확정되며 사업 운영에 반영된다.");
            foreach (var c in NewRows("promo:media", b.MediaRights))
                Promotion(s, date, 0, s.ClubName + ", 미디어 중계 파트너 확정",
                    c.Partner + "와 " + c.StartYear + "년" + (c.EndYear != c.StartYear ? "부터 " + c.EndYear + "년까지" : " 시즌") +
                    " 방송·미디어 계약을 체결했다. 계약 효력은 해당 시즌부터 적용된다.");
            foreach (var p in NewRows("promo:facility", f.Projects))
            {
                string name = f.Definition(p.Kind).Name;
                Promotion(s, p.Start, 0, s.ClubName + ", " + name + " 개선 공사 착수",
                    name + "을 기존 Lv." + p.FromLevel + "에서 Lv." + p.TargetLevel + "로 개선하는 신규 공사가 시작됐다. 예상 완공일은 " +
                    p.Finish.ToString("yyyy.MM.dd") + "이다.\n\n" + f.Definition(p.Kind).Description + "을 위한 투자이며, 효과는 완공 후 적용된다.");
            }
            foreach (var p in NewRows("promo:venue", f.Venues))
                Promotion(s, p.Start, 0, s.ClubName + ", " + p.Name + " 신축 계획 확정",
                    p.City + "에 " + p.Seats.ToString("N0") + "석 규모의 홈구장 공사가 시작됐다. 예상 완공일: " + p.Finish.ToString("yyyy.MM.dd") +
                    ". 실제 홈구장 변경은 완공 후 적용된다.");
            for (int i = 0; i < f.Projects.Count; i++)
            {
                var p = f.Projects[i];
                if (p.Finish.Date > date.Date || !_keys.Add("promo:facility:done:" + i)) continue;
                string name = f.Definition(p.Kind).Name;
                Promotion(s, p.Finish, 0, s.ClubName + ", 새 " + name + " 공개",
                    name + " Lv." + p.TargetLevel + " 개선 공사가 완료됐다. " + f.EffectLabel(p.Kind, p.TargetLevel) +
                    (p.Kind == FacilityKind.Stadium ? "\n당시 홈구장 수용 규모: " + f.StadiumCapacityAt(p.Finish).ToString("N0") + "석." : ""));
            }
            for (int i = 0; i < f.Venues.Count; i++)
            {
                var p = f.Venues[i];
                if (p.Finish.Date > date.Date || !_keys.Add("promo:venue:done:" + i)) continue;
                Promotion(s, p.Finish, 0, s.ClubName + ", " + p.Name + " 완공",
                    p.City + "의 새 홈구장이 완공됐다. 구장 수용 규모는 당시 " + f.StadiumCapacityAt(p.Finish).ToString("N0") +
                    "석이다.\n\n구단의 새로운 홈 역사에 첫 장이 열렸다.");
            }
        }

        private sealed class FeatureDelta
        {
            public PlayerData Player;
            public BallGame Game;
            public int ClubId;
            public int[] Values;
        }

        // Index order deliberately mirrors the game record fields, not hidden ability.
        // Interval > 0 means every multiple, including records beyond the old fixed-list ceiling.
        // Other statistical categories keep their existing editorial thresholds.
        private static readonly (string Unit, int[] Marks, int Interval, int Divisor, bool RookieFirst)[] CareerMarks =
        {
            ("안타", Array.Empty<int>(),500,1,false),
            ("홈런", Array.Empty<int>(),100,1,false),
            ("타점", new[]{100,500,1000,1500,2000},0,1,false),
            ("득점", new[]{100,500,1000,1500,2000},0,1,false),
            ("도루", new[]{50,100,200,300,400,500,600},0,1,false),
            ("경기 출전", Array.Empty<int>(),1000,1,false),
            ("승", Array.Empty<int>(),50,1,false),
            ("탈삼진", Array.Empty<int>(),500,1,false),
            ("세이브", new[]{50,100,150,200,250,300,400,500},0,1,true),
            ("홀드", new[]{50,100,150,200,250,300},0,1,false),
            ("이닝", new[]{100,500,1000,1500,2000,2500,3000},0,3,false)
        };

        private static IEnumerable<int> RelevantCareerMarks(
            (string Unit, int[] Marks, int Interval, int Divisor, bool RookieFirst) rule,
            int before, int after, int previewMargin)
        {
            if (rule.Interval <= 0)
            {
                foreach (int mark in rule.Marks) yield return mark;
                yield break;
            }

            // Only inspect boundaries within range of this game's achievement or preview.
            long limit = (long)after / rule.Divisor + previewMargin;
            long first = ((long)before / rule.Divisor / rule.Interval + 1) * rule.Interval;
            for (long mark = first; mark <= limit && mark <= int.MaxValue / rule.Divisor; mark += rule.Interval)
                yield return (int)mark;
        }
        private static int[] CareerValues(BattingLine b, PitchingLine p, int games)
            => new[] { b?.H ?? 0, b?.HR ?? 0, b?.RBI ?? 0, b?.R ?? 0, b?.SB ?? 0, games,
                p?.W ?? 0, p?.K ?? 0, p?.Saves ?? 0, p?.Holds ?? 0, p?.Outs ?? 0 };

        private static IEnumerable<FeatureDelta> GameDeltas(BallGame game)
        {
            IEnumerable<FeatureDelta> Side(int club, IEnumerable<BattingLine> bats, IEnumerable<PitchingLine> arms)
            {
                foreach (var b in bats.Where(x => x.Player != null))
                    yield return new FeatureDelta { Player=b.Player, Game=game, ClubId=club, Values=CareerValues(b,null,1) };
                foreach (var a in arms.Where(x => x.Player != null))
                    yield return new FeatureDelta { Player=a.Player, Game=game, ClubId=club, Values=CareerValues(null,a,1) };
            }
            return Side(game.Away.Id, game.AwayBatters, game.AwayPitchers)
                .Concat(Side(game.Home.Id, game.HomeBatters, game.HomePitchers));
        }

        private static string ScoreLine(GameSession s, BallGame g) =>
            Club(s, g.Away.Id) + " " + g.AwayRuns + ":" + g.HomeRuns + " " + Club(s, g.Home.Id);

        private sealed class NewsCareerIndex
        {
            private LeagueSimulation _league;
            private LeagueSeason _current;
            private int _seasonCount;
            private readonly Dictionary<PlayerData, PriorCareer> _players = new();

            public sealed class PriorCareer
            {
                public readonly List<LeagueSeason> Seasons = new();
                public readonly int[] Marks = new int[CareerMarks.Length];
                public int BattingGames, PitchingGames;
                public bool TitlesChecked;
            }

            public PriorCareer Get(LeagueSimulation league, PlayerData player)
            {
                if (_league != league || _current != league.Current || _seasonCount != league.Seasons.Count)
                {
                    _players.Clear(); _league = league; _current = league.Current; _seasonCount = league.Seasons.Count;
                }
                if (_players.TryGetValue(player, out var value)) return value;
                value = new PriorCareer();
                // Completed seasons are immutable; the current season is always
                // read live. Only players appearing in this year's news are indexed.
                foreach (var season in league.Seasons)
                {
                    if (season == _current) continue;
                    var record = season.Record(player);
                    if (record == null) continue;
                    value.Seasons.Add(season);
                    value.BattingGames += record.BattingGames;
                    value.PitchingGames += record.PitchingGames;
                    var marks = CareerValues(record.Batting, record.Pitching, record.BattingGames + record.PitchingGames);
                    for (int i = 0; i < marks.Length; i++) value.Marks[i] += marks[i];
                }
                _players.Add(player, value);
                return value;
            }
        }

        private int[] CurrentCareerMarks(GameSession s, PlayerData player)
        {
            var prior = Runtime.Careers.Get(s.League, player);
            var sum = (int[])prior.Marks.Clone();
            var record = s.League.Current.Record(player);
            if (record != null)
            {
                var marks = CareerValues(record.Batting, record.Pitching, record.BattingGames + record.PitchingGames);
                for (int i = 0; i < sum.Length; i++) sum[i] += marks[i];
            }
            return sum;
        }

        private void PublishCareerMilestones(GameSession s, List<FeatureDelta> delta)
        {
            // LeagueSeason contains completed regular season totals including this
            // interval already. Subtract only the newly completed regular games,
            // then replay their real deltas in chronological order to find the
            // exact crossing date (also works when quick progress spans weeks).
            var rolling = new Dictionary<PlayerData, int[]>();
            foreach (var d in delta)
            {
                if (!rolling.TryGetValue(d.Player, out var sum))
                {
                    sum = CurrentCareerMarks(s, d.Player);
                    rolling.Add(d.Player, sum);
                }
                for (int i = 0; i < sum.Length; i++) sum[i] -= d.Values[i];
            }
            foreach (var d in delta)
            {
                var sum = rolling[d.Player];
                var reached = new List<string>();
                var updated = new List<string>();
                for (int i = 0; i < sum.Length; i++)
                {
                    int before = sum[i]; sum[i] += d.Values[i];
                    if (d.Values[i] <= 0 || before < 0) continue;
                    var rule = CareerMarks[i];
                    int reachedBefore = reached.Count;
                    // Do not call the first recorded hit of a pre-existing veteran
                    // a debut. Only locally drafted rookies get first-career news.
                    if (rule.RookieFirst && d.ClubId == 0 && d.Player.DraftEntrySeason > 0 && before == 0)
                        reached.Add("첫 " + rule.Unit);
                    int margin=i==0?25:i==1?5:i==6?3:i==7?20:i==8?5:0;
                    foreach (int mark in RelevantCareerMarks(rule, before, sum[i], margin))
                    {
                        if (before < mark * rule.Divisor && sum[i] >= mark * rule.Divisor)
                            reached.Add(mark.ToString("N0") + rule.Unit);
                        bool major=i==0?mark>=1000:i==1||i==6||i==8?mark>=100:i==7&&mark>=1000;
                        if(margin>0&&major&&d.ClubId==0&&before<(mark-margin)*rule.Divisor&&sum[i]>=(mark-margin)*rule.Divisor&&sum[i]<mark*rule.Divisor)
                            Publish(d.Game.Date,NewsCategory.League,"기록 도전 · "+d.Player.Name+", 통산 "+mark.ToString("N0")+rule.Unit+" 눈앞",
                                "실제 경기 종료 집계 기준 "+(sum[i]/rule.Divisor).ToString("N0")+rule.Unit+". 대기록까지 "+
                                (mark-sum[i]/rule.Divisor)+rule.Unit+" 남았다.\n"+ScoreLine(s,d.Game),d.ClubId,true,game:d.Game,player:d.Player);
                    }
                    if (reached.Count > reachedBefore)
                        updated.Add(rule.Unit + " " + (rule.Divisor == 3 ? (sum[i] / 3) + "." + (sum[i] % 3) : sum[i].ToString("N0")));
                }
                if (reached.Count == 0) continue;
                string achievement = string.Join(" · ", reached);
                string player = d.Player.Name, club = Club(s, d.ClubId);
                string headline = player + ", 통산 " + achievement + " 달성";
                string match = ScoreLine(s, d.Game);
                string line = d.Player.IsPitcher
                    ? "이날 투구 기록: " + (d.Values[10] / 3) + "." + d.Values[10] % 3 + "이닝 / " + d.Values[7] + "탈삼진"
                    : "이날 타격 기록: " + d.Values[0] + "안타 / " + d.Values[1] + "홈런 / " + d.Values[2] + "타점";
                Publish(d.Game.Date, NewsCategory.League, headline,
                    club + "의 " + player + " 선수가 " + d.Game.Date.ToString("M월 d일") + " 경기에서 " + achievement +
                    " 고지에 올랐다. 경기 결과는 " + match + ".\n\n" + line + "\n달성 직후 통산: " + string.Join(", ", updated) +
                    "\n\n게임 내 1군 정규시즌 누적 기록 기준이며, 기록은 선수 커리어에서 확인할 수 있다.",
                    d.ClubId, d.Game.Involves(0), game: d.Game, player: d.Player);
            }
        }

        private sealed class FeatureStory
        {
            public int Priority, ClubId;
            public string Title, Body;
            public BallGame Game;
            public PlayerData Player;
        }

        private static IEnumerable<FeatureStory> HighlightStories(GameSession s, BallGame g)
        {
            string score = ScoreLine(s,g);
            FeatureStory Story(int priority, int club, string title, string body, PlayerData player = null)
                => new FeatureStory { Priority=priority, ClubId=club, Title=title, Body=body + "\n\n최종 경기 결과: " + score, Game=g, Player=player };
            if (g.TacticalReport != null)
                foreach (var e in g.TacticalReport.Events.Where(x => x.Kind != null && x.Kind.StartsWith("주목:", StringComparison.Ordinal)))
                {
                    string kind=e.Kind.Substring(3);
                    var hitter=e.Outgoing;
                    if (hitter == null) continue;
                    int priority=kind.StartsWith("끝내기") ? 105 : kind.Contains("만루홈런") ? 98 : 70;
                    string context=kind.StartsWith("끝내기") ? "홈 팀이 마지막 공격에서 승부를 끝냈다." :
                        kind.Contains("만루홈런") ? "주자 세 명과 타자가 모두 홈을 밟았다." :
                        "경기 후반 열세를 뒤집는 득점이 터졌다.";
                    yield return Story(priority,e.ClubId,hitter.Name + ", " + kind + "으로 경기의 흐름을 바꾸다",context + "\n" + e.Detail,hitter);
                }

            IEnumerable<FeatureStory> Side(int club, List<BattingLine> bats, List<PitchingLine> arms, int allowed, bool won)
            {
                foreach (var b in bats.Where(x => x.Player != null))
                {
                    bool cycle=b.Singles>0 && b.Doubles>0 && b.Triples>0 && b.HR>0;
                    string feat=cycle ? "사이클링 히트" : b.HR>=3 ? b.HR+"홈런" : b.H>=5 ? b.H+"안타" :
                        b.RBI>=6 ? b.RBI+"타점" : b.SB>=3 ? b.SB+"도루" :
                        club==0 && b.HR>=2 ? "멀티홈런" : club==0 && b.H>=4 ? b.H+"안타" : null;
                    if (feat != null)
                    {
                        int priority=cycle?130:b.HR>=3?112:b.H>=5?91:b.RBI>=6?87:b.SB>=3?84:64;
                        yield return Story(priority,club,b.Player.Name + ", " + feat + " 맹활약",
                            Club(s,club)+"의 "+b.Player.Name+"이 한 경기에서 "+feat+"을 기록했다.\n"+b.AB+"타수 "+b.H+"안타 ("+
                            b.Doubles+"개의 2루타, "+b.Triples+"개의 3루타, "+b.HR+"홈런) / "+b.RBI+"타점 / "+b.SB+"도루.",b.Player);
                    }
                    var field=b.Defense;
                    if (club==0 && field!=null && field.RangeRuns+field.SecondaryRuns>=2.0f)
                        yield return Story(66,club,b.Player.Name+", 수비로 만든 기여",
                            "공식 경기의 수비 집계에서 "+b.Player.Name+"의 수비 기여가 "+(field.RangeRuns+field.SecondaryRuns).ToString("+0.0;-0.0;0.0")+
                            "점으로 기록됐다. 범위 수비와 송구·주루 저지 기여를 합산한 값이다.",b.Player);
                }
                foreach(var a in arms.Where(x=>x.Player!=null))
                {
                    bool complete=arms.Count==1 && a.Starts>0 && a.Outs>=27;
                    string feat=complete&&a.H==0?"노히트 완투":complete&&allowed==0&&won?"완봉승":
                        complete?"완투":a.K>=12||club==0&&a.K>=10?a.K+"탈삼진":null;
                    if(feat==null) continue;
                    yield return Story(complete&&a.H==0?135:complete&&allowed==0&&won?113:complete?86:a.K>=12?96:70,
                        club,a.Player.Name+", "+feat+" 기록",
                        Club(s,club)+"의 "+a.Player.Name+"이 "+a.IP+"이닝 "+a.H+"피안타 "+a.R+"실점, "+a.K+"탈삼진을 기록했다."+
                        (complete?" 선발투수가 경기 종료까지 마운드를 지켰다.":""),a.Player);
                }
                if (arms.Count>1 && arms.Sum(a=>a.Outs)>=27 && arms.Sum(a=>a.H)==0)
                    yield return Story(128,club,Club(s,club)+", 팀 합작 노히트 경기",
                        "투수 "+arms.Count+"명이 "+(arms.Sum(a=>a.Outs)/3)+"이닝 이상을 합작하며 상대 타선에 안타를 허용하지 않았다.");
            }
            foreach(var story in Side(g.Away.Id,g.AwayBatters,g.AwayPitchers,g.HomeRuns,g.AwayRuns>g.HomeRuns)) yield return story;
            foreach(var story in Side(g.Home.Id,g.HomeBatters,g.HomePitchers,g.AwayRuns,g.HomeRuns>g.AwayRuns)) yield return story;
            if(g.AwayRuns!=g.HomeRuns)
            {
                bool home=g.HomeRuns>g.AwayRuns;
                int winner=home?g.Home.Id:g.Away.Id;
                int away=0, host=0, deficit=0;
                for(int i=0;i<g.AwayInnings.Count;i++)
                {
                    away+=Math.Max(0,g.AwayInnings[i]); deficit=Math.Max(deficit,home?away-host:host-away);
                    if(i<g.HomeInnings.Count) host+=Math.Max(0,g.HomeInnings[i]);
                    deficit=Math.Max(deficit,home?away-host:host-away);
                }
                if(deficit>=5)
                    yield return Story(82,winner,Club(s,winner)+", "+deficit+"점 차 열세 극복",
                        "이닝별 득점 기록상 최대 "+deficit+"점 차로 뒤졌지만 마지막에는 승리했다. 최대 점수 차는 이닝 종료 및 초·말 집계 기준이다.");
                if(g.AwayInnings.Count>=10)
                    yield return Story(55,winner,Club(s,winner)+", 연장 접전 끝 승리",g.AwayInnings.Count+"회까지 이어진 접전에서 승패가 갈렸다.");
                if(Math.Abs(g.HomeRuns-g.AwayRuns)>=10)
                    yield return Story(52,winner,Club(s,winner)+", 타선 폭발로 대승","최종 "+Math.Abs(g.HomeRuns-g.AwayRuns)+"점 차로 경기를 마쳤다.");
            }
        }

        private void PublishHighlights(GameSession s, List<BallGame> games)
        {
            // A daily editorial budget keeps long simulations readable; rare feats
            // such as a cycle, no-hit game, three-homer night or walk-off always qualify.
            foreach (var day in games.Where(g=>g.Played&&!g.Forfeit&&!g.IsFutures).GroupBy(g=>g.Date.Date))
            {
                var stories = day.SelectMany(g=>HighlightStories(s,g)).OrderByDescending(x=>x.Priority).ToList();
                var chosen = stories.Where(x=>x.Priority>=105)
                    .Concat(stories.Where(x=>x.Game.Involves(0)).GroupBy(x=>x.Game).Select(g=>g.First()))
                    .Concat(stories.Where(x=>!x.Game.Involves(0)).Take(1)).Distinct();
                foreach(var x in chosen)
                    Publish(x.Game.Date,NewsCategory.League,x.Title,x.Body,x.ClubId,x.Game.Involves(0),game:x.Game,player:x.Player);
            }
        }

        private void PublishAttendance(GameSession s, DateTime from, DateTime date, List<BallGame> games)
        {
            foreach(var year in games.Where(g=>g.Played&&!g.Forfeit&&!g.IsFutures&&g.PostseasonStage==-1&&g.Business!=null).GroupBy(g=>g.Date.Year))
            {
                var season=s.League.Seasons.FirstOrDefault(x=>x.Year==year.Key);
                if(season==null) continue;
                var past=season.Schedule.Where(g=>g.Played&&!g.Forfeit&&g.Business!=null&&g.Date<from).ToList();
                var attendance=past.GroupBy(g=>g.Home.Id).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Business.Attendance));
                var firstSellout=new HashSet<int>(past.Where(g=>g.Business.SoldOut).Select(g=>g.Home.Id));
                foreach(var g in year.OrderBy(x=>x.Date))
                {
                    int id=g.Home.Id, before=attendance.TryGetValue(id,out var count)?count:0, after=before+g.Business.Attendance;
                    attendance[id]=after;
                    if(g.Business.SoldOut&&firstSellout.Add(id)&&_keys.Add("promo:sellout:"+year.Key+":"+id))
                        Promotion(s,g.Date,id,Club(s,id)+", 시즌 첫 홈경기 매진",
                            "홈경기에 "+g.Business.Attendance.ToString("N0")+"명의 팬이 입장해 당시 "+g.Business.Capacity.ToString("N0")+
                            "석이 모두 찼다.\n\n경기 결과: "+ScoreLine(s,g),g);
                    foreach(int mark in new[]{500000,1000000,1500000,2000000,2500000,3000000})
                        if(before<mark&&after>=mark&&_keys.Add("promo:attendance:"+year.Key+":"+id+":"+mark))
                            Promotion(s,g.Date,id,Club(s,id)+", 시즌 홈 누적 "+mark.ToString("N0")+" 관중 돌파",
                                "정규시즌 홈 누적 입장 관중이 "+after.ToString("N0")+"명을 기록했다. 이날 관중은 "+
                                g.Business.Attendance.ToString("N0")+"명으로 집계됐다.",g);
                }
            }
            // Monthly PR uses completed actual months, not predicted attendance.
            for(var next=new DateTime(from.Year,from.Month,1).AddMonths(1); next<=date.Date;next=next.AddMonths(1))
            {
                var month=next.AddMonths(-1);
                var all=s.League.Clubs.Select(c=>s.Business.ActualMonth(month.Year,month.Month,c.Id)).Where(m=>m.HomeGames>0).ToList();
                var own=all.FirstOrDefault(m=>m.ClubId==0);
                var leader=all.OrderByDescending(m=>m.AverageAttendance).ThenBy(m=>m.ClubId).FirstOrDefault();
                foreach(var m in new[]{own,leader}.Where(m=>m!=null).Distinct())
                {
                    if(!_keys.Add("promo:month:"+month.Year+":"+month.Month+":"+m.ClubId)) continue;
                    string club=Club(s,m.ClubId);
                    Promotion(s,next,m.ClubId,club+", "+month.Month+"월 홈 관중 결산",
                        month.Month+"월 "+m.HomeGames+"번의 홈경기에 "+m.Attendance.ToString("N0")+"명이 입장했다. 경기당 평균 "+
                        m.AverageAttendance.ToString("N0")+"명, 매진 "+m.Sellouts+"회, 좌석 점유율 "+(100*m.Occupancy).ToString("0.0")+
                        "%를 기록했다."+(m.ClubId==leader?.ClubId?"\n\n이달 경기당 평균 홈 관중 리그 1위.":""));
                }
            }
        }

        private void PublishFeatureNews(GameSession s, DateTime from, DateTime date, List<BallGame> games, List<FeatureDelta> regularDeltas)
        {
            PublishCareerMilestones(s,regularDeltas);
            PublishHighlights(s,games);
            PublishAttendance(s,from,date,games);
        }
    }
}
