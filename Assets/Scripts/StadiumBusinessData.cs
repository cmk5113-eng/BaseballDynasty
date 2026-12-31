using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // Never reorder: persisted enum values 0–6 are the original stadium facilities.
    public enum StadiumAmenityKind { PremiumSeats, Skyboxes, OfficialStore, Concessions, Scoreboard, Comfort, Museum,
        ThemePark, ShoppingMall, Hotel, Resort, Spa, TrainingCamp, FarmStadium, Scholarship, CharacterEducation,
        Mentoring, PrecisionScreening, Mri, PhysicalTherapy, Rehabilitation, SportsPsychology, SleepLab,
        SportsMedicineResearch, PlayerHospital, VideoAnalysis }
    public enum AmenityCategory { Stadium, Commercial, Development, Community, Medical, Research }
    public enum MemorialKind { Statue, Stadium, Training, Academy, Medical, Scouting, Analytics }

    // Catalogs are static code, not repeated in the save graph.
    public sealed class StadiumAmenityDefinition
    {
        public StadiumAmenityKind Kind;
        public string Name, Effect;
        public float[] Costs, Monthly;
        public int[] Days;
        public StadiumAmenityDefinition(StadiumAmenityKind kind, string name, string effect, float[] costs, float[] monthly, int[] days)
        { Kind=kind; Name=name; Effect=effect; Costs=costs; Monthly=monthly; Days=days; }
    }
    public sealed class StadiumAmenityProject
    {
        public StadiumAmenityKind Kind;
        public int FromLevel, TargetLevel;
        public DateTime Start, Finish;
        public float CostEok;
        public bool Active(DateTime date) => Start<=date && date<Finish;
    }
    public sealed class StadiumAmenityPortfolio
    {
        public int ClubId, LastDecisionYear;
        public List<StadiumAmenityProject> Projects = new();
    }
    public sealed class LegendMemorial
    {
        public int ClubId;
        public MemorialKind Kind;
        public PlayerData Player;
        public DateTime Date;
        public float CostEok;
    }
    // Transient value snapshots: no individual event objects saved for each game.
    public struct StadiumAmenityEffects
    {
        public float Premium, Skybox, Shop, Food, Ads, Comfort, Museum;
        public float ThemePark, Mall, Hotel, Resort;
        public float Spa, TrainingCamp, FarmStadium, Scholarship, CharacterEducation, Mentoring,
            PrecisionScreening, Mri, PhysicalTherapy, Rehabilitation, SportsPsychology, SleepLab,
            SportsMedicineResearch, PlayerHospital, VideoAnalysis;
    }
    public struct FacilitySupportEffects
    {
        public float CampGrowth, FarmGrowth, YouthGrowth, MentorSpeed, DisciplineReduction, Morale, UnrestRelief;
        public float Recovery, DailyRecovery, InjuryReduction, RehabSpeed, RecurrenceReduction, Preparation, Evaluation;
        public float CommunityLoyalty, CommunityFans;
    }
    public struct StadiumReceipt
    {
        public float Premium, Skybox, Shop, Food, Ads, Museum, ThemePark, Mall, Hotel, Resort, Service;
        public float Total => Premium+Skybox+Shop+Food+Ads+Museum+ThemePark+Mall+Hotel+Resort;
    }

    public sealed class StadiumBusinessData
    {
        public const int MaxLevel=3;
        public const int MaxStatues=10;
        public List<StadiumAmenityPortfolio> Portfolios = new();
        public List<LegendMemorial> Memorials = new();
        public static readonly StadiumAmenityDefinition[] Definitions =
        {
            new StadiumAmenityDefinition(StadiumAmenityKind.PremiumSeats,"프리미엄 좌석","기존 좌석 일부를 고급 좌석으로 변경 · 추가 입장료",new[]{8f,12f,18f},new[]{.04f,.08f,.13f},new[]{60,75,90}),
            new StadiumAmenityDefinition(StadiumAmenityKind.Skyboxes,"스카이박스","기업·단체 관람석 대여 · 추가 입장료",new[]{10f,16f,24f},new[]{.05f,.10f,.16f},new[]{75,90,120}),
            new StadiumAmenityDefinition(StadiumAmenityKind.OfficialStore,"공식 스토어","홈경기 추가 굿즈 판매",new[]{5f,9f,14f},new[]{.04f,.07f,.11f},new[]{45,60,75}),
            new StadiumAmenityDefinition(StadiumAmenityKind.Concessions,"식음료 매장","관중 대상 판매 · 식자재 비용 발생",new[]{7f,11f,16f},new[]{.05f,.09f,.14f},new[]{45,60,90}),
            new StadiumAmenityDefinition(StadiumAmenityKind.Scoreboard,"전광판·광고","지역 광고 수익 · 비시즌에도 발생",new[]{6f,11f,18f},new[]{.04f,.08f,.13f},new[]{45,60,90}),
            new StadiumAmenityDefinition(StadiumAmenityKind.Comfort,"관람 편의시설","관람 수요와 팬 만족도 증가",new[]{6f,10f,16f},new[]{.04f,.08f,.12f},new[]{45,60,90}),
            new StadiumAmenityDefinition(StadiumAmenityKind.Museum,"구단 역사관","관람 수익 · 충성도 · 레전드 전시",new[]{8f,13f,20f},new[]{.05f,.09f,.14f},new[]{75,90,120}),
            New(StadiumAmenityKind.ThemePark,"테마파크","연중 입장·체험 수익 / 신규 팬 유입",180f,1.35f,450),
            New(StadiumAmenityKind.ShoppingMall,"쇼핑몰","임대·상업시설 매출 / 연중 수익",120f,.85f,330),
            New(StadiumAmenityKind.Hotel,"호텔","원정 팬·관광객 숙박 / 성수기 수익",95f,.72f,300),
            New(StadiumAmenityKind.Resort,"리조트","휴양·관광 매출 / 성수기 수익",150f,1.15f,390),
            New(StadiumAmenityKind.Spa,"스파","선수 피로 회복 및 휴식 효율",9f,.09f,75),
            New(StadiumAmenityKind.TrainingCamp,"전지훈련장","비시즌 성장 효율 증가 / 시즌 중 보조",35f,.26f,150),
            New(StadiumAmenityKind.FarmStadium,"2군야구장","2군 등록 선수 성장 효율 증가",48f,.35f,210),
            New(StadiumAmenityKind.Scholarship,"장학재단","23세 이하 육성 / 지역 팬 유입·충성도",15f,.20f,90),
            New(StadiumAmenityKind.CharacterEducation,"인성교육센터","징계 사건 발생 위험 및 불만 감소",8f,.09f,60),
            New(StadiumAmenityKind.Mentoring,"멘토링센터","기존 멘토링 특수능력 전수 속도 증가",10f,.10f,75),
            New(StadiumAmenityKind.PrecisionScreening,"정밀검진센터","선수 부상 위험 감소",13f,.14f,90),
            New(StadiumAmenityKind.Mri,"MRI검사실","정밀 진단으로 부상 위험 및 재활 기간 감소",17f,.18f,120),
            New(StadiumAmenityKind.PhysicalTherapy,"물리치료실","피로 회복·재활 속도 증가",10f,.10f,75),
            New(StadiumAmenityKind.Rehabilitation,"재활훈련장","재활 속도 증가 / 재발 위험 감소",18f,.17f,120),
            New(StadiumAmenityKind.SportsPsychology,"스포츠심리상담실","선수 사기 향상 / 누적 불만 완화",9f,.10f,75),
            New(StadiumAmenityKind.SleepLab,"수면연구센터","수면·휴식 관리로 피로 회복 효율 증가",14f,.13f,90),
            New(StadiumAmenityKind.SportsMedicineResearch,"스포츠의학연구소","부상 예방 및 치료·재활 연구",29f,.29f,150),
            New(StadiumAmenityKind.PlayerHospital,"선수병원","재활·치료 역량 향상 / 부상 예방",65f,.58f,240),
            New(StadiumAmenityKind.VideoAnalysis,"영상분석실","경기 준비 및 선수 평가 보정",16f,.15f,90)
        };
        private static StadiumAmenityDefinition New(StadiumAmenityKind kind,string name,string effect,float cost,float monthly,int days)
            => new StadiumAmenityDefinition(kind,name,effect,new[]{cost,cost*1.85f,cost*1.85f*1.85f},
                new[]{monthly,monthly*1.65f,monthly*2.65f},new[]{days,days+(int)(days*.25f),days+(int)(days*.5f)});

        public static AmenityCategory Category(StadiumAmenityKind k)
        {
            if((int)k<=6)return AmenityCategory.Stadium;
            switch(k)
            {
                case StadiumAmenityKind.ThemePark:case StadiumAmenityKind.ShoppingMall:case StadiumAmenityKind.Hotel:case StadiumAmenityKind.Resort:return AmenityCategory.Commercial;
                case StadiumAmenityKind.TrainingCamp:case StadiumAmenityKind.FarmStadium:return AmenityCategory.Development;
                case StadiumAmenityKind.Scholarship:case StadiumAmenityKind.CharacterEducation:case StadiumAmenityKind.Mentoring:return AmenityCategory.Community;
                case StadiumAmenityKind.SleepLab:case StadiumAmenityKind.SportsMedicineResearch:case StadiumAmenityKind.VideoAnalysis:return AmenityCategory.Research;
                default:return AmenityCategory.Medical;
            }
        }
        public static FacilityKind ParentFacility(StadiumAmenityKind k)
        {
            switch(Category(k))
            {
                case AmenityCategory.Development:return FacilityKind.Training;
                case AmenityCategory.Community:return FacilityKind.Academy;
                case AmenityCategory.Medical:return FacilityKind.Medical;
                case AmenityCategory.Research:return k==StadiumAmenityKind.VideoAnalysis?FacilityKind.Analytics:FacilityKind.Medical;
                default:return FacilityKind.Stadium;
            }
        }
        public static bool VenueAttached(StadiumAmenityKind k)=>Category(k)==AmenityCategory.Stadium;
        public static string CategoryLabel(AmenityCategory c)=>new[]{"구장","상업·관광","훈련·육성","지역·문화","의료·회복","연구·분석"}[(int)c];
        // The runtime cache is derived only from project timelines. It is not serialized.
        private sealed class SupportCache { public DateTime Date, PreviousDate; public FacilitySupportEffects Effects, PreviousEffects; }
        [NonSerialized] private Dictionary<int,SupportCache> _supportCache;
        public void InvalidateSupportCache()=>_supportCache?.Clear();

        public static StadiumAmenityDefinition Definition(StadiumAmenityKind kind)=>Definitions[(int)kind];
        private StadiumAmenityPortfolio Portfolio(int clubId,bool create=false)
        {
            foreach(var p in Portfolios)if(p.ClubId==clubId)return p;
            if(!create)return null;
            var result=new StadiumAmenityPortfolio{ClubId=clubId};Portfolios.Add(result);return result;
        }
        public bool HasPortfolio(int clubId) => Portfolio(clubId)!=null;
        public IEnumerable<StadiumAmenityProject> Projects(int clubId)
            => (IEnumerable<StadiumAmenityProject>)Portfolio(clubId)?.Projects ?? Array.Empty<StadiumAmenityProject>();
        public int LevelAt(StadiumAmenityKind kind,DateTime date,int clubId=0)
        {
            var list=Portfolio(clubId)?.Projects;
            if(list==null)return 0;
            for(int i=list.Count-1;i>=0;i--)
                if(list[i].Kind==kind&&list[i].Finish<=date)return list[i].TargetLevel;
            return 0;
        }
        public StadiumAmenityProject Active(StadiumAmenityKind kind,DateTime date,int clubId=0)
            => Portfolio(clubId)?.Projects.LastOrDefault(p=>p.Kind==kind&&p.Active(date));
        public int ActiveCount(DateTime date,int clubId=0)
            => Portfolio(clubId)?.Projects.Count(p=>p.Active(date))??0;
        public int ActiveVenueCount(DateTime date) => Portfolio(0)?.Projects.Count(p=>VenueAttached(p.Kind)&&p.Active(date))??0;
        public DateTime NextSupportCompletion(DateTime after,DateTime before)
        {
            foreach(var portfolio in Portfolios)
                foreach(var p in portfolio.Projects)
                    if(ParentFacility(p.Kind)!=FacilityKind.Stadium&&p.Finish>after&&p.Finish<before)before=p.Finish;
            return before;
        }
        public StadiumAmenityProject Quote(StadiumAmenityKind kind,DateTime date,int clubId=0)
        {
            if(!Enum.IsDefined(typeof(StadiumAmenityKind),kind))return null;
            int level=LevelAt(kind,date,clubId);
            if(level>=MaxLevel)return null;
            var d=Definition(kind);
            return new StadiumAmenityProject{Kind=kind,FromLevel=level,TargetLevel=level+1,
                Start=date.Date,Finish=date.Date.AddDays(d.Days[level]),CostEok=d.Costs[level]*LeagueEconomy.CostIndex(date.Year)};
        }
        public float Maintenance(DateTime date,int clubId=0)
        {
            var portfolio=Portfolio(clubId);if(portfolio==null)return 0f;
            float sum=0f;int seen=0;
            for(int i=portfolio.Projects.Count-1;i>=0;i--)
            {
                var p=portfolio.Projects[i];int bit=1<<(int)p.Kind;
                if(p.Finish>date||(seen&bit)!=0)continue;
                seen|=bit;sum+=Definition(p.Kind).Monthly[p.TargetLevel-1];
            }
            return sum;
        }
        public float PeriodMaintenance(int year,int month,int clubId)
        {
            var portfolio=Portfolio(clubId);if(portfolio==null)return 0f;
            var first=new DateTime(year,month,1);var end=first.AddMonths(1);
            float total=Maintenance(first,clubId);
            foreach(var p in portfolio.Projects)
                if(p.Finish>first&&p.Finish<end)
                {
                    var d=Definition(p.Kind);float before=p.FromLevel==0?0f:d.Monthly[p.FromLevel-1];
                    total+=(d.Monthly[p.TargetLevel-1]-before)*(float)(end-p.Finish).TotalDays/(end-first).Days;
                }
            return total;
        }
        public float CapitalSpent(int year,int? month=null,DateTime? through=null,int clubId=0)
            => Projects(clubId).Where(p=>p.Start.Year==year&&(!month.HasValue||p.Start.Month==month.Value)&&(!through.HasValue||p.Start<=through.Value)).Sum(p=>p.CostEok)
                +Memorials.Where(m=>m.ClubId==clubId&&m.Date.Year==year&&(!month.HasValue||m.Date.Month==month.Value)&&(!through.HasValue||m.Date<=through.Value)).Sum(m=>m.CostEok);
        public float AssetValue(DateTime date,FacilityData facilities=null)
        {
            float total=0f;
            foreach(var d in Definitions)
                for(int i=0,n=LevelAt(d.Kind,date);i<n;i++)total+=d.Costs[i]*(facilities==null?1f:facilities.ConditionAt(ParentFacility(d.Kind),date)/100f);
            return total*LeagueEconomy.CostIndex(date.Year);
        }
        public float TotalInvested => Projects(0).Sum(p=>p.CostEok)+Memorials.Where(m=>m.ClubId==0).Sum(m=>m.CostEok);

        public string CanBuild(FacilityData facilities,FinanceData finance,StadiumAmenityKind kind,DateTime date)
        {
            if(!Enum.IsDefined(typeof(StadiumAmenityKind),kind))return "존재하지 않는 시설입니다.";
            if(date.Date!=facilities.CurrentDate)return "현재 날짜에만 착공할 수 있습니다.";
            if(Active(kind,date)!=null)return "이미 공사 중입니다.";
            if(facilities.ActiveCount(date)>=FacilityData.MaxConcurrentProjects)return "동시 공사 한도에 도달했습니다.";
            if(VenueAttached(kind)&&facilities.Venues.Any(v=>v.Start<=date&&date<v.Finish))return "신구장 건설 중에는 구장 사업시설 착공 불가";
            var q=Quote(kind,date);
            if(q==null)return "최고 단계입니다.";
            if(finance.CashEok<q.CostEok)return "공사 자금이 부족합니다.";
            return null;
        }
        public bool TryBuild(FacilityData facilities,FinanceData finance,StadiumAmenityKind kind,DateTime date,out string reason)
        {
            reason=CanBuild(facilities,finance,kind,date);if(reason!=null)return false;
            var q=Quote(kind,date);
            if(!finance.TrySpend(q.CostEok)){reason="공사 자금이 부족합니다.";return false;}
            Portfolio(0,true).Projects.Add(q);_supportCache?.Clear();return true;
        }

        // One rival investment decision every three years, and only with reserve cash
        // and adequate attendance. At most one investment is selected by the annual AI decision.
        public StadiumAmenityProject InvestRival(LeagueClub team,DateTime date,BusinessMonth previous,float capitalLimit=float.PositiveInfinity,float annualMaintenanceLimit=float.PositiveInfinity)
        {
            if(team?.Rival==null||team.Id<=0||previous==null||previous.HomeGames<50)return null;
            var existing=Portfolio(team.Id);
            if(existing!=null&&existing.LastDecisionYear>0&&date.Year-existing.LastDecisionYear<3)return null;
            if(ActiveCount(date,team.Id)>0)return null;
            float reserve=140f*LeagueEconomy.CostIndex(date.Year)+RivalOperations.Payroll(team.Rival)*.4f;
            if(team.Rival.CashEok<reserve)return null;
            bool rebuilding=team.Rival.Strategy=="리빌딩";
            var supportFirst=rebuilding
                ?new[]{StadiumAmenityKind.FarmStadium,StadiumAmenityKind.TrainingCamp,StadiumAmenityKind.Mentoring,StadiumAmenityKind.Scholarship}
                :new[]{StadiumAmenityKind.PhysicalTherapy,StadiumAmenityKind.PrecisionScreening,StadiumAmenityKind.VideoAnalysis,StadiumAmenityKind.SportsPsychology};
            var venue=previous.AverageAttendance>=9000
                ?new[]{StadiumAmenityKind.Concessions,StadiumAmenityKind.OfficialStore,StadiumAmenityKind.Scoreboard,StadiumAmenityKind.Comfort,StadiumAmenityKind.Museum}
                :Array.Empty<StadiumAmenityKind>();
            if(previous.Occupancy>.85f)venue=venue.Concat(new[]{StadiumAmenityKind.PremiumSeats,StadiumAmenityKind.Skyboxes}).ToArray();
            // Luxury investment needs large reserves and a proven fan market.
            var commercial=previous.AverageAttendance>=15000&&team.Rival.CashEok>=reserve+250f*LeagueEconomy.CostIndex(date.Year)
                ?new[]{StadiumAmenityKind.ShoppingMall,StadiumAmenityKind.Hotel,StadiumAmenityKind.ThemePark,StadiumAmenityKind.Resort}
                :Array.Empty<StadiumAmenityKind>();
            var priority=commercial.Length>0&&!rebuilding&&(date.Year+team.Id)%2==0?commercial.Concat(supportFirst):supportFirst.Concat(commercial);
            var ordered=priority.Concat(venue).Concat(Definitions.Where(d=>ParentFacility(d.Kind)!=FacilityKind.Stadium).Select(d=>d.Kind)).Distinct();
            var portfolio=Portfolio(team.Id,true);portfolio.LastDecisionYear=date.Year;
            foreach(var kind in ordered.OrderBy(k=>LevelAt(k,date,team.Id)))
            {
                var q=Quote(kind,date,team.Id);
                if(q==null||team.Rival.CashEok-q.CostEok<reserve||q.CostEok>capitalLimit)continue;
                var d=Definition(kind);
                float addedAnnual=(d.Monthly[q.TargetLevel-1]-(q.FromLevel==0?0f:d.Monthly[q.FromLevel-1]))*LeagueEconomy.CostIndex(date.Year)*12f;
                if(addedAnnual>annualMaintenanceLimit)continue;
                team.Rival.CashEok-=q.CostEok;portfolio.Projects.Add(q);_supportCache?.Clear();return q;
            }
            return null;
        }

        public StadiumAmenityEffects Effects(DateTime date,int clubId,float condition)
        {
            var portfolio=Portfolio(clubId);
            if(portfolio==null)return default;
            float c=Math.Max(0f,Math.Min(1f,condition/100f));
            // Single reverse scan; once a completed kind is found, older upgrades
            // cannot change its level. No allocations or saved cache per match.
            var result=new StadiumAmenityEffects();int seen=0;
            for(int i=portfolio.Projects.Count-1;i>=0&&seen!=((1<<Definitions.Length)-1);i--)
            {
                var p=portfolio.Projects[i];
                int bit=1<<(int)p.Kind;
                if(p.Finish>date||(seen&bit)!=0)continue;
                seen|=bit;float level=p.TargetLevel*c;
                switch(p.Kind)
                {
                    case StadiumAmenityKind.PremiumSeats:result.Premium=level;break;
                    case StadiumAmenityKind.Skyboxes:result.Skybox=level;break;
                    case StadiumAmenityKind.OfficialStore:result.Shop=level;break;
                    case StadiumAmenityKind.Concessions:result.Food=level;break;
                    case StadiumAmenityKind.Scoreboard:result.Ads=level;break;
                    case StadiumAmenityKind.Comfort:result.Comfort=level;break;
                    case StadiumAmenityKind.Museum:result.Museum=level;break;
                    case StadiumAmenityKind.ThemePark:result.ThemePark=level;break;
                    case StadiumAmenityKind.ShoppingMall:result.Mall=level;break;
                    case StadiumAmenityKind.Hotel:result.Hotel=level;break;
                    case StadiumAmenityKind.Resort:result.Resort=level;break;
                    case StadiumAmenityKind.Spa:result.Spa=level;break;
                    case StadiumAmenityKind.TrainingCamp:result.TrainingCamp=level;break;
                    case StadiumAmenityKind.FarmStadium:result.FarmStadium=level;break;
                    case StadiumAmenityKind.Scholarship:result.Scholarship=level;break;
                    case StadiumAmenityKind.CharacterEducation:result.CharacterEducation=level;break;
                    case StadiumAmenityKind.Mentoring:result.Mentoring=level;break;
                    case StadiumAmenityKind.PrecisionScreening:result.PrecisionScreening=level;break;
                    case StadiumAmenityKind.Mri:result.Mri=level;break;
                    case StadiumAmenityKind.PhysicalTherapy:result.PhysicalTherapy=level;break;
                    case StadiumAmenityKind.Rehabilitation:result.Rehabilitation=level;break;
                    case StadiumAmenityKind.SportsPsychology:result.SportsPsychology=level;break;
                    case StadiumAmenityKind.SleepLab:result.SleepLab=level;break;
                    case StadiumAmenityKind.SportsMedicineResearch:result.SportsMedicineResearch=level;break;
                    case StadiumAmenityKind.PlayerHospital:result.PlayerHospital=level;break;
                    case StadiumAmenityKind.VideoAnalysis:result.VideoAnalysis=level;break;
                }
            }
            return result;
        }
        public FacilitySupportEffects SupportAt(FacilityData f,DateTime date,int clubId)
        {
            if(clubId<0)return default;
            date=date.Date;SupportCache hit=null;
            if(_supportCache!=null&&_supportCache.TryGetValue(clubId,out hit))
            {
                if(hit.Date==date)return hit.Effects;
                if(hit.PreviousDate==date)return hit.PreviousEffects;
            }
            if(!HasPortfolio(clubId))return default;
            _supportCache??=new Dictionary<int,SupportCache>();
            var e=Effects(date,clubId,100f);
            float t=f.ConditionAt(FacilityKind.Training,date,clubId)/100f;
            float a=f.ConditionAt(FacilityKind.Academy,date,clubId)/100f;
            float m=f.ConditionAt(FacilityKind.Medical,date,clubId)/100f;
            float v=f.ConditionAt(FacilityKind.Analytics,date,clubId)/100f;
            var result=new FacilitySupportEffects{
                CampGrowth=.035f*e.TrainingCamp*t,FarmGrowth=.035f*e.FarmStadium*t,YouthGrowth=.018f*e.Scholarship*a,
                MentorSpeed=.12f*e.Mentoring*a,DisciplineReduction=Math.Min(.30f,.08f*e.CharacterEducation*a),
                Morale=.22f*e.SportsPsychology*m,UnrestRelief=Math.Min(2f,.55f*e.SportsPsychology*m+.18f*e.CharacterEducation*a),
                Recovery=Math.Min(4f,(.45f*e.Spa+.40f*e.PhysicalTherapy+.50f*e.SleepLab)*m),
                DailyRecovery=Math.Min(.15f,(.025f*e.Spa+.025f*e.SleepLab+.015f*e.PhysicalTherapy)*m),
                InjuryReduction=Math.Min(.22f,(.025f*e.PrecisionScreening+.012f*e.Mri+.016f*e.SportsMedicineResearch+.012f*e.PlayerHospital)*m),
                RehabSpeed=Math.Min(.30f,(.018f*e.Mri+.025f*e.PhysicalTherapy+.035f*e.Rehabilitation+.025f*e.SportsMedicineResearch+.045f*e.PlayerHospital)*m),
                RecurrenceReduction=Math.Min(.20f,.035f*e.Rehabilitation*m),
                Preparation=.35f*e.VideoAnalysis*v,Evaluation=1.5f*e.VideoAnalysis*v,
                CommunityLoyalty=.004f*e.Scholarship*a,CommunityFans=22f*e.Scholarship*a};
            if(hit==null){hit=new SupportCache();_supportCache[clubId]=hit;}
            hit.PreviousDate=hit.Date;hit.PreviousEffects=hit.Effects;hit.Date=date;hit.Effects=result;return result;
        }
        private static float Clamp(float x,float lo,float hi)=>Math.Max(lo,Math.Min(hi,x));
        // Premium ticket and corporate box charges are surcharges on spectators
        // already counted in the ordinary ticket receipts, never extra seats.
        public static StadiumReceipt MatchReceipts(StadiumAmenityEffects e,ClubBusiness club,int attendance,int capacity,int year)
        {
            if(attendance<=0||capacity<=0)return default;
            float occupancy=Clamp((float)attendance/capacity,0f,1f);
            float demand=Clamp(.34f+club.Popularity*.004f+club.Loyalty*.002f,.25f,.95f);
            float boxCount=Math.Min(e.Skybox*10f*occupancy*demand,attendance/10f);
            float premium=Math.Min(Math.Max(0f,attendance-boxCount*10f),Math.Min(capacity*.10f,e.Premium*450f)*occupancy*demand);
            float index=LeagueEconomy.RevenueIndex(year)/BusinessData.WonPerEok;
            var r=new StadiumReceipt{
                Premium=premium*14000f*index,Skybox=boxCount*550000f*index,
                Shop=attendance*.035f*15000f*e.Shop*(.85f+club.Loyalty*.003f)*index,
                Food=attendance*.12f*4500f*e.Food*index};
            r.Service=r.Shop*.62f+r.Food*.55f+(r.Premium+r.Skybox)*.10f;
            return r;
        }
        private static float BusinessScale(float level)=>level<=1f?level:1f+(level-1f)*.65f;
        public static StadiumReceipt DailyReceipts(StadiumAmenityEffects e,ClubBusiness club,DateTime day,int memor)
        {
            float strength=Clamp(.35f+club.Popularity*.004f+club.FanCount/450000f,.35f,1.35f);
            float tradition=1f+Math.Min(12,club.Community.Titles)*.025f+Math.Min(6,memor)*.035f;
            float index=LeagueEconomy.RevenueIndex(day.Year)/DateTime.DaysInMonth(day.Year,day.Month);
            var r=new StadiumReceipt{Ads=.19f*e.Ads*strength*index,
                Museum=.12f*e.Museum*strength*tradition*index,
                ThemePark=4.8f*BusinessScale(e.ThemePark)*strength*(day.Month>=4&&day.Month<=10?1.15f:.70f)*index,
                Mall=3.5f*BusinessScale(e.Mall)*strength*index,
                Hotel=2.9f*BusinessScale(e.Hotel)*strength*(day.Month>=3&&day.Month<=10?1.10f:.80f)*index,
                Resort=4.0f*BusinessScale(e.Resort)*strength*(day.Month>=6&&day.Month<=8?1.30f:.90f)*index};
            r.Service=r.Ads*.12f+r.Museum*.25f+r.ThemePark*.50f+r.Mall*.32f+r.Hotel*.48f+r.Resort*.52f;
            return r;
        }
        public int MemorialCount(int clubId)=>Memorials.Count(m=>m.ClubId==clubId);
        public bool MuseumOpenedOn(DateTime day,int clubId)
        {
            var p=Portfolio(clubId);return p!=null&&p.Projects.Any(x=>x.Kind==StadiumAmenityKind.Museum&&x.FromLevel==0&&x.Finish==day);
        }
        public static string MemorialLabel(MemorialKind kind)=>kind==MemorialKind.Statue?"레전드 동상":
            new[]{"홈구장","훈련센터","유소년 아카데미","메디컬센터","스카우팅센터","전력분석센터"}[(int)kind-1];
        public static float MemorialCost(MemorialKind kind,int year)=>(kind==MemorialKind.Statue?2.5f:3.5f)*LeagueEconomy.CostIndex(year);
        public LegendMemorial NamedFacility(FacilityKind kind,int clubId=0)
            =>Memorials.FirstOrDefault(m=>m.ClubId==clubId&&(int)m.Kind==(int)kind+1);
        public string MemorialProblem(GameSession s,MemorialKind kind,PlayerData player,DateTime date)
        {
            if(date.Date!=s.Calendar.CurrentDate||!Enum.IsDefined(typeof(MemorialKind),kind))return "현재 날짜에만 기념시설 지정 가능";
            if(player==null||!player.Retired||s.Career.Retirement(player)==null)return "은퇴 선수만 지정할 수 있습니다.";
            if(Memorials.Any(m=>m.ClubId==0&&m.Player==player))return "이미 해당 선수 기념시설이 있습니다.";
            if(kind==MemorialKind.Statue)
            {
                if(LevelAt(StadiumAmenityKind.Museum,date)<1)return "역사관 완공 후 동상 건립 가능";
                if(Memorials.Count(m=>m.ClubId==0&&m.Kind==kind)>=MaxStatues)return "동상 전시 공간 한도";
            }
            else
            {
                var target=(FacilityKind)((int)kind-1);
                if(NamedFacility(target)!=null)return "이미 레전드 이름이 지정된 시설입니다.";
                if(s.Facilities.LevelAt(target,date)<2)return "Lv.2 이상 시설에 지정 가능";
            }
            bool eligible=s.Career.JerseyHonors.Any(h=>h.ClubId==0&&h.Player==player);
            if(!eligible)
            {
                var context=new CareerWarContext(s.League);
                var value=context.ForClub(player,0);
                var total=CareerData.Totals(s.League,player,0);
                bool relief=player.IsPitcher&&total.PitchingGames>0&&total.Pitching.Starts*2<total.PitchingGames;
                eligible=s.Career.Induction(player)!=null&&context.Representative(player)?.ClubId==0||
                    value!=null&&value.MeaningfulSeasons>=8&&value.War>=(relief?18f:30f);
            }
            if(!eligible)return "구단 레전드 기준 미달";
            if(s.Finance.CashEok<MemorialCost(kind,date.Year))return "기념사업 자금 부족";
            return null;
        }
        public bool TryMemorial(GameSession s,MemorialKind kind,PlayerData player,DateTime date,out string reason)
        {
            reason=MemorialProblem(s,kind,player,date);if(reason!=null)return false;
            float cost=MemorialCost(kind,date.Year);
            if(!s.Finance.TrySpend(cost)){reason="기념사업 자금 부족";return false;}
            Memorials.Add(new LegendMemorial{ClubId=0,Kind=kind,Player=player,Date=date.Date,CostEok=cost});
            string name=player.Name+" "+MemorialLabel(kind);
            s.Business.RecordFranchiseHonor(0,date,name+" 지정",1.5f);
            s.Newsroom.Publish(date,NewsCategory.Club,name+" 제막","구단 역사를 빛낸 "+player.Name+"의 공헌을 기립니다.",0,true,player:player);
            return true;
        }
    }
}

