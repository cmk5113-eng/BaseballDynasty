using System;
using System.Linq;
using System.Collections.Generic;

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

    // Runtime-only owner policy shared with the long-run benchmark.
    // Operates through normal game commands, never by editing player ratings.
    public sealed class OwnerAutoManagement
    {
        private int _lastMonth;
        private static string Role(PlayerData p) => p.PrimaryPosition == "CP" ? "RP" : p.PrimaryPosition;
        private static IEnumerable<PlayerData> All(GameSession s) => RosterManagement.Players(s.Roster);
        private static bool Available(GameSession s, PlayerData p, DateTime date) => RosterManagement.AvailableForRoster(p,date,s.Injuries);
        private static float Payroll(GameSession s) => All(s).Where(p => p.ContractYears > 0).Sum(p => p.SalaryEok + p.FAAnnualOptionEok);
        private static float Reserve(DateTime date) => 20f * LeagueEconomy.CostIndex(date.Year);
        private static int Negotiation(GameSession s) => s.Owner.EffectiveNegotiation(s.Staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50);
        private static TradeClub Proxy(GameSession s, DateTime date)
        {
            var history = s.Finance.Reports.AsEnumerable().Reverse().Take(12).ToList();
            float margin = history.Count == 0 ? 105f * LeagueEconomy.RevenueIndex(date.Year) :
                history.Sum(m => m.TotalRevenueEok - m.TotalExpenseEok + m.PlayerPayrollExpenseEok) +
                (12 - history.Count) * 8.75f * LeagueEconomy.RevenueIndex(date.Year);
            var last = s.League.LastCompleted;
            int rank = last == null ? 5 : last.FinalSeasonOrder().FindIndex(x => x.Club.Id == 0) + 1;
            var proxy = new TradeClub { Name = s.ClubName, Roster = s.Roster, CashEok = s.Finance.CashEok,
                Negotiation = Negotiation(s), Strategy = rank >= 8 ? "리빌딩" : rank <= 4 ? "우승 도전" : "균형 운영" };
            var roles = new[] {"SP","RP","C","1B","2B","3B","SS","LF","CF","RF"};
            proxy.PriorityPosition = roles.OrderBy(role =>
            {
                var scores = All(s).Where(p => Available(s,p,date) && Role(p) == role)
                    .Select(p => RivalOperations.Estimate(p,proxy)).OrderByDescending(x => x).Take(role == "SP" ? 5 : role == "RP" ? 7 : 1).ToList();
                int slots = role == "SP" ? 5 : role == "RP" ? 7 : 1;
                return (scores.Sum() + 42f * (slots - scores.Count)) / slots;
            }).First();
            int year = ForeignPlayerMarket.ContractSeason(date);
            proxy.PayrollBudgetEok = RivalOperations.PayrollTarget(proxy, margin,
                history.Count == 0 ? 0f : history.Take(3).Average(x => x.NetIncomeEok), year, s.Finance.GetDomesticCapBand(year));
            return proxy;
        }

        // Full autoplay may begin on any date, including in the middle of the
        // draft. All required decisions are made at the current safe boundary.
        public SeasonTurnResult AdvanceOne(GameSession s)
        {
            if (s.Draft.InProgress || _lastMonth == 0) Tick(s);
            if (s.Draft.InProgress) throw new InvalidOperationException("자동 드래프트가 완료되지 않았습니다.");
            var result = SeasonTurnRunner.Advance(s, SeasonTurnRunner.NextGameTurnDate(s));
            Tick(s);
            return result;
        }

        public void Tick(GameSession s)
        {
            if (DynastyEnding.IsComplete(s)) return;
            var date = s.Calendar.CurrentDate;
            int month = date.Year * 12 + date.Month;
            bool monthly = _lastMonth != month;
            bool drafted = s.Draft.InProgress;
            if (drafted)
            {
                // Make room before selecting, not after all picks were passed.
                int pending=s.Draft.History.Count(p=>p.IsOwn && p.Status==DraftPickStatus.Pending);
                int remaining=DraftMarket.Rounds-s.Draft.CurrentRound+1;
                MakeDraftRoom(s,date,Math.Min(8,pending+remaining));
                int evaluation = s.Staff.GetByRole(StaffRole.ScoutingDirector)?.PlayerEvaluation ?? 65;
                s.Draft.DelegateRemaining(evaluation);
                if (s.Draft.InProgress) throw new InvalidOperationException("자동 드래프트가 완료되지 않았습니다.");
            }
            if (monthly || drafted)
            {
                int negotiation = Negotiation(s);
                foreach (var pick in s.Draft.History.Where(p=>p.IsOwn && p.Status==DraftPickStatus.Pending)
                    .OrderBy(p=>p.ClassYear).ThenBy(p=>p.Overall).ToList())
                {
                    if (s.Finance.CashEok - pick.AskingBonusEok < Reserve(date)) continue;
                    if (s.Draft.ReviewContract(pick,pick.AskingBonusEok,negotiation,date)==null)
                        s.Draft.SignOwn(pick,pick.AskingBonusEok,negotiation,date);
                }
                Operate(s,date,drafted);
                if (monthly) ManageBusiness(s,date);
            }
            // Free-agent compensation already has a deadline-bound automatic
            // choice. News response is handled immediately, before the deadline.
            for (int i=0;i<4;i++)
            {
                var issue=s.Newsroom.Pending;
                if (issue==null) break;
                int selected=Enumerable.Range(0,issue.Choices.Count)
                    .Where(index => s.Newsroom.ResponseProblem(s,issue,index,date)==null &&
                        (issue.Choices[index].CostEok<=0f || s.Finance.CashEok-issue.Choices[index].CostEok>=Reserve(date)))
                    .OrderByDescending(index => {
                        var c=issue.Choices[index];
                        return c.Approval+c.Loyalty*2f+c.Popularity+c.Trust*.4f+c.Morale*.4f+
                            c.Relief*.4f+c.Fans*.001f-c.CostEok*2f;
                    }).DefaultIfEmpty(-1).First();
                if (selected<0 || s.Newsroom.Respond(s,issue,selected,date,out _)!=null) break;
            }
            if (date.Month==11 && date.Day>=20)
            {
                var options=All(s).Where(p=>ContractRules.DecisionProblem(p,date)==null &&
                    p.ContractDetails.ClubOptionDecision==0).ToList();
                if (options.Count>0)
                {
                    var proxy=Proxy(s,date);
                    float payroll=Payroll(s);
                    foreach(var p in options.OrderByDescending(p=>RivalOperations.Estimate(p,proxy)))
                    {
                        float salary=p.ContractDetails.Terms.ExtensionSalaryEok;
                        bool exercise=salary<=RosterManagement.AskingSalary(p,date.Year+1)*1.12f &&
                            payroll-p.SalaryEok+salary<=proxy.PayrollBudgetEok;
                        if(ContractRules.Decide(p,date,exercise)==null && exercise) payroll+=salary-p.SalaryEok;
                    }
                }
            }
        }

        private static void ManageBusiness(GameSession s, DateTime date)
        {
            // Contract guaranteed revenue before taking capital risks.
            foreach(SponsorSlot slot in Enum.GetValues(typeof(SponsorSlot)))
            {
                if(s.Business.ActiveSponsor(slot,date)!=null) continue;
                var offer=s.Business.GetOffers(slot,date).OrderByDescending(o=>o.MonthlyGuaranteeEok).FirstOrDefault();
                if(offer!=null) s.Business.TrySign(offer,date,out _);
            }
            if(s.Business.LocalMediaMonthly(date.Year+1)<=0f) s.Business.SignMedia(false,date);
            // Fill vacancies only, without dismissing existing contracted staff.
            foreach(StaffRole role in Enum.GetValues(typeof(StaffRole)))
            {
                if(s.Staff.GetByRole(role)!=null || s.Finance.CashEok<=Reserve(date)) continue;
                var candidate=s.Staff.Candidates.Where(c=>c.Role==role && c.ContractYears>0 &&
                    (c.FormerPlayer==null||!s.Staff.Members.Any(m=>m.FormerPlayer==c.FormerPlayer)))
                    .OrderBy(c=>s.Staff.GetNegotiatedSalary(c)).FirstOrDefault();
                if(candidate==null) continue;
                float salary=s.Staff.GetNegotiatedSalary(candidate);
                float bonus=salary*.25f;
                if(s.Finance.CashEok-bonus>=Reserve(date) &&
                    s.Finance.TrySpend(bonus,date,BudgetCategory.FrontOffice,"자동 운영 직원 계약금"))
                    s.Staff.HireCandidate(candidate,salary);
            }
            // Control capital spending and preserve operating cash. No automatic
            // relocation, stadium rebuild or large discretionary business purchase.
            float budget=Math.Max(0f,Math.Min(s.Finance.CashEok*.08f,s.Finance.CashEok-Reserve(date)*3f));
            foreach(var definition in s.Facilities.Definitions.OrderBy(d=>s.Facilities.ConditionAt(d.Kind,date)))
            {
                var kind=definition.Kind;
                if(s.Facilities.ConditionAt(kind,date)>=70f || s.Facilities.CanRenovate(kind,date)!=null) continue;
                if(s.Facilities.RenovationQuote(kind,date).CostEok<=budget && s.Facilities.TryRenovate(kind,date,out _)) return;
            }
            if(date.Month!=1 && date.Month!=12) return;
            float net=s.Finance.Reports.AsEnumerable().Reverse().Take(3).Select(r=>r.NetIncomeEok).DefaultIfEmpty(0f).Average();
            if(net<=0f) return;
            foreach(var definition in s.Facilities.Definitions.OrderBy(d=>s.Facilities.LevelAt(d.Kind,date)))
            {
                var quote=s.Facilities.Quote(definition.Kind,date);
                if(quote==null || quote.CostEok>budget || quote.ExtraMonthlyEok>net*.15f) continue;
                if(s.Facilities.TryStart(definition.Kind,date,out _,out _)) return;
            }
        }

        public void Operate(GameSession s, DateTime date, bool drafted)
        {
            if (DynastyEnding.IsComplete(s)) return;
            if (drafted) MakeDraftRoom(s, date);
            int month = date.Year * 12 + date.Month;
            if (_lastMonth == month && !drafted) return;
            _lastMonth = month;
            if (date.Month <= 3 || date.Month == 12) s.RosterManagement.AutoRenewAll(date);
            foreach (var staff in s.Staff.Members.Where(x => x.ContractYears <= 0).ToList())
                if (s.Finance.CashEok > Reserve(date)) s.Staff.Renew(staff, StaffData.RenewalSalary(staff, date.Year), 2);
            if (s.Finance.CashEok < Reserve(date) && s.Board.Current != null && s.Board.Current.RemainingSupportEok > 0f)
                s.Board.RequestSupport(s, Math.Min(s.Board.Current.RemainingSupportEok, Reserve(date) - s.Finance.CashEok));
            var proxy = Proxy(s,date);
            if (FAMarket.IsOpen(date))
            {
                foreach (var p in All(s).Where(p => p.IsForeignPlayer && p.RenewalPendingSeason > 0).ToList())
                {
                    var q = s.RosterManagement.RenewalQuote(p, proxy.Negotiation);
                    if (s.Finance.CashEok - q.CounterBonusEok >= Reserve(date) && Payroll(s) + q.CounterEok <= proxy.PayrollBudgetEok &&
                        s.RosterManagement.Renew(p, q.CounterEok, q.CounterBonusEok, proxy.Negotiation, date) == null) continue;
                    if (date.Month == 3) s.RosterManagement.DeclineForeignRenewal(p, date);
                }
                // Compete for value and positional upgrades; never guarantee a signing.
                var market = s.FreeAgents.Candidates.Where(c => c.Player != null && !c.Player.Retired)
                    .OrderByDescending(c => RivalOperations.Estimate(c.Player,proxy) - c.Asking.SalaryEok / LeagueEconomy.SalaryIndex(date.Year) * 1.8f +
                        (c.Origin == null ? 7f : 0f) + (Role(c.Player) == proxy.PriorityPosition ? 8f : 0f)).Take(10).ToList();
                int signed = 0;
                foreach (var c in market)
                {
                    if (signed >= 2 || s.Finance.CashEok < Reserve(date)) break;
                    if (RivalOperations.FAInterest(proxy,c,c.Asking.Years) <= 0f && c.Origin != null) continue;
                    if (s.FreeAgents.AutoOwnerBid(s,c,proxy.PayrollBudgetEok,proxy.Negotiation)) signed++;
                }
                for (int i = 0; i < 4; i++)
                {
                    var choice = s.ForeignMarket.Candidates
                        .Where(c => s.ForeignMarket.CanSign(c,s.Roster,ForeignPlayerMarket.ContractSeason(date),
                           s.ForeignMarket.GetNegotiatedTotalUsd(c,proxy.Negotiation),out _))
                        .OrderByDescending(c => RivalOperations.Estimate(c.Player,proxy)).FirstOrDefault();
                    if (choice == null) break;
                    float cost = ForeignPlayerMarket.UsdToEok(s.ForeignMarket.GetNegotiatedTotalUsd(choice,proxy.Negotiation));
                    if (s.Finance.CashEok - cost * .20f < Reserve(date) || Payroll(s) + cost * .80f > proxy.PayrollBudgetEok) break;
                    if (PlayerRecruitment.SignForeign(s,choice,out _) != null) break;
                }
            }
            if (date.Month <= 9)
            {
                for (int i = 0; i < 4; i++)
                {
                    var active = All(s).Where(p => Available(s,p,date)).ToList();
                    int hitGap = Math.Max(0,25-active.Count(p=>!p.IsPitcher)), armGap = Math.Max(0,22-active.Count(p=>p.IsPitcher));
                    if (RosterManagement.DomesticCount(s.Roster) >= 68 ||
                        (hitGap == 0 && armGap == 0 && (date.Month > 7 || RosterManagement.DomesticCount(s.Roster) >= 57))) break;
                    var choice = s.Tryouts.Candidates.Where(c => !c.Player.Retired && !c.Player.IsForeignPlayer && c.Player.DraftEntrySeason <= date.Year &&
                        !MilitaryRules.IsServing(c.Player,date) && !PlayerLifeEvents.IsSuspended(c.Player,date) &&
                        (s.Injuries == null || !s.Injuries.IsUnavailable(c.Player,date)) &&
                        ((hitGap == 0 && armGap == 0) || (c.Player.IsPitcher ? armGap > 0 : hitGap > 0)))
                        .Select(c => new { Candidate = c, Salary = s.Tryouts.GetNegotiatedSalary(c,proxy.Negotiation,date.Year) })
                        .Where(x => s.Finance.CashEok - x.Salary * .2f >= Reserve(date) && Payroll(s) + x.Salary <= proxy.PayrollBudgetEok)
                        .OrderByDescending(x => RivalOperations.Estimate(x.Candidate.Player,proxy) -
                            x.Salary / LeagueEconomy.SalaryIndex(date.Year) * 4f + (x.Candidate.Player.IsPitcher ? armGap : hitGap)*3f).FirstOrDefault();
                    if (choice == null || PlayerRecruitment.SignTryout(s,choice.Candidate,out _) != null) break;
                }
            }
            if (date.Month == 6 || date.Month == 11) TryTrade(s, proxy, date);
            s.RosterManagement.ReviewOwn(date);
        }

        private static void MakeDraftRoom(GameSession s, DateTime date, int requested = 0)
        {
            int needed = requested>0 ? requested : Math.Min(8, s.Draft.History.Count(p=>p.IsOwn && p.Status==DraftPickStatus.Pending));
            int excess = RosterManagement.DomesticCount(s.Roster) + needed - RosterManagement.DomesticLimit;
            if (excess <= 0) return;
            var proxy = Proxy(s,date);
            foreach (var p in s.Roster.SecondTeam.Where(p=>!p.IsForeignPlayer && !p.OverTenWar && p.Age>=26 && p.ContractYears<=1 &&
                p.DraftEntrySeason<=date.Year-2 && !MilitaryRules.IsServing(p,date) && !p.FACompensationReserved)
                .OrderBy(p=>RivalOperations.Estimate(p,proxy)).ToList())
            {
                if (excess <= 0) break;
                if (All(s).Count(x=>x!=p && x.IsPitcher==p.IsPitcher && Available(s,x,date)) < (p.IsPitcher?22:25)) continue;
                if (s.Finance.CashEok - s.RosterManagement.ReleaseCost(p,date) < Reserve(date)) continue;
                if (s.RosterManagement.Release(p,date)==null) excess--;
            }
        }
        private static void TryTrade(GameSession s, TradeClub proxy, DateTime date)
        {
            if (!TradeMarket.IsOpen(date)) return;
            foreach (var club in s.Trades.Clubs)
            {
                var incoming = RosterManagement.Players(club.Roster).Where(p=>!p.IsForeignPlayer && Role(p)==proxy.PriorityPosition &&
                    Available(s,p,date)).OrderByDescending(p=>RivalOperations.Estimate(p,proxy)).Take(2).ToList();
                var outgoing = s.Roster.SecondTeam.Where(p=>!p.IsForeignPlayer && !p.OverTenWar && Role(p)==club.PriorityPosition && Available(s,p,date) &&
                    All(s).Count(x=>x!=p && x.IsPitcher==p.IsPitcher && Available(s,x,date)) >= (p.IsPitcher?22:25))
                    .OrderByDescending(p=>RivalOperations.Estimate(p,club)).Take(2).ToList();
                foreach (var p in outgoing)
                foreach (var q in incoming)
                {
                    if (RivalOperations.Estimate(q,proxy) - RivalOperations.Estimate(p,proxy) < 3f ||
                        Payroll(s)-p.SalaryEok-p.FAAnnualOptionEok+q.SalaryEok+q.FAAnnualOptionEok > proxy.PayrollBudgetEok) continue;
                    if (s.Trades.Execute(date,club,s.Roster,new[]{p},new[]{q},proxy.Negotiation,s.Difficulty,s).Accepted) return;
                }
            }
        }
    }
}
