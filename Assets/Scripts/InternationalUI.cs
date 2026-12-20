using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void DrawInternational(Transform parent)
        {
            var t=_session.International.History.LastOrDefault();
            TradeLabel(parent,"국가대표 국제 초청대회 · 짝수 해 11월",28,_white,.035f,.65f,.965f,.73f,true);
            if(t==null){TradeLabel(parent,"첫 대회는 2028년 11월 예정입니다. 시즌 성적과 건강 상태를 바탕으로 자동 선발합니다.",23,_muted,.035f,.43f,.965f,.64f);return;}
            TradeLabel(parent,t.Year+"년 대한민국 "+t.Rank+"위 / 우리 구단 대표 "+t.Roster.Count(x=>x.ClubId==0)+"명",24,_white,.035f,.57f,.965f,.65f,true);
            var rows=RuntimeUI.ScrollArea(parent,"InternationalRows",new Vector2(.035f,.07f),new Vector2(.965f,.56f),Vector2.zero,Vector2.zero,Mathf.Max(500f,(t.Matches.Count+t.Roster.Count+4)*52f));
            int index=0;
            foreach(int i in Enumerable.Range(0,4).OrderByDescending(i=>t.Wins[i]).ThenByDescending(i=>t.RunDiff[i]).ThenBy(i=>i))
            {var row=LeagueRow(rows,index++,i==0);TradeLabel(row.transform,InternationalData.Nations[i]+" / "+t.Wins[i]+"승 / 득실 "+t.RunDiff[i],22,_white,.02f,0,.98f,1,true);}
            foreach(var game in t.Matches)
            {var row=LeagueRow(rows,index++,game.Home==0||game.Away==0);TradeLabel(row.transform,InternationalData.Nations[game.Home]+" "+game.HomeRuns+" : "+game.AwayRuns+" "+InternationalData.Nations[game.Away],22,_white,.02f,0,.98f,1);}
            foreach(var p in t.Roster)
            {var row=LeagueRow(rows,index++,p.ClubId==0);TradeLabel(row.transform,p.Name+" / "+p.Position+" / "+LeagueName(_session.League.Clubs[p.ClubId])+" / "+MilitaryRules.Label(p.Player),22,_white,.02f,0,.98f,1);}
        }
    }
}
