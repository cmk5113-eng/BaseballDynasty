using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void DrawFanStrategy(Transform parent, BusinessData business)
        {
            var counts = business.FanSegments();
            string[] labels = {"핵심 팬","일반 팬","라이트·신규 팬"};
            for (int i=0;i<3;i++)
            {
                float x=.035f+i*.31f;
                AddMetricCard(parent,labels[i],counts[i].ToString("N0")+"명",(counts[i]*100f/Mathf.Max(1,business.Own.FanCount)).ToString("0.0")+"% · 실제 팬 구성",x,.64f,x+.29f,.77f);
            }
            TradeLabel(parent,"인기도 "+business.Own.Popularity.ToString("0.0")+" / 충성도 "+business.Own.Loyalty.ToString("0.0")+
                " / 구단주 신뢰 "+business.Own.Community.OwnerTrust.ToString("0.0"),24,_white,.035f,.565f,.965f,.63f,true);
            TradeLabel(parent,business.Own.Community.LastMilestone==null?"신규 팬 → 일반 팬 → 핵심 팬으로 전환":"최근 역사적 사건: "+business.Own.Community.LastMilestone,20,_muted,.035f,.51f,.965f,.565f);
            string[] notes={"균형 있는 팬 유입·전환","핵심 팬 전환·충성도·굿즈 강화","일반 팬 전환·주말 관중 강화","신규 팬 유입·인기도 강화"};
            for(int i=0;i<4;i++)
            {
                var policy=(FanStrategy)i;float y=.49f-i*.105f;
                RuntimeUI.Button(parent,BusinessData.FanPolicyLabel(policy)+(business.FanPolicy==policy?" (선택)":"")+" / "+notes[i],
                    business.FanPolicy==policy?_session.ClubColor:_panel2,_white,new Vector2(.035f,y-.085f),new Vector2(.965f,y),Vector2.zero,Vector2.zero,
                    ()=>{business.FanPolicy=policy;AutoSaveReport();ShowBusiness();});
            }
        }
    }
}

