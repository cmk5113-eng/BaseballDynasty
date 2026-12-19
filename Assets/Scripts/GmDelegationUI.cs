using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void OpenDelegation()
        {
            var d = RosterDialog("Delegation", .17f,.12f);
            var a = _session.Delegation;
            TradeLabel(d.transform,"단장 업무 위임",36,_white,.05f,.88f,.95f,.97f,true);
            TradeLabel(d.transform,"월 1회 일정 진행 시 실행 · 단장 계약 유효 시에만 적용",22,_muted,.05f,.78f,.95f,.88f);
            RuntimeUI.Button(d.transform,"국내 비FA 재계약: " + (a.RenewDomestic ? "위임" : "직접 관리"),a.RenewDomestic ? _session.ClubColor : _panel2,_white,
                new Vector2(.05f,.62f),new Vector2(.95f,.75f),Vector2.zero,Vector2.zero,()=>{a.RenewDomestic=!a.RenewDomestic;AutoSaveReport();OpenDelegation();});
            TradeLabel(d.transform,"12~3월 / 역제안 수준 / 선수 급여 예산 초과 인상 제외",21,_muted,.05f,.54f,.95f,.62f);
            RuntimeUI.Button(d.transform,"관심 선수 관찰: " + (a.ScoutWatchlist ? "위임" : "직접 관리"),a.ScoutWatchlist ? _session.ClubColor : _panel2,_white,
                new Vector2(.05f,.40f),new Vector2(.95f,.53f),Vector2.zero,Vector2.zero,()=>{a.ScoutWatchlist=!a.ScoutWatchlist;AutoSaveReport();OpenDelegation();});
            TradeLabel(d.transform,"월 최대 1명 / 관찰 한도 및 영입 예산·현금 조건 적용",21,_muted,.05f,.32f,.95f,.40f);
            TradeLabel(d.transform,a.LatestReport,22,_white,.05f,.15f,.95f,.30f);
            RuntimeUI.Button(d.transform,"닫기",_panel2,_white,new Vector2(.72f,.035f),new Vector2(.95f,.12f),Vector2.zero,Vector2.zero,CloseModal);
        }
    }
}
