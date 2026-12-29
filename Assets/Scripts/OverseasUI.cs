using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenOverseasCenter()=>ShowOverseasCenter(0);
        private void ShowOverseasCenter(int tab)
        {
            var data=_session.Overseas;var date=_session.Calendar.CurrentDate;
            data.Prepare(_session,date);
            var dialog=RosterDialog("OverseasCenter",.09f,.06f);
            TradeLabel(dialog.transform,"해외 진출 / 포스팅",37,_white,.035f,.91f,.55f,.99f,true);
            TradeLabel(dialog.transform,date.ToString("yyyy.MM.dd")+" · 승인 대기 "+data.OwnPending+" / 협상 "+
                data.Cases.Count(c=>c.OriginClubId==0&&c.Status==OverseasStatus.Negotiating)+"건",20,_green,.57f,.91f,.965f,.99f,true);
            TradeLabel(dialog.transform,"7 인정시즌 · 11/1~12/5 신청 · 30일 협상 · MLB 인원 제한 없음 / 일본 연 1명   |   올해 이적료 "+
                data.Income(0,date.Year).ToString("N2")+"억 / 누적 "+data.TotalIncome(0).ToString("N2")+"억",20,_muted,.035f,.835f,.965f,.91f);
            string[] tabs={"신청 · 협상","진출 가능 선수","해외 활동 · 복귀","전체 이력"};
            for(int i=0;i<tabs.Length;i++)
            {
                int k=i;
                RuntimeUI.Button(dialog.transform,tabs[i],tab==i?_session.ClubColor:_panel2,_white,
                    new Vector2(.035f+i*.235f,.76f),new Vector2(.255f+i*.235f,.825f),Vector2.zero,Vector2.zero,()=>ShowOverseasCenter(k));
            }
            float[] bounds={0f,.20f,.37f,.56f,.74f,.89f,1f};
            var header=RuntimeUI.Panel(dialog.transform,"OverseasHeader",_panel2,new Vector2(.035f,.69f),new Vector2(.965f,.75f),Vector2.zero,Vector2.zero);
            string[] columns=tab==1?new[]{"선수","구단","포지션 / 나이","인정연수","상태","선택"}:new[]{"선수","원소속","경로","진행","기한 / 종료","이적료"};
            LeagueColumns(header.transform,columns,bounds,true);
            if(tab==1)
            {
                var players=RosterManagement.Players(_session.Roster).Where(p=>!p.Retired&&!p.IsForeignPlayer&&OverseasRules.Projected(p,date)>=7)
                    .OrderByDescending(p=>OverseasRules.Merit(_session,p,date.Year)).ThenBy(p=>p.Name).ToList();
                var content=RuntimeUI.ScrollArea(dialog.transform,"OverseasEligible",new Vector2(.035f,.12f),new Vector2(.965f,.685f),
                    Vector2.zero,Vector2.zero,Mathf.Max(430,players.Count*59));
                for(int i=0;i<players.Count;i++)
                {
                    var p=players[i];var entry=data.Active(p);
                    string problem=data.RequestProblem(_session,p,0,date);
                    var row=LeagueRow(content,i,true,()=>ShowOverseasDetail(p,entry,()=>ShowOverseasCenter(tab)));
                    LeagueColumns(row.transform,new[]{DisplayPlayerName(p),_session.ClubName,p.PrimaryPosition+" / "+p.Age+"세",
                        OverseasRules.Projected(p,date)+"시즌",entry?.StatusLabel??(problem==null?"신청 가능":"조건 확인"),"보기"},bounds);
                }
                if(players.Count==0)TradeLabel(content,"해외 진출 인정연수 7시즌을 충족한 소속 선수가 없습니다.",23,_muted,.025f,.84f,.975f,.98f);
            }
            else
            {
                var rows=data.Cases.Where(c=>tab==0?c.Pending:tab==2?c.Away:true)
                    .OrderByDescending(c=>c.OriginClubId==0).ThenByDescending(c=>c.Status==OverseasStatus.Requested)
                    .ThenByDescending(c=>c.Requested).ThenBy(c=>c.Player.Name).ToList();
                var content=RuntimeUI.ScrollArea(dialog.transform,"OverseasRows",new Vector2(.035f,.12f),new Vector2(.965f,.685f),
                    Vector2.zero,Vector2.zero,Mathf.Max(430,rows.Count*59));
                for(int i=0;i<rows.Count;i++)
                {
                    var c=rows[i];var row=LeagueRow(content,i,c.OriginClubId==0,()=>ShowOverseasDetail(c.Player,c,()=>ShowOverseasCenter(tab)));
                    DateTime due=c.Away?c.ContractEnd:c.Pending?c.Deadline:c.Resolved;
                    LeagueColumns(row.transform,new[]{DisplayPlayerName(c.Player),_session.League.Clubs[c.OriginClubId].Name(_session.ClubName),
                        c.RouteLabel,c.StatusLabel,due==default?"-":due.ToString("yy.MM.dd"),c.Accepted==null?"-":c.FeeEok.ToString("0.0")+"억"},bounds);
                }
                if(rows.Count==0)TradeLabel(content,"현재 표시할 해외 진출 내역이 없습니다.",23,_muted,.025f,.84f,.975f,.98f);
            }
            RuntimeUI.Button(dialog.transform,"닫기",_accent,_white,new Vector2(.73f,.025f),new Vector2(.965f,.10f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowOverseasDetail(PlayerData p,OverseasCase entry,Action back)
        {
            var data=_session.Overseas;var date=_session.Calendar.CurrentDate;
            var dialog=RosterDialog("OverseasDetail",.17f,.09f);
            TradeLabel(dialog.transform,DisplayPlayerName(p)+" · "+p.PrimaryPosition+" · "+p.Age+"세",36,_white,.04f,.88f,entry?.Away==true ? .72f : .96f,.98f,true);
            if(entry?.Away==true)
                RuntimeUI.Button(dialog.transform,_session.Scouting.IsWatched(p)?"관심 해제":"관심 등록",_panel2,_white,
                    new Vector2(.73f,.89f),new Vector2(.96f,.98f),Vector2.zero,Vector2.zero,()=>{
                        if(!_session.Scouting.ToggleWatch(p))
                        {
                            ShowModal("관심 선수","관심 목록은 최대 50명입니다.","닫기","돌아가기",()=>ShowOverseasDetail(p,entry,back));
                            return;
                        }
                        string save=AutoSaveReport();
                        if(!string.IsNullOrEmpty(save))Debug.Log(save);
                        ShowOverseasDetail(p,entry,back);
                    });
            string body=data.PlayerSummary(p,date)+"\n야망: "+ContractRules.AmbitionLabel(p)+" · "+ContractRules.AmbitionStatus(p)+
                "\n국내 통산: "+CareerData.Totals(_session.League,p).Brief;
            if(entry!=null)
            {
                body+="\n\n["+entry.RouteLabel+" · "+entry.StatusLabel+"]\n원소속 "+_session.League.Clubs[entry.OriginClubId].Name(_session.ClubName)+
                    "\n신청/관심 "+entry.Requested.ToString("yyyy.MM.dd")+" / 협상·승인 기한 "+entry.Deadline.ToString("yyyy.MM.dd")+
                    "\n"+entry.Detail;
                if(entry.Offers.Count>0)body+="\n\n[해외 구단 오퍼]\n"+string.Join("\n\n",entry.Offers.Select((o,i)=>(i+1)+". "+o.Summary+(o==entry.Accepted?" · 계약 확정":"")));
                if(entry.Status==OverseasStatus.AwaitingReturn)body+="\n\n복귀 제안: 1년 / 연봉 "+data.ReturnSalary(entry).ToString("0.00")+"억";
                var usOffer=entry.Accepted??entry.Offers.FirstOrDefault(o=>o.League!=OverseasLeague.Japan);
                if(usOffer!=null&&usOffer.League!=OverseasLeague.Japan&&(entry.Pending||entry.Status==OverseasStatus.Abroad))
                {
                    float chance=OverseasRules.MajorSuccessChance(p,entry.Merit,usOffer.League==OverseasLeague.Minor,
                        PlayerAging.Burden(p,_session.Injuries,date),0,entry.MajorSeasons.LastOrDefault());
                    body+="\n건강 기준 MLB 주전·핵심 보직 정착 전망: 약 "+Mathf.RoundToInt(chance*20f)*5+"%";
                }
                if(entry.MajorSeasons.Count>0)body+="\n\n[미국 리그 시즌 이력]\n"+string.Join("\n",entry.MajorSeasons.OrderByDescending(y=>y.Season).Select(y=>y.Summary));
                if(entry.Status==OverseasStatus.Abroad)body+="\n\n해외 경기 자체는 생성하지 않습니다. 미국 리그는 시즌별 정착·부상·연장 여부를 따로 판정합니다. 계약 종료 후 국내 복귀 절차가 열립니다.";
            }
            else
            {
                string mlbProblem=data.RequestProblem(_session,p,0,date,OverseasRoute.Posting);
                string japanProblem=data.RequestProblem(_session,p,0,date,OverseasRoute.JapanTransfer);
                body+="\n\nMLB 포스팅: "+(mlbProblem??"신청 가능")+"\n일본 구단 양도: "+(japanProblem??"신청 가능")+
                    "\n\n미국 포스팅은 인원 제한 없이 복수 선수 동시 협상이 가능합니다. 선수별 승인 후 30일간 계약을 협상하며 성사 여부는 독립적으로 결정됩니다. 일본 양도는 구단당 연 1명입니다. FA 자격 취득 및 승인 시 자유 해외 계약으로 전환되며 구단 이적료는 없을 수 있습니다.";
            }
            var scroll=RuntimeUI.ScrollArea(dialog.transform,"OverseasDetailBody",new Vector2(.04f,.22f),new Vector2(.96f,.86f),Vector2.zero,Vector2.zero,
                Mathf.Max(375f,body.Split('\n').Sum(line=>Mathf.Max(1,Mathf.CeilToInt(line.Length/43f)))*29f));
            RuntimeUI.Label(scroll,body,23,_muted,TextAnchor.UpperLeft,FontStyle.Normal,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            void Result(Func<string> act)
            {
                string problem=act();
                if(problem!=null){ShowModal("해외 진출",problem,"닫기","돌아가기",()=>ShowOverseasDetail(p,data.Active(p)??entry,back));return;}
                _session.RosterManagement.ReviewAll(date);_session.Clubhouse.CaptureRosters(_session,date);
                string save=AutoSaveReport();
                if(!string.IsNullOrEmpty(save))Debug.Log(save);
                ShowOverseasDetail(p,data.Active(p)??data.Cases.LastOrDefault(c=>c.Player==p),back);
            }
            if(entry==null&&_session.RosterManagement.Owns(p))
            {
                var mlb=RuntimeUI.Button(dialog.transform,"MLB 신청",_session.ClubColor,_white,new Vector2(.04f,.05f),new Vector2(.25f,.15f),Vector2.zero,Vector2.zero,
                    ()=>Result(()=>data.Request(_session,p,0,date,OverseasRoute.Posting,out _)));
                var japan=RuntimeUI.Button(dialog.transform,"일본 진출 협의",_panel2,_white,new Vector2(.27f,.05f),new Vector2(.49f,.15f),Vector2.zero,Vector2.zero,
                    ()=>Result(()=>data.Request(_session,p,0,date,OverseasRoute.JapanTransfer,out _)));
                mlb.interactable=data.RequestProblem(_session,p,0,date,OverseasRoute.Posting)==null;
                japan.interactable=data.RequestProblem(_session,p,0,date,OverseasRoute.JapanTransfer)==null;
            }
            if(entry!=null&&entry.OriginClubId==0&&entry.Status==OverseasStatus.Requested)
            {
                var approve=RuntimeUI.Button(dialog.transform,"구단 승인",_session.ClubColor,_white,new Vector2(.04f,.05f),new Vector2(.25f,.15f),Vector2.zero,Vector2.zero,
                    ()=>Result(()=>data.Approve(_session,entry,date)));
                approve.interactable=data.ApprovalProblem(_session,entry,date)==null;
                RuntimeUI.Button(dialog.transform,"거절",_panel2,_white,new Vector2(.27f,.05f),new Vector2(.49f,.15f),Vector2.zero,Vector2.zero,
                    ()=>Result(()=>data.Reject(_session,entry,date)));
            }
            if(entry!=null&&entry.OriginClubId==0&&entry.Status==OverseasStatus.AwaitingReturn)
            {
                var accept=RuntimeUI.Button(dialog.transform,"1년 복귀 계약",_session.ClubColor,_white,new Vector2(.04f,.05f),new Vector2(.49f,.15f),Vector2.zero,Vector2.zero,
                    ()=>Result(()=>data.ReturnToClub(_session,entry,date)));
                accept.interactable=data.ReturnProblem(_session,entry,date)==null;
                if(!accept.interactable)TradeLabel(dialog.transform,data.ReturnProblem(_session,entry,date),18,_muted,.04f,.155f,.96f,.215f);
            }
            RuntimeUI.Button(dialog.transform,"선수 상세",_panel2,_white,new Vector2(.52f,.05f),new Vector2(.72f,.15f),Vector2.zero,Vector2.zero,
                ()=>ShowPlayerDetail(p,()=>ShowOverseasDetail(p,entry,back)));
            RuntimeUI.Button(dialog.transform,"목록",_accent,_white,new Vector2(.74f,.05f),new Vector2(.96f,.15f),Vector2.zero,Vector2.zero,back??(Action)CloseModal);
        }
    }
}
