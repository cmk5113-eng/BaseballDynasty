using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void DrawInternational(Transform parent,int year)
        {
            var t=_session.International.History.LastOrDefault(x=>x.Year==year);
            var kind=InternationalData.KindForYear(year);
            var date=InternationalData.EventDate(year);
            TradeLabel(parent,year+"년 "+InternationalData.Name(t?.Kind??kind),28,_white,.035f,.65f,.965f,.73f,true);
            if(t==null)
            {
                TradeLabel(parent,date.HasValue?date.Value.ToString("M월 d일")+" 개최 예정 / "+InternationalData.SelectionRule(kind):"예정된 국가대표 대회가 없습니다.",22,_muted,.035f,.56f,.965f,.65f);
                var rows=RuntimeUI.ScrollArea(parent,"InternationalSchedule",new Vector2(.035f,.07f),new Vector2(.965f,.55f),Vector2.zero,Vector2.zero,500f);
                int index=0;
                for(int upcoming=year;upcoming<year+4;upcoming++)
                {
                    var eventDate=InternationalData.EventDate(upcoming);
                    if(!eventDate.HasValue)continue;
                    var eventKind=InternationalData.KindForYear(upcoming);
                    var row=LeagueRow(rows,index++,upcoming==year);
                    TradeLabel(row.transform,eventDate.Value.ToString("yyyy.MM.dd")+" / "+InternationalData.Name(eventKind)+" / "+InternationalData.SelectionRule(eventKind),22,_white,.02f,0,.98f,1,true);
                }
                return;
            }
            var nations=InternationalData.NationsFor(t.Kind);
            TradeLabel(parent,t.Date.ToString("M월 d일")+" · 대한민국 "+t.Rank+"위 / 우리 구단 대표 "+t.Roster.Count(x=>x.ClubId==0)+"명 / 병역혜택 "+t.Roster.Count(x=>x.ExemptionGranted)+"명",23,_white,.035f,.57f,.965f,.65f,true);
            var finalOrder=t.FinalOrder??Enumerable.Range(0,nations.Length).OrderByDescending(i=>t.Wins[i]).ThenByDescending(i=>t.RunDiff[i]).ThenBy(i=>i).ToArray();
            var results=RuntimeUI.ScrollArea(parent,"InternationalRows",new Vector2(.035f,.07f),new Vector2(.965f,.56f),Vector2.zero,Vector2.zero,Mathf.Max(500f,(t.Matches.Count+t.Roster.Count+nations.Length+4)*52f));
            int r=0;
            foreach(int i in finalOrder)
            {
                var row=LeagueRow(results,r++,i==0);
                TradeLabel(row.transform,(Array.IndexOf(finalOrder,i)+1)+"위 / "+nations[i]+" / "+t.Wins[i]+"승 / 득실 "+t.RunDiff[i],22,_white,.02f,0,.98f,1,true);
            }
            foreach(var game in t.Matches)
            {
                var row=LeagueRow(results,r++,game.Home==0||game.Away==0);
                string stage=string.IsNullOrEmpty(game.Stage)?"":game.Stage+" / ";
                TradeLabel(row.transform,stage+nations[game.Home]+" "+game.HomeRuns+" : "+game.AwayRuns+" "+nations[game.Away],22,_white,.02f,0,.98f,1);
            }
            foreach(var p in t.Roster)
            {
                var row=LeagueRow(results,r++,p.ClubId==0);
                string age=p.AgeAtSelection>0?" / "+p.AgeAtSelection+"세"+(p.Wildcard?" (WC)":""):"";
                string reward=t.Kind==InternationalKind.Legacy?"":p.ExemptionGranted?" / 병역혜택 · FA 포상 제외":" / FA +"+p.FAPoints+"일";
                TradeLabel(row.transform,p.Name+" / "+p.Position+" / "+LeagueName(_session.League.Clubs[p.ClubId])+age+reward,20,_white,.02f,0,.98f,1);
            }
        }
    }
}
