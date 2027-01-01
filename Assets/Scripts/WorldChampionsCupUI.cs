using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _wccView; // 0: bracket, 1: ranking, 2: overseas players
        private int _wccYear;

        private void WccButton(Transform parent, string label, float x1, float x2, Action action, bool active=false, bool enabled=true)
        {
            var b=RuntimeUI.Button(parent,label,active?_session.ClubColor:_panel2,_white,
                new Vector2(x1,.865f),new Vector2(x2,.93f),Vector2.zero,Vector2.zero,()=>action());
            b.interactable=enabled;
        }

        private void ShowWorldChampionsCup()
        {
            var page=CreateWorkspacePage(MainSection.League,5,"WorldChampionsCup","월드 챔피언스 컵");
            var cup=_session.WorldCup;
            var history=cup.History.OrderByDescending(e=>e.Year).ToList();
            var edition=history.FirstOrDefault(e=>e.Year==_wccYear)??history.FirstOrDefault();
            if(edition!=null)_wccYear=edition.Year;
            int next=WorldChampionsCup.NextYear(_session.Calendar.CurrentDate);
            int titles=history.Count(e=>e.Champion=="KR"&&e.Entry("KR").DomesticClubId==0);
            WccButton(page.transform,"대진 및 결과",.035f,.19f,()=>{_wccView=0;ShowWorldChampionsCup();},_wccView==0);
            WccButton(page.transform,"리그 랭킹",.20f,.34f,()=>{_wccView=1;ShowWorldChampionsCup();},_wccView==1);
            WccButton(page.transform,"해외 진출 선수",.35f,.53f,()=>{_wccView=2;ShowWorldChampionsCup();},_wccView==2);
            TradeLabel(page.transform,(next>DynastyEnding.LastYearFor(_session)?"운영 기간 내 추가 대회 없음":"다음 대회 "+next+"년 11월 28일")+"  ·  우리 구단 우승 "+titles+"회",20,_white,.55f,.865f,.965f,.93f,true);
            if(_wccView==1)
            {
                TradeLabel(page.transform,"다음 대회 출전 방식 · 리그 랭킹",30,_white,.035f,.78f,.965f,.855f,true);
                TradeLabel(page.transform,"상위 4개 리그 우승 구단 자동 진출 · 5~12위는 예선 · 대회 성적으로 순위 변동",20,_muted,.035f,.725f,.965f,.78f);
                WccRow(page.transform,.665f,.72f,_panel2,"순위","리그","랭킹 점수","출전 방식",true);
                var rankings=cup.Ordered();
                for(int i=0;i<rankings.Count;i++)
                {
                    var r=rankings[i];
                    float hi=.66f-i*.052f;
                    WccRow(page.transform,hi-.049f,hi,i%2==0?_panel:_panel2,(i+1).ToString(),
                        WorldChampionsCup.Country(r.Code),r.Points.ToString("0"),i<4?"본선 자동 진출":"대륙별 플레이오프",false,r.Code=="KR");
                }
                return;
            }
            if(edition==null)
            {
                TradeLabel(page.transform,"아직 개최된 대회가 없습니다",34,_white,.035f,.72f,.965f,.84f,true);
                TradeLabel(page.transform,"첫 대회 "+WorldChampionsCup.FirstYear+"년 11월 28일 · 4년마다 개최\n한국시리즈 우승 구단이 한국 대표로 출전합니다.\n12개 리그 우승 구단 중 상위 4개는 본선 직행, 나머지는 대륙별 플레이오프를 치릅니다.\n예선·8강·4강 3전 2승제 / 결승 5전 3승제\n미국·일본은 기존 해외 이적 구단을 사용하며, 현지 활약 선수의 전력을 반영합니다.\n해외 리그 순위와 경기 결과는 가상 산정하며 국내 기록에는 합산하지 않습니다.",25,_muted,.035f,.35f,.965f,.70f);
                return;
            }
            int index=history.IndexOf(edition);
            RuntimeUI.Button(page.transform,"◀",_panel2,_white,new Vector2(.035f,.785f),new Vector2(.09f,.85f),Vector2.zero,Vector2.zero,()=>{
                if(index+1<history.Count){_wccYear=history[index+1].Year;ShowWorldChampionsCup();}
            }).interactable=index+1<history.Count;
            RuntimeUI.Button(page.transform,"▶",_panel2,_white,new Vector2(.265f,.785f),new Vector2(.32f,.85f),Vector2.zero,Vector2.zero,()=>{
                if(index>0){_wccYear=history[index-1].Year;ShowWorldChampionsCup();}
            }).interactable=index>0;
            TradeLabel(page.transform,edition.Year+"년 대회",27,_white,.11f,.785f,.26f,.85f,true);
            TradeLabel(page.transform,"우승  "+edition.Entry(edition.Champion).Label+"  ·  한국 "+edition.Result("KR"),24,new Color(1f,.83f,.38f),.35f,.785f,.965f,.85f,true);
            if(_wccView==2)
            {
                DrawWccOverseasPlayers(page.transform,edition);
                return;
            }
            WccRow(page.transform,.71f,.77f,_panel2,"라운드","대진 (왼쪽 / 오른쪽)","시리즈","경기별 점수 · 승자",true);
            for(int i=0;i<edition.Series.Count;i++)
            {
                var series=edition.Series[i];
                var a=edition.Entry(series.A);var b=edition.Entry(series.B);
                float hi=.705f-i*.059f;
                var panel=RuntimeUI.Panel(page.transform,"WccSeries"+i,i%2==0?_panel:_panel2,new Vector2(.035f,hi-.055f),new Vector2(.965f,hi),Vector2.zero,Vector2.zero);
                bool korean=series.A=="KR"||series.B=="KR";
                bool reunion=korean&&(a.OverseasPlayers.Any(p=>edition.ReunionSeries(a,p)==series)||b.OverseasPlayers.Any(p=>edition.ReunionSeries(b,p)==series));
                var color=reunion?new Color(1f,.83f,.38f):korean?new Color(.60f,.80f,1f):_white;
                TradeLabel(panel.transform,series.Stage+(reunion?" · 재회":""),reunion?18:21,color,.012f,0,.135f,1,true);
                TradeLabel(panel.transform,a.Label+" ("+a.Rank+")  /  "+b.Label+" ("+b.Rank+")",19,color,.14f,0,.57f,1);
                TradeLabel(panel.transform,series.WinsA+" - "+series.WinsB,24,color,.58f,0,.68f,1,true);
                TradeLabel(panel.transform,string.Join("  ",series.Games.Select(g=>g.A+":"+g.B))+"  ·  "+WorldChampionsCup.Country(series.Winner)+" 승",18,color,.70f,0,.995f,1);
            }
            TradeLabel(page.transform,"괄호: 개최 당시 리그 랭킹 · 금색: 친정팀 재회 · 실제 국내 리그 기록에는 미합산",18,_muted,.035f,.006f,.965f,.049f);
        }

        private void DrawWccOverseasPlayers(Transform parent,WorldCupEdition edition)
        {
            var players=edition.Entries.SelectMany(e=>e.OverseasPlayers.Select(p=>(Entry:e,Player:p)))
                .OrderByDescending(x=>edition.ReunionSeries(x.Entry,x.Player)!=null).ThenBy(x=>x.Entry.Rank).ThenBy(x=>x.Player.OriginClubId).ToList();
            TradeLabel(parent,"해외 진출 선수 · WCC 전력 반영",28,_white,.035f,.705f,.965f,.77f,true);
            TradeLabel(parent,"현지 소속·최근 완료 시즌의 역할을 기준으로 산정 · 금색은 실제 친정팀과 대결한 선수",19,_muted,.035f,.645f,.965f,.705f);
            if(players.Count==0)
            {
                TradeLabel(parent,"이 대회에 전력 반영 대상으로 기록된 해외 진출 선수가 없습니다.\n(이전 버전에서 완료된 대회에는 선수별 전력 기록이 없습니다.)",24,_muted,.035f,.41f,.965f,.60f);
                return;
            }
            var header=RuntimeUI.Panel(parent,"WccOverseasHeader",_panel2,new Vector2(.035f,.59f),new Vector2(.965f,.645f),Vector2.zero,Vector2.zero);
            TradeLabel(header.transform,"선수 / 포지션",20,_muted,.012f,0,.23f,1,true);
            TradeLabel(header.transform,"해외 소속 / 친정팀",20,_muted,.24f,0,.52f,1,true);
            TradeLabel(header.transform,"현지 역할",20,_muted,.53f,0,.74f,1,true);
            TradeLabel(header.transform,"전력 기여 / 결과",20,_muted,.75f,0,.995f,1,true);
            float rowHeight=68f;
            var content=RuntimeUI.ScrollArea(parent,"WccOverseasPlayers",new Vector2(.035f,.045f),new Vector2(.965f,.585f),
                Vector2.zero,Vector2.zero,Mathf.Max(120f,players.Count*rowHeight));
            for(int i=0;i<players.Count;i++)
            {
                var x=players[i];var p=x.Player;var reunion=edition.ReunionSeries(x.Entry,p);
                var row=RuntimeUI.Panel(content,"Overseas"+i,i%2==0?_panel:_panel2,new Vector2(0,1),new Vector2(1,1),
                    new Vector2(0,-(i+1)*rowHeight+3),new Vector2(0,-i*rowHeight));
                var color=reunion!=null?new Color(1f,.83f,.38f):_white;
                TradeLabel(row.transform,p.Name+" · "+p.Position,22,color,.012f,0,.23f,1,true);
                TradeLabel(row.transform,x.Entry.ClubName+"\n친정팀 "+p.OriginClubName,19,color,.24f,0,.52f,1);
                TradeLabel(row.transform,p.Role,19,color,.53f,0,.74f,1);
                string result=reunion!=null?"친정팀 재회 · "+reunion.Stage+" / "+(reunion.Winner==x.Entry.Code?"승":"패"):edition.Result(x.Entry.Code);
                TradeLabel(row.transform,p.Contribution+"\n"+result,18,color,.75f,0,.995f,1);
            }
        }

        private void WccRow(Transform parent,float lo,float hi,Color background,string a,string b,string c,string d,bool header,bool highlight=false)
        {
            var panel=RuntimeUI.Panel(parent,"WccRow",background,new Vector2(.035f,lo),new Vector2(.965f,hi),Vector2.zero,Vector2.zero);
            var color=highlight?new Color(.60f,.80f,1f):header?_muted:_white;
            TradeLabel(panel.transform,a,21,color,.012f,0,.135f,1,header||highlight);
            TradeLabel(panel.transform,b,21,color,.14f,0,.57f,1,header||highlight);
            TradeLabel(panel.transform,c,21,color,.58f,0,.68f,1,header||highlight);
            TradeLabel(panel.transform,d,20,color,.70f,0,.995f,1,header||highlight);
        }
    }
}
