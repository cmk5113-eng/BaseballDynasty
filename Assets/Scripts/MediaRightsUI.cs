using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void OpenMediaRights()
        {
            var d=RosterDialog("MediaRights",.17f,.12f);
            var b=_session.Business;var date=_session.Calendar.CurrentDate;
            TradeLabel(d.transform,"지역·디지털 중계권",36,_white,.05f,.88f,.95f,.97f,true);
            TradeLabel(d.transform,"리그 기본 배분 월 6.5억 유지 / 지역 콘텐츠 계약 별도",22,_muted,.05f,.78f,.95f,.88f);
            TradeLabel(d.transform,"올해 추가 중계 수익 월 "+ExactEok(b.LocalMediaMonthly(date.Year))+" / 다음 시즌 "+ExactEok(b.LocalMediaMonthly(date.Year+1)),24,_white,.05f,.66f,.95f,.78f);
            for(int i=0;i<2;i++)
            {
                bool longTerm=i==1;float y=.62f-i*.15f;
                RuntimeUI.Button(d.transform,(longTerm?"3년 안정 계약":"1년 단기 계약")+" / 월 "+ExactEok(b.MediaOffer(longTerm,_session.Owner.BusinessBonus)),_session.ClubColor,_white,
                    new Vector2(.05f,y-.12f),new Vector2(.95f,y),Vector2.zero,Vector2.zero,()=>ShowConfirmModal("중계권 계약","다음 시즌 1월부터 "+(longTerm?"3년":"1년")+"간 적용됩니다.","체결",()=>{
                        string error=b.SignMedia(longTerm,date,_session.Owner.BusinessBonus);if(error==null)AutoSaveReport();ShowModal("중계권 계약",error??"계약 체결 완료","확인");
                    }));
            }
            var latest=b.MediaRights.LastOrDefault();
            TradeLabel(d.transform,latest==null?"계약 이력 없음":latest.Partner+" / "+latest.StartYear+"~"+latest.EndYear+"년 / 월 "+ExactEok(latest.MonthlyEok),22,_muted,.05f,.15f,.95f,.31f);
            RuntimeUI.Button(d.transform,"닫기",_panel2,_white,new Vector2(.72f,.035f),new Vector2(.95f,.12f),Vector2.zero,Vector2.zero,CloseModal);
        }
    }
}
