using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenDevelopmentCenter()
        {
            var s = _session; var d = s.RosterManagement.Development;
            var players = RosterManagement.Players(s.Roster).OrderBy(p => p.Age).ThenBy(p => p.Name).ToList();
            var dialog = CreateWorkspacePage(MainSection.Roster, 2, "DevelopmentCenter", "선수단 / 훈련");
            if (players.Count == 0) RecordTutorial(TutorialAction.Training);
            TradeLabel(dialog.transform, "선수 육성 센터", 36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, "육성팀의 개인별 훈련 강도 요청 · 피로가 매우 높으면 자동 회복 · 기량은 등급으로만 표시", 21, _muted, .035f, .83f, .965f, .91f);
            float[] bounds = { 0f, .20f, .32f, .46f, .62f, .78f, 1f };
            var content = CareerTable(dialog.transform, new[] { "선수", "나이", "소속", "훈련 중점", "요청 강도", "컨디션" }, bounds, players.Count, .81f);
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i]; var row = LeagueRow(content, i, false, () => ShowDevelopmentProgram(p));
                if (i == 0) row.name = "TutorialTrainingFirst";
                LeagueColumns(row.transform, new[] { DisplayPlayerName(p), p.Age.ToString(), s.Roster.FirstTeam.Contains(p) ? "1군" : "2군",
                    RosterManagement.FocusLabel(p), DevelopmentData.Label(d.Requested(p)), RosterManagement.ConditionLabel(p) }, bounds);
            }
            SupportButton(dialog.transform,"특별 회복 · 훈련 · 전지훈련",.37f,.025f,.73f,.10f,()=>OpenPremiumSupportCenter(1,OpenDevelopmentCenter));
            RuntimeUI.Button(dialog.transform, "선수단 운영", _panel2, _white, new Vector2(.75f, .025f), new Vector2(.965f, .10f), Vector2.zero, Vector2.zero, ShowRosterControl);
        }
        // One window for the former development programme and individual training
        // report. The intensity/focus controls are settings, not navigation tabs.
        private void ShowDevelopmentProgram(PlayerData p, string notice = "", Action back = null, int selectedReport = 0)
        {
            var s=_session; var roster=s.RosterManagement;
            if(!roster.Owns(p)||p.Retired){(back??(Action)OpenDevelopmentCenter)();return;}
            var d=roster.Development; var dialog=RosterDialog("DevelopmentProgram",.075f,.045f);
            RecordTutorial(TutorialAction.Training);
            Action close=back??(Action)(()=>RefreshPagePreservingScroll(OpenDevelopmentCenter));
            TradeLabel(dialog.transform,DisplayPlayerName(p)+" · 개인 육성 프로그램",36,_white,.035f,.91f,.965f,.985f,true);
            string team=s.Roster.FirstTeam.Contains(p)?"1군":"2군";
            TradeLabel(dialog.transform,p.PrimaryPosition+" · "+p.Age+"세 · "+team+" · 컨디션 "+RosterManagement.ConditionLabel(p)+
                " · 멘토 "+(TeamCulture.Mentoring(s.Roster,p)?.Mentor.Name??"미지정")+" · 구단 방침 "+RosterManagement.PolicyLabel(roster.Policy),
                20,_muted,.035f,.845f,.965f,.905f);
            TradeLabel(dialog.transform,"훈련 강도",25,_white,.035f,.793f,.40f,.84f,true);
            TradeLabel(dialog.transform,"현재 요청: "+DevelopmentData.Label(d.Requested(p))+"  /  실제 적용: "+DevelopmentData.Label(d.Effective(p)),
                20,_muted,.42f,.793f,.965f,.84f);
            var options=new[]{TrainingIntensity.Standard,TrainingIntensity.Intensive,TrainingIntensity.Recovery,TrainingIntensity.Adaptive};
            string[] descriptions={"성장·피로 균형","성장 증가 · 피로 증가","피로 감소 · 성장 둔화","나이·피로에 따라 조절"};
            for(int j=0;j<options.Length;j++)
            {
                var intensity=options[j];float x=.035f+j*.235f;bool chosen=d.Requested(p)==intensity;
                var button=RuntimeUI.Button(dialog.transform,(chosen?"✓ ":"선택: ")+DevelopmentData.Label(intensity),chosen?s.ClubColor:_panel2,_white,
                    new Vector2(x,.722f),new Vector2(x+.221f,.789f),Vector2.zero,Vector2.zero,()=>{
                        if(d.Requested(p)==intensity)return;
                        string error=d.Set(roster,p,intensity,s.Calendar.CurrentDate);
                        ShowDevelopmentProgram(p,error??("훈련 강도 변경"+AutoSaveReport()),back,selectedReport);
                    });
                var text=button.GetComponentInChildren<Text>();text.fontSize=23;
                text.resizeTextForBestFit=true;text.resizeTextMinSize=16;text.resizeTextMaxSize=23;
                TradeLabel(dialog.transform,descriptions[j],17,_muted,x,.68f,x+.221f,.719f);
            }
            TradeLabel(dialog.transform,"훈련 중점",25,_white,.035f,.625f,.40f,.675f,true);
            TradeLabel(dialog.transform,"현재 요청: "+RosterManagement.FocusLabel(p),20,_muted,.42f,.625f,.965f,.675f);
            var choices=RosterManagement.FocusOptions(p);
            for(int j=0;j<choices.Length;j++)
            {
                int focus=j;float x=.035f+j*.187f;bool chosen=Mathf.Clamp(p.TrainingFocus,0,choices.Length-1)==focus;
                var btn=RuntimeUI.Button(dialog.transform,(chosen?"✓ ":"선택: ")+choices[j],chosen?s.ClubColor:_panel2,_white,
                    new Vector2(x,.553f),new Vector2(x+.175f,.620f),Vector2.zero,Vector2.zero,()=>{
                        if(p.TrainingFocus==focus)return;
                        p.TrainingFocus=focus;
                        ShowDevelopmentProgram(p,"훈련 중점 변경"+AutoSaveReport(),back,selectedReport);
                    });
                var text=btn.GetComponentInChildren<Text>();text.fontSize=23;
                text.resizeTextForBestFit=true;text.resizeTextMinSize=16;text.resizeTextMaxSize=23;
            }
            var reports=d.Reports.Where(x=>ReferenceEquals(x.Player,p)).OrderByDescending(x=>x.To).ToList();
            var selected=reports.Count==0?-1:Mathf.Clamp(selectedReport,0,reports.Count-1);
            TradeLabel(dialog.transform,"훈련 이력 · "+reports.Count+"건",25,_white,.035f,.493f,.595f,.55f,true);
            TradeLabel(dialog.transform,"선택한 기간의 훈련 평가",23,_white,.62f,.493f,.965f,.55f,true);
            float[] bounds={0f,.30f,.49f,.70f,.83f,1f};
            var header=RuntimeUI.Panel(dialog.transform,"TrainingHistoryHeader",_panel2,new Vector2(.035f,.438f),new Vector2(.60f,.489f),Vector2.zero,Vector2.zero);
            LeagueColumns(header.transform,new[]{"훈련 기간","실제 강도","훈련 중점","훈련일","등급 변화"},bounds,true);
            var content=RuntimeUI.ScrollArea(dialog.transform,"TrainingHistoryRows",new Vector2(.035f,.147f),new Vector2(.60f,.432f),
                Vector2.zero,Vector2.zero,Mathf.Max(120f,reports.Count*59f));
            for(int j=0;j<reports.Count;j++)
            {
                int index=j;var item=reports[j];
                var row=LeagueRow(content,j,j==selected,()=>RememberModalScroll(()=>ShowDevelopmentProgram(p,notice,back,index))());
                LeagueColumns(row.transform,new[]{item.From.ToString("yy.MM.dd")+"~"+item.To.ToString("MM.dd"),item.Intensity,item.Focus,
                    item.HealthyDays+"일",item.Before==item.After?"유지":"변동"},bounds,false,j==selected?_green:_white);
            }
            if(reports.Count==0)TradeLabel(content,"아직 훈련 이력이 없습니다. 일정을 진행하면 기록됩니다.",20,_muted,.02f,.10f,.98f,.90f);
            string detail;
            if(selected<0)
                detail="최근 평가\n"+p.LatestTrainingReport+"\n\n현재 기량\n"+p.GetVisibleSummary();
            else
            {
                var item=reports[selected];
                detail=item.From.ToString("yyyy.MM.dd")+" ~ "+item.To.ToString("yyyy.MM.dd")+"\n"+item.Intensity+" · "+item.Focus+" · "+item.HealthyDays+"일"+
                    "\n\n훈련 평가\n"+item.Assessment+" · "+item.Condition+"\n\n훈련 전 기량\n"+item.Before+"\n\n훈련 후 기량\n"+item.After;
            }
            var detailPanel=RuntimeUI.Panel(dialog.transform,"TrainingReportDetail",_panel2,new Vector2(.615f,.147f),new Vector2(.965f,.489f),Vector2.zero,Vector2.zero);
            Canvas.ForceUpdateCanvases();
            float width=Mathf.Max(160f,RuntimeUI.Rect(detailPanel).rect.width-34f);
            var settings=new TextGenerationSettings{font=RuntimeUI.Font,fontSize=20,scaleFactor=1f,color=_white,fontStyle=FontStyle.Normal,
                textAnchor=TextAnchor.UpperLeft,lineSpacing=1.1f,richText=true,horizontalOverflow=HorizontalWrapMode.Wrap,
                verticalOverflow=VerticalWrapMode.Overflow,generationExtents=new Vector2(width,0),pivot=new Vector2(0,1)};
            using var generator=new TextGenerator();
            var detailContent=RuntimeUI.ScrollArea(detailPanel.transform,"TrainingReportText",new Vector2(.025f,.035f),new Vector2(.975f,.965f),
                Vector2.zero,Vector2.zero,Mathf.Max(110f,generator.GetPreferredHeight(detail,settings)+24f));
            RuntimeUI.Label(detailContent,detail,20,_white,TextAnchor.UpperLeft,FontStyle.Normal,Vector2.zero,Vector2.one,new Vector2(8,8),new Vector2(-8,-8));
            string status=string.IsNullOrEmpty(notice)?
                (s.Injuries.IsUnavailable(p,s.Calendar.CurrentDate)?"재활 중에는 훈련하지 않습니다.":p.TrainingFatigue>=75f?"피로가 높아 회복 훈련을 적용합니다.":"요청은 다음 일정 진행부터 적용됩니다."):notice;
            TradeLabel(dialog.transform,status,18,_muted,.035f,.101f,.965f,.145f);
            RuntimeUI.Button(dialog.transform,s.Roster.FirstTeam.Contains(p)?"강등 검토 요청":"승격 검토 요청",_panel2,_white,
                new Vector2(.035f,.025f),new Vector2(.26f,.095f),Vector2.zero,Vector2.zero,()=>{
                    string result=roster.RequestPlayerMove(p,s.Calendar.CurrentDate);
                    ShowDevelopmentProgram(p,result+AutoSaveReport(),back,selectedReport);
                });
            if(!p.IsPitcher)
                RuntimeUI.Button(dialog.transform,"수비 훈련",_panel2,_white,new Vector2(.27f,.025f),new Vector2(.48f,.095f),
                    Vector2.zero,Vector2.zero,()=>ShowFieldingTraining(p,()=>ShowDevelopmentProgram(p,back:back,selectedReport:selectedReport)));
            SupportButton(dialog.transform,"특별 훈련",.49f,.025f,.70f,.095f,()=>ShowPremiumIndividual(p,SupportService.Training,
                ()=>LeavePremiumSupport(()=>ShowDevelopmentProgram(p,back:back,selectedReport:selectedReport))));
            RuntimeUI.Button(dialog.transform,"닫기",_accent,_white,new Vector2(.76f,.025f),new Vector2(.965f,.095f),Vector2.zero,Vector2.zero,close);
        }
    }
}
