using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _careerTab, _careerSort;
        private bool _careerOwnOnly = true;
        private int _careerTableSort = -1;
        private bool _careerTableDescending = true;
        private int _hallReviewPage;
        private bool _hallOwnOnly;
        private CareerWarContext _historyWar;
        private LeagueSimulation _historyWarLeague;
        private int _historyWarSeasons=-1,_historyWarGames=-1,_historyWarFuturesGames=-1,_historyWarFuturesSeasons=-1;
        private int _clubHistoryId,_clubHistoryTab;

        private CareerWarContext HistoryWar()
        {
            var league=_session.League;
            if(_historyWar==null||_historyWarLeague!=league||_historyWarSeasons!=league.Seasons.Count||_historyWarFuturesSeasons!=league.Futures.Seasons.Count)
            {
                _historyWar=new CareerWarContext(league);_historyWarLeague=league;
            }
            else
            {
                if(_historyWarGames!=league.Current.GamesPlayed)_historyWar.InvalidateSeason(league.Current);
                if(_historyWarFuturesGames!=league.Futures.Current.GamesPlayed)_historyWar.InvalidateSeason(league.Futures.Current);
            }
            _historyWarSeasons=league.Seasons.Count;_historyWarGames=league.Current.GamesPlayed;
            _historyWarFuturesGames=league.Futures.Current.GamesPlayed;_historyWarFuturesSeasons=league.Futures.Seasons.Count;
            return _historyWar;
        }

        private sealed class ClubLegacyEntry
        {
            public PlayerData Player;
            public ClubCareerWar Performance;
            public int Level;
            public bool Current,Hall,Jersey;
        }

        // Only historical results are cached. Current roster membership and
        // franchise status are read live after every signing, release or trade.
        private readonly Dictionary<int,List<ClubLegacyEntry>> _clubLegacyCache=new();
        private LeagueSimulation _legacyLeague;
        private int _legacySeasons=-1,_legacyGames=-1,_legacyHall=-1,_legacyJersey=-1;
        private List<ClubLegacyEntry> ClubLegacyPlayers(int clubId)
        {
            var league=_session.League;var war=HistoryWar();var date=_session.Calendar.CurrentDate;
            if(_legacyLeague!=league||_legacySeasons!=league.Seasons.Count||_legacyGames!=league.Current.GamesPlayed||
                _legacyHall!=_session.Career.HallOfFame.Count||_legacyJersey!=_session.Career.JerseyHonors.Count)
            {
                _clubLegacyCache.Clear();_legacyLeague=league;
                _legacySeasons=league.Seasons.Count;_legacyGames=league.Current.GamesPlayed;
                _legacyHall=_session.Career.HallOfFame.Count;_legacyJersey=_session.Career.JerseyHonors.Count;
            }
            if(!_clubLegacyCache.TryGetValue(clubId,out var historical))
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                var clock=System.Diagnostics.Stopwatch.StartNew();
#endif
                var counts=new Dictionary<PlayerData,int>();
                foreach(var season in league.Seasons)
                    foreach(var r in season.Players.Values)
                        if(r.ClubSplits!=null&&r.ClubSplits.TryGetValue(clubId,out var split)&&CareerData.JerseyMeaningful(split))
                            counts[r.Player]=counts.TryGetValue(r.Player,out int count)?count+1:1;
                var jersey=new HashSet<PlayerData>(_session.Career.JerseyHonors.Where(h=>h.ClubId==clubId).Select(h=>h.Player));
                var hall=new HashSet<PlayerData>(_session.Career.HallOfFame.Where(h=>war.Representative(h.Player)?.ClubId==clubId).Select(h=>h.Player));
                var candidates=counts.Where(x=>x.Value>=5).Select(x=>x.Key).Concat(jersey).Concat(hall).Distinct();
                historical=new List<ClubLegacyEntry>();
                foreach(var player in candidates)
                {
                    var performance=war.ForClub(player,clubId);
                    int meaningful=performance?.MeaningfulSeasons??0;float value=performance?.War??0f;
                    var totals=CareerData.Totals(league,player,clubId);
                    bool relief=player.IsPitcher&&totals.PitchingGames>0&&totals.Pitching.Starts*2<totals.PitchingGames;
                    int level=jersey.Contains(player)||hall.Contains(player)||meaningful>=8&&value>=(relief?18f:30f)?2:
                        meaningful>=5&&value>=(relief?8f:12f)?1:0;
                    historical.Add(new ClubLegacyEntry{Player=player,Performance=performance,Level=level,Hall=hall.Contains(player),Jersey=jersey.Contains(player)});
                }
                _clubLegacyCache.Add(clubId,historical);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log("[ClubHistory] rebuilt club "+clubId+" in "+clock.ElapsedMilliseconds+" ms");
#endif
            }
            var current=new HashSet<PlayerData>(RosterManagement.Players(league.Clubs[clubId].Roster).Where(p=>TeamCulture.Member(p,date)));
            var entries=new List<ClubLegacyEntry>();
            var included=new HashSet<PlayerData>();
            int CurrentLevel(PlayerData p)=>current.Contains(p)&&p.ClubIdentity?.ClubId==clubId?TeamCulture.FranchiseLevel(p,date):0;
            foreach(var entry in historical)
            {
                included.Add(entry.Player);
                int level=Math.Max(entry.Level,CurrentLevel(entry.Player));
                if(level>0)entries.Add(new ClubLegacyEntry{Player=entry.Player,Performance=entry.Performance,Level=level,Current=current.Contains(entry.Player),Hall=entry.Hall,Jersey=entry.Jersey});
            }
            foreach(var player in current)
            {
                if(included.Contains(player))continue;
                int level=CurrentLevel(player);
                if(level>0)entries.Add(new ClubLegacyEntry{Player=player,Performance=war.ForClub(player,clubId),Level=level,Current=true});
            }
            return entries.OrderByDescending(x=>x.Level).ThenByDescending(x=>x.Performance?.War??0f).ThenBy(x=>x.Player.Name).ToList();
        }

        private void OpenClubHistory(int clubId)
        {
            _clubHistoryId=clubId;_clubHistoryTab=0;ShowClubHistory();
        }

        private void ShowClubHistory()
        {
            var league=_session.League;int id=Mathf.Clamp(_clubHistoryId,0,league.Clubs.Count-1);
            _clubHistoryId=id;var summary=ClubHistorySummary.Build(league,id);
            var dialog=RosterDialog("ClubHistory",.065f,.05f);
            var crest = ClubEmblems.ForClub(league.Clubs[id], _session.ClubName);
            if (crest != null) ClubEmblems.Add(dialog.transform, crest, .035f, .85f, .115f, .985f);
            float titleLeft = crest == null ? .035f : .13f;
            TradeLabel(dialog.transform,CareerClub(id)+" · 구단 역사",38,_white,titleLeft,.91f,.965f,.985f,true);
            var worldCups=_session.WorldCup.History.Where(e=>e.Entry("KR").DomesticClubId==id).ToList();
            TradeLabel(dialog.transform,"월드 챔피언스 컵 · 진출 "+worldCups.Count+"회 / 우승 "+worldCups.Count(e=>e.Champion=="KR")+
                "회 / 준우승 "+worldCups.Count(e=>e.RunnerUp=="KR")+"회",21,_muted,titleLeft,.85f,.965f,.91f);
            for(int i=0;i<league.Clubs.Count;i++)
            {
                int selected=i;float x=.035f+i*.93f/league.Clubs.Count;
                var b=RuntimeUI.Button(dialog.transform,CareerClub(i),i==id?_session.ClubColor:_panel2,_white,
                    new Vector2(x,.77f),new Vector2(x+.93f/league.Clubs.Count-.006f,.84f),Vector2.zero,Vector2.zero,()=>{_clubHistoryId=selected;ShowClubHistory();});
                var label=b.GetComponentInChildren<UnityEngine.UI.Text>();label.resizeTextForBestFit=true;label.resizeTextMinSize=14;label.resizeTextMaxSize=23;
            }
            AddMetricCard(dialog.transform,"통산 승-패-무",summary.Wins+"-"+summary.Losses+"-"+summary.Ties,
                "승률 "+(summary.Wins+summary.Losses==0?"-":BaseballRate(summary.WinPct)),.035f,.625f,.335f,.765f);
            AddMetricCard(dialog.transform,"한국시리즈 우승",summary.Championships+"회",
                summary.TitleYears.Count==0?"우승 기록 없음":"최근 "+summary.TitleYears.Last()+"년",.35f,.625f,.55f,.765f);
            AddMetricCard(dialog.transform,"한국시리즈 준우승",summary.RunnersUp+"회",
                summary.Seasons+"시즌 경기 기록",.565f,.625f,.765f,.765f);
            AddMetricCard(dialog.transform,"영구결번",_session.Career.JerseyHonors.Count(x=>x.ClubId==id)+"명",
                "구단 역대 지정 선수",.78f,.625f,.965f,.765f);
            string[] tabs={"레전드 / 프랜차이즈","시즌별 역사","영구결번"};
            for(int i=0;i<tabs.Length;i++)
            {
                int tab=i;float x=.035f+i*.23f;
                RuntimeUI.Button(dialog.transform,tabs[i],tab==_clubHistoryTab?_session.ClubColor:_panel2,_white,
                    new Vector2(x,.55f),new Vector2(x+.215f,.61f),Vector2.zero,Vector2.zero,()=>{_clubHistoryTab=tab;ShowClubHistory();});
            }
            if(_clubHistoryTab==0)
            {
                var entries=ClubLegacyPlayers(id);
                float[] bounds={0,.24f,.42f,.56f,.70f,.82f,1f};
                var content=CareerTable(dialog.transform,new[]{"선수","구단 역사","상태","구단 WAR","유효 시즌","헌액 / 결번"},bounds,entries.Count,.535f);
                for(int i=0;i<entries.Count;i++)
                {
                    var x=entries[i];var row=LeagueRow(content,i,x.Level==2,()=>ShowPlayerDetail(x.Player,RememberModalScroll(ShowClubHistory)));
                    LeagueColumns(row.transform,new[]{DisplayPlayerName(x.Player)+" "+x.Player.PrimaryPosition,x.Level==2?"레전드":"프랜차이즈 스타",
                        x.Player.Retired?"은퇴":x.Current?"현 소속":"타 구단 / 미소속",
                        x.Performance==null?"-":x.Performance.War.ToString("0.0"),
                        (x.Performance?.MeaningfulSeasons??0).ToString(),(x.Hall?"명전":"")+(x.Hall&&x.Jersey?" · ":"")+(x.Jersey?"결번":"")},bounds);
                }
                if(entries.Count==0)TradeLabel(content,"아직 구단을 대표할 레전드·프랜차이즈 스타가 없습니다.",23,_muted,.02f,.83f,.98f,.99f);
                TradeLabel(dialog.transform,"레전드 "+entries.Count(x=>x.Level==2)+"명 / 스타 "+entries.Count(x=>x.Level==1)+"명",18,_muted,.74f,.55f,.965f,.61f);
            }
            else if(_clubHistoryTab==1)DrawSelectedClubSeasons(dialog.transform,id,.535f);
            else
            {
                var list=_session.Career.JerseyHonors.Where(x=>x.ClubId==id).OrderBy(x=>x.Number).ToList();
                float[] bounds={0,.15f,.47f,.66f,.83f,1f};
                var content=CareerTable(dialog.transform,new[]{"등번호","선수","지정일","구단 WAR","상태"},bounds,list.Count,.535f);
                var war=HistoryWar();
                for(int i=0;i<list.Count;i++)
                {
                    var h=list[i];var row=LeagueRow(content,i,true,()=>ShowPlayerDetail(h.Player,RememberModalScroll(ShowClubHistory)));
                    LeagueColumns(row.transform,new[]{"#"+h.Number,DisplayPlayerName(h.Player),h.Date.ToString("yyyy.MM.dd"),(war.ForClub(h.Player,id)?.War??0f).ToString("0.0"),"영구결번"},bounds,false,_green);
                }
                if(list.Count==0)TradeLabel(content,"아직 지정된 영구결번이 없습니다.",23,_muted,.02f,.83f,.98f,.99f);
            }
            RuntimeUI.Button(dialog.transform,"리그 통산 기록 / 명전",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.30f,.09f),Vector2.zero,Vector2.zero,OpenCareerCenter);
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.79f,.025f),new Vector2(.965f,.09f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private void DrawSelectedClubSeasons(Transform parent,int id,float top)
        {
            var seasons=_session.League.Seasons.AsEnumerable().Reverse().ToList();
            string[] headers={"시즌","1군 순위","승-패-무","승률","한국시리즈","우승 구단"};
            float[] bounds={0,.12f,.25f,.43f,.55f,.73f,1f};
            var content=CareerTable(parent,headers,bounds,seasons.Count,top);
            for(int i=0;i<seasons.Count;i++)
            {
                var season=seasons[i];var t=season.Standings[id];int rank=season.Ranked().FindIndex(x=>x.Club.Id==id)+1;
                bool won=season.Postseason?.Complete==true&&season.Postseason.Champion?.Id==id;
                bool runner=season.Postseason?.Complete==true&&season.Postseason.RunnerUp?.Id==id;
                string status=won?"우승":runner?"준우승":season.Postseason?.Complete==true?(rank<=5?"PS 진출":"탈락"):t.Games==0?"개막 전":"진행 중";
                var row=LeagueRow(content,i,won);
                LeagueColumns(row.transform,new[]{season.Year.ToString(),t.Games==0?"-":rank+"위",WinLine(t),t.Games==0?"-":BaseballRate(t.WinPct),status,
                    season.Postseason?.Complete==true?CareerClub(season.Postseason.Champion.Id):"-"},bounds,false,won?_green:_white);
            }
        }

        private void OpenCareerCenter()
        {
            _careerTab = 0; _careerOwnOnly = true; _careerSort = 0; _careerTableSort = -1;
            _hallReviewPage=0; _hallOwnOnly=false;
            ShowCareerCenter();
        }
        private string CareerClub(int id) => id == FuturesLeague.SangmuClubId ? "상무" : id >= 0 && id < _session.League.Clubs.Count ? LeagueName(_session.League.Clubs[id]) : "미소속";
        private void ShowCareerCenter()
        {
            var dialog = RosterDialog("CareerCenter", 0.08f, 0.06f);
            TradeLabel(dialog.transform, "구단 역사 및 리그 기록", 38, _white, 0.035f, 0.91f, 0.96f, 0.98f, true);
            int championships = _session.League.Seasons.Count(s => s.Postseason?.Complete == true && s.Postseason.Champion.Id == 0);
            TradeLabel(dialog.transform, _session.ClubName + "  ·  한국시리즈 우승 " + championships + "회  ·  영구결번 " +
                _session.Career.JerseyHonors.Count(h => h.ClubId == 0) + "명  ·  기록 시작 2027년", 23, _muted, 0.035f, 0.855f, 0.96f, 0.91f);
            string[] tabs = { "시즌 역사", "통산 타자", "통산 투수", "은퇴", "영구결번", "명예의 전당", "라이벌", "업적", "후계자" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i;
                float width = .93f / tabs.Length; float x = .035f + i * width;
                RuntimeUI.Button(dialog.transform, tabs[i], tab == _careerTab ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.77f), new Vector2(x + width - .009f, 0.845f), Vector2.zero, Vector2.zero,
                    () => { _careerTab = tab; _careerSort = 0; _careerTableSort = -1; _hallReviewPage=0; ShowCareerCenter(); });
            }
            if (_careerTab == 0) DrawCareerHistory(dialog.transform);
            else if (_careerTab == 1 || _careerTab == 2) DrawCareerLeaders(dialog.transform, _careerTab == 2);
            else if (_careerTab == 3) DrawRetirementHistory(dialog.transform);
            else if (_careerTab == 4) DrawJerseyHistory(dialog.transform);
            else if (_careerTab == 5) DrawHallHistory(dialog.transform);
            else if (_careerTab == 6) DrawRivalries(dialog.transform);
            else if (_careerTab == 7) DrawClubAchievements(dialog.transform);
            else DrawLegendSuccessions(dialog.transform);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.79f, 0.025f), new Vector2(0.965f, 0.09f), Vector2.zero, Vector2.zero, CloseModal);
        }
        private void DrawClubAchievements(Transform parent)
        {
            var seasons=_session.League.Seasons.OrderBy(x=>x.Year).ToList();
            int wins=seasons.Sum(x=>x.Standings[0].Wins);
            int streak=0,best=0,previous=0,wild=0;
            foreach(var season in seasons.Where(x=>x.Postseason?.Complete==true))
            {
                bool champion=season.Postseason.Champion?.Id==0;
                streak=champion?(previous==season.Year-1?streak+1:1):0;
                best=Math.Max(best,streak);previous=season.Year;
                if(champion&&season.Postseason.Series.Any(x=>x.Stage==0&&x.Winner?.Id==0))wild++;
            }
            int major=_session.Overseas.Cases.Where(x=>x.OriginClubId==0&&x.Accepted?.League==OverseasLeague.Major).Select(x=>x.Player).Distinct().Count();
            int jerseys=_session.Career.JerseyHonors.Where(x=>x.ClubId==0).Select(x=>x.Player).Distinct().Count();
            var entries=new List<(string Name,string Condition,int Value,int Target,int AP,bool Hidden)>();
            void Add(string n,string c,int v,int t,int ap,bool hidden=false)=>entries.Add((n,c,v,t,ap,hidden));
            var champions=seasons.Where(x=>x.Postseason?.Complete==true&&x.Postseason.Champion?.Id==0).ToList();
            var players=seasons.SelectMany(x=>x.PlayerKeys).Distinct().ToList();
            var totals=players.Select(p=>CareerData.Totals(_session.League,p,0)).Where(t=>t.Played).ToList();
            var ownDraft=new HashSet<PlayerData>(_session.Draft.History.Where(p=>p.IsOwn&&p.Status==DraftPickStatus.Signed&&p.Prospect!=null).Select(p=>p.Prospect.Player));
            var mvps=seasons.Select(x=>x.Awards?.Mvp).Where(x=>x!=null&&x.LastClubId==0).ToList();
            int run=0,maxRun=0;
            var games=seasons.SelectMany(x=>x.Schedule).Where(g=>g.Played&&g.Involves(0)).OrderBy(g=>g.Date).ToList();
            foreach(var g in games){int result=g.ResultFor(0);if(result>0)run++;else if(result<0)run=0;maxRun=Math.Max(maxRun,run);}
            Add("메이저리거의 산실","MLB 진출 선수 20명",major,20,250);
            var koreanSeries = ClubAchievementProgress.KoreanSeries(seasons, 0);
            Add("묻고 떠블로가","FA 경쟁 제안보다 유리한 상위입찰 누적 3회",_session.FreeAgents.OwnSuperiorBids,3,25);
            Add("큰 손","한 FA 시장에서 계약 체결 총액 1,000억", (int)Math.Min(int.MaxValue,Math.Floor(_session.FreeAgents.BestOwnFAWindowTotalEok + .000001d)),1000,100);
            Add("가을의 단골손님","한국시리즈 누적 50회 진출",koreanSeries.Appearances,50,250);
            Add("한국시리즈의 지배자","한국시리즈 통산 180승",koreanSeries.Wins,180,250);
            Add("만승의 역사","정규시즌 통산 10,000승",wins,10000,250);
            Add("왕조의 시대","한국시리즈 10연패",best,10,250);
            Add("기적의 언더독","와일드카드부터 한국시리즈 우승",wild,1,50);
            Add("불멸의 전설들","영구결번 선수 10명",jerseys,10,100);
            Add("첫 번째 별","첫 한국시리즈 우승",champions.Count,1,10);
            Add("왕조의 시작","한국시리즈 3연패",best,3,50);
            Add("황금시대","한국시리즈 5연패",best,5,100);
            Add("완벽한 시즌","정규시즌 100승 및 우승",champions.Count(x=>x.Standings[0].Wins>=100),1,50);
            Add("무너진 왕좌","전년도 최하위에서 우승",champions.Count(x=>seasons.Any(y=>y.Year==x.Year-1&&y.Complete&&y.Ranked().Last().Club.Id==0)),1,50);
            Add("백년의 유산","100시즌 운영",seasons.Count(x=>x.Postseason?.Complete==true),100,250);
            Add("천하무적","정규시즌 20연승",maxRun,20,50);
            Add("기적은 끝나지 않았다","한국시리즈 0승 3패 후 역전 우승",champions.Count(x=>x.Postseason.Series.Any(z=>z.Stage==3&&z.Games.Count>=7&&z.Games.Take(3).All(g=>g.ResultFor(0)<0))),1,100);
            Add("마지막 지명의 기적","자체 마지막 라운드 지명 선수 MVP",mvps.Count(x=>ownDraft.Contains(x.Player)&&x.Player.DraftRound==DraftMarket.Rounds),1,100);
            Add("슈퍼스타의 탄생","자체 지명 선수 MVP",mvps.Count(x=>ownDraft.Contains(x.Player)),1,25);
            Add("아버지의 이름으로","레전드의 아들 MVP",mvps.Count(x=>x.Player.LegacyFather!=null),1,50);
            Add("철의 사나이","우리 구단 2,000경기 출장",totals.Select(x=>x.Games).DefaultIfEmpty(0).Max(),2000,100);
            Add("영원한 원클럽맨","한 구단 20시즌 후 은퇴",totals.Count(x=>x.Seasons>=20&&x.Player.Retired&&CareerData.Totals(_session.League,x.Player).Seasons==x.Seasons&&seasons.All(y=>{var rec=y.Record(x.Player);return rec==null||rec.ClubSplits.Keys.All(k=>k==0);})),1,100);
            Add("홈런의 신","우리 구단 통산 500홈런",totals.Select(x=>x.Batting.HR).DefaultIfEmpty(0).Max(),500,100);
            Add("살아있는 역사","우리 구단 통산 3,000안타",totals.Select(x=>x.Batting.H).DefaultIfEmpty(0).Max(),3000,100);
            Add("마운드의 지배자","우리 구단 통산 200승",totals.Select(x=>x.Pitching.W).DefaultIfEmpty(0).Max(),200,100);
            Add("마지막 수호자","우리 구단 통산 400세이브",totals.Select(x=>x.Pitching.Saves).DefaultIfEmpty(0).Max(),400,100);
            int Triple(string[] categories)=>seasons.Count(x=>x.Awards!=null&&x.Awards.Awards.Where(y=>categories.Contains(y.Category)).SelectMany(y=>y.Winners.Where(w=>w.LastClubId==0).Select(w=>new {w.Player,y.Category})).GroupBy(y=>y.Player).Any(g=>g.Select(y=>y.Category).Distinct().Count()==3));
            Add("완벽한 타자","타율·홈런·타점 1위",Triple(new[]{"타율","홈런","타점"}),1,50);
            Add("언터처블","ERA·다승·탈삼진 1위",Triple(new[]{"평균자책점","다승","탈삼진"}),1,50);
            Add("호타준족","한 시즌 40홈런 40도루",seasons.Count(x=>x.Players.Values.Any(y=>y.ClubSplits.TryGetValue(0,out var z)&&z.Batting.HR>=40&&z.Batting.SB>=40)),1,50);
            Add("황금의 라인업","한 시즌 골든글러브 5명",seasons.Select(x=>x.Awards==null?0:x.Awards.Awards.Where(y=>y.Category.StartsWith("골든글러브")).SelectMany(y=>y.Winners).Where(y=>y.LastClubId==0).Select(y=>y.Player).Distinct().Count()).DefaultIfEmpty(0).Max(),5,50);
            Add("명예의 왕국","우리 구단 출신 명예의 전당 30명",_session.Career.HallOfFame.Count(x=>totals.Any(t=>t.Player==x.Player)),30,250);
            Add("혼자서도 충분해","한 경기 4홈런",games.Count(g=>(g.Home.Id==0?g.HomeBatters:g.AwayBatters).Any(x=>x.HR>=4)),1,50,true);
            Add("나이는 숫자일 뿐","40세 이상 MVP",mvps.Count(x=>x.FirstAge>=40),1,100,true);
            Add("부전자전","부자 모두 우리 구단 영구결번",_session.Career.JerseyHonors.Count(x=>x.ClubId==0&&x.Player.LegacyFather!=null&&_session.Career.JerseyHonors.Any(y=>y.ClubId==0&&y.Player==x.Player.LegacyFather)),1,250,true);
            Add("야구의 신은 무심하다","정규시즌 100승 후 한국시리즈 패배",seasons.Count(x=>x.Standings[0].Wins>=100&&x.Postseason?.Complete==true&&x.Postseason.RunnerUp?.Id==0),1,25,true);
            int ap=entries.Where(x=>x.Value>=x.Target).Sum(x=>x.AP);
            TradeLabel(parent,"달성 "+entries.Count(x=>x.Value>=x.Target)+" / "+entries.Count+" · "+ap+" AP · 우리 구단 역사",23,_muted,.035f,.70f,.965f,.755f);
            float[] bounds={0,.23f,.60f,.77f,.90f,1f};
            var content=CareerTable(parent,new[]{"업적","달성 조건","진행도","등급","AP"},bounds,entries.Count);
            for(int i=0;i<entries.Count;i++)
            {
                var e=entries[i];bool done=e.Value>=e.Target;bool secret=e.Hidden&&!done;
                string grade=e.AP==250?"다이아":e.AP==100?"플래티넘":e.AP==50?"골드":e.AP==25?"실버":"브론즈";
                var row=LeagueRow(content,i,done);
                LeagueColumns(row.transform,new[]{secret?"???":e.Name,secret?"숨겨진 업적":e.Condition,secret?"?":e.Value.ToString("N0")+" / "+e.Target.ToString("N0"),grade,(done?e.AP:0).ToString()},bounds,false,done?_green:_white);
            }
        }

        private RectTransform CareerTable(Transform parent, string[] headers, float[] bounds, int count, float top = 0.69f, Action<int> sort = null, int active = -1, bool descending = true)
        {
            var header = RuntimeUI.Panel(parent, "CareerHeader", _panel2, new Vector2(0.035f, top - 0.055f),
                new Vector2(0.965f, top), Vector2.zero, Vector2.zero);
            if (sort == null) LeagueColumns(header.transform, headers, bounds, true);
            else SortColumns(header.transform, headers, bounds, active, descending, sort);
            return RuntimeUI.ScrollArea(parent, "CareerRows", new Vector2(0.035f, 0.105f), new Vector2(0.965f, top - 0.065f),
                Vector2.zero, Vector2.zero, Mathf.Max(380f, count * 59f));
        }
        private void CareerScope(Transform parent)
        {
            RuntimeUI.Button(parent, _careerOwnOnly ? "우리 구단" : "전체 리그", _panel2, _white,
                new Vector2(0.035f, 0.70f), new Vector2(0.19f, 0.755f), Vector2.zero, Vector2.zero,
                () => { _careerOwnOnly = !_careerOwnOnly; ShowCareerCenter(); });
        }
        private void DrawCareerHistory(Transform parent)
        {
            TradeLabel(parent, "정규시즌 순위와 한국시리즈 결과 · 2군은 소속 권역 순위", 21, _muted, 0.035f, 0.70f, 0.96f, 0.755f);
            var seasons = _session.League.Seasons.AsEnumerable().Reverse().ToList();
            string[] headers = { "시즌", "1군 순위", "승-패-무", "승률", "2군", "우리 결과", "한국시리즈 우승" };
            float[] bounds = { 0, .10f, .23f, .40f, .51f, .62f, .76f, 1f };
            var content = CareerTable(parent, headers, bounds, seasons.Count);
            for (int i = 0; i < seasons.Count; i++)
            {
                var season = seasons[i]; var t = season.Standings[0];
                var farm = _session.League.Futures.ForYear(season.Year);
                bool won = season.Postseason?.Champion?.Id == 0;
                bool runner = season.Postseason?.RunnerUp?.Id == 0;
                int rank = season.Ranked().FindIndex(x => x.Club.Id == 0) + 1;
                string farmRank = farm == null || farm.Standings[0].Games == 0 ? "-" : FuturesLeague.DivisionName(FuturesLeague.Division(farm.Standings[0].Club)) + " " + (farm.DivisionRanked(FuturesLeague.Division(farm.Standings[0].Club)).FindIndex(x => x.Club.Id == 0) + 1) + "위";
                string status = won ? "우승" : runner ? "준우승" : season.Postseason?.Complete == true ? (rank <= 5 ? "PS 진출" : "정규시즌 종료") : season.GamesPlayed == 0 ? "개막 전" : "진행 중";
                var row = LeagueRow(content, i, won);
                LeagueColumns(row.transform, new[] { season.Year.ToString(), t.Games == 0 ? "-" : rank + "위", WinLine(t),
                    t.Games == 0 ? "-" : BaseballRate(t.WinPct), farmRank, status,
                    season.Postseason?.Champion == null ? "-" : LeagueName(season.Postseason.Champion) }, bounds, false, won ? _green : _white);
            }
        }
        private void DrawCareerLeaders(Transform parent, bool pitching)
        {
            CareerScope(parent);
            string[] sort = pitching ? new[] { "승리", "세이브", "ERA" } : new[] { "안타", "홈런", "OPS" };
            for (int i = 0; i < sort.Length; i++)
            {
                int idx = i; float x = 0.21f + i * 0.13f;
                RuntimeUI.Button(parent, sort[i], _careerSort == i ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.70f), new Vector2(x + 0.12f, 0.755f), Vector2.zero, Vector2.zero,
                    () => { _careerSort = idx; _careerTableSort = -1; ShowCareerCenter(); });
            }
            TradeLabel(parent, _careerTableSort >= 0 ? "열 제목 클릭 / 역순" : _careerSort == 2 ? (pitching ? "300이닝 이상" : "500타석 이상") : "정규시즌 통산", 20, _muted, 0.605f, 0.70f, 0.965f, 0.755f);
            int? clubId = _careerOwnOnly ? (int?)0 : null;
            var stats = _session.League.Seasons.SelectMany(s => s.PlayerKeys).Distinct().Where(p => p.IsPitcher == pitching)
                .Select(p => CareerData.Totals(_session.League, p, clubId)).Where(t => t.Played);
            if (_careerTableSort < 0 && _careerSort == 2) stats = pitching ? stats.Where(t => t.Pitching.Outs >= 900) : stats.Where(t => t.Batting.PA >= 500);
            var recorded=stats.ToList();var warContext=HistoryWar();
            var wars=recorded.ToDictionary(t=>t.Player,t=>clubId.HasValue?(warContext.ForClub(t.Player,clubId.Value)?.War??0f):warContext.TotalWar(t.Player));
            var ordered = pitching ?
                (_careerSort == 2 ? recorded.OrderBy(t => t.Pitching.ERA) : recorded.OrderByDescending(t => _careerSort == 1 ? t.Pitching.Saves : t.Pitching.W)).ToList() :
                recorded.OrderByDescending(t => _careerSort == 2 ? t.Batting.OPS : _careerSort == 1 ? t.Batting.HR : t.Batting.H).ToList();
            int warColumn=pitching?11:10;
            if (_careerTableSort > 0)
                ordered = (_careerTableSort == 1 ? ByText(recorded, t => t.Player.Name, _careerTableDescending)
                    : ByNumber(recorded, t => _careerTableSort==warColumn?(double?)wars[t.Player]:CareerSortValue(t,pitching,_careerTableSort), _careerTableDescending)).ToList();
            string[] headers = pitching ? new[] { "#", "선수", "시즌", "G", "IP", "W", "L", "SV", "K", "ERA", "WHIP","WAR" } :
                new[] { "#", "선수", "시즌", "G", "PA", "H", "HR", "RBI", "AVG", "OPS","WAR" };
            float[] bounds = pitching ? new[] { 0, .055f, .215f, .285f, .35f, .43f, .49f, .55f, .62f, .70f, .80f, .90f, 1f }
                : new[] { 0, .055f, .225f, .29f, .36f, .46f, .55f, .64f, .73f, .815f, .90f, 1f };
            var content = CareerTable(parent, headers, bounds, ordered.Count, .69f, next =>
            {
                if (next == 0) _careerTableSort = -1;
                else ChangeSort(ref _careerTableSort, ref _careerTableDescending, next, next > 1 && !(pitching && (next == 9 || next == 10)));
                ShowCareerCenter();
            }, _careerTableSort, _careerTableDescending);
            for (int i = 0; i < ordered.Count; i++)
            {
                var record = ordered[i]; var p = record.Player; var b = record.Batting; var a = record.Pitching;
                string name = DisplayPlayerName(p) + (p.Retired ? " (은퇴)" : "");
                var row = LeagueRow(content, i, _session.RosterManagement.Owns(p), () => ShowPlayerDetail(p, parent.IsChildOf(_modalLayer.transform) ? RememberModalScroll(ShowCareerCenter) : null));
                LeagueColumns(row.transform, pitching ?
                    new[] { (i + 1).ToString(), name, record.Seasons.ToString(), record.PitchingGames.ToString(), a.IP, a.W.ToString(), a.L.ToString(),
                        a.Saves.ToString(), a.K.ToString(), a.Outs == 0 ? "-" : a.ERA.ToString("0.00"), a.Outs == 0 ? "-" : a.WHIP.ToString("0.00"),wars[p].ToString("0.0") } :
                    new[] { (i + 1).ToString(), name, record.Seasons.ToString(), record.BattingGames.ToString(), b.PA.ToString(), b.H.ToString(),
                        b.HR.ToString(), b.RBI.ToString(), BaseballRate(b.AVG), BaseballRate(b.OPS),wars[p].ToString("0.0") }, bounds);
            }
            if (ordered.Count == 0) TradeLabel(content, "해당하는 통산 기록이 없습니다.", 24, _muted, 0.02f, 0.83f, 0.98f, 0.99f);
        }
        private static double? CareerSortValue(CareerTotals t, bool pitching, int column)
        {
            var p = t.Pitching; var b = t.Batting;
            if (pitching) return column switch
            {
                2 => t.Seasons, 3 => t.PitchingGames, 4 => p.Outs, 5 => p.W, 6 => p.L, 7 => p.Saves, 8 => p.K,
                9 => p.Outs > 0 ? (double?)p.ERA : null, 10 => p.Outs > 0 ? (double?)p.WHIP : null, _ => null
            };
            return column switch
            {
                2 => t.Seasons, 3 => t.BattingGames, 4 => b.PA, 5 => b.H, 6 => b.HR, 7 => b.RBI,
                8 => b.AB > 0 ? (double?)b.AVG : null, 9 => b.PA > 0 ? (double?)b.OPS : null, _ => null
            };
        }

        private void DrawRetirementHistory(Transform parent)
        {
            CareerScope(parent);
            TradeLabel(parent, "계약 만료·미계약 선수의 시즌 결산 은퇴 기록", 21, _muted, 0.21f, 0.70f, 0.965f, 0.755f);
            var list = _session.Career.Retirements.Where(r => !_careerOwnOnly || r.LastClubId == 0 || CareerData.Totals(_session.League, r.Player, 0).Played)
                .OrderByDescending(r => r.Date).ThenBy(r => r.Player.Name).ToList();
            float[] bounds = { 0,.15f,.31f,.39f,.58f,.83f,1f };
            var content = CareerTable(parent, new[] { "은퇴일", "선수", "나이", "최종 구단", "은퇴 사유", "명예의 전당" }, bounds, list.Count);
            var hallContext=new HallReviewContext(_session.League);
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                var row = LeagueRow(content, i, r.LastClubId == 0, () => ShowCareerPlayer(r.Player, false, parent.IsChildOf(_modalLayer.transform) ? RememberModalScroll(ShowCareerCenter) : null));
                LeagueColumns(row.transform, new[] { r.Date.ToString("yyyy.MM.dd"), DisplayPlayerName(r.Player) + " " + r.Player.PrimaryPosition, r.Age + "세",
                    CareerClub(r.LastClubId), r.Reason, _session.Career.HallStatus(r.Player, _session.League, _session.Calendar.CurrentDate,hallContext,DynastyEnding.IsComplete(_session)) }, bounds);
            }
            if (list.Count == 0) TradeLabel(content, "아직 은퇴한 선수가 없습니다.", 24, _muted, 0.02f, 0.83f, 0.98f, 0.99f);
        }
        private void DrawJerseyHistory(Transform parent)
        {
            CareerScope(parent);
            TradeLabel(parent, "은퇴 선수 상세에서 지정 · 8유효 시즌 + 구단 WAR·공헌도 심사", 20, _muted, 0.21f, 0.70f, 0.965f, 0.755f);
            var list = _session.Career.JerseyHonors.Where(h => !_careerOwnOnly || h.ClubId == 0).OrderBy(h => h.ClubId).ThenBy(h => h.Number).ToList();
            float[] bounds = { 0,.12f,.35f,.58f,.78f,1f };
            var content = CareerTable(parent, new[] { "번호", "구단", "선수", "지정일", "상태" }, bounds, list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                var row = LeagueRow(content, i, h.ClubId == 0, () => ShowCareerPlayer(h.Player, false, parent.IsChildOf(_modalLayer.transform) ? RememberModalScroll(ShowCareerCenter) : null));
                LeagueColumns(row.transform, new[] { "#" + h.Number, CareerClub(h.ClubId), DisplayPlayerName(h.Player), h.Date.ToString("yyyy.MM.dd"), "영구결번" }, bounds, false, _green);
            }
            if (list.Count == 0) TradeLabel(content, "아직 지정된 영구결번이 없습니다. 은퇴 선수 메뉴에서 구단별 기준을 확인하세요.", 24, _muted, 0.02f, 0.83f, 0.98f, 0.99f);
        }
        private void DrawHallHistory(Transform parent)
        {
            RuntimeUI.Button(parent,"헌액 명단",_careerSort==0?_session.ClubColor:_panel2,_white,
                new Vector2(.035f,.70f),new Vector2(.185f,.755f),Vector2.zero,Vector2.zero,
                ()=>{_careerSort=0;_hallReviewPage=0;ShowCareerCenter();});
            RuntimeUI.Button(parent,"심사 현황",_careerSort==1?_session.ClubColor:_panel2,_white,
                new Vector2(.195f,.70f),new Vector2(.345f,.755f),Vector2.zero,Vector2.zero,
                ()=>{_careerSort=1;_hallReviewPage=0;ShowCareerCenter();});
            RuntimeUI.Button(parent,"심사 기준",_panel2,_white,new Vector2(.355f,.70f),new Vector2(.505f,.755f),
                Vector2.zero,Vector2.zero,()=>ShowHallRules(ShowCareerCenter));
            if(_careerSort==1)
            {
                DrawHallReviewCandidates(parent);
                return;
            }
            TradeLabel(parent,"대표 구단: 통산 구단별 WAR 최고",20,_muted,.52f,.70f,.965f,.755f);
            var list = _session.Career.HallOfFame.OrderByDescending(h => h.Date).ThenBy(h => h.Player.Name).ToList();
            float[] bounds = { 0,.12f,.28f,.39f,.68f,.77f,1f };
            var content = CareerTable(parent, new[] { "헌액일", "선수", "헌액 구분", "헌액 업적", "시즌", "대표 구단 / WAR" }, bounds, list.Count);
            var war=HistoryWar();
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                var totals=CareerData.Totals(_session.League,h.Player);
                var representative=war.Representative(h.Player);
                int clubId=representative?.ClubId??-1;
                var row = LeagueRow(content, i, clubId==0, () => ShowHallReviewDetail(h.Player, RememberModalScroll(ShowCareerCenter)));
                LeagueColumns(row.transform, new[] { h.Date.ToString("yyyy.MM.dd"), DisplayPlayerName(h.Player) + " " + h.Player.PrimaryPosition,
                    h.WhileActive?"현역 헌액":"은퇴 헌액",
                    h.WhileActive?h.Achievement.Substring(HallInduction.ActivePrefix.Length):h.Achievement,
                    totals.Seasons + "시즌", representative==null?"기록 없음":CareerClub(clubId)+" "+representative.War.ToString("0.0") }, bounds, false, _green);
            }
            if (list.Count == 0) TradeLabel(content,"헌액된 선수가 없습니다. 심사 현황에서 현역·은퇴 선수의 평가를 확인하세요.",23,_muted,.02f,.77f,.98f,.99f);
        }

        private void DrawHallReviewCandidates(Transform parent)
        {
            var c=_session.Career; var league=_session.League; var date=_session.Calendar.CurrentDate;
            RuntimeUI.Button(parent,_hallOwnOnly?"우리 구단":"전체 리그",_panel2,_white,
                new Vector2(.515f,.70f),new Vector2(.665f,.755f),Vector2.zero,Vector2.zero,
                ()=>{_hallOwnOnly=!_hallOwnOnly;_hallReviewPage=0;ShowCareerCenter();});
            var inducted=new HashSet<PlayerData>(c.HallOfFame.Select(x=>x.Player));
            var context=new HallReviewContext(league);
            var candidates=c.Retirements.Where(x=>x.Player!=null&&!inducted.Contains(x.Player))
                .Select(x=>(Player:x.Player,Retired:x))
                .Concat(CareerData.ActiveHallCandidates(league,inducted).Select(p=>(Player:p,Retired:(RetirementRecord)null)))
                .Where(x=>!_hallOwnOnly||x.Retired?.LastClubId==0||CareerData.Totals(league,x.Player,0).Played)
                .Select(x=>(x.Player,x.Retired,Review:context.Evaluate(x.Player,false)))
                .OrderByDescending(x=>x.Review.Qualified&&CareerData.HallReviewReady(x.Player,x.Retired,date,DynastyEnding.IsComplete(_session)))
                .ThenByDescending(x=>x.Review.Qualified).ThenByDescending(x=>x.Review.WarComputed)
                .ThenByDescending(x=>x.Review.Score).ThenByDescending(x=>x.Retired?.Date??date).ThenBy(x=>x.Player.Name).ToList();
            const int pageSize=40;
            int pages=Math.Max(1,(candidates.Count+pageSize-1)/pageSize);
            _hallReviewPage=Math.Max(0,Math.Min(_hallReviewPage,pages-1));
            var rows=candidates.Skip(_hallReviewPage*pageSize).Take(pageSize).ToList();
            TradeLabel(parent,candidates.Count+"명 · "+(_hallReviewPage+1)+"/"+pages+"쪽",20,_muted,.68f,.70f,.965f,.755f);
            float[] bounds={0,.18f,.33f,.43f,.54f,.65f,.76f,1f};
            var content=CareerTable(parent,new[]{"선수","현역 / 은퇴일","활동 시즌","통산 WAR","전성기 WAR","평가 점수","심사 상태"},bounds,rows.Count);
            for(int i=0;i<rows.Count;i++)
            {
                var x=rows[i];var h=x.Review;var p=x.Player;
                bool ready=CareerData.HallReviewReady(p,x.Retired,date,DynastyEnding.IsComplete(_session));
                string status=!ready&&x.Retired!=null?"대기 · "+x.Retired.Date.AddYears(3).ToString("yyyy.MM"):h.Qualified?"헌액 기준 충족":h.Verdict;
                var row=LeagueRow(content,i,h.Qualified,()=>ShowHallReviewDetail(p,RememberModalScroll(ShowCareerCenter)));
                LeagueColumns(row.transform,new[]{DisplayPlayerName(p)+" "+p.PrimaryPosition,x.Retired==null?"현역":x.Retired.Date.ToString("yyyy.MM.dd"),
                    h.Total.Seasons+" / "+h.MeaningfulSeasons,
                    h.WarComputed?h.CareerWar.ToString("0.0"):"-",h.WarComputed?h.PeakWar.ToString("0.0"):"-",
                    h.WarComputed?h.Score.ToString("0.0"):"-",status},bounds,false,ready&&h.Qualified?_green:_white);
            }
            if(rows.Count==0)TradeLabel(content,"심사할 현역·은퇴 선수가 없습니다.",23,_muted,.02f,.77f,.98f,.99f);
            var prev=RuntimeUI.Button(parent,"이전",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.175f,.09f),Vector2.zero,Vector2.zero,
                ()=>{_hallReviewPage--;ShowCareerCenter();});
            var next=RuntimeUI.Button(parent,"다음",_panel2,_white,new Vector2(.185f,.025f),new Vector2(.325f,.09f),Vector2.zero,Vector2.zero,
                ()=>{_hallReviewPage++;ShowCareerCenter();});
            prev.interactable=_hallReviewPage>0;next.interactable=_hallReviewPage+1<pages;
            TradeLabel(parent,"활동 시즌: 전체 / 유효 · 전성기: 최고 5시즌 합계",18,_muted,.34f,.025f,.77f,.09f);
        }

        private const string HallRulesText =
            "현역 선수도 매년 시즌 결산에서 동일한 기록 기준으로 헌액합니다. 미헌액 은퇴 선수는 은퇴 3년 후 심사하며, 모드 종료 직전에는 대기 기간 없이 마지막 심사를 실시합니다. 국적 제한은 없습니다.\n\n"+
            "[종합 평가 / 100점]\n통산 WAR 40점: 타자·선발 45 WAR / 불펜 25 WAR 만점\n"+
            "전성기 WAR 30점: 최고 5시즌 WAR 합계, 타자·선발 27 / 불펜 15 만점\n"+
            "누적 기록 20점: 각 역할의 다음 목표 중 가장 높은 달성률. 타자 1,800안타 / 300HR / 6,500PA. 선발 150승 / 1,500K / 1,500이닝. 불펜 220SV / 250HLD / SV+HLD 300 / 550등판.\n"+
            "수상 10점: MVP 4점, 골든글러브 1점, 수비상·개인 타이틀 각 0.75점 (최대 10점)\n"+
            "유효 활동 5시즌 이상 및 종합 75점 이상이면 기준 충족. 유효 시즌은 150타석 / 40이닝 / 투수 25경기 중 하나 이상.\n\n"+
            "[단기 커리어 특례]\n유효 5시즌 이상이며 타자 1,500안타 또는 250홈런 / 투수 120승 또는 200세이브 또는 1,200탈삼진·ERA 3.50 이하이면 점수와 관계없이 기준 충족.\n"+
            "기존 8시즌 통산 기록·MVP 경로와 기존 헌액자는 유지합니다. 퓨처스·포스트시즌 성적은 제외합니다.";

        private void ShowHallRules(Action back)
        {
            var dialog=RosterDialog("HallRules",.12f,.065f);
            TradeLabel(dialog.transform,"명예의 전당 심사 기준",36,_white,.04f,.88f,.96f,.98f,true);
            var scroll=RuntimeUI.ScrollArea(dialog.transform,"HallRuleScroll",new Vector2(.04f,.14f),new Vector2(.96f,.86f),Vector2.zero,Vector2.zero,980f);
            RuntimeUI.Label(scroll,HallRulesText,23,_muted,TextAnchor.UpperLeft,FontStyle.Normal,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.77f,.025f),new Vector2(.96f,.10f),
                Vector2.zero,Vector2.zero,back??(Action)CloseModal);
        }

        private void ShowHallReviewDetail(PlayerData player,Action back)
        {
            var c=_session.Career;var date=_session.Calendar.CurrentDate;
            var retired=c.Retirement(player);var inducted=c.Induction(player);
            var h=new HallReviewContext(_session.League).Evaluate(player);
            bool ready=CareerData.HallReviewReady(player,retired,date,DynastyEnding.IsComplete(_session));
            string status=inducted!=null?(inducted.WhileActive?"현역 헌액 완료":"헌액 완료"):
                !ready&&retired!=null?"은퇴 후 대기 · "+retired.Date.AddYears(3).ToString("yyyy.MM.dd")+"부터 심사":
                !ready?"심사 대상 아님":h.Qualified?"헌액 기준 충족 · 시즌 결산 심사":"현재 기준 미달";
            var dialog=RosterDialog("HallReview",.10f,.07f);
            TradeLabel(dialog.transform,DisplayPlayerName(player)+" · 명예의 전당 심사",36,_white,.035f,.91f,.965f,.98f,true);
            TradeLabel(dialog.transform,h.Role+" · "+status,23,inducted!=null||h.Qualified?_green:_muted,.035f,.84f,.965f,.91f);
            AddMetricCard(dialog.transform,"통산 WAR",h.CareerWar.ToString("0.00"),h.CareerPoints.ToString("0.0")+" / 40점",.035f,.69f,.255f,.83f);
            AddMetricCard(dialog.transform,"전성기 WAR",h.PeakWar.ToString("0.00"),"최고 5시즌 · "+h.PeakPoints.ToString("0.0")+" / 30점",.27f,.69f,.49f,.83f);
            AddMetricCard(dialog.transform,"누적 / 수상",(h.VolumePoints+h.AwardPoints).ToString("0.0"),"누적 "+h.VolumePoints.ToString("0.0")+" / 20 · 수상 "+h.AwardPoints.ToString("0.0")+" / 10",.505f,.69f,.725f,.83f);
            AddMetricCard(dialog.transform,"종합 평가",h.Score.ToString("0.0")+"점","75점 기준 · "+h.MeaningfulSeasons+" 유효 시즌",.74f,.69f,.965f,.83f);
            var representative=HistoryWar().Representative(player);
            string body="대표 구단: "+(representative==null?"기록 없음":CareerClub(representative.ClubId)+" · 구단 WAR "+representative.War.ToString("0.0"))+"\n"+
                "정규시즌 "+h.Total.Seasons+"시즌 (유효 "+h.MeaningfulSeasons+"시즌) · "+h.Total.Brief+
                "\nMVP "+h.Total.MvpAwards+"회 · 골든글러브 "+h.GoldGloves+"회 · 수비상 "+h.DefenseAwards+"회 · 개인 타이틀 "+h.StatTitles+"회"+
                "\n\n성적 평가: "+h.Verdict+(h.Achievement==null?"":"\n충족 경로: "+h.Achievement)+
                (inducted==null?"":"\n역사적 헌액 기록: "+inducted.Date.ToString("yyyy.MM.dd")+" · "+inducted.Achievement)+
                "\n\n"+(retired==null?"현역도 기록 기준 충족 시 시즌 결산에서 헌액됩니다.":"은퇴일 "+retired.Date.ToString("yyyy.MM.dd")+" · 심사 가능일 "+(retired.Date.AddYears(3)>DynastyEnding.EndDateFor(_session)?DynastyEnding.EndDateFor(_session):retired.Date.AddYears(3)).ToString("yyyy.MM.dd"))+
                "\n점수는 정규시즌 기록으로 계산한 게임 내 평가이며 실제 투표율이 아닙니다.";
            var scroll=RuntimeUI.ScrollArea(dialog.transform,"HallReviewBody",new Vector2(.035f,.14f),new Vector2(.965f,.67f),Vector2.zero,Vector2.zero,Mathf.Max(380f,body.Split('\n').Sum(line=>Mathf.Max(1,Mathf.CeilToInt(line.Length/45f)))*31f));
            RuntimeUI.Label(scroll,body,23,_white,TextAnchor.UpperLeft,FontStyle.Normal,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            RuntimeUI.Button(dialog.transform,"심사 기준",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.245f,.10f),Vector2.zero,Vector2.zero,
                ()=>ShowHallRules(()=>ShowHallReviewDetail(player,back)));
            RuntimeUI.Button(dialog.transform,"커리어",_panel2,_white,new Vector2(.26f,.025f),new Vector2(.47f,.10f),Vector2.zero,Vector2.zero,
                ()=>ShowCareerPlayer(player,false,()=>ShowHallReviewDetail(player,back)));
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.76f,.025f),new Vector2(.965f,.10f),Vector2.zero,Vector2.zero,back??(Action)CloseModal);
        }

        private void ShowCareerPlayer(PlayerData player, bool futures, Action returnToList = null)
        {
            var league = _session.League;
            var totals = CareerData.Totals(league, player, null, futures);
            var retired = _session.Career.Retirement(player);
            var overseas = _session.Overseas.Active(player);
            bool away = overseas?.Away == true;
            var careerSeasons = (futures ? league.Futures.Seasons : league.Seasons).Where(x => x.Record(player) != null);
            var warContext=HistoryWar();
            float careerWar=careerSeasons.Sum(x=>warContext.SeasonWar(x,x.Record(player)));
            var dialog = RosterDialog("PlayerCareer", 0.08f, 0.06f);
            if (_session.RosterManagement.Owns(player)) RecordTutorial(TutorialAction.Career);
            TradeLabel(dialog.transform, DisplayPlayerName(player) + " · " + player.PrimaryPosition + (player.Retired ? " · 은퇴" : "") + (futures ? " · 일반 2군 ~WAR " : " · 통산 ~WAR ") + careerWar.ToString("0.00") +
                (player.LegacyFather != null ? " · 부친 " + player.LegacyFather.Name : player.LegacySon != null ? " · 아들 " + player.LegacySon.Name : ""), 36, _white, 0.035f, 0.91f, 0.96f, 0.98f, true);
            TradeLabel(dialog.transform, (retired == null ? player.Age + "세 / " + (away ? overseas.SearchClubLabel : "현역·미계약") : "은퇴 " + retired.Date.ToString("yyyy.MM.dd") + " / " + retired.Age + "세 / " + CareerClub(retired.LastClubId)) +
                "  ·  " + _session.Career.HallStatus(player, league, _session.Calendar.CurrentDate,null,DynastyEnding.IsComplete(_session)) + "  ·  인기도 " + PlayerPopularity.Score(player).ToString("0.0") + " / 100 (최고 " + PlayerPopularity.Peak(player).ToString("0.0") + ")", 22, _muted, 0.035f, 0.85f, 0.965f, 0.91f);
            AddMetricCard(dialog.transform, futures ? "2군 통산" : "1군 통산", totals.Seasons + "시즌", totals.Played ? totals.FirstYear + " ~ " + totals.LastYear : "경기 기록 없음", 0.035f, 0.70f, 0.245f, 0.84f);
            AddMetricCard(dialog.transform, "통산 경기", totals.Games + "G", player.IsPitcher ? "이닝 " + totals.Pitching.IP : "타석 " + totals.Batting.PA, 0.26f, 0.70f, 0.46f, 0.84f);
            AddMetricCard(dialog.transform, player.IsPitcher ? "통산 승리 / SV" : "통산 안타 / HR",
                player.IsPitcher ? totals.Pitching.W + " / " + totals.Pitching.Saves : totals.Batting.H + " / " + totals.Batting.HR,
                player.IsPitcher ? "탈삼진 " + totals.Pitching.K : "타점 " + totals.Batting.RBI, 0.475f, 0.70f, 0.71f, 0.84f);
            AddMetricCard(dialog.transform, player.IsPitcher ? "통산 ERA / WHIP" : "통산 AVG / OPS",
                player.IsPitcher ? (totals.Pitching.Outs == 0 ? "-" : totals.Pitching.ERA.ToString("0.00") + " / " + totals.Pitching.WHIP.ToString("0.00")) :
                (totals.Batting.PA == 0 ? "-" : totals.Batting.AVG.ToString("0.000") + " / " + totals.Batting.OPS.ToString("0.000")),
                futures ? "상무 포함 · 1군과 별도" : "MVP " + totals.MvpAwards + "회 / 신인상 " + totals.RookieAwards + "회", 0.725f, 0.70f, 0.965f, 0.84f);

            RuntimeUI.Button(dialog.transform, "1군 정규시즌", !futures ? _session.ClubColor : _panel2, _white,
                new Vector2(0.035f, 0.63f), new Vector2(0.23f, 0.685f), Vector2.zero, Vector2.zero, () => ShowCareerPlayer(player, false, returnToList));
            RuntimeUI.Button(dialog.transform, "퓨처스", futures ? _session.ClubColor : _panel2, _white,
                new Vector2(0.24f, 0.63f), new Vector2(0.40f, 0.685f), Vector2.zero, Vector2.zero, () => ShowCareerPlayer(player, true, returnToList));
            if (retired != null)
            {
                RuntimeUI.Button(dialog.transform, "은퇴식 보기", _panel2, _white,
                    new Vector2(.42f, .63f), new Vector2(.585f, .685f), Vector2.zero, Vector2.zero,
                    () => ShowRetirementCeremony(new[] { retired }, RememberModalScroll(() => ShowCareerPlayer(player, futures, returnToList))));
            }
            else if(away) TradeLabel(dialog.transform, "국내 기록 집계", 18, _muted, .42f, .63f, .585f, .685f);
            else TradeLabel(dialog.transform, PlayerAging.Phase(player) + " · 부상 부담 " +
                PlayerAging.BurdenLabel(PlayerAging.Burden(player, league.Injuries, _session.Calendar.CurrentDate)),
                18, _muted, .42f, .63f, .585f, .685f);
            RuntimeUI.Button(dialog.transform,"명전 심사",_panel2,_white,new Vector2(.59f,.63f),new Vector2(.76f,.685f),
                Vector2.zero,Vector2.zero,()=>ShowHallReviewDetail(player,RememberModalScroll(()=>ShowCareerPlayer(player,futures,returnToList))));
            RuntimeUI.Button(dialog.transform, "최근 경기", _panel2, _white,
                new Vector2(.77f, .63f), new Vector2(.965f, .685f), Vector2.zero, Vector2.zero,
                () => ShowRecentPlayerGames(player, futures ? 2 : 0, RememberModalScroll(() => ShowCareerPlayer(player, futures, returnToList))));
            var rows = new List<(int Year, int Age, ClubSeasonSplit Split, float? War)>();
            foreach (var season in (futures ? league.Futures.Seasons : league.Seasons).AsEnumerable().Reverse())
            {
                foreach (var row in CareerData.SeasonRecords(season, player, futures)
                    .SelectMany(r => r.ClubSplits.Values.Select(split => (Age:r.FirstAge,Split:split,War:split.ClubId==FuturesLeague.SangmuClubId?(float?)null:warContext.ClubSeasonWar(season,r,split.ClubId))))
                    .OrderByDescending(x => x.Split.LastGameDate))
                    rows.Add((season.Year,row.Age,row.Split,row.War));
            }
            // Salary is a domestic player-season value, not a club-split statistic.
            // Include years without first-team appearances and print money once per season.
            var payYears = (player.CareerPayYears ?? new List<CareerPayYear>()).ToDictionary(x => x.Year);
            var faYears = (player.CareerFADeals ?? new List<CareerFADeal>()).ToLookup(x => x.Season);
            float knownAnnual = payYears.Values.Sum(x => x.AnnualSalaryEok);
            float paidSalary = payYears.Values.Sum(x => x.PaidSalaryEok);
            float faGuaranteed = faYears.SelectMany(x => x).Sum(x => x.GuaranteedEok);
            float faMaximum = faYears.SelectMany(x => x).Sum(x => x.MaximumEok);
            string MoneyCell(float value) => value.ToString("0.0#");
            string FACell(int year)
            {
                var deals = faYears[year].ToList();
                if (deals.Count == 0) return "-";
                string head = deals.Count == 1 ? deals[0].Years + "년 " : deals.Count + "건 ";
                return head + MoneyCell(deals.Sum(x => x.GuaranteedEok)) + "/" + MoneyCell(deals.Sum(x => x.MaximumEok));
            }
            if (!futures)
            {
                foreach (int year in payYears.Keys.Concat(faYears.Select(g => g.Key)).Distinct())
                    if (!rows.Any(r => r.Year == year)) rows.Add((year, 0, null, null));
                rows = rows.OrderByDescending(x => x.Year).ToList();
                var payNote = TradeLabel(dialog.transform,
                    "국내 기록 연봉 합계 " + (payYears.Count > 0 ? FormatMoney(knownAnnual) : "미기록") +
                    " · 기본급·하한 분배금 지급 누계 " + FormatMoney(paidSalary) +
                    " · FA 보장/최대(기본기간, 억) · 월급 기록 " +
                    (_session.Finance.CareerPayTrackingSince == default ? "시작일 미기록" : _session.Finance.CareerPayTrackingSince.ToString("yyyy.MM") + "부터"),
                    18, _muted, .035f,.575f,.965f,.625f);
                payNote.resizeTextForBestFit = true; payNote.resizeTextMinSize = 13; payNote.resizeTextMaxSize = 18;
            }
            string[] headers = player.IsPitcher ? new[] { "시즌", "나이", "구단", "G", "IP", "W-L", "SV", "K", "ERA", "WHIP","WAR" } :
                new[] { "시즌", "나이", "구단", "G", "PA", "H", "HR", "RBI", "AVG", "OPS","WAR" };
            float[] bounds = { 0,.085f,.15f,.31f,.38f,.47f,.56f,.63f,.72f,.81f,.90f,1f };
            if (!futures)
            {
                headers = headers.Concat(new[] { "연봉(억)", "FA 보장/최대" }).ToArray();
                bounds = new[] { 0f,.065f,.115f,.245f,.29f,.355f,.42f,.47f,.53f,.595f,.66f,.725f,.81f,1f };
            }
            bool showTotal = totals.Played || (!futures && rows.Count > 0);
            var content = CareerTable(dialog.transform, headers, bounds, rows.Count + (showTotal ? 1 : 0), futures ? .62f : .57f);
            var shownPayYears = new HashSet<int>();
            for (int i = 0; i < rows.Count; i++)
            {
                var v = rows[i];
                var row = LeagueRow(content, i, v.Split?.ClubId == 0);
                string[] values;
                if (v.Split == null)
                {
                    string club = faYears[v.Year].LastOrDefault()?.ClubName ?? "-";
                    values = new[] { v.Year.ToString(), "-", club, "-", "-", "-", "-", "-", "-", "-", "-" };
                }
                else
                {
                    var a = v.Split.Pitching; var b = v.Split.Batting;
                    values = player.IsPitcher ?
                        new[] { v.Year.ToString(), v.Age + "세", CareerClub(v.Split.ClubId), v.Split.PitchingGames.ToString(), a.IP, a.W + "-" + a.L,
                            a.Saves.ToString(), a.K.ToString(), a.Outs == 0 ? "-" : a.ERA.ToString("0.00"), a.Outs == 0 ? "-" : a.WHIP.ToString("0.00"),v.War?.ToString("0.00")??"-" } :
                        new[] { v.Year.ToString(), v.Age + "세", CareerClub(v.Split.ClubId), v.Split.BattingGames.ToString(), b.PA.ToString(), b.H.ToString(),
                            b.HR.ToString(), b.RBI.ToString(), BaseballRate(b.AVG), BaseballRate(b.OPS),v.War?.ToString("0.00")??"-" };
                }
                if (!futures)
                {
                    bool first = shownPayYears.Add(v.Year);
                    values = values.Concat(new[] { first && payYears.TryGetValue(v.Year, out var pay) ? MoneyCell(pay.AnnualSalaryEok) : "-",
                        first ? FACell(v.Year) : "-" }).ToArray();
                }
                LeagueColumns(row.transform, values, bounds);
            }
            if (showTotal)
            {
                var a = totals.Pitching; var b = totals.Batting;
                var row = LeagueRow(content, rows.Count, false);
                string[] values = player.IsPitcher ?
                    new[] { "통산", totals.Seasons + "시즌", "전체 구단", totals.PitchingGames.ToString(), a.IP, a.W + "-" + a.L,
                        a.Saves.ToString(), a.K.ToString(), a.Outs == 0 ? "-" : a.ERA.ToString("0.00"), a.Outs == 0 ? "-" : a.WHIP.ToString("0.00"),careerWar.ToString("0.00") } :
                    new[] { "통산", totals.Seasons + "시즌", futures?"일반 WAR만":"전체 구단", totals.BattingGames.ToString(), b.PA.ToString(), b.H.ToString(),
                        b.HR.ToString(), b.RBI.ToString(), b.AB == 0 ? "-" : BaseballRate(b.AVG),
                        b.PA == 0 ? "-" : BaseballRate(b.OPS),careerWar.ToString("0.00") };
                if (!futures)
                    values = values.Concat(new[] { payYears.Count > 0 ? MoneyCell(knownAnnual) : "-",
                        faYears.Count > 0 ? MoneyCell(faGuaranteed) + "/" + MoneyCell(faMaximum) : "-" }).ToArray();
                LeagueColumns(row.transform, values, bounds, false, _green);
            }
            else if (rows.Count == 0) TradeLabel(content, "아직 집계된 경기 기록이 없습니다.", 23, _muted, 0.02f, 0.83f, 0.98f, 0.99f);
            if(!futures)
            {
                RuntimeUI.Button(dialog.transform,"구단별 WAR",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.215f,.09f),
                    Vector2.zero,Vector2.zero,()=>ShowPlayerClubWars(player,RememberModalScroll(()=>ShowCareerPlayer(player,false,returnToList))));
                RuntimeUI.Button(dialog.transform,"영구결번 심사",_panel2,_white,new Vector2(.23f,.025f),new Vector2(.43f,.09f),
                    Vector2.zero,Vector2.zero,()=>ShowJerseyReview(player,0,RememberModalScroll(()=>ShowCareerPlayer(player,false,returnToList))));
            }
            RuntimeUI.Button(dialog.transform, returnToList == null ? "역사 메뉴" : "목록으로", _panel2, _white,
                new Vector2(0.62f, 0.025f), new Vector2(0.785f, 0.09f), Vector2.zero, Vector2.zero, returnToList ?? (Action)ShowCareerCenter);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.80f, 0.025f), new Vector2(0.965f, 0.09f), Vector2.zero, Vector2.zero, returnToList ?? (Action)CloseModal);
        }

        private void ShowPlayerClubWars(PlayerData player,Action back)
        {
            var dialog=RosterDialog("PlayerClubWars",.15f,.10f);
            var context=HistoryWar();var list=context.ClubWars(player);
            TradeLabel(dialog.transform,DisplayPlayerName(player)+" · 구단별 통산 WAR",36,_white,.035f,.90f,.965f,.98f,true);
            TradeLabel(dialog.transform,"정규시즌 구단별 실적 · 가장 높은 WAR 구단이 명예의 전당 대표 소속",22,_muted,.035f,.81f,.965f,.90f);
            float[] bounds={0,.31f,.48f,.65f,.82f,1f};
            var content=CareerTable(dialog.transform,new[]{"구단","시즌","통산 WAR","최고 5시즌","경기"},bounds,list.Count,.795f);
            for(int i=0;i<list.Count;i++)
            {
                var x=list[i];var row=LeagueRow(content,i,i==0);
                LeagueColumns(row.transform,new[]{CareerClub(x.ClubId)+(i==0?" · 대표":""),x.Seasons.ToString(),x.War.ToString("0.00"),x.PeakWar.ToString("0.00"),x.Games.ToString()},bounds);
            }
            if(list.Count==0)TradeLabel(content,"구단별 경기 기록이 없습니다.",24,_muted,.02f,.83f,.98f,.99f);
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.79f,.025f),new Vector2(.965f,.09f),Vector2.zero,Vector2.zero,back??(Action)CloseModal);
        }

        private void ShowJerseyReview(PlayerData player,int clubId,Action back)
        {
            var league=_session.League;var career=_session.Career;var context=HistoryWar();
            var h=career.ReviewJersey(player,clubId,league,context);
            string error=career.JerseyProblem(player,clubId,league,out int number,context);
            var dialog=RosterDialog("JerseyReview",.10f,.07f);
            TradeLabel(dialog.transform,DisplayPlayerName(player)+" · 영구결번 심사",36,_white,.035f,.91f,.965f,.98f,true);
            for(int i=0;i<league.Clubs.Count;i++)
            {
                int chosen=i;float x=.035f+i*.93f/league.Clubs.Count;
                var b=RuntimeUI.Button(dialog.transform,CareerClub(i),clubId==i?_session.ClubColor:_panel2,_white,
                    new Vector2(x,.825f),new Vector2(x+.93f/league.Clubs.Count-.006f,.90f),Vector2.zero,Vector2.zero,()=>ShowJerseyReview(player,chosen,back));
                var text=b.GetComponentInChildren<UnityEngine.UI.Text>();text.resizeTextForBestFit=true;text.resizeTextMinSize=14;text.resizeTextMaxSize=22;
            }
            AddMetricCard(dialog.transform,"구단 WAR",h.War.ToString("0.0"),h.WarPoints.ToString("0.0")+" / 45점",.035f,.68f,.255f,.81f);
            AddMetricCard(dialog.transform,"최고 5시즌",h.PeakWar.ToString("0.0"),h.PeakPoints.ToString("0.0")+" / 20점",.27f,.68f,.49f,.81f);
            AddMetricCard(dialog.transform,"유효 시즌",h.MeaningfulSeasons+"/8",h.TenurePoints.ToString("0.0")+" / 15점",.505f,.68f,.725f,.81f);
            AddMetricCard(dialog.transform,"종합 점수",h.Score.ToString("0.0")+"점",h.Qualified?"성적 기준 충족":"70점 및 대체 기준",.74f,.68f,.965f,.81f);
            string status=career.JerseyHonors.Any(x=>x.Player==player&&x.ClubId==clubId)?"영구결번 지정 완료":error??(clubId==0?"지정 가능":"AI 구단 시즌 결산에서 지정 가능");
            string body="심사 결과: "+status+"\n대표 등번호: "+(h.Number==0?"기록 없음":"#"+h.Number)+" (시즌별 마지막 등번호 중 유효 시즌 최다 기록)"+
                "\n"+h.Totals.Brief+"\n누적 기록 "+h.VolumePoints.ToString("0.0")+"/10점 · 수상·우승 "+h.HonorPoints.ToString("0.0")+"/10점 · 우승 기여 시즌 "+h.ChampionshipSeasons+
                "\n\n"+CareerData.JerseyCriteria+"\n"+CareerData.JerseyScoreCriteria+
                "\n기존 누적 기록: 타자 1,200안타 또는 200홈런, 투수 100승 / 180SV / 200HLD / SV+HLD 250 / 1,100K 중 하나.";
            var content=RuntimeUI.ScrollArea(dialog.transform,"JerseyReviewBody",new Vector2(.035f,.13f),new Vector2(.965f,.66f),Vector2.zero,Vector2.zero,Mathf.Max(400f,body.Split('\n').Sum(x=>Mathf.Max(1,Mathf.CeilToInt(x.Length/48f)))*32f));
            RuntimeUI.Label(content,body,23,_white,TextAnchor.UpperLeft,FontStyle.Normal,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            if(clubId==0&&error==null&&!(_session.IsIronman&&DynastyEnding.IsComplete(_session)))
                RuntimeUI.Button(dialog.transform,"#"+number+" 영구결번 지정",_session.ClubColor,_white,new Vector2(.035f,.025f),new Vector2(.31f,.095f),Vector2.zero,Vector2.zero,()=>
                {
                    var roster=league.Clubs[clubId].Roster;
                    var changes=roster.PlanRetiredNumberChanges(number);
                    string moved=changes.Count==0?"":"\n\n등번호 자동 변경:\n"+
                        string.Join("\n",changes.Select(c=>c.Player.Name+" #"+number+" → #"+c.NewNumber));
                    ShowConfirmModal("영구결번 지정",player.Name+"의 #"+number+"를 영구결번합니다."+moved,"지정",()=>{
                        string failure=career.HonorJersey(player,clubId,league,_session.Calendar.CurrentDate,HistoryWar());
                        string saved=failure==null?AutoSaveReport():"";
                        ShowModal(failure==null?"영구결번 지정 완료":"지정 불가",(failure??(player.Name+" #"+number+" 영구결번"+moved))+saved,"확인","심사로 돌아가기",()=>ShowJerseyReview(player,clubId,back));
                    });
                });
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.79f,.025f),new Vector2(.965f,.095f),Vector2.zero,Vector2.zero,back??(Action)CloseModal);
        }
    }
}

