#if UNITY_EDITOR
using System;
using System.Linq;
using System.IO;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

// Unity 메뉴에서 별도 테스트 패키지 없이 실행 가능. 실제 사용자 저장 슬롯은 쓰지 않는다.
public static class BaseballDynastySaveSmokeTest
{
    [MenuItem("Baseball Dynasty/Tests/Save Round Trip")]
    public static void Run()
    {
        Check(GameSaveStore.FastLayoutsMatchForTest(), "현재 스키마의 직접 직렬화 경로");
        var original = new GameSession { ClubName = "테스트 구단", OwnerName = "테스트", Difficulty = "어려움" };
        var initial = RoundTrip(original);
        Check(initial.ClubName == original.ClubName && initial.OwnerName == original.OwnerName &&
            initial.Difficulty == original.Difficulty && initial.Roster.FirstTeam.Count == original.Roster.FirstTeam.Count, "초기 구단 상태");
        while (original.Calendar.CurrentDate < new DateTime(2027, 4, 1)) Advance(original);
        var midseason = RoundTrip(original);
        Check(midseason.League.Current.GamesPlayed > 0 && midseason.League.Futures.Current.GamesPlayed > 0, "1·2군 경기 저장");
        Advance(original); Advance(midseason);
        Compare(original, midseason);
        while (original.Calendar.CurrentDate < DraftMarket.EventDate(2027)) Advance(original);
        Check(original.Draft.InProgress && original.Draft.IsOwnTurn, "드래프트 도중 저장");
        var draft = RoundTrip(original);
        Check(draft.Draft.PicksMade == original.Draft.PicksMade && draft.Draft.IsOwnTurn, "드래프트 지명 순번 복원");
        var pick = original.Draft.Prospects.First();
        var samePick = draft.Draft.Prospects.First(p => p.PublicRank == pick.PublicRank);
        Check(original.Draft.SelectOwn(pick) == null && draft.Draft.SelectOwn(samePick) == null, "복원한 드래프트에서 지명");
        Check(original.Draft.PicksMade == draft.Draft.PicksMade && original.Draft.History.Count == draft.Draft.History.Count, "드래프트 계속 진행");
        original.Draft.DelegateRemaining(65);
        while (original.Calendar.CurrentDate < new DateTime(2027, 11, 20)) Advance(original);
        var postseason = RoundTrip(original);
        Check(postseason.League.Current.Postseason != null && postseason.League.Current.Postseason.Complete, "포스트시즌 복원");
        Check(postseason.League.Current.Awards != null, "시상식 복원");
        byte[] packed = GameSaveStore.Encode(postseason);
        bool rejected = false;
        try { GameSaveStore.Decode(packed.Take(packed.Length / 2).ToArray()); }
        catch (Exception) { rejected = true; }
        Check(rejected, "잘린 압축 데이터 거부");
        VerifyDeferredChanges();
        VerifyHistoricalArchive();
        VerifyRecordCacheBound();
        Debug.Log("[Baseball Dynasty] Save/Load smoke test passed: initial, season, deterministic continuation, draft, postseason, corrupt data.");
    }

    private static void VerifyDeferredChanges()
    {
        var s=new GameSession();
        var date=s.Calendar.CurrentDate;
        var batch=new RecruitmentSaveBatch();
        var player=s.Roster.FirstTeam[0];
        Check(s.Scouting.ToggleWatch(player),"관심 등록 즉시 반영");
        batch.Queue(s);
        var offer=s.Business.GetOffers(SponsorSlot.Regional,date)[0];
        s.Business.NegotiateSponsor(offer,date,.07f);
        Check(offer.Negotiated,"스폰서 협상 즉시 반영");
        batch.Queue(s);
        Check(s.Business.TrySign(offer,date,out _),"협상한 스폰서 계약");
        batch.Queue(s);
        Check(batch.PendingCount(s)==3,"변경사항 함께 저장 대기");
        int attempts=0;
        Check(!batch.Flush(s,()=>{attempts++;return false;})&&batch.PendingCount(s)==3,"저장 실패 시 대기 유지");
        GameSession restored=null;
        Check(batch.Flush(s,()=>{attempts++;restored=GameSaveStore.Decode(GameSaveStore.Encode(s));return true;})&&
            batch.PendingCount(s)==0&&attempts==2,"한 번의 저장으로 대기 변경 반영");
        var loaded=restored.Roster.FirstTeam[0];
        var contract=restored.Business.ActiveSponsor(SponsorSlot.Regional,date);
        Check(restored.Scouting.IsWatched(loaded),"일괄 저장 후 관심 선수 복원");
        Check(contract?.Terms.Negotiated==true&&contract.Terms.MonthlyGuaranteeEok==offer.MonthlyGuaranteeEok,
            "일괄 저장 후 스폰서 협상/계약 복원");
        Check(batch.Flush(s,()=>{attempts++;return true;})&&attempts==2,"변경 없으면 저장하지 않음");
    }

    private static void VerifyHistoricalArchive()
    {
        var s = new GameSession();
        int oldYear = s.League.Current.Year - 2;
        var old = new LeagueSeason(oldYear, s.League.Clubs);
        var farm = new LeagueSeason(oldYear, s.League.Clubs, null, true);
        old.Schedule.Clear(); farm.Schedule.Clear();
        s.League.Seasons.Insert(0, old);
        s.League.Futures.Seasons.Insert(0, farm);
        var hitter = s.Roster.FirstTeam.First(p => !p.IsPitcher);
        var pitcher = s.League.Clubs[1].Roster.FirstTeam.First(p => p.IsPitcher);
        var bat = new BattingLine
        {
            Player = hitter, Position = hitter.PrimaryPosition, EntryRole = "선발", LineupSlot = 4, EntryInning = 1,
            FieldingOuts = 27, PA = 6, AB = 4, H = 3, Doubles = 1, Triples = 1, HR = 1, BB = 1, HBP = 1,
            K = 1, R = 3, RBI = 4, SB = 1, CS = 1, SF = 1, GIDP = 1, SH = 1, ParkRunDelta = -.12345f,
            Defense = new FieldingLine { Chances = 5, Converted = 4, ExpectedOuts = 3.76f, RangeRuns = -.12f,
                SecondaryChances = 3, SecondarySuccesses = 2, SecondaryRuns = .21f }
        };
        var arm = new PitchingLine { Player = pitcher, Outs = 21, H = 3, HR = 1, BB = 2, HBP = 1, K = 8,
            R = 4, ER = 3, Pitches = 104, W = 1, L = 0, Saves = 2, Holds = 3, Starts = 1, ExitLead = -2,
            SaveOpportunity = true, BlownLead = true, ParkRunOutDelta = -.02f, ParkHrOutDelta = .14f, ParkWalkOutDelta = -.37f };
        var report = new ManagerGameReport
        {
            Away = new ManagerPlan { ManagerName = "원정 감독", Philosophy = ManagerPhilosophy.Matchup,
                Evaluation = 71, Tactics = 83, RotationSize = 6, Platoon = .1f, BenchUse = .2f, StarterPatience = .3f,
                BullpenAggression = .4f, Steal = .5f, Bunt = .6f, Power = .7f, Rest = .8f, FormWeight = .9f, Youth = 1.2f },
            Home = new ManagerPlan { ManagerName = "홈 감독", Philosophy = ManagerPhilosophy.Power, Evaluation = 88 }
        };
        report.Add(0, 9, false, 2, -1, "끝내기", "보존할 전술 메모", pitcher, hitter);
        var game = new BallGame { Date = new DateTime(oldYear, 4, 10), Home = s.League.Clubs[0], Away = s.League.Clubs[1],
            HomeRuns = 4, AwayRuns = 3, TacticalReport = report,
            Business = new MatchBusinessRecord { Attendance=20123,Capacity=25000,AverageTicketWon=15400,TicketRevenueEok=3.11f,
                MerchandiseRevenueEok=.42f,VenueSkyboxEok=.28f,VenuePremiumEok=.7f,VenueShopEok=.21f,VenueServiceExpenseEok=.13f },
            Environment = new GameEnvironment { City="서울",ParkName="검증구장",Region=WeatherRegion.Capital,Weather=GameWeather.Cloudy,
                Dome=true,TemperatureC=19.7f,WindMps=2.3f,ParkRuns=.94f,EffectiveRuns=.89f,WalkFactor=1.02f } };
        game.HomeInnings.AddRange(new[] { 0, 1, 0, 0, 2, 0, 0, 1, -1 });
        game.AwayInnings.AddRange(new[] { 1, 0, 0, 1, 0, 0, 1, 0, 0 });
        game.HomeBatters.Add(bat); game.AwayPitchers.Add(arm);
        old.Schedule.Add(game); old.ApplyResult(game);
        var futureGame = new BallGame { Date = game.Date, Home = game.Home, Away = game.Away, IsFutures = true,
            HomeRuns = 1, AwayRuns = 0 };
        futureGame.HomeBatters.Add(new BattingLine { Player = hitter, Position = hitter.PrimaryPosition, H = 1, PA = 1, AB = 1 });
        farm.Schedule.Add(futureGame); farm.ApplyResult(futureGame);
        // Include the separate farm/military ledger and full season splits.
        var seasonHitter = old.Record(hitter); var seasonPitcher = old.Record(pitcher);
        seasonHitter.DhPA = 3; seasonHitter.FirstAge = 23; seasonHitter.FirstServiceSeasons = 5;
        seasonHitter.ClubSplit(1).AddBatting(bat, game.Date.AddDays(1), 55);
        var sangmu = new SeasonPlayerRecord { Player = pitcher, PitchingGames = 9, FirstAge = 22, LastClubId = 1 };
        sangmu.Pitching.Player = pitcher; sangmu.Pitching.Outs = 108; sangmu.Pitching.K = 35; sangmu.Pitching.ER = 12;
        sangmu.ClubSplit(1).AddPitching(arm, game.Date, 19);
        farm.SangmuPlayers.Add(pitcher, sangmu);
        float originalWar = new LeagueWarModel(old).War(seasonHitter);
        float originalCareerWar = new CareerWarContext(s.League).TotalWar(hitter);
        hitter.LegacySon=pitcher; pitcher.LegacyFather=hitter; // preserve cycles too
        hitter.OverTenWar=true;
        var article = s.Newsroom.Publish(game.Date, NewsCategory.League, "통산 기록 보존", "역사 경기"+new string('가',3000), 0, game: game, player: hitter);
        // Old wire schema, followed by automatic archive conversion at load.
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV54ForTest(s));
        var legacyGame = legacy.League.Seasons[0].Schedule[0];
        Check(legacyGame.IsArchived, "v54 완료 시즌 보관 마이그레이션");
        CompareArchivedDetails(game, legacyGame);
        // New schema should preserve historical detail and the original BallGame
        // identity (including news links), while leaving live games unarchived.
        var payload = GameSaveStore.Encode(s);
        var reflectionPayload = GameSaveStore.EncodeReflectionForTest(s);
        Check(Inflate(payload).SequenceEqual(Inflate(reflectionPayload)), "직접 직렬화와 리플렉션의 정확한 wire 일치");
        var slowReader = GameSaveStore.DecodeReflectionForTest(payload);
        var fastReader = GameSaveStore.Decode(reflectionPayload);
        Check(Inflate(GameSaveStore.EncodeReflectionForTest(slowReader)).SequenceEqual(Inflate(GameSaveStore.EncodeReflectionForTest(fastReader))),
            "직접/기존 불러오기 경로의 전체 상태 일치");
        Check(game.IsArchived && futureGame.IsArchived && !s.League.Current.Schedule[0].IsArchived, "완료 시즌만 경량화");
        Check(game.HomeBatters[0].Player == hitter && old.Record(hitter).Batting.H == 3, "보관 후 기존 참조 및 시즌 성적 보존");
        Check(old.SeasonRecordsArchived && farm.SeasonRecordsArchived && !s.League.Current.SeasonRecordsArchived &&
            old.ArchivedRecordCount == 2 && farm.ArchivedRecordCount == 2 && old.ArchivedRecordBytes > 0,
            "완료 시즌 선수 기록만 압축 (1군, 2군, 상무)");
        CompareSeasonRecord(seasonHitter, old.Record(hitter));
        CompareSeasonRecord(seasonPitcher, old.Record(pitcher));
        CompareSeasonRecord(sangmu, farm.SangmuRecord(pitcher));
        Check(Math.Abs(originalWar - new LeagueWarModel(old).War(old.Record(hitter))) < .00001f &&
            Math.Abs(originalCareerWar - new CareerWarContext(s.League).TotalWar(hitter)) < .00001f, "압축 전후 시즌·통산 WAR 동일");
        var restored = GameSaveStore.Decode(payload);
        var archive = restored.League.Seasons[0].Schedule[0];
        CompareArchivedDetails(game, archive);
        Check(archive.IsArchived && restored.League.Futures.Seasons[0].Schedule[0].IsArchived &&
            restored.League.Futures.Seasons[0].Schedule[0].HomeBatters[0].H == 1, "1·2군 보관 형식 복원");
        Check(ReferenceEquals(restored.Newsroom.Articles.Single(a => a.Id == article.Id).Game, archive) &&
            ReferenceEquals(restored.League.Seasons[0].Record(archive.HomeBatters[0].Player).Player, archive.HomeBatters[0].Player),
            "과거 뉴스, 경기, 선수 및 시즌 기록의 동일 객체 참조");
        var restoredOld = restored.League.Seasons[0];
        var restoredHitter = archive.HomeBatters[0].Player;
        var restoredPitcher = archive.AwayPitchers[0].Player;
        CompareSeasonRecord(seasonHitter, restoredOld.Record(restoredHitter));
        CompareSeasonRecord(seasonPitcher, restoredOld.Record(restoredPitcher));
        CompareSeasonRecord(sangmu, restored.League.Futures.Seasons[0].SangmuRecord(restoredPitcher));
        Check(restoredOld.SeasonRecordsArchived && restoredOld.PlayerKeys.Contains(restoredHitter) &&
            restoredOld.Record(restoredHitter).ClubSplits[1].Batting.Player == restoredHitter &&
            Math.Abs(originalWar - new LeagueWarModel(restoredOld).War(restoredOld.Record(restoredHitter))) < .00001f,
            "압축된 시즌 기록과 이적 구단별 성적, 선수 참조 및 WAR 복원");
        var from59 = GameSaveStore.Decode(GameSaveStore.EncodeV59ForTest(s));
        var old59 = from59.League.Seasons[0];
        Check(old59.SeasonRecordsArchived, "v59 전체 선수 기록 자동 압축 마이그레이션");
        CompareSeasonRecord(seasonHitter, old59.Record(old59.Schedule[0].HomeBatters[0].Player));
        Check(archive.HomeBatters[0].Player.OverTenWar&&ReferenceEquals(archive.HomeBatters[0].Player.LegacySon,archive.AwayPitchers[0].Player)&&
            ReferenceEquals(archive.AwayPitchers[0].Player.LegacyFather,archive.HomeBatters[0].Player),"선수 칭호와 가족 순환 참조 유지");
        Check(restored.Newsroom.Articles.Single(a=>a.Id==article.Id).Body==article.Body,"긴 유니코드 기사 유지");
        CompareDetailFields(game.Business,archive.Business);
        CompareDetailFields(game.Environment,archive.Environment);
        // Even after repeated accesses/save, archive remains canonical.
        var again = GameSaveStore.Decode(GameSaveStore.Encode(restored)).League.Seasons[0].Schedule[0];
        CompareArchivedDetails(game, again);
        var legacyAgain = GameSaveStore.Decode(GameSaveStore.EncodeV54ForTest(restored)).League.Seasons[0].Schedule[0];
        CompareArchivedDetails(game, legacyAgain);

        // v58 inline archive migration and the actual v59 incremental disk slot.
        var version58 = GameSaveStore.Decode(GameSaveStore.EncodeV58ForTest(s));
        CompareArchivedDetails(game, version58.League.Seasons[0].Schedule[0]);
        Check(GameSaveStore.HistoricalArchiveStateForTest(version58) == (2, 0), "v58 inline archive migration");
        string folder = Path.Combine(Path.GetTempPath(), "BD-SeasonArchive-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Check(GameSaveStore.TrySaveForTest(folder, 0, version58, out string err), "Split autosave: " + err);
            string archiveFolder = Path.Combine(folder, "archives-v1");
            var archiveFiles = Directory.GetFiles(archiveFolder, "*.bdarc").OrderBy(x => x).ToArray();
            Check(archiveFiles.Length == 2 && GameSaveStore.HistoricalArchiveStateForTest(version58) == (0, 2),
                "One immutable chunk per closed major/farm season; release packed arrays");
            Check(GameSaveStore.TryLoadForTest(folder, 0, false, out var disk, out err), "Split load: " + err);
            Check(GameSaveStore.HistoricalArchiveStateForTest(disk) == (0, 2), "Load only slice references, not packed games");
            var diskGame = disk.League.Seasons[0].Schedule[0];
            CompareArchivedDetails(legacyGame, diskGame);
            Check(ReferenceEquals(disk.Newsroom.Articles.Single(a => a.Id == article.Id).Game, diskGame) &&
                ReferenceEquals(disk.League.Seasons[0].Record(diskGame.HomeBatters[0].Player).Player, diskGame.HomeBatters[0].Player),
                "Preserve actual player and news references across lazy loading");
            CompareArchivedDetails(legacyGame, GameSaveStore.Decode(GameSaveStore.EncodeV58ForTest(disk)).League.Seasons[0].Schedule[0]);
            foreach (string file in archiveFiles) File.SetLastWriteTimeUtc(file, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            var stamps = archiveFiles.Select(File.GetLastWriteTimeUtc).ToArray();
            Check(GameSaveStore.TrySaveForTest(folder, 0, disk, out err), "Second incremental autosave: " + err);
            Check(Directory.GetFiles(archiveFolder, "*.bdarc").OrderBy(x => x).SequenceEqual(archiveFiles) &&
                archiveFiles.Select(File.GetLastWriteTimeUtc).SequenceEqual(stamps), "Unchanged closed seasons are never rewritten");
            Check(GameSaveStore.TryLoadForTest(folder, 0, true, out var backup, out err), "Split rollback: " + err);
            CompareArchivedDetails(legacyGame, backup.League.Seasons[0].Schedule[0]);

            // A manual slot remains a portable full backup even after an autosave.
            Check(GameSaveStore.TrySaveForTest(folder, 1, disk, out err), "Portable manual save: " + err);
            string missing = archiveFiles[0];
            byte[] good = File.ReadAllBytes(missing);
            File.Move(missing, missing + ".hold");
            Check(!GameSaveStore.TryLoadForTest(folder, 0, false, out _, out _), "Reject a missing archive");
            Check(GameSaveStore.TryLoadForTest(folder, 1, false, out var portable, out err), "Manual slot independent of archive: " + err);
            CompareArchivedDetails(legacyGame, portable.League.Seasons[0].Schedule[0]);
            File.Move(missing + ".hold", missing);
            var damaged = (byte[])good.Clone(); damaged[damaged.Length / 2] ^= 0x44;
            File.WriteAllBytes(missing, damaged);
            Check(!GameSaveStore.TryLoadForTest(folder, 0, false, out _, out _), "Reject corrupt archive of identical size");
            File.WriteAllBytes(missing, good);
            Check(GameSaveStore.TryLoadForTest(folder, 0, false, out var repaired, out err), "Restore valid archive: " + err);
            CompareArchivedDetails(legacyGame, repaired.League.Seasons[0].Schedule[0]);
        }
        finally { Directory.Delete(folder, true); }
    }

    private static void CompareSeasonRecord(SeasonPlayerRecord a, SeasonPlayerRecord b)
    {
        Check(a != null && b != null, "선수 시즌 기록 존재");
        foreach (var field in typeof(SeasonPlayerRecord).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
        {
            var x = field.GetValue(a); var y = field.GetValue(b);
            if (x is PlayerData p) Check(y is PlayerData q && p.Name == q.Name, "시즌 선수 참조");
            else if (x is BattingLine || x is PitchingLine) CompareDetailFields(x,y);
            else if (x is System.Collections.Generic.Dictionary<string,int> pos)
                Check(y is System.Collections.Generic.Dictionary<string,int> otherPositions && pos.SequenceEqual(otherPositions), "수비 포지션 아웃 보존");
            else if (x is System.Collections.Generic.Dictionary<string,FieldingLine> defense)
            {
                var otherDefense = (System.Collections.Generic.Dictionary<string,FieldingLine>)y;
                Check(otherDefense != null && defense.Keys.SequenceEqual(otherDefense.Keys), "수비 포지션 기록 키 보존");
                foreach (var entry in defense) CompareDetailFields(entry.Value,otherDefense[entry.Key]);
            }
            else if (x is System.Collections.Generic.Dictionary<int,ClubSeasonSplit> splits)
            {
                var otherSplits = (System.Collections.Generic.Dictionary<int,ClubSeasonSplit>)y;
                Check(otherSplits != null && splits.Keys.SequenceEqual(otherSplits.Keys), "구단별 기록 키 보존");
                foreach (var entry in splits)
                {
                    var l = entry.Value; var r = otherSplits[entry.Key];
                    Check(l.ClubId == r.ClubId && l.BattingGames == r.BattingGames && l.PitchingGames == r.PitchingGames &&
                        l.LastGameDate == r.LastGameDate && l.LastJerseyNumber == r.LastJerseyNumber, "구단별 출장·등번호 보존");
                    CompareDetailFields(l.Batting,r.Batting); CompareDetailFields(l.Pitching,r.Pitching);
                }
            }
            else Check(Equals(x,y), "시즌 필드 일치: " + field.Name);
        }
    }

    [MenuItem("Baseball Dynasty/Tests/Archived Season Record Cache")]
    public static void VerifyRecordCacheBound()
    {
        var s = new GameSession();
        var p = s.Roster.FirstTeam.First();
        int year = s.League.Current.Year;
        for (int i = 2; i <= 8; i++)
        {
            var season = new LeagueSeason(year-i,s.League.Clubs);
            var farm = new LeagueSeason(year-i,s.League.Clubs,null,true);
            season.Schedule.Clear(); farm.Schedule.Clear();
            season.Players.Add(p,new SeasonPlayerRecord { Player=p, BattingGames=i });
            s.League.Seasons.Insert(0,season); s.League.Futures.Seasons.Insert(0,farm);
        }
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var player = restored.Roster.FirstTeam.First();
        int cacheBefore = GameSaveStore.HistoricalRecordCacheCountForTest();
        foreach (var season in restored.League.Seasons.Where(y=>y.SeasonRecordsArchived))
        {
            Check(season.PlayerKeys.Single()==player && season.Record(player).BattingGames==year-season.Year,
                "인덱스와 선수 한 행 지연 복원");
        }
        Check(GameSaveStore.HistoricalRecordCacheCountForTest()==cacheBefore,"단일 조회는 전체 시즌 캐시를 만들지 않는다");
        foreach (var season in restored.League.Seasons.Where(y=>y.SeasonRecordsArchived))
        {
            Check(season.Players.Count==1 && season.Players[player].BattingGames==year-season.Year,"전체 시즌 지연 복원");
            Check(GameSaveStore.HistoricalRecordCacheCountForTest()<=3,"전역 시즌 캐시 최대 3개");
        }
    }

    private static byte[] Inflate(byte[] compressed)
    {
        using var input=new System.IO.MemoryStream(compressed,false);
        using var zip=new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress);
        using var output=new System.IO.MemoryStream();
        zip.CopyTo(output);
        return output.ToArray();
    }

    private static void CompareArchivedDetails(BallGame a, BallGame b)
    {
        Check(a.HomeRuns == b.HomeRuns && a.AwayRuns == b.AwayRuns &&
            a.AwayInnings.SequenceEqual(b.AwayInnings) && a.HomeInnings.SequenceEqual(b.HomeInnings), "이닝 스코어 보존");
        Check(a.HomeBatters.Count == b.HomeBatters.Count && a.AwayPitchers.Count == b.AwayPitchers.Count &&
            a.AwayBatters.Count == b.AwayBatters.Count && a.HomePitchers.Count == b.HomePitchers.Count, "박스스코어 행 수");
        CompareDetailFields(a.HomeBatters[0], b.HomeBatters[0]);
        CompareDetailFields(a.AwayPitchers[0], b.AwayPitchers[0]);
        CompareDetailFields(a.TacticalReport.Away, b.TacticalReport.Away);
        CompareDetailFields(a.TacticalReport.Home, b.TacticalReport.Home);
        Check(a.TacticalReport.Events.Count == b.TacticalReport.Events.Count, "전술 이벤트 수");
        CompareDetailFields(a.TacticalReport.Events[0], b.TacticalReport.Events[0]);
    }

    private static void CompareDetailFields(object a, object b)
    {
        Check(a != null && b != null && a.GetType() == b.GetType(), "상세 기록 종류");
        foreach (var field in a.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
        {
            var x = field.GetValue(a); var y = field.GetValue(b);
            if (x is PlayerData p) Check(y is PlayerData q && p.Name == q.Name, "선수 참조: " + field.Name);
            else if (x is FieldingLine) CompareDetailFields(x, y);
            else Check(Equals(x, y), "보관 필드 일치: " + field.Name);
        }
    }

    private static GameSession RoundTrip(GameSession original)
    {
        var clone = GameSaveStore.Decode(GameSaveStore.Encode(original));
        Check(!ReferenceEquals(original, clone), "독립된 세션");
        Check(ReferenceEquals(clone.Roster, clone.League.Clubs[0].Roster), "소속 선수단 공유");
        Check(ReferenceEquals(clone.Injuries, clone.League.Injuries), "부상 공유");
        Check(ReferenceEquals(clone.RosterManagement.Futures, clone.League.Futures), "퓨처스 참조");
        Check(ReferenceEquals(clone.Facilities, clone.Finance.Facilities), "시설과 재무 연결");
        foreach (var season in clone.League.Seasons.Concat(clone.League.Futures.Seasons))
        {
            foreach (var entry in season.Players) Check(ReferenceEquals(entry.Key, entry.Value.Player), "선수 기록 키의 동일 참조");
            foreach (var game in season.Schedule.Where(g => g.Played && !g.Forfeit))
                foreach (var line in game.AwayBatters.Concat(game.HomeBatters))
                    Check(ReferenceEquals(season.Record(line.Player)?.Player, line.Player), "박스스코어와 시즌 기록 연결");
        }
        Compare(original, clone);
        return clone;
    }
    private static void Compare(GameSession a, GameSession b)
    {
        Check(a.Calendar.CurrentDate == b.Calendar.CurrentDate && Math.Abs(a.Finance.CashEok - b.Finance.CashEok) < 0.001f, "일정과 재무");
        Check(a.Board.Mandates.Count == b.Board.Mandates.Count && a.Board.Reviews.Count == b.Board.Reviews.Count && Math.Abs(a.Board.Trust - b.Board.Trust) < .001f, "모기업 평가 복원");
        Check(a.Newsroom.Articles.Count == b.Newsroom.Articles.Count && a.Newsroom.Decisions.Count == b.Newsroom.Decisions.Count && Math.Abs(a.Newsroom.PublicApproval - b.Newsroom.PublicApproval) < .001f, "뉴스·이슈 기록 복원");
        Check(a.Injuries.History.Count == b.Injuries.History.Count, "부상 기록");
        Check(a.Clubhouse.History.Count == b.Clubhouse.History.Count && Math.Abs(ClubhouseData.Cohesion(a.Roster) - ClubhouseData.Cohesion(b.Roster)) < .001f, "선수단 심리 복원");
        Check(a.Rivals.Reports.Count == b.Rivals.Reports.Count && a.Rivals.Moves.Count == b.Rivals.Moves.Count &&
            a.Trades.Clubs.Zip(b.Trades.Clubs, (x, y) => Math.Abs(x.CashEok - y.CashEok) < .001f && x.Strategy == y.Strategy).All(x => x), "상대 구단 자동 운영");
        Check(a.RosterManagement.History.Count == b.RosterManagement.History.Count, "선수단 운영 이력");
        string Signature(LeagueSeason s) => string.Join("|", s.Schedule.Where(g => g.Played).Select(g => g.Date.Ticks + ":" + g.AwayRuns + ":" + g.HomeRuns + ":" + (g.TacticalReport?.Events.Count ?? 0)));
        Check(Signature(a.League.Current) == Signature(b.League.Current) && Signature(a.League.Futures.Current) == Signature(b.League.Futures.Current), "경기 결과");
    }
    private static void Advance(GameSession s)
    {
        SeasonTurnRunner.Advance(s);
    }
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("Save test failed: " + label);
    }
}
#endif
