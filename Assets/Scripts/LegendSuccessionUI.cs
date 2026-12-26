using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void DrawLegendSuccessions(Transform parent)
        {
            CareerScope(parent);
            TradeLabel(parent,"은퇴 시 실제 선수 관계·활약을 기반으로 후계자 지정",19,_muted,.205f,.70f,.76f,.755f);
            RuntimeUI.Button(parent,"후계자 추천",_accent,_white,new Vector2(.77f,.70f),new Vector2(.965f,.755f),
                Vector2.zero,Vector2.zero,ShowLegendRecommendationList);
            var list=LegendSuccession.Data(_session.Career).Records.Where(r=>!_careerOwnOnly||r.ClubId==0)
                .OrderByDescending(r=>r.Date).ThenBy(r=>r.ClubId).ToList();
            float[] bounds={0,.15f,.32f,.49f,.66f,.85f,1f};
            var content=CareerTable(parent,new[]{"지목일","구단","레전드","후계자","현황","등번호"},bounds,list.Count);
            for(int i=0;i<list.Count;i++)
            {
                var r=list[i];
                var row=LeagueRow(content,i,r.ClubId==0,()=>ShowLegendSuccessionDetail(r,RememberModalScroll(ShowCareerCenter)));
                LeagueColumns(row.transform,new[]{r.Date.ToString("yyyy.MM.dd"),CareerClub(r.ClubId),r.Legend.Name,r.Successor.Name,
                    LegendSuccession.Status(r),r.InheritedNumber>0?"#"+r.InheritedNumber:"-"},bounds);
            }
            if(list.Count==0)TradeLabel(content,"아직 레전드 계보가 없습니다. 실제 구단 기록과 관계를 충족하는 선수가 은퇴할 때 후계자를 지목합니다.",
                23,_muted,.02f,.78f,.98f,.99f);
        }

        private void ShowLegendRecommendationList()
        {
            var dialog=RosterDialog("LegendRecommendationList",.08f,.06f);
            var s=_session;var date=s.Calendar.CurrentDate;
            TradeLabel(dialog.transform,"우리 구단 · 후계자 추천",36,_white,.035f,.91f,.965f,.98f,true);
            TradeLabel(dialog.transform,"34세 이상 레전드의 은퇴 후계자 후보를 추천합니다. 최종 선택은 선수 본인이 결정합니다.",
                21,_muted,.035f,.85f,.965f,.91f);
            TradeLabel(dialog.transform,"구단 5시즌 이상 기록 + 타자 600안타/100HR 또는 투수 60승/100SV/600K + 장기 활약·MVP·인지도 기준",
                19,_muted,.035f,.79f,.965f,.85f);
            var legends=RosterManagement.Players(s.Roster).Distinct().Where(p=>p.Age>=LegendSuccession.RecommendationAge &&
                LegendSuccession.RecommendationProblem(s,p,date)==null).OrderByDescending(p=>p.Age).ThenBy(p=>p.Name).ToList();
            float[] bounds={0,.23f,.34f,.48f,.65f,.85f,1f};
            var content=CareerTable(dialog.transform,new[]{"레전드","나이","포지션","인지도","추천 대상","후보"},bounds,legends.Count,.78f);
            for(int i=0;i<legends.Count;i++)
            {
                var p=legends[i];var rec=LegendSuccession.Recommendation(s,p,0);
                int count=LegendSuccession.Candidates(s,p,0,date).Count;
                var row=LeagueRow(content,i,rec!=null,()=>ShowLegendCandidates(p));
                LeagueColumns(row.transform,new[]{p.Name,p.Age+"세",p.PrimaryPosition,PlayerPopularity.Score(p).ToString("0.0"),
                    rec?.Candidate?.Name??"미추천",count+"명"},bounds);
            }
            if(legends.Count==0)TradeLabel(content,"현재 추천 조건을 충족하는 레전드가 없습니다. 구단에서 오랜 기간 활약한 선수의 은퇴를 기다리세요.",
                23,_muted,.02f,.79f,.98f,.99f);
            RuntimeUI.Button(dialog.transform,"계보 목록",_panel2,_white,new Vector2(.62f,.025f),new Vector2(.785f,.09f),
                Vector2.zero,Vector2.zero,ShowCareerCenter);
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.80f,.025f),new Vector2(.965f,.09f),
                Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowLegendCandidates(PlayerData legend)
        {
            var dialog=RosterDialog("LegendCandidates",.08f,.06f);
            var s=_session;var date=s.Calendar.CurrentDate;var current=LegendSuccession.Recommendation(s,legend,0);
            TradeLabel(dialog.transform,legend.Name+" · 후계자 후보",36,_white,.035f,.91f,.965f,.98f,true);
            TradeLabel(dialog.transform,"추천은 최종 평가에 반영되지만 은퇴 시 선수 관계·성장 가능성·소속 상태를 다시 확인합니다.",
                21,_muted,.035f,.85f,.965f,.91f);
            TradeLabel(dialog.transform,"현재 추천: "+(current?.Candidate?.Name??"없음")+"  ·  "+LegendSuccession.MaximumSuccessorAge+
                "세 이하 · 같은 구단 · 같은 투타 유형 · 실제 친밀도 또는 멘토링",
                20,_white,.035f,.79f,.965f,.85f);
            var candidates=LegendSuccession.Candidates(s,legend,0,date);
            float[] bounds={0,.22f,.34f,.50f,.70f,.88f,1f};
            var content=CareerTable(dialog.transform,new[]{"후보","나이","포지션","관계","멘토링","추천"},bounds,candidates.Count,.78f);
            for(int i=0;i<candidates.Count;i++)
            {
                var c=candidates[i];var row=LeagueRow(content,i,c.Recommended,()=>
                {
                    string error=LegendSuccession.Recommend(s,legend,c.Player,date);
                    if(error!=null){ShowModal("추천 불가",error,"확인");return;}
                    AutoSaveReport();ShowLegendCandidates(legend);
                });
                LeagueColumns(row.transform,new[]{c.Player.Name,c.Player.Age+"세",c.Player.PrimaryPosition,TeamCulture.RelationLabel(c.Affinity),
                    c.MentorMonths>0?c.MentorMonths+"개월":"-",
                    c.Recommended?"추천됨":"추천"},bounds);
            }
            if(candidates.Count==0)TradeLabel(content,"적합한 후보가 없습니다. 실제 멘토링과 선수 관계가 형성되어야 합니다.",23,_muted,.02f,.79f,.98f,.99f);
            var cancel=RuntimeUI.Button(dialog.transform,"추천 취소",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.22f,.09f),
                Vector2.zero,Vector2.zero,()=>
                {
                    if(LegendSuccession.ClearRecommendation(s,legend))AutoSaveReport();
                    ShowLegendCandidates(legend);
                });
            cancel.interactable=current!=null;
            RuntimeUI.Button(dialog.transform,"목록으로",_panel2,_white,new Vector2(.62f,.025f),new Vector2(.785f,.09f),
                Vector2.zero,Vector2.zero,ShowLegendRecommendationList);
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.80f,.025f),new Vector2(.965f,.09f),
                Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowLegendSuccessionDetail(LegendSuccessionRecord r,Action onBack)
        {
            var dialog=RosterDialog("LegendSuccessionDetail",.08f,.06f);
            var s=_session;var date=s.Calendar.CurrentDate;
            Action back=()=>ShowLegendSuccessionDetail(r,onBack);
            TradeLabel(dialog.transform,"레전드 계보 · "+CareerClub(r.ClubId),36,_white,.035f,.91f,.965f,.98f,true);
            TradeLabel(dialog.transform,r.Date.ToString("yyyy.MM.dd")+" 지목 · "+LegendSuccession.Status(r)+" · "+r.SelectionReason+
                (r.Recommended?" · 구단주 추천 수용":""),21,_muted,.035f,.85f,.965f,.91f);
            RuntimeUI.Button(dialog.transform,"레전드  "+r.Legend.Name,_panel2,_white,new Vector2(.035f,.74f),new Vector2(.47f,.84f),
                Vector2.zero,Vector2.zero,()=>ShowPlayerDetail(r.Legend,back,5,true));
            RuntimeUI.Button(dialog.transform,"후계자  "+r.Successor.Name,_panel2,_white,new Vector2(.53f,.74f),new Vector2(.965f,.84f),
                Vector2.zero,Vector2.zero,()=>ShowPlayerDetail(r.Successor,back,5,r.Successor.Retired||!s.RosterManagement.Owns(r.Successor)));
            TradeLabel(dialog.transform,"계승 기록 (해당 구단 통산 "+LegendSuccession.MetricLabel(r.Metric)+")  "+
                LegendSuccession.CurrentValue(s,r)+" / "+r.Benchmark+"   ·   지목 당시 "+r.AtDesignation,
                27,_green,.035f,.665f,.965f,.735f,true);
            TradeLabel(dialog.transform,"등번호: "+(r.InheritedNumber>0?"#"+r.InheritedNumber+" 계승 완료":r.LegendNumber>0?"#"+r.LegendNumber+" 미계승":"기록 없음")+
                "     ·     전수 특수능력: "+(r.InheritedSkill==PlayerSpecialSkill.None?"없음":PlayerSkillRules.Name(r.InheritedSkill)+" [C]")+
                (r.DepartureDate!=default?"     ·     이적 이력: "+r.DepartureClub:""),22,_muted,.035f,.605f,.965f,.665f);
            TradeLabel(dialog.transform,"계보 · 선수를 선택하면 프로필을 열 수 있습니다.",21,_white,.035f,.55f,.965f,.605f,true);
            var chain=LegendSuccession.Chain(s,r);
            float[] bounds={0,.15f,.45f,.63f,1f};
            var content=CareerTable(dialog.transform,new[]{"세대","선수","포지션","상태"},bounds,chain.Count,.54f);
            for(int i=0;i<chain.Count;i++)
            {
                var p=chain[i];var row=LeagueRow(content,i,p==r.Legend||p==r.Successor,
                    ()=>ShowPlayerDetail(p,back,5,p.Retired||!s.RosterManagement.Owns(p)));
                LeagueColumns(row.transform,new[]{(i+1)+"대",p.Name,p.PrimaryPosition,p.Retired?"은퇴":"현역"},bounds);
            }
            if(r.ClubId==0)
            {
                string problem=LegendSuccession.NumberProblem(s,r,date);
                var inherit=RuntimeUI.Button(dialog.transform,"등번호 계승",_accent,_white,new Vector2(.035f,.025f),new Vector2(.225f,.09f),
                    Vector2.zero,Vector2.zero,()=>ShowConfirmModal("등번호 계승",r.Successor.Name+"에게 "+r.Legend.Name+"의 #"+
                        r.LegendNumber+"를 넘깁니다. 영구결번 대신 현역 계승을 선택합니다.","계승",()=>
                    {
                        string error=LegendSuccession.InheritNumber(s,r,date);
                        if(error==null)AutoSaveReport();
                        back();if(error!=null)ShowModal("계승 불가",error,"확인");
                    }));
                inherit.interactable=problem==null;
                TradeLabel(dialog.transform,problem??"사용 가능한 번호 · 선택 사항",18,_muted,.235f,.025f,.61f,.09f);
            }
            RuntimeUI.Button(dialog.transform,"목록으로",_panel2,_white,new Vector2(.62f,.025f),new Vector2(.785f,.09f),
                Vector2.zero,Vector2.zero,onBack??(Action)ShowCareerCenter);
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.80f,.025f),new Vector2(.965f,.09f),
                Vector2.zero,Vector2.zero,CloseModal);
        }
    }
}
