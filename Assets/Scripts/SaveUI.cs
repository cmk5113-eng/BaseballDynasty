using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void ResetSessionNavigation()
        {
            _newsFilter = _newsPage = _newsClubId = 0;
            _scoutingMarket = 7; _scoutingPage = _scoutingType = 0; _scoutingSearch = "";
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
            _session.Newsroom.Synchronize(_session, _session.Calendar.CurrentDate);
            _session.Board.Ensure(_session, _session.Calendar.CurrentDate);
            return GameSaveStore.TrySave(slot, _session, out error);
        }

        private string AutoSaveReport()
        {
            if (_session == null) return "";
            return TrySaveCurrent(0, out string error) ?
                "\n\n자동 저장 완료" : "\n\n자동 저장 실패: " + error + "\n수동 저장을 다시 시도할 수 있습니다.";
        }
        private void AutoSaveAfterDraft()
        {
            string report = AutoSaveReport();
            if (report.Contains("실패")) ShowModal("자동 저장 실패", report.Trim(), "확인");
        }

        private void ShowSaveCenter(bool fromTitle)
        {
            var dialog = fromTitle ? RosterDialog("SaveCenter", 0.09f, 0.06f) : CreateWorkspacePage(MainSection.Settings, 0, "SaveCenter", "설정");
            TradeLabel(dialog.transform, "저장 및 불러오기", 40, _white, 0.045f, 0.91f, 0.95f, 0.98f, true);
            string sub = fromTitle || _session == null ? "저장된 구단을 선택해 이어서 운영하세요." :
                _session.ClubName + "  ·  " + FormatDate(_session.Calendar.CurrentDate) + "  ·  현재 진행을 수동 저장할 수 있습니다.";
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
                    data.Exists ? "파일 형식 또는 길이를 확인하지 못했습니다." : (slot == 0 ? "일정 진행 및 드래프트 지명 후 자동 저장" : "새 수동 저장 가능");
                if (data.Valid && data.Version < GameSaveStore.FormatVersion) detail += "  ·  이전 버전(복원 시 변환)";
                if (backup.Valid) detail += "  ·  백업 " + backup.GameDate.ToString("yyyy.MM.dd");
                TradeLabel(card.transform, detail, 19, _muted, 0.025f, 0.05f, 0.59f, 0.56f);
                var save = RuntimeUI.Button(card.transform, slot == 0 ? "자동 전용" : "저장", _session == null ? _panel : _session.ClubColor, _white,
                    new Vector2(0.60f, 0.18f), new Vector2(0.72f, 0.82f), Vector2.zero, Vector2.zero,
                    () => ConfirmSlotSave(slot, data));
                save.interactable = slot > 0 && !fromTitle && _session != null;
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
                var saveExit = RuntimeUI.Button(dialog.transform, "저장 후 타이틀", _session.ClubColor, _white,
                    new Vector2(0.045f, 0.035f), new Vector2(0.24f, 0.105f), Vector2.zero, Vector2.zero,
                    () => ShowConfirmModal("저장 후 타이틀", "현재 구단을 자동 저장 슬롯에 기록합니다. 기존 자동 저장은 백업으로 이동합니다.", "저장", SaveAndReturnToTitle));
                saveExit.GetComponentInChildren<Text>().fontSize = 19;
                var exit = RuntimeUI.Button(dialog.transform, "타이틀로", _panel2, _white,
                    new Vector2(0.25f, 0.035f), new Vector2(0.40f, 0.105f), Vector2.zero, Vector2.zero,
                    () => ShowConfirmModal("타이틀로 이동", "저장하지 않은 진행은 잃을 수 있습니다. 필요하면 먼저 저장하세요.", "이동",
                        () => { _session = null; ShowTitle(); }));
                exit.GetComponentInChildren<Text>().fontSize = 19;
            }
            TradeLabel(dialog.transform, "이전 저장본은 백업으로 유지됩니다. 불러올 때 본문 무결성을 검사합니다.", 17, _muted,
                fromTitle || _session == null ? 0.045f : 0.42f, 0.035f, 0.77f, 0.105f);
            RuntimeUI.Button(dialog.transform, fromTitle ? "닫기" : "홈", _panel2, _white,
                new Vector2(0.79f, 0.035f), new Vector2(0.955f, 0.105f), Vector2.zero, Vector2.zero, fromTitle ? (Action)CloseModal : ShowHome);
        }
        private void SaveAndReturnToTitle()
        {
            if (!TrySaveCurrent(0, out string error))
            {
                ShowModal("저장 실패", error + "\n현재 구단은 유지됩니다. 수동 저장을 다시 시도할 수 있습니다.", "확인");
                return;
            }
            _session = null;
            ShowTitle();
            ShowModal("저장 완료", "자동 저장 슬롯에 구단을 기록했습니다. 이어하기 또는 저장 슬롯에서 다시 불러올 수 있습니다.", "확인");
        }

        private void ConfirmSlotSave(int slot, SaveSlotInfo info)
        {
            if (slot == 0 || _session == null) return;
            if (info.Exists)
                ShowConfirmModal("저장 덮어쓰기", info.Label + "의 기존 기록을 교체합니다. 이전 파일은 백업에 보관됩니다.", "저장", () => SaveToSlot(slot));
            else SaveToSlot(slot);
        }
        private void SaveToSlot(int slot)
        {
            if (_session == null) return;
            bool success = TrySaveCurrent(slot, out string error);
            ShowModal(success ? "저장 완료" : "저장 실패", success ? "슬롯 " + slot + "에 현재 구단 운영 기록을 저장했습니다." : error, "확인");
        }
        private void ConfirmSlotLoad(int slot, bool backup, bool fromTitle)
        {
            var data = GameSaveStore.Inspect(slot, backup);
            if (!data.Valid) { ShowModal("불러오기 불가", data.Error ?? "저장 파일이 없습니다.", "확인"); return; }
            string message = data.Label + (backup ? " (이전 백업)" : "") + "\n" + data.ClubName + " / " + data.GameDate.ToString("yyyy.MM.dd") +
                (!fromTitle && _session != null ? "\n현재 저장하지 않은 진행은 사라집니다." : "");
            ShowConfirmModal("구단 불러오기", message, "불러오기", () => LoadFromSlot(slot, backup));
        }
        private void LoadFromSlot(int slot, bool backup)
        {
            if (!GameSaveStore.TryLoad(slot, backup, out var loaded, out string error))
            {
                Debug.LogWarning("Baseball Dynasty load failed: " + error);
                var available = !backup ? GameSaveStore.Inspect(slot, true) : null;
                if (available != null && available.Valid)
                    ShowConfirmModal("이전 백업 복원", "현재 저장을 불러오지 못했습니다. 현재 진행은 유지 중입니다.\n백업: " +
                        available.ClubName + " / " + available.GameDate.ToString("yyyy.MM.dd") +
                        "\n이 이전 기록을 불러오겠습니까?", "복원", () => LoadFromSlot(slot, true));
                else ShowModal("불러오기 실패", error + "\n현재 진행은 변경되지 않았습니다.", "확인");
                return;
            }
            // 모든 검사 후에만 기존 세션을 교체한다.
            _session = loaded;
            ResetSessionNavigation();
            if (_session.Draft.InProgress) ShowDraftMarket();
            else ShowHome();
            ShowModal("불러오기 완료", _session.ClubName + " / " + FormatDate(_session.Calendar.CurrentDate) +
                (backup ? "\n이전 백업 저장본에서 복원했습니다." : "\n저장된 선수단과 시즌 기록에서 이어서 운영합니다."), "확인");
        }
    }
}
