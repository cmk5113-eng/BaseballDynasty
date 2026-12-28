using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private CampScope _premiumCampScope=CampScope.All;
        private static string SupportMoney(float eok)=>eok<1f?(eok*10000f).ToString("N0")+"만원":eok.ToString("#,0.###")+"억";
        private PremiumSupportData Support=>_session.RosterManagement.Development.Support;

        private Button SupportButton(Transform panel,string title,float left,float bottom,float right,float top,Action click,bool enabled=true,bool selected=false)
        {
            var button=RuntimeUI.Button(panel,title,selected?_session.ClubColor:_panel2,_white,
                new Vector2(left,bottom),new Vector2(right,top),Vector2.zero,Vector2.zero,click);
            var label=button.GetComponentInChildren<Text>();
            label.resizeTextForBestFit=true;label.resizeTextMinSize=15;label.resizeTextMaxSize=24;
            button.interactable=enabled;return button;
        }
        private void LeavePremiumSupport(Action back)
        {
            if(!FlushPendingRecruitmentSave())return;
            back?.Invoke();
        }
        private void OpenPremiumSupportCenter(int tab=0,Action back=null)
        {
            back=back??OpenDevelopmentCenter;
            var s=_session;var date=s.Calendar.CurrentDate;
            var dialog=RosterDialog("PremiumSupport",.08f,.055f);
            TradeLabel(dialog.transform,tab==3?"경기 특별지원":"특별 선수 지원",36,_white,.04f,.90f,.56f,.98f,true);
            TradeLabel(dialog.transform,"보유 현금 "+SupportMoney(s.Finance.CashEok),24,_muted,.56f,.90f,.96f,.98f);
            string[] tabs={"특별 회복","특별 훈련","전지훈련","경기 특별지원"};
            for(int i=0;i<tabs.Length;i++)
            {
                int choice=i;float x=.04f+i*.232f;
                SupportButton(dialog.transform,tabs[i],x,.81f,x+.224f,.89f,()=>OpenPremiumSupportCenter(choice,back),selected:tab==i);
            }
            if(tab==3)DrawMatchSupportPackages(dialog.transform,back);
            else if(tab==2)DrawCampPackages(dialog.transform,back);
            else
            {
                var kind=tab==0?SupportService.Recovery:SupportService.Training;
                var players=RosterManagement.Players(s.Roster).Where(p=>!p.Retired).OrderByDescending(p=>tab==0?p.TrainingFatigue:-p.Age).ThenBy(p=>p.Name).ToList();
                TradeLabel(dialog.transform,tab==0?"선수당 7일에 한 번 · 피로도 감소 · 부상 치료와 별개":
                    "선수당 30일 · 중복 불가 · 실제 훈련일에만 성장 보너스 적용",22,_muted,.04f,.73f,.96f,.80f);
                float[] bounds={0,.23f,.35f,.49f,.68f,1f};
                var content=CareerTable(dialog.transform,new[]{"선수","나이","소속","피로도","이용 상태"},bounds,players.Count,.72f);
                for(int i=0;i<players.Count;i++)
                {
                    var p=players[i];var row=LeagueRow(content,i,false,()=>ShowPremiumIndividual(p,kind,()=>OpenPremiumSupportCenter(tab,back)));
                    var q=Support.QuotePersonal(s,p,kind,1);
                    string status=Support.Status(p,date,kind);
                    if(status=="미이용")status=q.Error??"신청 가능";
                    LeagueColumns(row.transform,new[]{p.Name+" "+p.PrimaryPosition,p.Age+"세",s.Roster.FirstTeam.Contains(p)?"1군":"2군",
                        p.TrainingFatigue.ToString("0.#")+" / 100",status},bounds);
                }
                if(players.Count==0)TradeLabel(content,"등록 선수가 없습니다.",21,_muted,.02f,.85f,.98f,.98f);
            }
            SupportButton(dialog.transform,"돌아가기",.75f,.025f,.96f,.10f,()=>LeavePremiumSupport(back));
        }
        private void ShowPremiumIndividual(PlayerData p,SupportService kind,Action back,string notice="")
        {
            if(!_session.RosterManagement.Owns(p)){back?.Invoke();return;}
            var s=_session;var dialog=RosterDialog("PremiumIndividual",.10f,.06f);
            bool recovery=kind==SupportService.Recovery;
            TradeLabel(dialog.transform,p.Name+" · 특별 지원",35,_white,.04f,.90f,.62f,.98f,true);
            TradeLabel(dialog.transform,"현금 "+SupportMoney(s.Finance.CashEok),23,_muted,.62f,.90f,.96f,.98f);
            SupportButton(dialog.transform,"특별 회복",.04f,.81f,.49f,.89f,()=>ShowPremiumIndividual(p,SupportService.Recovery,back),selected:recovery);
            SupportButton(dialog.transform,"특별 훈련",.51f,.81f,.96f,.89f,()=>ShowPremiumIndividual(p,SupportService.Training,back),selected:!recovery);
            TradeLabel(dialog.transform,"현재 피로도 "+p.TrainingFatigue.ToString("0.#")+" / 100  ·  "+Support.Status(p,s.Calendar.CurrentDate,kind)+
                "  ·  "+(recovery?"7일 이용 제한":"30일 성장 보너스 / 잠재력 유지"),23,_muted,.04f,.73f,.96f,.80f);
            var quote=Support.QuotePersonal(s,p,kind,1);
            TradeLabel(dialog.transform,"시설 할인 "+(quote.Discount*100f).ToString("0")+"%  ·  "+(recovery?"표시 효과는 현재 피로도까지":"선수 나이·성격에 따른 실제 효율"),19,_muted,.04f,.67f,.96f,.73f);
            for(int i=0;i<5;i++)
            {
                int tier=i+1;var q=Support.QuotePersonal(s,p,kind,tier);
                float top=.66f-i*.104f;float bottom=top-.094f;
                var row=RuntimeUI.Panel(dialog.transform,"SupportTier"+tier,i%2==0?_panel2:_bg,new Vector2(.04f,bottom),new Vector2(.96f,top),Vector2.zero,Vector2.zero);
                TradeLabel(row.transform,tier+"단계 · "+PremiumSupportData.ServiceName(kind,tier),23,_white,.02f,0,.40f,1,true);
                string effect=recovery?"피로 -"+q.Effect.ToString("0.#"):"성장 +"+(q.Effect*100f).ToString("0.#")+"%";
                TradeLabel(row.transform,effect,22,new Color(.46f,.86f,.69f),.40f,0,.60f,1);
                TradeLabel(row.transform,SupportMoney(q.CostEok),23,_white,.60f,0,.78f,1);
                SupportButton(row.transform,q.Available?"신청":"불가",.80f,.10f,.98f,.90f,
                    ()=>ConfirmPremiumPersonal(p,kind,tier,back),q.Available,q.Available);
            }
            TradeLabel(dialog.transform,string.IsNullOrEmpty(notice)?(quote.Error??"신청 시 구단 현금에서 즉시 결제합니다."):notice,20,_muted,.04f,.105f,.96f,.15f);
            SupportButton(dialog.transform,"돌아가기",.75f,.025f,.96f,.10f,back);
        }
        private void ConfirmPremiumPersonal(PlayerData p,SupportService kind,int tier,Action back)
        {
            var s=_session;var q=Support.QuotePersonal(s,p,kind,tier);
            if(!q.Available){ShowPremiumIndividual(p,kind,back,q.Error);return;}
            string detail=kind==SupportService.Recovery?"피로도 "+p.TrainingFatigue.ToString("0.#")+" → "+Mathf.Max(0,p.TrainingFatigue-q.Effect).ToString("0.#"):
                "훈련 효율 +"+(q.Effect*100f).ToString("0.#")+"% · "+q.Start.ToString("MM.dd")+" ~ "+q.End.AddDays(-1).ToString("MM.dd");
            ConfirmPremiumPayment(p.Name+" · "+PremiumSupportData.ServiceName(kind,tier),detail,q.CostEok,
                ()=>ShowPremiumIndividual(p,kind,back),()=>{
                    string error=Support.BuyPersonal(s,p,kind,tier,out var result);
                    if(error==null){QueueRecruitmentAutoSave();result+=" · 자동 저장 대기";}
                    ShowPremiumIndividual(p,kind,back,error??result);
                });
        }
        private void DrawCampPackages(Transform dialog,Action back)
        {
            var s=_session;var date=s.Calendar.CurrentDate;
            var camp=Support.Camp;int year=PremiumSupportData.CampSeason(date);
            string status=camp!=null&&(camp.Season==year||date.Month>=3&&date.Month<12)?
                camp.Season+" "+PremiumSupportData.CampNames[camp.Tier-1]+" · "+camp.OriginalCount+"명 · "+
                camp.Start.ToString("MM.dd")+" ~ "+camp.End.AddDays(-1).ToString("MM.dd")+
                (date<camp.Start?" (예약)":date<camp.End?" (진행 중)":" (완료)"):"시즌당 1회 · 12월부터 개막 전 30일을 확보할 수 있는 2월까지 예약";
            TradeLabel(dialog,status,22,_muted,.04f,.74f,.96f,.80f);
            for(int i=0;i<PremiumSupportData.ScopeNames.Length;i++)
            {
                var scope=(CampScope)i;float x=.04f+i*.23f;
                SupportButton(dialog,PremiumSupportData.ScopeNames[i],x,.66f,x+.22f,.73f,()=>{
                    _premiumCampScope=scope;OpenPremiumSupportCenter(2,back);
                },selected:_premiumCampScope==scope);
            }
            var first=Support.QuoteCamp(s,1,_premiumCampScope);
            TradeLabel(dialog,"예약 대상 "+first.Players.Count+"명 · "+first.Start.ToString("yyyy.MM.dd")+" ~ "+first.End.AddDays(-1).ToString("MM.dd")+
                " · 효과는 정상 훈련일에만 적용",20,_muted,.04f,.60f,.96f,.66f);
            for(int i=0;i<6;i++)
            {
                int tier=i+1;
                var q=Support.QuoteCamp(s,tier,_premiumCampScope);
                float top=.59f-i*.077f;float bottom=top-.071f;
                var row=RuntimeUI.Panel(dialog,"CampTier"+tier,i%2==0?_panel2:_bg,new Vector2(.04f,bottom),new Vector2(.96f,top),Vector2.zero,Vector2.zero);
                TradeLabel(row.transform,PremiumSupportData.CampLevels[i]+" · "+PremiumSupportData.CampNames[i],22,_white,.02f,0,.40f,1,true);
                TradeLabel(row.transform,"성장 +"+(q.Effect*100f).ToString("0")+"% / 회복 +"+PremiumSupportData.CampRecovery(tier).ToString("0"),20,new Color(.46f,.86f,.69f),.40f,0,.66f,1);
                TradeLabel(row.transform,SupportMoney(q.CostEok),23,_white,.67f,0,.80f,1);
                SupportButton(row.transform,q.Available?"예약":"불가",.82f,.08f,.98f,.92f,()=>ConfirmPremiumCamp(tier,_premiumCampScope,back),q.Available,q.Available);
            }
            TradeLabel(dialog,first.Error??"예약 당시 계약 선수로 명단 확정 · 사기 지원 · 중도 이탈 및 훈련 불가 기간 환불 없음",19,_muted,.04f,.105f,.96f,.135f);
        }
        private void ConfirmPremiumCamp(int tier,CampScope scope,Action back)
        {
            var s=_session;var q=Support.QuoteCamp(s,tier,scope);
            if(!q.Available){OpenPremiumSupportCenter(2,back);return;}
            string detail=PremiumSupportData.ScopeNames[(int)scope]+" "+q.Players.Count+"명 · "+q.Start.ToString("yyyy.MM.dd")+" ~ "+q.End.AddDays(-1).ToString("MM.dd")+
                "\n훈련 성장 +"+(q.Effect*100f).ToString("0")+"% / 회복 효율 +"+PremiumSupportData.CampRecovery(tier).ToString("0")+
                "\n예약 명단 확정 · 시즌당 1회 · 환불 없음";
            ConfirmPremiumPayment("전지훈련 · "+PremiumSupportData.CampNames[tier-1],detail,q.CostEok,
                ()=>OpenPremiumSupportCenter(2,back),()=>{
                    string error=Support.BuyCamp(s,tier,scope,out var result);
                    if(error==null)QueueRecruitmentAutoSave();
                    OpenPremiumSupportCenter(2,back);
                    // The booked package and date remain visible in the camp header.
                    if(error!=null)ShowModal("예약 실패",error,"확인");
                });
        }
        private void DrawMatchSupportPackages(Transform dialog,Action back)
        {
            var s=_session;
            var data=s.League.MatchSupport;
            var quote=data.Quote(s,1);
            TradeLabel(dialog,quote.Scope+" · 최대 "+quote.GameLimit+"경기 / "+data.Status(s),23,_white,.04f,.73f,.96f,.80f,true);
            TradeLabel(dialog,"전력분석·심리 코칭·컨디션 관리 · 1군 경기 한정 · 접전에서 집중력 보정\n예상 득실차는 7경기 기준의 설계 목표이며 실제 승리나 득점을 보장하지 않습니다.",19,_muted,.04f,.63f,.96f,.73f);
            for(int i=0;i<5;i++)
            {
                int tier=i+1;
                var q=data.Quote(s,tier);
                float top=.62f-i*.098f;
                var row=RuntimeUI.Panel(dialog,"MatchSupportTier"+tier,i%2==0?_panel2:_bg,new Vector2(.04f,top-.09f),new Vector2(.96f,top),Vector2.zero,Vector2.zero);
                TradeLabel(row.transform,MatchSupportData.Names[i],22,_white,.02f,0,.40f,1,true);
                TradeLabel(row.transform,"기대 득실차 목표 +"+q.TargetMargin.ToString("0.0")+"점",20,_green,.40f,0,.66f,1);
                TradeLabel(row.transform,SupportMoney(q.CostEok),22,_white,.67f,0,.80f,1);
                SupportButton(row.transform,q.Available?"신청":"불가",.81f,.08f,.98f,.92f,
                    ()=>ConfirmMatchSupport(tier,back),q.Available,q.Available);
            }
            TradeLabel(dialog,quote.Error??"예약 경기 중복 불가 · 정규시즌 최대 7경기 / 포스트시즌 현재 시리즈 1회 · 조기 종료 시 환불 없음",
                19,_muted,.04f,.11f,.74f,.14f);
        }

        private void ConfirmMatchSupport(int tier,Action back)
        {
            var s=_session;var data=s.League.MatchSupport;
            var q=data.Quote(s,tier);
            if(!q.Available){OpenPremiumSupportCenter(3,back);return;}
            ConfirmPremiumPayment(q.Scope+" · "+MatchSupportData.Names[tier-1],
                q.Start.ToString("MM.dd")+"부터 최대 "+q.GameLimit+"경기\n기대 득실차 목표 +"+q.TargetMargin.ToString("0.0")+"점 · 일시적 경기 준비 효과",
                q.CostEok,()=>OpenPremiumSupportCenter(3,back),()=>{
                    string error=data.Buy(s,tier,out _);
                    if(error==null)QueueRecruitmentAutoSave();
                    OpenPremiumSupportCenter(3,back);
                    if(error!=null)ShowModal("신청 실패",error,"확인");
                });
        }

        private void ConfirmPremiumPayment(string title,string detail,float cost,Action cancel,Action confirm)
        {
            var dialog=RosterDialog("PremiumPayment",.22f,.22f);
            TradeLabel(dialog.transform,title,32,_white,.06f,.84f,.94f,.96f,true);
            TradeLabel(dialog.transform,detail,24,_muted,.06f,.46f,.94f,.82f);
            TradeLabel(dialog.transform,"총 결제 "+SupportMoney(cost)+"\n결제 후 현금 "+SupportMoney(_session.Finance.CashEok-cost),26,_white,.06f,.23f,.94f,.45f,true);
            SupportButton(dialog.transform,"취소",.06f,.06f,.48f,.19f,cancel);
            SupportButton(dialog.transform,"결제 확정",.52f,.06f,.94f,.19f,confirm,selected:true);
        }
    }
}
