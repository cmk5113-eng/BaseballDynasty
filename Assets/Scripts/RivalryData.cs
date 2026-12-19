using System;
using System.Linq;
using System.Collections.Generic;

namespace BaseballDynasty
{
    public sealed class RivalrySummary
    {
        public int ClubId, Wins, Losses, Ties, CloseGames, PostseasonGames, RecentGames, Intensity;
        public int Games => Wins+Losses+Ties;
        public string Label => Intensity>=70?"격전 라이벌":Intensity>=45?"라이벌":Intensity>=25?"경쟁 관계":"일반 상대";
    }
    public static class RivalryData
    {
        public static RivalrySummary Summary(LeagueSimulation league,int own,int rival,DateTime before,bool allHistory=false)
        {
            var r=new RivalrySummary {ClubId=rival};
            if(own==rival)return r;
            var games=league.Seasons.Where(s=>s.Year<=before.Year && (allHistory||s.Year>=before.Year-2)).SelectMany(s=>
                s.Schedule.Concat(s.Postseason==null?Enumerable.Empty<BallGame>():s.Postseason.Series.SelectMany(x=>x.Games)))
                .Where(g=>g.Played && g.Date<before && g.Involves(own)&&g.Involves(rival)).ToList();
            foreach(var g in games)
            {
                int result=g.ResultFor(own);if(result>0)r.Wins++;else if(result<0)r.Losses++;else r.Ties++;
                if(Math.Abs(g.HomeRuns-g.AwayRuns)<=1)r.CloseGames++;
                if(g.PostseasonStage>=0)r.PostseasonGames++;
                if(g.Date>=before.AddYears(-1))r.RecentGames++;
            }
            if(r.Games>0)
            {
                float balance=1f-Math.Abs(r.Wins-r.Losses)/(float)Math.Max(1,r.Wins+r.Losses);
                float close=r.CloseGames/(float)r.Games;
                r.Intensity=(int)Math.Min(100,Math.Min(20,r.RecentGames*1.2f)+balance*25f*Math.Min(1f,r.Games/12f)+close*20f+Math.Min(35,r.PostseasonGames*5f));
            }
            return r;
        }
        public static float DemandBonus(LeagueSimulation league,int home,int away,DateTime date) =>
            Math.Max(0,Summary(league,home,away,date).Intensity-25)*.0012f;
    }
}
