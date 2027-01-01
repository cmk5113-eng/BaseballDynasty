using System;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private bool _creatingIronman;
        private string _ironmanSaveIssue;
        private bool _ironmanInvalidTurn,_ironmanRecoveryShown;

        private bool IronmanBlocked => _session?.IsIronman==true && !string.IsNullOrEmpty(_ironmanSaveIssue);

        private void ShowIronmanModeMenu()
        {
            var dialog=RosterDialog("IronmanMode",.18f,.12f);
            var gold=new Color(.94f,.76f,.38f);
            TradeLabel(dialog.transform,"다이너스티 모드 · 철인",40,gold,.06f,.84f,.94f,.97f,true);
            TradeLabel(dialog.transform,"2027–2076 · 50시즌\n단 하나의 전용 자동 저장 · 이전 기록 불러오기 불가\n경기 진행 및 주요 결정을 완료할 때마다 저장합니다.\nDEV 실제 능력치 보기 금지 · 일반 모드 세이브와 분리",
                25,_white,.06f,.54f,.94f,.84f);
            var data=GameSaveStore.Inspect(GameSaveStore.IronmanSlot);
            string detail=data.Valid?data.ClubName+" · "+data.GameDate.ToString("yyyy.MM.dd")+
                (data.GameDate>=new DateTime(2077,1,1)?" · 완주":" · 진행 중"):data.Exists?"전용 저장을 읽을 수 없습니다.":"진행 중인 도전이 없습니다.";
            TradeLabel(dialog.transform,detail,24,_muted,.06f,.445f,.94f,.54f,true);
            SessionButton(dialog.transform,data.Valid&&data.GameDate>=new DateTime(2077,1,1)?"완주 기록 보기":"철인 이어하기",_accent,.06f,.33f,.94f,.43f,()=>{
                ConfirmSlotLoad(GameSaveStore.IronmanSlot,false,true);
            },25).interactable=data.Valid;
            SessionButton(dialog.transform,"기존 구단으로 새 도전",_panel2,.06f,.17f,.49f,.29f,()=>{
                _creatingIronman=true;ShowExistingClubSelection();
            },24);
            SessionButton(dialog.transform,"새 구단으로 도전",_panel2,.51f,.17f,.94f,.29f,()=>{
                _creatingIronman=true;ShowClubCreation();
            },24);
            SessionButton(dialog.transform,"닫기",_panel2,.70f,.045f,.94f,.125f,CloseModal,23);
            TradeLabel(dialog.transform,"새 도전은 이전 철인 기록을 대체합니다. 로컬 모드이며 온라인 검증은 아직 제공하지 않습니다.",18,_muted,.06f,.045f,.64f,.125f);
        }

        private void ConfirmIronmanStart(Action start)
        {
            var old=GameSaveStore.Inspect(GameSaveStore.IronmanSlot);
            string warning=old.Exists?"\n\n기존 철인 기록 "+(old.ClubName??"")+"은 새 도전으로 교체되며 복원할 수 없습니다.":"";
            ShowConfirmModal("50년 철인 도전 시작","2027년부터 2076년까지 운영합니다.\n수동 저장·백업 복원 없이 단일 자동 저장을 사용합니다."+warning,
                old.Exists?"기존 도전 포기·새 시작":"도전 시작",start);
        }

        private bool InitializeIronman(out string error)
        {
            _session.IronmanRunId=Guid.NewGuid().ToString("N");
            _session.IronmanRevision=0;
            try
            {
                PrepareSessionForSave();
                if(!GameSaveStore.TryStartIronman(_session,out error))return false;
                _normalProgressSave.Acknowledge(_session,_session.Calendar.CurrentDate);
                _recruitmentSave.Acknowledge(_session);
                return true;
            }
            catch(Exception ex){error=ex.Message;return false;}
        }

        private void ClearIronmanIssue()
        {
            _ironmanSaveIssue=null;_ironmanInvalidTurn=false;_ironmanRecoveryShown=false;
        }

        private void IronmanTurnFailed(Exception ex)
        {
            if(_session?.IsIronman!=true)return;
            _ironmanInvalidTurn=true;_ironmanRecoveryShown=false;
            _ironmanSaveIssue="진행 도중 오류가 발생했습니다. 미완료 턴은 저장할 수 없습니다.\n"+ex.Message;
        }

        private void EnforceIronmanCheckpoint()
        {
            if(!IronmanBlocked||_progressBusy||_modalLayer==null)return;
            if(_tutorialStrip!=null)_tutorialStrip.SetActive(false);
            if(_tutorialOutline!=null)_tutorialOutline.SetActive(false);
            var visibleLock=_modalLayer.transform.Find("IronmanLocked");
            if(_ironmanRecoveryShown&&visibleLock!=null&&visibleLock.gameObject.activeSelf)return;
            _ironmanRecoveryShown=true;
            var panel=RosterDialog("IronmanLocked",.25f,.28f);
            TradeLabel(panel.transform,_ironmanInvalidTurn?"철인 진행 오류":"철인 자동 저장 실패",34,_white,.06f,.76f,.94f,.95f,true);
            TradeLabel(panel.transform,_ironmanSaveIssue+"\n\n"+(_ironmanInvalidTurn?
                "마지막 정상 저장으로만 재개할 수 있습니다.":"정상적으로 저장될 때까지 새로운 결정을 할 수 없습니다. 저장 공간을 확인한 뒤 다시 시도하세요."),
                24,_muted,.06f,.30f,.94f,.76f);
            SessionButton(panel.transform,_ironmanInvalidTurn?"타이틀로 돌아가기":"저장 다시 시도",_accent,.06f,.075f,.94f,.25f,()=>{
                if(_ironmanInvalidTurn)
                {
                    _session=null;_normalProgressSave.Reset();_recruitmentSave.Reset();ClearIronmanIssue();ShowTitle();return;
                }
                if(!TrySaveCurrent(0,out _)){_ironmanRecoveryShown=false;return;}
                ClearIronmanIssue();
                if(DynastyEnding.IsComplete(_session))ShowDynastyEnding();
                else if(_session.Draft.InProgress)ShowDraftMarket();
                else ShowHome();
            },25);
        }

        private void ShowIronmanSaveCenter()
        {
            var page=CreateWorkspacePage(MainSection.Settings,0,"IronmanSave","다이너스티 모드");
            var data=GameSaveStore.Inspect(GameSaveStore.IronmanSlot);
            var gold=new Color(.94f,.76f,.38f);
            TradeLabel(page.transform,"철인 모드 · 단일 자동 저장",38,gold,.045f,.83f,.965f,.96f,true);
            TradeLabel(page.transform,_session.ClubName+" · "+FormatDate(_session.Calendar.CurrentDate)+
                "\n진행 "+Math.Min(DynastyEnding.IronmanYears,_session.Calendar.CurrentDate.Year-DynastyEnding.StartYear+1)+"/50시즌"+
                "\n저장 번호 "+_session.IronmanRevision+" · "+(data.Valid?"최근 기록 "+data.GameDate.ToString("yyyy.MM.dd"):"기록 확인 필요")+
                "\n\n이 모드에서는 저장 슬롯 복제, 수동 저장 및 불러오기가 비활성화됩니다. 타이틀에서 전용 이어하기를 사용하세요.",27,_white,.045f,.39f,.965f,.80f);
            SessionButton(page.transform,"음악 설정",_panel2,.045f,.21f,.31f,.31f,ShowBgmSettings);
            SessionButton(page.transform,"타이틀 복귀",_panel2,.35f,.21f,.61f,.31f,()=>OpenExitDialog(false));
            SessionButton(page.transform,"홈",_panel2,.65f,.21f,.965f,.31f,ShowHome);
        }
    }
}
