using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private const float TutorialStripHeight = .185f;
        private GameObject _tutorialStrip, _tutorialOutline;
        private bool _tutorialDirty = true, _tutorialVisible;
        private string _tutorialNotice = "";
        private readonly Vector3[] _tutorialCorners = new Vector3[4];

        private void InvalidateTutorialUI() => _tutorialDirty = true;
        private bool TutorialModalOpen => _modalLayer != null && _modalLayer.GetComponent<Image>().raycastTarget;

        private void SaveTutorialProgress()
        {
            // Do not accidentally write the full graph on every market repaint.
            if (HasPendingRecruitmentSave) { _tutorialNotice = ""; InvalidateTutorialUI(); return; }
            _tutorialNotice = TrySaveCurrent(0, out string error) ? "" : "안내 진행 자동 저장 실패 · 설정에서 수동 저장하세요.";
            if (_tutorialNotice.Length > 0) Debug.LogWarning("Tutorial save: " + error);
            InvalidateTutorialUI();
        }

        private void RecordTutorial(TutorialAction action)
        {
            if (_session?.Tutorial?.Record(action) == true) SaveTutorialProgress();
        }

        private void UpdateTutorialUI()
        {
            if (_safeArea == null || _screen == null || _modalLayer == null) return;
            var progress = _session?.Tutorial;
            bool visible = progress != null && (progress.Current != null || progress.NextTip != null);
            if (visible != _tutorialVisible)
            {
                _tutorialVisible = visible; _tutorialDirty = true;
                var minimum = new Vector2(0f, visible ? TutorialStripHeight : 0f);
                RuntimeUI.Rect(_screen).anchorMin = minimum;
                RuntimeUI.Rect(_modalLayer).anchorMin = minimum;
            }
            if (!visible)
            {
                if (_tutorialStrip != null) _tutorialStrip.SetActive(false);
                if (_tutorialOutline != null) _tutorialOutline.SetActive(false);
                return;
            }
            if (_tutorialStrip == null)
            {
                _tutorialStrip = RuntimeUI.Panel(_safeArea, "TutorialGuide", new Color(.035f, .065f, .102f, 1f),
                    Vector2.zero, new Vector2(1f, TutorialStripHeight), Vector2.zero, Vector2.zero);
                _tutorialDirty = true;
            }
            _tutorialStrip.SetActive(true);
            if (_tutorialDirty)
            {
                _tutorialDirty = false;
                DrawTutorialStrip(progress);
            }
            UpdateTutorialOutline(progress);
            _tutorialStrip.transform.SetAsLastSibling();
        }

        private void GuideText(Transform parent, string text, int size, Color color, float x1, float y1, float x2, float y2, bool bold = false)
        {
            var label = RuntimeUI.Label(parent, text, size, color, TextAnchor.MiddleLeft, bold ? FontStyle.Bold : FontStyle.Normal,
                new Vector2(x1, y1), new Vector2(x2, y2), Vector2.zero, Vector2.zero);
            label.raycastTarget = false;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = Math.Max(13, size - 6); label.resizeTextMaxSize = size;
        }

        private Button GuideButton(Transform parent, string label, float x1, float y1, float x2, float y2, Action action, bool primary = false)
        {
            var button = RuntimeUI.Button(parent, label, primary ? _session.ClubColor : _panel2, _white,
                new Vector2(x1, y1), new Vector2(x2, y2), Vector2.zero, Vector2.zero, action);
            var text = button.GetComponentInChildren<Text>();
            text.fontSize = 21; text.resizeTextForBestFit = true; text.resizeTextMinSize = 15; text.resizeTextMaxSize = 21;
            return button;
        }

        private string TutorialSpeaker(string role)
        {
            var staff = _session.Staff.Members.FirstOrDefault(member => member.RoleLabel == role);
            return staff == null ? role : role + " " + staff.Name;
        }

        private void DrawTutorialStrip(TutorialProgress progress)
        {
            RemoveChildren(_tutorialStrip.transform);
            var parent = _tutorialStrip.transform;
            var border = RuntimeUI.Panel(parent, "GuideAccent", new Color(.91f, .72f, .30f, 1f),
                new Vector2(0, .98f), Vector2.one, Vector2.zero, Vector2.zero);
            border.GetComponent<Image>().raycastTarget = false;
            if (progress.Current != null)
            {
                var lesson = progress.Current;
                var missing = TutorialCatalog.FirstMissing(progress.Missing);
                bool last = progress.Step == TutorialCatalog.Lessons.Length - 1;
                GuideText(parent, "튜토리얼 " + (progress.Step + 1) + " / " + TutorialCatalog.Lessons.Length + "  ·  " + lesson.Title,
                    26, _white, .018f, .72f, .68f, .96f, true);
                GuideText(parent, TutorialSpeaker(lesson.Speaker) + "  |  " + lesson.Text, 23, _white, .018f, .33f, .69f, .71f);
                string goal = progress.Ready ? (lesson.Required == TutorialAction.None ? "안내를 읽고 계속하세요." : "완료 · 다음 단계로 이동할 수 있습니다.") :
                    "할 일: " + TutorialCatalog.Goal(missing);
                if (_tutorialNotice.Length > 0) goal += "  ·  " + _tutorialNotice;
                GuideText(parent, goal, 21, progress.Ready ? _green : new Color(.95f, .79f, .46f), .018f, .04f, .69f, .31f, true);

                var go = GuideButton(parent, "메뉴 이동", .71f, .52f, .835f, .91f, () => OpenTutorialGoal(missing));
                go.interactable = missing != TutorialAction.None && !TutorialModalOpen;
                var next = GuideButton(parent, last ? "경영 시작" : "다음 단계", .845f, .52f, .98f, .91f,
                    () => { if (progress.Next()) { SaveTutorialProgress(); if (!progress.Active) FinishTutorialNotice(); } }, true);
                next.interactable = progress.Ready;
                var skipStep = GuideButton(parent, "단계 생략", .71f, .07f, .835f, .45f,
                    () => { if (progress.Next(true)) { SaveTutorialProgress(); if (!progress.Active) FinishTutorialNotice(); } });
                skipStep.interactable = !progress.Ready;
                GuideButton(parent, "전체 건너뛰기", .845f, .07f, .98f, .45f, () =>
                {
                    progress.Skip(); SaveTutorialProgress(); FinishTutorialNotice();
                });
            }
            else
            {
                var tip = progress.NextTip;
                if (tip == null) return;
                GuideText(parent, "첫 상황 안내  ·  " + tip.Title, 26, _white, .018f, .72f, .69f, .96f, true);
                GuideText(parent, tip.Text, 23, _white, .018f, .26f, .69f, .71f);
                GuideText(parent, _tutorialNotice.Length == 0 ? "설정 > 튜토리얼 및 도움말에서 다시 볼 수 있습니다." : _tutorialNotice,
                    19, _muted, .018f, .03f, .69f, .25f);
                var go = GuideButton(parent, "관련 메뉴", .71f, .52f, .835f, .91f, () => OpenTutorialTip(tip.Id));
                go.interactable = !TutorialModalOpen;
                GuideButton(parent, "확인", .845f, .52f, .98f, .91f, () =>
                { progress.Acknowledge(tip.Id); SaveTutorialProgress(); FinishTutorialNotice(); }, true);
                GuideButton(parent, "추가 안내 끄기", .71f, .07f, .98f, .45f, () =>
                { progress.SetHints(false); SaveTutorialProgress(); FinishTutorialNotice(); });
            }
        }

        private void FinishTutorialNotice()
        {
            if (_tutorialNotice.Length > 0 && _session?.Tutorial?.Current == null && _session?.Tutorial?.NextTip == null)
                ShowModal("안내 저장 실패", _tutorialNotice, "확인");
        }

        private void OpenTutorialGoal(TutorialAction action)
        {
            if (TutorialModalOpen) return;
            switch (action)
            {
                case TutorialAction.StaffDetail: ShowFrontOffice(); break;
                case TutorialAction.Finance: ShowFinance(); break;
                case TutorialAction.PotentialSort:
                case TutorialAction.PlayerDetail:
                case TutorialAction.RecentGames:
                case TutorialAction.Career: SetRosterLevel(RosterLevel.FirstTeam); break;
                case TutorialAction.Lineup: OpenLineup(); break;
                case TutorialAction.RivalLineup: OpenLineupAnalysis(); break;
                case TutorialAction.Market: ShowTransferMarket(); break;
                case TutorialAction.Foreign: ShowForeignPlayerMarket(); break;
                case TutorialAction.FA: OpenFAMarket(); break;
                case TutorialAction.Training: OpenDevelopmentCenter(); break;
                case TutorialAction.Medical: _medicalHistory = false; ShowInjuryCenter(); break;
                case TutorialAction.Facilities: ShowFacilities(); break;
                case TutorialAction.Schedule: OpenLeagueSchedule(); break;
                case TutorialAction.News: OpenMainSection(MainSection.News); break;
                case TutorialAction.Standings: OpenLeague(); break;
            }
        }

        private void OpenTutorialTip(TutorialTip tip)
        {
            if (TutorialModalOpen) return;
            switch (tip)
            {
                case TutorialTip.Renewal: ShowRenewalList(); break;
                case TutorialTip.ForeignContract: ShowForeignPlayerMarket(); break;
                case TutorialTip.FirstGame: ShowHome(); break;
                case TutorialTip.Injury: _medicalHistory = false; ShowInjuryCenter(); break;
                case TutorialTip.Draft: OpenDraftMarket(); break;
                case TutorialTip.FreeAgency: OpenFAMarket(); break;
                case TutorialTip.Deficit:
                case TutorialTip.CapExceeded: ShowFinance(); break;
                case TutorialTip.Postseason:
                    _viewFutures = false; _leagueSeasonIndex = _session.League.Seasons.Count - 1; _leagueTab = 4; ShowLeague(); break;
                case TutorialTip.Retirement: ShowHallOfFame(); break;
                case TutorialTip.SeasonEnd: OpenInternalSection(MainSection.League, 3); break;
            }
        }

        private static RectTransform GuideFind(Transform parent, string name, bool prefix = false)
        {
            if (parent == null) return null;
            return parent.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t =>
                prefix ? t.name.StartsWith(name, StringComparison.Ordinal) : t.name == name);
        }

        private static RectTransform GuideRow(Transform parent, string container)
        {
            var root = GuideFind(parent, container);
            return root == null ? null : root.GetComponentsInChildren<Button>(false)
                .Where(b => b.interactable).Select(b => b.GetComponent<RectTransform>()).FirstOrDefault();
        }

        private RectTransform TutorialTarget(TutorialAction action)
        {
            var root = _screen.transform;
            if (TutorialModalOpen)
            {
                if (action == TutorialAction.RecentGames) return GuideFind(_modalLayer.transform, "Button_최근 경기");
                if (action == TutorialAction.Career) return GuideFind(_modalLayer.transform, "Button_커리어") ??
                    GuideFind(_modalLayer.transform, "Button_선수 창으로");
                return null;
            }
            RectTransform Nav(string submenu, string main) => GuideFind(root, "Button_" + submenu) ?? GuideFind(root, "Button_" + main, true);
            switch (action)
            {
                case TutorialAction.StaffDetail: return GuideRow(root, "StaffScroll") ?? Nav("프런트", "구단  [");
                case TutorialAction.Finance: return Nav("재정", "구단  [");
                case TutorialAction.PotentialSort: return GuideFind(GuideFind(root, "RosterHeader"), "Button_잠재", true) ?? Nav("1군", "선수단  [");
                case TutorialAction.PlayerDetail:
                case TutorialAction.RecentGames:
                case TutorialAction.Career: return GuideRow(root, "RosterScroll") ?? Nav("1군", "선수단  [");
                case TutorialAction.Lineup: return Nav("라인업", "선수단  [");
                case TutorialAction.RivalLineup:
                    return GuideFind(root, "TutorialRivalClub_1") ?? GuideFind(root, "Button_10개 구단 전력분석실") ?? Nav("전력분석실", "선수단  [");
                case TutorialAction.Market: return Nav("선수수급", "선수단  [");
                case TutorialAction.Foreign: return GuideRow(root, "Market_외국인 선수") ?? Nav("선수수급", "선수단  [");
                case TutorialAction.FA: return GuideRow(root, "Market_FA 시장") ?? Nav("선수수급", "선수단  [");
                case TutorialAction.Training: return GuideFind(root, "TutorialTrainingFirst") ?? Nav("훈련", "선수단  [");
                case TutorialAction.Medical: return Nav("메디컬", "선수단  [");
                case TutorialAction.Facilities: return Nav("시설", "구단  [");
                case TutorialAction.Schedule: return Nav("일정", "리그  [");
                case TutorialAction.News: return GuideFind(root, "Button_뉴스  [", true);
                case TutorialAction.Standings: return Nav("팀순위", "리그  [");
                default: return null;
            }
        }

        // The gold frame never consumes pointer events. Gameplay and normal modal
        // controls remain usable, including while the guide is visible.
        private void UpdateTutorialOutline(TutorialProgress progress)
        {
            var target = TutorialTarget(TutorialCatalog.FirstMissing(progress.Missing));
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                if (_tutorialOutline != null) _tutorialOutline.SetActive(false);
                return;
            }
            target.GetWorldCorners(_tutorialCorners);
            var min = (Vector2)_safeArea.InverseTransformPoint(_tutorialCorners[0]);
            var max = (Vector2)_safeArea.InverseTransformPoint(_tutorialCorners[2]);
            Rect safe = _safeArea.rect;
            if (safe.width <= 0 || safe.height <= 0 || max.x <= min.x || max.y <= min.y)
            { if (_tutorialOutline != null) _tutorialOutline.SetActive(false); return; }
            // Scrollable rows may leave the viewport. Do not draw a frame outside it.
            var scroll = target.GetComponentInParent<ScrollRect>();
            if (scroll != null && scroll.viewport != null)
            {
                scroll.viewport.GetWorldCorners(_tutorialCorners);
                min = Vector2.Max(min, (Vector2)_safeArea.InverseTransformPoint(_tutorialCorners[0]));
                max = Vector2.Min(max, (Vector2)_safeArea.InverseTransformPoint(_tutorialCorners[2]));
                if (max.x <= min.x || max.y <= min.y)
                { if (_tutorialOutline != null) _tutorialOutline.SetActive(false); return; }
            }
            if (_tutorialOutline == null)
            {
                _tutorialOutline = new GameObject("TutorialHighlight", typeof(RectTransform));
                _tutorialOutline.transform.SetParent(_safeArea, false);
                var color = new Color(1f, .79f, .29f, 1f);
                void Edge(string name, Vector2 a, Vector2 b, Vector2 offsetA, Vector2 offsetB)
                {
                    var edge = RuntimeUI.Panel(_tutorialOutline.transform, name, color, a, b, offsetA, offsetB);
                    edge.GetComponent<Image>().raycastTarget = false;
                }
                Edge("Top", new Vector2(0, 1), Vector2.one, new Vector2(-3, 0), new Vector2(3, 3));
                Edge("Bottom", Vector2.zero, new Vector2(1, 0), new Vector2(-3, -3), new Vector2(3, 0));
                Edge("Left", Vector2.zero, new Vector2(0, 1), new Vector2(-3, 0), Vector2.zero);
                Edge("Right", new Vector2(1, 0), Vector2.one, Vector2.zero, new Vector2(3, 0));
            }
            var rect = RuntimeUI.Rect(_tutorialOutline);
            rect.anchorMin = new Vector2((min.x - safe.xMin) / safe.width, (min.y - safe.yMin) / safe.height);
            rect.anchorMax = new Vector2((max.x - safe.xMin) / safe.width, (max.y - safe.yMin) / safe.height);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _tutorialOutline.SetActive(true);
            _tutorialOutline.transform.SetAsLastSibling();
        }

        private void ShowTutorialHelp()
        {
            var progress = _session.Tutorial;
            var page = CreateWorkspacePage(MainSection.Settings, 1, "TutorialHelp", "튜토리얼 및 도움말");
            TradeLabel(page.transform, "튜토리얼 및 도움말", 38, _white, .035f, .89f, .965f, .985f, true);
            string state = progress.Active ? "진행 중 · " + (progress.Step + 1) + " / " + TutorialCatalog.Lessons.Length :
                progress.Completed ? (progress.Skipped ? "완료 · 일부 단계 생략" : "완료") : progress.Skipped ? "건너뜀" : "미시작";
            TradeLabel(page.transform, state + "  ·  기존 구단 성적·날짜·계약은 변경하지 않습니다.", 23, _muted, .035f, .81f, .965f, .89f);
            RuntimeUI.Button(page.transform, progress.Active ? "이어하기" : "튜토리얼 시작", _session.ClubColor, _white,
                new Vector2(.035f, .71f), new Vector2(.32f, .80f), Vector2.zero, Vector2.zero, () =>
                { if (!progress.Active) { progress.Start(); SaveTutorialProgress(); } ShowHome(); });
            if (progress.Active)
                RuntimeUI.Button(page.transform, "처음부터", _panel2, _white,
                    new Vector2(.335f, .71f), new Vector2(.54f, .80f), Vector2.zero, Vector2.zero, () =>
                    { progress.Start(); SaveTutorialProgress(); ShowHome(); });
            RuntimeUI.Button(page.transform, progress.HintsEnabled ? "상황별 안내 켜짐" : "상황별 안내 꺼짐", _panel2, _white,
                new Vector2(.65f, .71f), new Vector2(.965f, .80f), Vector2.zero, Vector2.zero, () =>
                { progress.SetHints(!progress.HintsEnabled); SaveTutorialProgress(); ShowTutorialHelp(); });
            int count = TutorialCatalog.Lessons.Length + TutorialCatalog.Tips.Length;
            var content = RuntimeUI.ScrollArea(page.transform, "TutorialHelpScroll", new Vector2(.035f, .055f),
                new Vector2(.965f, .69f), Vector2.zero, Vector2.zero, count * 96f);
            int index = 0;
            void Add(string title, string text)
            {
                float y = -index++ * 96f;
                var row = RuntimeUI.Panel(content, "TutorialHelpRow", index % 2 == 0 ? _panel : _panel2,
                    new Vector2(0, 1), Vector2.one, new Vector2(0, y - 92f), new Vector2(0, y));
                TradeLabel(row.transform, title, 22, _white, .02f, .64f, .98f, .99f, true);
                GuideText(row.transform, text, 20, _muted, .02f, .06f, .98f, .64f);
            }
            foreach (var lesson in TutorialCatalog.Lessons) Add(lesson.Title + " · " + lesson.Speaker, lesson.Text);
            foreach (var tip in TutorialCatalog.Tips) Add("상황별 · " + tip.Title, tip.Text);
        }
    }
}
