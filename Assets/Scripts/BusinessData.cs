using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum SponsorSlot { Main, Uniform, Regional }
    public enum FanStrategy { Balanced, Core, Family, Digital }

    // Persistent fan cohorts. Counts are fractional internally to avoid rounding
    // errors during daily promotion/churn; the public count remains an integer.
    public sealed class FanCommunity
    {
        public float Core, Regular, Light, OwnerTrust = 60f;
        public int Titles, LastTitleYear, LastPlayoffYear, LastHistorySeason;
        public string LastMilestone;
        public void Reconcile(float total, float loyalty)
        {
            float sum = Core + Regular + Light;
            if (sum <= 0f)
            {
                Core = total * Math.Max(.18f, Math.Min(.45f, .15f + loyalty * .003f));
                Regular = total * .32f; Light = total - Core - Regular;
            }
            else if (Math.Abs(total - sum) > .02f)
            {
                float scale = total / sum;
                Core *= scale; Regular *= scale; Light = Math.Max(0f, total - Core - Regular);
            }
        }
        public void Change(float before, float after, float loyalty)
        {
            Reconcile(before, loyalty);
            float change = after - before;
            if (change >= 0f) Light += change;
            else
            {
                // Casual fans are more readily lost than the core.
                float weight = Core * .25f + Regular * .75f + Light * 1.4f;
                if (weight > 0f)
                {
                    Core = Math.Max(0f, Core + change * Core * .25f / weight);
                    Regular = Math.Max(0f, Regular + change * Regular * .75f / weight);
                    Light = Math.Max(0f, Light + change * Light * 1.4f / weight);
                }
            }
            Reconcile(after, loyalty);
        }
        public void Convert(float loyalty, FanStrategy policy)
        {
            float trust = OwnerTrust / 100f;
            float toRegular = Light * (.00020f + trust * .00045f + (policy == FanStrategy.Family ? .00025f : 0f));
            float toCore = Regular * (.00008f + loyalty / 100f * .00045f + (policy == FanStrategy.Core ? .00030f : 0f));
            float fromCore = Core * (.00015f + (1f - trust) * .0004f);
            float fromRegular = Regular * (.00012f + (1f - trust) * .00032f);
            Core += toCore - fromCore; Regular += toRegular - toCore + fromCore - fromRegular;
            Light += fromRegular - toRegular;
        }
    }

    public sealed class ClubBusiness
    {
        public int ClubId, Capacity, TicketPriceWon;
        public float Fans, Popularity, Loyalty;
        // AI-only operating decisions; saves prior to v61 lazily initialize them.
        public float RivalMarketingBudgetEok;
        public FanStrategy RivalFanPolicy;
        public List<SponsorContract> RivalSponsors;
        public MediaRightsContract RivalMedia;
        public ActiveCampaign RivalCampaign;
        public FanCommunity Community = new();
        public void ChangeFans(float delta)
        {
            float next = Math.Max(30000f, Math.Min(650000f, Fans + delta));
            Community.Change(Fans, next, Loyalty);
            Fans = next;
        }
        public float CoreShare => Fans <= 0f ? 0f : Math.Max(0f, Math.Min(1f, Community.Core / Fans));
        private readonly Queue<float> _results = new();
        public float RecentForm => _results.Count == 0 ? 0.5f : _results.Average();
        public void AddResult(float value)
        {
            _results.Enqueue(value);
            if (_results.Count > 10) _results.Dequeue();
        }
        public int FanCount => (int)Math.Round(Fans);
    }

    public sealed class BusinessMonth
    {
        public int Year, Month, ClubId, HomeGames, AwayGames, Attendance, SeatsOffered, Sellouts;
        public float TicketRevenueEok, MerchandiseRevenueEok, SponsorFixedEok, SponsorBonusEok;
        public float MarketingExpenseEok, CampaignExpenseEok, MatchdayExpenseEok, TravelExpenseEok;
        public float RivalMediaRevenueEok;
        public float VenuePremiumEok, VenueSkyboxEok, VenueShopEok, VenueFoodEok, VenueAdsEok, VenueMuseumEok, VenueServiceExpenseEok;
        public float VenueThemeParkEok, VenueMallEok, VenueHotelEok, VenueResortEok;
        public float VenueRevenueEok => VenuePremiumEok+VenueSkyboxEok+VenueShopEok+VenueFoodEok+VenueAdsEok+VenueMuseumEok+VenueThemeParkEok+VenueMallEok+VenueHotelEok+VenueResortEok;
        public void AddVenue(StadiumReceipt r)
        {
            VenuePremiumEok += r.Premium;
            VenueSkyboxEok += r.Skybox;
            VenueShopEok += r.Shop;
            VenueFoodEok += r.Food;
            VenueAdsEok += r.Ads;
            VenueMuseumEok += r.Museum;
            VenueThemeParkEok += r.ThemePark;
            VenueMallEok += r.Mall;
            VenueHotelEok += r.Hotel;
            VenueResortEok += r.Resort;
            VenueServiceExpenseEok += r.Service;
        }
        public int FansEnd;
        public float PopularityEnd, LoyaltyEnd;
        public float SponsorshipRevenueEok => SponsorFixedEok + SponsorBonusEok;
        public int AverageAttendance => HomeGames == 0 ? 0 : (int)Math.Round((double)Attendance / HomeGames);
        public float Occupancy => SeatsOffered == 0 ? 0 : (float)Attendance / SeatsOffered;
        public BusinessMonth Copy() => (BusinessMonth)MemberwiseClone();
        public void Add(BusinessMonth other)
        {
            HomeGames += other.HomeGames; AwayGames += other.AwayGames;
            Attendance += other.Attendance; SeatsOffered += other.SeatsOffered; Sellouts += other.Sellouts;
            TicketRevenueEok += other.TicketRevenueEok; MerchandiseRevenueEok += other.MerchandiseRevenueEok;
            SponsorFixedEok += other.SponsorFixedEok; SponsorBonusEok += other.SponsorBonusEok; RivalMediaRevenueEok += other.RivalMediaRevenueEok;
            MarketingExpenseEok += other.MarketingExpenseEok; CampaignExpenseEok += other.CampaignExpenseEok;
            MatchdayExpenseEok += other.MatchdayExpenseEok; TravelExpenseEok += other.TravelExpenseEok;
            VenuePremiumEok += other.VenuePremiumEok;
            VenueSkyboxEok += other.VenueSkyboxEok;
            VenueShopEok += other.VenueShopEok;
            VenueFoodEok += other.VenueFoodEok;
            VenueAdsEok += other.VenueAdsEok;
            VenueMuseumEok += other.VenueMuseumEok;
            VenueThemeParkEok += other.VenueThemeParkEok;
            VenueMallEok += other.VenueMallEok;
            VenueHotelEok += other.VenueHotelEok;
            VenueResortEok += other.VenueResortEok;
            VenueServiceExpenseEok += other.VenueServiceExpenseEok;
            FansEnd = other.FansEnd; PopularityEnd = other.PopularityEnd; LoyaltyEnd = other.LoyaltyEnd;
        }
    }

    public sealed class MatchBusinessRecord
    {
        public int Attendance, Capacity, AverageTicketWon;
        public float TicketRevenueEok, MerchandiseRevenueEok, SponsorBonusEok, MatchdayExpenseEok, AwayExpenseEok;
        public float VenuePremiumEok, VenueSkyboxEok, VenueShopEok, VenueFoodEok, VenueServiceExpenseEok;
        public bool SoldOut => Capacity > 0 && Attendance == Capacity;
    }

    public sealed class SponsorOffer
    {
        public SponsorSlot Slot;
        public string Brand, Strategy;
        public int Months, AttendanceThreshold;
        public float MonthlyGuaranteeEok, AttendanceBonusEok;
        public bool Negotiated;
    }

    public sealed class MediaRightsContract
    {
        public int StartYear, EndYear;
        public float MonthlyEok;
        public string Partner;
    }

    public sealed class SponsorContract
    {
        public SponsorOffer Terms;
        public DateTime Start, End;
        public bool Active(DateTime date) => date >= Start && date < End;
        public float FixedReceivedEok, BonusReceivedEok;
    }

    public sealed class MarketingCampaign
    {
        public string Name, Description;
        public float CostEok, DemandBonus, TicketMultiplier, MerchandiseMultiplier, LoyaltyBonus;
    }

    public sealed class ActiveCampaign
    {
        public MarketingCampaign Terms;
        public DateTime Start, End;
        public bool Active(DateTime date) => date >= Start && date < End;
    }

    // 경기별 수익과 기간별 발생 비용을 원 단위에서 억 원으로 환산하는 가상 구단 사업 모델.
    public sealed class BusinessData
    {
        public const float WonPerEok = 100000000f;
        public FanStrategy FanPolicy;
        public List<MediaRightsContract> MediaRights = new();
        public static string FanPolicyLabel(FanStrategy policy) => policy switch { FanStrategy.Core => "핵심 팬", FanStrategy.Family => "가족·지역", FanStrategy.Digital => "디지털·신규", _ => "균형" };
        public int[] FanSegments()
        {
            int total = Own.FanCount;
            // Do not advance cohorts when drawing the screen or forecasting.
            float sum = Own.Community.Core + Own.Community.Regular + Own.Community.Light;
            float coreShare = sum > 0 ? Own.Community.Core / sum : Clamp(.15f + Own.Loyalty * .003f, .18f, .45f);
            float regularShare = sum > 0 ? Own.Community.Regular / sum : .32f;
            int core = (int)Math.Round(total * coreShare);
            int regular = Math.Min(total - core, (int)Math.Round(total * regularShare));
            return new[] { core, regular, total - core - regular };
        }
        public readonly List<ClubBusiness> Clubs = new();
        public readonly List<SponsorContract> Contracts = new();
        public readonly List<ActiveCampaign> CampaignHistory = new();
        public DateTime Cursor { get; private set; }
        public ClubBusiness Own => Clubs[0];
        public ActiveCampaign Campaign => CampaignHistory.LastOrDefault(x => x.Active(Cursor));
        private readonly Dictionary<(int Year, int Month, int Club), BusinessMonth> _months = new();
        private readonly Dictionary<(int Year, int Month, SponsorSlot Slot), List<SponsorOffer>> _offers = new();
        private readonly LeagueSimulation _league;
        private readonly FinanceData _finance;
        private readonly StaffData _staff;
        private readonly GameRandom _rng = new GameRandom(6152027);
        public readonly MarketingCampaign[] Campaigns =
        {
            new MarketingCampaign { Name = "패밀리 위크", Description = "가족 관람 할인 / 관중 증가", CostEok = 0.65f, DemandBonus = 0.10f, TicketMultiplier = 0.90f, MerchandiseMultiplier = 1.05f, LoyaltyBonus = 0.30f },
            new MarketingCampaign { Name = "굿즈 위크", Description = "한정 상품 / 상품 매출 증가", CostEok = 0.95f, DemandBonus = 0.07f, TicketMultiplier = 1f, MerchandiseMultiplier = 1.50f, LoyaltyBonus = 0.12f },
            new MarketingCampaign { Name = "지역 팬 축제", Description = "지역 행사 / 팬 충성도 증가", CostEok = 0.80f, DemandBonus = 0.13f, TicketMultiplier = 1f, MerchandiseMultiplier = 1.10f, LoyaltyBonus = 0.48f }
        };

        public BusinessData(LeagueSimulation league, FinanceData finance, StaffData staff, DateTime start, int ownerIndex = 0)
        {
            _league = league; _finance = finance; _staff = staff; Cursor = start.Date;
            for (int i = 0; i < league.Clubs.Count; i++)
            {
                Clubs.Add(new ClubBusiness {
                    ClubId = i, Capacity = StartingClubCatalog.Get(i).StadiumSeats, TicketPriceWon = i == 0 ? 13000 : 12000 + _rng.Next(0, 5) * 1000,
                    Fans = i == 0 ? 128000 : _rng.Next(90000, 235001), Popularity = i == 0 ? 52 : _rng.Next(41, 71),
                    Loyalty = i == 0 ? 60 : _rng.Next(48, 77)
                });
            }
            // The seeded business profiles belong to their original clubs.
            // Move the selected profile to the human-owner slot without rerolling.
            if (ownerIndex != 0)
            {
                var original = Clubs[0];
                Clubs[0] = Clubs[ownerIndex];
                Clubs[ownerIndex] = original;
                Clubs[0].ClubId = 0; Clubs[ownerIndex].ClubId = ownerIndex;
            }
            foreach (var club in Clubs) club.Community.Reconcile(club.Fans, club.Loyalty);
            // 기본 계약 두 건. 지역 스폰서는 공석이므로 게임 시작 직후 직접 영입 가능.
            InitialContract(SponsorSlot.Main, "미래산업", 3.2f, 12, start);
            InitialContract(SponsorSlot.Uniform, "온빛스포츠", 1.5f, 6, start);
        }

        private void InitialContract(SponsorSlot slot, string name, float fee, int months, DateTime start)
        {
            Contracts.Add(new SponsorContract {
                Terms = new SponsorOffer { Slot = slot, Brand = name, Strategy = "기존 계약", Months = months, MonthlyGuaranteeEok = fee },
                Start = start.Date, End = start.Date.AddMonths(months)
            });
        }

        public static string SlotName(SponsorSlot slot) => slot == SponsorSlot.Main ? "메인 스폰서" : slot == SponsorSlot.Uniform ? "유니폼 스폰서" : "지역 스폰서";
        private static float Clamp(float x, float low, float high) => Math.Max(low, Math.Min(high, x));
        public SponsorContract ActiveSponsor(SponsorSlot slot, DateTime date) => Contracts.LastOrDefault(s => s.Terms.Slot == slot && s.Active(date));
        public IEnumerable<SponsorContract> ActiveSponsors(DateTime date) => Contracts.Where(s => s.Active(date));
        private ActiveCampaign CampaignAt(DateTime date) => CampaignHistory.LastOrDefault(s => s.Active(date));
        public float MonthlyMarketingBudget => _finance.MonthlyMarketingExpenseEok;

        public bool SetTicketPrice(int won)
        {
            if (won < 8000 || won > 30000 || won % 1000 != 0) return false;
            Own.TicketPriceWon = won; return true;
        }
        public bool SetMarketingBudget(float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0.5f || amount > 5f) return false;
            _finance.MonthlyMarketingExpenseEok = (float)Math.Round(amount, 1); return true;
        }

        public bool TryLaunchCampaign(MarketingCampaign terms, DateTime date, out string reason)
        {
            reason = "";
            if (date.Date != Cursor || !Campaigns.Contains(terms)) { reason = "현재 선택할 수 없는 행사입니다."; return false; }
            if (Campaign != null) { reason = "이미 진행 중인 캠페인이 있습니다."; return false; }
            // 집행 비용은 해당 월의 발생 비용으로 인식하고 월말 한 번만 현금에 반영.
            if (_finance.CashEok < Month(date.Year, date.Month, 0).CampaignExpenseEok + terms.CostEok)
            { reason = "행사 비용을 부담할 현금이 부족합니다."; return false; }
            CampaignHistory.Add(new ActiveCampaign { Terms = terms, Start = date.Date, End = date.Date.AddDays(14) });
            Month(date.Year, date.Month, 0).CampaignExpenseEok += terms.CostEok;
            return true;
        }

        public bool TryPublicReaction(DateTime date, float costEok, float popularity, float loyalty, float fans, out string reason)
        {
            reason = "";
            if (date.Date != Cursor.Date || float.IsNaN(costEok) || float.IsInfinity(costEok) || costEok < 0f) { reason = "현재 일정의 홍보 대응만 가능합니다."; return false; }
            var month = Month(date.Year, date.Month, 0);
            if (costEok > 0f && _finance.CashEok + .0001f < month.CampaignExpenseEok + costEok) { reason = "홍보·행사비를 부담할 현금이 부족합니다."; return false; }
            month.CampaignExpenseEok += costEok;
            Own.Popularity = Clamp(Own.Popularity + popularity, 10f, 100f);
            Own.Loyalty = Clamp(Own.Loyalty + loyalty, 10f, 100f);
            Own.ChangeFans(fans);
            Own.Community.OwnerTrust = Clamp(Own.Community.OwnerTrust + loyalty * .8f + popularity * .2f, 10f, 100f);
            Snapshot(month, Own);
            return true;
        }
        public void ApplyPlayerPublicEvent(int clubId, DateTime date, float popularity, float loyalty)
        {
            if (clubId < 0 || clubId >= Clubs.Count) return;
            var club=Clubs[clubId];
            club.Popularity=Clamp(club.Popularity+popularity,10f,100f);
            club.Loyalty=Clamp(club.Loyalty+loyalty,10f,100f);
            club.Community.OwnerTrust=Clamp(club.Community.OwnerTrust+loyalty*.6f,10f,100f);
            Snapshot(Month(date.Year,date.Month,clubId),club);
        }
        public void FranchiseDeparture(int clubId, DateTime date, int level)
        {
            if (clubId < 0 || clubId >= Clubs.Count || level <= 0) return;
            var club = Clubs[clubId];
            club.Popularity = Clamp(club.Popularity - 1.5f * level,10f,100f);
            club.Loyalty = Clamp(club.Loyalty - 2.5f * level,10f,100f);
            club.ChangeFans(-1800f * level);
            club.Community.OwnerTrust = Clamp(club.Community.OwnerTrust - 3f * level, 10f, 100f);
            club.Community.LastMilestone = date.Year + "년 프랜차이즈 스타 이탈";
            Snapshot(Month(date.Year,date.Month,clubId),club);
        }
        // Only award historical events once in the season's awards phase.
        // Old saves seed the counters from history, without receiving retroactive bonuses.
        public void RecordSeasonHistory(LeagueSeason season, DateTime date, bool backfill = false)
        {
            if (season?.Postseason?.Complete != true) return;
            var seeds = season.Postseason.Seeds;
            foreach (var club in Clubs)
            {
                var c = club.Community;
                if (c.LastHistorySeason >= season.Year) continue;
                c.LastHistorySeason = season.Year;
                bool champion = season.Postseason.Champion.Id == club.ClubId;
                bool playoff = seeds.Any(t => t.Id == club.ClubId);
                float gain = 0f, fans = 0f;
                string milestone = null;
                if (champion)
                {
                    int drought = c.LastTitleYear == 0 ? 0 : season.Year - c.LastTitleYear;
                    gain = c.Titles == 0 ? 8f : 4f + Math.Min(4f, Math.Max(0, drought - 5) * .2f);
                    fans = c.Titles == 0 ? 16000f : 9000f;
                    milestone = c.Titles == 0 ? "첫 한국시리즈 우승" : drought >= 10 ? drought + "년 만의 한국시리즈 우승" : "한국시리즈 우승";
                    c.Titles++; c.LastTitleYear = season.Year;
                }
                else if (playoff && ((c.LastPlayoffYear == 0 && season.Year >= LeagueEconomy.BaseYear + 9) ||
                    (c.LastPlayoffYear > 0 && season.Year - c.LastPlayoffYear >= 10)))
                {
                    gain = 3f; fans = 5000f; milestone = "오랜 기다림 끝 포스트시즌 진출";
                }
                if (playoff) c.LastPlayoffYear = season.Year;
                int age=season.Year-LeagueEconomy.BaseYear+1;
                if(!backfill && (age==25||age==50||age==100))
                {
                    gain+=age==25?2f:age==50?3f:4f; fans+=age==25?3000f:age==50?5000f:7000f;
                    string anniversary="구단 창단 "+age+"주년";
                    milestone=milestone==null?anniversary:milestone+" / "+anniversary;
                    if(club.ClubId==0)_finance.DifficultySession?.Newsroom?.Publish(date,NewsCategory.Club,anniversary,"구단의 역사와 팬들의 성원을 기념합니다.",0,true);
                }
                if (backfill || milestone == null) continue;
                club.Loyalty = Clamp(club.Loyalty + gain, 10f, 100f);
                club.Popularity = Clamp(club.Popularity + gain * 1.5f, 10f, 100f);
                club.ChangeFans(fans);
                c.OwnerTrust = Clamp(c.OwnerTrust + gain * .35f, 10f, 100f);
                c.LastMilestone = season.Year + "년 " + milestone;
                Snapshot(Month(date.Year, date.Month, club.ClubId), club);
            }
        }
        public void RecordFranchiseHonor(int clubId, DateTime date, string description, float loyalty)
        {
            if (clubId < 0 || clubId >= Clubs.Count) return;
            ApplyPlayerPublicEvent(clubId, date, loyalty * .5f, loyalty);
            Clubs[clubId].Community.LastMilestone = date.Year + "년 " + description;
        }
        public void InitializeLegacyCommunity()
        {
            foreach (var club in Clubs)
            {
                club.Community = new FanCommunity { OwnerTrust = club.Loyalty };
                club.Community.Reconcile(club.Fans, club.Loyalty);
            }
            foreach (var season in _league.Seasons)
                if (season.Awards != null) RecordSeasonHistory(season, Cursor, true);
        }
        public IReadOnlyList<SponsorOffer> GetOffers(SponsorSlot slot, DateTime date)
        {
            var key = (date.Year, date.Month, slot);
            if (_offers.TryGetValue(key, out var list)) return list;
            float baseline = (slot == SponsorSlot.Main ? 3.4f : slot == SponsorSlot.Uniform ? 1.8f : 0.85f) * LeagueEconomy.RevenueIndex(date.Year);
            float negotiation = _staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50;
            float brand = Clamp(0.62f + Own.Popularity * 0.006f + Own.Loyalty * 0.003f + (Own.Community.OwnerTrust - 60f) * .001f +
                (Own.FanCount - 128000) / 650000f + (negotiation - 50f) * 0.003f + (Own.RecentForm - 0.5f) * 0.18f, 0.6f, 2.0f);
            string[][] brands = { new[] { "한울금융", "라온모빌리티", "누리테크" }, new[] { "파인스포츠", "블루웨이브", "에버핏" }, new[] { "우리동네상회", "해온식품", "도시문화재단" } };
            string[] names = brands[(int)slot];
            int threshold = (int)Math.Round(Own.Capacity * 0.68f / 1000f) * 1000;
            list = new List<SponsorOffer> {
                new SponsorOffer { Slot = slot, Brand = names[0], Strategy = "안정형", Months = 24, MonthlyGuaranteeEok = Round(baseline * brand * 0.92f) },
                new SponsorOffer { Slot = slot, Brand = names[1], Strategy = "단기 고정형", Months = 12, MonthlyGuaranteeEok = Round(baseline * brand * 1.04f) },
                new SponsorOffer { Slot = slot, Brand = names[2], Strategy = "성과형", Months = 12, MonthlyGuaranteeEok = Round(baseline * brand * 0.72f),
                    AttendanceThreshold = threshold, AttendanceBonusEok = Round(baseline * brand * 0.10f) }
            };
            _offers[key] = list; return list;
        }
        private static float Round(float v) => (float)Math.Round(v, 2);

        public string NegotiateSponsor(SponsorOffer offer, DateTime date, float ownerBonus = 0f)
        {
            if (offer == null || date.Date != Cursor || !GetOffers(offer.Slot,date).Contains(offer) || ActiveSponsor(offer.Slot,date) != null)
                return "현재 협상 가능한 제안이 아닙니다.";
            if (offer.Negotiated) return "이미 협상한 제안입니다.";
            offer.Negotiated = true;
            int skill = _staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 40;
            float leverage = (skill - 50) * .0015f + (Own.Popularity - 50) * .001f + Clamp(ownerBonus, -.02f, .07f);
            if (leverage < .025f) return "기업이 증액을 거절했습니다. 기존 조건은 유지됩니다.";
            offer.MonthlyGuaranteeEok = Round(offer.MonthlyGuaranteeEok * (1f + Clamp(leverage,.025f,.12f)));
            return null;
        }

        public float LocalMediaMonthly(int year) => MediaRights.Where(c => c.StartYear <= year && c.EndYear >= year).Sum(c => c.MonthlyEok);
        public float MediaOffer(bool longTerm, float ownerBonus = 0f) => Round(Clamp(.35f + Own.Popularity*.012f + Own.FanCount/500000f +
            ((_staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50)-50)*.008f,.25f,2.5f) * (longTerm ? .90f : 1.08f) * (1f + Clamp(ownerBonus, -.02f, .07f)) * LeagueEconomy.RevenueIndex(Cursor.Year));
        public string SignMedia(bool longTerm, DateTime date, float ownerBonus = 0f)
        {
            if(date.Date != Cursor) return "현재 날짜에만 계약할 수 있습니다.";
            int start=date.Year+1;
            int end=start+(longTerm?2:0);
            if(MediaRights.Any(c=>c.StartYear<=end && c.EndYear>=start)) return "해당 시즌에 이미 계약이 있습니다.";
            MediaRights.Add(new MediaRightsContract { StartYear=start, EndYear=end, MonthlyEok=MediaOffer(longTerm, ownerBonus), Partner=longTerm?"지역 스포츠 네트워크":"디지털 스포츠 채널" });
            return null;
        }

        public bool TrySign(SponsorOffer offer, DateTime date, out string reason)
        {
            reason = "";
            if (offer == null || date.Date != Cursor || !GetOffers(offer.Slot, date).Contains(offer))
            { reason = "현재 유효한 계약 제안이 아닙니다."; return false; }
            if (ActiveSponsor(offer.Slot, date) != null)
            { reason = "기존 계약이 끝난 후 새 계약을 체결할 수 있습니다."; return false; }
            Contracts.Add(new SponsorContract { Terms = offer, Start = date.Date, End = date.Date.AddMonths(offer.Months) });
            return true;
        }

        private BusinessMonth Month(int year, int month, int club)
        {
            var key = (year, month, club);
            if (!_months.TryGetValue(key, out var entry))
            {
                entry = new BusinessMonth { Year = year, Month = month, ClubId = club };
                _months.Add(key, entry); Snapshot(entry, Clubs[club]);
            }
            return entry;
        }

        public BusinessMonth ActualMonth(int year, int month, int club = 0)
            => _months.TryGetValue((year, month, club), out var entry) ? entry.Copy() : new BusinessMonth { Year = year, Month = month, ClubId = club };

        public BusinessMonth YearTotals(int year, int club = 0)
        {
            var total = new BusinessMonth { Year = year, ClubId = club };
            for (int month = 1; month <= 12; month++)
                if (_months.TryGetValue((year,month,club),out var entry)) total.Add(entry);
            return total;
        }

        private static void Snapshot(BusinessMonth month, ClubBusiness club)
        {
            month.FansEnd = club.FanCount; month.PopularityEnd = club.Popularity; month.LoyaltyEnd = club.Loyalty;
        }
        private float BaseMerchandise(ClubBusiness club) => (0.55f + club.FanCount / 250000f + club.Loyalty * 0.004f)
            * PlayerPopularity.MerchandiseMultiplier(_league.Clubs[club.ClubId].Roster)
            * TeamCulture.FranchiseMerchandise(_league.Clubs[club.ClubId].Roster, Cursor)
            * PlayerSkillRules.BoxOfficeMerchandise(_league.Clubs[club.ClubId].Roster, Cursor);

        private float MarketingBudget(ClubBusiness club) => club.ClubId == 0 ? MonthlyMarketingBudget :
            club.RivalMarketingBudgetEok > 0f ? club.RivalMarketingBudgetEok : 1.8f;
        private FanStrategy PolicyFor(ClubBusiness club) => club.ClubId == 0 ? FanPolicy : club.RivalFanPolicy;
        private ActiveCampaign CampaignFor(ClubBusiness club, DateTime date) => club.ClubId == 0 ? CampaignAt(date) :
            club.RivalCampaign?.Active(date) == true ? club.RivalCampaign : null;
        private IEnumerable<SponsorContract> SponsorsFor(ClubBusiness club, DateTime date) => club.ClubId == 0 ?
            ActiveSponsors(date) : ((IEnumerable<SponsorContract>)club.RivalSponsors ?? Enumerable.Empty<SponsorContract>()).Where(s => s.Active(date));

        // Real estate, merchandise and tickets use the same receipts as the owner.
        // Sponsor rates are fixed for the signed term and are based on audience, not cash needs.
        private void EnsureRivalCommercialContracts(ClubBusiness club, DateTime day)
        {
            var rival = _league.Clubs[club.ClubId].Rival;
            club.RivalSponsors ??= new List<SponsorContract>();
            club.RivalSponsors.RemoveAll(c => c.End <= day);
            float index = LeagueEconomy.RevenueIndex(day.Year);
            float brand = Clamp(.75f + club.Popularity * .005f + club.Loyalty * .003f +
                (club.FanCount - 128000) / 800000f + (rival.Negotiation - 50) * .003f, .65f, 1.65f);
            for (int i = 0; i < 3; i++)
            {
                var slot = (SponsorSlot)i;
                if (club.RivalSponsors.Any(c => c.Terms.Slot == slot)) continue;
                bool performance = rival.RecoveryDebtEok <= 0f && club.Popularity >= 65f && club.RecentForm >= .55f;
                float baseline = i == 0 ? 3.4f : i == 1 ? 1.8f : .85f;
                club.RivalSponsors.Add(new SponsorContract {
                    Terms = new SponsorOffer { Slot = slot, Brand = new[] {"한울금융","파인스포츠","지역상공회"}[i],
                        Strategy = performance ? "성과형" : "안정형", Months = 12,
                        MonthlyGuaranteeEok = Round(baseline * index * brand * (performance ? .85f : 1f)),
                        AttendanceThreshold = (int)(club.Capacity * .70f),
                        AttendanceBonusEok = performance ? Round(baseline * index * brand * .035f) : 0f },
                    Start = day, End = day.AddMonths(12)
                });
            }
            if (club.RivalMedia == null || club.RivalMedia.EndYear < day.Year)
                club.RivalMedia = new MediaRightsContract { StartYear = day.Year, EndYear = day.Year,
                    Partner = "리그 공동 중계 및 지역 미디어",
                    MonthlyEok = Round((6.5f + .50f + club.Popularity * .012f + club.FanCount / 1000000f) * index) };
        }

        public void PlanRivalBusiness(LeagueClub team, DateTime date, bool tight, float annualOperatingSurplus)
        {
            var club = Clubs[team.Id];
            if (club.ClubId == 0) return;
            var previous = ActualMonth(date.AddMonths(-1).Year, date.AddMonths(-1).Month, team.Id);
            var lastSeason = date.Month == 1 || previous.HomeGames == 0 ? YearTotals(date.Year - 1, team.Id) : previous;
            float reference = 13000f * LeagueEconomy.RevenueIndex(date.Year);
            // Index ticket prices to inflation with demand-based discounts/premiums.
            float ratio = lastSeason.HomeGames == 0 ? 1f : Clamp(.87f + lastSeason.Occupancy * .28f, .88f, 1.15f);
            club.TicketPriceWon = Math.Max(1000, (int)Math.Round(reference * ratio / 100f) * 100);
            float costIndex = LeagueEconomy.CostIndex(date.Year);
            // Marketing strength is in base-year money; cash expense is indexed when incurred.
            club.RivalMarketingBudgetEok = tight ? .9f : Clamp(1.8f + Math.Max(0f, annualOperatingSurplus / costIndex) * .018f, 1.8f, 5.5f);
            club.RivalFanPolicy = tight ? FanStrategy.Core : club.Loyalty >= 65f ? FanStrategy.Digital :
                club.FanCount < 160000 ? FanStrategy.Family : FanStrategy.Core;
            EnsureRivalCommercialContracts(club, date);
            // At most one paid, month-long campaign at a time; regular-season and opening events only.
            if (!tight && date.Month >= 3 && date.Month <= 9 && (date.Month + team.Id) % 3 == 0 &&
                CampaignFor(club, date) == null && annualOperatingSurplus > 18f * costIndex)
            {
                var terms = Campaigns[(date.Month + team.Id) % Campaigns.Length];
                if (team.Rival.CashEok > 90f * costIndex + terms.CostEok * costIndex)
                {
                    club.RivalCampaign = new ActiveCampaign { Terms = terms, Start = date, End = date.AddMonths(1) };
                    Month(date.Year, date.Month, club.ClubId).CampaignExpenseEok += terms.CostEok * costIndex;
                }
            }
        }

        public void AdvanceTo(DateTime until)
        {
            until = until.Date;
            while (Cursor < until)
            {
                DateTime day = Cursor;
                int days = DateTime.DaysInMonth(day.Year, day.Month);
                foreach (var club in Clubs)
                {
                    var entry = Month(day.Year, day.Month, club.ClubId);
                    if(club.ClubId==0 && _finance.Facilities?.Venues.Any(v=>v.Finish==day)==true)
                    {
                        var venue=_finance.Facilities.VenueAt(day);
                        club.ChangeFans(club.Fans * (venue.Relocation ? -.25f : .08f));
                        club.Loyalty=Clamp(club.Loyalty+(venue.Relocation?-25f:5f),10,100);
                        club.Community.OwnerTrust=Clamp(club.Community.OwnerTrust + (venue.Relocation ? -18f : 3f),10,100);
                        club.Community.LastMilestone = day.Year + (venue.Relocation ? "년 연고지 이전" : "년 신구장 개장");
                    }
                    if (club.ClubId != 0 && (club.RivalSponsors == null || day.Day == 1 || club.RivalSponsors.Any(c => c.End <= day)))
                        EnsureRivalCommercialContracts(club, day);
                    float budget = MarketingBudget(club);
                    var campaign = CampaignFor(club, day);
                    entry.MarketingExpenseEok += budget * (club.ClubId == 0 ? 1f : LeagueEconomy.CostIndex(day.Year)) / days;
                    entry.MerchandiseRevenueEok += BaseMerchandise(club) * LeagueEconomy.RevenueIndex(day.Year) / days;
                    entry.TravelExpenseEok += 0.22f * LeagueEconomy.CostIndex(day.Year) / days;
                    foreach (var contract in SponsorsFor(club, day))
                    {
                        float payment = contract.Terms.MonthlyGuaranteeEok / days;
                        entry.SponsorFixedEok += payment; contract.FixedReceivedEok += payment;
                    }
                    if (club.ClubId != 0 && club.RivalMedia != null)
                        entry.RivalMediaRevenueEok += club.RivalMedia.MonthlyEok / days;
                    // Every club must continuously retain its audience, even at the cap.
                    // Apply all gains and natural churn together, once per cursor day.
                    float museum=0f,communityLoyalty=0f,communityFans=0f;
                    var venues=_finance.Facilities?.StadiumBusiness;
                    if(venues?.HasPortfolio(club.ClubId)==true)
                    {
                        var e=venues.Effects(day,club.ClubId,_finance.Facilities.ConditionAt(FacilityKind.Stadium,day,club.ClubId));
                        int memorials=e.Museum>0f?venues.MemorialCount(club.ClubId):0;
                        entry.AddVenue(StadiumBusinessData.DailyReceipts(e,club,day,memorials));
                        museum=e.Museum*(1f+Math.Min(6,memorials)*.05f);
                        var support=_finance.Facilities.SupportAt(day,club.ClubId);
                        communityLoyalty=support.CommunityLoyalty;
                        communityFans=support.CommunityFans+Math.Min(75f,15f*e.ThemePark+5f*e.Mall+4f*e.Resort);
                        if(venues.MuseumOpenedOn(day,club.ClubId))
                        {
                            RecordFranchiseHonor(club.ClubId,day,"구단 역사관 개관",2f);
                            if(club.ClubId==0)_finance.DifficultySession?.Newsroom?.Publish(day,NewsCategory.Club,"구단 역사관 개관","구단의 역사와 레전드의 발자취를 기념하는 역사관이 문을 열었습니다.",0,true);
                        }
                    }
                    AdvanceFanBase(club, day, budget, campaign != null,museum,communityLoyalty,communityFans);
                    Snapshot(entry, club);
                }
                Cursor = Cursor.AddDays(1);
            }
        }

        private void AdvanceFanBase(ClubBusiness club, DateTime day, float budget, bool campaign,float museum,float communityLoyalty,float communityFans)
        {
            float pressure=club.ClubId==0?DifficultyRules.FanRetentionPressure(_finance.DifficultySession?.Difficulty):1f;
            float quietSeason=day.Month<=2||day.Month>=11?1.12f:1f;
            float loyaltyFraction=Clamp(club.Loyalty/100f,0f,1f);

            // Attention fades; a bigger brand needs more ongoing engagement. A
            // loyal core is harder to lose, while the 30k regional floor remains.
            float popularityLoss=(.015f+.0011f*Math.Max(0f,club.Popularity-40f))*pressure*quietSeason;
            club.Community.Reconcile(club.Fans, club.Loyalty);
            float tradition = Math.Min(12f, club.Community.Titles * 1.2f);
            float loyaltyLoss=(.004f+.00030f*Math.Max(0f,club.Loyalty-35f-tradition))*pressure;
            float fanLoss=Math.Max(0f,club.Fans-30000f)*(.00026f+.00020f*(1f-loyaltyFraction))*
                (1f-.30f*club.CoreShare)*pressure*quietSeason;

            float effect=(float)Math.Sqrt(Math.Max(0f,budget))-1.20f;
            float popularityGain=effect*.055f+(campaign ? .025f : 0f);
            float loyaltyGain=communityLoyalty+museum*.0035f+effect*.012f+(campaign ? .014f : 0f)+PlayerSkillRules.FranchiseLoyalty(_league.Clubs[club.ClubId].Roster,day)*.5f;
            float trustTarget = 53f + (club.CoreShare - .3f) * 12f + Clamp(effect * 8f, -8f, 8f);
            club.Community.OwnerTrust = Clamp(club.Community.OwnerTrust + (trustTarget-club.Community.OwnerTrust)*.001f,10f,100f);
            float fanGain=communityFans+effect*130f+(campaign?55f:0f);
            if (club.ClubId == 0 || club.RivalMarketingBudgetEok > 0f)
            {
                var policy = PolicyFor(club);
                float strength=(float)Math.Sqrt(Math.Max(0f,budget)/1.8f);
                if(policy==FanStrategy.Core)loyaltyGain+=.012f*strength;
                if(policy==FanStrategy.Family)fanGain+=65f*strength;
                if(policy==FanStrategy.Digital){popularityGain+=.055f*strength;fanGain+=85f*strength;}
            }
            club.Popularity=Clamp(club.Popularity+popularityGain-popularityLoss,10f,100f);
            loyaltyGain *= Clamp((110f-club.Loyalty)/65f,.15f,1.25f);
            club.Loyalty=Clamp(club.Loyalty+loyaltyGain-loyaltyLoss,10f,100f);
            club.ChangeFans(fanGain-fanLoss);
            club.Community.Convert(club.Loyalty, PolicyFor(club));
        }

        private MatchBusinessRecord EstimateMatch(BallGame game, float noise)
        {
            var home = Clubs[game.Home.Id]; var away = Clubs[game.Away.Id];
            int capacity = home.ClubId == 0 ? _finance.Facilities?.StadiumCapacityAt(game.Date) ?? home.Capacity :
                _finance.Facilities?.RivalStadiumCapacity(home.ClubId, home.Capacity, game.Date) ?? home.Capacity;
            var campaign = CampaignFor(home, game.Date);
            float budget = MarketingBudget(home);
            int price = (int)Math.Round(home.TicketPriceWon * (campaign?.Terms.TicketMultiplier ?? 1f));
            bool weekend = game.Date.DayOfWeek == DayOfWeek.Saturday || game.Date.DayOfWeek == DayOfWeek.Sunday;
            float postseason = game.PostseasonStage == 3 ? 0.38f : game.PostseasonStage != -1 ? 0.24f : 0f;
            float demand = 0.155f + home.Popularity * 0.0031f + home.Loyalty * 0.0026f + home.FanCount / 2200000f
                + (home.RecentForm - 0.5f) * (0.26f - home.Loyalty * .0016f) + (away.Popularity - 50f) * 0.0015f
                + (weekend ? 0.125f : 0f) + postseason + (game.Date.Month == 3 ? 0.07f : 0f)
                + ((float)Math.Sqrt(budget) - 1.2f) * 0.045f + (campaign?.Terms.DemandBonus ?? 0f) + noise;
            var policy = PolicyFor(home);
            if (policy == FanStrategy.Core) demand += .025f;
            if (policy == FanStrategy.Family && weekend) demand += .055f;
            if (policy == FanStrategy.Digital) demand += .015f;
            demand += RivalryData.DemandBonus(_league,home.ClubId,away.ClubId,game.Date);
            demand += PlayerPopularity.AttendanceBonus(game.Home.Roster) + .4f * PlayerPopularity.AttendanceBonus(game.Away.Roster);
            demand += PlayerSkillRules.BoxOfficeAttendance(game.Home.Roster, game.Date) + .4f * PlayerSkillRules.BoxOfficeAttendance(game.Away.Roster, game.Date);
            float referencePrice = 13000f * LeagueEconomy.RevenueIndex(game.Date.Year);
            float elasticity = price > referencePrice ? 1.15f : 0.65f;
            demand *= (float)Math.Pow(referencePrice / Math.Max(1, price), elasticity);
            float condition = _finance.Facilities?.ConditionAt(FacilityKind.Stadium, game.Date, home.ClubId) ?? 100f;
            float stadium = _finance.Facilities?.EffectiveLevelBonus(FacilityKind.Stadium, game.Date, home.ClubId) ?? 0f;
            // Fixed market reference, not the expanded seat count. New seats only
            // convert previously unmet demand into paying attendance.
            var e=_finance.Facilities?.StadiumBusiness.Effects(game.Date,home.ClubId,condition)??default;
            demand = (demand+e.Comfort*.012f) * (.88f + condition * .0012f);
            int fans = game.Forfeit ? 0 : AttendanceFromDemand(capacity, demand);
            float merch = fans * (1450f + home.Loyalty * 11f) * (1f + stadium * .02f) * (1f + (home.CoreShare - .30f) * .12f) * (campaign?.Terms.MerchandiseMultiplier ?? 1f) / WonPerEok;
            merch *= PlayerPopularity.MerchandiseMultiplier(game.Home.Roster) * TeamCulture.FranchiseMerchandise(game.Home.Roster, game.Date) * PlayerSkillRules.BoxOfficeMerchandise(game.Home.Roster, game.Date);
            if (policy == FanStrategy.Core) merch *= 1.08f;
            var extra=StadiumBusinessData.MatchReceipts(e,home,fans,capacity,game.Date.Year);
            return new MatchBusinessRecord {
                VenuePremiumEok=extra.Premium, VenueSkyboxEok=extra.Skybox, VenueShopEok=extra.Shop, VenueFoodEok=extra.Food, VenueServiceExpenseEok=extra.Service,
                Attendance = fans, Capacity = capacity, AverageTicketWon = price,
                TicketRevenueEok = fans * (float)price / WonPerEok, MerchandiseRevenueEok = merch * LeagueEconomy.RevenueIndex(game.Date.Year),
                MatchdayExpenseEok = (game.Forfeit ? 0.06f : 0.10f + fans * 850f / WonPerEok) * LeagueEconomy.CostIndex(game.Date.Year),
                AwayExpenseEok = 0.11f * LeagueEconomy.CostIndex(game.Date.Year)
            };
        }

        public static int AttendanceFromDemand(int capacity, float demand)
            => Math.Min(Math.Max(0, capacity), (int)Math.Round(24000f * Clamp(demand, .06f, 3f)));
        private static void ApplyHome(BusinessMonth month, MatchBusinessRecord record)
        {
            month.HomeGames++; month.Attendance += record.Attendance; month.SeatsOffered += record.Capacity;
            if (record.SoldOut) month.Sellouts++;
            month.TicketRevenueEok += record.TicketRevenueEok; month.MerchandiseRevenueEok += record.MerchandiseRevenueEok;
            month.VenuePremiumEok+=record.VenuePremiumEok; month.VenueSkyboxEok+=record.VenueSkyboxEok; month.VenueShopEok+=record.VenueShopEok; month.VenueFoodEok+=record.VenueFoodEok; month.VenueServiceExpenseEok+=record.VenueServiceExpenseEok;
            month.MatchdayExpenseEok += record.MatchdayExpenseEok; month.SponsorBonusEok += record.SponsorBonusEok;
        }

        public void RecordGame(BallGame game)
        {
            if (game.Business != null) return;
            AdvanceTo(game.Date);
            var home = Clubs[game.Home.Id]; var away = Clubs[game.Away.Id];
            var record = EstimateMatch(game, (float)(_rng.NextDouble() * 0.10 - 0.05));
            if (!game.Forfeit)
                foreach (var contract in SponsorsFor(home, game.Date))
                    if (contract.Terms.AttendanceBonusEok > 0 && record.Attendance >= contract.Terms.AttendanceThreshold)
                    {
                        record.SponsorBonusEok += contract.Terms.AttendanceBonusEok;
                        contract.BonusReceivedEok += contract.Terms.AttendanceBonusEok;
                    }
            game.Business = record;
            var hm = Month(game.Date.Year, game.Date.Month, home.ClubId); var am = Month(game.Date.Year, game.Date.Month, away.ClubId);
            ApplyHome(hm, record); am.AwayGames++; am.TravelExpenseEok += record.AwayExpenseEok;
            int outcome = Math.Sign(game.HomeRuns - game.AwayRuns);
            ApplyResult(home, outcome, game, true, record);
            ApplyResult(away, -outcome, game, false, record);
            Snapshot(hm, home); Snapshot(am, away);
        }

        private void ApplyResult(ClubBusiness club, int outcome, BallGame game, bool home, MatchBusinessRecord record)
        {
            club.AddResult(outcome > 0 ? 1f : outcome < 0 ? 0f : 0.5f);
            float intensity = game.PostseasonStage == 3 ? 2.1f : game.PostseasonStage != -1 ? 1.5f : 1f;
            float performance = outcome > 0 ? 0.26f : outcome < 0 ? -0.22f : 0.01f;
            float satisfaction = home && !game.Forfeit ? Clamp((13000f - record.AverageTicketWon / LeagueEconomy.RevenueIndex(game.Date.Year)) / 22000f, -0.60f, 0.25f) : 0f;
            float promotion = home && club.ClubId == 0 && !game.Forfeit ? CampaignAt(game.Date)?.Terms.LoyaltyBonus ?? 0f : 0f;
            if (game.Forfeit) performance -= 0.35f;
            club.Popularity = Clamp(club.Popularity + performance * intensity, 10, 100);
            float matchLoyalty = performance * intensity * .12f;
            if (matchLoyalty < 0f) matchLoyalty *= 1f - club.Loyalty * .007f;
            float venueSatisfaction = home && !game.Forfeit
                ? ((_finance.Facilities?.ConditionAt(FacilityKind.Stadium, game.Date, club.ClubId) ?? 100f) - 85f) / 150f : 0f;
            float comfort=home&&!game.Forfeit&&_finance.Facilities!=null
                ? _finance.Facilities.StadiumBusiness.LevelAt(StadiumAmenityKind.Comfort,game.Date,club.ClubId)*
                    (_finance.Facilities.ConditionAt(FacilityKind.Stadium,game.Date,club.ClubId)/100f) : 0f;
            venueSatisfaction+=comfort*.06f;
            club.Loyalty = Clamp(club.Loyalty + comfort*.008f + matchLoyalty + satisfaction * .06f + promotion * .18f, 10f, 100f);
            club.Community.OwnerTrust = Clamp(club.Community.OwnerTrust + (satisfaction + venueSatisfaction) * .20f
                + (game.Forfeit ? -.25f : 0f), 10f, 100f);
            float fanResult = performance * intensity * 850f;
            if (fanResult < 0f) fanResult *= 1f - club.Loyalty * .005f;
            club.ChangeFans(fanResult + satisfaction * 90f + promotion * 160f + ((club.RecentForm - .5f) * 90f));
        }

        // 결산된 발생액을 복사하고 미진행일만 추정한다. 예측 계산은 RNG/원장/현금을 변경하지 않는다.
        public BusinessMonth ForecastMonth(int year, int month)
        {
            BusinessMonth result = ActualMonth(year, month);
            DateTime start = new DateTime(year, month, 1), end = start.AddMonths(1);
            DateTime first = Cursor > start ? Cursor : start;
            if (first >= end) return result;
            int days = DateTime.DaysInMonth(year, month);
            for (var day = first; day < end; day = day.AddDays(1))
            {
                result.MerchandiseRevenueEok += BaseMerchandise(Own) * LeagueEconomy.RevenueIndex(year) / days;
                result.MarketingExpenseEok += MonthlyMarketingBudget / days;
                result.TravelExpenseEok += 0.22f * LeagueEconomy.CostIndex(year) / days;
                result.SponsorFixedEok += ActiveSponsors(day).Sum(s => s.Terms.MonthlyGuaranteeEok / days);
                var venues=_finance.Facilities?.StadiumBusiness;
                if(venues?.HasPortfolio(0)==true)
                    result.AddVenue(StadiumBusinessData.DailyReceipts(venues.Effects(day,0,_finance.Facilities.ConditionAt(FacilityKind.Stadium,day)),Own,day,venues.MemorialCount(0)));
            }
            var season = _league.Seasons.FirstOrDefault(s => s.Year == year);
            if (season == null) return result;
            var games = season.Schedule.Where(g => g.Involves(0) && g.Business == null && g.Date >= first && g.Date < end).ToList();
            var bracket = season.Postseason;
            // 아직 확정되지 않은 포스트시즌 후속 경기는 예측에 포함하지 않는다.
            var next = bracket == null || bracket.Complete ? null : bracket.NextTiebreaker ?? bracket.Current?.NextGame;
            if (next != null && next.Involves(0) && next.Business == null && next.Date >= first && next.Date < end) games.Add(next);
            foreach (var game in games)
            {
                var record = EstimateMatch(game, 0f);
                if (game.Home.Id == 0)
                {
                    record.SponsorBonusEok = ActiveSponsors(game.Date).Where(s => s.Terms.AttendanceBonusEok > 0 && record.Attendance >= s.Terms.AttendanceThreshold)
                        .Sum(s => s.Terms.AttendanceBonusEok);
                    ApplyHome(result, record);
                }
                else { result.AwayGames++; result.TravelExpenseEok += record.AwayExpenseEok; }
            }
            return result;
        }

        public MatchBusinessRecord ForecastNextHome(DateTime date)
        {
            var season = _league.Seasons.FirstOrDefault(s => s.Year == date.Year);
            if (season == null) return null;
            var next = season.Schedule.FirstOrDefault(g => g.Home.Id == 0 && g.Business == null && g.Date >= date);
            if (next == null && season.Postseason != null && !season.Postseason.Complete)
            {
                var candidate = season.Postseason.NextTiebreaker ?? season.Postseason.Current?.NextGame;
                if (candidate != null && candidate.Home.Id == 0) next = candidate;
            }
            return next == null ? null : EstimateMatch(next, 0f);
        }
    }
}


