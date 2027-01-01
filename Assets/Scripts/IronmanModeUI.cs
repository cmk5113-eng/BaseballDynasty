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
            _creatingIronman = false;
            var root = DrawTitleSection("다이너스티","2027–2076 · 50시즌 철인 도전",ShowTitle);
            var data = GameSaveStore.Inspect(GameSaveStore.IronmanSlot);
            bool completed = data.Valid && data.GameDate >= new DateTime(2077,1,1);
            var card = RuntimeUI.Panel(root,"IronmanResume",_panel,new Vector2(.08f,.47f),new Vector2(.92f,.76f),
                Vector2.zero,Vector2.zero);
            TradeLabel(card.transform,"전용 저장 기록",27,new Color(.94f,.76f,.38f),.04f,.65f,.64f,.94f,true);
            string detail = data.Valid ? data.ClubName+" · "+data.OwnerName+" 구단주\n"+data.GameDate.ToString("yyyy.MM.dd")+
                (completed?" · 완주":" · 진행 중") : data.Exists?"전용 저장을 읽을 수 없습니다.":"진행 중인 도전이 없습니다.";
            TradeLabel(card.transform,detail,25,_muted,.04f,.13f,.63f,.65f).supportRichText=false;
            SessionButton(card.transform,completed?"완주 기록 보기":"철인 이어하기",_accent,.68f,.20f,.96f,.80f,
                ()=>ConfirmSlotLoad(GameSaveStore.IronmanSlot,false,true),29).interactable=data.Valid;
            SessionButton(root,"기존 구단으로 새 도전",_panel2,.08f,.25f,.49f,.40f,()=>{
                _creatingIronman=true;ShowExistingClubSelection();
            },29);
            SessionButton(root,"새 구단으로 도전",_panel2,.51f,.25f,.92f,.40f,()=>{
                _creatingIronman=true;ShowClubCreation();
            },29);
            TradeLabel(root,"단일 전용 자동 저장 · 이전 기록 복원 및 DEV 능력치 보기 불가 · 새 도전 시 기존 철인 저장 대체\n현재 로컬 모드이며 온라인 검증은 아직 제공하지 않습니다.",
                20,_muted,.08f,.145f,.92f,.24f);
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
