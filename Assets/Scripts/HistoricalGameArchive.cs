using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Linq;
using System.Runtime.CompilerServices;

namespace BaseballDynasty
{
    // Shared reference tables for one closed season. PlayerData itself remains in
    // the normal save graph, so a restored box score references the exact same player.
    internal sealed class HistoricalGameReferences
    {
        public PlayerData[] Players;
        public string[] Texts;
    }

    // Never serialized: decoded on demand, kept in a small per-season FIFO cache.
    internal sealed class HistoricalGameView
    {
        public List<int> AwayInnings, HomeInnings;
        public List<BattingLine> AwayBatters, HomeBatters;
        public List<PitchingLine> AwayPitchers, HomePitchers;
        public ManagerGameReport Tactical;
    }

    // Lossless immutable box-score archive. Keep the live season and immediately
    // previous season in their original representation for roster/contract/news logic.
    internal static class HistoricalGameArchive
    {
        private const byte CodecVersion = 1;
        private const int MaxGameBytes = 1024 * 1024;
        private const int MaxRows = 16384;
        private const int CachedGamesPerSeason = 8;

        private sealed class ViewCache
        {
            public readonly Dictionary<BallGame, HistoricalGameView> Views = new();
            public readonly Queue<BallGame> Order = new();
        }
        private static readonly ConditionalWeakTable<HistoricalGameReferences, ViewCache> Views = new();

        public static void ArchiveClosed(GameSession session)
        {
            var league = session.League;
            int retainFrom = league.Current.Year - 1;
            foreach (var season in league.Seasons.Concat(league.Futures.Seasons))
            {
                if (season.Year >= retainFrom || !season.Complete || season.GameArchiveComplete) continue;
                if (season.Postseason != null && !season.Postseason.Complete) continue;
                ArchiveSeason(season);
            }
        }

        internal static IEnumerable<BallGame> Games(LeagueSeason season)
        {
            var games = season.Schedule.AsEnumerable();
            if (season.Postseason != null)
                games = games.Concat(season.Postseason.Tiebreakers).Concat(season.Postseason.Series.SelectMany(s => s.Games));
            return games;
        }

        public static void ValidateLoaded(GameSession session)
        {
            foreach (var season in session.League.Seasons.Concat(session.League.Futures.Seasons))
                foreach (var game in Games(season))
                    if (game == null || !game.ArchiveShapeValid || (season.GameArchiveComplete && game.Played && !game.IsArchived))
                        throw new InvalidDataException("시즌 경기 보관 정보가 손상되었습니다.");
        }

        private static void ArchiveSeason(LeagueSeason season)
        {
            var table = new ReferenceBuilder();
            var games = Games(season);
            // Build the full archive before modifying any live game. Scoreboard,
            // attendance, weather, injury references, awards and career totals stay intact.
            var packed = new List<(BallGame Game, byte[] Bytes)>();
            foreach (var game in games.Distinct())
            {
                if (!game.Played || game.IsArchived) continue;
                using var stream = new MemoryStream();
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                {
                    writer.Write(CodecVersion);
                    new PackWriter(writer, table).Write(game);
                }
                if (stream.Length <= 0 || stream.Length > MaxGameBytes)
                    throw new InvalidDataException("보관 경기 기록이 너무 큽니다.");
                packed.Add((game, stream.ToArray()));
            }
            var references = table.Finish();
            foreach (var entry in packed) entry.Game.SetArchive(references, entry.Bytes);
            season.GameArchiveComplete = true;
        }

        public static HistoricalGameView View(BallGame game, HistoricalGameReferences references)
        {
            if (references?.Players == null || references.Texts == null)
                throw new InvalidDataException("보관된 경기 데이터가 손상되었습니다.");
            var cache = Views.GetValue(references, _ => new ViewCache());
            if (cache.Views.TryGetValue(game, out var view)) return view;
            byte[] bytes = game.ReadArchiveBytes();
            if (bytes == null || bytes.Length == 0 || bytes.Length > MaxGameBytes)
                throw new InvalidDataException("보관된 경기 데이터가 손상되었습니다.");
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadByte() != CodecVersion) throw new InvalidDataException("지원하지 않는 경기 보관 버전입니다.");
            view = new PackReader(reader, references).Read();
            if (stream.Position != stream.Length) throw new InvalidDataException("보관 경기 기록 크기가 일치하지 않습니다.");
            if (cache.Order.Count >= CachedGamesPerSeason)
                cache.Views.Remove(cache.Order.Dequeue());
            cache.Order.Enqueue(game);
            cache.Views.Add(game, view);
            return view;
        }

        private sealed class ReferenceBuilder
        {
            private readonly Dictionary<PlayerData, int> _players = new();
            private readonly Dictionary<string, int> _texts = new(StringComparer.Ordinal);
            private readonly List<PlayerData> _playerList = new();
            private readonly List<string> _textList = new();
            public int Player(PlayerData p)
            {
                if (p == null) return 0;
                if (_players.TryGetValue(p, out int i)) return i;
                _playerList.Add(p); i = _playerList.Count; _players.Add(p, i); return i;
            }
            public int Text(string s)
            {
                if (s == null) return 0;
                if (_texts.TryGetValue(s, out int i)) return i;
                _textList.Add(s); i = _textList.Count; _texts.Add(s, i); return i;
            }
            public HistoricalGameReferences Finish() => new HistoricalGameReferences { Players = _playerList.ToArray(), Texts = _textList.ToArray() };
        }

        private sealed class PackWriter
        {
            private readonly BinaryWriter _w;
            private readonly ReferenceBuilder _refs;
            public PackWriter(BinaryWriter w, ReferenceBuilder refs) { _w = w; _refs = refs; }

            // Zig-zag variable-length integers: ordinary box-score counts occupy one byte.
            private void Int(int value)
            {
                uint n = unchecked((uint)((value << 1) ^ (value >> 31)));
                while (n >= 128) { _w.Write((byte)((n & 127) | 128)); n >>= 7; }
                _w.Write((byte)n);
            }
            private void Player(PlayerData p) => Int(_refs.Player(p));
            private void Text(string s) => Int(_refs.Text(s));
            private void Float(float n) => _w.Write(n);
            private void Bool(bool b) => _w.Write(b);
            private void WriteList<T>(List<T> values, Action<T> write)
            {
                if (values == null) { Int(-1); return; }
                if (values.Count > MaxRows) throw new InvalidDataException("보관 경기 행이 너무 많습니다.");
                Int(values.Count);
                foreach (var v in values) write(v);
            }
            public void Write(BallGame g)
            {
                WriteList(g.AwayInnings, Int); WriteList(g.HomeInnings, Int);
                WriteList(g.AwayBatters, Bat); WriteList(g.HomeBatters, Bat);
                WriteList(g.AwayPitchers, Pitch); WriteList(g.HomePitchers, Pitch);
                Report(g.TacticalReport);
            }
            private void Field(FieldingLine f)
            {
                Bool(f != null); if (f == null) return;
                Int(f.Chances);
                Int(f.Converted);
                Int(f.SecondaryChances);
                Int(f.SecondarySuccesses);
                Float(f.ExpectedOuts);
                Float(f.RangeRuns);
                Float(f.SecondaryRuns);
            }
            private void Bat(BattingLine b)
            {
                Bool(b != null); if (b == null) return;
                Player(b.Player); Text(b.Position); Text(b.EntryRole);
                Int(b.LineupSlot);
                Int(b.EntryInning);
                Int(b.FieldingOuts);
                Int(b.SH);
                Int(b.PA);
                Int(b.AB);
                Int(b.H);
                Int(b.Doubles);
                Int(b.Triples);
                Int(b.HR);
                Int(b.BB);
                Int(b.HBP);
                Int(b.K);
                Int(b.R);
                Int(b.RBI);
                Int(b.SB);
                Int(b.CS);
                Int(b.SF);
                Int(b.GIDP);
                Float(b.ParkRunDelta); Field(b.Defense);
            }
            private void Pitch(PitchingLine p)
            {
                Bool(p != null); if (p == null) return;
                Player(p.Player);
                Int(p.Outs);
                Int(p.H);
                Int(p.HR);
                Int(p.BB);
                Int(p.HBP);
                Int(p.K);
                Int(p.R);
                Int(p.ER);
                Int(p.Pitches);
                Int(p.W);
                Int(p.L);
                Int(p.Saves);
                Int(p.Holds);
                Int(p.Starts);
                Int(p.ExitLead);
                Bool(p.SaveOpportunity); Bool(p.BlownLead);
                Float(p.ParkRunOutDelta);
                Float(p.ParkHrOutDelta);
                Float(p.ParkWalkOutDelta);
            }
            private void Plan(ManagerPlan p)
            {
                Bool(p != null); if (p == null) return;
                Text(p.ManagerName); Int((int)p.Philosophy);
                Int(p.Evaluation);
                Int(p.Tactics);
                Int(p.RotationSize);
                Float(p.Platoon);
                Float(p.BenchUse);
                Float(p.StarterPatience);
                Float(p.BullpenAggression);
                Float(p.Steal);
                Float(p.Bunt);
                Float(p.Power);
                Float(p.Rest);
                Float(p.FormWeight);
                Float(p.Youth);
            }
            private void Event(TacticalEvent e)
            {
                Bool(e != null); if (e == null) return;
                Int(e.ClubId);
                Int(e.Inning);
                Int(e.Outs);
                Int(e.Lead);
                Bool(e.Top); Text(e.Kind); Text(e.Detail);
                Player(e.Outgoing); Player(e.Incoming);
            }
            private void Report(ManagerGameReport r)
            {
                Bool(r != null); if (r == null) return;
                Plan(r.Away); Plan(r.Home); WriteList(r.Events, Event);
            }
        }

        private sealed class PackReader
        {
            private readonly BinaryReader _r;
            private readonly HistoricalGameReferences _refs;
            public PackReader(BinaryReader r, HistoricalGameReferences refs) { _r = r; _refs = refs; }
            private int Int()
            {
                uint n = 0;
                for (int shift = 0; shift <= 28; shift += 7)
                {
                    byte b = _r.ReadByte();
                    if (shift == 28 && (b & 240) != 0) throw new InvalidDataException("잘못된 경기 보관 숫자입니다.");
                    n |= (uint)(b & 127) << shift;
                    if ((b & 128) == 0) return unchecked((int)(n >> 1) ^ -((int)n & 1));
                }
                throw new InvalidDataException("잘못된 경기 보관 숫자입니다.");
            }
            private T Reference<T>(T[] values) where T : class
            {
                int i = Int();
                if (i == 0) return null;
                if (i < 0 || i > values.Length) throw new InvalidDataException("잘못된 경기 보관 참조입니다.");
                return values[i - 1];
            }
            private PlayerData Player() => Reference(_refs.Players);
            private string Text() => Reference(_refs.Texts);
            private float Float() => _r.ReadSingle();
            private bool Bool() => _r.ReadBoolean();
            private List<T> ReadList<T>(Func<T> read)
            {
                int count = Int();
                if (count == -1) return null;
                if (count < 0 || count > MaxRows) throw new InvalidDataException("잘못된 경기 보관 행 수입니다.");
                var values = new List<T>(count);
                for (int i = 0; i < count; i++) values.Add(read());
                return values;
            }
            public HistoricalGameView Read() => new HistoricalGameView
            {
                AwayInnings = ReadList(Int), HomeInnings = ReadList(Int),
                AwayBatters = ReadList(Bat), HomeBatters = ReadList(Bat),
                AwayPitchers = ReadList(Pitch), HomePitchers = ReadList(Pitch), Tactical = Report()
            };
            private FieldingLine Field()
            {
                if (!Bool()) return null;
                return new FieldingLine { Chances = Int(), Converted = Int(), SecondaryChances = Int(), SecondarySuccesses = Int(), ExpectedOuts = Float(), RangeRuns = Float(), SecondaryRuns = Float() };
            }
            private BattingLine Bat()
            {
                if (!Bool()) return null;
                return new BattingLine { Player = Player(), Position = Text(), EntryRole = Text(),
                    LineupSlot = Int(), EntryInning = Int(), FieldingOuts = Int(), SH = Int(), PA = Int(), AB = Int(), H = Int(), Doubles = Int(), Triples = Int(), HR = Int(), BB = Int(), HBP = Int(), K = Int(), R = Int(), RBI = Int(), SB = Int(), CS = Int(), SF = Int(), GIDP = Int(), ParkRunDelta = Float(), Defense = Field() };
            }
            private PitchingLine Pitch()
            {
                if (!Bool()) return null;
                return new PitchingLine { Player = Player(), Outs = Int(), H = Int(), HR = Int(), BB = Int(), HBP = Int(), K = Int(), R = Int(), ER = Int(), Pitches = Int(), W = Int(), L = Int(), Saves = Int(), Holds = Int(), Starts = Int(), ExitLead = Int(),
                    SaveOpportunity = Bool(), BlownLead = Bool(), ParkRunOutDelta = Float(), ParkHrOutDelta = Float(), ParkWalkOutDelta = Float() };
            }
            private ManagerPlan Plan()
            {
                if (!Bool()) return null;
                return new ManagerPlan { ManagerName = Text(), Philosophy = (ManagerPhilosophy)Int(), Evaluation = Int(), Tactics = Int(), RotationSize = Int(),
                    Platoon = Float(), BenchUse = Float(), StarterPatience = Float(), BullpenAggression = Float(), Steal = Float(), Bunt = Float(), Power = Float(), Rest = Float(), FormWeight = Float(), Youth = Float() };
            }
            private TacticalEvent Event()
            {
                if (!Bool()) return null;
                return new TacticalEvent { ClubId = Int(), Inning = Int(), Outs = Int(), Lead = Int(), Top = Bool(), Kind = Text(), Detail = Text(), Outgoing = Player(), Incoming = Player() };
            }
            private ManagerGameReport Report()
            {
                if (!Bool()) return null;
                var report = new ManagerGameReport { Away = Plan(), Home = Plan() };
                var events = ReadList(Event);
                if (events == null) throw new InvalidDataException("잘못된 경기 전술 기록입니다.");
                report.Events.AddRange(events);
                return report;
            }
        }
    }
    // Content-addressed immutable season chunks. A slot contains only IDs and
    // byte ranges; the shared player/text tables remain in the ordinary graph.
    // The complete GZip season is expanded only on an actual box-score request.
    internal sealed class HistoricalArchiveChunk
    {
        internal const int MaxRawBytes = 64 * 1024 * 1024;
        internal const int MaxCompressedBytes = MaxRawBytes + 1024 * 1024;
        private const int CacheBytes = 16 * 1024 * 1024;
        private static readonly LinkedList<(HistoricalArchiveChunk Chunk, byte[] Data)> Cache = new();
        private static int _cachedBytes;
        internal readonly string Key, Path, Folder;
        internal readonly int RawLength, CompressedLength;
        private DateTime _verifiedWriteUtc;
        private bool _verified;
        internal HistoricalArchiveChunk(string directory, string key, int rawLength, int compressedLength)
        {
            if (key == null || key.Length != 64 || key.Any(c => !(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')) ||
                rawLength <= 0 || rawLength > MaxRawBytes || compressedLength <= 0 || compressedLength > MaxCompressedBytes)
                throw new InvalidDataException("시즌 아카이브 식별자 또는 크기가 잘못되었습니다.");
            Key = key; RawLength = rawLength; CompressedLength = compressedLength;
            Folder = ArchiveDirectory(directory); Path = System.IO.Path.Combine(Folder, key + ".bdarc");
        }
        internal static string ArchiveDirectory(string directory) => System.IO.Path.Combine(
            System.IO.Path.GetFullPath(directory), "archives-v1");
        internal bool InDirectory(string directory) => string.Equals(Folder, ArchiveDirectory(directory), StringComparison.Ordinal);
        internal static string Digest(Stream stream)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        private void Evict()
        {
            for (var node = Cache.First; node != null;)
            {
                var next = node.Next;
                if (ReferenceEquals(node.Value.Chunk, this))
                { _cachedBytes -= node.Value.Data.Length; Cache.Remove(node); }
                node = next;
            }
        }
        internal void Verify(bool force)
        {
            var info = new FileInfo(Path);
            if (!info.Exists || info.Length != CompressedLength)
                throw new InvalidDataException("시즌 아카이브 파일이 없거나 길이가 다릅니다: " + Key);
            if (!force && _verified && info.LastWriteTimeUtc == _verifiedWriteUtc) return;
            if (!_verified || info.LastWriteTimeUtc != _verifiedWriteUtc) Evict();
            _verified = false;
            using var file = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length != CompressedLength || Digest(file) != Key)
            {
                Evict();
                throw new InvalidDataException("시즌 아카이브 무결성 검사 실패: " + Key);
            }
            _verifiedWriteUtc = info.LastWriteTimeUtc; _verified = true;
        }
        internal byte[] Read(int offset, int length)
        {
            if (offset < 0 || length <= 0 || length > 1024 * 1024 || offset > RawLength - length)
                throw new InvalidDataException("시즌 아카이브 경기 범위가 잘못되었습니다.");
            Verify(false);
            byte[] raw = null;
            for (var node = Cache.First; node != null; node = node.Next)
                if (ReferenceEquals(node.Value.Chunk, this))
                {
                    raw = node.Value.Data; Cache.Remove(node); Cache.AddFirst(node); break;
                }
            if (raw == null)
            {
                using var file = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var zip = new GZipStream(file, CompressionMode.Decompress);
                raw = new byte[RawLength];
                int read = 0;
                while (read < raw.Length)
                {
                    int n = zip.Read(raw, read, raw.Length - read);
                    if (n == 0) throw new EndOfStreamException("시즌 아카이브가 잘렸습니다.");
                    read += n;
                }
                if (zip.ReadByte() != -1) throw new InvalidDataException("시즌 아카이브 크기가 일치하지 않습니다.");
                if (raw.Length <= CacheBytes)
                {
                    while (Cache.Count >= 2 || _cachedBytes + raw.Length > CacheBytes)
                    {
                        _cachedBytes -= Cache.Last.Value.Data.Length; Cache.RemoveLast();
                    }
                    Cache.AddFirst((this, raw)); _cachedBytes += raw.Length;
                }
            }
            var bytes = new byte[length];
            Buffer.BlockCopy(raw, offset, bytes, 0, length);
            return bytes;
        }
    }

    internal sealed class HistoricalArchiveSlice
    {
        internal readonly HistoricalArchiveChunk Chunk;
        internal readonly int Offset, Length;
        internal bool Valid => Chunk != null && Offset >= 0 && Length > 0 && Length <= 1024 * 1024 &&
            Offset <= Chunk.RawLength - Length;
        internal HistoricalArchiveSlice(HistoricalArchiveChunk chunk, int offset, int length)
        {
            Chunk = chunk; Offset = offset; Length = length;
            if (!Valid) throw new InvalidDataException("잘못된 시즌 아카이브 경기 범위입니다.");
        }
        internal byte[] Read() => Chunk.Read(Offset, Length);
    }

    internal static class HistoricalArchiveStore
    {
        // Only closed seasons are split. Never change a player's graph identity.
        // Write & verify a whole chunk before releasing any of its in-memory bytes.
        // Content-addressed files remain immutable and shared by slots and backups.
        internal static (int NewChunks, long NewBytes) Prepare(GameSession session, string directory)
        {
            int newChunks = 0; long newBytes = 0;
            foreach (var season in session.League.Seasons.Concat(session.League.Futures.Seasons))
            {
                if (!season.GameArchiveComplete) continue;
                var games = HistoricalGameArchive.Games(season).Where(g => g.IsArchived).Distinct().ToList();
                if (games.Count == 0) continue;
                var existing = games[0]._archiveSlice?.Chunk;
                if (existing != null && existing.InDirectory(directory) &&
                    games.All(g => ReferenceEquals(g._archiveSlice?.Chunk, existing)))
                {
                    existing.Verify(true); continue;
                }
                string folder = HistoricalArchiveChunk.ArchiveDirectory(directory);
                Directory.CreateDirectory(folder);
                string temp = System.IO.Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
                var ranges = new List<(BallGame Game, int Offset, int Length)>(games.Count);
                int total = 0;
                try
                {
                    using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        using (var zip = new GZipStream(file, CompressionLevel.Fastest, true))
                            foreach (var game in games)
                            {
                                byte[] bytes = game.ReadArchiveBytes();
                                if (bytes == null || bytes.Length <= 0 || bytes.Length > 1024 * 1024 ||
                                    total > HistoricalArchiveChunk.MaxRawBytes - bytes.Length)
                                    throw new InvalidDataException("시즌 아카이브 용량 제한을 초과했습니다.");
                                ranges.Add((game, total, bytes.Length));
                                zip.Write(bytes, 0, bytes.Length); total += bytes.Length;
                            }
                        file.Flush(true);
                    }
                    string key; int compressed;
                    using (var file = File.OpenRead(temp))
                    { compressed = checked((int)file.Length); key = HistoricalArchiveChunk.Digest(file); }
                    var chunk = new HistoricalArchiveChunk(directory, key, total, compressed);
                    // An existing path is never overwritten: verify before reuse.
                    if (!File.Exists(chunk.Path))
                    {
                        File.Move(temp, chunk.Path); newChunks++; newBytes += compressed;
                    }
                    chunk.Verify(true);
                    foreach (var range in ranges)
                        range.Game.MoveArchiveToDisk(new HistoricalArchiveSlice(chunk, range.Offset, range.Length));
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            return (newChunks, newBytes);
        }
        internal static HistoricalArchiveChunk[] Chunks(GameSession session) =>
            session.League.Seasons.Concat(session.League.Futures.Seasons)
                .Where(s => s.GameArchiveComplete).SelectMany(HistoricalGameArchive.Games)
                .Select(g => g._archiveSlice?.Chunk).Where(c => c != null).Distinct().ToArray();
    }
}
