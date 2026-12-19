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
            float[] bounds = {0f, .18f, .38f, .58f, .78f, 1f};
            var content = CareerTable(dialog.transform, new[] {"연도", "운영비", "수익", "선수 시장", "상한 참고(억)"}, bounds, 6, .65f);
            for (int i=0; i<6; i++)
            {
                int y = year + i;
                var row = LeagueRow(content, i, false);
                LeagueColumns(row.transform, new[] {y.ToString(), (100f*LeagueEconomy.CostIndex(y)).ToString("0.0"),
                    (100f*LeagueEconomy.RevenueIndex(y)).ToString("0.0"), (100f*LeagueEconomy.SalaryIndex(y)).ToString("0.0"),
                    LeagueEconomy.PayrollThreshold(y).ToString("0.0")}, bounds);
            }
            TradeLabel(dialog.transform, "신규 계약 요구액·신인 계약금·중계 수익·운영비 등에 반영됩니다.\n최저연봉·신인 기본연봉·기존 계약·사용자 설정 가격 및 마케팅 예산은 유지합니다.", 16, _muted, .035f, .025f, .73f, .10f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.75f,.025f), new Vector2(.965f,.10f), Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}
