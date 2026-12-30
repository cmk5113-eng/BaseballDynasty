using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // Earned honors are permanent historical achievements. Explicit title effects are opt-in.
    public sealed class PlayerTitleRecord
    {
        public string Id, Name, Reason;
        public DateTime Date; // recognition date, or the original game date for game feats
        public int Priority;
        public int ClubId = -1;
    }

    public static class PlayerTitles
    {
        // Reuse the original MLB-contract ID to prevent duplicate titles in existing saves.
        public const string MajorLeaguerId = "mlb-contract";
        public const string MajorLeaguerName = "메이저리거";
        public const string MajorLeaguerEffect = "노화 시작 4년 지연 · 이후 노화 감소량 50%";
        private const string MajorLeaguerReason = "MLB 보장 계약 체결 · " + MajorLeaguerEffect;

        public static bool HasMajorLeaguer(PlayerData p)
        {
            var titles = p?.Titles;
            if(titles==null)return false;
            foreach(var title in titles)
                if(title?.Id==MajorLeaguerId)return true;
            return false;
        }

        public static PlayerTitleRecord GrantMajorLeaguer(PlayerData p, DateTime date, int clubId, bool debutedFromMinor = false)
        {
            if(p==null)return null;
            var existing=p.Titles?.FirstOrDefault(t=>t.Id==MajorLeaguerId);
            string reason=debutedFromMinor?"마이너리그에서 MLB 콜업 · "+MajorLeaguerEffect:MajorLeaguerReason;
            if(existing==null)return Grant(p,MajorLeaguerId,MajorLeaguerName,reason,date,83,clubId);
            // Preserve original recognition date and origin when renaming older titles.
            existing.Name=MajorLeaguerName;
            existing.Reason=reason;
            return existing;
        }

        // Cheap, idempotent migration on load. No old news is replayed.
        public static void BackfillMajorLeaguers(GameSession s)
        {
            foreach(var c in s.Overseas.Cases.Where(c=>c.Player!=null&&c.Accepted!=null&&
                (c.Away||c.Status==OverseasStatus.Returned||c.Status==OverseasStatus.Retired)).OrderBy(c=>c.Resolved))
            {
                if(c.Accepted.League==OverseasLeague.Major)GrantMajorLeaguer(c.Player,c.Resolved,c.OriginClubId);
                else if(c.Accepted.League==OverseasLeague.Minor)
                {
                    var debut=c.MajorSeasons?.FirstOrDefault(y=>y.PlayedMajor);
                    if(debut!=null)GrantMajorLeaguer(c.Player,new DateTime(debut.Season,12,1),c.OriginClubId,true);
                }
            }
        }

        public static IReadOnlyList<PlayerTitleRecord> Earned(PlayerData player)
            => (player.Titles ??= new List<PlayerTitleRecord>()).OrderByDescending(x=>x.Priority)
                .ThenBy(x=>x.Date).ThenBy(x=>x.Id,StringComparer.Ordinal).ToList();

        public static string Primary(PlayerData player) => Earned(player).FirstOrDefault()?.Name ?? "";
        public static string Profile(PlayerData player)
        {
            var titles = Earned(player);
            return titles.Count == 0 ? "획득한 칭호 없음" : string.Join("\n", titles.Select(t =>
                "「"+t.Name+"」 · "+t.Date.ToString("yyyy.MM.dd")+"\n  "+t.Reason));
        }

        public static PlayerTitleRecord Grant(PlayerData p, string id, string name, string reason, DateTime date, int priority, int clubId=-1)
        {
            if(p==null) return null;
            var list=p.Titles ??= new List<PlayerTitleRecord>();
            if(list.Any(t=>t.Id==id)) return null;
            var title=new PlayerTitleRecord { Id=id, Name=name, Reason=reason, Date=date.Date, Priority=priority, ClubId=clubId };
            list.Add(title);
            return title;
        }

        public static List<PlayerTitleRecord> Evaluate(GameSession s, PlayerData p, DateTime date)
        {
            return Evaluate(s,p,date,CareerData.Totals(s.League,p),s.League.Seasons);
        }

        internal static List<PlayerTitleRecord> Evaluate(GameSession s, PlayerData p, DateTime date,
            CareerTotals total, IEnumerable<LeagueSeason> titleSeasons)
        {
            var earned=new List<PlayerTitleRecord>();
            int club=p.ClubIdentity!=null&&p.ClubIdentity.ClubId>=0?p.ClubIdentity.ClubId:total.LastClubId;
            void Add(bool qualifies,string id,string name,string reason,int priority,int? ownClub=null)
            {
                if(!qualifies)return;
                var t=Grant(p,id,name,reason,date,priority,ownClub??club);
                if(t!=null)earned.Add(t);
            }
            var b=total.Batting; var a=total.Pitching;
            Add(b.H>=1000,"hits1000","안타 장인","통산 1,000안타",30);
            Add(b.H>=2000,"hits2000","타격의 전설","통산 2,000안타",75);
            Add(b.HR>=200,"hr200","거포","통산 200홈런",40);
            Add(b.HR>=400,"hr400","홈런의 전설","통산 400홈런",82);
            Add(b.SB>=300,"sb300","대도","통산 300도루",60);
            Add(b.RBI>=1000,"rbi1000","해결사","통산 1,000타점",65);
            Add(total.Games>=1500,"games1500","철인","통산 1,500경기 출전",55);
            Add(a.W>=100,"wins100","백승 투수","통산 100승",55);
            Add(a.W>=200,"wins200","마운드의 전설","통산 200승",86);
            Add(a.K>=1500,"k1500","삼진 제조기","통산 1,500탈삼진",64);
            Add(a.Outs>=4500,"ip1500","철완","통산 1,500이닝",58);
            Add(a.Saves>=200,"sv200","수호신","통산 200세이브",72);
            Add(a.Holds>=150,"holds150","믿음의 불펜","통산 150홀드",45);
            Add(PlayerPopularity.Peak(p)>=90f,"star90","국민 스타","최고 인기도 90 이상",67);
            foreach(var season in titleSeasons.Where(y=>y.Year<=date.Year).OrderBy(y=>y.Year))
            {
                var r=season.Record(p);
                if(r==null)continue;
                string year=season.Year+"시즌 ";
                Add(r.Batting.HR>=20&&r.Batting.SB>=20,"20-20","호타준족",year+"20홈런·20도루",48);
                Add(r.Batting.HR>=30&&r.Batting.SB>=30,"30-30","30-30 클럽",year+"30홈런·30도루",76);
                Add(r.Batting.HR>=40,"hr40season","괴력의 거포",year+"40홈런",62);
                Add(r.Pitching.W>=20,"wins20season","절대 에이스",year+"20승",78);
                Add(r.Pitching.Saves>=40,"sv40season","철벽 마무리",year+"40세이브",68);
                Add(r.Pitching.K>=200,"k200season","닥터 K",year+"200탈삼진",64);
                var awards=season.Awards?.Awards.Where(x=>x.Winners.Any(w=>w.Player==p)).ToList();
                if(awards==null)continue;
                Add(awards.Any(x=>x.Category=="신인상"),"rookie","신인왕",year+"신인상 수상",46);
                Add(awards.Any(x=>x.Category=="정규시즌 MVP"),"mvp","리그 MVP",year+"정규시즌 MVP 수상",80);
                Add(awards.Any(x=>x.Category=="홈런"),"hrking","홈런왕",year+"홈런 타이틀",60);
                Add(awards.Any(x=>x.Category=="타율"),"batking","타격왕",year+"타율 타이틀",60);
                Add(awards.Any(x=>x.Category=="다승"),"wking","다승왕",year+"다승 타이틀",60);
                Add(awards.Any(x=>x.Category.StartsWith("수비상")),"defense","수비의 달인",year+"수비상 수상",59);
                Add(awards.Any(x=>x.Category.StartsWith("골든글러브")),"gold","황금장갑",year+"골든글러브 수상",61);
                Add(awards.Any(x=>x.Category=="탈삼진"),"kking","탈삼진왕",year+"탈삼진 타이틀",60);
                Add(awards.Any(x=>x.Category=="세이브"),"svking","세이브왕",year+"세이브 타이틀",60);
            }
            Add(total.MvpAwards>=3,"mvp3","리그의 지배자","정규시즌 MVP 3회 수상",92);
            if(!p.Retired && p.ClubIdentity!=null && p.ClubIdentity.ClubId>=0 && p.ClubIdentity.ClubId<s.League.Clubs.Count)
            {
                int id=p.ClubIdentity.ClubId;
                string name=s.League.Clubs[id].Name(s.ClubName);
                int level=TeamCulture.FranchiseLevel(p,date);
                Add(level>=1,"franchise:"+id,"프랜차이즈 스타",name+" 장기 소속과 인지도 달성",70,id);
                Add(level>=2,"legend:"+id,"구단 레전드",name+" 10년 이상 소속·인기도 75 이상",89,id);
            }
            foreach(var j in s.Career.JerseyHonors.Where(x=>x.Player==p&&x.Date<=date))
                Add(true,"jersey:"+j.ClubId,"영원한 "+j.Number+"번",s.League.Clubs[j.ClubId].Name(s.ClubName)+" 영구결번",96,j.ClubId);
            Add(s.Career.HallOfFame.Any(x=>x.Player==p&&x.Date<=date),"hall","명예의 전당 헌액자","명예의 전당 헌액",100);
            return earned;
        }

        // Actual first-team game feats (including playoffs); no narrative-based/random awards.
        public static IEnumerable<(PlayerData Player,PlayerTitleRecord Title)> GameFeats(BallGame g)
        {
            if(!g.Played||g.Forfeit||g.IsFutures)yield break;
            IEnumerable<(PlayerData,PlayerTitleRecord)> Side(int club,List<BattingLine> bats,List<PitchingLine> arms)
            {
                foreach(var b in bats)
                {
                    if(b.Player==null)continue;
                    if(b.Singles>0&&b.Doubles>0&&b.Triples>0&&b.HR>0)
                        yield return (b.Player,Grant(b.Player,"cycle","사이클링 히터","한 경기 사이클링 히트",g.Date,71,club));
                    if(b.HR>=3)
                        yield return (b.Player,Grant(b.Player,"triplehr","홈런 폭격기","한 경기 3홈런 이상",g.Date,57,club));
                }
                foreach(var a in arms)
                    if(a.Player!=null&&arms.Count==1&&a.Starts>0&&a.Outs>=27&&a.H==0)
                        yield return (a.Player,Grant(a.Player,"nohit","노히트 투수","9이닝 이상 노히트 완투",g.Date,84,club));
            }
            foreach(var pair in Side(g.Away.Id,g.AwayBatters,g.AwayPitchers).Concat(Side(g.Home.Id,g.HomeBatters,g.HomePitchers)))
                if(pair.Item2!=null)yield return pair;
            if(g.TacticalReport!=null)
                foreach(var e in g.TacticalReport.Events.Where(e=>e.Outgoing!=null&&e.Kind!=null&&e.Kind.StartsWith("주목:끝내기")))
                {
                    var t=Grant(e.Outgoing,"walkoff","끝내기 영웅","실제 끝내기 득점 플레이: "+e.Kind.Substring(3),g.Date,36,e.ClubId);
                    if(t!=null)yield return (e.Outgoing,t);
                }
        }

        // Existing version-33 and older saves earn titles from their recorded history
        // without replaying old news. Career/season recognitions use the migration date.
        public static void Backfill(GameSession s,DateTime date)
        {
            var players=s.League.Clubs.SelectMany(c=>RosterManagement.Players(c.Roster))
                .Concat(CareerData.KnownPlayers(s.League)).Concat(s.FreeAgents.Candidates.Select(c=>c.Player))
                .Concat(s.Tryouts.Candidates.Select(c=>c.Player)).Concat(s.Career.Retirements.Select(c=>c.Player))
                .Where(p=>p!=null).Distinct().ToList();
            foreach(var season in s.League.Seasons)
                foreach(var game in season.Schedule.Concat(season.Postseason?.Series.SelectMany(x=>x.Games)??Enumerable.Empty<BallGame>())
                    .Where(g=>g.Date<date).OrderBy(g=>g.Date))
                    foreach(var ignored in GameFeats(game)) { }
            foreach(var player in players) Evaluate(s,player,date);
        }
    }
}
