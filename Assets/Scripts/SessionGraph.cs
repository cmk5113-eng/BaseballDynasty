using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text;
using UnityEngine;

namespace BaseballDynasty
{
    // 스키마가 정해진 게임 데이터만 저장한다. 파일 내 타입 이름을 실행하거나 로드하지 않는다.
    // 같은 선수/구단 객체는 그래프 내 한 번만 생성하며, 순환 참조도 복원한다.
    internal static class SessionGraph
    {
        private const int LegacyMaxObjects = 2000000;
        private const int LegacyMaxValues = 60000000;
        // v55 coalesces per-game detail into bounded byte blobs. Allow enough
        // remaining season/club/player objects for a century, while retaining
        // independent object, scalar, blob, collection and depth limits.
        private const int ArchiveMaxObjects = 8000000;
        private const int ArchiveMaxValues = 200000000;
        private const long ArchiveMaxBlobBytes = 512L * 1024 * 1024;
        private static int ObjectLimit(int version) => version >= 55 ? ArchiveMaxObjects : LegacyMaxObjects;
        private static int ValueLimit(int version) => version >= 55 ? ArchiveMaxValues : LegacyMaxValues;
        private const int MaxCollection = 1000000;
        private const int MaxDepth = 160;
        private const int MaxTextBytes = 1048576;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Dictionary<(Type Type, int Version), FieldInfo[]> FieldCache = new();
        private static readonly Dictionary<(Type Type, int Version), int> LayoutCache = new();

        internal static void WriteText(BinaryWriter writer, string value)
        {
            if (value == null) { writer.Write(-1); return; }
            byte[] bytes = Utf8.GetBytes(value);
            if (bytes.Length > MaxTextBytes) throw new InvalidDataException("텍스트 데이터가 너무 큽니다.");
            writer.Write(bytes.Length); writer.Write(bytes);
        }
        internal static string ReadText(BinaryReader reader)
        {
            int length = reader.ReadInt32();
            if (length == -1) return null;
            if (length < 0 || length > MaxTextBytes) throw new InvalidDataException("잘못된 텍스트 길이입니다.");
            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length) throw new EndOfStreamException();
            return Utf8.GetString(bytes);
        }
        // v0.19의 필드 순서와 레이아웃 해시를 그대로 복원한다. 새 필드만 제외한다.
        private static bool LegacyField(Type type, FieldInfo field, int version)
        {
            if (version < 65 && type == typeof(GameSession) && field.Name == nameof(GameSession.OwnerCampaignId)) return false;
            if (version < 64 && type == typeof(GameSession) && (field.Name == nameof(GameSession.IronmanRunId) || field.Name == nameof(GameSession.IronmanRevision))) return false;
            if (version < 63 && type == typeof(WorldCupEntry) && field.Name == nameof(WorldCupEntry.OverseasPlayers)) return false;
            if (version < 62 && type == typeof(GameSession) && field.Name == nameof(GameSession.WorldCup)) return false;
            if (type == typeof(BallGame) && field.Name == "_archiveSlice") return false;
            if (version < 61 && ((type == typeof(ClubBusiness) || type == typeof(BusinessMonth)) && field.Name.StartsWith("Rival", StringComparison.Ordinal) ||
                type == typeof(TradeClub) && field.Name == nameof(TradeClub.RecoveryDebtEok) ||
                type == typeof(RivalMonthReport) && field.Name.StartsWith("Detail", StringComparison.Ordinal))) return false;
            if (version < 60 && type == typeof(LeagueSeason) &&
                (field.Name == "_playerArchive" || field.Name == "_sangmuArchive")) return false;
            if (type == typeof(StadiumBusinessData) && field.Name == "_supportCache") return false;
            if (version < 58 && (type == typeof(BusinessMonth) || type == typeof(MonthlyFinanceReport)) &&
                (field.Name == "VenueThemeParkEok" || field.Name == "VenueMallEok" || field.Name == "VenueHotelEok" || field.Name == "VenueResortEok")) return false;
            if (version < 57 && ((type == typeof(FacilityManagement) && field.Name == nameof(FacilityManagement.StadiumBusiness)) ||
                ((type == typeof(BusinessMonth) || type == typeof(MatchBusinessRecord) || type == typeof(MonthlyFinanceReport)) && field.Name.StartsWith("Venue", StringComparison.Ordinal)))) return false;
            if (version < 56 && ((type == typeof(FacilityData) && field.Name == nameof(FacilityData.Management)) ||
                (type == typeof(ClubBusiness) && field.Name == nameof(ClubBusiness.Community)))) return false;
            if (version < 55 && ((type == typeof(BallGame) && (field.Name == "_archiveBytes" || field.Name == "_archiveReferences")) ||
                (type == typeof(LeagueSeason) && field.Name == nameof(LeagueSeason.GameArchiveComplete)))) return false;
            // The runtime difficulty back-reference must not change any existing layout hash.
            if (type == typeof(FinanceData) && field.Name == nameof(FinanceData.DifficultySession)) return false;
            if (version < 54 && type == typeof(FAMarket) &&
                (field.Name == "_ownSuperiorBids" || field.Name == "_ownFAContractTotals")) return false;
            if (version < 53 && ((type == typeof(PlayerData) && (field.Name == nameof(PlayerData.CareerPayYears) ||
                field.Name == nameof(PlayerData.CareerFADeals))) ||
                (type == typeof(FinanceData) && field.Name == nameof(FinanceData.CareerPayTrackingSince)) ||
                (type == typeof(FARecord) && field.Name == nameof(FARecord.Player)))) return false;
            if (version < 52 && ((type == typeof(FinanceData) && field.Name == nameof(FinanceData.DomesticCapBands)) ||
                (type == typeof(FACandidate) && (field.Name == nameof(FACandidate.CounterRounds) || field.Name == nameof(FACandidate.CounterBids))) ||
                (type == typeof(RosterData) && (field.Name == nameof(RosterData.DomesticCapPenaltySeason) ||
                    field.Name == nameof(RosterData.DomesticCapPenaltyEok) || field.Name == nameof(RosterData.DomesticCapUpperStreak) ||
                    field.Name == nameof(RosterData.DomesticCapLowerStreak))))) return false;
            if (version < 51 && type == typeof(PlayerData) && field.Name == nameof(PlayerData.OverTenWar)) return false;
            if (version < 50 && type == typeof(FinanceData) &&
                (field.Name == nameof(FinanceData.FACompensationReceipts) || field.Name == nameof(FinanceData.FACompensationTrackingSince))) return false;
            if (version < 49 && type == typeof(LeagueSimulation) && field.Name == nameof(LeagueSimulation.MatchSupport)) return false;
            if (version < 48 && ((type == typeof(PlayerData) && field.Name == nameof(PlayerData.CapRegistrationSeasons)) ||
                (type == typeof(RosterData) && field.Name.StartsWith("FranchiseCap", StringComparison.Ordinal)))) return false;
            if (version < 47 && ((type == typeof(LeagueSeason) && field.Name == "_sangmuPlayers") ||
                (type == typeof(FuturesLeague) && field.Name == "_lastSangmuDay"))) return false;
            if(version<46 && type==typeof(OverseasCase) && field.Name==nameof(OverseasCase.MajorSeasons))return false;
            if(version<45 && type==typeof(PlayerData) && (field.Name==nameof(PlayerData.FieldingTrainingPosition) ||
                field.Name==nameof(PlayerData.FieldingTrainingProgress)))return false;
            if (version < 44 && type == typeof(DevelopmentData) && field.Name == nameof(DevelopmentData.Support)) return false;
            if (version < 43 && type == typeof(DraftProspect) && field.Name == nameof(DraftProspect.Combine)) return false;
            if (version < 42 && type == typeof(CareerData) && field.Name == nameof(CareerData.Successions)) return false;
            if (version < 41 && ((type == typeof(PlayerData) && field.Name == nameof(PlayerData.Life)) ||
                (type == typeof(GameSession) && field.Name == nameof(GameSession.LastPlayerEventMonth)))) return false;
            if (version < 40 && type == typeof(PlayerData) && (field.Name == nameof(PlayerData.LegacyFather) ||
                field.Name == nameof(PlayerData.LegacySon) || field.Name == nameof(PlayerData.LegacyDraftClassYear) ||
                field.Name == nameof(PlayerData.LegacyFatherAchievement))) return false;
            if (version < 39 && type == typeof(StaffMember) && field.Name == nameof(StaffMember.FormerPlayer)) return false;
            if (version < 38 && ((type == typeof(PlayerData) && field.Name == nameof(PlayerData.Appearance)) ||
                (type == typeof(NewsArticle) && field.Name == nameof(NewsArticle.JoiningAppearance)) ||
                (type == typeof(RetirementRecord) && (field.Name == nameof(RetirementRecord.LastAppearance) || field.Name == nameof(RetirementRecord.LastUniform))))) return false;
            if (version < 37 && ((type == typeof(GameSession) && field.Name == nameof(GameSession.Uniforms)) ||
                (type == typeof(NewsArticle) && field.Name == nameof(NewsArticle.JoiningUniform)))) return false;
            if (version < 36 && type == typeof(PlayerData) && field.Name == nameof(PlayerData.SpecialSkillGrades)) return false;
            if(version<35&&((type==typeof(GameSession)&&field.Name==nameof(GameSession.Overseas))||(type==typeof(PlayerData)&&
                (field.Name==nameof(PlayerData.PostingServiceSeasons)||field.Name==nameof(PlayerData.PostingNegotiation)))))return false;
            if (version < 34 && type == typeof(PlayerData) && field.Name == nameof(PlayerData.Titles)) return false;
            if (version < 33 && ((type == typeof(PlayerData) && (field.Name == nameof(PlayerData.Ambition) || field.Name == nameof(PlayerData.ContractDetails))) ||
                (type == typeof(FAOffer) && field.Name == nameof(FAOffer.Terms)))) return false;
            if (version < 32 && ((type == typeof(PlayerData) && field.Name == nameof(PlayerData.ClubIdentity)) ||
                (type == typeof(RosterData) && field.Name == nameof(RosterData.Culture)))) return false;
            if (version < 31 && ((type == typeof(PlayerData) && field.Name == nameof(PlayerData.Popularity)) ||
                (type == typeof(BallGame) && field.Name == nameof(BallGame.PopularitySettled)))) return false;
            if (version < 30 &&
                ((type == typeof(BallGame) && field.Name == nameof(BallGame.Environment)) ||
                 (type == typeof(BattingLine) && field.Name == nameof(BattingLine.ParkRunDelta)) ||
                 (type == typeof(PitchingLine) && (field.Name == nameof(PitchingLine.ParkRunOutDelta) || field.Name == nameof(PitchingLine.ParkHrOutDelta) || field.Name == nameof(PitchingLine.ParkWalkOutDelta))) ||
                 (type == typeof(FacilityData) && field.Name == nameof(FacilityData.BaseStadiumCity)))) return false;
            if (version < 29 &&
                ((type == typeof(BattingLine) && field.Name == nameof(BattingLine.Defense)) ||
                 (type == typeof(SeasonPlayerRecord) && field.Name == nameof(SeasonPlayerRecord.FieldingByPosition)))) return false;
            if (version < 28 &&
                ((type == typeof(PlayerData) && field.Name == nameof(PlayerData.NationalFAPoints)) ||
                 (type == typeof(InternationalTournament) && (field.Name == nameof(InternationalTournament.Kind) || field.Name == nameof(InternationalTournament.FinalOrder))) ||
                 (type == typeof(InternationalMatch) && field.Name == nameof(InternationalMatch.Stage)) ||
                 (type == typeof(NationalSelection) && (field.Name == nameof(NationalSelection.AgeAtSelection) || field.Name == nameof(NationalSelection.FAPoints) ||
                    field.Name == nameof(NationalSelection.Wildcard) || field.Name == nameof(NationalSelection.ExemptionGranted))))) return false;
            if (version < 27 && type == typeof(SalaryOfferRecord) &&
                (field.Name == nameof(SalaryOfferRecord.OfferedBonusEok) || field.Name == nameof(SalaryOfferRecord.AskingBonusEok))) return false;
            if (version < 26 && ((type == typeof(LeagueClub) && field.Name == nameof(LeagueClub.OriginalIndex)) ||
                (type == typeof(FacilityData) && field.Name == nameof(FacilityData.BaseStadiumSeats)))) return false;
            if (version < 25 && ((type == typeof(PlayerData) && (field.Name.StartsWith("Military", StringComparison.Ordinal) || field.Name == nameof(PlayerData.FACompensationReserved))) ||
                (type == typeof(FAMarket) && field.Name == nameof(FAMarket.PendingCompensations)))) return false;
            if (version < 24 && type == typeof(PlayerData) && field.Name == nameof(PlayerData.SpecialSkills)) return false;
            if (version < 23 && type == typeof(GameSession) && field.Name == nameof(GameSession.Tutorial)) return false;
            if (version < 22 && ((type == typeof(PlayerData) &&
                (field.Name == nameof(PlayerData.AnnualSigningBonusEok) || field.Name == nameof(PlayerData.ForeignRenewals) ||
                 field.Name == nameof(PlayerData.ForeignAsianRenewalLimitUsd))) ||
                (type == typeof(FACandidate) && field.Name == nameof(FACandidate.PreviousContractEnd)) ||
                (type == typeof(RosterData) && (field.Name == nameof(RosterData.ForeignReleasedSeason) ||
                 field.Name == nameof(RosterData.ForeignReleasedRegularUsd) || field.Name == nameof(RosterData.ForeignReleasedRegularAllowanceUsd) ||
                 field.Name == nameof(RosterData.ForeignReleasedAsianUsd) || field.Name == nameof(RosterData.ForeignCapViolationStreak) ||
                 field.Name == nameof(RosterData.DomesticCapSettledSeason) || field.Name == nameof(RosterData.DomesticCapSettledEok))))) return false;
            if (version < 21 && type == typeof(TryoutMarket) && field.Name == nameof(TryoutMarket.Supply)) return false;
            if (version < 20 && type == typeof(GameSession) && field.Name == nameof(GameSession.Owner)) return false;
            if (version < 19 && type == typeof(GameSession) && field.Name == nameof(GameSession.International)) return false;
            if (version < 18 && type == typeof(ForeignPlayerMarket) && field.Name == nameof(ForeignPlayerMarket.Missions)) return false;
            if (version < 17 && type == typeof(FacilityData) && field.Name == nameof(FacilityData.Venues)) return false;
            if (version < 16 && ((type == typeof(BusinessData) && field.Name == nameof(BusinessData.MediaRights)) || (type == typeof(SponsorOffer) && field.Name == nameof(SponsorOffer.Negotiated)))) return false;
            if (version < 15 && type == typeof(BusinessData) && field.Name == nameof(BusinessData.FanPolicy)) return false;
            if (version < 14 && type == typeof(GameSession) && field.Name == nameof(GameSession.Delegation)) return false;
            if (version < 13 && type == typeof(StaffMember) && field.Name == nameof(StaffMember.LastRewardYear)) return false;
            if (version < 12 && type == typeof(RosterManagement) && (field.Name == nameof(RosterManagement.SalaryNegotiations) || field.Name == nameof(RosterManagement.RenewalLeague))) return false;
            if (version < 11 && type == typeof(RosterManagement) && (field.Name == nameof(RosterManagement.PitchingPriority) || field.Name == nameof(RosterManagement.HittingPriority))) return false;
            if (version < 10 && type == typeof(RosterManagement) && field.Name == nameof(RosterManagement.Development)) return false;
            if (version < 9 && type == typeof(GameSession) && field.Name == nameof(GameSession.Scouting)) return false;
            if (version < 8 && type == typeof(FinanceData) && field.Name == nameof(FinanceData.Budget)) return false;
            if (version < 7 && type == typeof(GameSession) && field.Name == nameof(GameSession.Board)) return false;
            if (version < 6 && type == typeof(GameSession) && field.Name == nameof(GameSession.Newsroom)) return false;
            if (version < 5)
            {
                if (type == typeof(BallGame) && SavedFieldName(type, field) == nameof(BallGame.TacticalReport)) return false;
                if (type == typeof(LeagueSimulation) && field.Name == nameof(LeagueSimulation.RecentPitchWorkload)) return false;
                if (type == typeof(BattingLine) && (field.Name == nameof(BattingLine.LineupSlot) || field.Name == nameof(BattingLine.EntryInning) ||
                    field.Name == nameof(BattingLine.FieldingOuts) || field.Name == nameof(BattingLine.EntryRole) || field.Name == nameof(BattingLine.SH))) return false;
            }
            if (version < 4 && ((type == typeof(GameSession) && field.Name == nameof(GameSession.Clubhouse)) ||
                (type == typeof(PlayerData) && field.Name == nameof(PlayerData.Psychology)))) return false;
            if (version < 3 && type == typeof(GameSession) && field.Name == nameof(GameSession.Rivals)) return false;
            if (version != 1) return true;
            return !(type == typeof(GameSession) && field.Name == nameof(GameSession.Career)) &&
                !(type == typeof(PlayerData) && field.Name == nameof(PlayerData.Retired)) &&
                !(type == typeof(RosterData) && field.Name == nameof(RosterData.RetiredNumbers)) &&
                !(type == typeof(SeasonPlayerRecord) && field.Name == nameof(SeasonPlayerRecord.ClubSplits));
        }
        // The public box-score fields became lazy properties in v55. Preserve
        // the original names and ordinal field positions for every legacy save.
        private static string SavedFieldName(Type type, FieldInfo field)
        {
            if (type == typeof(LeagueSeason))
                return field.Name == "_players" ? nameof(LeagueSeason.Players) :
                    field.Name == "_sangmuPlayers" ? nameof(LeagueSeason.SangmuPlayers) : field.Name;
            if (type != typeof(BallGame)) return field.Name;
            return field.Name switch
            {
                "_awayInnings" => nameof(BallGame.AwayInnings), "_homeInnings" => nameof(BallGame.HomeInnings),
                "_awayBatters" => nameof(BallGame.AwayBatters), "_homeBatters" => nameof(BallGame.HomeBatters),
                "_awayPitchers" => nameof(BallGame.AwayPitchers), "_homePitchers" => nameof(BallGame.HomePitchers),
                "_tacticalReport" => nameof(BallGame.TacticalReport), _ => field.Name
            };
        }
        private static object SavedFieldValue(Type type, FieldInfo field, object value, int version)
        {
            // Editor legacy fixtures may deliberately encode a migrated session
            // as an older version. Expand only for that format, not live saves.
            if (version < 60 && value is LeagueSeason season && season.SeasonRecordsArchived)
            {
                if (field.Name == "_players") return season.Players;
                if (field.Name == "_sangmuPlayers") return season.SangmuPlayers;
            }
            if (version < 55 && value is BallGame game && game.IsArchived)
                return SavedFieldName(type, field) switch
                {
                    nameof(BallGame.AwayInnings) => game.AwayInnings, nameof(BallGame.HomeInnings) => game.HomeInnings,
                    nameof(BallGame.AwayBatters) => game.AwayBatters, nameof(BallGame.HomeBatters) => game.HomeBatters,
                    nameof(BallGame.AwayPitchers) => game.AwayPitchers, nameof(BallGame.HomePitchers) => game.HomePitchers,
                    nameof(BallGame.TacticalReport) => game.TacticalReport, _ => field.GetValue(value)
                };
            return field.GetValue(value);
        }
        private static FieldInfo[] Fields(Type t, int version)
        {
            var key = (t, version);
            if (!FieldCache.TryGetValue(key, out var fields))
            {
                fields = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Where(field => LegacyField(t, field, version))
                    .OrderBy(field => SavedFieldName(t, field), StringComparer.Ordinal).ToArray();
                FieldCache.Add(key, fields);
            }
            return fields;
        }
        private static int Layout(Type t, int version)
        {
            var key = (t, version);
            if (!LayoutCache.TryGetValue(key, out int value))
            {
                value = GameRandom.StableHash(t.FullName + "|" + string.Join("|", Fields(t, version).Select(field => SavedFieldName(t, field) + ":" + field.FieldType.FullName)));
                LayoutCache.Add(key, value);
            }
            return value;
        }
        private static Type Concrete(Type type)
        {
            if (type.IsInterface && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
                return typeof(List<>).MakeGenericType(type.GetGenericArguments());
            return type;
        }
        private static bool Generic(Type t, Type definition) => t.IsGenericType && t.GetGenericTypeDefinition() == definition;
        private static bool IsModel(Type type) =>
            type.Assembly == typeof(GameSession).Assembly && type.Namespace == typeof(GameSession).Namespace &&
            type.IsClass && !type.IsAbstract && !typeof(UnityEngine.Object).IsAssignableFrom(type) && !typeof(Delegate).IsAssignableFrom(type);
        private static bool IsTuple(Type type) => Generic(type, typeof(ValueTuple<,,>)) || Generic(type, typeof(ValueTuple<,>));
        private static readonly HashSet<Type> ValidatedModels = new();
        private static void NeedModel(Type type)
        {
            if (ValidatedModels.Contains(type)) return;
            if (!IsModel(type)) throw new InvalidDataException("지원하지 않는 구단 데이터 유형: " + type.FullName);
            ValidatedModels.Add(type);
        }
        private static int Count(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > MaxCollection) throw new InvalidDataException("잘못된 컬렉션 크기입니다.");
            return count;
        }
        private static void WriteCount(BinaryWriter writer, int count)
        {
            if (count < 0 || count > MaxCollection) throw new InvalidDataException("저장 가능한 컬렉션 크기를 초과했습니다.");
            writer.Write(count);
        }
        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object value) => RuntimeHelpers.GetHashCode(value);
        }
        // Runtime diagnostics only, sampled by the isolated DEV benchmark.
        internal static (int Objects, int Values, long BlobBytes) LastWriteStats { get; private set; }
        public static void Write(BinaryWriter writer, GameSession session, int version, bool directFields = true, string archiveDirectory = null)
        {
            LastWriteStats = default;
            var graph = new GraphWriter(writer, version, directFields, archiveDirectory);
            graph.Value(typeof(GameSession), session, 0);
            LastWriteStats = graph.Stats;
        }
        public static GameSession Read(BinaryReader reader, int version, bool directFields = true, string archiveDirectory = null) =>
            (GameSession)new GraphReader(reader, version, directFields, archiveDirectory).Value(typeof(GameSession), 0);

#if UNITY_EDITOR
        internal static bool FastLayoutsMatchForTest(int version)
        {
            var f = new FastLayouts(version,true);
            return f.UseGameEnvironment && f.UseMatchBusinessRecord && f.UseSeasonPlayerRecord && f.UseClubSeasonSplit && f.UseBallGame && f.UsePlayerAppearance && f.UseCareerPayYear && f.UsePlayerTitleRecord && f.UseNewsArticle && f.UsePlayerData;
        }
#endif

        private sealed class FastLayouts
        {
            public readonly bool UseGameEnvironment;
            public readonly bool UseMatchBusinessRecord;
            public readonly bool UseSeasonPlayerRecord;
            public readonly bool UseClubSeasonSplit;
            public readonly bool UseBallGame;
            public readonly bool UsePlayerAppearance;
            public readonly bool UseCareerPayYear;
            public readonly bool UsePlayerTitleRecord;
            public readonly bool UseNewsArticle;
            public readonly bool UsePlayerData;
            public FastLayouts(int version, bool enabled)
            {
                if (!enabled || version < 55) return;
                UseGameEnvironment = Matches(typeof(GameEnvironment), version,
                    ("City", typeof(string)), ("Dome", typeof(bool)), ("EffectiveDoubles", typeof(float)),
                    ("EffectiveHR", typeof(float)), ("EffectiveHits", typeof(float)), ("EffectiveRuns", typeof(float)),
                    ("EffectiveTriples", typeof(float)), ("FatigueFactor", typeof(float)), ("ParkDoubles", typeof(float)),
                    ("ParkHR", typeof(float)), ("ParkHits", typeof(float)), ("ParkName", typeof(string)),
                    ("ParkRuns", typeof(float)), ("ParkTriples", typeof(float)), ("RainChance", typeof(float)),
                    ("Region", typeof(WeatherRegion)), ("TemperatureC", typeof(float)), ("WalkFactor", typeof(float)),
                    ("Weather", typeof(GameWeather)), ("WindMps", typeof(float)), ("WindOutMps", typeof(float)));
                UseMatchBusinessRecord = Matches(typeof(MatchBusinessRecord), version,
                    ("Attendance", typeof(int)), ("AverageTicketWon", typeof(int)), ("AwayExpenseEok", typeof(float)),
                    ("Capacity", typeof(int)), ("MatchdayExpenseEok", typeof(float)), ("MerchandiseRevenueEok", typeof(float)),
                    ("SponsorBonusEok", typeof(float)), ("TicketRevenueEok", typeof(float)), ("VenueFoodEok", typeof(float)),
                    ("VenuePremiumEok", typeof(float)), ("VenueServiceExpenseEok", typeof(float)), ("VenueShopEok", typeof(float)),
                    ("VenueSkyboxEok", typeof(float)));
                UseSeasonPlayerRecord = Matches(typeof(SeasonPlayerRecord), version,
                    ("Batting", typeof(BattingLine)), ("BattingGames", typeof(int)), ("ClubSplits", typeof(Dictionary<int,ClubSeasonSplit>)),
                    ("DhPA", typeof(int)), ("FieldingByPosition", typeof(Dictionary<string,FieldingLine>)), ("FirstAge", typeof(int)),
                    ("FirstServiceSeasons", typeof(int)), ("LastClubId", typeof(int)), ("Pitching", typeof(PitchingLine)),
                    ("PitchingGames", typeof(int)), ("Player", typeof(PlayerData)), ("PositionOuts", typeof(Dictionary<string,int>)));
                UseClubSeasonSplit = Matches(typeof(ClubSeasonSplit), version,
                    ("Batting", typeof(BattingLine)), ("BattingGames", typeof(int)), ("ClubId", typeof(int)),
                    ("LastGameDate", typeof(DateTime)), ("LastJerseyNumber", typeof(int)), ("Pitching", typeof(PitchingLine)),
                    ("PitchingGames", typeof(int)));
                UseBallGame = Matches(typeof(BallGame), version,
                    ("Away", typeof(LeagueClub)), ("_awayBatters", typeof(List<BattingLine>)), ("_awayInnings", typeof(List<int>)),
                    ("_awayPitchers", typeof(List<PitchingLine>)), ("AwayRuns", typeof(int)), ("Business", typeof(MatchBusinessRecord)),
                    ("Date", typeof(DateTime)), ("Environment", typeof(GameEnvironment)), ("Forfeit", typeof(bool)),
                    ("Home", typeof(LeagueClub)), ("_homeBatters", typeof(List<BattingLine>)), ("_homeInnings", typeof(List<int>)),
                    ("_homePitchers", typeof(List<PitchingLine>)), ("HomeRuns", typeof(int)), ("Injuries", typeof(List<InjuryEpisode>)),
                    ("IsFutures", typeof(bool)), ("Played", typeof(bool)), ("PopularitySettled", typeof(bool)),
                    ("PostseasonStage", typeof(int)), ("_tacticalReport", typeof(ManagerGameReport)), ("_archiveBytes", typeof(byte[])),
                    ("_archiveReferences", typeof(HistoricalGameReferences)));
                UsePlayerAppearance = Matches(typeof(PlayerAppearance), version,
                    ("Beard", typeof(int)), ("Brows", typeof(int)), ("Build", typeof(int)),
                    ("EyeColor", typeof(int)), ("Eyes", typeof(int)), ("Face", typeof(int)),
                    ("Hair", typeof(int)), ("HairColor", typeof(int)), ("Mouth", typeof(int)),
                    ("Nose", typeof(int)), ("Seed", typeof(int)), ("Skin", typeof(int)));
                UseCareerPayYear = Matches(typeof(CareerPayYear), version,
                    ("AnnualSalaryEok", typeof(float)), ("PaidMonthMask", typeof(int)), ("PaidSalaryEok", typeof(float)),
                    ("Year", typeof(int)));
                UsePlayerTitleRecord = Matches(typeof(PlayerTitleRecord), version,
                    ("ClubId", typeof(int)), ("Date", typeof(DateTime)), ("Id", typeof(string)),
                    ("Name", typeof(string)), ("Priority", typeof(int)), ("Reason", typeof(string)));
                UseNewsArticle = Matches(typeof(NewsArticle), version,
                    ("Body", typeof(string)), ("Category", typeof(NewsCategory)), ("ClubId", typeof(int)),
                    ("Date", typeof(DateTime)), ("DecisionId", typeof(int)), ("Game", typeof(BallGame)),
                    ("Headline", typeof(string)), ("Id", typeof(int)), ("Internal", typeof(bool)),
                    ("JoiningAppearance", typeof(AppearanceSnapshot)), ("JoiningUniform", typeof(UniformSnapshot)), ("OwnRelated", typeof(bool)),
                    ("Player", typeof(PlayerData)), ("Read", typeof(bool)), ("Source", typeof(string)));
                UsePlayerData = Matches(typeof(PlayerData), version,
                    ("Adaptability", typeof(int)), ("Age", typeof(int)), ("Ambition", typeof(PlayerAmbitionState)),
                    ("AnnualSigningBonusEok", typeof(float)), ("Appearance", typeof(PlayerAppearance)), ("Athleticism", typeof(int)),
                    ("BatSide", typeof(string)), ("CapRegistrationSeasons", typeof(Dictionary<int,List<int>>)), ("CareerFADeals", typeof(List<CareerFADeal>)),
                    ("CareerPayYears", typeof(List<CareerPayYear>)), ("ClubIdentity", typeof(PlayerClubIdentity)), ("Clutch", typeof(int)),
                    ("Consistency", typeof(int)), ("Contact", typeof(int)), ("ContractDetails", typeof(PlayerContractDetails)),
                    ("ContractYears", typeof(int)), ("Control", typeof(int)), ("Discipline", typeof(int)),
                    ("DraftEntrySeason", typeof(int)), ("DraftOverall", typeof(int)), ("DraftRound", typeof(int)),
                    ("DraftSigningBonusEok", typeof(float)), ("Durability", typeof(int)), ("FAAnnualOptionEok", typeof(float)),
                    ("FACompensationReserved", typeof(bool)), ("FAContractsSigned", typeof(int)), ("FAProtectionExemptSeason", typeof(int)),
                    ("FARankingSalaryHistory", typeof(List<float>)), ("FieldingTrainingPosition", typeof(string)), ("FieldingTrainingProgress", typeof(Dictionary<string,float>)),
                    ("FirstFAGrade", typeof(string)), ("ForeignAsianRenewalLimitUsd", typeof(int)), ("ForeignContractTotalUsd", typeof(int)),
                    ("ForeignRenewals", typeof(int)), ("Growth", typeof(int)), ("IsAsianQuota", typeof(bool)),
                    ("IsCollegeGraduate", typeof(bool)), ("IsForeignPlayer", typeof(bool)), ("JerseyNumber", typeof(int)),
                    ("LastRosterMovement", typeof(string)), ("LastSeasonRegistrationDays", typeof(int)), ("LatestTrainingReport", typeof(string)),
                    ("LegacyDraftClassYear", typeof(int)), ("LegacyFather", typeof(PlayerData)), ("LegacyFatherAchievement", typeof(string)),
                    ("LegacySon", typeof(PlayerData)), ("Life", typeof(PlayerLifeData)), ("Mental", typeof(int)),
                    ("MilitaryDeferrals", typeof(int)), ("MilitaryNoticeDate", typeof(DateTime)), ("MilitaryReturn", typeof(DateTime)),
                    ("MilitarySangmu", typeof(bool)), ("MilitaryStart", typeof(DateTime)), ("MilitaryState", typeof(MilitaryDuty)),
                    ("Name", typeof(string)), ("NationalFAPoints", typeof(int)), ("Nationality", typeof(string)),
                    ("OverTenWar", typeof(bool)), ("PitchSkills", typeof(List<string>)), ("Popularity", typeof(PlayerPopularityData)),
                    ("PositionSkills", typeof(List<string>)), ("PostingNegotiation", typeof(bool)), ("PostingServiceSeasons", typeof(int)),
                    ("PotentialOverall", typeof(int)), ("Power", typeof(int)), ("PrimaryPosition", typeof(string)),
                    ("PriorSeasonSalaryEok", typeof(float)), ("Professionalism", typeof(int)), ("Psychology", typeof(PlayerPsychology)),
                    ("Recovery", typeof(int)), ("RegistrationDays", typeof(int)), ("RegistrationSeason", typeof(int)),
                    ("RenewalPendingSeason", typeof(int)), ("Retired", typeof(bool)), ("SalaryEffectiveSeason", typeof(int)),
                    ("SalaryEok", typeof(float)), ("ServiceCarryDays", typeof(int)), ("ServiceSeasons", typeof(int)),
                    ("SkillTrainingProgress", typeof(float[])), ("SpecialSkillGrades", typeof(ulong)), ("SpecialSkills", typeof(PlayerSpecialSkill)),
                    ("Stamina", typeof(int)), ("Stuff", typeof(int)), ("Teamwork", typeof(int)),
                    ("ThrowHand", typeof(string)), ("Titles", typeof(List<PlayerTitleRecord>)), ("TradeBlockedUntil", typeof(DateTime)),
                    ("TrainingFatigue", typeof(float)), ("TrainingFocus", typeof(int)), ("Type", typeof(PlayerType)),
                    ("Velocity", typeof(int)));
            }
            private static bool Matches(Type type, int version, params (string Name, Type Type)[] expected)
            {
                var fields = Fields(type, version);
                if (fields.Length != expected.Length) return false;
                for (int i = 0; i < fields.Length; i++)
                    if (fields[i].Name != expected[i].Name || fields[i].FieldType != expected[i].Type) return false;
                return true;
            }
        }

        private sealed class GraphWriter
        {
            private readonly BinaryWriter _writer;
            private byte[] _textBuffer = new byte[512];
            private readonly Dictionary<string,byte[]> _shortTexts = new(StringComparer.Ordinal);
            private void Text(string value)
            {
                if (value == null) { _writer.Write(-1); return; }
                if (value.Length <= 256 && _shortTexts.TryGetValue(value, out var cached))
                { _writer.Write(cached.Length); _writer.Write(cached); return; }
                int length = Utf8.GetByteCount(value);
                if (length > MaxTextBytes) throw new InvalidDataException("텍스트 데이터가 너무 큽니다.");
                if (length <= 256 && _shortTexts.Count < 2048)
                {
                    cached = Utf8.GetBytes(value);
                    _shortTexts.Add(value,cached);
                    _writer.Write(length); _writer.Write(cached); return;
                }
                if (_textBuffer.Length < length) _textBuffer = new byte[Math.Min(MaxTextBytes,Math.Max(length,_textBuffer.Length*2))];
                Utf8.GetBytes(value,0,value.Length,_textBuffer,0);
                _writer.Write(length); _writer.Write(_textBuffer,0,length);
            }
            private readonly Dictionary<object, int> _objects = new(new ReferenceComparer());
            private int _visits;
            private long _blobBytes;
            private readonly int _version, _objectLimit, _valueLimit;
            private readonly bool _directBattingLine, _directPitchingLine, _directFieldingLine;
            private readonly FastLayouts _fast;
            public (int Objects, int Values, long BlobBytes) Stats => (_objects.Count, _visits, _blobBytes);
            private readonly string _archiveFolder;
            private readonly Dictionary<HistoricalArchiveChunk, int> _archiveChunks = new();
            public GraphWriter(BinaryWriter writer, int version, bool directFields, string archiveDirectory)
            {
                _archiveFolder = archiveDirectory == null ? null : HistoricalArchiveChunk.ArchiveDirectory(archiveDirectory);
                _writer = writer; _version = version; _objectLimit = ObjectLimit(version); _valueLimit = ValueLimit(version);
                _fast = new FastLayouts(version, directFields);
                // Verify name, type and ordinal serialization order once per save.
                // A legacy or changed schema automatically uses the reflection writer.
                _directBattingLine = directFields && ExactFields(typeof(BattingLine), "AB:Int32|BB:Int32|CS:Int32|Defense:FieldingLine|Doubles:Int32|EntryInning:Int32|EntryRole:String|FieldingOuts:Int32|GIDP:Int32|H:Int32|HBP:Int32|HR:Int32|K:Int32|LineupSlot:Int32|PA:Int32|ParkRunDelta:Single|Player:PlayerData|Position:String|R:Int32|RBI:Int32|SB:Int32|SF:Int32|SH:Int32|Triples:Int32");
                _directPitchingLine = directFields && ExactFields(typeof(PitchingLine), "BB:Int32|BlownLead:Boolean|ER:Int32|ExitLead:Int32|H:Int32|HBP:Int32|HR:Int32|Holds:Int32|K:Int32|L:Int32|Outs:Int32|ParkHrOutDelta:Single|ParkRunOutDelta:Single|ParkWalkOutDelta:Single|Pitches:Int32|Player:PlayerData|R:Int32|SaveOpportunity:Boolean|Saves:Int32|Starts:Int32|W:Int32");
                _directFieldingLine = directFields && ExactFields(typeof(FieldingLine), "Chances:Int32|Converted:Int32|ExpectedOuts:Single|RangeRuns:Single|SecondaryChances:Int32|SecondaryRuns:Single|SecondarySuccesses:Int32");
            }
            private bool ExactFields(Type type, string signature) =>
                string.Join("|", Fields(type, _version).Select(f => f.Name + ":" + f.FieldType.Name)) == signature;
            private void CountDirectFields(int count, int depth)
            {
                if (depth > MaxDepth || (_visits += count) > _valueLimit)
                    throw new InvalidDataException("저장 데이터의 복잡도 제한을 초과했습니다.");
            }
            public void Value(Type declared, object value, int depth)
            {
                if (depth > MaxDepth || ++_visits > _valueLimit) throw new InvalidDataException("저장 데이터의 복잡도 제한을 초과했습니다.");
                // Most historical box-score fields are simple scalars. Avoid
                // asking reflection about nullable/generic types for every one.
                if (declared == typeof(int)) { _writer.Write((int)value); return; }
                if (declared == typeof(float)) { _writer.Write((float)value); return; }
                if (declared == typeof(bool)) { _writer.Write((bool)value); return; }
                if (declared == typeof(string)) { Text((string)value); return; }
                if (declared == typeof(DateTime)) { _writer.Write(((DateTime)value).ToBinary()); return; }
                if (declared == typeof(long)) { _writer.Write((long)value); return; }
                Type nullable = declared.IsValueType ? Nullable.GetUnderlyingType(declared) : null;
                if (nullable != null)
                {
                    _writer.Write(value != null);
                    if (value != null) Value(nullable, value, depth + 1);
                    return;
                }
                Type type = Concrete(declared);
                if (type == typeof(string)) { Text((string)value); return; }
                if (type.IsValueType) { Scalar(type, value, depth); return; }
                if (value == null) { _writer.Write(0); return; }
                if (value.GetType() != type) throw new InvalidDataException("지원하지 않는 실제 데이터 유형: " + value.GetType().FullName);
                if (_objects.TryGetValue(value, out int id)) { _writer.Write(id); return; }
                if (_objects.Count >= _objectLimit) throw new InvalidDataException("저장 객체 제한을 초과했습니다. (" + _objects.Count + "/" + _objectLimit + ")");
                id = _objects.Count + 1; _objects.Add(value, id);
                _writer.Write(-id);
                if (!type.IsArray && !type.IsGenericType)
                {
                    NeedModel(type); ObjectFields(type,value,depth); return;
                }
                if (type.IsArray)
                {
                    var array = (Array)value;
                    if (array.Rank != 1) throw new InvalidDataException("다차원 배열은 지원하지 않습니다.");
                    WriteCount(_writer, array.Length);
                    if (_version >= 55 && type == typeof(byte[]))
                    {
                        if ((_blobBytes += array.Length) > ArchiveMaxBlobBytes) throw new InvalidDataException("보관 데이터 용량 제한을 초과했습니다.");
                        _writer.Write((byte[])value);
                        return;
                    }
                    var element = type.GetElementType();
                    foreach (var item in array) Value(element, item, depth + 1);
                    return;
                }
                if (Generic(type, typeof(List<>)))
                {
                    var list = (IList)value;
                    WriteCount(_writer, list.Count);
                    var element = type.GetGenericArguments()[0];
                    foreach (var item in list) Value(element, item, depth + 1);
                    return;
                }
                if (Generic(type, typeof(Dictionary<,>)))
                {
                    var map = (IDictionary)value;
                    WriteCount(_writer, map.Count);
                    var arguments = type.GetGenericArguments();
                    foreach (DictionaryEntry pair in map)
                    { Value(arguments[0], pair.Key, depth + 1); Value(arguments[1], pair.Value, depth + 1); }
                    return;
                }
                if (Generic(type, typeof(Queue<>)) || Generic(type, typeof(HashSet<>)))
                {
                    int count = (int)type.GetProperty("Count").GetValue(value);
                    WriteCount(_writer, count);
                    var element = type.GetGenericArguments()[0];
                    foreach (var item in (IEnumerable)value) Value(element, item, depth + 1);
                    return;
                }
                NeedModel(type); ObjectFields(type, value, depth);
            }
            private void ObjectFields(Type type, object value, int depth)
            {
                _writer.Write(Layout(type, _version));
                // Historical box scores dominate large saves. Avoid per-field
                // reflection and boxing without changing the wire data or reference IDs.
                if (_directBattingLine && type == typeof(BattingLine)) { WriteBattingLine((BattingLine)value, depth + 1); return; }
                if (_directPitchingLine && type == typeof(PitchingLine)) { WritePitchingLine((PitchingLine)value, depth + 1); return; }
                if (_directFieldingLine && type == typeof(FieldingLine)) { WriteFieldingLine((FieldingLine)value, depth + 1); return; }
                if (_fast.UseGameEnvironment && type == typeof(GameEnvironment)) { WriteGameEnvironment((GameEnvironment)value, depth + 1); return; }
                if (_fast.UseMatchBusinessRecord && type == typeof(MatchBusinessRecord)) { WriteMatchBusinessRecord((MatchBusinessRecord)value, depth + 1); return; }
                if (_fast.UseSeasonPlayerRecord && type == typeof(SeasonPlayerRecord)) { WriteSeasonPlayerRecord((SeasonPlayerRecord)value, depth + 1); return; }
                if (_fast.UseClubSeasonSplit && type == typeof(ClubSeasonSplit)) { WriteClubSeasonSplit((ClubSeasonSplit)value, depth + 1); return; }
                if (_fast.UseBallGame && type == typeof(BallGame)) { WriteBallGame((BallGame)value, depth + 1); return; }
                if (_fast.UsePlayerAppearance && type == typeof(PlayerAppearance)) { WritePlayerAppearance((PlayerAppearance)value, depth + 1); return; }
                if (_fast.UseCareerPayYear && type == typeof(CareerPayYear)) { WriteCareerPayYear((CareerPayYear)value, depth + 1); return; }
                if (_fast.UsePlayerTitleRecord && type == typeof(PlayerTitleRecord)) { WritePlayerTitleRecord((PlayerTitleRecord)value, depth + 1); return; }
                if (_fast.UseNewsArticle && type == typeof(NewsArticle)) { WriteNewsArticle((NewsArticle)value, depth + 1); return; }
                if (_fast.UsePlayerData && type == typeof(PlayerData)) { WritePlayerData((PlayerData)value, depth + 1); return; }
                foreach (var field in Fields(type, _version))
                    if (value is BallGame game && field.Name == "_archiveBytes") WriteGameArchive(game, depth + 1);
                    else Value(field.FieldType, SavedFieldValue(type, field, value, _version), depth + 1);
            }

            private void WriteGameEnvironment(GameEnvironment value, int depth)
            {
                CountDirectFields(19, depth);
                Text(value.City);
                _writer.Write(value.Dome);
                _writer.Write(value.EffectiveDoubles);
                _writer.Write(value.EffectiveHR);
                _writer.Write(value.EffectiveHits);
                _writer.Write(value.EffectiveRuns);
                _writer.Write(value.EffectiveTriples);
                _writer.Write(value.FatigueFactor);
                _writer.Write(value.ParkDoubles);
                _writer.Write(value.ParkHR);
                _writer.Write(value.ParkHits);
                Text(value.ParkName);
                _writer.Write(value.ParkRuns);
                _writer.Write(value.ParkTriples);
                _writer.Write(value.RainChance);
                Value(typeof(WeatherRegion), value.Region, depth);
                _writer.Write(value.TemperatureC);
                _writer.Write(value.WalkFactor);
                Value(typeof(GameWeather), value.Weather, depth);
                _writer.Write(value.WindMps);
                _writer.Write(value.WindOutMps);
            }

            private void WriteMatchBusinessRecord(MatchBusinessRecord value, int depth)
            {
                CountDirectFields(13, depth);
                _writer.Write(value.Attendance);
                _writer.Write(value.AverageTicketWon);
                _writer.Write(value.AwayExpenseEok);
                _writer.Write(value.Capacity);
                _writer.Write(value.MatchdayExpenseEok);
                _writer.Write(value.MerchandiseRevenueEok);
                _writer.Write(value.SponsorBonusEok);
                _writer.Write(value.TicketRevenueEok);
                _writer.Write(value.VenueFoodEok);
                _writer.Write(value.VenuePremiumEok);
                _writer.Write(value.VenueServiceExpenseEok);
                _writer.Write(value.VenueShopEok);
                _writer.Write(value.VenueSkyboxEok);
            }

            private void WriteSeasonPlayerRecord(SeasonPlayerRecord value, int depth)
            {
                CountDirectFields(6, depth);
                Value(typeof(BattingLine), value.Batting, depth);
                _writer.Write(value.BattingGames);
                Value(typeof(Dictionary<int,ClubSeasonSplit>), value.ClubSplits, depth);
                _writer.Write(value.DhPA);
                Value(typeof(Dictionary<string,FieldingLine>), value.FieldingByPosition, depth);
                _writer.Write(value.FirstAge);
                _writer.Write(value.FirstServiceSeasons);
                _writer.Write(value.LastClubId);
                Value(typeof(PitchingLine), value.Pitching, depth);
                _writer.Write(value.PitchingGames);
                Value(typeof(PlayerData), value.Player, depth);
                Value(typeof(Dictionary<string,int>), value.PositionOuts, depth);
            }

            private void WriteClubSeasonSplit(ClubSeasonSplit value, int depth)
            {
                CountDirectFields(5, depth);
                Value(typeof(BattingLine), value.Batting, depth);
                _writer.Write(value.BattingGames);
                _writer.Write(value.ClubId);
                _writer.Write(value.LastGameDate.ToBinary());
                _writer.Write(value.LastJerseyNumber);
                Value(typeof(PitchingLine), value.Pitching, depth);
                _writer.Write(value.PitchingGames);
            }

            private void WriteBallGame(BallGame value, int depth)
            {
                CountDirectFields(8, depth);
                Value(typeof(LeagueClub), value.Away, depth);
                Value(typeof(List<BattingLine>), value._awayBatters, depth);
                Value(typeof(List<int>), value._awayInnings, depth);
                Value(typeof(List<PitchingLine>), value._awayPitchers, depth);
                _writer.Write(value.AwayRuns);
                Value(typeof(MatchBusinessRecord), value.Business, depth);
                _writer.Write(value.Date.ToBinary());
                Value(typeof(GameEnvironment), value.Environment, depth);
                _writer.Write(value.Forfeit);
                Value(typeof(LeagueClub), value.Home, depth);
                Value(typeof(List<BattingLine>), value._homeBatters, depth);
                Value(typeof(List<int>), value._homeInnings, depth);
                Value(typeof(List<PitchingLine>), value._homePitchers, depth);
                _writer.Write(value.HomeRuns);
                Value(typeof(List<InjuryEpisode>), value.Injuries, depth);
                _writer.Write(value.IsFutures);
                _writer.Write(value.Played);
                _writer.Write(value.PopularitySettled);
                _writer.Write(value.PostseasonStage);
                Value(typeof(ManagerGameReport), value._tacticalReport, depth);
                WriteGameArchive(value, depth);
                Value(typeof(HistoricalGameReferences), value._archiveReferences, depth);
            }

            // v59 slot-only external pointer; portable Encode and all older
            // formats still serialize the full archived bytes inline.
            private void WriteGameArchive(BallGame game, int depth)
            {
                if (_version >= 59)
                {
                    var slice = game._archiveSlice;
                    bool external = slice != null && _archiveFolder != null && string.Equals(slice.Chunk.Folder, _archiveFolder, StringComparison.Ordinal);
                    _writer.Write(external);
                    if (external)
                    {
                        CountDirectFields(1, depth);
                        var chunk = slice.Chunk;
                        if (!_archiveChunks.TryGetValue(chunk, out int id))
                        {
                            if (_archiveChunks.Count >= 512) throw new InvalidDataException("시즌 보관 수 제한을 초과했습니다.");
                            id = _archiveChunks.Count + 1; _archiveChunks.Add(chunk, id);
                            _writer.Write(-id);
                            Text(chunk.Key); _writer.Write(chunk.RawLength); _writer.Write(chunk.CompressedLength);
                        }
                        else _writer.Write(id);
                        _writer.Write(slice.Offset); _writer.Write(slice.Length);
                        return;
                    }
                }
                Value(typeof(byte[]), game.ReadArchiveBytes(), depth);
            }

            private void WritePlayerAppearance(PlayerAppearance value, int depth)
            {
                CountDirectFields(12, depth);
                _writer.Write(value.Beard);
                _writer.Write(value.Brows);
                _writer.Write(value.Build);
                _writer.Write(value.EyeColor);
                _writer.Write(value.Eyes);
                _writer.Write(value.Face);
                _writer.Write(value.Hair);
                _writer.Write(value.HairColor);
                _writer.Write(value.Mouth);
                _writer.Write(value.Nose);
                _writer.Write(value.Seed);
                _writer.Write(value.Skin);
            }

            private void WriteCareerPayYear(CareerPayYear value, int depth)
            {
                CountDirectFields(4, depth);
                _writer.Write(value.AnnualSalaryEok);
                _writer.Write(value.PaidMonthMask);
                _writer.Write(value.PaidSalaryEok);
                _writer.Write(value.Year);
            }

            private void WritePlayerTitleRecord(PlayerTitleRecord value, int depth)
            {
                CountDirectFields(6, depth);
                _writer.Write(value.ClubId);
                _writer.Write(value.Date.ToBinary());
                Text(value.Id);
                Text(value.Name);
                _writer.Write(value.Priority);
                Text(value.Reason);
            }

            private void WriteNewsArticle(NewsArticle value, int depth)
            {
                CountDirectFields(10, depth);
                Text(value.Body);
                Value(typeof(NewsCategory), value.Category, depth);
                _writer.Write(value.ClubId);
                _writer.Write(value.Date.ToBinary());
                _writer.Write(value.DecisionId);
                Value(typeof(BallGame), value.Game, depth);
                Text(value.Headline);
                _writer.Write(value.Id);
                _writer.Write(value.Internal);
                Value(typeof(AppearanceSnapshot), value.JoiningAppearance, depth);
                Value(typeof(UniformSnapshot), value.JoiningUniform, depth);
                _writer.Write(value.OwnRelated);
                Value(typeof(PlayerData), value.Player, depth);
                _writer.Write(value.Read);
                Text(value.Source);
            }

            private void WritePlayerData(PlayerData value, int depth)
            {
                CountDirectFields(70, depth);
                _writer.Write(value.Adaptability);
                _writer.Write(value.Age);
                Value(typeof(PlayerAmbitionState), value.Ambition, depth);
                _writer.Write(value.AnnualSigningBonusEok);
                Value(typeof(PlayerAppearance), value.Appearance, depth);
                _writer.Write(value.Athleticism);
                Text(value.BatSide);
                Value(typeof(Dictionary<int,List<int>>), value.CapRegistrationSeasons, depth);
                Value(typeof(List<CareerFADeal>), value.CareerFADeals, depth);
                Value(typeof(List<CareerPayYear>), value.CareerPayYears, depth);
                Value(typeof(PlayerClubIdentity), value.ClubIdentity, depth);
                _writer.Write(value.Clutch);
                _writer.Write(value.Consistency);
                _writer.Write(value.Contact);
                Value(typeof(PlayerContractDetails), value.ContractDetails, depth);
                _writer.Write(value.ContractYears);
                _writer.Write(value.Control);
                _writer.Write(value.Discipline);
                _writer.Write(value.DraftEntrySeason);
                _writer.Write(value.DraftOverall);
                _writer.Write(value.DraftRound);
                _writer.Write(value.DraftSigningBonusEok);
                _writer.Write(value.Durability);
                _writer.Write(value.FAAnnualOptionEok);
                _writer.Write(value.FACompensationReserved);
                _writer.Write(value.FAContractsSigned);
                _writer.Write(value.FAProtectionExemptSeason);
                Value(typeof(List<float>), value.FARankingSalaryHistory, depth);
                Text(value.FieldingTrainingPosition);
                Value(typeof(Dictionary<string,float>), value.FieldingTrainingProgress, depth);
                Text(value.FirstFAGrade);
                _writer.Write(value.ForeignAsianRenewalLimitUsd);
                _writer.Write(value.ForeignContractTotalUsd);
                _writer.Write(value.ForeignRenewals);
                _writer.Write(value.Growth);
                _writer.Write(value.IsAsianQuota);
                _writer.Write(value.IsCollegeGraduate);
                _writer.Write(value.IsForeignPlayer);
                _writer.Write(value.JerseyNumber);
                Text(value.LastRosterMovement);
                _writer.Write(value.LastSeasonRegistrationDays);
                Text(value.LatestTrainingReport);
                _writer.Write(value.LegacyDraftClassYear);
                Value(typeof(PlayerData), value.LegacyFather, depth);
                Text(value.LegacyFatherAchievement);
                Value(typeof(PlayerData), value.LegacySon, depth);
                Value(typeof(PlayerLifeData), value.Life, depth);
                _writer.Write(value.Mental);
                _writer.Write(value.MilitaryDeferrals);
                _writer.Write(value.MilitaryNoticeDate.ToBinary());
                _writer.Write(value.MilitaryReturn.ToBinary());
                _writer.Write(value.MilitarySangmu);
                _writer.Write(value.MilitaryStart.ToBinary());
                Value(typeof(MilitaryDuty), value.MilitaryState, depth);
                Text(value.Name);
                _writer.Write(value.NationalFAPoints);
                Text(value.Nationality);
                _writer.Write(value.OverTenWar);
                Value(typeof(List<string>), value.PitchSkills, depth);
                Value(typeof(PlayerPopularityData), value.Popularity, depth);
                Value(typeof(List<string>), value.PositionSkills, depth);
                _writer.Write(value.PostingNegotiation);
                _writer.Write(value.PostingServiceSeasons);
                _writer.Write(value.PotentialOverall);
                _writer.Write(value.Power);
                Text(value.PrimaryPosition);
                _writer.Write(value.PriorSeasonSalaryEok);
                _writer.Write(value.Professionalism);
                Value(typeof(PlayerPsychology), value.Psychology, depth);
                _writer.Write(value.Recovery);
                _writer.Write(value.RegistrationDays);
                _writer.Write(value.RegistrationSeason);
                _writer.Write(value.RenewalPendingSeason);
                _writer.Write(value.Retired);
                _writer.Write(value.SalaryEffectiveSeason);
                _writer.Write(value.SalaryEok);
                _writer.Write(value.ServiceCarryDays);
                _writer.Write(value.ServiceSeasons);
                Value(typeof(float[]), value.SkillTrainingProgress, depth);
                _writer.Write(value.SpecialSkillGrades);
                Value(typeof(PlayerSpecialSkill), value.SpecialSkills, depth);
                _writer.Write(value.Stamina);
                _writer.Write(value.Stuff);
                _writer.Write(value.Teamwork);
                Text(value.ThrowHand);
                Value(typeof(List<PlayerTitleRecord>), value.Titles, depth);
                _writer.Write(value.TradeBlockedUntil.ToBinary());
                _writer.Write(value.TrainingFatigue);
                _writer.Write(value.TrainingFocus);
                Value(typeof(PlayerType), value.Type, depth);
                _writer.Write(value.Velocity);
            }

            private void WriteBattingLine(BattingLine line, int depth)
            {
                CountDirectFields(22, depth);
                _writer.Write(line.AB);
                _writer.Write(line.BB);
                _writer.Write(line.CS);
                Value(typeof(FieldingLine), line.Defense, depth);
                _writer.Write(line.Doubles);
                _writer.Write(line.EntryInning);
                Text(line.EntryRole);
                _writer.Write(line.FieldingOuts);
                _writer.Write(line.GIDP);
                _writer.Write(line.H);
                _writer.Write(line.HBP);
                _writer.Write(line.HR);
                _writer.Write(line.K);
                _writer.Write(line.LineupSlot);
                _writer.Write(line.PA);
                _writer.Write(line.ParkRunDelta);
                Value(typeof(PlayerData), line.Player, depth);
                Text(line.Position);
                _writer.Write(line.R);
                _writer.Write(line.RBI);
                _writer.Write(line.SB);
                _writer.Write(line.SF);
                _writer.Write(line.SH);
                _writer.Write(line.Triples);
            }

            private void WritePitchingLine(PitchingLine line, int depth)
            {
                CountDirectFields(20, depth);
                _writer.Write(line.BB);
                _writer.Write(line.BlownLead);
                _writer.Write(line.ER);
                _writer.Write(line.ExitLead);
                _writer.Write(line.H);
                _writer.Write(line.HBP);
                _writer.Write(line.HR);
                _writer.Write(line.Holds);
                _writer.Write(line.K);
                _writer.Write(line.L);
                _writer.Write(line.Outs);
                _writer.Write(line.ParkHrOutDelta);
                _writer.Write(line.ParkRunOutDelta);
                _writer.Write(line.ParkWalkOutDelta);
                _writer.Write(line.Pitches);
                Value(typeof(PlayerData), line.Player, depth);
                _writer.Write(line.R);
                _writer.Write(line.SaveOpportunity);
                _writer.Write(line.Saves);
                _writer.Write(line.Starts);
                _writer.Write(line.W);
            }

            private void WriteFieldingLine(FieldingLine line, int depth)
            {
                CountDirectFields(7, depth);
                _writer.Write(line.Chances);
                _writer.Write(line.Converted);
                _writer.Write(line.ExpectedOuts);
                _writer.Write(line.RangeRuns);
                _writer.Write(line.SecondaryChances);
                _writer.Write(line.SecondaryRuns);
                _writer.Write(line.SecondarySuccesses);
            }

            private void Scalar(Type type, object value, int depth)
            {
                if (type.IsEnum)
                {
                    Type underlying = Enum.GetUnderlyingType(type);
                    Value(underlying, Convert.ChangeType(value, underlying), depth + 1); return;
                }
                if (type == typeof(int)) _writer.Write((int)value);
                else if (type == typeof(bool)) _writer.Write((bool)value);
                else if (type == typeof(float)) _writer.Write((float)value);
                else if (type == typeof(double)) _writer.Write((double)value);
                else if (type == typeof(long)) _writer.Write((long)value);
                else if (type == typeof(ulong)) _writer.Write((ulong)value);
                else if (type == typeof(uint)) _writer.Write((uint)value);
                else if (type == typeof(short)) _writer.Write((short)value);
                else if (type == typeof(ushort)) _writer.Write((ushort)value);
                else if (type == typeof(byte)) _writer.Write((byte)value);
                else if (type == typeof(sbyte)) _writer.Write((sbyte)value);
                else if (type == typeof(decimal)) _writer.Write((decimal)value);
                else if (type == typeof(DateTime)) _writer.Write(((DateTime)value).ToBinary());
                else if (type == typeof(TimeSpan)) _writer.Write(((TimeSpan)value).Ticks);
                else if (type == typeof(Color))
                {
                    var c = (Color)value; _writer.Write(c.r); _writer.Write(c.g); _writer.Write(c.b); _writer.Write(c.a);
                }
                else if (IsTuple(type)) ObjectFields(type, value, depth);
                else throw new InvalidDataException("지원하지 않는 값 유형: " + type.FullName);
            }
        }

        private sealed class GraphReader
        {
            private readonly BinaryReader _reader;
            private byte[] _textBuffer = new byte[512];
            private string Text()
            {
                int length = _reader.ReadInt32();
                if (length == -1) return null;
                if (length < 0 || length > MaxTextBytes) throw new InvalidDataException("잘못된 텍스트 길이입니다.");
                if (length == 0) return "";
                if (_textBuffer.Length < length) _textBuffer = new byte[Math.Min(MaxTextBytes,Math.Max(length,_textBuffer.Length*2))];
                int read = 0;
                while (read < length)
                {
                    int n = _reader.Read(_textBuffer,read,length-read);
                    if (n == 0) throw new EndOfStreamException();
                    read += n;
                }
                return Utf8.GetString(_textBuffer,0,length);
            }
            private readonly List<object> _objects = new();
            private int _visits;
            private long _blobBytes;
            private readonly int _version, _objectLimit, _valueLimit;
            private readonly bool _directBattingLine, _directPitchingLine, _directFieldingLine;
            private readonly FastLayouts _fast;
            private readonly string _archiveDirectory;
            private readonly List<HistoricalArchiveChunk> _archiveChunks = new();
            private long _externalRawBytes;
            public GraphReader(BinaryReader reader, int version, bool directFields, string archiveDirectory)
            {
                _archiveDirectory = archiveDirectory;
                _reader = reader; _version = version; _objectLimit = ObjectLimit(version); _valueLimit = ValueLimit(version);
                _fast = new FastLayouts(version, directFields);
                _directBattingLine = directFields && ExactFields(typeof(BattingLine), "AB:Int32|BB:Int32|CS:Int32|Defense:FieldingLine|Doubles:Int32|EntryInning:Int32|EntryRole:String|FieldingOuts:Int32|GIDP:Int32|H:Int32|HBP:Int32|HR:Int32|K:Int32|LineupSlot:Int32|PA:Int32|ParkRunDelta:Single|Player:PlayerData|Position:String|R:Int32|RBI:Int32|SB:Int32|SF:Int32|SH:Int32|Triples:Int32");
                _directPitchingLine = directFields && ExactFields(typeof(PitchingLine), "BB:Int32|BlownLead:Boolean|ER:Int32|ExitLead:Int32|H:Int32|HBP:Int32|HR:Int32|Holds:Int32|K:Int32|L:Int32|Outs:Int32|ParkHrOutDelta:Single|ParkRunOutDelta:Single|ParkWalkOutDelta:Single|Pitches:Int32|Player:PlayerData|R:Int32|SaveOpportunity:Boolean|Saves:Int32|Starts:Int32|W:Int32");
                _directFieldingLine = directFields && ExactFields(typeof(FieldingLine), "Chances:Int32|Converted:Int32|ExpectedOuts:Single|RangeRuns:Single|SecondaryChances:Int32|SecondaryRuns:Single|SecondarySuccesses:Int32");
            }
            private bool ExactFields(Type type, string signature) =>
                string.Join("|", Fields(type, _version).Select(f => f.Name + ":" + f.FieldType.Name)) == signature;
            private void CountDirectFields(int count, int depth)
            {
                if (depth > MaxDepth || (_visits += count) > _valueLimit)
                    throw new InvalidDataException("불러오기 복잡도 제한을 초과했습니다.");
            }
            private object Register(object value) { _objects.Add(value); return value; }
            private static object NewCollection(Type type, int count)
            {
                if (count >= 32)
                    try { return Activator.CreateInstance(type,new object[]{count}); }
                    catch (MissingMethodException) { /* A stripped capacity constructor can use the original path. */ }
                return Activator.CreateInstance(type);
            }
            public object Value(Type declared, int depth)
            {
                if (depth > MaxDepth || ++_visits > _valueLimit) throw new InvalidDataException("불러오기 복잡도 제한을 초과했습니다.");
                if (declared == typeof(int)) return _reader.ReadInt32();
                if (declared == typeof(float)) return _reader.ReadSingle();
                if (declared == typeof(bool)) return _reader.ReadBoolean();
                if (declared == typeof(string)) return Text();
                if (declared == typeof(DateTime)) return DateTime.FromBinary(_reader.ReadInt64());
                if (declared == typeof(long)) return _reader.ReadInt64();
                Type nullable = declared.IsValueType ? Nullable.GetUnderlyingType(declared) : null;
                if (nullable != null) return _reader.ReadBoolean() ? Value(nullable, depth + 1) : null;
                Type type = Concrete(declared);
                if (type == typeof(string)) return Text();
                if (type.IsValueType) return Scalar(type, depth);
                int id = _reader.ReadInt32();
                if (id == 0) return null;
                if (id > 0)
                {
                    if (id > _objects.Count || !type.IsInstanceOfType(_objects[id - 1]))
                        throw new InvalidDataException("손상된 객체 참조입니다.");
                    return _objects[id - 1];
                }
                if (_objects.Count >= _objectLimit || id != -(_objects.Count + 1))
                    throw new InvalidDataException("잘못된 객체 번호입니다.");
                if (!type.IsArray && !type.IsGenericType)
                {
                    NeedModel(type);
                    var instance=Register(FormatterServices.GetUninitializedObject(type));
                    ObjectFields(type,instance,depth); return instance;
                }
                if (type.IsArray)
                {
                    if (type.GetArrayRank() != 1) throw new InvalidDataException("다차원 배열은 지원하지 않습니다.");
                    int count = Count(_reader);
                    if (_version >= 55 && type == typeof(byte[]))
                    {
                        if ((_blobBytes += count) > ArchiveMaxBlobBytes) throw new InvalidDataException("보관 데이터 용량 제한을 초과했습니다.");
                        byte[] bytes = _reader.ReadBytes(count);
                        if (bytes.Length != count) throw new EndOfStreamException();
                        return Register(bytes);
                    }
                    var element = type.GetElementType();
                    var array = (Array)Register(Array.CreateInstance(element, count));
                    for (int i = 0; i < count; i++) array.SetValue(Value(element, depth + 1), i);
                    return array;
                }
                if (Generic(type, typeof(List<>)))
                {
                    int count = Count(_reader);
                    var list = (IList)Register(NewCollection(type,count));
                    var element = type.GetGenericArguments()[0];
                    for (int i = 0; i < count; i++) list.Add(Value(element, depth + 1));
                    return list;
                }
                if (Generic(type, typeof(Dictionary<,>)))
                {
                    int count = Count(_reader);
                    var map = (IDictionary)Register(NewCollection(type,count));
                    var arguments = type.GetGenericArguments();
                    for (int i = 0; i < count; i++) map.Add(Value(arguments[0], depth + 1), Value(arguments[1], depth + 1));
                    return map;
                }
                if (Generic(type, typeof(Queue<>)) || Generic(type, typeof(HashSet<>)))
                {
                    int count = Count(_reader);
                    var collection = Register(Activator.CreateInstance(type));
                    var element = type.GetGenericArguments()[0];
                    var insert = type.GetMethod(Generic(type, typeof(Queue<>)) ? "Enqueue" : "Add", new[] { element });
                    for (int i = 0; i < count; i++) insert.Invoke(collection, new[] { Value(element, depth + 1) });
                    return collection;
                }
                NeedModel(type);
                // 생성자를 다시 실행하면 기존 선수, 일정, 시장이 새로 생성되므로 필드를 직접 복원한다.
                var obj = Register(FormatterServices.GetUninitializedObject(type));
                ObjectFields(type, obj, depth);
                return obj;
            }
            private void ObjectFields(Type type, object value, int depth)
            {
                if (_reader.ReadInt32() != Layout(type, _version)) throw new InvalidDataException("저장 데이터 스키마가 현재 버전과 다릅니다.");
                if (_directBattingLine && value is BattingLine b) { ReadBattingLine(b, depth + 1); return; }
                if (_directPitchingLine && value is PitchingLine p) { ReadPitchingLine(p, depth + 1); return; }
                if (_directFieldingLine && value is FieldingLine f) { ReadFieldingLine(f, depth + 1); return; }
                if (_fast.UseGameEnvironment && value is GameEnvironment fast0) { ReadGameEnvironment(fast0, depth + 1); return; }
                if (_fast.UseMatchBusinessRecord && value is MatchBusinessRecord fast1) { ReadMatchBusinessRecord(fast1, depth + 1); return; }
                if (_fast.UseSeasonPlayerRecord && value is SeasonPlayerRecord fast2) { ReadSeasonPlayerRecord(fast2, depth + 1); return; }
                if (_fast.UseClubSeasonSplit && value is ClubSeasonSplit fast3) { ReadClubSeasonSplit(fast3, depth + 1); return; }
                if (_fast.UseBallGame && value is BallGame fast4) { ReadBallGame(fast4, depth + 1); return; }
                if (_fast.UsePlayerAppearance && value is PlayerAppearance fast5) { ReadPlayerAppearance(fast5, depth + 1); return; }
                if (_fast.UseCareerPayYear && value is CareerPayYear fast6) { ReadCareerPayYear(fast6, depth + 1); return; }
                if (_fast.UsePlayerTitleRecord && value is PlayerTitleRecord fast7) { ReadPlayerTitleRecord(fast7, depth + 1); return; }
                if (_fast.UseNewsArticle && value is NewsArticle fast8) { ReadNewsArticle(fast8, depth + 1); return; }
                if (_fast.UsePlayerData && value is PlayerData fast9) { ReadPlayerData(fast9, depth + 1); return; }
                foreach (var field in Fields(type, _version))
                    if (value is BallGame game && field.Name == "_archiveBytes") ReadGameArchive(game, depth + 1);
                    else field.SetValue(value, Value(field.FieldType, depth + 1));
                if (value is PlayerData appearancePlayer) AppearanceRules.Ensure(appearancePlayer);
                if (_version < 49 && value is LeagueSimulation oldMatchSupport) oldMatchSupport.MatchSupport = new MatchSupportData();
                if (_version < 48 && value is RosterData oldFranchiseCap) oldFranchiseCap.FranchiseCapClubId = -1;
                if (_version < 47 && value is LeagueSeason oldSangmu) oldSangmu.SangmuPlayers = new Dictionary<PlayerData, SeasonPlayerRecord>();
                if (_version < 46 && value is OverseasCase oldCase) oldCase.MajorSeasons = new List<OverseasSeasonResult>();
                if (_version < 44 && value is DevelopmentData oldSupport) oldSupport.Support = new PremiumSupportData();
                if (_version < 26 && value is LeagueClub oldClub) oldClub.OriginalIndex = oldClub.Id;
                if (_version < 26 && value is FacilityData oldStadium) oldStadium.BaseStadiumSeats = 24000;
                if (_version < 25 && value is FAMarket oldFA) oldFA.PendingCompensations = new List<PendingFACompensation>();
                if (_version < 63 && value is WorldCupEntry oldCupEntry) oldCupEntry.OverseasPlayers = new List<WorldCupOverseasPlayer>();
                if (_version < 62 && value is GameSession oldWorldCup) oldWorldCup.WorldCup = new WorldChampionsCup();
                if(_version<35&&value is GameSession oldInternationalTransfers)oldInternationalTransfers.Overseas=new OverseasData();
                if(_version<35&&value is PlayerData oldPosting)oldPosting.PostingServiceSeasons=-1;
                if (_version < 34 && value is PlayerData oldTitles) oldTitles.Titles = new List<PlayerTitleRecord>();
                if (_version < 24 && value is PlayerData oldPlayer) PlayerSkillRules.Assign(oldPlayer);
                if (_version < 23 && value is GameSession oldTutorial) oldTutorial.Tutorial = new TutorialProgress();
                if (_version < 21 && value is TryoutMarket oldSupply) oldSupply.Supply = new PlayerSupply();
                if (_version < 20 && value is GameSession oldOwner) oldOwner.Owner = new OwnerProfile();
                if (_version < 19 && value is GameSession oldInternational) oldInternational.International = new InternationalData();
                if (_version < 18 && value is ForeignPlayerMarket oldOverseas) oldOverseas.Missions = new List<OverseasMission>();
                if (_version < 17 && value is FacilityData oldVenue) oldVenue.Venues = new List<VenueProject>();
                if (_version < 16 && value is BusinessData oldMedia) oldMedia.MediaRights = new List<MediaRightsContract>();
                if (_version < 14 && value is GameSession oldDelegation) oldDelegation.Delegation = new GmDelegation();
                if (_version < 10 && value is RosterManagement oldDevelopment) oldDevelopment.Development = new DevelopmentData();
                if (_version < 9 && value is GameSession oldScouting) oldScouting.Scouting = new ScoutingData();
                if (_version < 8 && value is FinanceData oldFinance) oldFinance.Budget = new BudgetData();
                if (_version < 7 && value is GameSession oldBoard) oldBoard.Board = new OwnerBoardData();
                if (_version < 6 && value is GameSession oldNews) oldNews.Newsroom = new NewsroomData();
                if (_version < 5 && value is LeagueSimulation oldLeague) oldLeague.RecentPitchWorkload = new Dictionary<PlayerData, List<PitchWork>>();
                if (_version < 4 && value is GameSession oldSession) oldSession.Clubhouse = new ClubhouseData();
                if (_version < 3 && value is GameSession legacySession) legacySession.Rivals = new RivalOperations();
                if (_version == 1)
                {
                    // 생성자가 실행되지 않는 기존 객체에 신규 필드의 기본값을 부여한다.
                    if (value is GameSession session) session.Career = new CareerData();
                    else if (value is RosterData roster) roster.RetiredNumbers = new List<int>();
                    else if (value is SeasonPlayerRecord record) record.ClubSplits = new Dictionary<int, ClubSeasonSplit>();
                }
            }
            private void ReadGameEnvironment(GameEnvironment value, int depth)
            {
                CountDirectFields(19, depth);
                value.City = Text();
                value.Dome = _reader.ReadBoolean();
                value.EffectiveDoubles = _reader.ReadSingle();
                value.EffectiveHR = _reader.ReadSingle();
                value.EffectiveHits = _reader.ReadSingle();
                value.EffectiveRuns = _reader.ReadSingle();
                value.EffectiveTriples = _reader.ReadSingle();
                value.FatigueFactor = _reader.ReadSingle();
                value.ParkDoubles = _reader.ReadSingle();
                value.ParkHR = _reader.ReadSingle();
                value.ParkHits = _reader.ReadSingle();
                value.ParkName = Text();
                value.ParkRuns = _reader.ReadSingle();
                value.ParkTriples = _reader.ReadSingle();
                value.RainChance = _reader.ReadSingle();
                value.Region = (WeatherRegion)Value(typeof(WeatherRegion), depth);
                value.TemperatureC = _reader.ReadSingle();
                value.WalkFactor = _reader.ReadSingle();
                value.Weather = (GameWeather)Value(typeof(GameWeather), depth);
                value.WindMps = _reader.ReadSingle();
                value.WindOutMps = _reader.ReadSingle();
            }

            private void ReadMatchBusinessRecord(MatchBusinessRecord value, int depth)
            {
                CountDirectFields(13, depth);
                value.Attendance = _reader.ReadInt32();
                value.AverageTicketWon = _reader.ReadInt32();
                value.AwayExpenseEok = _reader.ReadSingle();
                value.Capacity = _reader.ReadInt32();
                value.MatchdayExpenseEok = _reader.ReadSingle();
                value.MerchandiseRevenueEok = _reader.ReadSingle();
                value.SponsorBonusEok = _reader.ReadSingle();
                value.TicketRevenueEok = _reader.ReadSingle();
                value.VenueFoodEok = _reader.ReadSingle();
                value.VenuePremiumEok = _reader.ReadSingle();
                value.VenueServiceExpenseEok = _reader.ReadSingle();
                value.VenueShopEok = _reader.ReadSingle();
                value.VenueSkyboxEok = _reader.ReadSingle();
            }

            private void ReadSeasonPlayerRecord(SeasonPlayerRecord value, int depth)
            {
                CountDirectFields(6, depth);
                var fields = Fields(typeof(SeasonPlayerRecord), _version);
                fields[0].SetValue(value, (BattingLine)Value(typeof(BattingLine), depth));
                value.BattingGames = _reader.ReadInt32();
                value.ClubSplits = (Dictionary<int,ClubSeasonSplit>)Value(typeof(Dictionary<int,ClubSeasonSplit>), depth);
                value.DhPA = _reader.ReadInt32();
                value.FieldingByPosition = (Dictionary<string,FieldingLine>)Value(typeof(Dictionary<string,FieldingLine>), depth);
                value.FirstAge = _reader.ReadInt32();
                value.FirstServiceSeasons = _reader.ReadInt32();
                value.LastClubId = _reader.ReadInt32();
                fields[8].SetValue(value, (PitchingLine)Value(typeof(PitchingLine), depth));
                value.PitchingGames = _reader.ReadInt32();
                value.Player = (PlayerData)Value(typeof(PlayerData), depth);
                fields[11].SetValue(value, (Dictionary<string,int>)Value(typeof(Dictionary<string,int>), depth));
            }

            private void ReadClubSeasonSplit(ClubSeasonSplit value, int depth)
            {
                CountDirectFields(5, depth);
                var fields = Fields(typeof(ClubSeasonSplit), _version);
                fields[0].SetValue(value, (BattingLine)Value(typeof(BattingLine), depth));
                value.BattingGames = _reader.ReadInt32();
                value.ClubId = _reader.ReadInt32();
                value.LastGameDate = DateTime.FromBinary(_reader.ReadInt64());
                value.LastJerseyNumber = _reader.ReadInt32();
                fields[5].SetValue(value, (PitchingLine)Value(typeof(PitchingLine), depth));
                value.PitchingGames = _reader.ReadInt32();
            }

            private void ReadBallGame(BallGame value, int depth)
            {
                CountDirectFields(8, depth);
                var fields = Fields(typeof(BallGame), _version);
                value.Away = (LeagueClub)Value(typeof(LeagueClub), depth);
                value._awayBatters = (List<BattingLine>)Value(typeof(List<BattingLine>), depth);
                value._awayInnings = (List<int>)Value(typeof(List<int>), depth);
                value._awayPitchers = (List<PitchingLine>)Value(typeof(List<PitchingLine>), depth);
                value.AwayRuns = _reader.ReadInt32();
                value.Business = (MatchBusinessRecord)Value(typeof(MatchBusinessRecord), depth);
                value.Date = DateTime.FromBinary(_reader.ReadInt64());
                value.Environment = (GameEnvironment)Value(typeof(GameEnvironment), depth);
                value.Forfeit = _reader.ReadBoolean();
                value.Home = (LeagueClub)Value(typeof(LeagueClub), depth);
                value._homeBatters = (List<BattingLine>)Value(typeof(List<BattingLine>), depth);
                value._homeInnings = (List<int>)Value(typeof(List<int>), depth);
                value._homePitchers = (List<PitchingLine>)Value(typeof(List<PitchingLine>), depth);
                value.HomeRuns = _reader.ReadInt32();
                fields[14].SetValue(value, (List<InjuryEpisode>)Value(typeof(List<InjuryEpisode>), depth));
                value.IsFutures = _reader.ReadBoolean();
                value.Played = _reader.ReadBoolean();
                value.PopularitySettled = _reader.ReadBoolean();
                value.PostseasonStage = _reader.ReadInt32();
                value._tacticalReport = (ManagerGameReport)Value(typeof(ManagerGameReport), depth);
                ReadGameArchive(value, depth);
                value._archiveReferences = (HistoricalGameReferences)Value(typeof(HistoricalGameReferences), depth);
            }

            private void ReadGameArchive(BallGame game, int depth)
            {
                if (_version < 59 || !_reader.ReadBoolean())
                {
                    game._archiveBytes = (byte[])Value(typeof(byte[]), depth);
                    return;
                }
                CountDirectFields(1, depth);
                if (_archiveDirectory == null) throw new InvalidDataException("분할 저장은 아카이브 폴더와 함께 불러와야 합니다.");
                int id = _reader.ReadInt32();
                HistoricalArchiveChunk chunk;
                if (id < 0)
                {
                    if (_archiveChunks.Count >= 512 || id != -(_archiveChunks.Count + 1))
                        throw new InvalidDataException("시즌 보관 참조 번호가 잘못되었습니다.");
                    chunk = new HistoricalArchiveChunk(_archiveDirectory, Text(), _reader.ReadInt32(), _reader.ReadInt32());
                    if ((_externalRawBytes += chunk.RawLength) > 2L * 1024 * 1024 * 1024)
                        throw new InvalidDataException("시즌 보관 용량 제한을 초과했습니다.");
                    chunk.Verify(true);
                    _archiveChunks.Add(chunk);
                }
                else
                {
                    if (id <= 0 || id > _archiveChunks.Count) throw new InvalidDataException("시즌 보관 참조가 잘못되었습니다.");
                    chunk = _archiveChunks[id - 1];
                }
                game._archiveSlice = new HistoricalArchiveSlice(chunk, _reader.ReadInt32(), _reader.ReadInt32());
            }

            private void ReadPlayerAppearance(PlayerAppearance value, int depth)
            {
                CountDirectFields(12, depth);
                value.Beard = _reader.ReadInt32();
                value.Brows = _reader.ReadInt32();
                value.Build = _reader.ReadInt32();
                value.EyeColor = _reader.ReadInt32();
                value.Eyes = _reader.ReadInt32();
                value.Face = _reader.ReadInt32();
                value.Hair = _reader.ReadInt32();
                value.HairColor = _reader.ReadInt32();
                value.Mouth = _reader.ReadInt32();
                value.Nose = _reader.ReadInt32();
                value.Seed = _reader.ReadInt32();
                value.Skin = _reader.ReadInt32();
            }

            private void ReadCareerPayYear(CareerPayYear value, int depth)
            {
                CountDirectFields(4, depth);
                value.AnnualSalaryEok = _reader.ReadSingle();
                value.PaidMonthMask = _reader.ReadInt32();
                value.PaidSalaryEok = _reader.ReadSingle();
                value.Year = _reader.ReadInt32();
            }

            private void ReadPlayerTitleRecord(PlayerTitleRecord value, int depth)
            {
                CountDirectFields(6, depth);
                value.ClubId = _reader.ReadInt32();
                value.Date = DateTime.FromBinary(_reader.ReadInt64());
                value.Id = Text();
                value.Name = Text();
                value.Priority = _reader.ReadInt32();
                value.Reason = Text();
            }

            private void ReadNewsArticle(NewsArticle value, int depth)
            {
                CountDirectFields(10, depth);
                value.Body = Text();
                value.Category = (NewsCategory)Value(typeof(NewsCategory), depth);
                value.ClubId = _reader.ReadInt32();
                value.Date = DateTime.FromBinary(_reader.ReadInt64());
                value.DecisionId = _reader.ReadInt32();
                value.Game = (BallGame)Value(typeof(BallGame), depth);
                value.Headline = Text();
                value.Id = _reader.ReadInt32();
                value.Internal = _reader.ReadBoolean();
                value.JoiningAppearance = (AppearanceSnapshot)Value(typeof(AppearanceSnapshot), depth);
                value.JoiningUniform = (UniformSnapshot)Value(typeof(UniformSnapshot), depth);
                value.OwnRelated = _reader.ReadBoolean();
                value.Player = (PlayerData)Value(typeof(PlayerData), depth);
                value.Read = _reader.ReadBoolean();
                value.Source = Text();
            }

            private void ReadPlayerData(PlayerData value, int depth)
            {
                CountDirectFields(70, depth);
                var fields = Fields(typeof(PlayerData), _version);
                value.Adaptability = _reader.ReadInt32();
                value.Age = _reader.ReadInt32();
                value.Ambition = (PlayerAmbitionState)Value(typeof(PlayerAmbitionState), depth);
                value.AnnualSigningBonusEok = _reader.ReadSingle();
                value.Appearance = (PlayerAppearance)Value(typeof(PlayerAppearance), depth);
                value.Athleticism = _reader.ReadInt32();
                value.BatSide = Text();
                value.CapRegistrationSeasons = (Dictionary<int,List<int>>)Value(typeof(Dictionary<int,List<int>>), depth);
                value.CareerFADeals = (List<CareerFADeal>)Value(typeof(List<CareerFADeal>), depth);
                value.CareerPayYears = (List<CareerPayYear>)Value(typeof(List<CareerPayYear>), depth);
                value.ClubIdentity = (PlayerClubIdentity)Value(typeof(PlayerClubIdentity), depth);
                value.Clutch = _reader.ReadInt32();
                value.Consistency = _reader.ReadInt32();
                value.Contact = _reader.ReadInt32();
                value.ContractDetails = (PlayerContractDetails)Value(typeof(PlayerContractDetails), depth);
                value.ContractYears = _reader.ReadInt32();
                value.Control = _reader.ReadInt32();
                value.Discipline = _reader.ReadInt32();
                value.DraftEntrySeason = _reader.ReadInt32();
                value.DraftOverall = _reader.ReadInt32();
                value.DraftRound = _reader.ReadInt32();
                value.DraftSigningBonusEok = _reader.ReadSingle();
                value.Durability = _reader.ReadInt32();
                value.FAAnnualOptionEok = _reader.ReadSingle();
                value.FACompensationReserved = _reader.ReadBoolean();
                value.FAContractsSigned = _reader.ReadInt32();
                value.FAProtectionExemptSeason = _reader.ReadInt32();
                fields[27].SetValue(value, (List<float>)Value(typeof(List<float>), depth));
                value.FieldingTrainingPosition = Text();
                value.FieldingTrainingProgress = (Dictionary<string,float>)Value(typeof(Dictionary<string,float>), depth);
                value.FirstFAGrade = Text();
                value.ForeignAsianRenewalLimitUsd = _reader.ReadInt32();
                value.ForeignContractTotalUsd = _reader.ReadInt32();
                value.ForeignRenewals = _reader.ReadInt32();
                value.Growth = _reader.ReadInt32();
                value.IsAsianQuota = _reader.ReadBoolean();
                value.IsCollegeGraduate = _reader.ReadBoolean();
                value.IsForeignPlayer = _reader.ReadBoolean();
                value.JerseyNumber = _reader.ReadInt32();
                value.LastRosterMovement = Text();
                value.LastSeasonRegistrationDays = _reader.ReadInt32();
                value.LatestTrainingReport = Text();
                value.LegacyDraftClassYear = _reader.ReadInt32();
                value.LegacyFather = (PlayerData)Value(typeof(PlayerData), depth);
                value.LegacyFatherAchievement = Text();
                value.LegacySon = (PlayerData)Value(typeof(PlayerData), depth);
                value.Life = (PlayerLifeData)Value(typeof(PlayerLifeData), depth);
                value.Mental = _reader.ReadInt32();
                value.MilitaryDeferrals = _reader.ReadInt32();
                value.MilitaryNoticeDate = DateTime.FromBinary(_reader.ReadInt64());
                value.MilitaryReturn = DateTime.FromBinary(_reader.ReadInt64());
                value.MilitarySangmu = _reader.ReadBoolean();
                value.MilitaryStart = DateTime.FromBinary(_reader.ReadInt64());
                value.MilitaryState = (MilitaryDuty)Value(typeof(MilitaryDuty), depth);
                value.Name = Text();
                value.NationalFAPoints = _reader.ReadInt32();
                value.Nationality = Text();
                value.OverTenWar = _reader.ReadBoolean();
                fields[58].SetValue(value, (List<string>)Value(typeof(List<string>), depth));
                value.Popularity = (PlayerPopularityData)Value(typeof(PlayerPopularityData), depth);
                fields[60].SetValue(value, (List<string>)Value(typeof(List<string>), depth));
                value.PostingNegotiation = _reader.ReadBoolean();
                value.PostingServiceSeasons = _reader.ReadInt32();
                value.PotentialOverall = _reader.ReadInt32();
                value.Power = _reader.ReadInt32();
                value.PrimaryPosition = Text();
                value.PriorSeasonSalaryEok = _reader.ReadSingle();
                value.Professionalism = _reader.ReadInt32();
                value.Psychology = (PlayerPsychology)Value(typeof(PlayerPsychology), depth);
                value.Recovery = _reader.ReadInt32();
                value.RegistrationDays = _reader.ReadInt32();
                value.RegistrationSeason = _reader.ReadInt32();
                value.RenewalPendingSeason = _reader.ReadInt32();
                value.Retired = _reader.ReadBoolean();
                value.SalaryEffectiveSeason = _reader.ReadInt32();
                value.SalaryEok = _reader.ReadSingle();
                value.ServiceCarryDays = _reader.ReadInt32();
                value.ServiceSeasons = _reader.ReadInt32();
                fields[78].SetValue(value, (float[])Value(typeof(float[]), depth));
                value.SpecialSkillGrades = _reader.ReadUInt64();
                value.SpecialSkills = (PlayerSpecialSkill)Value(typeof(PlayerSpecialSkill), depth);
                value.Stamina = _reader.ReadInt32();
                value.Stuff = _reader.ReadInt32();
                value.Teamwork = _reader.ReadInt32();
                value.ThrowHand = Text();
                value.Titles = (List<PlayerTitleRecord>)Value(typeof(List<PlayerTitleRecord>), depth);
                value.TradeBlockedUntil = DateTime.FromBinary(_reader.ReadInt64());
                value.TrainingFatigue = _reader.ReadSingle();
                value.TrainingFocus = _reader.ReadInt32();
                value.Type = (PlayerType)Value(typeof(PlayerType), depth);
                value.Velocity = _reader.ReadInt32();
                AppearanceRules.Ensure(value);
            }

            private void ReadBattingLine(BattingLine line, int depth)
            {
                CountDirectFields(22, depth);
                line.AB = _reader.ReadInt32();
                line.BB = _reader.ReadInt32();
                line.CS = _reader.ReadInt32();
                line.Defense = (FieldingLine)Value(typeof(FieldingLine), depth);
                line.Doubles = _reader.ReadInt32();
                line.EntryInning = _reader.ReadInt32();
                line.EntryRole = Text();
                line.FieldingOuts = _reader.ReadInt32();
                line.GIDP = _reader.ReadInt32();
                line.H = _reader.ReadInt32();
                line.HBP = _reader.ReadInt32();
                line.HR = _reader.ReadInt32();
                line.K = _reader.ReadInt32();
                line.LineupSlot = _reader.ReadInt32();
                line.PA = _reader.ReadInt32();
                line.ParkRunDelta = _reader.ReadSingle();
                line.Player = (PlayerData)Value(typeof(PlayerData), depth);
                line.Position = Text();
                line.R = _reader.ReadInt32();
                line.RBI = _reader.ReadInt32();
                line.SB = _reader.ReadInt32();
                line.SF = _reader.ReadInt32();
                line.SH = _reader.ReadInt32();
                line.Triples = _reader.ReadInt32();
            }

            private void ReadPitchingLine(PitchingLine line, int depth)
            {
                CountDirectFields(20, depth);
                line.BB = _reader.ReadInt32();
                line.BlownLead = _reader.ReadBoolean();
                line.ER = _reader.ReadInt32();
                line.ExitLead = _reader.ReadInt32();
                line.H = _reader.ReadInt32();
                line.HBP = _reader.ReadInt32();
                line.HR = _reader.ReadInt32();
                line.Holds = _reader.ReadInt32();
                line.K = _reader.ReadInt32();
                line.L = _reader.ReadInt32();
                line.Outs = _reader.ReadInt32();
                line.ParkHrOutDelta = _reader.ReadSingle();
                line.ParkRunOutDelta = _reader.ReadSingle();
                line.ParkWalkOutDelta = _reader.ReadSingle();
                line.Pitches = _reader.ReadInt32();
                line.Player = (PlayerData)Value(typeof(PlayerData), depth);
                line.R = _reader.ReadInt32();
                line.SaveOpportunity = _reader.ReadBoolean();
                line.Saves = _reader.ReadInt32();
                line.Starts = _reader.ReadInt32();
                line.W = _reader.ReadInt32();
            }

            private void ReadFieldingLine(FieldingLine line, int depth)
            {
                CountDirectFields(7, depth);
                line.Chances = _reader.ReadInt32();
                line.Converted = _reader.ReadInt32();
                line.ExpectedOuts = _reader.ReadSingle();
                line.RangeRuns = _reader.ReadSingle();
                line.SecondaryChances = _reader.ReadInt32();
                line.SecondaryRuns = _reader.ReadSingle();
                line.SecondarySuccesses = _reader.ReadInt32();
            }

            private object Scalar(Type type, int depth)
            {
                if (type.IsEnum) return Enum.ToObject(type, Value(Enum.GetUnderlyingType(type), depth + 1));
                if (type == typeof(int)) return _reader.ReadInt32();
                if (type == typeof(bool)) return _reader.ReadBoolean();
                if (type == typeof(float)) return _reader.ReadSingle();
                if (type == typeof(double)) return _reader.ReadDouble();
                if (type == typeof(long)) return _reader.ReadInt64();
                if (type == typeof(ulong)) return _reader.ReadUInt64();
                if (type == typeof(uint)) return _reader.ReadUInt32();
                if (type == typeof(short)) return _reader.ReadInt16();
                if (type == typeof(ushort)) return _reader.ReadUInt16();
                if (type == typeof(byte)) return _reader.ReadByte();
                if (type == typeof(sbyte)) return _reader.ReadSByte();
                if (type == typeof(decimal)) return _reader.ReadDecimal();
                if (type == typeof(DateTime)) return DateTime.FromBinary(_reader.ReadInt64());
                if (type == typeof(TimeSpan)) return TimeSpan.FromTicks(_reader.ReadInt64());
                if (type == typeof(Color)) return new Color(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                if (IsTuple(type))
                {
                    object tuple = Activator.CreateInstance(type); ObjectFields(type, tuple, depth); return tuple;
                }
                throw new InvalidDataException("지원하지 않는 값 유형: " + type.FullName);
            }
        }
    }
}

