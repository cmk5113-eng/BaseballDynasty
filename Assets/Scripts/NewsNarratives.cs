using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed partial class NewsroomData
    {
        private void TitleArticle(GameSession s,PlayerData player,IReadOnlyList<PlayerTitleRecord> titles,DateTime date,BallGame game=null)
        {
            if(titles.Count==0)return;
            var lead=titles.OrderByDescending(t=>t.Priority).First();
            Publish(date,NewsCategory.League,player.Name+", 「"+lead.Name+"」 칭호 획득"+(titles.Count>1?" 외 "+(titles.Count-1)+"개":""),
                string.Join("\n",titles.Select(t=>"「"+t.Name+"」 — "+t.Reason))+
                "\n\n획득한 칭호는 선수 프로필에 영구 기록되며 능력치에는 영향을 주지 않는다.",
                lead.ClubId,game!=null&&game.Involves(0),game:game,player:player);
        }

        private void PublishTitleNews(GameSession s,DateTime from,DateTime date,List<BallGame> games)
        {
            var players=new HashSet<PlayerData>();
            foreach(var g in games.Where(g=>!g.IsFutures&&!g.Forfeit&&g.Played).OrderBy(g=>g.Date))
            {
                foreach(var feat in PlayerTitles.GameFeats(g))
                    TitleArticle(s,feat.Player,new[]{feat.Title},g.Date,g);
                foreach (var b in g.AwayBatters) if (b.Player != null) players.Add(b.Player);
                foreach (var a in g.AwayPitchers) if (a.Player != null) players.Add(a.Player);
                foreach (var b in g.HomeBatters) if (b.Player != null) players.Add(b.Player);
                foreach (var a in g.HomePitchers) if (a.Player != null) players.Add(a.Player);
            }
            // Monthly roster checks also cover off-field popularity and tenure,
            // while awards and memorial honors are refreshed even without a game.
            bool initialize=_keys.Add("titles:initialized");
            if(from.Month!=date.Month || from.Year!=date.Year || initialize)
                foreach(var club in s.League.Clubs)
                    foreach(var player in RosterManagement.Players(club.Roster))players.Add(player);
            foreach(var year in s.League.Seasons.Where(y=>y.Year>=from.Year&&y.Year<=date.Year&&y.Awards!=null))
                if(from<new DateTime(year.Year,11,20)&&date>=new DateTime(year.Year,11,20))
                    foreach(var award in year.Awards.Awards)
                        foreach(var winner in award.Winners)players.Add(winner.Player);
            foreach(var r in s.Career.Retirements.Where(r=>r.Date>=from&&r.Date<=date))players.Add(r.Player);
            foreach(var r in s.Career.JerseyHonors.Where(r=>r.Date>=from&&r.Date<=date))players.Add(r.Player);
            foreach(var r in s.Career.HallOfFame.Where(r=>r.Date>=from&&r.Date<=date))players.Add(r.Player);
            foreach(var player in players.Where(p=>p!=null))
                TitleArticle(s,player,EvaluateNewsTitles(s,player,date),date);
        }

        private List<PlayerTitleRecord> EvaluateNewsTitles(GameSession s, PlayerData player, DateTime date)
        {
            var current = s.League.Current;
            var prior = Runtime.Careers.Get(s.League, player);
            var careerSeasons = prior.Seasons.Concat(new[] { current });
            // The title list is permanent. Past season criteria/awards cannot
            // change after the year closes. Re-evaluate current season live.
            // For a historical date, evaluate all applicable years as before.
            bool currentDate = date.Year >= current.Year;
            var titleSeasons = prior.TitlesChecked && currentDate ? new[] { current } : careerSeasons;
            var earned = PlayerTitles.Evaluate(s, player, date, CareerData.TotalsForSeasons(careerSeasons, player), titleSeasons);
            if (currentDate) prior.TitlesChecked = true;
            return earned;
        }

        private void PublishRetirementFeature(GameSession s,RetirementRecord r)
        {
            if (r.Player?.OverTenWar != true) return;
            var total=CareerData.Totals(s.League,r.Player);
            if(!total.Played)return;
            bool own=r.LastClubId==0||CareerData.Totals(s.League,r.Player,0).Played;
            var titles=PlayerTitles.Earned(r.Player);
            Publish(r.Date,NewsCategory.League,"은퇴 특집 · "+r.Player.Name+", 그라운드를 떠나다",
                r.Age+"세의 "+r.Player.Name+" 선수가 현역 생활을 마쳤다. 마지막 소속: "+Club(s,r.LastClubId)+
                ".\n\n게임 내 기록: "+total.FirstYear+"~"+total.LastYear+" ("+total.Seasons+"시즌)\n"+total.Brief+
                "\nMVP "+total.MvpAwards+"회 / 신인상 "+total.RookieAwards+"회"+
                (titles.Count>0?"\n주요 칭호: "+string.Join(", ",titles.Take(5).Select(t=>t.Name)):"")+
                "\n\n은퇴 이유: "+(r.Reason??"기록 없음")+". 공식 성적은 커리어 기록실에 남는다.",r.LastClubId,own,player:r.Player);
        }

        private void PublishDebutStories(GameSession s,List<FeatureDelta> regularDeltas)
        {
            foreach(var group in regularDeltas.GroupBy(d=>d.Player))
            {
                var entries=group.ToList();var first=entries[0];var player=first.Player;
                // Debut detection needs only appearance counts, not a complete
                // batting/pitching/defense career rollup for every player each game.
                int newGames = entries.Select(d=>d.Game).Distinct().Count();
                var prior = Runtime.Careers.Get(s.League, player);
                var current = s.League.Current.Record(player);
                int played = player.IsPitcher
                    ? prior.PitchingGames + (current?.PitchingGames ?? 0)
                    : prior.BattingGames + (current?.BattingGames ?? 0);
                if (played != newGames) continue;
                // Confirm 2nd-team experience BEFORE the game, not from a later quick-progress result.
                int futuresGames=0;
                foreach(var y in s.League.Futures.Seasons.Where(y=>y.Year<=first.Game.Date.Year))
                {
                    var record=y.Record(player);
                    if(record==null)continue;
                    if(y.Year<first.Game.Date.Year)
                        futuresGames+=record.BattingGames+record.PitchingGames;
                    else
                        futuresGames+=y.Schedule.Count(g=>g.Played&&!g.Forfeit&&g.Date<first.Game.Date&&Appeared(g,player));
                }
                bool farm=futuresGames>=20;
                if(!farm && player.DraftEntrySeason<=0)continue;
                if(first.ClubId!=0&&!farm)continue;
                Publish(first.Game.Date,NewsCategory.League,player.Name+(farm?", 퓨처스에서 1군 무대로":", 프로 1군 첫 출전"),
                    Club(s,first.ClubId)+"의 "+player.Name+"이 게임 내 첫 1군 정규시즌 경기를 치렀다."+
                    (farm?"\n이전 퓨처스리그 출전 "+futuresGames+"경기. 2군에서 쌓은 경험을 1군에서 시험받게 됐다.":"\n"+player.DraftEntrySeason+"년 드래프트 입단 선수.")+
                    "\n경기 결과: "+ScoreLine(s,first.Game),first.ClubId,first.Game.Involves(0),game:first.Game,player:player);
            }
        }

        private static bool Appeared(BallGame game,PlayerData player) =>
            game.AwayBatters.Any(b=>b.Player==player)||game.HomeBatters.Any(b=>b.Player==player)||
            game.AwayPitchers.Any(a=>a.Player==player)||game.HomePitchers.Any(a=>a.Player==player);

        private void PublishComebackStories(GameSession s,List<BallGame> games,DateTime from,DateTime date)
        {
            var regular=games.Where(g=>g.Played&&!g.Forfeit&&!g.IsFutures&&g.PostseasonStage==-1).OrderBy(g=>g.Date).ToList();
            if(regular.Count==0)return;
            var index = Runtime;
            var history = s.Injuries.History;
            var candidates = index.Comebacks;
            if (from < index.ComebackFrom) candidates.Reset();
            index.ComebackFrom = from;
            DateTime earliest = from.AddDays(-120);
            candidates.Append(history, i => !_keys.Contains("feature:comeback:" + i));
            candidates.Indices.RemoveAll(i =>
            {
                var injury=history[i];
                var actual = injury.ActualReturn;
                if (injury.Player == null) return true;
                if (!actual.HasValue || actual.Value >= date) return false;
                if (actual.Value < earliest || actual.Value-injury.Start < TimeSpan.FromDays(30)) return true;
                string key="feature:comeback:"+i;
                if(_keys.Contains(key))return true;
                DateTime back=injury.ActualReturn.Value;
                var game=regular.FirstOrDefault(g=>g.Date>=back&&Appeared(g,injury.Player));
                if(game==null)return false;
                // Do not mistake a second game after recovery for the comeback game.
                if(Games(s,back,game.Date).Any(g=>!g.Forfeit&&!g.IsFutures&&g.PostseasonStage==-1&&Appeared(g,injury.Player)))
                    {_keys.Add(key);return true;}
                var d=GameDeltas(game).First(x=>x.Player==injury.Player);
                _keys.Add(key);
                Publish(game.Date,NewsCategory.Medical,injury.Player.Name+", 장기 부상 딛고 1군 복귀",
                    injury.Diagnosis+"으로 "+(back-injury.Start).Days+"일간 출전 제한을 받았던 선수가 실제 1군 경기에 돌아왔다."+
                    "\n복귀 경기: "+ScoreLine(s,game)+"\n"+(injury.Player.IsPitcher?d.Values[7]+"탈삼진":d.Values[0]+"안타 / "+d.Values[2]+"타점"),
                    d.ClubId,game.Involves(0),game:game,player:injury.Player);
                return true;
            });
        }

        private void PublishRivalryStories(GameSession s,List<BallGame> games)
        {
            foreach(var g in games.Where(g=>g.Played&&!g.Forfeit&&!g.IsFutures&&g.Involves(0)&&Math.Abs(g.HomeRuns-g.AwayRuns)<=1).OrderBy(g=>g.Date))
            {
                int other=g.Home.Id==0?g.Away.Id:g.Home.Id;
                string key="feature:rival:"+other+":"+g.Date.ToString("yyyyMM");
                if(_keys.Contains(key))continue;
                var rivalry=RivalryData.Summary(s.League,0,other,g.Date);
                if(rivalry.Intensity<45)continue;
                _keys.Add(key);
                Publish(g.Date,NewsCategory.League,"라이벌 열전 · "+s.ClubName+" vs "+Club(s,other),
                    "경기 전 양 구단 라이벌 지수 "+rivalry.Intensity+" ("+rivalry.Label+"), 상대 전적 "+rivalry.Wins+"승 "+
                    rivalry.Losses+"패 "+rivalry.Ties+"무.\n이번에도 1점 이내의 접전이 펼쳐졌다.\n"+ScoreLine(s,g),other,true,game:g);
            }
        }

        private void PublishMonthlyNarratives(GameSession s,DateTime from,DateTime date)
        {
            foreach(var season in s.League.Seasons.Where(y=>y.Year>=from.Year&&y.Year<=date.Year))
            for(int month=3;month<=9;month++)
            {
                var issued=new DateTime(season.Year,month,1).AddMonths(1);
                if(issued<=from.Date||issued>date.Date)continue;
                var current=season.Schedule.Where(g=>g.Date.Month==month).ToList();
                if(current.Count==0||current.Any(g=>!g.Played)||!_keys.Add("feature:monthly:"+season.Year+":"+month))continue;
                var records=ChampionshipAwards.Collect(current.Where(g=>!g.Forfeit));
                var prior=ChampionshipAwards.Collect(season.Schedule.Where(g=>g.Played&&!g.Forfeit&&g.Date.Month==month-1));
                // A true improvement story requires two sufficiently large samples.
                var improved=records.Values.Where(r=>prior.ContainsKey(r.Player)).Select(r=>{
                    var old=prior[r.Player];bool arm=r.Player.IsPitcher;
                    bool eligible=arm?r.Pitching.Outs>=54&&old.Pitching.Outs>=54:r.Batting.PA>=50&&old.Batting.PA>=50;
                    float gain=arm?old.Pitching.ERA-r.Pitching.ERA:r.Batting.OPS-old.Batting.OPS;
                    bool good=arm?r.Pitching.ERA<=3.5f&&gain>=2f:r.Batting.OPS>=.8f&&gain>=.2f;
                    return new { Record=r, Old=old, Eligible=eligible&&good, Score=arm?gain/8f:gain };
                }).Where(x=>x.Eligible).OrderByDescending(x=>x.Score).ThenBy(x=>x.Record.Player.Name).FirstOrDefault();
                if(improved!=null)
                {
                    var r=improved.Record;var old=improved.Old;bool arm=r.Player.IsPitcher;
                    Publish(issued,NewsCategory.League,month+"월의 반전 · "+r.Player.Name,
                        "지난달과 이번 달의 실제 1군 정규시즌 기록 비교.\n"+(arm?"ERA "+old.Pitching.ERA.ToString("0.00")+" → "+r.Pitching.ERA.ToString("0.00"):
                        "OPS "+old.Batting.OPS.ToString("0.000")+" → "+r.Batting.OPS.ToString("0.000"))+
                        "\n"+ChampionshipAwards.Summary(r)+"\n두 달 모두 최소 출전 표본을 충족했다.",r.LastClubId,player:r.Player);
                }
                var young=records.Values.Where(r=>r.Player.Age<=25&&(r.Player.IsPitcher?r.Pitching.Outs>=54&&r.Pitching.ERA<=3.0f:
                    r.Batting.PA>=50&&r.Batting.OPS>=.850f)).OrderByDescending(r=>ChampionshipAwards.Value(r,.32f,4.3f)).ThenBy(r=>r.Player.Name).FirstOrDefault();
                if(young!=null)
                    Publish(issued,NewsCategory.League,"주목할 신예 · "+young.Player.Name,
                        month+"월 "+Club(s,young.LastClubId)+"의 "+young.Player.Age+"세 선수가 두각을 나타냈다.\n"+
                        ChampionshipAwards.Summary(young)+"\n이번 달 출전 "+(young.Player.IsPitcher?young.PitchingGames:young.BattingGames)+"경기.",young.LastClubId,player:young.Player);
                // Compare real playing time, without inventing a coach's decision or a personal feud.
                var transition=(from newer in records.Values
                    where newer.LastClubId==0&&newer.Player.Age<=25&&!newer.Player.IsPitcher&&newer.Batting.PA>=60
                    from older in prior.Values
                    where older.LastClubId==0&&older.Player.Age>=32&&!older.Player.IsPitcher&&older.Player.PrimaryPosition==newer.Player.PrimaryPosition&&older.Batting.PA>=60
                    let now=records.ContainsKey(older.Player)?records[older.Player].Batting.PA:0
                    let before=prior.ContainsKey(newer.Player)?prior[newer.Player].Batting.PA:0
                    where newer.Batting.PA>=before+30&&now<=older.Batting.PA-30
                    orderby newer.Batting.PA-before+older.Batting.PA-now descending
                    select new { Newer=newer,Older=older,Now=now,Before=before }).FirstOrDefault();
                if(transition!=null)
                    Publish(issued,NewsCategory.Club,"세대교체의 신호 · "+transition.Newer.Player.PrimaryPosition+" 출전 경쟁",
                        transition.Newer.Player.Name+" ("+transition.Newer.Player.Age+"세) 타석 "+transition.Before+" → "+transition.Newer.Batting.PA+
                        "\n"+transition.Older.Player.Name+" ("+transition.Older.Player.Age+"세) 타석 "+transition.Older.Batting.PA+" → "+transition.Now+
                        "\n동일 주포지션 선수의 월별 전체 타석 변화다. 보직이나 감독의 의도는 단정하지 않는다.",0,true,player:transition.Newer.Player);
                Publish(issued,NewsCategory.Club,"팬 여론 리포트 · "+month+"월",
                    "홍보실 집계 시점의 구단 여론 "+PublicApproval.ToString("0.0")+" / 100 ("+ApprovalLabel(PublicApproval)+
                    ")\n팬 충성도 "+s.Business.Own.Loyalty.ToString("0.0")+" / 100.\n시뮬레이션 내부 지표이며 실제 설문이나 팬 발언을 생성한 것은 아니다.",0,true);
            }
            foreach(var season in s.League.Seasons.Where(y=>y.Year>=from.Year&&y.Year<=date.Year))
            {
                var issued=PlayerHonors.AllStarDate(season.Year);
                if(issued<=from.Date||issued>date.Date)continue;
                var firstHalf=season.Schedule.Where(g=>g.Date<issued).ToList();
                if(firstHalf.Count==0||firstHalf.Any(g=>!g.Played)||!_keys.Add("feature:half:"+season.Year))continue;
                var team=firstHalf.Where(g=>g.Involves(0)).ToList();
                Publish(issued,NewsCategory.Club,"전반기 결산 · "+s.ClubName,
                    "올스타 선정일 이전 정규시즌 "+team.Count+"경기: "+team.Count(g=>g.ResultFor(0)>0)+"승 "+
                    team.Count(g=>g.ResultFor(0)<0)+"패 "+team.Count(g=>g.ResultFor(0)==0)+"무.\n전반기 성적을 확인하고 후반기 선수단 운영을 준비할 시점이다.",0,true);
            }
            foreach(var season in s.League.Seasons.Where(y=>y.Year>=from.Year&&y.Year<=date.Year&&y.Awards!=null))
            {
                var issued=new DateTime(season.Year,11,20);
                if(issued<=from.Date||issued>date.Date||!_keys.Add("feature:season:"+season.Year))continue;
                var mvp=season.Awards.Mvp;var rookie=season.Awards.Rookie;
                Publish(issued,NewsCategory.League,season.Year+" 시즌 결산 · 기억할 선수들",
                    "정규시즌 시상식에서 선정된 실제 수상자.\n"+(mvp==null?"MVP 없음":"MVP "+mvp.Player.Name+" — "+ChampionshipAwards.Summary(mvp))+
                    "\n"+(rookie==null?"신인상 없음":"신인상 "+rookie.Player.Name+" — "+ChampionshipAwards.Summary(rookie)),mvp?.LastClubId??-1,
                    mvp?.LastClubId==0||rookie?.LastClubId==0,player:mvp?.Player);
            }
        }

        private void PublishMarketPreview(GameSession s,DateTime date)
        {
            if(!FAMarket.IsOpen(date))return;
            var candidates=s.FreeAgents.Candidates.Where(c=>c.Player!=null&&c.Asking!=null)
                .OrderByDescending(c=>c.Asking.Guaranteed).ThenBy(c=>c.Player.Name).Take(3).ToList();
            if(candidates.Count==0)return;
            int window=date.Month>=12?date.Year+1:date.Year;
            if(!_keys.Add("feature:market-preview:"+window))return;
            foreach(var c in candidates)
                Publish(date,NewsCategory.Market,"FA 시장의 주목할 선수 · "+c.Player.Name,
                    "실제 FA 시장에 등록된 "+c.Grade+"등급 후보.\n이전 계약 만료: "+c.PreviousContractEnd.ToString("yyyy.MM.dd")+
                    "\n희망 계약 "+c.Asking.Years+"년 / 보장액 "+c.Asking.Guaranteed.ToString("0.0")+"억.\n"+
                    "계약은 확정되지 않았으며 관심 구단이나 이적설을 임의로 만들지 않는다.",
                    c.IsOwn?0:(s.League.Clubs.FirstOrDefault(x=>x.Rival==c.Origin)?.Id??-1),c.IsOwn,player:c.Player);
        }

        private void PublishNarrativeNews(GameSession s,DateTime from,DateTime date,List<BallGame> games,List<FeatureDelta> regularDeltas)
        {
            PublishTitleNews(s,from,date,games);
            PublishDebutStories(s,regularDeltas);
            PublishComebackStories(s,games,from,date);
            PublishRivalryStories(s,games);
            PublishMonthlyNarratives(s,from,date);
            PublishMarketPreview(s,date);
        }
    }
}
