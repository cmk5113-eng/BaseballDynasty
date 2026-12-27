using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void DrawFanStrategy(Transform parent, BusinessData business)
        {
            var counts = business.FanSegments();
            string[] labels = {"핵심 팬","가족·지역 팬","라이트·신규 팬"};
            for (int i=0;i<3;i++)
            {
                float x=.035f+i*.31f;
                AddMetricCard(parent,labels[i],counts[i].ToString("N0")+"명","추정 팬 구성",x,.64f,x+.29f,.77f);
            }
            TradeLabel(parent,"월 마케팅 집중 대상 · 팬심은 관리하지 않으면 감소 (추가 비용 없음)",24,_white,.035f,.55f,.965f,.63f,true);
            string[] notes={"기존 균형 효과","충성도·관중·굿즈 매출 강화","주말 관중 및 지역 팬 유입 강화","인기도와 신규 팬 유입 강화"};
            for(int i=0;i<4;i++)
            {
                var policy=(FanStrategy)i;float y=.52f-i*.115f;
                RuntimeUI.Button(parent,BusinessData.FanPolicyLabel(policy)+(business.FanPolicy==policy?" (선택)":"")+" / "+notes[i],
                    business.FanPolicy==policy?_session.ClubColor:_panel2,_white,new Vector2(.035f,y-.09f),new Vector2(.965f,y),Vector2.zero,Vector2.zero,
                    ()=>{business.FanPolicy=policy;AutoSaveReport();ShowBusiness();});
            }
        }
    }
}

