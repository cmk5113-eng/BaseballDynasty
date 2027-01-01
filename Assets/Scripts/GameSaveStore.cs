using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed class SaveSlotInfo
    {
        public int Slot, Version;
        public bool Backup, Exists, Valid;
        public string ClubName, OwnerName, Difficulty, Error;
        public DateTime GameDate, SavedUtc;
        public float CashEok;
        public string Label => Slot == GameSaveStore.IronmanSlot ? "다이너스티 철인" : Slot == 0 ? "자동 저장" : "슬롯 " + Slot;
    }

    public static class GameSaveStore
    {
        public const int ManualSlots = 3;
        public const int IronmanSlot = ManualSlots + 1;
        public const int FormatVersion = 65;
        private static bool Supported(int version) => version == 1 || version == 2 || version == 3 || version == 4 || version == 5 || version == 6 || version == 7 || version == 8 || version == 9 || version == 10 || version == 11 || version == 12 || version == 13 || version == 14 || version == 15 || version == 16 || version == 17 || version == 18 || version == 19 || version == 20 || version == 21 || version == 22 || version == 23 || version == 24 || version == 25 || version == 26 || version == 27 || version == 28 || version == 29 || version == 30 || version == 31 || version == 32 || version == 33 || version == 34 || version == 35 || version == 36 || version == 37 || version == 38 || version == 39 || version == 40 || version == 41 || version == 42 || version == 43 || version == 44 || version == 45 || version == 46 || version == 47 || version == 48 || version == 49 || version == 50 || version == 51 || version == 52 || version == 53 || version == 54 || version == 55 || version == 56 || version == 57 || version == 58 || version == 59 || version == 60 || version == 61 || version == 62 || version == 63 || version == 64 || version == FormatVersion;
        private const uint Magic = 0x42534431; // BSD1
        private const int EndMarker = 0x19BD2027;
        private const int MaxPayload = 256 * 1024 * 1024;
        private const int DigestSize = 32;
        private const int FileBufferSize = 256 * 1024;
        // Diagnostics distinguish graph/codec time from verification and physical
        // file commit. They never participate in saved game state.
        internal sealed class StorageTiming
        {
            public double PrepareMs, GraphMs, HashMs, RepairMs, CommitMs, MigrationMs, ArchiveMs;
            public int NewArchiveChunks;
            public long NewArchiveBytes;
        }
        internal static StorageTiming LastSaveTiming { get; private set; }
        internal static StorageTiming LastLoadTiming { get; private set; }
        private static readonly UTF8Encoding Encoding = new UTF8Encoding(false, true);
        // A file already written successfully by this process (validated model +
        // checked encoder), or fully decoded by ReadSlot, need not be decoded
        // again merely to make a backup. Re-read and hash its actual bytes.
        private sealed class KnownSave
        {
            public SaveSlotInfo Header;
            public byte[] Digest;
            public int Length;
            public HistoricalArchiveChunk[] Chunks;
            public string IronmanRunId;
            public int IronmanRevision;
        }
        private static readonly Dictionary<string, KnownSave> KnownSaves = new(StringComparer.Ordinal);

        private static void RememberSave(string path, SaveSlotInfo header, byte[] digest, int length, GameSession session, bool split = true)
        {
            // Bounded cache: only a small fingerprint, never a save graph or a payload.
            if (KnownSaves.Count >= 32 && !KnownSaves.ContainsKey(path)) KnownSaves.Clear();
            KnownSaves[path] = new KnownSave { Header = header, Digest = digest, Length = length,
                Chunks = split ? HistoricalArchiveStore.Chunks(session) : Array.Empty<HistoricalArchiveChunk>(),
                IronmanRunId=session.IronmanRunId,IronmanRevision=session.IronmanRevision };
        }

        private static bool MatchesKnownSave(string path, SaveSlotInfo header, byte[] digest, int length)
        {
            if (!KnownSaves.TryGetValue(path, out var known)) return false;
            var prior = known.Header;
            return known.Length == length && known.Digest.SequenceEqual(digest) &&
                prior.Version == header.Version && prior.ClubName == header.ClubName &&
                prior.OwnerName == header.OwnerName && prior.Difficulty == header.Difficulty &&
                prior.GameDate.ToBinary() == header.GameDate.ToBinary() &&
                prior.SavedUtc.ToBinary() == header.SavedUtc.ToBinary() && prior.CashEok.Equals(header.CashEok);
        }
        public static string DirectoryPath => Path.Combine(Application.persistentDataPath, "BaseballDynasty", "Saves");

        // 슬롯 번호만 경로에 허용한다. 구단명이나 외부 파일 경로를 사용하지 않는다.
        private static string SlotPath(int slot, bool backup, string directory = null)
        {
            if (slot < 0 || slot > IronmanSlot) throw new ArgumentOutOfRangeException(nameof(slot));
            if(slot==IronmanSlot&&backup)throw new InvalidOperationException("철인 모드는 이전 저장을 불러올 수 없습니다.");
            string name = slot == IronmanSlot ? "ironman.bdsv" : slot == 0 ? "auto.bdsv" : "slot" + slot + ".bdsv";
            return Path.Combine(directory ?? DirectoryPath, name + (backup ? ".bak" : ""));
        }

        private static void ValidateSession(GameSession session)
        {
            if (session == null || session.Calendar == null || session.Roster == null || session.Finance == null ||
                session.Finance.Budget == null || session.Finance.FACompensationReceipts == null || session.Staff == null || session.League == null || session.League.MatchSupport == null || session.Trades == null || session.Injuries == null ||
                session.Business == null || session.Facilities == null || session.RosterManagement == null || session.RosterManagement.Development == null || session.RosterManagement.Development.Support == null || session.RosterManagement.SalaryNegotiations == null ||
                session.Draft == null || session.FreeAgents == null || session.FreeAgents.PendingCompensations == null || session.Tryouts == null || session.Tryouts.Supply == null || session.ForeignMarket == null || session.Career == null || session.Rivals == null || session.Clubhouse == null || session.Newsroom == null || session.Board == null || session.Scouting == null || session.Delegation == null || session.International == null || session.WorldCup == null || session.Overseas == null || session.Owner == null || !session.Owner.IsValid() || session.Tutorial == null || !session.Tutorial.IsValid() ||
                string.IsNullOrWhiteSpace(session.ClubName) || session.League.Clubs.Count != 10 ||
                session.Trades.Clubs.Count != 9 || session.League.Seasons.Count == 0 || session.League.Futures == null ||
                session.League.Futures.Seasons.Count != session.League.Seasons.Count)
                throw new InvalidDataException("구단 운영 데이터가 누락되었습니다.");
            if(!Guid.TryParseExact(session.OwnerCampaignId,"N",out _)) throw new InvalidDataException("구단주 도전 식별자가 유효하지 않습니다.");
            if(session.IsIronman)
            {
                if(!Guid.TryParseExact(session.IronmanRunId,"N",out _)||session.IronmanRevision<0||
                   session.Calendar.CurrentDate>DynastyEnding.EndDateFor(session))
                    throw new InvalidDataException("철인 모드의 도전 식별자 또는 진행 기간이 유효하지 않습니다.");
            }
            else if(session.IronmanRevision!=0)throw new InvalidDataException("일반 모드에 철인 저장 번호가 있습니다.");
            if (session.Facilities.Management == null || session.Facilities.Management.Policies == null || session.Facilities.Management.Rivals == null || session.Facilities.Management.StadiumBusiness == null ||
                session.Facilities.StadiumBusiness.Portfolios == null || session.Facilities.StadiumBusiness.Memorials == null ||
                session.Business.Clubs.Count != 10 || session.Business.Clubs.Any(c => c.Community == null))
                throw new InvalidDataException("시설 관리 또는 팬 데이터가 누락되었습니다.");
            if (session.Uniforms != null && !session.Uniforms.IsValid()) throw new InvalidDataException("유니폼 디자인 데이터가 유효하지 않습니다.");
            if (float.IsNaN(session.Finance.CashEok) || float.IsInfinity(session.Finance.CashEok) ||
                session.Trades.Clubs.Any(c => float.IsNaN(c.CashEok) || float.IsInfinity(c.CashEok)))
                throw new InvalidDataException("구단 현금 데이터가 유효하지 않습니다.");
            if (!ReferenceEquals(session.Roster, session.League.Clubs[0].Roster) ||
                !ReferenceEquals(session.League.Injuries, session.Injuries) ||
                !ReferenceEquals(session.RosterManagement.Injuries, session.Injuries) ||
                !ReferenceEquals(session.Trades.Injuries, session.Injuries) ||
                !ReferenceEquals(session.RosterManagement.Futures, session.League.Futures) ||
                !ReferenceEquals(session.RosterManagement.RenewalLeague, session.League) ||
                !ReferenceEquals(session.League.Facilities, session.Facilities) ||
                !ReferenceEquals(session.Finance.Facilities, session.Facilities) ||
                !ReferenceEquals(session.Finance.Business, session.Business) ||
                !ReferenceEquals(session.League.Business, session.Business))
                throw new InvalidDataException("구단 데이터의 공유 참조가 일치하지 않습니다.");
            for (int i = 1; i < session.League.Clubs.Count; i++)
            {
                var club = session.League.Clubs[i];
                var rival = session.Trades.Clubs[i - 1];
                if (club.Id != i || !ReferenceEquals(club.Rival, rival) || !ReferenceEquals(club.Roster, rival.Roster))
                    throw new InvalidDataException("리그와 이적시장 구단의 소속 정보가 일치하지 않습니다.");
            }
            foreach (var club in session.League.Clubs)
            {
                if (club.Roster.RetiredNumbers == null || club.Roster.RetiredNumbers.Any(n => n < 1 || n > 99) ||
                    club.Roster.RetiredNumbers.Distinct().Count() != club.Roster.RetiredNumbers.Count ||
                    RosterManagement.Players(club.Roster).Any(p => p.Retired || club.Roster.RetiredNumbers.Contains(p.JerseyNumber)))
                    throw new InvalidDataException("은퇴 또는 영구결번 선수단 정보가 일치하지 않습니다.");
            }
            if (session.League.Clubs[0].Id != 0 || session.League.Clubs[0].Rival != null ||
                session.League.Clubs.Select(c => c.OriginalIndex).Distinct().Count() != 10 ||
                session.League.Clubs.Any(c => c.OriginalIndex < 0 || c.OriginalIndex >= 10) ||
                session.Facilities.BaseStadiumSeats <= 0)
                throw new InvalidDataException("구단 선택 또는 홈구장 정보가 일치하지 않습니다.");
            for (int i = 0; i < session.League.Seasons.Count; i++)
                if (session.League.Seasons[i].Year != session.League.Futures.Seasons[i].Year)
                    throw new InvalidDataException("1군과 2군 시즌이 일치하지 않습니다.");
            if(!session.Overseas.Valid(session))throw new InvalidDataException("해외 진출 선수 소속 정보가 일치하지 않습니다.");
            if (session.Calendar.CurrentDate != session.Injuries.Cursor || session.Calendar.CurrentDate != session.Facilities.CurrentDate ||
                session.Calendar.CurrentDate != session.Business.Cursor)
                throw new InvalidDataException("일정 정산이 끝난 다음 저장할 수 있습니다.");
        }

        // 바이너리 + GZip. 슬롯은 임시 파일에 스트리밍하며 완성/검증 후에만 교체한다.
        public static byte[] Encode(GameSession session) => EncodeVersion(session, FormatVersion);
#if UNITY_EDITOR
        // 에디터 마이그레이션 점검용: v0.19 필드 구조의 테스트 페이로드만 생성한다.
        public static byte[] EncodeLegacyForTest(GameSession session) => EncodeVersion(session, 1);
        public static byte[] EncodeV2ForTest(GameSession session) => EncodeVersion(session, 2);
        public static byte[] EncodeV3ForTest(GameSession session) => EncodeVersion(session, 3);
        public static byte[] EncodeV4ForTest(GameSession session) => EncodeVersion(session, 4);
        public static byte[] EncodeV5ForTest(GameSession session) => EncodeVersion(session, 5);
        public static byte[] EncodeV6ForTest(GameSession session) => EncodeVersion(session, 6);
        public static byte[] EncodeV7ForTest(GameSession session) => EncodeVersion(session, 7);
        public static byte[] EncodeV8ForTest(GameSession session) => EncodeVersion(session, 8);
        public static byte[] EncodeV9ForTest(GameSession session) => EncodeVersion(session, 9);
        public static byte[] EncodeV10ForTest(GameSession session) => EncodeVersion(session, 10);
        public static byte[] EncodeV11ForTest(GameSession session) => EncodeVersion(session, 11);
        public static byte[] EncodeV12ForTest(GameSession session) => EncodeVersion(session, 12);
        public static byte[] EncodeV13ForTest(GameSession session) => EncodeVersion(session, 13);
        public static byte[] EncodeV14ForTest(GameSession session) => EncodeVersion(session, 14);
        public static byte[] EncodeV15ForTest(GameSession session) => EncodeVersion(session, 15);
        public static byte[] EncodeV16ForTest(GameSession session) => EncodeVersion(session, 16);
        public static byte[] EncodeV17ForTest(GameSession session) => EncodeVersion(session, 17);
        public static byte[] EncodeV18ForTest(GameSession session) => EncodeVersion(session, 18);
        public static byte[] EncodeV19ForTest(GameSession session) => EncodeVersion(session, 19);
        public static byte[] EncodeV20ForTest(GameSession session) => EncodeVersion(session, 20);
        public static byte[] EncodeV21ForTest(GameSession session) => EncodeVersion(session, 21);
        public static byte[] EncodeV22ForTest(GameSession session) => EncodeVersion(session, 22);
        public static byte[] EncodeV23ForTest(GameSession session) => EncodeVersion(session, 23);
        public static byte[] EncodeV24ForTest(GameSession session) => EncodeVersion(session, 24);
        public static byte[] EncodeV25ForTest(GameSession session) => EncodeVersion(session, 25);
        public static byte[] EncodeV26ForTest(GameSession session) => EncodeVersion(session, 26);
        public static byte[] EncodeV27ForTest(GameSession session) => EncodeVersion(session, 27);
        public static byte[] EncodeV28ForTest(GameSession session) => EncodeVersion(session, 28);
        public static byte[] EncodeV29ForTest(GameSession session) => EncodeVersion(session, 29);
        public static byte[] EncodeV30ForTest(GameSession session) => EncodeVersion(session, 30);
        public static byte[] EncodeV31ForTest(GameSession session) => EncodeVersion(session, 31);
        public static byte[] EncodeV32ForTest(GameSession session) => EncodeVersion(session, 32);
        public static byte[] EncodeV33ForTest(GameSession session) => EncodeVersion(session, 33);
        public static byte[] EncodeV34ForTest(GameSession session) => EncodeVersion(session, 34);
        public static byte[] EncodeV35ForTest(GameSession session) => EncodeVersion(session, 35);
        public static byte[] EncodeV36ForTest(GameSession session) => EncodeVersion(session, 36);
        public static byte[] EncodeV37ForTest(GameSession session) => EncodeVersion(session, 37);
        public static byte[] EncodeV38ForTest(GameSession session) => EncodeVersion(session, 38);
        public static byte[] EncodeV39ForTest(GameSession session) => EncodeVersion(session, 39);
        public static byte[] EncodeV40ForTest(GameSession session) => EncodeVersion(session, 40);
        public static byte[] EncodeV41ForTest(GameSession session) => EncodeVersion(session, 41);
        public static byte[] EncodeV42ForTest(GameSession session) => EncodeVersion(session, 42);
        public static byte[] EncodeV43ForTest(GameSession session) => EncodeVersion(session, 43);
        public static byte[] EncodeV44ForTest(GameSession session) => EncodeVersion(session, 44);
        public static byte[] EncodeV45ForTest(GameSession session) => EncodeVersion(session, 45);
        public static byte[] EncodeV46ForTest(GameSession session) => EncodeVersion(session, 46);
        public static byte[] EncodeV47ForTest(GameSession session) => EncodeVersion(session, 47);
        public static byte[] EncodeV48ForTest(GameSession session) => EncodeVersion(session, 48);
        public static byte[] EncodeV49ForTest(GameSession session) => EncodeVersion(session, 49);
        public static byte[] EncodeV50ForTest(GameSession session) => EncodeVersion(session, 50);
        public static byte[] EncodeV51ForTest(GameSession session) => EncodeVersion(session, 51);
        public static byte[] EncodeV52ForTest(GameSession session) => EncodeVersion(session, 52);
        public static byte[] EncodeV53ForTest(GameSession session) => EncodeVersion(session, 53);
        public static byte[] EncodeV54ForTest(GameSession session) => EncodeVersion(session, 54);
        public static byte[] EncodeV55ForTest(GameSession session) => EncodeVersion(session, 55);
        public static byte[] EncodeV56ForTest(GameSession session) => EncodeVersion(session, 56);
        public static byte[] EncodeV57ForTest(GameSession session) => EncodeVersion(session, 57);
        public static byte[] EncodeV58ForTest(GameSession session) => EncodeVersion(session, 58);
        public static byte[] EncodeV59ForTest(GameSession session) => EncodeVersion(session, 59);
        public static byte[] EncodeV60ForTest(GameSession session) => EncodeVersion(session, 60);
        public static byte[] EncodeV61ForTest(GameSession session) => EncodeVersion(session, 61);
        public static byte[] EncodeV62ForTest(GameSession session) => EncodeVersion(session, 62);
        public static byte[] EncodeV63ForTest(GameSession session) => EncodeVersion(session, 63);
        public static byte[] EncodeV64ForTest(GameSession session) => EncodeVersion(session, 64);
        public static (int Inline, int Disk) HistoricalArchiveStateForTest(GameSession session)
        {
            var games = session.League.Seasons.Concat(session.League.Futures.Seasons)
                .SelectMany(HistoricalGameArchive.Games).Where(g => g.IsArchived).Distinct().ToList();
            return (games.Count(g => g._archiveBytes != null), games.Count(g => g._archiveSlice != null));
        }
        public static byte[] EncodeReflectionForTest(GameSession session) => EncodeVersion(session, FormatVersion, directFields: false);
        public static int HistoricalRecordCacheCountForTest() => HistoricalSeasonRecords.CachedCount;
        public static bool FastLayoutsMatchForTest() => SessionGraph.FastLayoutsMatchForTest(FormatVersion);
        public static GameSession DecodeReflectionForTest(byte[] payload)
        {
            if (payload == null || payload.Length <= 0 || payload.Length > MaxPayload) throw new InvalidDataException("저장 데이터 크기가 잘못되었습니다.");
            using var memory = new MemoryStream(payload, false);
            return DecodePayload(memory, FormatVersion, directFields: false);
        }
#endif
        private static void PrepareEncode(GameSession session, int version)
        {
            ValidateSession(session);
            if (version >= 53) CareerPayHistory.CaptureSession(session, session.Calendar.CurrentDate);
            if (version >= 55) HistoricalGameArchive.ArchiveClosed(session);
        }

        // Hash the compressed bytes while the temporary file is being written.
        // This stream never owns the destination, and never exposes a partially
        // written save. The length and SHA are patched only after GZip closes.
        private sealed class HashingWriteStream : Stream
        {
            private readonly Stream _target;
            private readonly SHA256 _sha = SHA256.Create();
            private long _hashTicks;
            public long BytesWritten { get; private set; }
            public double HashMs => _hashTicks * 1000d / System.Diagnostics.Stopwatch.Frequency;
            public HashingWriteStream(Stream target) { _target = target; }
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => BytesWritten;
            public override long Position { get => BytesWritten; set => throw new NotSupportedException(); }
            public override void Write(byte[] buffer,int offset,int count)
            {
                if(count==0)return;
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                // HashAlgorithm permits the same input/output buffer and offset.
                _sha.TransformBlock(buffer,offset,count,buffer,offset);
                _hashTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-start;
                _target.Write(buffer,offset,count);
                BytesWritten+=count;
            }
            public byte[] Finish()
            {
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                _sha.TransformFinalBlock(Array.Empty<byte>(),0,0);
                var digest=_sha.Hash;
                _hashTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-start;
                return digest;
            }
            public override void Flush() => _target.Flush();
            public override int Read(byte[] buffer,int offset,int count) => throw new NotSupportedException();
            public override long Seek(long offset,SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            protected override void Dispose(bool disposing)
            {
                if(disposing)_sha.Dispose();
                base.Dispose(disposing);
            }
        }

        private static (long Length,byte[] Digest,double HashMs) WriteSlotPayload(Stream stream,GameSession session,bool fast,string archiveDirectory)
        {
            using var output=new HashingWriteStream(stream);
            WriteCompressedPayload(output,session,FormatVersion,fast,archiveDirectory: archiveDirectory);
            byte[] digest=output.Finish();
            return (output.BytesWritten,digest,output.HashMs);
        }

        private static void WriteCompressedPayload(Stream destination, GameSession session, int version,
            bool fast, bool directFields = true, string archiveDirectory = null)
        {
            // The compressor writes directly to its destination. It must not close
            // the container stream: the slot header is finalized after compression.
            using var zip = new GZipStream(destination, fast ? System.IO.Compression.CompressionLevel.Fastest : System.IO.Compression.CompressionLevel.Optimal, true);
            using var buffer = new BufferedStream(zip, 64 * 1024);
            using var writer = new BinaryWriter(buffer, Encoding, true);
            writer.Write(version);
            SessionGraph.Write(writer, session, version, directFields, archiveDirectory);
            writer.Write(EndMarker);
        }

        private static byte[] EncodeVersion(GameSession session, int version, bool fast = false, bool directFields = true)
        {
            PrepareEncode(session, version);
            using var memory = new MemoryStream();
            WriteCompressedPayload(memory, session, version, fast, directFields);
            if (memory.Length > MaxPayload && fast)
            {
                memory.SetLength(0); memory.Position = 0;
                WriteCompressedPayload(memory, session, version, false, directFields);
            }
            if (memory.Length <= 0 || memory.Length > MaxPayload) throw new InvalidDataException("저장 파일의 크기 제한을 초과했습니다.");
            return memory.ToArray();
        }

        public static GameSession Decode(byte[] payload, int expectedVersion = 0)
        {
            if (payload == null || payload.Length <= 0 || payload.Length > MaxPayload) throw new InvalidDataException("저장 데이터 크기가 잘못되었습니다.");
            using var memory = new MemoryStream(payload, false);
            return DecodePayload(memory, expectedVersion);
        }

        private static GameSession DecodePayload(Stream compressed, int expectedVersion, StorageTiming timing = null, bool directFields = true, string archiveDirectory = null)
        {
            var clock = timing == null ? null : System.Diagnostics.Stopwatch.StartNew();
            using var zip = new GZipStream(compressed, CompressionMode.Decompress, true);
            using var buffer = new BufferedStream(zip, 64 * 1024);
            using var reader = new BinaryReader(buffer, Encoding, true);
            int version = reader.ReadInt32();
            if (!Supported(version) || (expectedVersion != 0 && expectedVersion != version))
                throw new InvalidDataException("이 버전의 저장 데이터는 지원하지 않습니다.");
            var session = SessionGraph.Read(reader, version, directFields, archiveDirectory);
            if (session?.Finance != null)
            {
                session.Finance.DifficultySession = session;
                if(version<50)
                {
                    session.Finance.FACompensationReceipts=new System.Collections.Generic.List<FACompensationReceipt>();
                    session.Finance.FACompensationTrackingSince=session.Calendar!=null?session.Calendar.CurrentDate.Date:default;
                }
            }
            if (reader.ReadInt32() != EndMarker || buffer.ReadByte() != -1) throw new InvalidDataException("저장 파일의 끝부분이 손상되었습니다.");
            if (clock != null) { timing.GraphMs = clock.Elapsed.TotalMilliseconds; clock.Restart(); }
            if (version < 56)
            {
                // Legacy facilities begin in good condition; don't impose decades of
                // unrecorded neglect or award historical championships a second time.
                session.Facilities.Management = new FacilityManagement(session.Calendar.CurrentDate);
                session.Business.InitializeLegacyCommunity();
            }
            if (version < 57) session.Facilities.Management.StadiumBusiness = new StadiumBusinessData();
            // Static balance tables are authoritative; historical project levels and paid amounts remain untouched.
            session.Facilities.RefreshDefinitions();
            if (version < 12) { session.RosterManagement.SalaryNegotiations = new SalaryNegotiationData(); session.RosterManagement.RenewalLeague = session.League; }
            if (version == 1) session.UpgradeLegacyCareer();
            if (version < 3) session.Rivals.Initialize(session.Calendar.CurrentDate);
            if (version < 4) session.Clubhouse.Initialize(session, session.Calendar.CurrentDate);
            if (version < 6) session.Newsroom.InitializeLegacy(session, session.Calendar.CurrentDate);
            if (version < 7) session.Board.InitializeLegacy(session, session.Calendar.CurrentDate);
            if (version < 8)
            {
                session.Finance.Budget.TrackingSince = session.Calendar.CurrentDate;
                session.Finance.Budget.Ensure(session.Calendar.CurrentDate.Year, session.Finance.AnnualOperatingBudgetEok);
            }
            if (version < 22)
                foreach (var candidate in session.FreeAgents.Candidates)
                    candidate.PreviousContractEnd = new DateTime(session.FreeAgents.WindowYear - 1, 12, 1);
            if (version < 25)
            {
                foreach (var club in session.League.Clubs) foreach (var p in RosterManagement.Players(club.Roster)) MilitaryRules.Initialize(p);
                foreach (var c in session.FreeAgents.Candidates) MilitaryRules.Initialize(c.Player);
            }
            if (session?.Facilities != null && session.League?.Clubs != null && session.League.Clubs.Count > 0 && string.IsNullOrWhiteSpace(session.Facilities.BaseStadiumCity))
            {
                int index=session.League.Clubs[0].OriginalIndex;
                session.Facilities.BaseStadiumCity=session.Facilities.VenueAt(session.Calendar.CurrentDate)==null?session.HomeCity:
                    index>=0&&index<StartingClubCatalog.All.Count?StartingClubCatalog.Get(index).City:session.HomeCity;
            }
            if (version < 65) session.OwnerCampaignId = OwnerHallOfFame.LegacyCampaignId(session);
            ValidateSession(session);
            session.RosterManagement.NormalizeLegacyRenewals(session.Calendar.CurrentDate);
            if (version < 32) TeamCulture.Capture(session,session.Calendar.CurrentDate);
            if (version < 34) PlayerTitles.Backfill(session,session.Calendar.CurrentDate);
            PlayerTitles.BackfillMajorLeaguers(session);
            if (version < 41)
            {
                // Refine a subset of saved personalities into the new subtypes;
                // keep established morale, trust, relationships and player records intact.
                foreach (var p in session.League.Clubs.SelectMany(c=>RosterManagement.Players(c.Roster))
                    .Concat(session.FreeAgents.Candidates.Select(c=>c.Player)).Distinct())
                    if (p?.Psychology!=null) p.Psychology.Personality=PlayerLifeEvents.ExpandPersonality(p,p.Psychology.Personality);
            }
            if (version < 42) session.Career.Successions = new LegendSuccessionData();
            if(version<43)
            {
                session.Draft.BackfillCombineReports();
                // Old saved scouting reports may contain a former potential/hidden
                // growth estimate. Remove only records for still-unsigned draft players.
                var unsigned=new System.Collections.Generic.HashSet<PlayerData>(session.Draft.Prospects.Concat(session.Draft.PendingProspects()).Select(c=>c.Player));
                foreach(var report in session.Scouting.Reports.Where(r=>unsigned.Contains(r.Player)))
                {
                    report.Potential="비공개";
                    report.Traits="드래프트 관찰 · 신체 기록 및 일화 참조";
                }
            }
            if (version < 48) FinanceData.BackfillFranchiseRegistration(session);
            if (version < 51) CareerWarMilestones.Refresh(session.League);
            if (version < 52)
            {
                session.Finance.DomesticCapBands = new System.Collections.Generic.Dictionary<int, DomesticCapBand>();
                int year = session.FreeAgents.WindowYear;
                session.Finance.InitializeDomesticCapBand(year, session.League.Clubs.Select(c => c.Roster));
                foreach (var candidate in session.FreeAgents.Candidates)
                    candidate.CounterBids = new System.Collections.Generic.List<FABid>();
            }
            if (version < 53)
            {
                session.Finance.CareerPayTrackingSince = session.Calendar.CurrentDate.Date;
                CareerPayHistory.BackfillFA(session);
                CareerPayHistory.CaptureSession(session, session.Calendar.CurrentDate);
                session.Newsroom.CompactLegacyContractNews(session);
            }
            if (version < 54) session.FreeAgents.BackfillOwnFAContractTotals(session.ClubName);
            session.Staff.SyncRetiredCandidates(session.Career, session.Calendar.CurrentDate);
            // Upgrade legacy full-detail seasons without deleting any statistics.
            // For v55, validate the compact archive shape without expanding old games.
            HistoricalGameArchive.ValidateLoaded(session);
            HistoricalGameArchive.ClearDecodedCaches();
            HistoricalGameArchive.ArchiveClosed(session);
            if (clock != null) timing.MigrationMs = clock.Elapsed.TotalMilliseconds;
            return session;
        }

        private static SaveSlotInfo WriteHeader(BinaryWriter writer, GameSession session)
        {
            // Snapshot the exact header written, including the timestamp; do not
            // retain the live session or rely on filesystem modification times.
            var info = new SaveSlotInfo
            {
                Version = FormatVersion, ClubName = session.ClubName, OwnerName = session.OwnerName,
                Difficulty = session.Difficulty, GameDate = session.Calendar.CurrentDate,
                SavedUtc = DateTime.UtcNow, CashEok = session.Finance.CashEok
            };
            writer.Write(Magic); writer.Write(info.Version);
            SessionGraph.WriteText(writer, info.ClubName);
            SessionGraph.WriteText(writer, info.OwnerName);
            SessionGraph.WriteText(writer, info.Difficulty);
            writer.Write(info.GameDate.ToBinary());
            writer.Write(info.SavedUtc.ToBinary());
            writer.Write(info.CashEok);
            return info;
        }
        private static void ReadHeader(BinaryReader reader, SaveSlotInfo slot)
        {
            if (reader.ReadUInt32() != Magic) throw new InvalidDataException("Baseball Dynasty 저장 파일이 아닙니다.");
            slot.Version = reader.ReadInt32();
            if (!Supported(slot.Version)) throw new InvalidDataException("저장 버전이 현재 게임과 다릅니다.");
            slot.ClubName = SessionGraph.ReadText(reader);
            slot.OwnerName = SessionGraph.ReadText(reader);
            slot.Difficulty = SessionGraph.ReadText(reader);
            slot.GameDate = DateTime.FromBinary(reader.ReadInt64());
            slot.SavedUtc = DateTime.FromBinary(reader.ReadInt64());
            slot.CashEok = reader.ReadSingle();
        }
        public static SaveSlotInfo Inspect(int slot, bool backup = false)
        {
            var info = new SaveSlotInfo { Slot = slot, Backup = backup };
            try
            {
                string path = SlotPath(slot, backup);
                if(slot==IronmanSlot)RecoverIronmanCommit(path);
                info.Exists = File.Exists(path);
                if (!info.Exists) return info;
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var reader = new BinaryReader(stream, Encoding, true);
                ReadHeader(reader, info);
                int size = reader.ReadInt32();
                if (size <= 0 || size > MaxPayload || stream.Length - stream.Position != DigestSize + (long)size)
                    throw new InvalidDataException("저장 파일 길이가 손상되었습니다.");
                info.Valid = true; // 목록 표시용 헤더 검사. 본문 해시와 참조는 실제 불러올 때 검증.
            }
            catch (Exception error) { info.Error = error.Message; info.Valid = false; }
            return info;
        }

        // Always verify length, header and SHA-256 from disk. Only a byte-identical
        // known save can bypass the expensive graph reconstruction. An unknown or
        // modified header/payload must still pass the original full load validation.
        private static bool PayloadIntact(string path, int slot, HashSet<string> checkedArchives)
        {
            try
            {
                using var stream = OpenRead(path);
                VerifyPayload(stream, slot, false, out var info, out var digest, out int length);
                if (MatchesKnownSave(path, info, digest, length))
                {
                    // Slot fingerprint alone is insufficient for split saves.
                    // Re-read referenced chunk hashes before rotating the backup.
                    foreach (var chunk in KnownSaves[path].Chunks)
                        if (checkedArchives == null || !checkedArchives.Contains(chunk.Path)) chunk.Verify(true);
                    return true;
                }
                var loaded = DecodeCheckedPayload(stream, info, archiveDirectory: Path.GetDirectoryName(path));
                RememberSave(path, info, digest, length, loaded);
                return true;
            }
            catch (Exception) { KnownSaves.Remove(path); return false; }
        }

        private static void CommitFile(string temporary, string destination, string backup)
        {
            if (!File.Exists(destination)) { File.Move(temporary, destination); return; }
            try
            {
                File.Replace(temporary, destination, backup);
            }
            catch (PlatformNotSupportedException)
            {
                // 파일 교체 API가 없는 플랫폼에서는 이전 파일을 백업으로 이동한 뒤 교체한다.
                // 교체 실패 시에도 기존 파일은 백업에 남는다.
                string prior = backup + ".prior-" + Guid.NewGuid().ToString("N");
                File.Move(destination, prior);
                try
                {
                    File.Move(temporary, destination);
                }
                catch
                {
                    File.Move(prior, destination);
                    throw;
                }
                try
                {
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Move(prior, backup);
                }
                catch
                {
                    // 새 저장은 완성되었으나 백업 갱신 실패. 이전 저장을 별도 prior 파일에 보존.
                    throw new IOException("새 저장은 기록되었으나 이전 저장의 백업 갱신에 실패했습니다: " + prior);
                }
            }
        }

        // Only a temporary replacement file is permitted as crash recovery. It
        // is never a selectable older checkpoint; restore it only if the destination
        // is absent because an OS without File.Replace was interrupted mid-commit.
        private static void RecoverIronmanCommit(string destination)
        {
            string pending=destination+".replace-pending";
            if(!File.Exists(pending))return;
            if(!File.Exists(destination))File.Move(pending,destination);
            else File.Delete(pending);
        }
        // Recheck the actual current container's header and digest metadata. This
        // catches a stale process or a replaced local file without decoding the
        // entire save on every checkpoint. It is not server-backed anti-tampering.
        private static bool IronmanCheckpointMatches(string path)
        {
            using var stream=OpenRead(path);
            using var reader=new BinaryReader(stream,Encoding,true);
            var header=new SaveSlotInfo { Slot=IronmanSlot };
            ReadHeader(reader,header);
            int length=reader.ReadInt32();
            byte[] digest=reader.ReadBytes(DigestSize);
            return length>0&&length<=MaxPayload&&digest.Length==DigestSize&&stream.Length-stream.Position==length&&
                MatchesKnownSave(path,header,digest,length);
        }

        private static void CommitIronmanFile(string temporary,string destination)
        {
            RecoverIronmanCommit(destination);
            if(!File.Exists(destination)){File.Move(temporary,destination);return;}
            try { File.Replace(temporary,destination,null); }
            catch(PlatformNotSupportedException)
            {
                string pending=destination+".replace-pending";
                File.Move(destination,pending);
                try { File.Move(temporary,destination); }
                catch { File.Move(pending,destination);throw; }
                // On crash, the next inspection deletes pending if current exists.
                try { File.Delete(pending); } catch(IOException) { } catch(UnauthorizedAccessException) { }
            }
        }
        public static bool TrySave(int slot, GameSession session, out string reason) =>
            TrySaveAt(DirectoryPath, slot, session, out reason);
        public static bool TryStartIronman(GameSession session,out string reason) =>
            TrySaveAt(DirectoryPath,IronmanSlot,session,out reason,true);

        private static bool TrySaveAt(string directory, int slot, GameSession session, out string reason,bool startIronman=false)
        {
            reason = "";
            string temp = null;
            bool ironman=slot==IronmanSlot,committed=false;
            int previousRevision=session?.IronmanRevision??0;
            var timing = LastSaveTiming = new StorageTiming();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                string destination = SlotPath(slot, false, directory);
                if(session==null||session.IsIronman!=ironman)throw new InvalidOperationException("철인 도전과 일반 저장 슬롯을 섞을 수 없습니다.");
                if(ironman)
                {
                    RecoverIronmanCommit(destination);
                    if(startIronman)
                    {
                        if(previousRevision!=0)throw new InvalidOperationException("이미 시작한 철인 도전입니다.");
                    }
                    else
                    {
                        if(!File.Exists(destination))throw new InvalidOperationException("철인 도전의 현재 기록이 없습니다.");
                        if(!KnownSaves.TryGetValue(destination,out var known))
                        {
                            ReadSlot(destination,slot,false,new StorageTiming());
                            known=KnownSaves[destination];
                        }
                        if(known.IronmanRunId!=session.IronmanRunId||known.IronmanRevision!=previousRevision||
                           session.Calendar.CurrentDate<known.Header.GameDate||!IronmanCheckpointMatches(destination))
                            throw new InvalidOperationException("이전 철인 도전 또는 이전 시점으로 덮어쓸 수 없습니다.");
                        // A completed campaign's official final checkpoint is immutable.
                        if(known.Header.GameDate>=DynastyEnding.EndDateFor(session))return true;
                    }
                    session.IronmanRevision=checked(previousRevision+1);
                }
                PrepareEncode(session, FormatVersion);
                timing.PrepareMs = clock.Elapsed.TotalMilliseconds;
                Directory.CreateDirectory(directory);
                clock.Restart();
                // Autosaves are incremental. Manual slots intentionally remain
                // self-contained, portable backups which can be shared alone.
                string archiveDirectory = slot == 0 || ironman ? directory : null;
                HashSet<string> checkedArchives = null;
                if (archiveDirectory != null)
                {
                    var archive = HistoricalArchiveStore.Prepare(session, directory);
                    timing.NewArchiveChunks = archive.NewChunks; timing.NewArchiveBytes = archive.NewBytes;
                    checkedArchives = new HashSet<string>(HistoricalArchiveStore.Chunks(session).Select(c => c.Path), StringComparer.Ordinal);
                }
                timing.ArchiveMs = clock.Elapsed.TotalMilliseconds;
                temp = destination + ".tmp-" + Guid.NewGuid().ToString("N");
                SaveSlotInfo writtenHeader;
                byte[] digest;
                int length;
                clock.Restart();
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, FileBufferSize))
                using (var writer = new BinaryWriter(stream, Encoding, true))
                {
                    writtenHeader = WriteHeader(writer, session);
                    long lengthPosition = stream.Position;
                    writer.Write(0);
                    writer.Write(new byte[DigestSize]);
                    writer.Flush();
                    long payloadPosition = stream.Position;

                    // Fast compression for both auto and manual slots. Retry only if
                    // the compressed payload would exceed the existing size bound.
                    var payload = WriteSlotPayload(stream,session,true,archiveDirectory);
                    timing.HashMs = payload.HashMs;
                    if (payload.Length > MaxPayload)
                    {
                        stream.SetLength(payloadPosition); stream.Position = payloadPosition;
                        payload = WriteSlotPayload(stream,session,false,archiveDirectory);
                        timing.HashMs += payload.HashMs;
                    }
                    if (payload.Length <= 0 || payload.Length > MaxPayload || stream.Position-payloadPosition!=payload.Length)
                        throw new InvalidDataException("저장 파일의 크기 제한을 초과했습니다.");
                    length = (int)payload.Length; digest = payload.Digest;
                    timing.GraphMs = Math.Max(0d,clock.Elapsed.TotalMilliseconds-timing.HashMs);

                    clock.Restart();
                    stream.Position = lengthPosition;
                    writer.Write(length); writer.Write(digest);
                    writer.Flush(); stream.Flush(true);
                    timing.CommitMs = clock.Elapsed.TotalMilliseconds;
                }
                clock.Restart();
                // 손상된 현재 파일로 정상 백업을 덮어쓰지 않는다.
                string backup = null;
                if(!ironman)
                {
                    backup=SlotPath(slot,true,directory);
                    if(File.Exists(destination)&&!PayloadIntact(destination,slot,checkedArchives))
                        backup=destination+".damaged-"+Guid.NewGuid().ToString("N");
                }
                timing.RepairMs = clock.Elapsed.TotalMilliseconds;
                clock.Restart();
                if(ironman)
                {
                    if(!startIronman&&!IronmanCheckpointMatches(destination))throw new InvalidOperationException("저장 도중 철인 기록이 변경되었습니다.");
                    CommitIronmanFile(temp,destination);
                }
                else CommitFile(temp,destination,backup);
                committed=true;
                timing.CommitMs += clock.Elapsed.TotalMilliseconds;
                try { RememberSave(destination, writtenHeader, digest, length, session, split: archiveDirectory != null); }
                catch when(ironman) { KnownSaves.Remove(destination); } // the committed file, not a cache, is authoritative
                if(backup!=null)KnownSaves.Remove(backup);
                return true;
            }
            catch (Exception error)
            {
                if(ironman&&session!=null&&!committed)session.IronmanRevision=previousRevision;
                reason=error.Message;return false;
            }
            finally
            {
                if (temp != null)
                    try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { /* 기존 저장은 건드리지 않는다. */ }
            }
        }

        private static FileStream OpenRead(string path) =>
            new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileBufferSize);

        // Keep the same open file for verification and decoding. Stream through
        // the compressed bytes instead of allocating a payload-sized byte array.
        private static void VerifyPayload(Stream stream, int slot, bool backup, out SaveSlotInfo info, out byte[] digest, out int length)
        {
            info = new SaveSlotInfo { Slot = slot, Backup = backup };
            using var reader = new BinaryReader(stream, Encoding, true);
            ReadHeader(reader, info);
            length = reader.ReadInt32();
            if (length <= 0 || length > MaxPayload || stream.Length - stream.Position != DigestSize + (long)length)
                throw new InvalidDataException("저장 파일 길이가 손상되었습니다.");
            digest = reader.ReadBytes(DigestSize);
            if (digest.Length != DigestSize) throw new EndOfStreamException();
            long payloadPosition = stream.Position;
            using (var sha = SHA256.Create())
                if (!sha.ComputeHash(stream).SequenceEqual(digest)) throw new InvalidDataException("저장 파일의 무결성 검사에 실패했습니다.");
            stream.Position = payloadPosition;
        }

        private static GameSession DecodeCheckedPayload(Stream stream, SaveSlotInfo info, StorageTiming timing = null, string archiveDirectory = null)
        {
            var loaded = DecodePayload(stream, info.Version, timing, archiveDirectory: archiveDirectory);
            if (loaded.ClubName != info.ClubName || loaded.OwnerName != info.OwnerName || loaded.Difficulty != info.Difficulty ||
                loaded.Calendar.CurrentDate != info.GameDate || !loaded.Finance.CashEok.Equals(info.CashEok))
                throw new InvalidDataException("저장 파일의 헤더와 구단 데이터가 일치하지 않습니다.");
            return loaded;
        }

        private static GameSession ReadSlot(string path, int slot, bool backup, StorageTiming timing)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using var stream = OpenRead(path);
            VerifyPayload(stream, slot, backup, out var info, out var digest, out int length);
            timing.HashMs = clock.Elapsed.TotalMilliseconds;
            var loaded = DecodeCheckedPayload(stream, info, timing, Path.GetDirectoryName(path));
            if(loaded.IsIronman!=(slot==IronmanSlot)||(loaded.IsIronman&&(backup||loaded.IronmanRevision<=0)))
                throw new InvalidDataException("철인 도전은 전용 최신 저장으로만 불러올 수 있습니다.");
            RememberSave(path, info, digest, length, loaded);
            clock.Restart();
            StartingClubCatalog.RefreshDefaultBranding(loaded);
            timing.MigrationMs += clock.Elapsed.TotalMilliseconds;
            return loaded;
        }

        public static bool TryLoad(int slot, bool backup, out GameSession session, out string reason) =>
            TryLoadAt(DirectoryPath, slot, backup, out session, out reason);

        private static bool TryLoadAt(string directory, int slot, bool backup, out GameSession session, out string reason)
        {
            session = null; reason = "";
            var timing = LastLoadTiming = new StorageTiming();
            try
            {
                string path=SlotPath(slot,backup,directory);
                if(slot==IronmanSlot)RecoverIronmanCommit(path);
                session = ReadSlot(path,slot,backup,timing);
                return true;
            }
            catch (Exception error) { reason = error.Message; return false; }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Explicit isolated directory for editor fixtures and the DEV benchmark; never redirect the live save directory.
        public static bool TrySaveForTest(string directory, int slot, GameSession session, out string reason) =>
            TrySaveAt(directory, slot, session, out reason);
        public static bool TryStartIronmanForTest(string directory,GameSession session,out string reason)=>TrySaveAt(directory,IronmanSlot,session,out reason,true);
        public static bool TryLoadForTest(string directory, int slot, bool backup, out GameSession session, out string reason) =>
            TryLoadAt(directory, slot, backup, out session, out reason);
#endif
    }
}

