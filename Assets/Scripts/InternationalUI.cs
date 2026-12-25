using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private int _internationalView;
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
            RuntimeUI.Button(parent,"대회 결과",_internationalView==0?_session.ClubColor:_panel2,_white,new Vector2(.035f,.49f),new Vector2(.32f,.56f),Vector2.zero,Vector2.zero,()=>{_internationalView=0;ShowLeague();});
            RuntimeUI.Button(parent,"대표팀 명단 ("+t.Roster.Count+")",_internationalView==1?_session.ClubColor:_panel2,_white,new Vector2(.33f,.49f),new Vector2(.65f,.56f),Vector2.zero,Vector2.zero,()=>{_internationalView=1;ShowLeague();});
            RuntimeUI.Button(parent,"우리 구단 ("+t.Roster.Count(x=>x.ClubId==0)+")",_internationalView==2?_session.ClubColor:_panel2,_white,new Vector2(.66f,.49f),new Vector2(.965f,.56f),Vector2.zero,Vector2.zero,()=>{_internationalView=2;ShowLeague();});
            var finalOrder=t.FinalOrder??Enumerable.Range(0,nations.Length).OrderByDescending(i=>t.Wins[i]).ThenByDescending(i=>t.RunDiff[i]).ThenBy(i=>i).ToArray();
            var results=RuntimeUI.ScrollArea(parent,"InternationalRows",new Vector2(.035f,.07f),new Vector2(.965f,.48f),Vector2.zero,Vector2.zero,Mathf.Max(500f,(_internationalView==0?t.Matches.Count+nations.Length:t.Roster.Count)*59f));
            int r=0;
            if(_internationalView==0) {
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
            } else
            foreach(var p in t.Roster.Where(x=>_internationalView!=2||x.ClubId==0))
            {
                var row=LeagueRow(results,r++,p.ClubId==0);
                string age=p.AgeAtSelection>0?" / "+p.AgeAtSelection+"세"+(p.Wildcard?" (WC)":""):"";
                string reward=t.Kind==InternationalKind.Legacy?"":p.ExemptionGranted?" / 병역혜택 · FA 포상 제외":" / FA +"+p.FAPoints+"일";
                TradeLabel(row.transform,p.Name+" / "+p.Position+" / "+(p.ClubId>=0&&p.ClubId<_session.League.Clubs.Count?LeagueName(_session.League.Clubs[p.ClubId]):"미소속")+age+reward,20,_white,.02f,0,.98f,1);
            }
        }
    }
}
