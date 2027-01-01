using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    [Serializable]
    public sealed class ForeignPlayerCandidate
    {
        public PlayerData Player;
        public string SourceLeague;
        public bool IsAsianQuota;
        public int AskingTotalUsd;
        public int ObservationLevel;
        public int ScoutSeed;

        public string QuotaLabel => IsAsianQuota ? "아시아" : "일반";
    }

    // Flags are temporary search choices, not stored market restrictions. Within
    // either group, checking both or neither means any; between groups use AND.
    [Flags]
    public enum ForeignSearchConditions { None = 0, Asian = 1, Regular = 2, Batter = 4, Pitcher = 8 }
    public enum OverseasRegion { NorthAmerica, LatinAmerica, EastAsia, Oceania }
    public sealed class OverseasMission
    {
        public DateTime Date;
        public OverseasRegion Region;
        public int Found;
        public float CostEok;
    }

    [Serializable]
    public sealed class ForeignPlayerMarket
    {
        public const int RegularNewContractCapUsd = 1000000;
        public const int RegularTeamCapUsd = 4000000;
        public const int RenewalIncreaseUsd = 100000;
        public const int AsianQuotaNewContractCapUsd = 200000;
        public const int PrototypeExchangeRateKrwPerUsd = 1400;

        public readonly List<ForeignPlayerCandidate> Candidates = new();
        private int _generation;
        public List<OverseasMission> Missions = new();
        public static string RegionLabel(OverseasRegion region) => region switch
        {
            OverseasRegion.NorthAmerica => "북미", OverseasRegion.LatinAmerica => "중남미",
            OverseasRegion.EastAsia => "동아시아", _ => "오세아니아"
        };
        public static float MissionCost(OverseasRegion region) => region == OverseasRegion.EastAsia ? .6f : .9f;

        private const int MarketCapacity = 40;
        public const int RefreshCandidateCount = 18;
        public const float RefreshBaseCostEok = .8f;
        public const float RefreshConditionCostEok = .4f;

        private const ForeignSearchConditions QuotaMask = ForeignSearchConditions.Asian | ForeignSearchConditions.Regular;
        private const ForeignSearchConditions RoleMask = ForeignSearchConditions.Batter | ForeignSearchConditions.Pitcher;

        private static bool? SelectedAsian(ForeignSearchConditions conditions)
        {
            var quota = conditions & QuotaMask;
            if (quota == ForeignSearchConditions.Asian) return true;
            if (quota == ForeignSearchConditions.Regular) return false;
            return null;
        }
        private static bool? SelectedPitcher(ForeignSearchConditions conditions)
        {
            var role = conditions & RoleMask;
            if (role == ForeignSearchConditions.Pitcher) return true;
            if (role == ForeignSearchConditions.Batter) return false;
            return null;
        }
        public static float RefreshCost(ForeignSearchConditions conditions) => RefreshBaseCostEok +
            (SelectedAsian(conditions).HasValue ? RefreshConditionCostEok : 0f) +
            (SelectedPitcher(conditions).HasValue ? RefreshConditionCostEok : 0f);

        public static string RefreshConditionLabel(ForeignSearchConditions conditions)
        {
            var asian = SelectedAsian(conditions);
            var pitcher = SelectedPitcher(conditions);
            return (asian.HasValue ? asian.Value ? "아시아쿼터" : "일반 외국인" : "쿼터 전체") + " / " +
                (pitcher.HasValue ? pitcher.Value ? "투수" : "타자" : "타자·투수 전체");
        }

        // Nationality controls the name pool and eligible source leagues, not ability.
        private sealed class Origin
        {
            public readonly string Nation;
            public readonly OverseasRegion Region;
            public readonly bool Asian;
            public readonly int Weight;
            public readonly string[] First, Last, Leagues;
            public Origin(string nation, OverseasRegion region, bool asian, int weight, string first, string last, string leagues)
            {
                Nation = nation; Region = region; Asian = asian; Weight = weight;
                First = first.Split('|'); Last = last.Split('|'); Leagues = leagues.Split('|');
            }
        }

        private static readonly Origin[] Origins =
        {
            new Origin("미국", OverseasRegion.NorthAmerica, false, 45,
                "Ethan|Mason|Carter|Logan|James|Cole|Luke|Dylan|Adrian|Owen|Miles|Nathan|Cody|Bryce|Derek|Wes|Aiden|Tyler|Jordan|Ryan|Noah|Caleb|Isaac|Austin|Blake|Evan|Chase|Garrett|Hunter|Cameron",
                "Miller|Brooks|Hayes|Walker|Bennett|Price|Hale|Mercer|Bishop|West|Parker|Reed|Foster|Wells|Hughes|Gray|Sullivan|Harrison|Morgan|Coleman|Mitchell|Barnes|Fletcher|Dawson|Holland|Reynolds|Warren|Grant|Snyder|Baxter", "AAA|AAA|AA|독립리그|멕시칸리그"),
            new Origin("캐나다", OverseasRegion.NorthAmerica, false, 5,
                "Liam|Owen|Evan|Nathan|Logan|Noah|Jacob|Mason|Joel|Daniel|William|Adam|Lucas|Benjamin|Samuel|Gabriel|Alex|Felix|Thomas|Dylan",
                "Wilson|Campbell|Martin|Clarke|Thompson|Brown|Roy|Gagnon|Bouchard|Tremblay|Lavoie|Anderson|Scott|Young|Fournier|MacDonald|Fraser|Murray|Russell|Baker", "AAA|AA|독립리그"),
            new Origin("도미니카공화국", OverseasRegion.LatinAmerica, false, 22,
                "Mateo|Rafael|Joaquin|Emilio|Miguel|Javier|Andres|Jose|Cristian|Daniel|Pablo|Jorge|Felix|Luis|Marco|Carlos|Victor|Manuel|Eduardo|Esteban|Angel|Pedro|Samuel|Julian|Gabriel",
                "Rivera|Castillo|Mendez|Ramirez|Cruz|Vega|Mora|Solis|Reyes|Rosario|Polanco|Paredes|Cabrera|Nunez|Morales|Soto|Guzman|Santana|De Leon|Medina|Vargas|Rojas|Valdez|Leon|Pena", "AAA|AAA|AA|중남미 윈터리그|멕시칸리그"),
            new Origin("베네수엘라", OverseasRegion.LatinAmerica, false, 17,
                "Diego|Victor|Miguel|Luis|Rafael|Andres|Carlos|Javier|Mateo|Manuel|Jose|Emilio|Gabriel|Pablo|Santiago|Alejandro|Ramon|Enrique|Hector|Adrian|David|Mauricio|Julio|Ernesto|Ruben",
                "Santos|Ramirez|Soto|Cabrera|Sanchez|Pereira|Rojas|Vargas|Montilla|Arias|Mejia|Alvarez|Mendoza|Salazar|Acosta|Silva|Herrera|Pinto|Leon|Figueroa|Castillo|Torres|Rivas|Gomez|Reyes", "AAA|AA|멕시칸리그|중남미 윈터리그"),
            new Origin("쿠바", OverseasRegion.LatinAmerica, false, 7,
                "Mateo|Rafael|Adrian|Julio|Hector|Yadier|Yuniel|Yordan|Yosiel|Rogelio|Omar|Manuel|Ramon|Emilio|Ernesto|Dario|Daniel|Alberto|Eduardo|Jorge",
                "Cruz|Despaigne|Guerra|Martinez|Diaz|Lopez|Valdes|Iglesias|Soler|Nunez|Acosta|Mesa|Ponce|Alonso|Gonzalez|Ramos|Vera|Perez|Garcia|Reyes", "AAA|AA|중남미 윈터리그|독립리그"),
            new Origin("멕시코", OverseasRegion.LatinAmerica, false, 5,
                "Santiago|Mateo|Diego|Emiliano|Luis|Carlos|Jorge|Miguel|Jose|Rafael|David|Fernando|Eduardo|Hector|Alejandro|Ricardo|Esteban|Martin|Antonio|Javier",
                "Hernandez|Garcia|Martinez|Lopez|Gonzalez|Rodriguez|Perez|Sanchez|Ramirez|Torres|Flores|Vega|Mendoza|Rios|Moreno|Navarro|Aguilar|Ortiz|Vazquez|Luna", "멕시칸리그|멕시칸리그|AAA|AA|중남미 윈터리그"),
            new Origin("푸에르토리코", OverseasRegion.LatinAmerica, false, 4,
                "Gabriel|Christian|Luis|Javier|Carlos|Jose|Miguel|Angel|Rafael|Daniel|Julian|Adrian|Victor|Ruben|Diego|Manuel|Elias|Felix|Pedro|Jorge",
                "Rivera|Santiago|Rodriguez|Torres|Ortiz|Cruz|Colon|Vazquez|Morales|Burgos|Figueroa|Ramos|Rosario|Aponte|Nieves|Maldonado|Castro|Santos|Ruiz|Diaz", "AAA|AA|중남미 윈터리그|독립리그"),
            new Origin("일본", OverseasRegion.EastAsia, true, 45,
                "Haruto|Riku|Yuto|Daiki|Kenta|Sho|Takumi|Sora|Yuki|Hiro|Ren|Ryo|Sota|Kaito|Haruki|Ryota|Shun|Taichi|Kazuki|Tatsuya|Yuma|Keita|Shota|Naoki|Hayato|Koki|Takuya|Kohei|Masato|Itsuki",
                "Nakamura|Ishikawa|Takahashi|Akiyama|Mori|Sato|Suzuki|Tanaka|Watanabe|Ito|Yamamoto|Kobayashi|Kato|Yoshida|Yamada|Sasaki|Yamaguchi|Matsumoto|Inoue|Kimura|Shimizu|Hayashi|Saito|Matsuda|Fujita|Ishii|Okada|Fukuda|Ogawa|Kaneko", "NPB|NPB 2군|NPB 2군|일본 독립리그"),
            new Origin("대만", OverseasRegion.EastAsia, true, 30,
                "Yu-Ting|Chih-Hao|Wei-Lun|Cheng-Han|Chun-Wei|Po-Yu|Tzu-Chieh|Chia-Hao|Kuan-Yu|Cheng-Yu|Hung-Yu|Yu-Hsuan|Wei-Chen|Yu-Hao|Chih-Wei|Chien-Ming|Chun-Hao|Hao-Yu|Wei-Chieh|Chia-Wei|Ting-Yu|Yen-Hao|Yu-Sheng|Chun-Ming|Jia-Hong|Hsin-Yu|Chih-Yu|Cheng-Wei|Ming-Hao|Tzu-Hao",
                "Lin|Chen|Tsai|Wang|Chang|Huang|Liu|Wu|Yang|Hsu|Chou|Kuo|Lee|Cheng|Hsieh|Lu|Hung|Liao|Ho|Lai|Su|Yeh|Chiu|Chiang|Tseng|Lo|Chung|Pan", "CPBL|CPBL|CPBL 2군|AA"),
            new Origin("호주", OverseasRegion.Oceania, true, 25,
                "Lachlan|Angus|Callum|Finn|Jack|Oliver|Noah|Liam|Hugh|Henry|Archie|Lucas|Thomas|Charlie|Isaac|Owen|Sam|Joel|Aiden|Ben|Riley|Ethan|Harry|Oscar|Leo|Jacob|Nate|Toby|Mason|Will",
                "Hughes|Fletcher|Reed|Baxter|Wilson|Anderson|Murray|Scott|Taylor|Martin|Campbell|Walker|Harris|Davis|Clarke|Wright|Roberts|Kelly|Gibson|Bennett|Wells|Parker|King|Morris|Foster|Carter|Lewis|White|McKenzie|Gray", "ABL|ABL|ABL|독립리그"),
        };

        // Keep the existing serialized integer field. New games start at a random
        // seed, while an existing save continues its stored stream (including old
        // saves that stored a small generation counter). No save schema change.
        public ForeignPlayerMarket() : this(Guid.NewGuid().GetHashCode()) { }

        public ForeignPlayerMarket(int seed)
        {
            _generation = seed;
            var rng = NextGeneration();
            var names = new HashSet<string>(StringComparer.Ordinal);
            FillQuota(rng, names, false, 12);
            FillQuota(rng, names, true, 6);
        }

        private GameRandom NextGeneration()
        {
            _generation = unchecked(_generation + 1);
            return GenerationRandom(_generation);
        }

        private static GameRandom GenerationRandom(int generation) => new GameRandom(unchecked(20270401 + generation * 113));

        public static HashSet<string> UnavailableNames(GameSession s)
        {
            var known = s.League.Clubs.SelectMany(c => RosterManagement.Players(c.Roster))
                .Concat(CareerData.KnownPlayers(s.League))
                .Concat(s.FreeAgents.Candidates.Select(c => c.Player))
                .Concat(s.Tryouts.Candidates.Select(c => c.Player))
                .Concat(s.Career.Retirements.Select(r => r.Player))
                .Concat(s.Scouting.Watchlist)
                .Concat(s.Scouting.Reports.Select(r => r.Player))
                .Concat(s.Rivals.Moves.SelectMany(m => new[] { m.Player, m.OtherPlayer }))
                .Concat(s.Newsroom.Articles.Select(a => a.Player));
            return new HashSet<string>(known.Where(p => p != null && !string.IsNullOrEmpty(p.Name)).Select(p => p.Name), StringComparer.Ordinal);
        }

        private HashSet<string> CandidateNames(ISet<string> unavailableNames)
        {
            var names = unavailableNames == null ? new HashSet<string>(StringComparer.Ordinal) :
                new HashSet<string>(unavailableNames, StringComparer.Ordinal);
            names.UnionWith(Candidates.Select(c => c.Player.Name));
            return names;
        }

        public string Dispatch(GameSession s, OverseasRegion region)
        {
            var date = s.Calendar.CurrentDate;
            if (!Enum.IsDefined(typeof(OverseasRegion), region)) return "잘못된 지역입니다.";
            if (s.Staff.GetByRole(StaffRole.ScoutingDirector) == null) return "스카우트팀장 공석입니다.";
            if (Missions.Any(m => m.Date.Year == date.Year && m.Date.Month == date.Month && m.Region == region)) return "이번 달 해당 지역 파견 완료";
            if (Candidates.Count >= MarketCapacity) return "후보 풀 최대 40명";
            float cost = MissionCost(region);
            if (!s.Finance.TrySpend(cost, date, BudgetCategory.Recruitment, "해외 스카우트 파견: " + RegionLabel(region))) return "파견비 부족";
            var rng = NextGeneration();
            bool asian = region == OverseasRegion.EastAsia || region == OverseasRegion.Oceania;
            var names = CandidateNames(UnavailableNames(s));
            int limit = Math.Min(4, MarketCapacity - Candidates.Count), pitchersLeft = (limit + 1) / 2, found = 0;
            for (int i = 0; i < limit; i++)
            {
                bool pitcher = rng.Next(limit - i) < pitchersLeft;
                var candidate = GenerateCandidate(rng, names, asian, pitcher, region, true);
                if (candidate == null) break;
                Candidates.Add(candidate);
                if (pitcher) pitchersLeft--;
                found++;
            }
            Missions.Add(new OverseasMission { Date = date, Region = region, Found = found, CostEok = cost });
            return null;
        }

        public static float UsdToEok(int usd)
        {
            return (float)(usd * (double)PrototypeExchangeRateKrwPerUsd / 100000000d);
        }

        public void Refresh(ISet<string> unavailableNames = null)
        {
            // Do not immediately regenerate the same names or duplicate an active,
            // retired or previously scouted player. Signed players are not touched.
            var names = CandidateNames(unavailableNames);
            Candidates.Clear();
            var rng = NextGeneration();
            FillQuota(rng, names, false, 12);
            FillQuota(rng, names, true, 6);
        }

        // Generate into an isolated list, then pay and replace in one step.
        // An invalid/failed search leaves cash, reports, the pool and RNG unchanged.
        public string RefreshPaid(GameSession session, ForeignSearchConditions conditions, out int found)
        {
            found = 0;
            if (session == null || session.ForeignMarket != this) return "외국인 선수 시장을 확인하세요.";
            if ((conditions & ~(QuotaMask | RoleMask)) != ForeignSearchConditions.None) return "잘못된 검색 조건입니다.";
            float cost = RefreshCost(conditions);
            float cash = session.Finance.CashEok;
            if (float.IsNaN(cash) || float.IsInfinity(cash) || cash + .0001f < cost)
                return "후보 풀 갱신에는 " + cost.ToString("0.0") + "억의 현금이 필요합니다.";

            var asian = SelectedAsian(conditions);
            var pitcher = SelectedPitcher(conditions);
            int regularTarget = !asian.HasValue ? 12 : asian.Value ? 0 : RefreshCandidateCount;
            int asianTarget = RefreshCandidateCount - regularTarget;
            var names = CandidateNames(UnavailableNames(session));
            int nextGeneration = unchecked(_generation + 1);
            var random = GenerationRandom(nextGeneration);
            var fresh = new List<ForeignPlayerCandidate>(RefreshCandidateCount);
            FillQuota(random, names, false, regularTarget, fresh, pitcher, nextGeneration);
            FillQuota(random, names, true, asianTarget, fresh, pitcher, nextGeneration);
            if (fresh.Count != RefreshCandidateCount)
                return "조건에 맞는 신규 후보 18명을 확보하지 못했습니다. 기존 후보와 현금을 유지합니다. 조건을 넓혀 다시 검색하세요.";

            if (!session.Finance.TrySpend(cost, session.Calendar.CurrentDate, BudgetCategory.Recruitment,
                "해외 후보 검색: " + RefreshConditionLabel(conditions)))
                return "후보 풀 갱신 비용이 부족합니다.";
            _generation = nextGeneration;
            Candidates.Clear();
            Candidates.AddRange(fresh);
            found = fresh.Count;
            return null;
        }

        // Targeted searches replace the owner's visible pool, but the shared
        // AI market must regain a minimum role/slot assortment on restock days.
        private int RoleCount(bool asian, bool pitcher) =>
            Candidates.Count(c => c.IsAsianQuota == asian && c.Player.IsPitcher == pitcher);

        public bool NeedsRestock() => Candidates.Count(c => !c.IsAsianQuota) < 7 ||
            Candidates.Count(c => c.IsAsianQuota) < 4 ||
            RoleCount(false, true) < 2 || RoleCount(false, false) < 2 ||
            RoleCount(true, true) < 1 || RoleCount(true, false) < 1;

        // AI restocking never changes existing candidates or their scouting reports.
        public void Restock(ISet<string> unavailableNames)
        {
            if (Candidates.Count >= MarketCapacity) return;
            var names = CandidateNames(unavailableNames);
            var rng = NextGeneration();
            int regularTarget = Math.Min(20, Candidates.Count(c => !c.IsAsianQuota) + 12);
            int asianTarget = Math.Min(10, Candidates.Count(c => c.IsAsianQuota) + 6);
            void EnsureRole(bool asian, bool pitcher, int minimum)
            {
                int count = RoleCount(asian, pitcher);
                while (count < minimum && Candidates.Count < MarketCapacity)
                {
                    var candidate = GenerateCandidate(rng, names, asian, pitcher, null, false);
                    if (candidate == null) break;
                    Candidates.Add(candidate);
                    count++;
                }
            }
            EnsureRole(false, true, 2); EnsureRole(false, false, 2);
            EnsureRole(true, true, 1); EnsureRole(true, false, 1);
            FillQuota(rng, names, false, regularTarget);
            FillQuota(rng, names, true, asianTarget);
        }

        private void FillQuota(GameRandom rng, HashSet<string> names, bool asian, int target,
            List<ForeignPlayerCandidate> destination = null, bool? forcePitcher = null, int? generation = null)
        {
            destination ??= Candidates;
            int total = destination.Count(c => c.IsAsianQuota == asian);
            int pitchers = destination.Count(c => c.IsAsianQuota == asian && c.Player.IsPitcher);
            int pitcherTarget = asian ? (target * 2 + 2) / 3 : target / 2;
            while (total < target && destination.Count < MarketCapacity)
            {
                // Keep both player types available without a fixed candidate order
                // unless the paid search explicitly restricts the type.
                int remaining = target - total;
                int pitchersNeeded = Math.Min(remaining, Math.Max(0, pitcherTarget - pitchers));
                bool pitcher = forcePitcher ?? (rng.Next(remaining) < pitchersNeeded);
                var candidate = GenerateCandidate(rng, names, asian, pitcher, null, false, generation);
                if (candidate == null) break;
                destination.Add(candidate);
                if (pitcher) pitchers++;
                total++;
            }
        }

        private ForeignPlayerCandidate GenerateCandidate(GameRandom rng, HashSet<string> names,
            bool asian, bool pitcher, OverseasRegion? region, bool observed, int? generation = null)
        {
            var choices = Origins.Where(o => o.Asian == asian && (!region.HasValue || o.Region == region.Value)).ToList();
            while (choices.Count > 0)
            {
                int roll = rng.Next(choices.Sum(o => o.Weight));
                Origin origin = choices[0];
                foreach (var item in choices)
                {
                    origin = item;
                    if (roll < item.Weight) break;
                    roll -= item.Weight;
                }
                // A randomized start and complete bounded scan guarantees progress
                // even when many names in one pool are already taken.
                int combinations = origin.First.Length * origin.Last.Length;
                int start = rng.Next(combinations);
                for (int i = 0; i < combinations; i++)
                {
                    int index = (start + i) % combinations;
                    string name = origin.First[index / origin.Last.Length] + " " + origin.Last[index % origin.Last.Length];
                    if (!names.Add(name)) continue;
                    return new ForeignPlayerCandidate
                    {
                        Player = CreateForeignPlayer(rng, name, origin.Nation, pitcher, asian, generation ?? _generation),
                        SourceLeague = origin.Leagues[rng.Next(origin.Leagues.Length)],
                        IsAsianQuota = asian,
                        AskingTotalUsd = rng.Next(asian ? (observed ? 100 : 120) : (observed ? 500 : 650), asian ? 201 : 1001) * 1000,
                        ObservationLevel = observed ? 1 : 0,
                        ScoutSeed = rng.Next(1, int.MaxValue - 10000)
                    };
                }
                choices.Remove(origin);
            }
            return null;
        }

        public void Remove(ForeignPlayerCandidate candidate)
        {
            Candidates.Remove(candidate);
        }

        public string GetScoutQualityLabel(int scoutEvaluation)
        {
            if (scoutEvaluation >= 88) return "매우 높음";
            if (scoutEvaluation >= 78) return "높음";
            if (scoutEvaluation >= 68) return "보통 이상";
            if (scoutEvaluation >= 58) return "보통";
            return "낮음";
        }

        public int GetNegotiatedTotalUsd(ForeignPlayerCandidate candidate, int negotiation)
        {
            float discount = (negotiation - 50) * 0.001f;
            if (discount < 0f) discount = 0f;
            if (discount > 0.05f) discount = 0.05f;

            int value = (int)Math.Round(candidate.AskingTotalUsd * (1f - discount) / 1000f) * 1000;
            int cap = candidate.IsAsianQuota ? AsianQuotaNewContractCapUsd : RegularNewContractCapUsd;
            if (value > cap) value = cap;
            return value;
        }

        // The market switches to next season once the December contracts expire.
        public static int ContractSeason(DateTime date) => date.Month == 12 ? date.Year + 1 : date.Year;
        public static int EokToUsd(float amount) => (int)Math.Min(int.MaxValue, Math.Max(0d,
            Math.Round(amount * 100000000d / PrototypeExchangeRateKrwPerUsd)));
        public static int ContractUsd(PlayerData p, int year)
        {
            if (p.SalaryEffectiveSeason > year)
                return EokToUsd(p.PriorSeasonSalaryEok);
            if (p.ContractYears <= 0 || p.RenewalPendingSeason > 0) return 0;
            return p.ForeignContractTotalUsd > 0 ? p.ForeignContractTotalUsd : EokToUsd(p.SalaryEok);
        }
        public static int PreviousContractUsd(PlayerData p) => p.ForeignContractTotalUsd > 0
            ? p.ForeignContractTotalUsd : EokToUsd(p.SalaryEok + Math.Max(0f, p.AnnualSigningBonusEok));
        public static int AsianRenewalLimit(PlayerData p) => (int)Math.Min(int.MaxValue, (long)PreviousContractUsd(p) + RenewalIncreaseUsd);
        public static int RenewalTotalLimitUsd(RosterData roster, PlayerData p, int year) => p.IsAsianQuota
            ? Math.Max(LimitUsd(roster, year, true), AsianRenewalLimit(p))
            : LimitUsd(roster, year, false) + RenewalIncreaseUsd * (p.ForeignRenewals + 1);
        public static bool CanRenewAsian(RosterData roster, PlayerData p, int year, float totalEok)
        {
            int totalUsd = EokToUsd(totalEok);
            return totalUsd <= AsianRenewalLimit(p) && (long)UsedUsd(roster, year, true) + totalUsd <= RenewalTotalLimitUsd(roster, p, year);
        }
        public static float AsianRenewalMaxEok(PlayerData p) =>
            (float)(Math.Floor(UsdToEok(AsianRenewalLimit(p)) * 100d + .0001d) / 100d);
        private static IEnumerable<PlayerData> ForeignPlayers(RosterData roster, bool asian) =>
            RosterManagement.Players(roster).Where(p => p.IsForeignPlayer && p.IsAsianQuota == asian && !p.Retired);
        private static int RegularAllowance(PlayerData p, int year) =>
            ContractUsd(p, year) > 0 ? RenewalIncreaseUsd * p.ForeignRenewals : 0;
        public static int UsedUsd(RosterData roster, int year, bool asian) =>
            ForeignPlayers(roster, asian).Sum(p => ContractUsd(p, year)) +
            (roster.ForeignReleasedSeason == year ? (asian ? roster.ForeignReleasedAsianUsd : roster.ForeignReleasedRegularUsd) : 0);
        public static int LimitUsd(RosterData roster, int year, bool asian)
        {
            if (asian) return Math.Max(AsianQuotaNewContractCapUsd, ForeignPlayers(roster, true)
                .Where(p => ContractUsd(p, year) > 0).Select(p => p.ForeignAsianRenewalLimitUsd).DefaultIfEmpty(0).Max());
            return RegularTeamCapUsd + ForeignPlayers(roster, false).Sum(p => RegularAllowance(p, year)) +
                (roster.ForeignReleasedSeason == year ? roster.ForeignReleasedRegularAllowanceUsd : 0);
        }
        public static void RecordRelease(RosterData roster, PlayerData p, DateTime date)
        {
            if (!p.IsForeignPlayer || p.ContractYears <= 0 || p.RenewalPendingSeason > 0) return;
            int year = ContractSeason(date);
            if (roster.ForeignReleasedSeason != year)
            {
                roster.ForeignReleasedSeason = year;
                roster.ForeignReleasedRegularUsd = roster.ForeignReleasedRegularAllowanceUsd = roster.ForeignReleasedAsianUsd = 0;
            }
            if (p.IsAsianQuota) roster.ForeignReleasedAsianUsd += ContractUsd(p, year);
            else
            {
                roster.ForeignReleasedRegularUsd += ContractUsd(p, year);
                roster.ForeignReleasedRegularAllowanceUsd += RegularAllowance(p, year);
            }
        }

        public bool CanSign(ForeignPlayerCandidate candidate, RosterData roster, out string message) =>
            CanSign(candidate, roster, LeagueEconomy.BaseYear, candidate?.AskingTotalUsd ?? 0, out message);

        public bool CanSign(ForeignPlayerCandidate candidate, RosterData roster, int year, int totalUsd, out string message)
        {
            if (candidate == null || !Candidates.Contains(candidate) || candidate.Player.Retired)
            { message = "시장에 없는 선수입니다."; return false; }
            if (candidate.IsAsianQuota)
            {
                if (roster.GetAsianQuotaCount() >= 1)
                {
                    message = "아시아쿼터는 이미 1명을 보유하고 있습니다.";
                    return false;
                }

                if (totalUsd <= 0 || totalUsd > AsianQuotaNewContractCapUsd)
                {
                    message = "아시아쿼터 신규 계약 총액 상한을 초과합니다.";
                    return false;
                }

                if (UsedUsd(roster, year, true) + totalUsd > LimitUsd(roster, year, true))
                { message = "아시아쿼터 계약비용 잔여 한도가 부족합니다."; return false; }
                message = "아시아쿼터 등록 가능";
                return true;
            }

            if (roster.GetRegularForeignCount() >= 3)
            {
                message = "일반 외국인 선수 3슬롯이 모두 차 있습니다.";
                return false;
            }

            if (candidate.Player.IsPitcher && roster.GetRegularForeignPitcherCount() >= 2)
            {
                message = "일반 외국인 투수는 최대 2명까지만 보유할 수 있습니다.";
                return false;
            }

            if (totalUsd <= 0 || totalUsd > RegularNewContractCapUsd)
            {
                message = "신규 일반 외국인 선수 계약 총액 상한을 초과합니다.";
                return false;
            }

            int excess = UsedUsd(roster, year, false) + totalUsd - LimitUsd(roster, year, false);
            message = excess > 0 ? "등록 가능 · 샐러리캡 $" + excess.ToString("N0") + " 초과 (제재금 발생)" : "일반 외국인 슬롯 등록 가능";
            return true;
        }

        public string GetVisibleSummary(ForeignPlayerCandidate candidate, int scoutEvaluation)
        {
            var p = candidate.Player;
            if (p.IsPitcher)
            {
                return "구위 " + EstimateGrade(candidate, p.Stuff, scoutEvaluation, 0) +
                       "  제구 " + EstimateGrade(candidate, p.Control, scoutEvaluation, 1) +
                       "  구속 " + EstimateGrade(candidate, p.Velocity, scoutEvaluation, 2) +
                       "  체력 " + EstimateGrade(candidate, p.Stamina, scoutEvaluation, 3);
            }

            return "컨택 " + EstimateGrade(candidate, p.Contact, scoutEvaluation, 0) +
                   "  파워 " + EstimateGrade(candidate, p.Power, scoutEvaluation, 1) +
                   "  선구 " + EstimateGrade(candidate, p.Discipline, scoutEvaluation, 2) +
                   "  운동 " + EstimateGrade(candidate, p.Athleticism, scoutEvaluation, 3);
        }

        public ScoutStarRating StarRating(ForeignPlayerCandidate candidate, int scoutEvaluation)
        {
            var p=candidate.Player;
            var values=ScoutingStars.CoreValues(p);
            int current=(int)Math.Round(values.Select((v,i)=>Estimate(candidate,v,scoutEvaluation,i)).Average());
            var potential=ScoutingStars.EstimateRating(p,scoutEvaluation,candidate.ObservationLevel,candidate.ScoutSeed).Potential;
            return new ScoutStarRating(ScoutingStars.Tier(current),potential);
        }

        public string GetDetailedReport(ForeignPlayerCandidate candidate, int scoutEvaluation)
        {
            var p = candidate.Player;
            string abilities;

            if (p.IsPitcher)
            {
                abilities =
                    "구위 " + EstimateGrade(candidate, p.Stuff, scoutEvaluation, 0) +
                    "     제구 " + EstimateGrade(candidate, p.Control, scoutEvaluation, 1) +
                    "     구속 " + EstimateGrade(candidate, p.Velocity, scoutEvaluation, 2) +
                    "     체력 " + EstimateGrade(candidate, p.Stamina, scoutEvaluation, 3) +
                    "\n구종  " + p.PitchSkillText;
            }
            else
            {
                abilities =
                    "컨택 " + EstimateGrade(candidate, p.Contact, scoutEvaluation, 0) +
                    "     파워 " + EstimateGrade(candidate, p.Power, scoutEvaluation, 1) +
                    "     선구안 " + EstimateGrade(candidate, p.Discipline, scoutEvaluation, 2) +
                    "     운동능력 " + EstimateGrade(candidate, p.Athleticism, scoutEvaluation, 3) +
                    "\n수비 적성  " + p.PositionSkillText;
            }

            return "[스카우팅 평가]\n" + abilities + "\n특수능력: " + p.SpecialSkillText + "\n\n평가 신뢰도: " +
                GetConfidence(candidate, scoutEvaluation) + "\n" + ObservationTraits(candidate, scoutEvaluation);
        }

        public string ObservationTraits(ForeignPlayerCandidate candidate, int scoutEvaluation)
        {
            var p=candidate.Player;
            return "멘탈: " + EstimateTrait(candidate, p.Mental, scoutEvaluation, 9) +
                   "\n내구성: " + EstimateTrait(candidate, p.Durability, scoutEvaluation, 10) +
                   "\n적응력: " + EstimateTrait(candidate, p.Adaptability, scoutEvaluation, 11) +
                   "\n일관성: " + EstimateTrait(candidate, p.Consistency, scoutEvaluation, 12) +
                   "\n\n※ 해외리그 성적과 환경 차이 때문에 평가가 빗나갈 수 있습니다. 추가 관찰로 오차가 감소합니다.";
        }

        public string GetConfidence(ForeignPlayerCandidate candidate, int scoutEvaluation)
        {
            int score = scoutEvaluation + candidate.ObservationLevel * 12;
            if (score >= 100) return "매우 높음";
            if (score >= 84) return "높음";
            if (score >= 68) return "보통";
            return "낮음";
        }

        private string EstimateTrait(ForeignPlayerCandidate candidate, int actual, int scoutEvaluation, int slot)
        {
            int estimate = Estimate(candidate, actual, scoutEvaluation, slot);
            if (estimate >= 82) return "매우 좋음";
            if (estimate >= 70) return "좋은 편";
            if (estimate >= 58) return "보통";
            if (estimate >= 46) return "다소 낮음";
            return "낮음";
        }

        private string EstimateGrade(ForeignPlayerCandidate candidate, int actual, int scoutEvaluation, int slot)
        {
            return candidate.Player.GetGrade(Estimate(candidate, actual, scoutEvaluation, slot));
        }

        private int Estimate(ForeignPlayerCandidate candidate, int actual, int scoutEvaluation, int slot)
        {
            int error = 13 - (scoutEvaluation - 45) / 6 - candidate.ObservationLevel * 4;
            if (error < 2) error = 2;
            if (error > 14) error = 14;

            var rng = new Random(candidate.ScoutSeed + slot * 157 + candidate.ObservationLevel * 1009);
            int estimate = actual + rng.Next(-error, error + 1);
            if (estimate < 35) estimate = 35;
            if (estimate > 97) estimate = 97;
            return estimate;
        }

        private PlayerData CreateForeignPlayer(GameRandom rng, string name, string nationality, bool pitcher, bool asian, int generation)
        {
            int min = asian ? 60 : 68;
            int max = asian ? 86 : 94;

            var p = new PlayerData
            {
                Name = name,
                Nationality = nationality,
                Age = rng.Next(asian ? 23 : 25, asian ? 34 : 35),
                Type = pitcher ? PlayerType.Pitcher : PlayerType.Batter,
                ThrowHand = rng.NextDouble() < 0.72 ? "우" : "좌",
                BatSide = rng.NextDouble() < 0.50 ? "우" : "좌",
                Mental = rng.Next(58, 92),
                Durability = rng.Next(48, 94),
                Recovery = rng.Next(50, 94),
                Professionalism = rng.Next(48, 94),
                Growth = rng.Next(asian ? 52 : 45, 91),
                Consistency = rng.Next(50, 94),
                Clutch = rng.Next(48, 92),
                Teamwork = rng.Next(50, 92),
                Adaptability = rng.Next(44, 94),
                IsForeignPlayer = true,
                IsAsianQuota = asian
            };

            string[] pitches = { "슬라이더", "커브", "체인지업", "스플리터", "커터", "투심" };
            string[] hitterPos = { "1B", "2B", "3B", "SS", "LF", "CF", "RF", "C" };

            if (pitcher)
            {
                // Preserve the 75% starter share and the existing random-stream draw.
                int roleRoll = rng.Next(20);
                p.PrimaryPosition = roleRoll % 4 != 0 ? "SP" : roleRoll == 0 ? "CP" : "RP";
                p.Stuff = rng.Next(min, max + 1);
                p.Control = rng.Next(min - 5, max);
                p.Velocity = rng.Next(min - 3, max + 1);
                p.Stamina = p.PrimaryPosition == "SP" ? rng.Next(min, max + 1) : rng.Next(min - 8, max - 1);
                p.PitchSkills.Add("포심 " + p.GetGrade(Clamp(p.Stuff + rng.Next(-3, 8))));
                int firstPitch = rng.Next(pitches.Length), secondPitch = rng.Next(pitches.Length - 1);
                if (secondPitch >= firstPitch) secondPitch++;
                p.PitchSkills.Add(pitches[firstPitch] + " " + p.GetGrade(Clamp(p.Stuff + rng.Next(-7, 7))));
                p.PitchSkills.Add(pitches[secondPitch] + " " + p.GetGrade(Clamp(p.Stuff + rng.Next(-10, 5))));
                p.PositionSkills.Add(p.PrimaryPosition + " A");
            }
            else
            {
                string pos = hitterPos[rng.Next(hitterPos.Length)];
                p.PrimaryPosition = pos;
                p.Contact = rng.Next(min, max + 1);
                p.Power = rng.Next(min - 4, max + 1);
                p.Discipline = rng.Next(min - 5, max);
                p.Athleticism = rng.Next(min - 5, max + 1);
                p.PositionSkills.Add(pos + " A");

                if (pos == "LF") p.PositionSkills.Add("RF B");
                else if (pos == "CF") p.PositionSkills.Add("RF B");
                else if (pos == "SS") p.PositionSkills.Add("2B B");
                else if (pos == "3B") p.PositionSkills.Add("1B B");
            }

            PlayerSkillRules.Assign(p);
            AppearanceRules.Ensure(p, generation);
            return p;
        }

        private static int Clamp(int value)
        {
            if (value < 35) return 35;
            if (value > 97) return 97;
            return value;
        }
    }
}
