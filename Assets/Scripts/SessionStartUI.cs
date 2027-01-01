using System;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _existingClubIndex;
        private InputField _existingOwnerInput;

        private Button SessionButton(Transform parent, string label, Color color, float x1, float y1, float x2, float y2,
            Action action, int size = 25)
        {
            var button = RuntimeUI.Button(parent, label, color, _white, new Vector2(x1, y1), new Vector2(x2, y2),
                Vector2.zero, Vector2.zero, action);
            var text = button.GetComponentInChildren<Text>();
            text.fontSize = size;
            text.resizeTextForBestFit = true; text.resizeTextMinSize = Math.Max(14, size - 5); text.resizeTextMaxSize = size;
            return button;
        }

        private void ShowExistingClubSelection()
        {
            ClearScreen();
            _existingClubIndex = 0;
            TradeLabel(_screen.transform, _creatingIronman?"철인 도전 · 구단 선택":"기존 구단 선택", 50, _white, .065f, .875f, .94f, .97f, true);
            TradeLabel(_screen.transform, "2027년 1월 1일 · 10개 가상 구단 중 하나를 인수해 시즌을 시작합니다.",
                25, _muted, .065f, .815f, .94f, .875f);

            var grid = RuntimeUI.Panel(_screen.transform, "ExistingClubGrid", _panel,
                new Vector2(.065f, .165f), new Vector2(.665f, .80f), Vector2.zero, Vector2.zero);
            var config = RuntimeUI.Panel(_screen.transform, "ExistingClubConfig", _panel,
                new Vector2(.69f, .165f), new Vector2(.935f, .80f), Vector2.zero, Vector2.zero);
            var selectedTitle = TradeLabel(config.transform, "", 30, _white, .055f, .83f, .945f, .97f, true);
            var selectedInfo = TradeLabel(config.transform, "", 22, _muted, .055f, .72f, .945f, .83f);
            TradeLabel(config.transform, "구단주명", 23, _muted, .055f, .63f, .945f, .72f, true);
            _existingOwnerInput = RuntimeUI.Input(config.transform, "구단주 이름", new Vector2(.055f, .53f), new Vector2(.945f, .63f),
                Vector2.zero, Vector2.zero);
            _existingOwnerInput.characterLimit = 20;
            TradeLabel(config.transform, "난이도", 23, _muted, .055f, .42f, .945f, .52f, true);
            var difficulty = SessionButton(config.transform, _selectedDifficulty, _panel2, .055f, .33f, .945f, .42f, CycleDifficulty);
            _difficultyText = difficulty.GetComponentInChildren<Text>();
            _difficultySummary = RuntimeUI.Label(config.transform, DifficultySummary(), 21, _white,
                TextAnchor.UpperLeft, FontStyle.Normal, new Vector2(.055f, .025f), new Vector2(.945f, .315f), Vector2.zero, Vector2.zero);

            var cards = new Button[StartingClubCatalog.All.Count];
            void Refresh()
            {
                foreach (var identity in StartingClubCatalog.All)
                {
                    bool picked = identity.Index == _existingClubIndex;
                    cards[identity.Index].GetComponent<Image>().color = picked ? identity.Color : _panel2;
                    cards[identity.Index].GetComponentInChildren<Text>().text =
                        (picked ? "✓ " : "") + identity.Name + "\n" + identity.City + " · " + identity.StadiumSeats.ToString("N0") + "석";
                }
                var club = StartingClubCatalog.Get(_existingClubIndex);
                selectedTitle.text = club.Name;
                selectedInfo.text = club.City + " · 퓨처스 " + FuturesLeague.DivisionName(FuturesLeague.Division(club.Index)) +
                    "\n홈구장 " + club.StadiumSeats.ToString("N0") + "석";
            }

            for (int position = 0; position < StartingClubCatalog.SelectionOrder.Count; position++)
            {
                int index = StartingClubCatalog.SelectionOrder[position];
                var identity = StartingClubCatalog.Get(index);
                float x = .025f + (position % 2) * .48f;
                float top = .968f - (position / 2) * .193f;
                var button = SessionButton(grid.transform, "", _panel2, x, top - .173f, x + .45f, top,
                    () => { _existingClubIndex = index; Refresh(); }, 28);
                // Keep each club's original color recognizable even when unselected.
                var strip = RuntimeUI.Panel(button.transform, "ClubColor", identity.Color,
                    Vector2.zero, new Vector2(.015f, 1f), Vector2.zero, Vector2.zero);
                strip.GetComponent<Image>().raycastTarget = false;
                if (ClubEmblems.Add(button.transform, ClubEmblems.Get(index), .035f, .06f, .29f, .94f) != null)
                {
                    var label = button.GetComponentInChildren<Text>();
                    label.rectTransform.anchorMin = new Vector2(.31f, .03f);
                    label.rectTransform.anchorMax = new Vector2(.97f, .97f);
                    label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                    label.alignment = TextAnchor.MiddleLeft;
                }
                cards[index] = button;
            }
            Refresh();
            SessionButton(_screen.transform, "뒤로", _panel2, .065f, .045f, .23f, .115f, ReturnFromClubSetup);
            SessionButton(_screen.transform, "구단 운영 시작", _accent, .715f, .045f, .935f, .115f, CreateExistingClub);
        }

        private void CreateExistingClub()
        {
            var identity = StartingClubCatalog.Get(_existingClubIndex);
            if(_creatingIronman){ConfirmIronmanStart(CreateExistingClubConfirmed);return;}
            if (GameSaveStore.Inspect(0).Exists || GameSaveStore.Inspect(0, true).Exists)
            {
                ShowConfirmModal("기존 구단 시작", identity.Name + "으로 새 게임을 시작합니다. 현재 자동 저장 슬롯이 교체될 수 있습니다. 수동 저장은 유지됩니다.",
                    "시작", CreateExistingClubConfirmed);
                return;
            }
            CreateExistingClubConfirmed();
        }

        private void CreateExistingClubConfirmed()
        {
            string owner = string.IsNullOrWhiteSpace(_existingOwnerInput.text) ? "구단주" : _existingOwnerInput.text.Trim();
            _session = DifficultyRules.CreateNewSession(_selectedDifficulty, _existingClubIndex);
            _session.OwnerName = owner;
            BeginNewClubSession(true);
        }

        private void BeginNewClubSession(bool existing)
        {
            ResetSessionNavigation();
            _session.Tutorial.Start();
            string saveMessage;
            if(_creatingIronman)
            {
                if(!InitializeIronman(out var error))
                {
                    _session=null;ClearIronmanIssue();ShowTitle();
                    ShowModal("철인 도전 시작 실패",error+"\n전용 시작 저장을 완료하지 못했습니다.","확인");return;
                }
                _creatingIronman=false;
                saveMessage="\n\n50년 철인 도전 · 전용 자동 저장 완료";
            }
            else saveMessage = AutoSaveReport();
            ShowHome();
            string result = existing ? "구단 인수 완료" : "구단 창단 완료";
            string introduction = existing ?
                _session.ClubName + "의 새 구단주가 되었습니다. 기존 선수단과 연고지·홈구장 정보를 이어받아 2027 시즌을 시작합니다." :
                _session.ClubName + "의 첫 시즌을 시작합니다.";
            ShowModal(result, introduction + "\n\n10개 구단의 정규시즌과 포스트시즌을 진행합니다. 경기와 선수 기용은 감독에게 맡깁니다." + saveMessage, "시작");
        }

        private void DrawSessionExitButtons(Transform parent)
        {
            SessionButton(parent, "타이틀 복귀", _panel2, .055f, .008f, .49f, .062f, () => OpenExitDialog(false), 18);
            SessionButton(parent, "게임 종료", _panel2, .505f, .008f, .945f, .062f, () => OpenExitDialog(true), 18);
        }

        private void OpenExitDialog(bool quit)
        {
            if (_progressBusy) return; // cannot abandon an unfinished simulation/save
            if (_session == null)
            {
                if (quit) ShowConfirmModal("게임 종료", "Baseball Dynasty를 종료하겠습니까?", "종료", QuitApplication);
                else ShowTitle();
                return;
            }

            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, .76f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "SessionExit", _panel,
                new Vector2(.26f, .27f), new Vector2(.74f, .73f), Vector2.zero, Vector2.zero);
            var root = dialog.transform;
            string target = quit ? "종료" : "타이틀 복귀";
            TradeLabel(root, target, 36, _white, .07f, .77f, .93f, .94f, true);
            if(_session.IsIronman)
            {
                TradeLabel(root,_session.ClubName+" · "+FormatDate(_session.Calendar.CurrentDate)+"\n철인 모드는 전용 자동 저장을 완료한 뒤에만 나갈 수 있습니다.",24,_muted,.07f,.35f,.93f,.76f);
                SessionButton(root,"저장 후 "+target,_session.ClubColor,.07f,.10f,.55f,.28f,()=>EndCurrentSession(quit,true),23);
                SessionButton(root,"취소",_panel2,.62f,.10f,.93f,.28f,CloseModal,23);
                return;
            }
            TradeLabel(root, _session.ClubName + " · " + FormatDate(_session.Calendar.CurrentDate) +
                "\n자동 저장 슬롯에 현재 구단을 저장한 뒤 " + (quit ? "게임을 종료할 수 있습니다." : "타이틀로 돌아갈 수 있습니다.") +
                "\n저장하지 않고 나가면 마지막 저장 이후의 변경사항이 사라집니다.",
                24, _muted, .07f, .35f, .93f, .76f);
            SessionButton(root, "저장 후 " + target, _session.ClubColor, .07f, .21f, .55f, .34f, () => EndCurrentSession(quit, true), 23);
            SessionButton(root, "저장하지 않고 " + target, _panel2, .07f, .055f, .55f, .185f, () => EndCurrentSession(quit, false), 22);
            SessionButton(root, "취소", _panel2, .62f, .055f, .93f, .185f, CloseModal, 23);
        }

        private void EndCurrentSession(bool quit, bool save)
        {
            if (_progressBusy || _session == null || IronmanBlocked) return;
            bool ironman=_session.IsIronman;
            if(ironman)save=true;
            if (save && !TrySaveCurrent(0, out string error))
            {
                ShowModal("저장 실패", error + "\n현재 구단과 진행 정보는 유지됩니다. 저장 후 다시 시도하세요.", "확인");
                return;
            }
            _recruitmentSave.Reset(); // explicit discard or successful save; never leak to another session
            _normalProgressSave.Reset();
            _normalReplayInProgress = false;
            _recruitmentDateLabel = null;
            _session = null;
            if (quit)
            {
                QuitApplication();
                return;
            }
            ShowTitle();
            if (save) ShowModal("저장 완료",ironman?"다이너스티 모드 > 철인 이어하기에서 재개할 수 있습니다.":"자동 저장 슬롯에 구단을 기록했습니다. 일반 > 이어하기 또는 저장 슬롯에서 다시 시작할 수 있습니다.", "확인");
        }

        private void QuitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
