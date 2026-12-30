#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastySaveFileIntegrityTest
{
    [MenuItem("Baseball Dynasty/Tests/Save File Integrity")]
    public static void Run()
    {
        // Only this newly created directory can be modified or deleted by the fixture.
        string directory = Path.Combine(Path.GetTempPath(), "BaseballDynastyTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var s = DifficultyRules.CreateNewSession(DifficultyRules.Normal);
            s.ClubName = "Autosave A";
            Check(GameSaveStore.TrySaveForTest(directory, 0, s, out string fastError), "Fast autosave A: " + fastError);
            var batch = new RecruitmentSaveBatch();
            string autosave = Path.Combine(directory, "auto.bdsv");
            var beforeBatch = File.ReadAllBytes(autosave);
            // The new streamed container is readable by the original in-memory
            // decoder, and a legacy in-memory v54 container is readable by the
            // streamed loader. Preserve the outer header and digest layout.
            Check(GameSaveStore.DecodeReflectionForTest(ReadPayload(autosave)).ClubName=="Autosave A","Streamed slot / reflection decode");
            WriteV54Slot(Path.Combine(directory,"slot3.bdsv"),s);
            Check(GameSaveStore.TryLoadForTest(directory,3,false,out var old,out string oldError)&&
                old.ClubName=="Autosave A"&&old.Calendar.CurrentDate==s.Calendar.CurrentDate,"Legacy v54 slot stream decode: "+oldError);
            int previousPicks = s.Draft.PicksMade;
            s.Draft.Start(DraftMarket.EventDate(s.Draft.ClassYear - 1));
            for (int i = 0; i < 2; i++)
            {
                Check(s.Draft.IsOwnTurn && s.Draft.SelectOwn(s.Draft.Prospects[0]) == null, "Draft batch pick " + i);
                batch.Queue(s);
            }
            s.ClubName = "Autosave B";
            Check(batch.PendingCount(s) == 2 && File.ReadAllBytes(autosave).SequenceEqual(beforeBatch),
                "Consecutive draft picks must not replace the save until flush");
            int writes = 0;
            Check(!batch.Flush(s, () => false) && batch.PendingCount(s) == 2, "Failed flush keeps pending changes");
            Check(batch.Flush(s, () => { writes++; return GameSaveStore.TrySaveForTest(directory, 0, s, out fastError); }),
                "Fast batched autosave B: " + fastError);
            Check(batch.Flush(s, () => { writes++; return false; }) && writes == 1 && batch.PendingCount(s) == 0,
                "A successful batch checkpoint writes once, empty batch writes nothing");
            Check(GameSaveStore.TryLoadForTest(directory, 0, true, out var autoBackup, out fastError) &&
                autoBackup.ClubName == "Autosave A" && autoBackup.Draft.PicksMade == previousPicks, "Fast autosave backup: " + fastError);
            Check(GameSaveStore.TryLoadForTest(directory, 0, false, out var autoCurrent, out fastError) &&
                autoCurrent.ClubName == "Autosave B" && autoCurrent.Draft.PicksMade == s.Draft.PicksMade &&
                autoCurrent.Draft.History.Count(p => p.IsOwn && p.Prospect != null) == 2, "Batch preserves both draft picks: " + fastError);
            batch.Queue(s);
            Check(batch.PendingCount(autoCurrent) == 0, "Pending batch cannot carry over to a loaded game");
            batch.Reset();
            Check(batch.PendingCount(s) == 0, "Explicit discard clears runtime batch bookkeeping");
            s.ClubName = "Integrity A";
            Check(GameSaveStore.TrySaveForTest(directory, 1, s, out string error), "First save: " + error);
            s.ClubName = "Integrity B";
            Check(GameSaveStore.TrySaveForTest(directory, 1, s, out error), "Second save: " + error);
            Check(GameSaveStore.TryLoadForTest(directory, 1, true, out var backup, out error) &&
                backup.ClubName == "Integrity A", "Backup A: " + error);
            string current = Path.Combine(directory, "slot1.bdsv");
            string backupPath = current + ".bak";
            byte[] backupBytes = File.ReadAllBytes(backupPath);

            // Change only the duplicated cash in the outer header; payload and digest stay intact.
            using (var stream = new FileStream(current, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            using (var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, true))
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                reader.ReadUInt32(); reader.ReadInt32();
                for (int i = 0; i < 3; i++)
                {
                    int length = reader.ReadInt32();
                    if (length >= 0) stream.Seek(length, SeekOrigin.Current);
                }
                reader.ReadInt64(); reader.ReadInt64();
                writer.Write(s.Finance.CashEok + 1f);
                writer.Flush();
            }
            Check(!GameSaveStore.TryLoadForTest(directory, 1, false, out _, out _), "Reject header/payload mismatch");
            s.ClubName = "Integrity C";
            Check(GameSaveStore.TrySaveForTest(directory, 1, s, out error), "Replace damaged header: " + error);
            Check(File.ReadAllBytes(backupPath).SequenceEqual(backupBytes), "Preserve last good backup after header corruption");
            Check(GameSaveStore.TryLoadForTest(directory, 1, false, out var currentSession, out error) &&
                currentSession.ClubName == "Integrity C", "Load repaired current: " + error);

            // Change compressed payload, leaving length and header unchanged.
            using (var stream = new FileStream(current, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                stream.Seek(-1, SeekOrigin.End);
                int last = stream.ReadByte();
                stream.Seek(-1, SeekOrigin.End);
                stream.WriteByte((byte)(last ^ 1));
            }
            Check(!GameSaveStore.TryLoadForTest(directory, 1, false, out _, out _), "Reject payload tampering");
            s.ClubName = "Integrity D";
            Check(GameSaveStore.TrySaveForTest(directory, 1, s, out error), "Replace damaged payload: " + error);
            Check(File.ReadAllBytes(backupPath).SequenceEqual(backupBytes), "Preserve backup after payload corruption");
            Check(Directory.GetFiles(directory, "slot1.bdsv.damaged-*").Length == 2, "Quarantine both damaged files");
            byte[] goodCurrent = File.ReadAllBytes(current);
            // A valid file written under another path must be fully validated before
            // rotation, not trusted just because its payload was seen elsewhere.
            string cold = Path.Combine(directory, "slot2.bdsv");
            File.Copy(current, cold);
            s.ClubName = "Integrity E";
            Check(GameSaveStore.TrySaveForTest(directory, 2, s, out error), "Rotate unknown valid file: " + error);
            Check(File.ReadAllBytes(cold + ".bak").SequenceEqual(goodCurrent), "Unknown valid file becomes backup");
            Check(GameSaveStore.TryLoadForTest(directory, 2, true, out var coldBackup, out error) &&
                coldBackup.ClubName == "Integrity D", "Load cold-path backup: " + error);
            s.Finance.CashEok = float.NaN;
            Check(!GameSaveStore.TrySaveForTest(directory, 1, s, out _), "Reject invalid cash");
            Check(File.ReadAllBytes(current).SequenceEqual(goodCurrent) && File.ReadAllBytes(backupPath).SequenceEqual(backupBytes), "Failed save preserves files");
            Check(!GameSaveStore.TrySaveForTest(directory, -1, s, out _) && Directory.GetFiles(directory, "*.tmp-*").Length == 0, "Invalid slot and temporary cleanup");
            Debug.Log("Baseball Dynasty save file integrity and backup recovery passed.");
        }
        finally { Directory.Delete(directory, true); }
    }

    private static byte[] ReadPayload(string path)
    {
        using var stream=File.OpenRead(path);
        using var reader=new BinaryReader(stream);
        reader.ReadUInt32();reader.ReadInt32();
        for(int i=0;i<3;i++)
        {
            int length=reader.ReadInt32();
            if(length>=0)stream.Seek(length,SeekOrigin.Current);
        }
        reader.ReadInt64();reader.ReadInt64();reader.ReadSingle();
        int bytes=reader.ReadInt32();reader.ReadBytes(32);
        var payload=reader.ReadBytes(bytes);
        Check(payload.Length==bytes&&stream.Position==stream.Length,"Streamed container length");
        return payload;
    }

    private static void WriteV54Slot(string path,GameSession session)
    {
        byte[] payload=GameSaveStore.EncodeV54ForTest(session);
        byte[] digest;
        using(var sha=System.Security.Cryptography.SHA256.Create())digest=sha.ComputeHash(payload);
        using var stream=File.Create(path);
        using var writer=new BinaryWriter(stream);
        writer.Write(0x42534431u);writer.Write(54);
        void Text(string v)
        {
            if(v==null){writer.Write(-1);return;}
            var bytes=System.Text.Encoding.UTF8.GetBytes(v);writer.Write(bytes.Length);writer.Write(bytes);
        }
        Text(session.ClubName);Text(session.OwnerName);Text(session.Difficulty);
        writer.Write(session.Calendar.CurrentDate.ToBinary());writer.Write(DateTime.UtcNow.ToBinary());writer.Write(session.Finance.CashEok);
        writer.Write(payload.Length);writer.Write(digest);writer.Write(payload);
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException("Save file integrity: " + message);
    }
}
#endif
