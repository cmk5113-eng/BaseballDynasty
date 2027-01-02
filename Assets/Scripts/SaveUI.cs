using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    // Runtime-only bookkeeping; the actual changes are already in the live GameSession.
    public sealed class RecruitmentSaveBatch
    {
        private GameSession _owner;
        private int _count;
        public int PendingCount(GameSession session) => session != null && ReferenceEquals(_owner, session) ? _count : 0;
        public void Queue(GameSession session)
        {
            if (session == null) return;
            if (!ReferenceEquals(_owner, session)) { _owner = session; _count = 0; }
            _count++;
        }
        public void Acknowledge(GameSession session) { if (ReferenceEquals(_owner, session)) Reset(); }
        public void Reset() { _owner = null; _count = 0; }
        // Failure leaves the entire batch pending so it can be retried.
        public bool Flush(GameSession session, Func<bool> save)
        {
            if (PendingCount(session) == 0) return true;
            if (!save()) return false;
            Acknowledge(session);
            return true;
        }
    }

    // Runtime-only checkpoint scheduling for normal progression. Successful saves from
    // any source (manual auto-slot, quick progression, recruitment, exits) acknowledge it.
    public sealed class NormalProgressSaveBatch
    {
        public const int IntervalDays = 7;
        private GameSession _owner;
        private DateTime _savedDate;
        private bool _pending, _due;

        public bool Pending(GameSession session) => session != null && ReferenceEquals(_owner, session) && _pending;
        public bool Queue(GameSession session, DateTime completedDate, bool force)
        {
            if (session == null) return false;
            if (!ReferenceEquals(_owner, session)) { Reset(); _owner = session; }
            _pending = true;
            // Failed checkpoints remain due. The first turn of a session without
            // a known auto-slot checkpoint is also saved immediately.
            _due = _due || force || _savedDate == default ||
                (completedDate.Date - _savedDate).TotalDays >= IntervalDays;
            return _due;
        }
        public void Acknowledge(GameSession session, DateTime savedDate)
        {
            if (session == null) { Reset(); return; }
            _owner = session; _savedDate = savedDate.Date; _pending = _due = false;
        }
        public void Reset() { _owner = null; _savedDate = default; _pending = _due = false; }
    }

    public sealed partial class BaseballDynastyApp
    {
        private readonly NormalProgressSaveBatch _normalProgressSave = new NormalProgressSaveBatch();
        private readonly RecruitmentSaveBatch _recruitmentSave = new RecruitmentSaveBatch();
        private Text _recruitmentDateLabel;
        private bool _recruitmentDateIsButton;
        private bool HasPendingRecruitmentSave => _recruitmentSave.PendingCount(_session) > 0;
        private bool HasPendingNormalProgressSave => _normalProgressSave.Pending(_session);
        private bool HasPendingAutoSave => HasPendingRecruitmentSave || HasPendingNormalProgressSave;

        private string RecruitmentSaveStatus =>
            (HasPendingRecruitmentSave ? " · 변경 저장 대기 " + _recruitmentSave.PendingCount(_session) + "건" : "") +
            (HasPendingNormalProgressSave ? " · 일정 저장 대기" : "");

        private void BindRecruitmentDateLabel(Text label, bool calendar)
        {
            _recruitmentDateLabel = label;
            _recruitmentDateIsButton = calendar;
            RefreshRecruitmentSaveStatus();
        }

        private void RefreshRecruitmentSaveStatus()
        {
            if (_recruitmentDateLabel == null || _session == null) return;
            _recruitmentDateLabel.text = FormatDate(_session.Calendar.CurrentDate) +
                (DynastyEnding.IsComplete(_session) ? " · 종료" : _recruitmentDateIsButton ? " ▾" : "") +
                (_session.IsIronman?" · 철인":"") + RecruitmentSaveStatus;
        }

        private string PendingRecruitmentSaveReport() => HasPendingRecruitmentSave
            ? "\n\n자동 저장 대기 · " + _recruitmentSave.PendingCount(_session) + "건\n일정 진행, 수동 저장 또는 정상 종료 시 일괄 저장됩니다." : "";

        private void PrepareSessionForSave()
        {
            var date = _session.Calendar.CurrentDate;
            _session.Clubhouse.CaptureRosters(_session, date);
            _session.Newsroom.Synchronize(_session, date);
            _session.Board.Ensure(_session, date);
        }

        private string QueueRecruitmentAutoSave(bool synchronize = true)
        {
            if (_session == null) return "";
            _recruitmentSave.Queue(_session);
            if(_session.IsIronman)return AutoSaveReport();
            // Preserve immediate roster/psychology/news updates, including each draft pick,
            // but do not serialize, compress or read/write the full save graph yet.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var clock = System.Diagnostics.Stopwatch.StartNew();
#endif
            try { if (synchronize) PrepareSessionForSave(); }
            catch (Exception ex) { Debug.LogException(ex); }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[Recruitment] queued " + _recruitmentSave.PendingCount(_session) + " action(s); live updates " +
                clock.ElapsedMilliseconds + " ms; full save deferred.");
#endif
            RefreshRecruitmentSaveStatus();
            return PendingRecruitmentSaveReport();
        }

        private void QueueFavoriteAutoSave() => QueueRecruitmentAutoSave(false);

        private bool FlushPendingRecruitmentSave(bool notify = true)
        {
            if (!HasPendingRecruitmentSave) return true;
            string error = "";
            bool success = _recruitmentSave.Flush(_session, () => TrySaveCurrent(0, out error));
            if (!success)
            {
                Debug.LogWarning("Recruitment autosave failed: " + error);
                if (notify) ShowModal("변경사항 자동 저장 실패", error + "\n변경사항은 현재 게임에 유지됩니다. 저장을 다시 시도하거나 설정에서 수동 저장하세요.", "확인");
            }
            RefreshRecruitmentSaveStatus();
            return success;
        }

        private string QueueNormalProgressAutoSave(bool important)
        {
            if (_session == null) return "";
            bool due = _normalProgressSave.Queue(_session, _session.Calendar.CurrentDate, important||_session.IsIronman);
            RefreshRecruitmentSaveStatus();
            return due ? AutoSaveReport() : "\n\n자동 저장 대기 · 일반진행 " +
                NormalProgressSaveBatch.IntervalDays + "일 간격 또는 주요 일정에서 저장됩니다.";
        }

        // A normal replay is presentation-only: its simulation is already complete.
        // Never save while a quick turn is in progress or after a failed partial turn.
        private void FlushPendingOnApplicationExit()
        {
            if (_autoRunning) _cancelQuick = true;
            if (_session == null || _ironmanInvalidTurn || (_progressBusy && !_normalReplayInProgress && !_autoAtCheckpoint) ||
                (!HasPendingAutoSave&&!_session.IsIronman)) return;
            if (!TrySaveCurrent(0, out string error))
                Debug.LogWarning("Pending autosave failed: " + error);
        }

        private void OnApplicationQuit() => FlushPendingOnApplicationExit();

        private void ResetSessionNavigation()
        {
            ClearIronmanIssue();
            _ownerHallFinalCheckpoint = false;
            _ownerHallEndingSummary = null;
            _ownerHallArchiveNotice = "";
            _recruitmentSave.Reset();
            _normalProgressSave.Reset();
            _normalReplayInProgress = false;
            _autoRunning = _autoAtCheckpoint = false;
            _cancelQuick = false;
            _recruitmentDateLabel = null;
            _newsFilter = _newsPage = _newsClubId = 0;
            ClearNewsFilters();
            _newsTopicCache.Clear();
            _scoutingMarket = 7; _scoutingPage = _scoutingType = 0; _scoutingSearch = ""; _scoutingUnder23Only=false;
            ResetRosterBatchSelection();
            _rosterSort = _searchSort = _teamSort = 0; _rosterDescending = _searchDescending = _teamDescending = false;
            _careerTableSort = -1; _careerTableDescending = true;
            _leagueStatColumn[0] = 8; _leagueStatColumn[1] = 9; _leagueStatColumn[2] = 9; _leagueStatColumn[3] = 4;
            _leagueStatDescending[0] = _leagueStatDescending[2] = true; _leagueStatDescending[1] = _leagueStatDescending[3] = false;
            _rosterLevel = RosterLevel.FirstTeam;
            _lineupClubId = 0; _lineupActual = _analysisActual = false;
            _leagueSeasonIndex = _session.League.Seasons.Count - 1;
            _leagueTab = 0; _leagueMonth = 0; _leagueSchedulePage = 0; _leagueOwnOnly = false; _viewFutures = false;
            _draftFilter = 0; _faFilter = 0; _faCandidate = null; _faDraft = null; _faProtected.Clear();
            _tradeClubIndex = 0; _tradeSent.Clear(); _tradeReceived.Clear();
            _businessTab = 0; _medicalHistory = false;
            _careerTab = 0; _careerSort = 0; _careerOwnOnly = true;
            _rivalTab = 0; _rivalFocus = -1;
            _clubhouseTab = 0; _clubhouseFilter = 0; _clubhouseNotice = "";
            _selectedDifficulty = _session.Difficulty; _selectedClubColor = _session.ClubColor;
            _tutorialNotice = ""; InvalidateTutorialUI();
        }
        private SaveSlotInfo LatestSaveForResume()
        {
            var slots = new List<SaveSlotInfo>();
            for (int slot = 0; slot <= GameSaveStore.ManualSlots; slot++)
            {
                slots.Add(GameSaveStore.Inspect(slot));
                slots.Add(GameSaveStore.Inspect(slot, true));
            }
            return SaveResumeSelector.Latest(slots);
        }

        private void ResumeLatest(SaveSlotInfo selected)
        {
            if (selected == null) return;
            // Selecting a backup is always explicit. Current records have a confirmation as well.
            ConfirmSlotLoad(selected.Slot, selected.Backup, true);
        }

        private bool TrySaveCurrent(int slot, out string error)
        {
            if (_session == null) { error = "현재 운영 중인 구단이 없습니다."; return false; }
            bool ironman=_session.IsIronman;
            if(ironman&&(_ironmanInvalidTurn||slot!=0)){error="철인 모드는 전용 정상 진행만 저장할 수 있습니다.";return false;}
            int destinationSlot=ironman?GameSaveStore.IronmanSlot:slot;
            try
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                var clock = System.Diagnostics.Stopwatch.StartNew();
#endif
                PrepareSessionForSave();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                long prepareMs = clock.ElapsedMilliseconds;
#endif
                bool success = GameSaveStore.TrySave(destinationSlot, _session, out error);
                if(ironman){if(success)ClearIronmanIssue();else{_ironmanSaveIssue=error??"자동 저장 실패";_ironmanRecoveryShown=false;}}
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                var io = GameSaveStore.LastSaveTiming;
                Debug.Log("[Save] slot " + slot + " preparation " + prepareMs + " ms, total store " +
                    (clock.ElapsedMilliseconds - prepareMs) + " ms, graph/codec " + (io?.GraphMs??0).ToString("0") +
                    " ms, hash " + (io?.HashMs??0).ToString("0") + " ms, backup validation " + (io?.RepairMs??0).ToString("0") +
                    " ms, archive " + (io?.ArchiveMs??0).ToString("0") + " ms / new chunks " +
                    (io?.NewArchiveChunks??0) + ", disk commit " + (io?.CommitMs??0).ToString("0") + " ms, success=" + success);
#endif
                if (success && slot == 0)
                {
                    _recruitmentSave.Acknowledge(_session);
                    _normalProgressSave.Acknowledge(_session, _session.Calendar.CurrentDate);
                    RefreshRecruitmentSaveStatus();
                }
                if (success && DynastyEnding.IsComplete(_session)) RegisterCompletedOwnerCareer();
                return success;
            }
            catch (Exception ex) { error = ex.Message; if(ironman){_ironmanSaveIssue=error;_ironmanRecoveryShown=false;} Debug.LogException(ex); return false; }
        }

        private string AutoSaveReport()
        {
            if (_session == null) return "";
            return TrySaveCurrent(0, out string error) ?
                "\n\n자동 저장 완료" : "\n\n자동 저장 실패: " + error + (_session.IsIronman?"\n저장될 때까지 진행이 중지됩니다.":"\n수동 저장을 다시 시도할 수 있습니다.");
        }
        private void AutoSaveAfterDraft() => QueueRecruitmentAutoSave();

        private void ShowSaveCenter(bool fromTitle)
        {
            if(_session?.IsIronman==true){ShowIronmanSaveCenter();return;}
            var dialog = fromTitle ? RosterDialog("SaveCenter", 0.09f, 0.06f) : CreateWorkspacePage(MainSection.Settings, 0, "SaveCenter", "설정");
            TradeLabel(dialog.transform, "저장 및 불러오기", 40, _white, 0.045f, 0.91f, 0.70f, 0.98f, true);
            if (!fromTitle)
            {
                var music = RuntimeUI.Button(dialog.transform, "음악 설정", _panel2, _white,
                    new Vector2(.75f, .915f), new Vector2(.955f, .98f), Vector2.zero, Vector2.zero, ShowBgmSettings);
                music.GetComponentInChildren<Text>().fontSize = 21;
            }
            string sub = fromTitle || _session == null ? "저장된 구단을 선택해 이어서 운영하세요." :
                _session.ClubName + "  ·  " + FormatDate(_session.Calendar.CurrentDate) + "  ·  현재 진행을 수동 저장할 수 있습니다." + RecruitmentSaveStatus;
            TradeLabel(dialog.transform, sub, 22, _muted, 0.045f, 0.85f, 0.95f, 0.91f);
            for (int i = 0; i <= GameSaveStore.ManualSlots; i++)
            {
                int slot = i;
                SaveSlotInfo data = GameSaveStore.Inspect(slot);
                SaveSlotInfo backup = GameSaveStore.Inspect(slot, true);
                float top = 0.83f - i * 0.175f;
                var card = RuntimeUI.Panel(dialog.transform, "SaveSlot" + slot, _panel2,
                    new Vector2(0.045f, top - 0.158f), new Vector2(0.955f, top), Vector2.zero, Vector2.zero);
                string status = !data.Exists ? "비어 있음" : !data.Valid ? "저장 파일 확인 필요" : data.ClubName;
                TradeLabel(card.transform, data.Label + "  ·  " + status, 28, data.Exists && !data.Valid ? new Color(1f, 0.66f, 0.39f) : _white,
                    0.025f, 0.56f, 0.58f, 0.96f, true);
                string detail = data.Valid ? data.OwnerName + " / " + data.Difficulty + " / " + data.GameDate.ToString("yyyy.MM.dd") +
                    " / 현금 " + FormatMoney(data.CashEok) + "\n저장 " + data.SavedUtc.ToLocalTime().ToString("yyyy.MM.dd HH:mm") :
                    data.Exists ? "파일 형식 또는 길이를 확인하지 못했습니다." : (slot == 0 ? "일반진행 7일·주요 일정, 빠른진행 완료 시 자동 저장" : "단일 파일 수동 저장 가능");
                if (data.Valid && DynastyEnding.IsComplete(data.GameDate)) detail += "  ·  100년 완료";
                if (data.Valid && data.Version < GameSaveStore.FormatVersion) detail += "  ·  이전 버전(복원 시 변환)";
                if (backup.Valid) detail += "  ·  백업 " + backup.GameDate.ToString("yyyy.MM.dd");
                TradeLabel(card.transform, detail, 19, _muted, 0.025f, 0.05f, 0.59f, 0.56f);
                var save = RuntimeUI.Button(card.transform, slot == 0 ? (HasPendingAutoSave ? "지금 저장" : "자동 전용") : "저장", _session == null ? _panel : _session.ClubColor, _white,
                    new Vector2(0.60f, 0.18f), new Vector2(0.72f, 0.82f), Vector2.zero, Vector2.zero,
                    () => ConfirmSlotSave(slot, data));
                save.interactable = !fromTitle && _session != null && (slot > 0 || HasPendingAutoSave);
                save.GetComponentInChildren<Text>().fontSize = 20;
                var load = RuntimeUI.Button(card.transform, "불러오기", _panel, _white,
                    new Vector2(0.735f, 0.18f), new Vector2(0.855f, 0.82f), Vector2.zero, Vector2.zero,
                    () => ConfirmSlotLoad(slot, false, fromTitle));
                load.interactable = data.Valid;
                load.GetComponentInChildren<Text>().fontSize = 19;
                var restore = RuntimeUI.Button(card.transform, "백업", _panel, _white,
                    new Vector2(0.87f, 0.18f), new Vector2(0.985f, 0.82f), Vector2.zero, Vector2.zero,
                    () => ConfirmSlotLoad(slot, true, fromTitle));
                restore.interactable = backup.Valid;
                restore.GetComponentInChildren<Text>().fontSize = 20;
            }
            if (!fromTitle && _session != null)
            {
                var title = RuntimeUI.Button(dialog.transform, "타이틀 복귀", _panel2, _white,
                    new Vector2(.045f, .035f), new Vector2(.23f, .105f), Vector2.zero, Vector2.zero, () => OpenExitDialog(false));
                title.GetComponentInChildren<Text>().fontSize = 20;
                var exit = RuntimeUI.Button(dialog.transform, "게임 종료", _panel2, _white,
                    new Vector2(.245f, .035f), new Vector2(.40f, .105f), Vector2.zero, Vector2.zero, () => OpenExitDialog(true));
                exit.GetComponentInChildren<Text>().fontSize = 20;
            }
            TradeLabel(dialog.transform, "자동저장은 Saves 폴더 전체 백업 · 수동저장은 단일 파일로 이동 가능", 17, _muted,
                fromTitle || _session == null ? 0.045f : 0.42f, 0.035f, 0.77f, 0.105f);
            RuntimeUI.Button(dialog.transform, fromTitle ? "닫기" : "홈", _panel2, _white,
                new Vector2(0.79f, 0.035f), new Vector2(0.955f, 0.105f), Vector2.zero, Vector2.zero, fromTitle ? (Action)CloseModal : () => ShowHome());
        }
        private void ConfirmSlotSave(int slot, SaveSlotInfo info)
        {
            if (_session == null || _session.IsIronman) return;
            if (slot == 0) { if (HasPendingAutoSave) SaveToSlot(0); return; }
            if (info.Exists)
                ShowConfirmModal("저장 덮어쓰기", info.Label + "의 기존 기록을 교체합니다. 이전 파일은 백업에 보관됩니다.", "저장", () => SaveToSlot(slot));
            else SaveToSlot(slot);
        }
        private void SaveToSlot(int slot)
        {
            if (_session == null) return;
            bool success = TrySaveCurrent(slot, out string error);
            if (success && slot == 0) ShowSaveCenter(false);
            ShowModal(success ? "저장 완료" : "저장 실패", success ? (slot == 0 ? "자동 저장 슬롯" : "슬롯 " + slot) + "에 현재 구단 운영 기록을 저장했습니다." : error, "확인");
        }
        private void ConfirmSlotLoad(int slot, bool backup, bool fromTitle)
        {
            if(_session?.IsIronman==true||(slot==GameSaveStore.IronmanSlot&&(!fromTitle||backup||_session!=null)))return;
            var data = GameSaveStore.Inspect(slot, backup);
            if (!data.Valid) { ShowModal("불러오기 불가", data.Error ?? "저장 파일이 없습니다.", "확인"); return; }
            string message = data.Label + (backup ? " (이전 백업)" : "") + "\n" + data.ClubName + " / " + data.GameDate.ToString("yyyy.MM.dd") +
                (!fromTitle && _session != null ? "\n현재 저장하지 않은 진행은 사라집니다." : "");
            ShowConfirmModal("구단 불러오기", message, "불러오기", () => LoadFromSlot(slot, backup));
        }
        private void LoadFromSlot(int slot, bool backup)
        {
            if(_session?.IsIronman==true||(slot==GameSaveStore.IronmanSlot&&(backup||_session!=null)))return;
            if (!GameSaveStore.TryLoad(slot, backup, out var loaded, out string error))
            {
                Debug.LogWarning("Baseball Dynasty load failed: " + error);
                var available = !backup&&slot!=GameSaveStore.IronmanSlot ? GameSaveStore.Inspect(slot, true) : null;
                if (available != null && available.Valid)
                    ShowConfirmModal("이전 백업 복원", "현재 저장을 불러오지 못했습니다. 현재 진행은 유지 중입니다.\n백업: " +
                        available.ClubName + " / " + available.GameDate.ToString("yyyy.MM.dd") +
                        "\n이 이전 기록을 불러오겠습니까?", "복원", () => LoadFromSlot(slot, true));
                else ShowModal("불러오기 실패", error + "\n현재 진행은 변경되지 않았습니다.", "확인");
                return;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var io = GameSaveStore.LastLoadTiming;
            Debug.Log("[Load] slot " + slot + " hash " + (io?.HashMs??0).ToString("0") + " ms, graph/codec " +
                (io?.GraphMs??0).ToString("0") + " ms, validation/migration " + (io?.MigrationMs??0).ToString("0") + " ms");
#endif
            // 모든 검사 후에만 기존 세션을 교체한다.
            _session = loaded;
            ResetSessionNavigation();
            if ((slot == 0||slot==GameSaveStore.IronmanSlot) && !backup) _normalProgressSave.Acknowledge(_session, _session.Calendar.CurrentDate);
            if (DynastyEnding.IsComplete(_session)) { RegisterCompletedOwnerCareer(); ShowDynastyEnding(); return; }
            if (_session.Draft.InProgress) ShowDraftMarket();
            else ShowHome();
            ShowModal("불러오기 완료", _session.ClubName + " / " + FormatDate(_session.Calendar.CurrentDate) +
                (backup ? "\n이전 백업 저장본에서 복원했습니다." : "\n저장된 선수단과 시즌 기록에서 이어서 운영합니다."), "확인");
        }
    }
}
