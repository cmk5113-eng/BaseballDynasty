using System;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class GmDelegation
    {
        public bool RenewDomestic, ScoutWatchlist;
        public DateTime LastReview;
        public string LatestReport = "업무 위임 미설정";

        public string Advance(GameSession s)
        {
            var date = s.Calendar.CurrentDate;
            if (!RenewDomestic && !ScoutWatchlist) return "";
            if (LastReview.Year == date.Year && LastReview.Month == date.Month) return "";
            var gm = s.Staff.GetByRole(StaffRole.GeneralManager);
            if (gm == null || gm.ContractYears <= 0) return "\n단장 업무 위임: 단장 공석 또는 계약 만료";
            LastReview = date;
            int renewed = 0, observed = 0;
            if (RenewDomestic && (date.Month <= 3 || date.Month == 12))
            {
                var plan = s.Finance.Budget.Plan(date.Year);
                float cap = plan == null ? s.Finance.AnnualOperatingBudgetEok * .34f : plan.Allocations[(int)BudgetCategory.PlayerPayroll];
                foreach (var p in RosterManagement.Players(s.Roster).Where(p => !p.IsForeignPlayer && p.RenewalPendingSeason > 0)
                    .OrderByDescending(p => p.LastSeasonRegistrationDays).ThenBy(p => p.Name).ToList())
                {
                    int negotiation = s.Owner.EffectiveNegotiation(gm.Negotiation);
                    var quote = s.RosterManagement.RenewalQuote(p, negotiation);
                    float offer = quote.CounterEok;
                    float projected = s.Finance.GetAnnualPlayerPayroll(s.Roster) - (p.ContractYears > 0 ? p.SalaryEok : 0f) + offer;
                    if (projected > cap && offer > p.SalaryEok) continue;
                    if (s.RosterManagement.Renew(p, offer, negotiation, date) == null) renewed++;
                }
            }
            if (ScoutWatchlist && s.Staff.GetByRole(StaffRole.ScoutingDirector) != null && s.Finance.CashEok >= 20f)
            {
                var plan = s.Finance.Budget.Plan(date.Year);
                float remaining = plan == null ? 0f : plan.Allocations[(int)BudgetCategory.Recruitment] -
                    s.Finance.Budget.Actual(s.Finance,date.Year,date)[(int)BudgetCategory.Recruitment];
                foreach (var p in s.Scouting.Watchlist.OrderBy(p => s.Scouting.Latest(p)?.Date ?? DateTime.MinValue).ToList())
                {
                    if (s.Scouting.Price(s,p) > remaining || s.Scouting.CanObserve(s,p) != null) continue;
                    if (s.Scouting.Observe(s,p) == null) { observed++; break; }
                }
            }
            LatestReport = date.ToString("yyyy.MM.dd") + " / " + gm.Name + " 단장: 국내 재계약 " + renewed + "명, 관심 선수 관찰 " + observed + "명";
            return "\n" + LatestReport;
        }
    }
}
