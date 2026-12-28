using System;
using System.Linq;
using UnityEngine;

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
                LeagueColumns(row.transform, new[] { p.Name, p.Age.ToString(), s.Roster.FirstTeam.Contains(p) ? "1군" : "2군",
                    RosterManagement.FocusLabel(p), DevelopmentData.Label(d.Requested(p)), RosterManagement.ConditionLabel(p) }, bounds);
            }
            SupportButton(dialog.transform,"특별 회복 · 훈련 · 전지훈련",.37f,.025f,.73f,.10f,()=>OpenPremiumSupportCenter(1,OpenDevelopmentCenter));
            RuntimeUI.Button(dialog.transform, "선수단 운영", _panel2, _white, new Vector2(.75f, .025f), new Vector2(.965f, .10f), Vector2.zero, Vector2.zero, ShowRosterControl);
        }
        private void ShowDevelopmentProgram(PlayerData p, string notice = "", Action back = null)
        {
            var s = _session; var roster = s.RosterManagement; if (!roster.Owns(p)) { OpenDevelopmentCenter(); return; }
            var d = roster.Development; var dialog = RosterDialog("DevelopmentProgram", .08f, .06f);
            RecordTutorial(TutorialAction.Training);
            TradeLabel(dialog.transform, p.Name + " · 개인 육성 프로그램", 34, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, p.GetVisibleSummary() + " / " + RosterManagement.ConditionLabel(p) + " / 실제 적용: " + DevelopmentData.Label(d.Effective(p)), 22, _muted, .035f, .83f, .965f, .91f);
            var options = new[] { TrainingIntensity.Standard, TrainingIntensity.Intensive, TrainingIntensity.Recovery, TrainingIntensity.Adaptive };
            for (int i = 0; i < options.Length; i++)
            {
                var intensity = options[i]; float x = .035f + i * .235f;
                RuntimeUI.Button(dialog.transform, DevelopmentData.Label(intensity), d.Requested(p) == intensity ? s.ClubColor : _panel2, _white,
                    new Vector2(x, .74f), new Vector2(x + .225f, .82f), Vector2.zero, Vector2.zero, () =>
                    {
                        string error = d.Set(roster, p, intensity, s.Calendar.CurrentDate);
                        ShowDevelopmentProgram(p, error ?? ("훈련 요청 반영" + AutoSaveReport()),back);
                    });
            }
            TradeLabel(dialog.transform, "집중: 성장↑ 피로↑ / 회복: 성장↓ 피로↓ / 자동: 나이·피로에 맞춰 조절. 부상 기간에는 훈련하지 않습니다.\n" + notice, 19, _muted, .035f, .64f, .965f, .73f);
            var reports = d.Reports.Where(x => ReferenceEquals(x.Player, p)).OrderByDescending(x => x.To).ToList();
            float[] bounds = { 0f, .18f, .36f, .50f, .76f, 1f };
            var content = CareerTable(dialog.transform, new[] { "기간 종료", "훈련", "훈련일", "평가", "등급 변화" }, bounds, reports.Count, .62f);
            for (int i = 0; i < reports.Count; i++)
            {
                var item = reports[i]; var row = LeagueRow(content, i, false,
                    () => ShowModal("훈련 평가", item.From.ToString("M/d") + " ~ " + item.To.ToString("M/d") + "\n" + item.Focus + " / " + item.Condition + "\n이전: " + item.Before + "\n이후: " + item.After, "확인"));
                LeagueColumns(row.transform, new[] { item.To.ToString("yy.MM.dd"), item.Intensity, item.HealthyDays.ToString(), item.Assessment,
                    item.Before == item.After ? "등급 유지" : "등급 변동" }, bounds);
            }
            RuntimeUI.Button(dialog.transform, back==null?"육성 센터":"돌아가기", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.26f, .10f), Vector2.zero, Vector2.zero, back??(Action)OpenDevelopmentCenter);
            if(!p.IsPitcher)
            {
                SupportButton(dialog.transform,"특별 지원",.28f,.025f,.49f,.10f,()=>ShowPremiumIndividual(p,SupportService.Training,()=>LeavePremiumSupport(()=>ShowDevelopmentProgram(p,back:back))));
                RuntimeUI.Button(dialog.transform,"수비 훈련",s.ClubColor,_white,new Vector2(.50f,.025f),new Vector2(.72f,.10f),Vector2.zero,Vector2.zero,
                    ()=>ShowFieldingTraining(p,()=>ShowDevelopmentProgram(p,back:back)));
            }
            else SupportButton(dialog.transform,"특별 회복 / 훈련",.28f,.025f,.72f,.10f,()=>ShowPremiumIndividual(p,SupportService.Training,()=>LeavePremiumSupport(()=>ShowDevelopmentProgram(p,back:back))));
            RuntimeUI.Button(dialog.transform, "훈련 중점", _panel2, _white, new Vector2(.74f, .025f), new Vector2(.965f, .10f), Vector2.zero, Vector2.zero, () => ShowPlayerTraining(p,back??(Action)(()=>ShowDevelopmentProgram(p))));
        }
    }
}
