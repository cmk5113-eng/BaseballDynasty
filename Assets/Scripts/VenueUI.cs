using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void OpenVenueCenter()
        {
            var d=RosterDialog("Venue",.16f,.12f);
            var date=_session.Calendar.CurrentDate;var f=_session.Facilities;
            float localCost=180f*LeagueEconomy.CostIndex(date.Year), moveCost=220f*LeagueEconomy.CostIndex(date.Year);
            TradeLabel(d.transform,"신구장 건설 및 연고지 이전",36,_white,.05f,.88f,.95f,.97f,true);
            var env=ParkWeatherModel.Create(_session.League.Clubs[0],f,date);
            TradeLabel(d.transform,"현재 "+_session.HomeCity+" / "+f.StadiumCapacityAt(date).ToString("N0")+"석 · 2년 건설\n"+
                env.WeatherShort+" / 득점 PF "+(env.ParkRuns*100f).ToString("0")+" · 홈런 PF "+(env.ParkHR*100f).ToString("0")+
                " / 신규 구장은 중립 야외 구장",22,_muted,.05f,.77f,.95f,.88f);
            var latest=f.Venues.LastOrDefault();
            TradeLabel(d.transform,latest==null?"신구장 공사 이력 없음":latest.Name+" / "+latest.Finish.ToString("yyyy.MM.dd")+(latest.Finish>date?" 완공 예정":" 완공"),23,_white,.05f,.65f,.95f,.77f);
            TradeLabel(d.transform,"동일 연고지 "+Money2(localCost)+" / 이전 "+Money2(moveCost)+" · 기존 증축 유지\n이전 시 팬 25% 이탈 및 충성도 -25p, 신구장 추가 유지비 발생",22,_muted,.05f,.49f,.95f,.65f);
            var input=RuntimeUI.Input(d.transform,"새 연고지",new Vector2(.05f,.34f),new Vector2(.95f,.48f),Vector2.zero,Vector2.zero);
            input.text=_session.HomeCity;
            RuntimeUI.Button(d.transform,"착공 검토",_session.ClubColor,_white,new Vector2(.05f,.19f),new Vector2(.48f,.31f),Vector2.zero,Vector2.zero,()=>{
                string city=input.text.Trim();
                ShowConfirmModal("신구장 착공",city+" / "+Money2(city==_session.HomeCity?localCost:moveCost)+"\n2년 후 완공. 착공비 즉시 지출.","착공",()=>{
                    string error=f.StartVenue(_session.HomeCity,city,date);
                    if(error==null)AutoSaveReport();
                    ShowFacilities();ShowModal("신구장",error??"착공 완료","확인");
                });
            });
            RuntimeUI.Button(d.transform,"닫기",_panel2,_white,new Vector2(.72f,.035f),new Vector2(.95f,.12f),Vector2.zero,Vector2.zero,CloseModal);
        }
    }
}
