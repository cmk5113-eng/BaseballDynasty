using UnityEngine;
namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenLeagueEconomy()
        {
            int year = _session.Calendar.CurrentDate.Year;
            var dialog = RosterDialog("LeagueEconomy", .10f, .07f);
            TradeLabel(dialog.transform, year + "년 리그 경제", 35, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, "2027년 = 100 · 가상 리그 명목 지수 · 기존 계약액은 자동 인상하지 않습니다.", 21, _muted, .035f, .84f, .965f, .91f);
            AddMetricCard(dialog.transform, "운영비 지수", (LeagueEconomy.CostIndex(year)*100f).ToString("0.0"), "연 +2.5%", .035f, .68f, .33f, .83f);
            AddMetricCard(dialog.transform, "수익 지수", (LeagueEconomy.RevenueIndex(year)*100f).ToString("0.0"), "연 +2.0%", .35f, .68f, .65f, .83f);
            AddMetricCard(dialog.transform, "선수 시장 지수", (LeagueEconomy.SalaryIndex(year)*100f).ToString("0.0"), "연 +3.5%", .67f, .68f, .965f, .83f);
            float[] bounds = {0f, .13f, .29f, .45f, .61f, 1f};
            var content = CareerTable(dialog.transform, new[] {"연도", "운영비", "수익", "선수 시장", "샐캡 하한~상한(억)"}, bounds, 6, .65f);
            for (int i=0; i<6; i++)
            {
                int y = year + i;
                var row = LeagueRow(content, i, false);
                LeagueColumns(row.transform, new[] {y.ToString(), (100f*LeagueEconomy.CostIndex(y)).ToString("0.0"),
                    (100f*LeagueEconomy.RevenueIndex(y)).ToString("0.0"), (100f*LeagueEconomy.SalaryIndex(y)).ToString("0.0"),
                    _session.Finance.DomesticCapBands.TryGetValue(y, out var band) ?
                         band.LowerEok.ToString("0.0") + " ~ " + band.UpperEok.ToString("0.0") : "연말 확정 예정"}, bounds);
            }
            TradeLabel(dialog.transform, "전년도 10개 구단 국내 상위 40명 평균 보수 × 하한 75% / 상한 120%\n연속 위반 제재율: 상한 50/100/150%, 하한 25/50/100% (차액 기준)", 16, _muted, .035f, .025f, .73f, .10f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.75f,.025f), new Vector2(.965f,.10f), Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}
