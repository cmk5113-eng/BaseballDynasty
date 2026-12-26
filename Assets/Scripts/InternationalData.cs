using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum InternationalKind { Legacy, WBC, Premier12, Olympics, AsianGames }

    public sealed class NationalSelection
    {
        public PlayerData Player;
        public int ClubId;
        public string Name, Position;
        public int AgeAtSelection, FAPoints;
        public bool Wildcard, ExemptionGranted;
    }
    public sealed class InternationalMatch
    {
        public int Home, Away, HomeRuns, AwayRuns;
        public string Stage;
    }
    public sealed class InternationalTournament
    {
        public int Year, Rank;
        public DateTime Date;
        public InternationalKind Kind;
        public readonly List<NationalSelection> Roster = new();
        public readonly List<InternationalMatch> Matches = new();
        public int[] Wins = new int[4], RunDiff = new int[4];
        public int[] FinalOrder;
    }
    public sealed class InternationalData
    {
        public static readonly string[] Nations = {"대한민국","일본","대만","미국"};
        public readonly List<InternationalTournament> History = new();

        public static InternationalKind KindForYear(int year)
        {
            if (year >= 2027 && (year-2027)%4==0) return InternationalKind.Premier12;
            if (year >= 2028 && (year-2028)%4==0) return InternationalKind.Olympics;
            if (year >= 2029 && (year-2029)%4==0) return InternationalKind.WBC;
            if (year >= 2030 && (year-2030)%4==0) return InternationalKind.AsianGames;
            return InternationalKind.Legacy;
        }
        public static DateTime? EventDate(int year)
        {
            switch (KindForYear(year))
            {
                case InternationalKind.WBC: return new DateTime(year,3,10);
                case InternationalKind.Premier12: return new DateTime(year,11,25);
                case InternationalKind.Olympics:
                case InternationalKind.AsianGames: return new DateTime(year,7,15);
                default: return null;
            }
        }
        public static string Name(InternationalKind kind)
        {
            switch (kind)
            {
                case InternationalKind.WBC: return "WBC";
                case InternationalKind.Premier12: return "프리미어12";
                case InternationalKind.Olympics: return "올림픽";
                case InternationalKind.AsianGames: return "아시안게임";
                default: return "기존 국제 초청대회";
            }
        }
        public static bool YouthOnly(InternationalKind kind) => kind==InternationalKind.Olympics || kind==InternationalKind.AsianGames;
        public static string SelectionRule(InternationalKind kind) => YouthOnly(kind) ? "만 23세 이하 + 와일드카드 최대 3명" : "연령 제한 없음";
        public static bool MedalEligible(InternationalKind kind,int rank) =>
            rank>0 && ((kind==InternationalKind.Olympics && rank==1) || (kind==InternationalKind.AsianGames && rank<=3));

        // KBO 국가대표 포상표: 등위별 최종 포인트 (참가·성적 포인트 합계), 1점 = FA 인정 1일.
        public static int RewardPoints(InternationalKind kind,int rank)
        {
            if (rank<=0) return 0;
            switch (kind)
            {
                case InternationalKind.WBC: return rank==1?60:rank==2?40:rank<=4?30:rank<=8?20:10;
                case InternationalKind.Premier12: return rank==1?50:rank==2?30:rank<=4?20:10;
                case InternationalKind.Olympics: return rank==1?60:rank==2?40:rank==3?30:10;
                case InternationalKind.AsianGames: return rank==1?25:10;
                default: return 0;
            }
        }
        public static void AwardSelection(NationalSelection selected,InternationalKind kind,int rank,DateTime date)
        {
            selected.ExemptionGranted=MedalEligible(kind,rank) && MilitaryRules.GrantMedalExemption(selected.Player,rank,date);
            selected.FAPoints=selected.ExemptionGranted?0:RewardPoints(kind,rank);
            selected.Player.NationalFAPoints+=selected.FAPoints;
        }

        public static string[] NationsFor(InternationalKind kind)
        {
            switch (kind)
            {
                case InternationalKind.WBC: return new[]{"대한민국","일본","대만","미국","도미니카공화국","푸에르토리코","베네수엘라","멕시코","쿠바","캐나다","호주","네덜란드","이탈리아","파나마","콜롬비아","체코","이스라엘","영국","브라질","니카라과"};
                case InternationalKind.Premier12: return new[]{"대한민국","일본","대만","미국","멕시코","베네수엘라","쿠바","네덜란드","푸에르토리코","도미니카공화국","호주","파나마"};
                case InternationalKind.Olympics: return new[]{"대한민국","일본","대만","미국","도미니카공화국","호주"};
                case InternationalKind.AsianGames: return new[]{"대한민국","일본","대만","중국","필리핀","홍콩","태국","파키스탄"};
                default: return Nations;
            }
        }
        private static float Rating(string n)
        {
            switch(n)
            {
                case "미국": case "도미니카공화국": return 85f;
                case "일본": case "베네수엘라": case "푸에르토리코": return 82f;
                case "멕시코": case "쿠바": return 78f;
                case "대만": return 76f;
                case "캐나다": case "호주": case "네덜란드": case "파나마": case "콜롬비아": case "이탈리아": return 72f;
                case "중국": case "체코": case "이스라엘": case "영국": case "브라질": case "니카라과": return 62f;
                default: return 51f;
            }
        }
        private static float Ability(PlayerData p) => p.IsPitcher ? (p.Stuff+p.Control+p.Velocity+p.Stamina)/4f : (p.Contact+p.Power+p.Discipline+p.Athleticism)/4f;
        private static float Merit(PlayerData p, LeagueSeason season, LeagueAnalytics analytics)
        {
            var record=season?.Record(p);
            float merit=Ability(p)*.6f;
            if(record==null)return merit;
            if(p.IsPitcher && record.Pitching.Outs>0)
                merit+=Math.Max(0,Math.Min(35, (6f-record.Pitching.ERA)*7f))*Math.Min(1f,record.Pitching.Outs/240f);
            else if(!p.IsPitcher && record.Batting.PA>0)
                merit+=Math.Max(0,Math.Min(35,analytics.WrcPlus(record.Batting)*.22f))*Math.Min(1f,record.Batting.PA/300f);
            return merit;
        }
        public static List<NationalSelection> SelectRoster(GameSession s,InternationalKind kind,DateTime date,LeagueSeason season)
        {
            var analytics=season==null?null:new LeagueAnalytics(season);
            var eligible=s.League.Clubs.SelectMany(c=>RosterManagement.Players(c.Roster)
                .Where(p=>!p.IsForeignPlayer&&!p.Retired&&p.ContractYears>0&&p.DraftEntrySeason<=date.Year&&(!MilitaryRules.IsServing(p,date)||p.MilitarySangmu)&&!PlayerLifeEvents.IsSuspended(p,date)&&!s.Injuries.IsUnavailable(p,date))
                .Select(p=>new NationalSelection {Player=p,ClubId=c.Id,Name=p.Name,Position=p.PrimaryPosition,AgeAtSelection=p.Age}))
                .GroupBy(x=>x.Player).Select(g=>g.First()).OrderByDescending(x=>Merit(x.Player,season,analytics))
                .ThenBy(x=>x.Name,StringComparer.Ordinal).ToList();
            var roster=new List<NationalSelection>();
            if(YouthOnly(kind))
            {
                foreach(var w in eligible.Where(x=>x.AgeAtSelection>23).Take(3))
                {
                    w.Wildcard=true;roster.Add(w);
                }
                eligible=eligible.Where(x=>x.AgeAtSelection<=23).ToList();
            }
            roster.AddRange(eligible.Where(x=>x.Player.IsPitcher).Take(Math.Max(0,13-roster.Count(x=>x.Player.IsPitcher))));
            var hitters=eligible.Where(x=>!x.Player.IsPitcher).ToList();
            foreach(var pos in new[]{"C","1B","2B","3B","SS","LF","CF","RF"})
            {
                if(roster.Any(x=>x.Position==pos) || roster.Count(x=>!x.Player.IsPitcher)>=13) continue;
                var pick=hitters.FirstOrDefault(x=>x.Position==pos&&!roster.Contains(x));
                if(pick!=null)roster.Add(pick);
            }
            roster.AddRange(hitters.Where(x=>!roster.Contains(x)).Take(Math.Max(0,13-roster.Count(x=>!x.Player.IsPitcher))));
            return roster;
        }
        private static int Runs(GameRandom rng,float offense,float defense)
        {
            float mean=Math.Max(1.5f,Math.Min(8f,4.3f+(offense-defense)*.085f));
            double limit=Math.Exp(-mean), product=1;int k=0;
            do {k++;product*=rng.NextDouble();} while(product>limit && k<30);
            return k-1;
        }
        private static void Simulate(InternationalTournament t)
        {
            var nations=NationsFor(t.Kind);
            int n=nations.Length;
            int groups=t.Kind==InternationalKind.WBC?4:t.Kind==InternationalKind.Olympics?1:2;
            t.Wins=new int[n];t.RunDiff=new int[n];
            float strength=t.Roster.Count==0?50f:t.Roster.Average(x=>Ability(x.Player));
            // The youth tournament opponents are evaluated on a slightly younger talent scale.
            var ratings=nations.Select((x,i)=>i==0?strength:Rating(x)-(YouthOnly(t.Kind)?3f:0f)).ToArray();
            var rng=new GameRandom(t.Year*101+8371);
            int Play(int a,int b,string stage)
            {
                int ar=Runs(rng,ratings[a],ratings[b]),br=Runs(rng,ratings[b],ratings[a]);
                if(ar==br){if(rng.NextDouble()<.5)ar++;else br++;}
                int winner=ar>br?a:b;
                t.Matches.Add(new InternationalMatch {Home=a,Away=b,HomeRuns=ar,AwayRuns=br,Stage=stage});
                t.Wins[winner]++;t.RunDiff[a]+=ar-br;t.RunDiff[b]+=br-ar;
                return winner;
            }
            int Other(int a,int b,int winner)=>winner==a?b:a;
            IOrderedEnumerable<int> Sort(IEnumerable<int> ids)=>ids.OrderByDescending(i=>t.Wins[i]).ThenByDescending(i=>t.RunDiff[i]).ThenBy(i=>i);
            var ranked=new List<int[]>();
            var eliminated=new List<int>();
            for(int g=0;g<groups;g++)
            {
                var ids=Enumerable.Range(0,n).Where(i=>i%groups==g).ToArray();
                for(int i=0;i<ids.Length;i++)for(int j=i+1;j<ids.Length;j++)Play(ids[i],ids[j],"조별리그");
                var order=Sort(ids).ToArray();ranked.Add(order);
                eliminated.AddRange(order.Skip(groups==1?4:2));
            }
            var quarterLosers=new List<int>();
            int[] semis;
            if(groups==4)
            {
                int[] a={ranked[0][0],ranked[1][0],ranked[2][0],ranked[3][0]};
                int[] b={ranked[1][1],ranked[0][1],ranked[3][1],ranked[2][1]};
                var winners=new int[4];
                for(int i=0;i<4;i++){winners[i]=Play(a[i],b[i],"8강");quarterLosers.Add(Other(a[i],b[i],winners[i]));}
                semis=new[]{winners[0],winners[2],winners[1],winners[3]};
            }
            else if(groups==2) semis=new[]{ranked[0][0],ranked[1][1],ranked[1][0],ranked[0][1]};
            else semis=new[]{ranked[0][0],ranked[0][3],ranked[0][1],ranked[0][2]};
            int s1=Play(semis[0],semis[1],"4강"),s2=Play(semis[2],semis[3],"4강");
            int l1=Other(semis[0],semis[1],s1),l2=Other(semis[2],semis[3],s2);
            int bronze=Play(l1,l2,"3·4위전"),gold=Play(s1,s2,"결승");
            t.FinalOrder=new[]{gold,Other(s1,s2,gold),bronze,Other(l1,l2,bronze)}
                .Concat(Sort(quarterLosers)).Concat(Sort(eliminated)).ToArray();
            t.Rank=Array.IndexOf(t.FinalOrder,0)+1;
        }
        public string Advance(GameSession s,DateTime from,DateTime to)
        {
            string summary="";
            for(int year=from.Year;year<=to.Year;year++)
            {
                var kind=KindForYear(year);var scheduled=EventDate(year);
                if(!scheduled.HasValue)continue;
                var date=scheduled.Value;
                if(from>=date || to<date || History.Any(x=>x.Year==year&&x.Kind==kind))continue;
                var season=kind==InternationalKind.WBC
                    ?s.League.Seasons.FirstOrDefault(x=>x.Year==year-1&&x.Complete)
                    :s.League.Seasons.FirstOrDefault(x=>x.Year==year);
                var t=new InternationalTournament {Year=year,Kind=kind,Date=date};
                t.Roster.AddRange(SelectRoster(s,kind,date,season));
                Simulate(t);
                History.Add(t);
                int exemptions=0,ownExemptions=0;
                foreach(var selected in t.Roster)
                {
                    var p=selected.Player;
                    AwardSelection(selected,kind,t.Rank,date);
                    PlayerPopularity.Change(p, t.Rank == 1 ? 4.5f : t.Rank <= 3 ? 3.5f : 2f, date, Name(kind) + " 국가대표");
                    if(selected.ExemptionGranted){exemptions++;if(selected.ClubId==0)ownExemptions++;}
                    p.TrainingFatigue=Math.Min(100f,p.TrainingFatigue+12f);
                    var mood=ClubhouseData.Profile(p);mood.Morale=Math.Min(100f,mood.Morale+(t.Rank==1?6f:2f));
                }
                int own=t.Roster.Count(x=>x.ClubId==0);
                if(own>0)s.Business.TryPublicReaction(to,0f,own*.3f,t.Rank==1?1f:.2f,own*150f,out _);
                string result=Name(kind)+": 대한민국 "+t.Rank+"위 / 우리 구단 대표 "+own+"명 / FA 포상 "+RewardPoints(kind,t.Rank)+"일 (병역혜택 신규 선수 제외)"
                    +(exemptions>0?" / 병역 혜택 "+exemptions+"명 (우리 "+ownExemptions+"명)":"");
                s.Newsroom.Publish(date,NewsCategory.League,year+" "+Name(kind)+" 종료 · 대한민국 "+t.Rank+"위",result,-1,own>0);
                summary+="\n"+result;
            }
            return summary;
        }
    }
}
