using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public enum MainSection { News, Home, Club, Roster, League, Search, Settings }

    public static class NavigationCatalog
    {
        public static readonly string[] MainLabels = { "뉴스", "홈", "구단", "선수단", "리그", "검색", "설정" };
        public static readonly KeyCode[] Shortcuts = { KeyCode.N, KeyCode.H, KeyCode.C, KeyCode.T, KeyCode.L, KeyCode.F, KeyCode.O };

        public static string[] Sections(MainSection section) => section switch
        {
            MainSection.News => new[] { "최근소식", "내소식", "구단별소식", "리그소식" },
            MainSection.Club => new[] { "구단정보", "프런트", "재정", "시설", "사업" },
            MainSection.Roster => new[] { "1군", "2군", "훈련", "메디컬", "선수수급", "라인업", "전력분석실" },
            MainSection.League => new[] { "일정", "팀순위", "선수순위", "기록실", "명예의 전당" },
            MainSection.Settings => new[] { "저장 / 불러오기", "튜토리얼 및 도움말" },
            _ => Array.Empty<string>()
        };

        public static MainSection? FromKey(KeyCode key)
        {
            int i = Array.IndexOf(Shortcuts, key);
            return i < 0 ? (MainSection?)null : (MainSection)i;
        }
    }

    public sealed partial class BaseballDynastyApp
    {
        private void Update()
        {
            if (_session == null || _screen == null || _modalLayer == null) return;
            // Do not consume letters while editing text or dismiss a pending confirmation.
            if (_modalLayer.GetComponent<Image>().raycastTarget) return;
            var selected = EventSystem.current?.currentSelectedGameObject;
            var input = selected == null ? null : selected.GetComponentInParent<InputField>();
            if (input != null && input.isFocused) return;
            for (int i = 0; i < NavigationCatalog.Shortcuts.Length; i++)
                if (UnityEngine.Input.GetKeyDown(NavigationCatalog.Shortcuts[i]))
                {
                    OpenMainSection((MainSection)i);
                    break;
                }
        }

        private void OpenMainSection(MainSection section)
        {
            if (_session == null) return;
            // Settings remains reachable after a failed autosave so manual recovery is possible.
            if (!FlushPendingRecruitmentSave(section != MainSection.Settings) && section != MainSection.Settings) return;
            if (DynastyEnding.IsComplete(_session) && (section == MainSection.Club || section == MainSection.Roster || section == MainSection.Search))
            {
                ShowHome();
                return;
            }
            switch (section)
            {
                case MainSection.News: _newsFilter = 0; _newsPage = 0; ShowNews(); break;
                case MainSection.Home: ShowHome(); break;
                case MainSection.Club: ShowClubStatus(); break;
                case MainSection.Roster: SetRosterLevel(RosterLevel.FirstTeam); break;
                case MainSection.League: OpenLeagueSchedule(); break;
                case MainSection.Search: OpenScoutingCenter(); break;
                case MainSection.Settings: ShowSaveCenter(false); break;
            }
        }

        private void OpenInternalSection(MainSection section, int index)
        {
            if (!FlushPendingRecruitmentSave(section != MainSection.Settings) && section != MainSection.Settings) return;
            switch (section)
            {
                case MainSection.News: _newsFilter = index; _newsPage = 0; ShowNews(); break;
                case MainSection.Club:
                    switch (index)
                    {
                        case 0: ShowClubStatus(); break;
                        case 1: ShowFrontOffice(); break;
                        case 2: ShowFinance(); break;
                        case 3: ShowFacilities(); break;
                        case 4: OpenBusiness(); break;
                    }
                    break;
                case MainSection.Roster:
                    switch (index)
                    {
                        case 0: SetRosterLevel(RosterLevel.FirstTeam); break;
                        case 1: SetRosterLevel(RosterLevel.SecondTeam); break;
                        case 2: OpenDevelopmentCenter(); break;
                        case 3: _medicalHistory = false; ShowInjuryCenter(); break;
                        case 4: ShowTransferMarket(); break;
                        case 5: OpenLineup(); break;
                        case 6: OpenLineupAnalysis(); break;
                    }
                    break;
                case MainSection.League:
                    _viewFutures = false;
                    _leagueSeasonIndex = _session.League.Seasons.Count - 1;
                    _leagueMonth = 0; _leagueSchedulePage = 0; _leagueOwnOnly = false;
                    switch (index)
                    {
                        case 0: _leagueTab = 1; _leagueOwnOnly = true; ShowLeague(); break;
                        case 1: _leagueTab = 0; ShowLeague(); break;
                        case 2: _leagueTab = 2; ShowLeague(); break;
                        case 3: _leagueTab = 5; ShowLeague(); break;
                        case 4: ShowHallOfFame(); break;
                    }
                    break;
                case MainSection.Settings: if (index == 1) ShowTutorialHelp(); else ShowSaveCenter(false); break;
            }
        }

        private int LeagueNavigationIndex()
        {
            if (_leagueTab == 0) return 1;
            if (_leagueTab == 1 || _leagueTab == 10 || (!_viewFutures && _leagueTab == 4)) return 0;
            if (_leagueTab == 2 || _leagueTab == 3 || _leagueTab == 8 || _leagueTab == 9 || _leagueTab == 11 || (_viewFutures && _leagueTab == 4)) return 2;
            return 3;
        }

        // All existing full pages and new workspace pages share these exact seven destinations.
        private void DrawMainNavigation(Transform parent, MainSection active, int internalIndex = -1)
        {
            // All existing workspaces share this entry point, including legacy
            // screens with their own sidebar construction. Replace only BD's
            // placeholder when the selected official identity has a crest.
            var ownClub = _session.League.Clubs[0];
            var emblem = ClubEmblems.ForClub(ownClub, _session.ClubName);
            if (emblem != null)
            {
                foreach (Transform child in parent)
                {
                    var label = child.GetComponent<Text>();
                    if (label != null && label.text == "BD") label.gameObject.SetActive(false);
                }
                ClubEmblems.Add(parent, emblem, .055f, .87f, .29f, .975f);
            }
            var names = NavigationCatalog.MainLabels;
            for (int i = 0; i < names.Length; i++)
            {
                var section = (MainSection)i;
                float y = .816f - i * .058f;
                var button = RuntimeUI.Button(parent, names[i] + "  [" + NavigationCatalog.Shortcuts[i] + "]",
                    section == active ? _session.ClubColor : Color.clear, section == active ? _white : _muted,
                    new Vector2(.055f, y), new Vector2(.945f, y + .052f), Vector2.zero, Vector2.zero,
                    () => OpenMainSection(section));
                if (DynastyEnding.IsComplete(_session) && (section == MainSection.Club || section == MainSection.Roster || section == MainSection.Search))
                    button.interactable = false;
                var label = button.GetComponentInChildren<Text>();
                label.fontSize = 24; label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.offsetMin = new Vector2(18, 0);
            }
            DrawSessionExitButtons(parent);
            var tabs = NavigationCatalog.Sections(active);
            if (tabs.Length == 0) return;
            var line = RuntimeUI.Panel(parent, "NavigationDivider", _panel2,
                new Vector2(.06f, .448f), new Vector2(.94f, .451f), Vector2.zero, Vector2.zero);
            line.GetComponent<Image>().raycastTarget = false;
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                float step = tabs.Length > 5 ? .054f : .067f;
                float height = tabs.Length > 5 ? .048f : .058f;
                float y = .441f - height - i * step;
                var button = RuntimeUI.Button(parent, tabs[i], index == internalIndex ? _panel2 : Color.clear,
                    index == internalIndex ? _white : _muted,
                    new Vector2(.105f, y), new Vector2(.94f, y + height), Vector2.zero, Vector2.zero,
                    () => OpenInternalSection(active, index));
                var label = button.GetComponentInChildren<Text>();
                label.fontSize = 22; label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.offsetMin = new Vector2(12, 0);
            }
        }

        // Main pages use the same sidebar and remain navigable instead of opening a modal.
        private GameObject CreateWorkspacePage(MainSection section, int index, string name, string heading)
        {
            ClearScreen();
            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(.028f, .038f, .058f, 1f),
                Vector2.zero, new Vector2(.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(.08f, .88f), new Vector2(.28f, .96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(.30f, .88f), new Vector2(.95f, .96f), Vector2.zero, Vector2.zero);
            DrawMainNavigation(sidebar.transform, section, index);
            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(.045f, .058f, .083f, 1f),
                new Vector2(.16f, .91f), Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(top.transform, heading, 28, _white, .035f, 0, .41f, 1, true);
            DrawAdvanceDate(top.transform, .42f, .65f);
            TradeLabel(top.transform, "현금 " + FormatMoney(_session.Finance.CashEok), 22, _white, .65f, 0, .80f, 1, true);
            DrawAdvanceButtons(top.transform);
            return RuntimeUI.Panel(_screen.transform, name, _bg,
                new Vector2(.16f, 0), new Vector2(1, .91f), Vector2.zero, Vector2.zero);
        }

        private void ShowHallOfFame()
        {
            var page = CreateWorkspacePage(MainSection.League, 4, "HallOfFame", "명예의 전당");
            TradeLabel(page.transform, "명예의 전당", 38, _white, .035f, .89f, .965f, .98f, true);
            TradeLabel(page.transform, "헌액 선수 " + _session.Career.HallOfFame.Count + "명", 24, _muted,
                .035f, .79f, .60f, .89f);
            RuntimeUI.Button(page.transform, "은퇴·영구결번 및 통산 기록", _panel2, _white,
                new Vector2(.63f, .79f), new Vector2(.965f, .875f), Vector2.zero, Vector2.zero, OpenCareerCenter);
            DrawHallHistory(page.transform);
        }
    }
}
