using System;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class RecruitmentResult
    {
        public float SalaryEok, SigningBonusEok;
        public int TotalUsd;
    }

    // Shared owner recruitment commands. UI and integration tests exercise the same validation and mutations.
    public static class PlayerRecruitment
    {
        private static bool AlreadyRegistered(GameSession s, PlayerData p) =>
            s.League.Clubs.Any(c => RosterManagement.Players(c.Roster).Contains(p));

        private static int Negotiation(GameSession s) =>
            s.Owner.EffectiveNegotiation(s.Staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50);

        private static void StartContract(PlayerData p, float salary, DateTime date, string movement)
        {
            p.SalaryEok = salary;
            p.PriorSeasonSalaryEok = 0f;
            p.SalaryEffectiveSeason = date.Year;
            p.ContractYears = 1;
            p.RenewalPendingSeason = 0;
            p.FAAnnualOptionEok = 0f;
            p.ContractDetails = null;
            ContractRules.EnsureAmbition(p);
            p.AnnualSigningBonusEok = 0f;
            p.LastRosterMovement = date.ToString("yyyy-MM-dd") + " " + movement;
        }

        public static string SignTryout(GameSession s, TryoutCandidate candidate, out RecruitmentResult result)
        {
            result = null;
            var p = candidate?.Player;
            if (p == null || !s.Tryouts.Candidates.Contains(candidate) || p.Retired || p.IsForeignPlayer || AlreadyRegistered(s, p))
                return "현재 계약할 수 있는 국내 선수가 아닙니다.";
            if (RosterManagement.DomesticCount(s.Roster) >= RosterManagement.DomesticLimit)
                return "국내 선수 정원 68명에 도달했습니다.";
            var date = s.Calendar.CurrentDate;
            float salary = s.Tryouts.GetNegotiatedSalary(candidate, Negotiation(s), date.Year);
            float bonus = salary * .20f;
            if (!s.Finance.TrySpend(bonus, date, BudgetCategory.Recruitment, "트라이아웃 계약금"))
                return "트라이아웃 계약금을 지불할 현금이 부족하거나 계약 조건이 잘못되었습니다.";
            StartContract(p, salary, date, "트라이아웃 영입");
            p.AnnualSigningBonusEok = bonus;
            CareerPayHistory.CaptureContract(p, date.Year);
            s.Roster.AddToSecondTeam(p);
            s.Tryouts.Supply.MarkSigned(p, date);
            s.Tryouts.Remove(candidate);
            s.Newsroom.Publish(date, NewsCategory.Market, p.Name + " 트라이아웃 계약 체결", s.ClubName + "이 선수 영입을 확정했습니다.", 0, player: p);
            JoiningCeremony.Record(s, p, date, "트라이아웃",
                "1년 계약 · 연봉 " + JoiningCeremony.Money(salary) + "\n계약금 " + JoiningCeremony.Money(bonus),
                "다시 그라운드에 설 기회를 주셔서 감사합니다. 믿음에 보답하겠습니다.");
            result = new RecruitmentResult { SalaryEok = salary, SigningBonusEok = bonus };
            return null;
        }

        public static string SignForeign(GameSession s, ForeignPlayerCandidate candidate, out RecruitmentResult result)
        {
            result = null;
            var p = candidate?.Player;
            if (p == null || AlreadyRegistered(s, p)) return "현재 계약할 수 있는 외국인 선수가 아닙니다.";
            var date = s.Calendar.CurrentDate;
            int total = s.ForeignMarket.GetNegotiatedTotalUsd(candidate, Negotiation(s));
            if (!s.ForeignMarket.CanSign(candidate, s.Roster, ForeignPlayerMarket.ContractSeason(date), total, out string eligibility)) return eligibility;
            int bonusUsd = (int)Math.Round(total * .20);
            float bonus = ForeignPlayerMarket.UsdToEok(bonusUsd);
            float salary = ForeignPlayerMarket.UsdToEok(total - bonusUsd);
            if (total <= 0 || !s.Finance.TrySpend(bonus, date, BudgetCategory.Recruitment, "외국인 계약금"))
                return "외국인 계약금을 지불할 현금이 부족하거나 계약 조건이 잘못되었습니다.";
            StartContract(p, salary, date, "외국인 계약");
            p.IsForeignPlayer = true;
            p.IsAsianQuota = candidate.IsAsianQuota;
            p.ForeignContractTotalUsd = total;
            p.ForeignRenewals = 0;
            p.ForeignAsianRenewalLimitUsd = 0;
            p.SalaryEffectiveSeason = ForeignPlayerMarket.ContractSeason(date);
            CareerPayHistory.CaptureContract(p, date.Year);
            s.Roster.AddToFirstTeam(p);
            s.ForeignMarket.Remove(candidate);
            s.Newsroom.Publish(date, NewsCategory.Market, p.Name + " 외국인 계약 체결", s.ClubName + "이 선수 영입을 확정했습니다.", 0, player: p);
            s.RosterManagement.ReviewOwn(date);
            JoiningCeremony.Record(s, p, date, candidate.QuotaLabel,
                p.SalaryEffectiveSeason + "년 1년 계약 · 총액 " + total.ToString("N0") + "달러\n연봉 " +
                JoiningCeremony.Money(salary) + " · 계약금 " + JoiningCeremony.Money(bonus),
                "이곳에서 새로운 도전을 시작하게 되어 기쁩니다. 팬 여러분께 좋은 경기를 보여 드리겠습니다.");
            result = new RecruitmentResult { SalaryEok = salary, SigningBonusEok = bonus, TotalUsd = total };
            s.Tutorial.Queue(TutorialTip.ForeignContract);
            TutorialTrigger.CheckCap(s);
            return null;
        }
    }
}

