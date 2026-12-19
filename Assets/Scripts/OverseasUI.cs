using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void OpenOverseasScouting()
        {
            var d=RosterDialog("Overseas",.16f,.10f);var m=_session.ForeignMarket;
            TradeLabel(d.transform,"해외 스카우트 파견",36,_white,.05f,.88f,.95f,.97f,true);
            TradeLabel(d.transform,"지역별 월 1회 / 최대 4명 신규 후보 / 1단계 관찰 보고",22,_muted,.05f,.79f,.95f,.88f);
            for(int i=0;i<4;i++)
            {
                var region=(OverseasRegion)i;float y=.76f-i*.14f;
                RuntimeUI.Button(d.transform,ForeignPlayerMarket.RegionLabel(region)+" / "+ExactEok(ForeignPlayerMarket.MissionCost(region)),_session.ClubColor,_white,
                    new Vector2(.05f,y-.11f),new Vector2(.95f,y),Vector2.zero,Vector2.zero,()=>{
                        string error=m.Dispatch(_session,region);
                        if(error==null)AutoSaveReport();
                        ShowModal("파견 결과",error??("신규 후보 "+m.Missions.Last().Found+"명 발견"),"확인");
                    });
            }
            TradeLabel(d.transform,"현재 후보 "+m.Candidates.Count+"명 / 파견 "+m.Missions.Count+"회",22,_muted,.05f,.12f,.95f,.21f);
            RuntimeUI.Button(d.transform,"닫기",_panel2,_white,new Vector2(.72f,.035f),new Vector2(.95f,.12f),Vector2.zero,Vector2.zero,CloseModal);
        }
    }
}
