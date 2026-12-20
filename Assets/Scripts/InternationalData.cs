using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class NationalSelection
    {
        public PlayerData Player;
        public int ClubId;
        public string Name, Position;
    }
    public sealed class InternationalMatch
    {
        public int Home, Away, HomeRuns, AwayRuns;
    }
    public sealed class InternationalTournament
    {
        public int Year, Rank;
        public DateTime Date;
        public readonly List<NationalSelection> Roster = new();
        public readonly List<InternationalMatch> Matches = new();
        public int[] Wins = new int[4], RunDiff = new int[4];
    }
    public sealed class InternationalData
    {
        public static readonly string[] Nations = {"대한민국","일본","대만","미국"};
        public readonly List<InternationalTournament> History = new();
        private static float Ability(PlayerData p) => p.IsPitcher ? (p.Stuff+p.Control+p.Velocity+p.Stamina)/4f : (p.Contact+p.Power+p.Discipline+p.Athleticism)/4f;
        private static float Merit(PlayerData p, LeagueSeason season)
        {
            var record=season?.Record(p);
            float merit=Ability(p)*.6f;
            if(record==null)return merit;
            if(p.IsPitcher && record.Pitching.Outs>0)
                merit+=Math.Max(0,Math.Min(35, (6f-record.Pitching.ERA)*7f))*Math.Min(1f,record.Pitching.Outs/240f);
            else if(!p.IsPitcher && record.Batting.PA>0)
                merit+=Math.Max(0,Math.Min(35,season.ApproxWrcPlus(record.Batting)*.22f))*Math.Min(1f,record.Batting.PA/300f);
            return merit;
        }
        private static int Runs(GameRandom rng,float offense,float defense)
        {
            float mean=Math.Max(1.5f,Math.Min(8f,4.3f+(offense-defense)*.085f));
            double limit=Math.Exp(-mean), product=1;int k=0;
            do {k++;product*=rng.NextDouble();} while(product>limit && k<30);
            return k-1;
        }
        public string Advance(GameSession s,DateTime from,DateTime to)
        {
            int year=to.Year;
            var date=new DateTime(year,11,25);
            if(year%2!=0 || from>=date || to<date || History.Any(x=>x.Year==year)) return "";
            var season=s.League.Seasons.FirstOrDefault(x=>x.Year==year && x.Complete);
            if(season==null)return "";
            var eligible=s.League.Clubs.SelectMany(c=>RosterManagement.Players(c.Roster).Where(p=>!p.IsForeignPlayer&&!p.Retired&&p.ContractYears>0&&!MilitaryRules.IsServing(p,date)&&!s.Injuries.IsUnavailable(p,date))
                .Select(p=>new NationalSelection {Player=p,ClubId=c.Id,Name=p.Name,Position=p.PrimaryPosition})).OrderByDescending(x=>Merit(x.Player,season)).ToList();
            var t=new InternationalTournament {Year=year,Date=date};
            t.Roster.AddRange(eligible.Where(x=>x.Player.IsPitcher).Take(13));
            var hitters=eligible.Where(x=>!x.Player.IsPitcher).ToList();
            foreach(var pos in new[]{"C","1B","2B","3B","SS","LF","CF","RF"})
            {
                var pick=hitters.FirstOrDefault(x=>x.Position==pos&&!t.Roster.Contains(x));
                if(pick!=null)t.Roster.Add(pick);
            }
            t.Roster.AddRange(hitters.Where(x=>!t.Roster.Contains(x)).Take(Math.Max(0,13-t.Roster.Count(x=>!x.Player.IsPitcher))));
            float strength=t.Roster.Count==0?65f:t.Roster.Average(x=>Ability(x.Player));
            float[] ratings={strength,82f,76f,85f};
            var rng=new GameRandom(year*101+8371);
            for(int i=0;i<4;i++)for(int j=i+1;j<4;j++)
            {
                int a=Runs(rng,ratings[i],ratings[j]),b=Runs(rng,ratings[j],ratings[i]);
                if(a==b){if(rng.NextDouble()<.5)a++;else b++;}
                t.Matches.Add(new InternationalMatch {Home=i,Away=j,HomeRuns=a,AwayRuns=b});
                t.Wins[a>b?i:j]++;t.RunDiff[i]+=a-b;t.RunDiff[j]+=b-a;
            }
            t.Rank=Array.IndexOf(Enumerable.Range(0,4).OrderByDescending(i=>t.Wins[i]).ThenByDescending(i=>t.RunDiff[i]).ThenBy(i=>i).ToArray(),0)+1;
            History.Add(t);
            int exemptions = 0, ownExemptions = 0;
            foreach(var selected in t.Roster)
            {
                var p=selected.Player;
                if (MilitaryRules.GrantMedalExemption(p,t.Rank,date)) { exemptions++; if (selected.ClubId==0) ownExemptions++; }
                p.TrainingFatigue=Math.Min(100f,p.TrainingFatigue+12f);
                var mood=ClubhouseData.Profile(p);mood.Morale=Math.Min(100f,mood.Morale+(t.Rank==1?6f:2f));
            }
            int own=t.Roster.Count(x=>x.ClubId==0);
            if(own>0)s.Business.TryPublicReaction(to,0f,own*.3f,t.Rank==1?1f:.2f,own*150f,out _);
            return "\n국제 초청대회: 대한민국 "+t.Rank+"위 / 우리 구단 대표 "+own+"명" + (exemptions > 0 ? " / 병역 혜택 "+exemptions+"명 (우리 "+ownExemptions+"명)" : "");
        }
    }
}
