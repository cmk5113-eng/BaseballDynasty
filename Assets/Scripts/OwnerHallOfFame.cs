using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace BaseballDynasty
{
    // A small, independent finished-career snapshot. No player graph or playable save.
    [Serializable]
    public sealed class OwnerHallRecord
    {
        public int Version = 1;
        public string CampaignId, OwnerName, ClubName, Difficulty, RegisteredUtc;
        public bool Ironman;
        public int FirstYear, LastYear, Seasons, Championships, RunnersUp, WorldCupTitles, RegularFirsts;
        public int Wins, Losses, Ties, MvpAwards, JerseyHonors, HallOfFamers;
        public long Attendance;
        public double NetIncomeEok;
        public string HitLeader, HomeRunLeader, WinLeader, SaveLeader;

        public double WinPct => Wins + (long)Losses == 0 ? 0d : Wins / (double)(Wins + (long)Losses);
    }

    public static class OwnerHallOfFame
    {
        public static string DirectoryPath => Path.Combine(Application.persistentDataPath, "BaseballDynasty", "OwnerHallOfFame");
        private const int MaxRecordBytes = 256 * 1024;

        // Older completed saves have no campaign ID. Identical final standings
        // map to the same local entry even when opened again from a legacy slot.
        public static string LegacyCampaignId(GameSession session)
        {
            if (!DynastyEnding.IsComplete(session)) return Guid.NewGuid().ToString("N");
            var b = new StringBuilder();
            b.Append(session.OwnerName).Append('|').Append(session.ClubName).Append('|').Append(session.Difficulty);
            foreach (var s in session.League.Seasons.OrderBy(x => x.Year))
            {
                b.Append('|').Append(s.Year).Append(':').Append(s.Postseason?.Champion?.Id ?? -1)
                    .Append(':').Append(s.Postseason?.RunnerUp?.Id ?? -1);
                foreach (var t in s.Standings.OrderBy(x => x.Club.Id))
                    b.Append(':').Append(t.Club.Id).Append(',').Append(t.Wins).Append(',').Append(t.Losses).Append(',').Append(t.Ties).Append(',').Append(t.Runs).Append(',').Append(t.RunsAllowed);
            }
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(b.ToString())), 0, 16).Replace("-", "").ToLowerInvariant();
        }

        private static bool Valid(OwnerHallRecord r)
        {
            if (r == null || r.Version != 1 || !Guid.TryParseExact(r.CampaignId,"N",out _) ||
                string.IsNullOrWhiteSpace(r.OwnerName) || string.IsNullOrWhiteSpace(r.ClubName) ||
                !DateTime.TryParseExact(r.RegisteredUtc,"o",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out _) ||
                r.FirstYear != DynastyEnding.StartYear ||
                r.Seasons != (r.Ironman ? DynastyEnding.IronmanYears : DynastyEnding.Years) ||
                r.LastYear != r.FirstYear + r.Seasons - 1) return false;
            return r.Championships >= 0 && r.RunnersUp >= 0 && (long)r.Championships + r.RunnersUp <= r.Seasons &&
                r.WorldCupTitles >= 0 && r.WorldCupTitles <= r.Seasons && r.RegularFirsts >= 0 && r.RegularFirsts <= r.Seasons &&
                r.Wins >= 0 && r.Losses >= 0 && r.Ties >= 0 && r.MvpAwards >= 0 && r.JerseyHonors >= 0 &&
                r.HallOfFamers >= 0 && r.Attendance >= 0 && !double.IsNaN(r.NetIncomeEok) && !double.IsInfinity(r.NetIncomeEok);
        }

        private static OwnerHallRecord ReadRecord(string path)
        {
            if (new FileInfo(path).Length > MaxRecordBytes) throw new InvalidDataException("기록 크기 초과");
            var record = JsonUtility.FromJson<OwnerHallRecord>(File.ReadAllText(path, Encoding.UTF8));
            if (!Valid(record) || !string.Equals(Path.GetFileNameWithoutExtension(path),record.CampaignId,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("명예의 전당 기록이 유효하지 않습니다.");
            return record;
        }

        public static List<OwnerHallRecord> Read(string directory, out int damaged, out string error)
        {
            var records = new List<OwnerHallRecord>();
            damaged = 0; error = "";
            try
            {
                if (Directory.Exists(directory))
                    foreach (var file in Directory.EnumerateFiles(directory,"*.json"))
                        try { records.Add(ReadRecord(file)); } catch (Exception) { damaged++; }
            }
            catch (Exception e) { error = e.Message; }
            return records;
        }

        public static List<OwnerHallRecord> Ranked(IEnumerable<OwnerHallRecord> records, bool ironman) =>
            records.Where(r => r.Ironman == ironman)
                .OrderByDescending(r => r.Championships).ThenByDescending(r => r.WorldCupTitles)
                .ThenByDescending(r => r.WinPct).ThenBy(r => r.RegisteredUtc,StringComparer.Ordinal)
                .ThenBy(r => r.CampaignId,StringComparer.Ordinal).ToList();

        public static bool TryRegister(GameSession session, string directory, out string error) => TryRegister(session,directory,out error,out _);

        public static bool TryRegister(GameSession session, string directory, out string error, out DynastyEnding.Legacy summary)
        {
            error = ""; summary = null;
            try
            {
                if (!DynastyEnding.IsComplete(session)) { error = "완주한 세이브만 등재할 수 있습니다."; return false; }
                string id = session.IsIronman ? session.IronmanRunId : session.OwnerCampaignId;
                if (!Guid.TryParseExact(id,"N",out _)) { error = "도전 식별자가 유효하지 않습니다."; return false; }
                string destination = Path.Combine(directory,id.ToLowerInvariant()+".json");
                if (File.Exists(destination))
                {
                    var existing = ReadRecord(destination);
                    if (existing.Ironman != session.IsIronman) throw new InvalidDataException("도전 식별자가 충돌했습니다.");
                    return true;
                }
                var legacy = summary = DynastyEnding.Summarize(session);
                if (legacy.Seasons != DynastyEnding.SeasonCount(session))
                { error = "완료 시즌 기록이 부족합니다."; return false; }
                var record = new OwnerHallRecord {
                    CampaignId=id.ToLowerInvariant(), OwnerName=session.OwnerName, ClubName=session.ClubName, Difficulty=session.Difficulty,
                    RegisteredUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture), Ironman=session.IsIronman,
                    FirstYear=DynastyEnding.StartYear, LastYear=DynastyEnding.LastYearFor(session),
                    Seasons=legacy.Seasons, Championships=legacy.Championships, RunnersUp=legacy.RunnersUp,
                    WorldCupTitles=legacy.WorldCupTitles, RegularFirsts=legacy.RegularFirsts, Wins=legacy.Wins, Losses=legacy.Losses,
                    Ties=legacy.Ties, MvpAwards=legacy.MvpAwards, JerseyHonors=legacy.JerseyHonors, HallOfFamers=legacy.HallOfFamers,
                    Attendance=legacy.Attendance, NetIncomeEok=legacy.NetIncomeEok, HitLeader=legacy.HitLeader,
                    HomeRunLeader=legacy.HomeRunLeader, WinLeader=legacy.WinLeader, SaveLeader=legacy.SaveLeader
                };
                return TryWriteRecord(directory,record,out error);
            }
            catch (Exception e) { error = e.Message; return false; }
        }

        // First successful finish is immutable for a campaign, including replays
        // of older ordinary saves. Each record has its own atomic file commit.
        private static bool TryWriteRecord(string directory, OwnerHallRecord record, out string error)
        {
            string temporary = null;
            error = "";
            try
            {
                if (!Valid(record)) throw new InvalidDataException("완주 기록이 유효하지 않습니다.");
                Directory.CreateDirectory(directory);
                string destination = Path.Combine(directory,record.CampaignId.ToLowerInvariant()+".json");
                if (File.Exists(destination))
                {
                    if (ReadRecord(destination).Ironman != record.Ironman) throw new InvalidDataException("도전 식별자가 충돌했습니다.");
                    return true;
                }
                temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
                var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(record));
                if (bytes.Length > MaxRecordBytes) throw new InvalidDataException("기록 크기 초과");
                using (var stream = new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                { stream.Write(bytes,0,bytes.Length); stream.Flush(true); }
                try { File.Move(temporary,destination); }
                catch (IOException)
                {
                    if (!File.Exists(destination) || ReadRecord(destination).Ironman != record.Ironman) throw;
                }
                return true;
            }
            catch (Exception e) { error = e.Message; return false; }
            finally { if (temporary != null) try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

#if UNITY_EDITOR
        public static bool TryWriteRecordForTest(string directory, OwnerHallRecord record, out string error) =>
            TryWriteRecord(directory,record,out error);
#endif
    }
}
