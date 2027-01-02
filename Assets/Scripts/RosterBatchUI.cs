using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private const float RosterBatchColumnWidth=.045f;
        private readonly HashSet<PlayerData> _rosterBatchSelected=new();
        private readonly Dictionary<PlayerData,Button> _rosterBatchChecks=new();
        private List<PlayerData> _rosterBatchRows=new();
        private Button _rosterBatchAll,_rosterBatchClear,_rosterBatchRelease,_rosterBatchRenew;
        private Text _rosterBatchCount;

        private void ResetRosterBatchSelection()
        {
            _rosterBatchSelected.Clear();
            _rosterBatchRows.Clear();
            _rosterBatchChecks.Clear();
            _rosterBatchAll=_rosterBatchClear=_rosterBatchRelease=_rosterBatchRenew=null;
            _rosterBatchCount=null;
        }

        private static float[] RosterBatchBounds(float[] original) =>
            original.Select(x=>RosterBatchColumnWidth+(1f-RosterBatchColumnWidth)*x).ToArray();

        private void PrepareRosterBatchRows(IEnumerable<PlayerData> players,bool newScreen)
        {
            _rosterBatchRows=players.Where(p=>p!=null&&!p.Retired).Distinct().ToList();
            _rosterBatchSelected.IntersectWith(_rosterBatchRows);
            _rosterBatchChecks.Clear();
            _rosterBatchAll=null;
            if(newScreen)
            {
                _rosterBatchClear=_rosterBatchRelease=_rosterBatchRenew=null;
                _rosterBatchCount=null;
            }
            RefreshRosterBatchControls();
        }

        private List<PlayerData> SelectedRosterBatch() =>
            _rosterBatchRows.Where(p=>_rosterBatchSelected.Contains(p)).ToList();

        private void PaintRosterBatchCheck(Button button,bool selected)
        {
            if(button==null)return;
            button.GetComponentInChildren<Text>().text=selected?"☑":"☐";
            button.GetComponent<Image>().color=selected?_session.ClubColor:_panel2;
        }

        private void RefreshRosterBatchControls()
        {
            int count=_rosterBatchSelected.Count;
            int renewal=_rosterBatchSelected.Count(p=>p.RenewalPendingSeason>0);
            if(_rosterBatchCount!=null)_rosterBatchCount.text="선택 "+count+"명";
            if(_rosterBatchClear!=null)_rosterBatchClear.interactable=count>0;
            if(_rosterBatchRenew!=null)
            {
                _rosterBatchRenew.interactable=count>0;
                _rosterBatchRenew.GetComponentInChildren<Text>().text="일괄 계약 ("+renewal+")";
            }
            if(_rosterBatchRelease!=null)
            {
                _rosterBatchRelease.interactable=count>0;
                _rosterBatchRelease.GetComponentInChildren<Text>().text="일괄 방출 ("+count+")";
            }
            if(_rosterBatchAll!=null)
            {
                _rosterBatchAll.interactable=_rosterBatchRows.Count>0;
                PaintRosterBatchCheck(_rosterBatchAll,_rosterBatchRows.Count>0&&_rosterBatchRows.All(_rosterBatchSelected.Contains));
            }
            foreach(var pair in _rosterBatchChecks)PaintRosterBatchCheck(pair.Value,_rosterBatchSelected.Contains(pair.Key));
        }

        private void DrawRosterBatchToolbar(Transform main)
        {
            _rosterBatchCount=TradeLabel(main,"",24,_white,.035f,.025f,.22f,.105f,true);
            _rosterBatchClear=SessionButton(main,"선택 해제",_panel2,.23f,.025f,.40f,.105f,
                ()=>{_rosterBatchSelected.Clear();RefreshRosterBatchControls();},24);
            _rosterBatchRenew=SessionButton(main,"일괄 계약",_session.ClubColor,.46f,.025f,.70f,.105f,
                ShowSelectedRenewalPreview,25);
            _rosterBatchRelease=SessionButton(main,"일괄 방출",new Color(.45f,.12f,.15f),.715f,.025f,.965f,.105f,
                ShowSelectedReleasePreview,25);
            RefreshRosterBatchControls();
        }

        private void DrawRosterBatchHeader(Transform header)
        {
            _rosterBatchAll=SessionButton(header,"☐",_panel2,.002f,.06f,RosterBatchColumnWidth-.003f,.94f,
                ()=>{
                    if(_rosterBatchRows.Count>0&&_rosterBatchRows.All(_rosterBatchSelected.Contains))_rosterBatchSelected.Clear();
                    else _rosterBatchSelected.UnionWith(_rosterBatchRows);
                    RefreshRosterBatchControls();
                },25);
            PaintRosterBatchCheck(_rosterBatchAll,_rosterBatchRows.Count>0&&_rosterBatchRows.All(_rosterBatchSelected.Contains));
            _rosterBatchAll.interactable=_rosterBatchRows.Count>0;
        }

        private void DrawRosterBatchCheckbox(Transform row,PlayerData player)
        {
            var check=SessionButton(row,"☐",_panel2,.002f,.10f,RosterBatchColumnWidth-.003f,.90f,
                ()=>{
                    if(!_rosterBatchSelected.Remove(player))_rosterBatchSelected.Add(player);
                    RefreshRosterBatchControls();
                },25);
            check.interactable=_rosterBatchRows.Contains(player);
            _rosterBatchChecks[player]=check;
            PaintRosterBatchCheck(check,_rosterBatchSelected.Contains(player));
        }

        private void ShowRosterBatchPreview(string title,string summary,
            IEnumerable<(PlayerData Player,string Money,string Reason)> entries,int approved,Action confirm,bool release)
        {
            var rows=entries.ToList();
            var root=RosterDialog("SelectedRosterBatch",.10f,.06f).transform;
            TradeLabel(root,title,38,_white,.04f,.90f,.96f,.98f,true);
            var header=TradeLabel(root,summary,23,_muted,.04f,.775f,.96f,.90f);
            header.resizeTextForBestFit=true;header.resizeTextMinSize=18;header.resizeTextMaxSize=23;
            TradeLabel(root,"선수",21,_muted,.04f,.72f,.39f,.775f,true);
            TradeLabel(root,release?"정산금":"연봉 / 계약금",21,_muted,.39f,.72f,.65f,.775f,true);
            TradeLabel(root,"처리 여부",21,_muted,.65f,.72f,.96f,.775f,true);
            const float height=70f;
            var content=RuntimeUI.ScrollArea(root,"SelectedRosterBatchRows",new Vector2(.04f,.145f),new Vector2(.96f,.72f),
                Vector2.zero,Vector2.zero,Mathf.Max(460f,rows.Count*height));
            for(int i=0;i<rows.Count;i++)
            {
                var item=rows[i];
                var row=RuntimeUI.Panel(content,"SelectedRosterRow",i%2==0?_panel2:_bg,new Vector2(0,1),new Vector2(1,1),
                    new Vector2(0,-(i+1)*height+3f),new Vector2(0,-i*height));
                TradeLabel(row.transform,DisplayPlayerName(item.Player)+" · "+item.Player.PrimaryPosition,22,_white,.02f,.08f,.37f,.92f,true);
                TradeLabel(row.transform,item.Money,21,_white,.38f,.08f,.65f,.92f);
                var status=TradeLabel(row.transform,item.Reason??"처리 예정",20,item.Reason==null?_green:new Color(1f,.64f,.43f),
                    .66f,.05f,.98f,.95f);
                status.resizeTextForBestFit=true;status.resizeTextMinSize=15;status.resizeTextMaxSize=20;
            }
            SessionButton(root,"취소",_panel2,.04f,.035f,.36f,.115f,CloseModal,24);
            var button=SessionButton(root,(release?"방출":"계약")+" 확정 ("+approved+"명)",
                release?new Color(.45f,.12f,.15f):_session.ClubColor,.58f,.035f,.96f,.115f,confirm,24);
            button.interactable=approved>0;
        }

        private void ShowSelectedReleasePreview()
        {
            var selected=SelectedRosterBatch();
            if(selected.Count==0)return;
            var management=_session.RosterManagement;
            var date=_session.Calendar.CurrentDate;
            var plan=management.PreviewSelectedReleases(date,selected);
            var approved=plan.Where(x=>x.BlockReason==null).ToList();
            float cost=approved.Sum(x=>x.CostEok);
            ShowRosterBatchPreview("선택 선수 일괄 방출",
                "선택 "+selected.Count+"명 · 방출 가능 "+approved.Count+"명 · 제외 "+(plan.Count-approved.Count)+"명\n잔여 보장연봉 정산 "+ExactEok(cost)+" · 보유 현금 "+ExactEok(_session.Finance.CashEok),
                plan.Select(x=>(x.Player,ExactEok(x.CostEok),x.BlockReason)),approved.Count,()=>{
                    if(_session.Calendar.CurrentDate!=date)
                    {ShowSelectedReleasePreview();return;}
                    int count=management.ReleaseSelected(date,selected,approved);
                    if(count==0){ShowSelectedReleasePreview();return;}
                    foreach(var x in approved)_rosterBatchSelected.Remove(x.Player);
                    string saved=QueueRecruitmentAutoSave();
                    RefreshPagePreservingScroll(ShowRoster);
                    ShowModal("일괄 방출 완료",count+"명 방출 · 계약 정산 "+ExactEok(cost)+saved,"확인");
                },true);
        }

        private void ShowSelectedRenewalPreview()
        {
            var selected=SelectedRosterBatch();
            if(selected.Count==0)return;
            var management=_session.RosterManagement;
            var date=_session.Calendar.CurrentDate;
            int negotiation=RosterNegotiation;
            var plan=management.PreviewSelectedRenewals(date,selected,negotiation);
            var approved=plan.Where(x=>x.BlockReason==null).ToList();
            float salary=approved.Sum(x=>x.SalaryEok),bonus=approved.Sum(x=>x.BonusEok);
            ShowRosterBatchPreview("선택 선수 일괄 계약",
                "선택 "+selected.Count+"명 · 계약 가능 "+approved.Count+"명 · 제외 "+(plan.Count-approved.Count)+"명\n1년 계약 · 연봉 합계 "+ExactEok(salary)+" · 즉시 지급 계약금 "+ExactEok(bonus),
                plan.Select(x=>(x.Player,x.SalaryEok>0f?ExactEok(x.SalaryEok)+" / "+ExactEok(x.BonusEok):"-",x.BlockReason)),approved.Count,()=>{
                    if(_session.Calendar.CurrentDate!=date)
                    {ShowSelectedRenewalPreview();return;}
                    int count=management.RenewSelected(date,selected,RosterNegotiation,approved,out var failures);
                    if(count==0)
                    {
                        ShowModal("일괄 계약 미체결",failures.Count>0?string.Join("\n",failures.Take(8)):"계약 상태를 다시 확인하세요.","확인");
                        return;
                    }
                    foreach(var x in approved)if(x.Player.RenewalPendingSeason<=0)_rosterBatchSelected.Remove(x.Player);
                    string saved=QueueRecruitmentAutoSave();
                    RefreshPagePreservingScroll(ShowRoster);
                    ShowModal("일괄 계약 완료",count+"명과 1년 계약을 갱신했습니다."+
                        (failures.Count==0?"":"\n미체결 "+failures.Count+"건\n"+string.Join("\n",failures.Take(8)))+saved,"확인");
                },false);
        }
    }
}
