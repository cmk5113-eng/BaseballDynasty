using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public enum SeasonPhase
    {
        SpringCamp,
        OpeningDay,
        AllStarBreak,
        PostSeason,
        Draft,
        Awards,
        StoveLeague,
        TradeDeadline,
        MonthlyTurn,
        ExpandedRoster
    }

    [Serializable]
    public sealed class SeasonMilestone
    {
        public SeasonPhase Phase;
        public DateTime Date;
        public string Title;
        public string Description;

        public SeasonMilestone(SeasonPhase phase, DateTime date, string title, string description)
        {
            Phase = phase;
            Date = date;
            Title = title;
            Description = description;
        }
    }

    public sealed class SeasonCalendar
    {
        public DateTime CurrentDate { get; private set; }

        public SeasonCalendar(int startYear)
        {
            CurrentDate = new DateTime(startYear, 1, 1);
        }

        public IReadOnlyList<SeasonMilestone> GetSchedule(int year)
        {
            return new List<SeasonMilestone>
            {
                new(SeasonPhase.SpringCamp, new DateTime(year, 2, 1), "스프링캠프", "새 시즌 준비를 위한 스프링캠프가 시작됩니다."),
                new(SeasonPhase.OpeningDay, new DateTime(year, 3, 25), "정규시즌 개막", "정규시즌이 개막합니다."),
                new(SeasonPhase.AllStarBreak, new DateTime(year, 7, 15), "올스타 브레이크", "전반기가 종료되고 올스타 휴식기에 들어갑니다."),
                new(SeasonPhase.TradeDeadline, new DateTime(year, 7, 31), "트레이드 마감일", "오늘까지 국내 선수 트레이드를 확정할 수 있습니다."),
                new(SeasonPhase.ExpandedRoster, new DateTime(year, 8, 25), "확대 엔트리", "정규시즌 막바지 확대 엔트리를 운영합니다."),
                new(SeasonPhase.Draft, DraftMarket.EventDate(year), "신인 드래프트", "다음 시즌 신인 선수 11라운드 지명을 진행합니다."),
                new(SeasonPhase.PostSeason, new DateTime(year, 10, 1), "포스트시즌", "가을야구 일정이 시작됩니다."),
                new(SeasonPhase.Awards, new DateTime(year, 11, 20), "시상식", "시즌을 결산하는 시상식이 열립니다."),
                new(SeasonPhase.StoveLeague, new DateTime(year, 12, 1), "스토브리그", "FA·트레이드·외국인 계약이 집중되는 스토브리그가 시작됩니다.")
            };
        }

        public SeasonMilestone GetNextMilestone()
        {
            foreach (var item in GetSchedule(CurrentDate.Year))
            {
                if (item.Date > CurrentDate)
                    return item;
            }

            return GetSchedule(CurrentDate.Year + 1)[0];
        }

        public SeasonMilestone GetNextTurn()
        {
            var milestone = GetNextMilestone();
            var nextMonth = new DateTime(CurrentDate.Year, CurrentDate.Month, 1).AddMonths(1);
            return nextMonth < milestone.Date ? new SeasonMilestone(SeasonPhase.MonthlyTurn, nextMonth, "월간 운영 보고", "지난 진행 구간의 경기, 육성 및 구단 운영을 정산합니다.") : milestone;
        }

        public SeasonMilestone AdvanceToNextMilestone()
        {
            var milestone = GetNextTurn();
            CurrentDate = milestone.Date;
            return milestone;
        }

        public void AdvanceOneDay()
        {
            CurrentDate = CurrentDate.AddDays(1);
        }

        public string GetPhaseLabel()
        {
            var yearSchedule = GetSchedule(CurrentDate.Year);
            SeasonMilestone latest = null;

            foreach (var item in yearSchedule)
            {
                if (item.Date <= CurrentDate)
                    latest = item;
            }

            if (latest == null)
                return "스토브리그";

            return latest.Title;
        }
    }

    public sealed class GameSession
    {
        public string ClubName = "한강 유니온즈";
        public string OwnerName = "구단주";
        public string HomeCity = "서울";
        public string Difficulty = "보통";
        public Color ClubColor = new(0.10f, 0.33f, 0.72f);
        public readonly SeasonCalendar Calendar = new(2027);
        public readonly RosterData Roster = PlayerGenerator.Generate();
        public readonly FinanceData Finance = new();
        public readonly StaffData Staff = StaffGenerator.Generate();
        public readonly TryoutMarket Tryouts = new();
        public readonly ForeignPlayerMarket ForeignMarket = new();
        public readonly TradeMarket Trades = new();
        public readonly FAMarket FreeAgents;
        public readonly DraftMarket Draft;
        public readonly RosterManagement RosterManagement;
        public readonly LeagueSimulation League;
        public readonly BusinessData Business;
        public readonly FacilityData Facilities;
        public readonly InjuryData Injuries;
        public CareerData Career = new();
        public RivalOperations Rivals = new();
        public ClubhouseData Clubhouse = new();
        public NewsroomData Newsroom = new();
        public OwnerBoardData Board = new();
        public ScoutingData Scouting = new();
        public GmDelegation Delegation = new();
        public InternationalData International = new();
        public OwnerProfile Owner = new();
        public int FanCount => Business.Own.FanCount;
        public int Popularity => (int)Math.Round(Business.Own.Popularity);
        public float ClubValueEok => Math.Max(100f, 520f + (Finance.CashEok - 320f) * 0.65f + Facilities.TotalInvestedEok * 0.75f + (FanCount - 128000) / 650f + (Popularity - 52) * 2.5f);
        public string SeasonGoal = "중위권 경쟁";

        public GameSession()
        {
            Finance.DifficultySession = this;
            Facilities = new FacilityData(Finance, Calendar.CurrentDate);
            Finance.Facilities = Facilities;
            FreeAgents = new FAMarket(Roster, Finance, Trades, Calendar.CurrentDate);
            Draft = new DraftMarket(Roster, Trades, Finance, Calendar.CurrentDate);
            RosterManagement = new RosterManagement(Roster, Trades, Staff, Finance, Tryouts, Calendar.CurrentDate);
            League = new LeagueSimulation(Roster, Trades, Staff, Calendar.CurrentDate.Year);
            Business = new BusinessData(League, Finance, Staff, Calendar.CurrentDate);
            League.Business = Business; League.Facilities = Facilities; Finance.Business = Business;
            Injuries = new InjuryData(League, RosterManagement, Staff, Facilities, Calendar.CurrentDate);
            League.Injuries = Injuries; RosterManagement.Injuries = Injuries; Trades.Injuries = Injuries;
            RosterManagement.Futures = League.Futures;
            RosterManagement.RenewalLeague = League;
            Clubhouse.Initialize(this, Calendar.CurrentDate);
        }

        public void UpgradeLegacyCareer()
        {
            Career ??= new CareerData();
            Career.LastProcessedSeason = Calendar.CurrentDate.Month == 12 ? Calendar.CurrentDate.Year : Calendar.CurrentDate.Year - 1;
            foreach (var season in League.Seasons.Concat(League.Futures.Seasons)) season.RebuildClubSplits();
        }
    }

    public static class RuntimeUI
    {
        private static Font _font;
        public static Font Font => _font ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static RectTransform Rect(GameObject go)
        {
            return go.GetComponent<RectTransform>();
        }

        public static GameObject Panel(Transform parent, string name, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = Rect(go);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            go.GetComponent<Image>().color = color;
            return go;
        }

        public static Text Label(Transform parent, string text, int size, Color color,
            TextAnchor alignment, FontStyle style,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = Rect(go);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var label = go.GetComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.fontStyle = style;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        public static Button Button(Transform parent, string text, Color background, Color textColor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Action onClick)
        {
            var go = new GameObject("Button_" + text, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = Rect(go);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var image = go.GetComponent<Image>();
            image.color = background;

            var button = go.GetComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(
                Mathf.Min(background.r + 0.08f, 1f),
                Mathf.Min(background.g + 0.08f, 1f),
                Mathf.Min(background.b + 0.08f, 1f),
                1f);
            colors.pressedColor = background * 0.85f;
            button.colors = colors;

            Label(go.transform, text, 28, textColor, TextAnchor.MiddleCenter, FontStyle.Bold,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            if (onClick != null)
                button.onClick.AddListener(() => onClick());

            return button;
        }

        public static InputField Input(Transform parent, string placeholder,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject("Input_" + placeholder, typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            var rt = Rect(go);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            go.GetComponent<Image>().color = new Color(0.09f, 0.11f, 0.16f, 1f);

            var text = Label(go.transform, "", 27, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal,
                Vector2.zero, Vector2.one, new Vector2(22, 0), new Vector2(-22, 0));
            var placeholderText = Label(go.transform, placeholder, 27, new Color(0.55f, 0.59f, 0.68f), TextAnchor.MiddleLeft, FontStyle.Normal,
                Vector2.zero, Vector2.one, new Vector2(22, 0), new Vector2(-22, 0));

            var input = go.GetComponent<InputField>();
            input.textComponent = text;
            input.placeholder = placeholderText;
            input.targetGraphic = go.GetComponent<Image>();
            return input;
        }

        public static RectTransform ScrollArea(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, float contentHeight)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(ScrollRect));
            root.transform.SetParent(parent, false);
            var rootRt = Rect(root);
            rootRt.anchorMin = anchorMin;
            rootRt.anchorMax = anchorMax;
            rootRt.offsetMin = offsetMin;
            rootRt.offsetMax = offsetMax;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(root.transform, false);
            var viewportRt = Rect(viewport);
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = Vector2.zero;
            viewportRt.offsetMax = Vector2.zero;

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var contentRt = Rect(content);
            contentRt.anchorMin = new Vector2(0, 1);
            contentRt.anchorMax = new Vector2(1, 1);
            contentRt.pivot = new Vector2(0.5f, 1);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0, contentHeight);

            var scroll = root.GetComponent<ScrollRect>();
            scroll.content = contentRt;
            scroll.viewport = viewportRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35f;
            scroll.inertia = true;

            return contentRt;
        }
    }

    public sealed partial class BaseballDynastyApp : MonoBehaviour
    {
        private readonly Color _bg = new(0.035f, 0.047f, 0.070f, 1f);
        private readonly Color _panel = new(0.065f, 0.082f, 0.115f, 1f);
        private readonly Color _panel2 = new(0.085f, 0.105f, 0.145f, 1f);
        private readonly Color _muted = new(0.62f, 0.67f, 0.76f, 1f);
        private readonly Color _white = new(0.95f, 0.97f, 1f, 1f);
        private readonly Color _accent = new(0.10f, 0.35f, 0.78f, 1f);
        private readonly Color _green = new(0.18f, 0.72f, 0.42f, 1f);

        private Canvas _canvas;
        private GameObject _screen;
        private GameObject _modalLayer;
        private GameSession _session;
        private string _selectedDifficulty = "보통";
        private Color _selectedClubColor;
        private RosterLevel _rosterLevel = RosterLevel.FirstTeam;

        private InputField _clubInput;
        private InputField _ownerInput;
        private InputField _cityInput;
        private Text _difficultyText;
        private Text _difficultySummary;

        private void Awake()
        {
            _selectedClubColor = _accent;
            BuildCanvas();
            ShowTitle();
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("BaseballDynastyCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }

            _screen = RuntimeUI.Panel(_canvas.transform, "Screen", _bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _modalLayer = RuntimeUI.Panel(_canvas.transform, "ModalLayer", Color.clear, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _modalLayer.GetComponent<Image>().raycastTarget = false;
            _modalLayer.transform.SetAsLastSibling();
        }

        private void ClearScreen()
        {
            for (int i = _screen.transform.childCount - 1; i >= 0; i--)
                Destroy(_screen.transform.GetChild(i).gameObject);

            CloseModal();
        }

        private void CloseModal()
        {
            for (int i = _modalLayer.transform.childCount - 1; i >= 0; i--)
                Destroy(_modalLayer.transform.GetChild(i).gameObject);

            _modalLayer.GetComponent<Image>().raycastTarget = false;
            _modalLayer.GetComponent<Image>().color = Color.clear;
        }

        private void ShowTitle()
        {
            ClearScreen();

            RuntimeUI.Panel(_screen.transform, "TopGlow", new Color(0.06f, 0.16f, 0.32f, 1f),
                new Vector2(0, 0.72f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(_screen.transform, "BASEBALL", 36, new Color(0.48f, 0.66f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.25f, 0.63f), new Vector2(0.75f, 0.71f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(_screen.transform, "DYNASTY", 88, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.18f, 0.49f), new Vector2(0.82f, 0.64f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(_screen.transform, "구단주가 되어 재정과 선수단을 운영하고 왕조를 건설하십시오.", 29, _muted,
                TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.15f, 0.42f), new Vector2(0.85f, 0.49f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(_screen.transform, "새 구단 시작", _accent, Color.white,
                new Vector2(0.37f, 0.29f), new Vector2(0.63f, 0.37f), Vector2.zero, Vector2.zero, ShowClubCreation);

            RuntimeUI.Button(_screen.transform, "이어하기 / 불러오기", _panel2, _white,
                new Vector2(0.37f, 0.19f), new Vector2(0.63f, 0.27f), Vector2.zero, Vector2.zero, () => ShowSaveCenter(true));

            RuntimeUI.Label(_screen.transform, "PROTOTYPE 0.47", 20, new Color(0.40f, 0.45f, 0.54f),
                TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.4f, 0.04f), new Vector2(0.6f, 0.09f), Vector2.zero, Vector2.zero);
        }

        private void ShowClubCreation()
        {
            ClearScreen();

            RuntimeUI.Label(_screen.transform, "구단 생성", 52, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.08f, 0.84f), new Vector2(0.55f, 0.94f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(_screen.transform, "새로운 구단의 기본 정보를 설정합니다.", 25, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.08f, 0.79f), new Vector2(0.60f, 0.84f), Vector2.zero, Vector2.zero);

            var card = RuntimeUI.Panel(_screen.transform, "CreationCard", _panel,
                new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.77f), Vector2.zero, Vector2.zero);

            AddFieldLabel(card.transform, "구단명", 0.83f);
            _clubInput = RuntimeUI.Input(card.transform, "예: 한강 유니온즈",
                new Vector2(0.08f, 0.69f), new Vector2(0.58f, 0.80f), Vector2.zero, Vector2.zero);

            AddFieldLabel(card.transform, "구단주명", 0.61f);
            _ownerInput = RuntimeUI.Input(card.transform, "구단주 이름",
                new Vector2(0.08f, 0.47f), new Vector2(0.58f, 0.58f), Vector2.zero, Vector2.zero);

            AddFieldLabel(card.transform, "연고지", 0.39f);
            _cityInput = RuntimeUI.Input(card.transform, "예: 서울",
                new Vector2(0.08f, 0.25f), new Vector2(0.58f, 0.36f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(card.transform, "난이도", 24, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.66f, 0.83f), new Vector2(0.90f, 0.90f), Vector2.zero, Vector2.zero);

            var diffButton = RuntimeUI.Button(card.transform, "", _panel2, _white,
                new Vector2(0.66f, 0.69f), new Vector2(0.90f, 0.80f), Vector2.zero, Vector2.zero, CycleDifficulty);
            _difficultyText = diffButton.GetComponentInChildren<Text>();
            _difficultyText.text = _selectedDifficulty;

            RuntimeUI.Label(card.transform, "구단 컬러", 24, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.66f, 0.59f), new Vector2(0.90f, 0.66f), Vector2.zero, Vector2.zero);

            CreateColorChoice(card.transform, new Color(0.10f, 0.35f, 0.78f), 0.66f);
            CreateColorChoice(card.transform, new Color(0.74f, 0.15f, 0.20f), 0.73f);
            CreateColorChoice(card.transform, new Color(0.12f, 0.58f, 0.38f), 0.80f);
            CreateColorChoice(card.transform, new Color(0.58f, 0.24f, 0.70f), 0.87f);

            _difficultySummary = RuntimeUI.Label(card.transform, DifficultySummary(), 21, _white, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.66f, 0.12f), new Vector2(0.94f, 0.48f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(card.transform,
                "첫 시즌: 2027년 1월 1일 · 1군 및 퓨처스리그\n진행 시 자동 저장됩니다.",
                21, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.08f, 0.06f), new Vector2(0.58f, 0.20f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(_screen.transform, "뒤로", _panel2, _white,
                new Vector2(0.08f, 0.05f), new Vector2(0.19f, 0.11f), Vector2.zero, Vector2.zero, ShowTitle);

            RuntimeUI.Button(_screen.transform, "구단 창단", _accent, Color.white,
                new Vector2(0.72f, 0.05f), new Vector2(0.92f, 0.11f), Vector2.zero, Vector2.zero, CreateClub);
        }

        private void AddFieldLabel(Transform parent, string text, float top)
        {
            RuntimeUI.Label(parent, text, 24, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.08f, top), new Vector2(0.58f, top + 0.07f), Vector2.zero, Vector2.zero);
        }

        private void CreateColorChoice(Transform parent, Color color, float x)
        {
            var button = RuntimeUI.Button(parent, "", color, Color.white,
                new Vector2(x, 0.50f), new Vector2(x + 0.05f, 0.58f), Vector2.zero, Vector2.zero,
                () => _selectedClubColor = color);
            button.GetComponentInChildren<Text>().text = "";
        }

        private void CycleDifficulty()
        {
            _selectedDifficulty = DifficultyRules.Next(_selectedDifficulty);
            _difficultyText.text = _selectedDifficulty;
            if (_difficultySummary != null) _difficultySummary.text = DifficultySummary();
        }

        private string DifficultySummary()
        {
            string d = _selectedDifficulty;
            return "시작 자금 " + DifficultyRules.OpeningCash(d).ToString("0") + "억\n" +
                "초기 평가 예산 " + DifficultyRules.AnnualBudget(d, LeagueEconomy.BaseYear).ToString("0") + "억\n" +
                "프런트 기본 운영비 " + DifficultyRules.OfficeCostMultiplier(d).ToString("P0") + "\n" +
                "기본 지원 한도 " + DifficultyRules.SupportBase(d).ToString("0") + "억\n" +
                (DifficultyRules.Level(d) == 0 ? "표준 경영 목표" : "더 높은 목표 · 까다로운 영입 협상");
        }

        private void CreateClub()
        {
            if (GameSaveStore.Inspect(0).Exists)
            {
                ShowConfirmModal("새 구단 창단", "새 구단을 창단하면 자동 저장 슬롯이 교체됩니다. 기존 수동 저장 슬롯은 보존됩니다.", "창단", CreateClubConfirmed);
                return;
            }
            CreateClubConfirmed();
        }

        private void CreateClubConfirmed()
        {
            _session = DifficultyRules.CreateNewSession(_selectedDifficulty);
            _session.ClubName = string.IsNullOrWhiteSpace(_clubInput.text) ? "한강 유니온즈" : _clubInput.text.Trim();
            _session.OwnerName = string.IsNullOrWhiteSpace(_ownerInput.text) ? "구단주" : _ownerInput.text.Trim();
            _session.HomeCity = string.IsNullOrWhiteSpace(_cityInput.text) ? "서울" : _cityInput.text.Trim();
            _session.ClubColor = _selectedClubColor;

            ResetSessionNavigation();
            string saveMessage = AutoSaveReport();
            ShowHome();
            ShowModal("구단 창단 완료",
                $"{_session.ClubName}의 첫 시즌을 시작합니다.\n\n10개 구단의 정규시즌과 포스트시즌을 진행합니다. 경기와 선수 기용은 감독에게 맡깁니다." + saveMessage,
                "시작");
        }

        private void ShowHome()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, true, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, false, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, false, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, false, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, false, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, false, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정", 0.30f, false, ShowSchedule);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, false, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, false, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, $"{_session.Calendar.CurrentDate.Year} 시즌  ·  {_session.Calendar.GetPhaseLabel()}",
                26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.42f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(top.transform, "진행 ▶", _session.ClubColor, Color.white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, AdvanceSchedule);

            var main = RuntimeUI.Panel(_screen.transform, "Main", _bg,
                new Vector2(0.16f, 0), new Vector2(0.76f, 0.91f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(main.transform, "뉴스 피드", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.04f, 0.87f), new Vector2(0.50f, 0.97f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(main.transform, "사업 센터", _panel2, _white,
                new Vector2(0.50f, 0.885f), new Vector2(0.72f, 0.96f), Vector2.zero, Vector2.zero, OpenBusiness);
            RuntimeUI.Button(main.transform, "리그 센터", _session.ClubColor, _white,
                new Vector2(0.73f, 0.885f), new Vector2(0.96f, 0.96f), Vector2.zero, Vector2.zero, OpenLeague);

            _session.Newsroom.Synchronize(_session, _session.Calendar.CurrentDate);
            _session.Board.Ensure(_session, _session.Calendar.CurrentDate);
            DrawHomeNews(main.transform);

            var right = RuntimeUI.Panel(_screen.transform, "RightRail", new Color(0.040f, 0.052f, 0.076f, 1f),
                new Vector2(0.76f, 0), Vector2.one, Vector2.zero, Vector2.zero);

            AddNextScheduleCard(right.transform);
            AddSeasonProgressCard(right.transform);

            RuntimeUI.Button(right.transform, "다음 진행 ▶", _session.ClubColor, Color.white,
                new Vector2(0.08f, 0.145f), new Vector2(0.92f, 0.215f), Vector2.zero, Vector2.zero, AdvanceSchedule);

            RuntimeUI.Button(right.transform, "전체 일정 보기", _panel2, _white,
                new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.13f), Vector2.zero, Vector2.zero, ShowSchedule);
        }

        private void ShowClubStatus()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, false, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, true, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, false, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, false, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, false, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, false, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정", 0.30f, false, ShowSchedule);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, false, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, false, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, _session.Calendar.CurrentDate.Year + " 시즌  ·  " + _session.Calendar.GetPhaseLabel(),
                26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.42f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(top.transform, "진행 ▶", _session.ClubColor, Color.white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, AdvanceSchedule);

            var main = RuntimeUI.Panel(_screen.transform, "ClubStatusMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "구단 현황", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.40f, 0.97f), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(main.transform, "선수단 분위기", _panel2, _white,
                new Vector2(0.48f, 0.885f), new Vector2(0.70f, 0.96f), Vector2.zero, Vector2.zero, OpenClubhouseCenter);
            RuntimeUI.Button(main.transform, "구단 역사 / 통산 기록", _session.ClubColor, _white,
                new Vector2(0.72f, 0.885f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, OpenCareerCenter);
            RuntimeUI.Button(main.transform, "모기업 / 경영", _panel2, _white, new Vector2(0.035f, 0.82f), new Vector2(0.235f, 0.875f), Vector2.zero, Vector2.zero, OpenOwnerBoard);
            RuntimeUI.Label(main.transform, "난이도 " + DifficultyRules.Name(_session.Difficulty) + "  /  모기업 신임 " + OwnerBoardData.TrustLabel(_session.Board.Trust), 21, _muted,
                TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.25f, 0.82f), new Vector2(0.64f, 0.88f), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(main.transform, "구단주 / 능력치", _panel2, _white, new Vector2(0.72f, 0.82f), new Vector2(0.965f, 0.875f), Vector2.zero, Vector2.zero, OpenOwnerProfile);

            AddMetricCard(main.transform, "구단 가치", FormatMoney(_session.ClubValueEok),
                "프로토타입 추정치", 0.035f, 0.715f, 0.245f, 0.82f);
            AddMetricCard(main.transform, "보유 현금", FormatMoney(_session.Finance.CashEok),
                "운영에 즉시 사용 가능", 0.265f, 0.715f, 0.475f, 0.82f);
            AddMetricCard(main.transform, "팬 규모", _session.FanCount.ToString("N0") + "명",
                "인기도 " + _session.Popularity + " / 충성도 " + _session.Business.Own.Loyalty.ToString("0"), 0.495f, 0.715f, 0.705f, 0.82f);
            AddMetricCard(main.transform, "시즌 목표", _session.SeasonGoal,
                "모기업 경영 방침", 0.725f, 0.715f, 0.965f, 0.82f);

            var rosterCard = RuntimeUI.Panel(main.transform, "RosterSummary", _panel,
                new Vector2(0.035f, 0.39f), new Vector2(0.60f, 0.70f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(rosterCard.transform, "선수단 / 경쟁균형세", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.94f), Vector2.zero, Vector2.zero);

            float payroll = _session.Finance.GetAnnualPlayerPayroll(_session.Roster);
            float capRate = payroll / LeagueEconomy.PayrollThreshold(_session.Calendar.CurrentDate.Year) * 100f;

            AddInfoLine(rosterCard.transform, "1군 등록", _session.Roster.FirstTeam.Count + "명", 0.62f);
            AddInfoLine(rosterCard.transform, "2군 등록", _session.Roster.SecondTeam.Count + "명", 0.49f);
            AddInfoLine(rosterCard.transform, "선수단 총연봉", FormatMoney(payroll), 0.36f);
            AddInfoLine(rosterCard.transform, "상한 기준 사용률", capRate.ToString("0.0") + "%", 0.23f);
            AddInfoLine(rosterCard.transform, _session.Calendar.CurrentDate.Year + " 상한 기준", FormatMoney(LeagueEconomy.PayrollThreshold(_session.Calendar.CurrentDate.Year)), 0.10f);

            var ownerCard = RuntimeUI.Panel(main.transform, "OwnerSummary", _panel,
                new Vector2(0.63f, 0.39f), new Vector2(0.965f, 0.70f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(ownerCard.transform, "구단 정보", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.07f, 0.78f), new Vector2(0.93f, 0.94f), Vector2.zero, Vector2.zero);
            AddInfoLine(ownerCard.transform, "구단주", _session.OwnerName, 0.66f);
            AddInfoLine(ownerCard.transform, "단장", _session.Staff.GetRoleName(StaffRole.GeneralManager), 0.53f);
            AddInfoLine(ownerCard.transform, "감독", _session.Staff.GetRoleName(StaffRole.Manager), 0.40f);
            AddInfoLine(ownerCard.transform, "연고지", _session.HomeCity, 0.27f);
            AddInfoLine(ownerCard.transform, "모기업 지원 잔액", FormatMoney(_session.Board.Current?.RemainingSupportEok ?? _session.Finance.ParentCompanySupportLimitEok), 0.14f);

            var outlook = RuntimeUI.Panel(main.transform, "Outlook", _panel,
                new Vector2(0.035f, 0.08f), new Vector2(0.965f, 0.34f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(outlook.transform, "시즌 재무 전망", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.04f, 0.68f), new Vector2(0.96f, 0.91f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(outlook.transform,
                "예상 연간 영업손익  " + FormatSignedMoney(_session.Finance.GetProjectedAnnualNet(_session.Roster, _session.Staff, _session.Calendar.CurrentDate.Year)) +
                "     /     누적 영업손익  " + FormatSignedMoney(_session.Finance.GetYearNetIncome(_session.Calendar.CurrentDate.Year)) +
                "     /     연간 운영예산  " + FormatMoney(_session.Finance.AnnualOperatingBudgetEok),
                24, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.04f, 0.31f), new Vector2(0.96f, 0.64f), Vector2.zero, Vector2.zero);
        }

        private void ShowFinance()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, false, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, false, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, false, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, false, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, false, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, false, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정", 0.30f, false, ShowSchedule);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, true, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, false, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, _session.Calendar.CurrentDate.Year + " 시즌  ·  " + _session.Calendar.GetPhaseLabel(),
                26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.42f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(top.transform, "진행 ▶", _session.ClubColor, Color.white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, AdvanceSchedule);

            var main = RuntimeUI.Panel(_screen.transform, "FinanceMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "재무 / 사업", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.335f, 0.97f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(main.transform, "경기 수익·월별 비용과 선수단 인건비를 관리합니다.", 21, _muted,
                TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.82f), new Vector2(0.75f, 0.88f), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(main.transform, "리그 경제", _panel2, _white,
                new Vector2(0.76f, 0.825f), new Vector2(0.965f, 0.88f), Vector2.zero, Vector2.zero, OpenLeagueEconomy);
            RuntimeUI.Button(main.transform, "예산 편성", _session.ClubColor, _white,
                new Vector2(0.345f, 0.89f), new Vector2(0.475f, 0.96f), Vector2.zero, Vector2.zero, OpenBudget);
            RuntimeUI.Button(main.transform, "모기업", _panel2, _white,
                new Vector2(0.485f, 0.89f), new Vector2(0.64f, 0.96f), Vector2.zero, Vector2.zero, OpenOwnerBoard);
            RuntimeUI.Button(main.transform, "사업 센터", _session.ClubColor, _white,
                new Vector2(0.65f, 0.89f), new Vector2(0.80f, 0.96f), Vector2.zero, Vector2.zero, OpenBusiness);
            RuntimeUI.Button(main.transform, "월별 상세", _panel2, _white,
                new Vector2(0.81f, 0.89f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, OpenFinanceHistory);

            float payroll = _session.Finance.GetAnnualPlayerPayroll(_session.Roster);
            AddMetricCard(main.transform, "보유 현금", FormatMoney(_session.Finance.CashEok),
                "초기 자금 포함", 0.035f, 0.715f, 0.245f, 0.82f);
            AddMetricCard(main.transform, "선수단 총연봉", FormatMoney(payroll),
                "1군 + 2군", 0.265f, 0.715f, 0.475f, 0.82f);
            AddMetricCard(main.transform, "예상 영업손익", FormatSignedMoney(_session.Finance.GetProjectedAnnualNet(_session.Roster, _session.Staff, _session.Calendar.CurrentDate.Year)),
                "결산 + 확정 일정 전망", 0.495f, 0.715f, 0.705f, 0.82f);
            AddMetricCard(main.transform, "운영예산", FormatMoney(_session.Finance.AnnualOperatingBudgetEok),
                "연간 기준", 0.725f, 0.715f, 0.965f, 0.82f);

            var reportCard = RuntimeUI.Panel(main.transform, "MonthlyReport", _panel,
                new Vector2(0.035f, 0.28f), new Vector2(0.62f, 0.70f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(reportCard.transform, "최근 월간 재무보고", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.05f, 0.84f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            var report = _session.Finance.GetLatestReport();
            if (report == null)
            {
                RuntimeUI.Label(reportCard.transform, "아직 월간 결산이 없습니다.\n다음 주요 일정까지 진행하면 지나간 월이 자동으로 정산됩니다.",
                    24, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                    new Vector2(0.05f, 0.20f), new Vector2(0.95f, 0.75f), Vector2.zero, Vector2.zero);
            }
            else
            {
                AddInfoLine(reportCard.transform, "결산 월", report.MonthLabel, 0.70f);
                AddInfoLine(reportCard.transform, "영업수익", FormatMoney(report.TotalRevenueEok) + " / 티켓 " + FormatMoney(report.TicketRevenueEok), 0.56f);
                AddInfoLine(reportCard.transform, "영업비용", FormatMoney(report.TotalExpenseEok), 0.42f);
                AddInfoLine(reportCard.transform, "당월손익", FormatSignedMoney(report.NetIncomeEok), 0.28f);
                AddInfoLine(reportCard.transform, "결산 후 현금", FormatMoney(report.CashAfterEok), 0.14f);
            }

            var structure = RuntimeUI.Panel(main.transform, "CostStructure", _panel,
                new Vector2(0.65f, 0.28f), new Vector2(0.965f, 0.70f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(structure.transform, "월 고정비 구조", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.07f, 0.84f), new Vector2(0.93f, 0.96f), Vector2.zero, Vector2.zero);
            AddInfoLine(structure.transform, "선수 급여", FormatMoney(payroll / 12f), 0.69f);
            AddInfoLine(structure.transform, "직원+프런트", FormatMoney(_session.Finance.GetMonthlyStaffAndFrontOfficeExpense(_session.Staff, _session.Calendar.CurrentDate.Year)), 0.55f);
            AddInfoLine(structure.transform, "시설 유지비", FormatMoney(_session.Finance.GetFacilityMonthlyExpense(_session.Calendar.CurrentDate)), 0.41f);
            AddInfoLine(structure.transform, "월 마케팅 예산", FormatMoney(_session.Finance.MonthlyMarketingExpenseEok), 0.27f);
            AddInfoLine(structure.transform, "모기업 지원 잔액", FormatMoney(_session.Board.Current?.RemainingSupportEok ?? _session.Finance.ParentCompanySupportLimitEok), 0.13f);

            var capCard = RuntimeUI.Panel(main.transform, "CapSummary", _panel,
                new Vector2(0.035f, 0.07f), new Vector2(0.965f, 0.23f), Vector2.zero, Vector2.zero);
            float capRate = payroll / LeagueEconomy.PayrollThreshold(_session.Calendar.CurrentDate.Year) * 100f;
            RuntimeUI.Label(capCard.transform, "경쟁균형세 기준", 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.58f), new Vector2(0.25f, 0.90f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(capCard.transform,
                "현재 총연봉 " + FormatMoney(payroll) +
                "   /   상한 기준 " + FormatMoney(LeagueEconomy.PayrollThreshold(_session.Calendar.CurrentDate.Year)) +
                "   /   사용률 " + capRate.ToString("0.0") + "%" +
                "   /   하한 기준 " + FormatMoney(LeagueEconomy.PayrollFloor(_session.Calendar.CurrentDate.Year)),
                23, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.28f, 0.20f), new Vector2(0.96f, 0.88f), Vector2.zero, Vector2.zero);
        }

        private void AddMetricCard(Transform parent, string title, string value, string note,
            float xMin, float yMin, float xMax, float yMax)
        {
            var card = RuntimeUI.Panel(parent, "Metric_" + title, _panel,
                new Vector2(xMin, yMin), new Vector2(xMax, yMax), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(card.transform, title, 19, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.07f, 0.62f), new Vector2(0.93f, 0.92f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(card.transform, value, 29, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.07f, 0.27f), new Vector2(0.93f, 0.64f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(card.transform, note, 16, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.07f, 0.05f), new Vector2(0.93f, 0.28f), Vector2.zero, Vector2.zero);
        }

        private void AddInfoLine(Transform parent, string label, string value, float y)
        {
            RuntimeUI.Label(parent, label, 20, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.06f, y - 0.045f), new Vector2(0.52f, y + 0.045f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(parent, value, 20, _white, TextAnchor.MiddleRight, FontStyle.Bold,
                new Vector2(0.48f, y - 0.045f), new Vector2(0.94f, y + 0.045f), Vector2.zero, Vector2.zero);
        }

        private void ShowTransferMarket()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, false, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, false, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, false, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, false, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, true, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, false, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정", 0.30f, false, ShowSchedule);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, false, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, false, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "이적시장", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.42f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(top.transform, "진행 ▶", _session.ClubColor, Color.white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, AdvanceSchedule);

            var main = RuntimeUI.Panel(_screen.transform, "TransferMarketMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "선수 영입 시장", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.87f), new Vector2(0.40f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(main.transform, "트라이아웃, 외국인 계약, 트레이드, FA 및 신인 드래프트 시장을 이용할 수 있습니다.",
                21, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.81f), new Vector2(0.85f, 0.87f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(main.transform, "스카우팅 · 전력분석", _panel2, _white,
                new Vector2(0.72f, 0.885f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, OpenScoutingCenter);
            var scout = _session.Staff.GetByRole(StaffRole.ScoutingDirector);
            string scoutLabel = scout == null ? "스카우트팀장 공석" : scout.Name + "  평가 " + scout.GetGrade(scout.PlayerEvaluation);
            AddMetricCard(main.transform, "스카우팅 책임자", scoutLabel, "평가 오차에 반영", 0.035f, 0.70f, 0.29f, 0.80f);
            AddMetricCard(main.transform, "2군 인원", _session.Roster.SecondTeam.Count + "명", "계약 선수는 2군 합류", 0.31f, 0.70f, 0.50f, 0.80f);
            AddMetricCard(main.transform, "트라이아웃 후보", _session.Tryouts.Candidates.Count + "명", "저비용·고위험 시장", 0.52f, 0.70f, 0.72f, 0.80f);
            AddMetricCard(main.transform, "보유 현금", FormatMoney(_session.Finance.CashEok), "관찰·계약 재원", 0.74f, 0.70f, 0.965f, 0.80f);

            AddMarketCard(main.transform, "트라이아웃", "미지명·방출·독립리그·군 전역·해외복귀 선수",
                "평가가 불확실하지만 낮은 비용으로 뎁스를 보강하거나 숨은 자원을 찾을 수 있습니다.",
                0.035f, 0.40f, ShowTryoutMarket, true);
            AddMarketCard(main.transform, "외국인 선수", "일반 3명 + 아시아쿼터 1명",
                "일반 외국인은 투수 최대 2명. 고액 즉시전력 시장입니다.",
                0.355f, 0.40f, ShowForeignPlayerMarket, true);
            AddMarketCard(main.transform, "트레이드", "9개 상대 구단과 선수 교환", "단장 협상과 구단별 전력 보강 목표를 반영합니다.", 0.675f, 0.40f, OpenTradeMarket, true);

            AddMarketCard(main.transform, "FA 시장", "보상 등급과 장기계약 협상", "보호선수 지정과 타 구단 영입 경쟁을 진행합니다.", 0.035f, 0.13f, OpenFAMarket, true);
            AddMarketCard(main.transform, "신인 드래프트", "10개 구단 / 11라운드", "200명의 유망주를 관찰하고 지명 및 계약합니다.", 0.355f, 0.13f, OpenDraftMarket, true);
            AddMarketCard(main.transform, "상대 구단 운영", "9개 경쟁 구단의 운영 동향", "전략·재정·재계약 포기·영입·구단 간 트레이드를 확인합니다.", 0.675f, 0.13f, OpenRivalCenter, true);
        }

        private void AddMarketCard(Transform parent, string title, string subtitle, string description,
            float x, float y, Action onClick, bool active)
        {
            var card = RuntimeUI.Panel(parent, "Market_" + title, _panel,
                new Vector2(x, y), new Vector2(x + 0.29f, y + 0.22f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(card.transform, title, 28, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.06f, 0.66f), new Vector2(0.94f, 0.92f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(card.transform, subtitle, 18, active ? new Color(0.48f, 0.68f, 1f) : _muted,
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.06f, 0.47f), new Vector2(0.94f, 0.67f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(card.transform, description, 17, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.06f, 0.18f), new Vector2(0.94f, 0.47f), Vector2.zero, Vector2.zero);

            var button = RuntimeUI.Button(card.transform, active ? "시장 보기" : "준비 중",
                active ? _session.ClubColor : _panel2, _white,
                new Vector2(0.58f, 0.03f), new Vector2(0.94f, 0.17f), Vector2.zero, Vector2.zero, onClick);
            button.interactable = active;
        }

        private void ShowTryoutMarket()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, false, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, false, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, false, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, false, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, true, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, false, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정", 0.30f, false, ShowSchedule);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, false, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, false, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "트라이아웃 시장", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.42f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(top.transform, "시장 복귀", _session.ClubColor, Color.white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, ShowTransferMarket);

            var main = RuntimeUI.Panel(_screen.transform, "TryoutMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "트라이아웃 후보", 40, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.40f, 0.97f), Vector2.zero, Vector2.zero);

            var scout = _session.Staff.GetByRole(StaffRole.ScoutingDirector);
            int scoutEval = ScoutingData.FieldEvaluation(_session);
            string confidence = _session.Tryouts.GetScoutQualityLabel(scoutEval);
            RuntimeUI.Label(main.transform,
                "현재 평가 신뢰도: " + confidence + "  ·  추가 관찰은 선수당 0.1억  ·  전체 후보 갱신은 0.3억",
                20, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.82f), new Vector2(0.72f, 0.88f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(main.transform, "새 트라이아웃 개최  ·  0.3억", _panel2, _white,
                new Vector2(0.72f, 0.86f), new Vector2(0.965f, 0.94f), Vector2.zero, Vector2.zero, RefreshTryoutMarket);

            var header = RuntimeUI.Panel(main.transform, "TryoutHeader", _panel2,
                new Vector2(0.035f, 0.755f), new Vector2(0.965f, 0.815f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "선수", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.02f, 0), new Vector2(0.18f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "출신", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.19f, 0), new Vector2(0.35f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "POS", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.36f, 0), new Vector2(0.43f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "나이", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.44f, 0), new Vector2(0.51f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "요구연봉", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.52f, 0), new Vector2(0.63f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "평가", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);

            float contentHeight = Mathf.Max(540f, _session.Tryouts.Candidates.Count * 64f);
            var content = RuntimeUI.ScrollArea(main.transform, "TryoutScroll",
                new Vector2(0.035f, 0.07f), new Vector2(0.965f, 0.745f), Vector2.zero, Vector2.zero, contentHeight);

            for (int i = 0; i < _session.Tryouts.Candidates.Count; i++)
                AddTryoutRow(content, _session.Tryouts.Candidates[i], i, scoutEval);
        }

        private void AddTryoutRow(RectTransform content, TryoutCandidate candidate, int index, int scoutEval)
        {
            float yTop = -index * 64f;
            Color rowColor = index % 2 == 0 ? _panel : new Color(0.055f, 0.070f, 0.100f, 1f);

            var row = RuntimeUI.Button(content, "", rowColor, _white,
                new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, yTop - 58f), new Vector2(0, yTop), () => ShowTryoutCandidate(candidate));

            var blank = row.GetComponentInChildren<Text>();
            if (blank != null)
                blank.text = "";

            RuntimeUI.Label(row.transform, candidate.Player.Name, 20, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.02f, 0), new Vector2(0.18f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Source, 17, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.19f, 0), new Vector2(0.35f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Player.PrimaryPosition, 18, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.36f, 0), new Vector2(0.43f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Player.Age.ToString(), 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.44f, 0), new Vector2(0.51f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, FormatMoney(candidate.AskingSalaryEok), 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.52f, 0), new Vector2(0.63f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, _session.Tryouts.GetVisibleSummary(candidate, scoutEval), 17,
                new Color(0.70f, 0.78f, 0.90f), TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.65f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);
        }

        private void ShowTryoutCandidate(TryoutCandidate candidate)
        {
            var scout = _session.Staff.GetByRole(StaffRole.ScoutingDirector);
            int scoutEval = ScoutingData.FieldEvaluation(_session);
            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            int negotiation = _session.Owner.EffectiveNegotiation(gm?.Negotiation ?? 50);

            float salary = _session.Tryouts.GetNegotiatedSalary(candidate, negotiation);
            float signingBonus = salary * 0.20f;
            string detail = _session.Tryouts.GetDetailedReport(candidate, scoutEval);

            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);

            var dialog = RuntimeUI.Panel(_modalLayer.transform, "TryoutDialog", new Color(0.075f, 0.093f, 0.13f, 1f),
                new Vector2(0.16f, 0.07f), new Vector2(0.84f, 0.93f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(dialog.transform, candidate.Player.Name + "  ·  " + candidate.Player.PrimaryPosition,
                37, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(dialog.transform,
                candidate.Source + "  ·  " + candidate.Player.Age + "세  ·  " + candidate.Player.HandednessLabel +
                "\n요구연봉 " + FormatMoney(candidate.AskingSalaryEok) +
                "  →  협상 제안 " + FormatMoney(salary) +
                "  ·  계약금 " + FormatMoney(signingBonus) +
                "\n\n" + detail,
                21, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.84f), Vector2.zero, Vector2.zero);

            bool canObserve = candidate.ObservationLevel < 2;
            var observe = RuntimeUI.Button(dialog.transform,
                canObserve ? "추가 관찰 0.1억" : "관찰 완료",
                _panel2, _white,
                new Vector2(0.42f, 0.045f), new Vector2(0.61f, 0.13f), Vector2.zero, Vector2.zero,
                canObserve ? () => ObserveTryoutCandidate(candidate) : null);
            observe.interactable = canObserve;

            RuntimeUI.Button(dialog.transform, "계약", _session.ClubColor, Color.white,
                new Vector2(0.63f, 0.045f), new Vector2(0.78f, 0.13f), Vector2.zero, Vector2.zero,
                () => SignTryoutCandidate(candidate));
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.80f, 0.045f), new Vector2(0.95f, 0.13f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ObserveTryoutCandidate(TryoutCandidate candidate)
        {
            const float cost = 0.1f;
            if (!_session.Finance.TrySpend(cost, _session.Calendar.CurrentDate, BudgetCategory.Recruitment, "트라이아웃 추가 관찰"))
            {
                ShowModal("추가 관찰 실패", "추가 관찰 비용 0.1억을 지불할 현금이 부족합니다.", "확인");
                return;
            }

            candidate.ObservationLevel++;
            ShowTryoutMarket();
            ShowModal("추가 관찰 완료",
                candidate.Player.Name + "에 대한 스카우팅 정보가 더 정확해졌습니다.\n관찰 비용: 0.1억",
                "확인");
        }

        private void RefreshTryoutMarket()
        {
            const float cost = 0.3f;
            if (!_session.Finance.TrySpend(cost, _session.Calendar.CurrentDate, BudgetCategory.Recruitment, "트라이아웃 개최"))
            {
                ShowModal("트라이아웃 개최 실패", "트라이아웃 개최 비용 0.3억을 지불할 현금이 부족합니다.", "확인");
                return;
            }

            _session.Tryouts.Refresh(_session.Calendar.CurrentDate.Year);
            ShowTryoutMarket();
            ShowModal("새 트라이아웃 개최",
                "새로운 참가자 명단이 생성되었습니다.\n기존 일반 참가자는 교체되며 실제 미지명·미계약 신인과 구단 방출 선수는 유지됩니다.\n비용: 0.3억",
                "확인");
        }

        private void SignTryoutCandidate(TryoutCandidate candidate)
        {
            if (candidate == null || !_session.Tryouts.Candidates.Contains(candidate) || candidate.Player.Retired)
            { ShowModal("계약 불가", "현재 시장에 없는 선수입니다.", "확인"); return; }
            if (RosterManagement.DomesticCount(_session.Roster) >= RosterManagement.DomesticLimit)
            {
                ShowModal("등록 불가", "국내 선수 정원 68명에 도달했습니다.", "확인");
                return;
            }
            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            int negotiation = _session.Owner.EffectiveNegotiation(gm?.Negotiation ?? 50);
            float salary = _session.Tryouts.GetNegotiatedSalary(candidate, negotiation);
            float signingBonus = salary * 0.20f;

            if (!_session.Finance.TrySpend(signingBonus, _session.Calendar.CurrentDate, BudgetCategory.Recruitment, "트라이아웃 계약금"))
            {
                ShowModal("계약 실패", "계약금 " + FormatMoney(signingBonus) + "을 지불할 현금이 부족합니다.", "확인");
                return;
            }

            candidate.Player.SalaryEok = salary;
            candidate.Player.ContractYears = 1;
            candidate.Player.SalaryEffectiveSeason = _session.Calendar.CurrentDate.Year;
            candidate.Player.RenewalPendingSeason = 0;
            _session.Roster.AddToSecondTeam(candidate.Player);
            _session.Tryouts.Remove(candidate);
            _session.Newsroom.Publish(_session.Calendar.CurrentDate, NewsCategory.Market, candidate.Player.Name + " 트라이아웃 계약 체결", _session.ClubName + "이 선수 영입을 확정했습니다.", 0, player: candidate.Player);

            ShowTryoutMarket();
            ShowModal("트라이아웃 계약 완료",
                candidate.Player.Name + "과 1년 계약했습니다." +
                "\n연봉: " + FormatMoney(salary) +
                "\n계약금: " + FormatMoney(signingBonus) +
                "\n선수는 2군 선수단에 합류합니다.",
                "확인");
        }

        private void ShowForeignPlayerMarket()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, false, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, false, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, false, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, false, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, true, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, false, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정", 0.30f, false, ShowSchedule);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, false, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, false, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "외국인 선수 시장", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.42f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(top.transform, "시장 복귀", _session.ClubColor, Color.white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, ShowTransferMarket);

            var main = RuntimeUI.Panel(_screen.transform, "ForeignMarketMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "외국인 선수 후보", 40, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.42f, 0.97f), Vector2.zero, Vector2.zero);

            var scout = _session.Staff.GetByRole(StaffRole.ScoutingDirector);
            int scoutEval = ScoutingData.FieldEvaluation(_session);
            RuntimeUI.Label(main.transform,
                "일반 외국인 3명(투수 최대 2명) + 아시아쿼터 1명  ·  관찰 비용 0.3억",
                20, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.82f), new Vector2(0.70f, 0.88f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(main.transform, "해외 파견", _panel2, _white, new Vector2(.49f,.88f),new Vector2(.71f,.96f),Vector2.zero,Vector2.zero,OpenOverseasScouting);
            RuntimeUI.Button(main.transform, "후보 풀 갱신  ·  0.8억", _panel2, _white,
                new Vector2(0.73f, 0.86f), new Vector2(0.965f, 0.94f), Vector2.zero, Vector2.zero, RefreshForeignMarket);

            AddMetricCard(main.transform, "일반 외국인",
                _session.Roster.GetRegularForeignCount() + " / 3",
                "투수 " + _session.Roster.GetRegularForeignPitcherCount() + " / 2",
                0.035f, 0.715f, 0.255f, 0.81f);
            AddMetricCard(main.transform, "아시아쿼터",
                _session.Roster.GetAsianQuotaCount() + " / 1",
                "포지션 제한 없음",
                0.275f, 0.715f, 0.495f, 0.81f);
            AddMetricCard(main.transform, "스카우팅",
                _session.ForeignMarket.GetScoutQualityLabel(scoutEval),
                scout == null ? "팀장 공석" : scout.Name,
                0.515f, 0.715f, 0.735f, 0.81f);
            AddMetricCard(main.transform, "보유 현금",
                FormatMoney(_session.Finance.CashEok),
                "계약금 즉시 지출",
                0.755f, 0.715f, 0.965f, 0.81f);

            var header = RuntimeUI.Panel(main.transform, "ForeignHeader", _panel2,
                new Vector2(0.035f, 0.635f), new Vector2(0.965f, 0.69f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "구분", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.01f, 0), new Vector2(0.11f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "선수", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.12f, 0), new Vector2(0.27f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "국적 / 리그", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.28f, 0), new Vector2(0.47f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "POS", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.48f, 0), new Vector2(0.55f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "총액", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.56f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, _rosterLevel == RosterLevel.SecondTeam ? "퓨처스 성적 / 평가" : "스카우트 평가", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.68f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);

            float contentHeight = Mathf.Max(580f, _session.ForeignMarket.Candidates.Count * 64f);
            var content = RuntimeUI.ScrollArea(main.transform, "ForeignScroll",
                new Vector2(0.035f, 0.06f), new Vector2(0.965f, 0.625f), Vector2.zero, Vector2.zero, contentHeight);

            for (int i = 0; i < _session.ForeignMarket.Candidates.Count; i++)
                AddForeignCandidateRow(content, _session.ForeignMarket.Candidates[i], i, scoutEval);
        }

        private void AddForeignCandidateRow(RectTransform content, ForeignPlayerCandidate candidate, int index, int scoutEval)
        {
            float yTop = -index * 64f;
            Color rowColor = index % 2 == 0 ? _panel : new Color(0.055f, 0.070f, 0.100f, 1f);

            var row = RuntimeUI.Button(content, "", rowColor, _white,
                new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, yTop - 58f), new Vector2(0, yTop), () => ShowForeignCandidate(candidate));

            var blank = row.GetComponentInChildren<Text>();
            if (blank != null)
                blank.text = "";

            RuntimeUI.Label(row.transform, candidate.QuotaLabel, 17,
                candidate.IsAsianQuota ? new Color(0.54f, 0.82f, 0.62f) : new Color(0.48f, 0.68f, 1f),
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.01f, 0), new Vector2(0.11f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Player.Name, 20, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.12f, 0), new Vector2(0.27f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Player.Nationality + " / " + candidate.SourceLeague, 16, _muted,
                TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.28f, 0), new Vector2(0.47f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Player.PrimaryPosition, 18, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.48f, 0), new Vector2(0.55f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, FormatUsd(candidate.AskingTotalUsd), 17, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.56f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, _session.ForeignMarket.GetVisibleSummary(candidate, scoutEval), 16,
                new Color(0.70f, 0.78f, 0.90f), TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.68f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);
        }

        private void ShowForeignCandidate(ForeignPlayerCandidate candidate)
        {
            var scout = _session.Staff.GetByRole(StaffRole.ScoutingDirector);
            int scoutEval = ScoutingData.FieldEvaluation(_session);
            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            int negotiation = _session.Owner.EffectiveNegotiation(gm?.Negotiation ?? 50);

            int negotiatedTotalUsd = _session.ForeignMarket.GetNegotiatedTotalUsd(candidate, negotiation);
            int signingBonusUsd = (int)Math.Round(negotiatedTotalUsd * 0.20);
            int salaryUsd = negotiatedTotalUsd - signingBonusUsd;
            float signingBonusEok = ForeignPlayerMarket.UsdToEok(signingBonusUsd);

            string eligibility;
            bool canSign = _session.ForeignMarket.CanSign(candidate, _session.Roster, out eligibility);

            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);

            var dialog = RuntimeUI.Panel(_modalLayer.transform, "ForeignCandidateDialog",
                new Color(0.075f, 0.093f, 0.13f, 1f),
                new Vector2(0.14f, 0.055f), new Vector2(0.86f, 0.945f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(dialog.transform,
                candidate.Player.Name + "  ·  " + candidate.Player.PrimaryPosition + "  ·  " + candidate.QuotaLabel,
                36, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.05f, 0.87f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            string body =
                candidate.Player.Nationality + "  ·  " + candidate.SourceLeague +
                "  ·  " + candidate.Player.Age + "세  ·  " + candidate.Player.HandednessLabel +
                "\n\n[계약 요구]\n요구 총액 " + FormatUsd(candidate.AskingTotalUsd) +
                "  →  협상 총액 " + FormatUsd(negotiatedTotalUsd) +
                "\n연봉 " + FormatUsd(salaryUsd) + " (" + FormatMoney(ForeignPlayerMarket.UsdToEok(salaryUsd)) + ")" +
                "\n계약금 " + FormatUsd(signingBonusUsd) + " (" + FormatMoney(signingBonusEok) + ")" +
                "\n슬롯 판정: " + eligibility +
                "\n\n" + _session.ForeignMarket.GetDetailedReport(candidate, scoutEval) +
                "\n\n※ 환율은 프로토타입에서 1달러=1,400원으로 고정 환산합니다.";

            RuntimeUI.Label(dialog.transform, body, 21, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.85f), Vector2.zero, Vector2.zero);

            bool canObserve = candidate.ObservationLevel < 2;
            var observe = RuntimeUI.Button(dialog.transform,
                canObserve ? "추가 관찰 0.3억" : "관찰 완료",
                _panel2, _white,
                new Vector2(0.42f, 0.04f), new Vector2(0.61f, 0.125f), Vector2.zero, Vector2.zero,
                canObserve ? () => ObserveForeignCandidate(candidate) : null);
            observe.interactable = canObserve;

            var sign = RuntimeUI.Button(dialog.transform, "계약", _session.ClubColor, Color.white,
                new Vector2(0.63f, 0.04f), new Vector2(0.78f, 0.125f), Vector2.zero, Vector2.zero,
                canSign ? () => SignForeignCandidate(candidate) : null);
            sign.interactable = canSign;

            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.80f, 0.04f), new Vector2(0.95f, 0.125f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ObserveForeignCandidate(ForeignPlayerCandidate candidate)
        {
            const float cost = 0.3f;
            if (!_session.Finance.TrySpend(cost, _session.Calendar.CurrentDate, BudgetCategory.Recruitment, "해외 스카우팅"))
            {
                ShowModal("추가 관찰 실패", "해외 스카우팅 비용 0.3억을 지불할 현금이 부족합니다.", "확인");
                return;
            }

            candidate.ObservationLevel++;
            ShowForeignPlayerMarket();
            ShowModal("해외 스카우팅 보고 갱신",
                candidate.Player.Name + "의 평가 신뢰도가 상승했습니다.\n비용: 0.3억",
                "확인");
        }

        private void RefreshForeignMarket()
        {
            const float cost = 0.8f;
            if (!_session.Finance.TrySpend(cost, _session.Calendar.CurrentDate, BudgetCategory.Recruitment, "해외 후보 검색"))
            {
                ShowModal("후보 갱신 실패", "해외 선수 후보 풀 갱신에는 0.8억이 필요합니다.", "확인");
                return;
            }

            _session.ForeignMarket.Refresh();
            ShowForeignPlayerMarket();
            ShowModal("해외 후보 풀 갱신",
                "해외 스카우트망에서 새로운 후보 명단을 확보했습니다.\n비용: 0.8억",
                "확인");
        }

        private void SignForeignCandidate(ForeignPlayerCandidate candidate)
        {
            string eligibility;
            if (!_session.ForeignMarket.CanSign(candidate, _session.Roster, out eligibility))
            {
                ShowModal("등록 불가", eligibility, "확인");
                return;
            }

            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            int negotiation = _session.Owner.EffectiveNegotiation(gm?.Negotiation ?? 50);
            int totalUsd = _session.ForeignMarket.GetNegotiatedTotalUsd(candidate, negotiation);
            int signingBonusUsd = (int)Math.Round(totalUsd * 0.20);
            int salaryUsd = totalUsd - signingBonusUsd;
            float signingBonusEok = ForeignPlayerMarket.UsdToEok(signingBonusUsd);

            if (!_session.Finance.TrySpend(signingBonusEok, _session.Calendar.CurrentDate, BudgetCategory.Recruitment, "외국인 계약금"))
            {
                ShowModal("계약 실패",
                    "계약금 " + FormatMoney(signingBonusEok) + "을 지불할 현금이 부족합니다.",
                    "확인");
                return;
            }

            candidate.Player.SalaryEok = ForeignPlayerMarket.UsdToEok(salaryUsd);
            candidate.Player.ContractYears = 1;
            candidate.Player.IsForeignPlayer = true;
            candidate.Player.IsAsianQuota = candidate.IsAsianQuota;
            candidate.Player.ForeignContractTotalUsd = totalUsd;

            _session.Roster.AddToFirstTeam(candidate.Player);
            _session.ForeignMarket.Remove(candidate);
            _session.Newsroom.Publish(_session.Calendar.CurrentDate, NewsCategory.Market, candidate.Player.Name + " 외국인 계약 체결", _session.ClubName + "이 선수 영입을 확정했습니다.", 0, player: candidate.Player);
            _session.RosterManagement.ReviewOwn(_session.Calendar.CurrentDate);

            ShowForeignPlayerMarket();
            ShowModal("외국인 선수 계약 완료",
                candidate.Player.Name + "과 1년 계약했습니다." +
                "\n구분: " + candidate.QuotaLabel +
                "\n총액: " + FormatUsd(totalUsd) +
                "\n연봉: " + FormatMoney(candidate.Player.SalaryEok) +
                "\n계약금 즉시 지출: " + FormatMoney(signingBonusEok) +
                "\n감독이 선수의 1군 등록 여부를 결정합니다.",
                "확인");
        }

        private void ShowFrontOffice()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, false, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, false, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, true, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, false, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, false, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, false, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정", 0.30f, false, ShowSchedule);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, false, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, false, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, _session.Calendar.CurrentDate.Year + " 시즌  ·  " + _session.Calendar.GetPhaseLabel(),
                26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.42f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(top.transform, "진행 ▶", _session.ClubColor, Color.white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, AdvanceSchedule);

            var main = RuntimeUI.Panel(_screen.transform, "FrontOfficeMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "프런트 / 직원", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.38f, 0.97f), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(main.transform, "스카우팅 · 전력분석", _panel2, _white,
                new Vector2(0.45f, 0.885f), new Vector2(0.705f, 0.96f), Vector2.zero, Vector2.zero, OpenScoutingCenter);
            RuntimeUI.Button(main.transform, "감독 전술 / 운용", _panel2, _white,
                new Vector2(0.72f, 0.885f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, OpenManagerCenter);
            RuntimeUI.Label(main.transform,
                "단장과 감독, 코칭스태프 및 지원부서 책임자를 관리합니다. 직원을 누르면 상세 평가를 확인할 수 있습니다.",
                20, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.82f), new Vector2(0.80f, 0.88f), Vector2.zero, Vector2.zero);

            AddMetricCard(main.transform, "직원 수", _session.Staff.Members.Count + "명",
                "현재 핵심 보직", 0.035f, 0.715f, 0.245f, 0.82f);
            AddMetricCard(main.transform, "연간 직원 연봉", FormatMoney(_session.Staff.GetAnnualPayrollEok()),
                "감독·코치 포함", 0.265f, 0.715f, 0.475f, 0.82f);
            AddMetricCard(main.transform, "월 인건비", FormatMoney(_session.Staff.GetAnnualPayrollEok() / 12f),
                "직원 계약 기준", 0.495f, 0.715f, 0.705f, 0.82f);
            AddMetricCard(main.transform, "계약 만료 임박", _session.Staff.GetExpiringCount() + "명",
                "계약 1년 남음", 0.725f, 0.715f, 0.965f, 0.82f);

            var header = RuntimeUI.Panel(main.transform, "StaffHeader", _panel2,
                new Vector2(0.035f, 0.635f), new Vector2(0.965f, 0.69f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "보직", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.02f, 0), new Vector2(0.19f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "이름", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.20f, 0), new Vector2(0.34f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "나이", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.35f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "연봉", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.43f, 0), new Vector2(0.54f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "계약", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.55f, 0), new Vector2(0.64f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "핵심 평가", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.66f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);

            float contentHeight = Mathf.Max(520f, _session.Staff.Members.Count * 66f);
            var content = RuntimeUI.ScrollArea(main.transform, "StaffScroll",
                new Vector2(0.035f, 0.13f), new Vector2(0.965f, 0.625f), Vector2.zero, Vector2.zero, contentHeight);

            for (int i = 0; i < _session.Staff.Members.Count; i++)
                AddStaffRow(content, _session.Staff.Members[i], i);

            RuntimeUI.Button(main.transform, "코칭스태프 운영", _panel2, _white,
                new Vector2(0.035f, 0.035f), new Vector2(0.25f, 0.105f), Vector2.zero, Vector2.zero, OpenCoachingCenter);
            RuntimeUI.Button(main.transform, "단장 업무 위임", _panel2, _white,
                new Vector2(0.27f, 0.035f), new Vector2(0.48f, 0.105f), Vector2.zero, Vector2.zero, OpenDelegation);
            RuntimeUI.Button(main.transform, "인사 관리", _session.ClubColor, _white,
                new Vector2(0.68f, 0.035f), new Vector2(0.81f, 0.105f), Vector2.zero, Vector2.zero,
                ShowHiringMarket);
            RuntimeUI.Button(main.transform, "조직 / 인사", _panel2, _white,
                new Vector2(0.825f, 0.035f), new Vector2(0.965f, 0.105f), Vector2.zero, Vector2.zero, OpenPersonnelCenter);
        }

        private void ShowHiringMarket()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, false, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, false, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, true, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, false, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, false, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, false, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정", 0.30f, false, ShowSchedule);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, false, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, false, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, "인사 시장  ·  후보 검색", 26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.42f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(top.transform, "프런트 복귀", _session.ClubColor, Color.white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, ShowFrontOffice);

            var main = RuntimeUI.Panel(_screen.transform, "HiringMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "직원 후보", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.32f, 0.97f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(main.transform,
                "후보의 요구연봉은 현재 단장의 협상력에 따라 실제 계약 제안액이 조정됩니다.",
                20, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.82f), new Vector2(0.70f, 0.88f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(main.transform, "후보 새로 검색  ·  0.2억", _panel2, _white,
                new Vector2(0.72f, 0.86f), new Vector2(0.965f, 0.94f), Vector2.zero, Vector2.zero, RefreshStaffCandidates);

            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            string negotiationText = gm == null ? "단장 공석" : gm.Name + "  협상 " + gm.GetGrade(gm.Negotiation);
            AddMetricCard(main.transform, "협상 담당", negotiationText, "계약 제안액에 반영", 0.035f, 0.715f, 0.30f, 0.81f);
            AddMetricCard(main.transform, "후보 수", _session.Staff.Candidates.Count + "명", "보직별 후보", 0.32f, 0.715f, 0.52f, 0.81f);
            AddMetricCard(main.transform, "공석", _session.Staff.GetVacancyCount() + "개", "미충원 핵심 보직", 0.54f, 0.715f, 0.74f, 0.81f);
            AddMetricCard(main.transform, "현재 현금", FormatMoney(_session.Finance.CashEok), "계약·보상금 재원", 0.76f, 0.715f, 0.965f, 0.81f);

            var header = RuntimeUI.Panel(main.transform, "CandidateHeader", _panel2,
                new Vector2(0.035f, 0.635f), new Vector2(0.965f, 0.69f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "보직", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.02f, 0), new Vector2(0.18f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "후보", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.19f, 0), new Vector2(0.34f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "나이", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.35f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "요구연봉", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.43f, 0), new Vector2(0.55f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "희망계약", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.56f, 0), new Vector2(0.65f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "평가", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.67f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);

            float contentHeight = Mathf.Max(520f, _session.Staff.Candidates.Count * 64f);
            var content = RuntimeUI.ScrollArea(main.transform, "CandidateScroll",
                new Vector2(0.035f, 0.08f), new Vector2(0.965f, 0.625f), Vector2.zero, Vector2.zero, contentHeight);

            for (int i = 0; i < _session.Staff.Candidates.Count; i++)
                AddCandidateRow(content, _session.Staff.Candidates[i], i);
        }

        private void AddCandidateRow(RectTransform content, StaffMember candidate, int index)
        {
            float yTop = -index * 64f;
            Color rowColor = index % 2 == 0 ? _panel : new Color(0.055f, 0.070f, 0.100f, 1f);

            var row = RuntimeUI.Button(content, "", rowColor, _white,
                new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, yTop - 58f), new Vector2(0, yTop), () => ShowCandidateDetail(candidate));

            var blank = row.GetComponentInChildren<Text>();
            if (blank != null)
                blank.text = "";

            RuntimeUI.Label(row.transform, candidate.RoleLabel, 18, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.02f, 0), new Vector2(0.18f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Name, 20, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.19f, 0), new Vector2(0.34f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Age.ToString(), 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.35f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, FormatMoney(candidate.SalaryEok), 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.43f, 0), new Vector2(0.55f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.ContractYears + "년", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.56f, 0), new Vector2(0.65f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.GetRoleSummary(), 17, new Color(0.70f, 0.78f, 0.90f), TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.67f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);
        }

        private void RefreshStaffCandidates()
        {
            const float searchCost = 0.2f;
            if (!_session.Finance.TrySpend(searchCost, _session.Calendar.CurrentDate, BudgetCategory.FrontOffice, "직원 후보 검색"))
            {
                ShowModal("후보 검색 실패", "현금이 부족합니다. 후보 검색에는 0.2억이 필요합니다.", "확인");
                return;
            }

            _session.Staff.RefreshCandidates();
            ShowHiringMarket();
            ShowModal("후보 검색 완료", "새로운 직원 후보를 확보했습니다.\n검색 비용 0.2억이 지출되었습니다.", "확인");
        }

        private void ShowCandidateDetail(StaffMember candidate)
        {
            float negotiatedSalary = _session.Staff.GetNegotiatedSalary(candidate);
            float replacementCost = _session.Staff.GetReplacementCost(candidate.Role);
            float signingBonus = negotiatedSalary * 0.25f;
            float totalImmediateCost = replacementCost + signingBonus;

            string currentName = _session.Staff.GetRoleName(candidate.Role);
            string body =
                candidate.RoleLabel + " 후보  ·  " + candidate.Age + "세" +
                "\n현재 담당자  " + currentName +
                "\n\n[계약 요구]\n요구연봉 " + FormatMoney(candidate.SalaryEok) +
                "  →  협상 제안 " + FormatMoney(negotiatedSalary) +
                "\n계약기간 " + candidate.ContractYears + "년" +
                "\n계약금 " + FormatMoney(signingBonus) +
                (replacementCost > 0f ? "\n기존 직원 계약해지 보상 " + FormatMoney(replacementCost) : "") +
                "\n즉시 필요 현금 " + FormatMoney(totalImmediateCost) +
                "\n\n[주요 능력]\n" +
                "리더십 " + candidate.GetGrade(candidate.Leadership) +
                "     협상 " + candidate.GetGrade(candidate.Negotiation) +
                "     선수평가 " + candidate.GetGrade(candidate.PlayerEvaluation) +
                "\n데이터 " + candidate.GetGrade(candidate.DataAnalysis) +
                "     육성 " + candidate.GetGrade(candidate.Development) +
                "     전술 " + candidate.GetGrade(candidate.Tactics) +
                "\n선수관리 " + candidate.GetGrade(candidate.PlayerManagement) +
                "     메디컬 " + candidate.GetGrade(candidate.Medical) +
                "\n\n[성향]\n" + candidate.Style;

            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);

            var dialog = RuntimeUI.Panel(_modalLayer.transform, "CandidateDialog", new Color(0.075f, 0.093f, 0.13f, 1f),
                new Vector2(0.18f, 0.08f), new Vector2(0.82f, 0.92f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(dialog.transform, candidate.Name + "  ·  " + candidate.RoleLabel, 36, _white,
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.06f, 0.85f), new Vector2(0.94f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(dialog.transform, body, 22, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.06f, 0.17f), new Vector2(0.94f, 0.83f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(dialog.transform, "계약 제안", _session.ClubColor, Color.white,
                new Vector2(0.54f, 0.045f), new Vector2(0.74f, 0.13f), Vector2.zero, Vector2.zero,
                () => HireStaffCandidate(candidate));
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.76f, 0.045f), new Vector2(0.94f, 0.13f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void HireStaffCandidate(StaffMember candidate)
        {
            float negotiatedSalary = _session.Staff.GetNegotiatedSalary(candidate);
            float replacementCost = _session.Staff.GetReplacementCost(candidate.Role);
            float signingBonus = negotiatedSalary * 0.25f;
            float totalCost = replacementCost + signingBonus;

            if (!_session.Finance.TrySpend(totalCost, _session.Calendar.CurrentDate, BudgetCategory.FrontOffice, "직원 계약·보상금"))
            {
                ShowModal("계약 실패", "계약금과 기존 직원 보상금을 지급할 현금이 부족합니다.\n필요 현금: " + FormatMoney(totalCost), "확인");
                return;
            }

            string oldName = _session.Staff.GetRoleName(candidate.Role);
            _session.Staff.HireCandidate(candidate, negotiatedSalary);

            ShowFrontOffice();
            ShowModal("직원 계약 완료",
                candidate.Name + "을(를) " + candidate.RoleLabel + "(으)로 고용했습니다." +
                "\n기존 담당자: " + oldName +
                "\n연봉: " + FormatMoney(negotiatedSalary) +
                "\n계약기간: " + candidate.ContractYears + "년" +
                "\n즉시 지출: " + FormatMoney(totalCost),
                "확인");
        }

        private void AddStaffRow(RectTransform content, StaffMember staff, int index)
        {
            float yTop = -index * 66f;
            Color rowColor = index % 2 == 0 ? _panel : new Color(0.055f, 0.070f, 0.100f, 1f);

            var row = RuntimeUI.Button(content, "", rowColor, _white,
                new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, yTop - 60f), new Vector2(0, yTop), () => ShowStaffDetail(staff));

            var blank = row.GetComponentInChildren<Text>();
            if (blank != null)
                blank.text = "";

            RuntimeUI.Label(row.transform, staff.RoleLabel, 18, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.02f, 0), new Vector2(0.19f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, staff.Name, 20, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.20f, 0), new Vector2(0.34f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, staff.Age.ToString(), 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.35f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, FormatMoney(staff.SalaryEok), 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.43f, 0), new Vector2(0.54f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, staff.ContractYears + "년", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.55f, 0), new Vector2(0.64f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, staff.GetRoleSummary(), 17, new Color(0.70f, 0.78f, 0.90f),
                TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.66f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);
        }

        private void ShowStaffDetail(StaffMember staff)
        {
            string contractLabel = staff.ContractYears <= 0 ? "계약 만료" : staff.ContractYears + "년 남음";
            string trainingLabel = staff.LastTrainingYear == _session.Calendar.CurrentDate.Year ? "이번 시즌 연수 완료" : "연수 가능";

            string body =
                StaffData.Department(staff.Role) + " / " + staff.RoleLabel + "  ·  " + staff.Age + "세" +
                "\n연봉 " + FormatMoney(staff.SalaryEok) + "  ·  " + contractLabel +
                "\n\n[주요 능력]\n" +
                "리더십 " + staff.GetGrade(staff.Leadership) +
                "     협상 " + staff.GetGrade(staff.Negotiation) +
                "     선수평가 " + staff.GetGrade(staff.PlayerEvaluation) +
                "\n데이터 " + staff.GetGrade(staff.DataAnalysis) +
                "     육성 " + staff.GetGrade(staff.Development) +
                "     전술 " + staff.GetGrade(staff.Tactics) +
                "\n선수관리 " + staff.GetGrade(staff.PlayerManagement) +
                "     메디컬 " + staff.GetGrade(staff.Medical) +
                "\n\n[성향]\n" + staff.Style +
                "\n\n[업무 평가]\n" + staff.GetScoutingComment() +
                "\n\n연수 상태: " + trainingLabel + " / 포상: " + (staff.LastRewardYear == _session.Calendar.CurrentDate.Year ? "완료" : "가능") +
                "\n※ 직원 연봉은 재무에 반영됩니다. 연수로 핵심 능력을 성장시킬 수 있고, 재계약·해고·교체도 가능합니다.";

            ShowStaffActionModal(staff, body);
        }

        private void ShowStaffActionModal(StaffMember staff, string body)
        {
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);

            var dialog = RuntimeUI.Panel(_modalLayer.transform, "StaffDialog", new Color(0.075f, 0.093f, 0.13f, 1f),
                new Vector2(0.15f, 0.07f), new Vector2(0.85f, 0.93f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(dialog.transform, staff.Name + "  ·  " + staff.RoleLabel, 38, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(dialog.transform, body, 22, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.05f, 0.17f), new Vector2(0.95f, 0.84f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(dialog.transform, "포상 " + ExactEok(StaffData.RewardCost(staff)), _panel2, _white,
                new Vector2(0.05f, 0.045f), new Vector2(0.31f, 0.13f), Vector2.zero, Vector2.zero, () => RewardStaff(staff));
            RuntimeUI.Button(dialog.transform, "연수 0.5억", _panel2, _white,
                new Vector2(0.33f, 0.045f), new Vector2(0.50f, 0.13f), Vector2.zero, Vector2.zero,
                () => TrainStaff(staff));

            if (staff.ContractYears <= 1)
            {
                RuntimeUI.Button(dialog.transform, "재계약", _session.ClubColor, Color.white,
                    new Vector2(0.51f, 0.045f), new Vector2(0.67f, 0.13f), Vector2.zero, Vector2.zero,
                    () => RenewStaff(staff));
            }

            RuntimeUI.Button(dialog.transform, "해고", new Color(0.45f, 0.12f, 0.15f, 1f), Color.white,
                new Vector2(0.68f, 0.045f), new Vector2(0.80f, 0.13f), Vector2.zero, Vector2.zero,
                () => ConfirmFireStaff(staff));
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.81f, 0.045f), new Vector2(0.95f, 0.13f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void TrainStaff(StaffMember staff)
        {
            int year = _session.Calendar.CurrentDate.Year;
            if (staff.LastTrainingYear == year)
            {
                ShowModal("연수 불가", "이 직원은 이번 시즌에 이미 연수를 완료했습니다.", "확인");
                return;
            }

            const float cost = 0.5f;
            if (!_session.Finance.TrySpend(cost, _session.Calendar.CurrentDate, BudgetCategory.FrontOffice, "직원 연수"))
            {
                ShowModal("연수 불가", "연수 비용 0.5억을 지급할 현금이 부족합니다.", "확인");
                return;
            }

            string improved = _session.Staff.Train(staff, year);
            AutoSaveReport();
            ShowFrontOffice();
            ShowModal("직원 연수 완료",
                staff.Name + "의 연수가 완료되었습니다.\n" + improved + "\n비용: 0.5억",
                "확인");
        }

        private void RenewStaff(StaffMember staff)
        {
            float newSalary = StaffData.RenewalSalary(staff, _session.Calendar.CurrentDate.Year);
            float signingBonus = newSalary * 0.25f;

            if (!_session.Finance.TrySpend(signingBonus, _session.Calendar.CurrentDate, BudgetCategory.FrontOffice, "직원 재계약"))
            {
                ShowModal("재계약 실패", "계약금 " + FormatMoney(signingBonus) + "을 지급할 현금이 부족합니다.", "확인");
                return;
            }

            _session.Staff.Renew(staff, newSalary, 2);
            AutoSaveReport();
            ShowFrontOffice();
            ShowModal("재계약 완료",
                staff.Name + "과 2년 재계약했습니다.\n새 연봉: " + FormatMoney(newSalary) +
                "\n계약금: " + FormatMoney(signingBonus),
                "확인");
        }

        private void ConfirmFireStaff(StaffMember staff)
        {
            float compensation = _session.Staff.GetTerminationCost(staff);
            ShowConfirmModal("직원 해고",
                staff.Name + " (" + staff.RoleLabel + ")을 해고하시겠습니까?" +
                "\n잔여계약 보상금: " + FormatMoney(compensation) +
                "\n해고 후 해당 보직은 공석이 됩니다.",
                "해고", () => FireStaff(staff, compensation));
        }

        private void FireStaff(StaffMember staff, float compensation)
        {
            if (!_session.Finance.TrySpend(compensation, _session.Calendar.CurrentDate, BudgetCategory.FrontOffice, "직원 해고 보상금"))
            {
                ShowModal("해고 실패", "잔여계약 보상금을 지급할 현금이 부족합니다.", "확인");
                return;
            }

            string name = staff.Name;
            string role = staff.RoleLabel;
            _session.Staff.Fire(staff);
            ShowFrontOffice();
            ShowModal("해고 완료", name + "을(를) 해고했습니다.\n" + role + " 보직은 현재 공석입니다.\n지출: " + FormatMoney(compensation), "확인");
        }

        private void ShowConfirmModal(string title, string body, string confirmText, Action onConfirm)
        {
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);

            var dialog = RuntimeUI.Panel(_modalLayer.transform, "ConfirmDialog", new Color(0.075f, 0.093f, 0.13f, 1f),
                new Vector2(0.28f, 0.28f), new Vector2(0.72f, 0.72f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(dialog.transform, title, 34, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.08f, 0.73f), new Vector2(0.92f, 0.91f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(dialog.transform, body, 23, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.08f, 0.28f), new Vector2(0.92f, 0.69f), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(dialog.transform, confirmText, new Color(0.45f, 0.12f, 0.15f, 1f), Color.white,
                new Vector2(0.50f, 0.08f), new Vector2(0.70f, 0.22f), Vector2.zero, Vector2.zero, onConfirm);
            RuntimeUI.Button(dialog.transform, "취소", _panel2, _white,
                new Vector2(0.72f, 0.08f), new Vector2(0.92f, 0.22f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void SetRosterLevel(RosterLevel level)
        {
            _rosterLevel = level;
            ShowRoster();
        }

        private void ShowRoster()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, false, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, false, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, false, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, _rosterLevel == RosterLevel.FirstTeam, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, false, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, _rosterLevel == RosterLevel.SecondTeam, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정", 0.30f, false, ShowSchedule);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, false, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, false, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, _session.Calendar.CurrentDate.Year + " 시즌  ·  " + _session.Calendar.GetPhaseLabel(),
                26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.42f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(top.transform, "진행 ▶", _session.ClubColor, Color.white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, AdvanceSchedule);

            var main = RuntimeUI.Panel(_screen.transform, "RosterMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "선수단", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.30f, 0.97f), Vector2.zero, Vector2.zero);

            var players = _session.Roster.GetPlayers(_rosterLevel);
            string rosterName = _rosterLevel == RosterLevel.FirstTeam ? "1군" : "2군";

            RuntimeUI.Label(main.transform, rosterName + " 등록 선수 " + players.Count + "명  ·  국내 " + RosterManagement.DomesticCount(_session.Roster) + "/68명  ·  계약 협상 " + _session.RosterManagement.PendingCount + "명",
                21, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.82f), new Vector2(0.63f, 0.88f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(main.transform, "메디컬 (" + _session.Injuries.OwnActive(_session.Calendar.CurrentDate).Count() + ")", _panel2, _white,
                new Vector2(0.31f, 0.89f), new Vector2(0.49f, 0.96f), Vector2.zero, Vector2.zero, () => ShowInjuryCenter());
            RuntimeUI.Button(main.transform, "운영 / 육성", _panel2, _white,
                new Vector2(0.50f, 0.89f), new Vector2(0.70f, 0.96f), Vector2.zero, Vector2.zero, ShowRosterControl);

            RuntimeUI.Button(main.transform, "1군", _rosterLevel == RosterLevel.FirstTeam ? _session.ClubColor : _panel2, _white,
                new Vector2(0.72f, 0.86f), new Vector2(0.83f, 0.94f), Vector2.zero, Vector2.zero,
                () => SetRosterLevel(RosterLevel.FirstTeam));

            RuntimeUI.Button(main.transform, "2군", _rosterLevel == RosterLevel.SecondTeam ? _session.ClubColor : _panel2, _white,
                new Vector2(0.845f, 0.86f), new Vector2(0.955f, 0.94f), Vector2.zero, Vector2.zero,
                () => SetRosterLevel(RosterLevel.SecondTeam));

            if (_rosterLevel == RosterLevel.SecondTeam)
                RuntimeUI.Button(main.transform, "퓨처스리그 / 유망주", _panel2, _white,
                    new Vector2(0.65f, 0.82f), new Vector2(0.955f, 0.855f), Vector2.zero, Vector2.zero, OpenFutures);
            var header = RuntimeUI.Panel(main.transform, "RosterHeader", _panel2,
                new Vector2(0.035f, 0.755f), new Vector2(0.965f, 0.815f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(header.transform, "#", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.00f, 0), new Vector2(0.06f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "선수", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.07f, 0), new Vector2(0.27f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "POS", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.28f, 0), new Vector2(0.36f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "나이", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.37f, 0), new Vector2(0.44f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "투타", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.45f, 0), new Vector2(0.54f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "연봉", 18, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.55f, 0), new Vector2(0.64f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(header.transform, "스카우트 평가", 18, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.66f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);

            float contentHeight = Mathf.Max(500f, players.Count * 62f);
            var content = RuntimeUI.ScrollArea(main.transform, "RosterScroll",
                new Vector2(0.035f, 0.06f), new Vector2(0.965f, 0.745f), Vector2.zero, Vector2.zero, contentHeight);

            for (int i = 0; i < players.Count; i++)
                AddRosterRow(content, players[i], i);
        }

        private void AddRosterRow(RectTransform content, PlayerData player, int index)
        {
            float yTop = -index * 62f;
            var injury = _session.Injuries.Active(player, _session.Calendar.CurrentDate);
            Color rowColor = index % 2 == 0 ? _panel : new Color(0.055f, 0.070f, 0.100f, 1f);

            var row = RuntimeUI.Button(content, "", rowColor, _white,
                new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, yTop - 57f), new Vector2(0, yTop), () => ShowPlayerDetail(player));

            var blank = row.GetComponentInChildren<Text>();
            if (blank != null)
                blank.text = "";

            RuntimeUI.Label(row.transform, player.JerseyNumber.ToString(), 19, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.00f, 0), new Vector2(0.06f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, (injury == null ? "" : "[부상] ") + player.Name, 21, injury == null ? _white : new Color(1f, 0.65f, 0.36f), TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.07f, 0), new Vector2(0.27f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, player.PrimaryPosition, 19, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.28f, 0), new Vector2(0.36f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, player.Age.ToString(), 19, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.37f, 0), new Vector2(0.44f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, player.HandednessLabel, 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.45f, 0), new Vector2(0.54f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, player.SalaryLabel, 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.55f, 0), new Vector2(0.64f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, injury == null ? (_rosterLevel == RosterLevel.SecondTeam ? FuturesRosterSummary(player) : player.GetVisibleSummary()) : injury.Diagnosis + " · " + injury.ExpectedReturn.ToString("M/d") + " 복귀 예정", 17, new Color(0.70f, 0.78f, 0.90f), TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.66f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);
        }

        private void ShowPlayerDetail(PlayerData player)
        {
            string abilityText;
            string skillText;

            if (player.IsPitcher)
            {
                abilityText =
                    "구위  " + player.GetGrade(player.Stuff) +
                    "     제구  " + player.GetGrade(player.Control) +
                    "     구속  " + player.GetGrade(player.Velocity) +
                    "     체력  " + player.GetGrade(player.Stamina) +
                    "\n평균 구속  " + player.AverageVelocityKmh.ToString("0.0") + " km/h";

                skillText = "구종  " + player.PitchSkillText;
            }
            else
            {
                abilityText =
                    "컨택  " + player.GetGrade(player.Contact) +
                    "     파워  " + player.GetGrade(player.Power) +
                    "     선구안  " + player.GetGrade(player.Discipline) +
                    "     운동능력  " + player.GetGrade(player.Athleticism);

                skillText = "수비 적성  " + player.PositionSkillText;
            }

            string nationality = string.IsNullOrWhiteSpace(player.Nationality) ? "" : "  ·  " + player.Nationality;
            string body =
                player.Age + "세  ·  " + player.HandednessLabel + "  ·  " + player.PrimaryPosition + nationality +
                "\n연봉 " + player.SalaryLabel + "  ·  계약 " + player.ContractYears + "년" +
                (player.IsForeignPlayer ? "" : "  ·  FA 인정 " + player.ServiceSeasons + "/" + FAMarket.RequiredService(player) + "년") +
                (player.DraftEntrySeason > 0 ? "\n" + player.DraftEntrySeason + " 드래프트 " + player.DraftRound + "R / " + player.DraftOverall + "순위" : "") +
                "\n\n[현재 능력]\n" + abilityText +
                "\n\n[멘탈]\n" + player.Mental + " / 100" +
                "\n\n[스킬]\n" + skillText +
                "\n\n[스카우트 코멘트]\n" + player.GetScoutingComment() +
                "\n\n※ 내구성·회복력·프로의식·성장성·일관성·클러치·팀워크·적응력은 내부 히든 능력치입니다.";

            var seasonRecord = _session.League.Current.Record(player);
            if (seasonRecord != null)
            {
                body += "\n\n[정규시즌 기록] " + (player.IsPitcher ? seasonRecord.PitchingGames + "경기 / " + seasonRecord.Pitching.IP + "이닝 / ERA " + (seasonRecord.Pitching.Outs == 0 ? "-" : seasonRecord.Pitching.ERA.ToString("0.00")) + " / WHIP " + (seasonRecord.Pitching.Outs == 0 ? "-" : seasonRecord.Pitching.WHIP.ToString("0.00")) :
                    seasonRecord.BattingGames + "경기 / " + seasonRecord.Batting.PA + "타석 / OPS " + seasonRecord.Batting.OPS.ToString("0.000") + " / ~wRC+ " + _session.League.Current.ApproxWrcPlus(seasonRecord.Batting));
            }
            var psych = ClubhouseData.Profile(player);
            body += "\n\n[선수단 분위기] " + ClubhouseData.PersonalityLabel(player) + " / 사기 " + ClubhouseData.MoraleLabel(psych.Morale) +
                " / 감독 관계 " + ClubhouseData.TrustLabel(psych.ManagerTrust) + " / " + ClubhouseData.ConcernLabel(psych);
            var careerTotals = CareerData.Totals(_session.League, player);
            body += "\n\n[1군 통산] " + (careerTotals.Played ? careerTotals.Seasons + "시즌 / " + careerTotals.Brief : "기록 없음");
            var futuresRecord = _session.League.Futures.ForYear(_session.Calendar.CurrentDate.Year)?.Record(player);
            body += "\n\n[퓨처스리그 기록] " + FuturesRecordSummary(futuresRecord) + "\n최근 60일 감독 평가: " + _session.League.Futures.FormLabel(player, _session.Calendar.CurrentDate);
            var currentPostseason = _session.League.Current.Postseason;
            if (currentPostseason != null && currentPostseason.Players.TryGetValue(player, out var playoffRecord))
                body += "\n\n[포스트시즌 기록] " + ChampionshipAwards.Summary(playoffRecord);
            var honors = _session.League.Seasons.Where(s => s.Awards != null).Select(s => new
            {
                s.Year, Titles = s.Awards.Awards.Where(a => a.Winners.Any(w => w.Player == player)).Select(a => a.Category).ToList()
            }).Where(s => s.Titles.Count > 0).Reverse().Take(3).ToList();
            if (honors.Count > 0)
                body += "\n\n[주요 수상 이력]\n" + string.Join("\n", honors.Select(s => s.Year + "년 " + string.Join(", ", s.Titles)));
            body += "\n\n[선수단 운영] " + RosterManagement.ConditionLabel(player) + " / " + player.LatestTrainingReport +
                "\n" + player.LastRosterMovement + " / 등록일수 " + player.RegistrationDays + "일 / 훈련 " + RosterManagement.FocusLabel(player);
            var injury = _session.Injuries.Active(player, _session.Calendar.CurrentDate);
            body += "\n\n[메디컬] " + _session.Injuries.Status(player, _session.Calendar.CurrentDate) + (injury == null ? "" : " / " + injury.Diagnosis + " / 복귀 예정 " + injury.ExpectedReturn.ToString("yyyy-MM-dd")) +
                "\n부상 이력 " + _session.Injuries.PlayerHistory(player).Count + "건 / 재부상 위험 " + _session.Injuries.RecurrenceRiskLabel(player, _session.Calendar.CurrentDate);
            ShowPlayerModal(player.Name + "  ·  " + player.PrimaryPosition, body, player);
        }

        private void ShowPlayerModal(string title, string body, PlayerData player)
        {
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);

            var dialog = RuntimeUI.Panel(_modalLayer.transform, "PlayerDialog", new Color(0.075f, 0.093f, 0.13f, 1f),
                new Vector2(0.20f, 0.10f), new Vector2(0.80f, 0.90f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(dialog.transform, title, 38, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.06f, 0.84f), new Vector2(0.53f, 0.95f), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(dialog.transform, "심리 / 면담", _panel2, _white,
                new Vector2(0.54f, 0.855f), new Vector2(0.73f, 0.94f), Vector2.zero, Vector2.zero, () => ShowClubhousePlayer(player));
            RuntimeUI.Button(dialog.transform, "커리어", _panel2, _white,
                new Vector2(0.74f, 0.855f), new Vector2(0.94f, 0.94f), Vector2.zero, Vector2.zero, () => ShowCareerPlayer(player, false));

            var report = RuntimeUI.ScrollArea(dialog.transform, "PlayerReport", new Vector2(0.06f, 0.15f), new Vector2(0.94f, 0.82f),
                Vector2.zero, Vector2.zero, Mathf.Max(820f, body.Split('\n').Sum(line => Mathf.Max(1, Mathf.CeilToInt(line.Length / 46f))) * 30f));
            RuntimeUI.Label(report, body, 23, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var injury = _session.Injuries.Active(player, _session.Calendar.CurrentDate);
            RuntimeUI.Button(dialog.transform, injury == null ? "육성 / 이동" : "재활 관리", _panel2, _white,
                new Vector2(0.06f, 0.04f), new Vector2(0.28f, 0.12f), Vector2.zero, Vector2.zero, () => { if (injury == null) ShowPlayerTraining(player); else ShowInjuryDetail(injury); });
            var renew = RuntimeUI.Button(dialog.transform, "재계약", _panel2, _white,
                new Vector2(0.30f, 0.04f), new Vector2(0.50f, 0.12f), Vector2.zero, Vector2.zero, () => ShowPlayerRenewal(player));
            renew.interactable = player.RenewalPendingSeason > 0;
            RuntimeUI.Button(dialog.transform, "방출", new Color(0.45f, 0.12f, 0.15f), _white,
                new Vector2(0.52f, 0.04f), new Vector2(0.70f, 0.12f), Vector2.zero, Vector2.zero, () => ConfirmPlayerRelease(player));
            RuntimeUI.Button(dialog.transform, "닫기", _accent, Color.white,
                new Vector2(0.72f, 0.04f), new Vector2(0.94f, 0.12f), Vector2.zero, Vector2.zero, () => ShowRoster());
        }

        private void AddNav(Transform parent, string title, float y, bool active, Action onClick)
        {
            var bg = active ? new Color(_accent.r, _accent.g, _accent.b, 0.95f) : Color.clear;
            var button = RuntimeUI.Button(parent, title, bg, active ? Color.white : _muted,
                new Vector2(0.06f, y), new Vector2(0.94f, y + 0.065f), Vector2.zero, Vector2.zero, onClick);
            button.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            button.GetComponentInChildren<Text>().rectTransform.offsetMin = new Vector2(20, 0);
            // 시설 메뉴 아래 남는 슬롯: 모든 주요 구단 화면에서 저장 센터 접근.
            if (title == "시설" && _session != null) AddNav(parent, "저장 / 불러오기", 0.06f, false, () => ShowSaveCenter(false));
        }

        private void AddNewsCard(Transform parent, float y, string tag, string headline, string body)
        {
            var card = RuntimeUI.Panel(parent, "NewsCard", _panel,
                new Vector2(0.04f, y), new Vector2(0.96f, y + 0.18f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(card.transform, tag, 20, new Color(0.48f, 0.68f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.04f, 0.68f), new Vector2(0.30f, 0.92f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(card.transform, headline, 29, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.04f, 0.38f), new Vector2(0.94f, 0.68f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(card.transform, body, 21, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.04f, 0.08f), new Vector2(0.94f, 0.38f), Vector2.zero, Vector2.zero);
        }

        private void AddNextScheduleCard(Transform parent)
        {
            var next = _session.Calendar.GetNextTurn();
            var card = RuntimeUI.Panel(parent, "NextSchedule", _panel,
                new Vector2(0.08f, 0.65f), new Vector2(0.92f, 0.89f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(card.transform, "다음 일정", 25, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.06f, 0.72f), new Vector2(0.94f, 0.94f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(card.transform, next.Title, 33, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.06f, 0.40f), new Vector2(0.94f, 0.72f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(card.transform, FormatDate(next.Date), 23, new Color(0.48f, 0.68f, 1f), TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.40f), Vector2.zero, Vector2.zero);
        }

        private void AddSeasonProgressCard(Transform parent)
        {
            var card = RuntimeUI.Panel(parent, "SeasonProgress", _panel,
                new Vector2(0.08f, 0.22f), new Vector2(0.92f, 0.61f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(card.transform, "시즌 진행", 25, _muted, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.06f, 0.83f), new Vector2(0.94f, 0.96f), Vector2.zero, Vector2.zero);

            var schedule = _session.Calendar.GetSchedule(_session.Calendar.CurrentDate.Year);
            for (int i = 0; i < schedule.Count; i++)
            {
                var item = schedule[i];
                bool passed = item.Date <= _session.Calendar.CurrentDate;
                float top = 0.78f - i * 0.085f;
                string mark = passed ? "●" : "○";
                Color c = passed ? _green : _muted;

                RuntimeUI.Label(card.transform, $"{mark}  {item.Title}", 20, c, TextAnchor.MiddleLeft,
                    passed ? FontStyle.Bold : FontStyle.Normal,
                    new Vector2(0.07f, top - 0.07f), new Vector2(0.93f, top), Vector2.zero, Vector2.zero);
            }
        }

        private void AdvanceSchedule()
        {
            if (_session.Draft.InProgress)
            {
                ShowDraftMarket();
                ShowModal("드래프트 진행 중", "남은 지명을 마친 뒤 다음 일정으로 진행할 수 있습니다.", "확인");
                return;
            }
            var previousDate = _session.Calendar.CurrentDate;
            _session.Newsroom.Synchronize(_session, previousDate);
            _session.Board.Ensure(_session, previousDate);
            _session.Clubhouse.CaptureRosters(_session, previousDate);
            var milestone = _session.Calendar.AdvanceToNextMilestone();
            var leagueReport = _session.League.Advance(previousDate, milestone.Date);
            var completedFacilities = _session.Facilities.AdvanceTo(milestone.Date);
            _session.Business.Own.Capacity = _session.Facilities.StadiumCapacityAt(milestone.Date);
            var venue = _session.Facilities.VenueAt(milestone.Date);
            if (venue != null) _session.HomeCity = venue.City;
            _session.Staff.AdvanceContracts(previousDate, milestone.Date);
            int settledMonths = _session.Finance.SettleBetween(previousDate, milestone.Date, _session.Roster, _session.Staff);
            _session.Rivals.SettleBetween(_session, previousDate, milestone.Date);
            string clubhouseSummary = _session.Clubhouse.Advance(_session, previousDate, milestone.Date);
            string rosterSummary = _session.RosterManagement.AdvanceBetween(previousDate, milestone.Date);
            string faSummary = _session.FreeAgents.Advance(milestone.Date, _session.ClubName, _session.Career, _session.League, _session.Rivals, _session.Tryouts);
            string draftSummary = _session.Draft.Advance(milestone.Date, _session.Tryouts);
            var completedSeason = _session.League.LastCompleted;
            if (completedSeason != null && completedSeason.Year == _session.Draft.ClassYear - 2)
                _session.Draft.ApplyLeagueOrder(completedSeason.FinalSeasonOrder().AsEnumerable().Reverse().Select(t => t.Club.Rival));
            string careerSummary = _session.Career.ProcessSeasonEnd(_session, milestone.Date);
            string rivalSummary = _session.Rivals.Advance(_session, milestone.Date);
            _session.RosterManagement.ReviewAll(milestone.Date);
            _session.Clubhouse.CaptureRosters(_session, milestone.Date);
            string newsSummary = _session.Newsroom.Advance(_session, previousDate, milestone.Date, leagueReport);
            string boardSummary = _session.Board.Advance(_session, previousDate, milestone.Date);
            string delegationSummary = _session.Delegation.Advance(_session);
            string internationalSummary = _session.International.Advance(_session,previousDate,milestone.Date);
            string saveMessage = AutoSaveReport();

            string financeSummary = "";
            if (settledMonths > 0)
            {
                var latest = _session.Finance.GetLatestReport();
                financeSummary =
                    "\n\n재무 정산 " + settledMonths + "개월 완료" +
                    "\n홈 관중 " + latest.Attendance.ToString("N0") + "명 / 입장수익 " + FormatMoney(latest.TicketRevenueEok) +
                    "\n최근 월 손익 " + FormatSignedMoney(latest.NetIncomeEok) +
                    " / 현재 현금 " + FormatMoney(_session.Finance.CashEok);
                if (latest.FacilityCapitalInvestmentEok > 0) financeSummary += "\n시설 투자 " + FormatMoney(latest.FacilityCapitalInvestmentEok) + " (착공 시 지급)";
            }

            if (completedFacilities.Count > 0)
                financeSummary += "\n\n시설 완공: " + string.Join(", ", completedFacilities.Select(project => _session.Facilities.Definition(project.Kind).Name + " Lv." + project.TargetLevel));

            var expiredSponsors = _session.Business.Contracts.Where(c => c.End > previousDate && c.End <= milestone.Date).ToList();
            if (expiredSponsors.Count > 0)
                financeSummary += "\n\n스폰서 만료: " + string.Join(", ", expiredSponsors.Select(c => c.Terms.Brand)) + "\n사업 센터에서 새 계약을 검토하세요.";

            if (milestone.Phase == SeasonPhase.Draft)
            {
                OpenDraftMarket();
                if (saveMessage.Contains("실패")) ShowModal("자동 저장 실패", saveMessage.Trim(), "확인");
                return;
            }
            bool showAwards = milestone.Phase == SeasonPhase.Awards || leagueReport.AwardsPublished;
            bool showPlayoffs = milestone.Phase == SeasonPhase.PostSeason || leagueReport.PostseasonGames > 0 || leagueReport.TiebreakGames > 0;
            if (showAwards || showPlayoffs || leagueReport.OwnGames > 0 || leagueReport.OwnFuturesGames > 0)
            {
                _viewFutures = !showAwards && !showPlayoffs && leagueReport.OwnGames == 0;
                _leagueSeasonIndex = _session.League.Seasons.Count - 1;
                _leagueTab = showAwards ? 5 : showPlayoffs ? 4 : 0;
                ShowLeague();
            }
            else ShowHome();
            var newInjuries = _session.Injuries.History.Where(e => e.ClubIdAtInjury == 0 && e.Start >= previousDate && e.Start < milestone.Date).ToList();
            var returned = _session.Injuries.History.Where(e => e.ClubIdAtInjury == 0 && e.ActualReturn.HasValue && e.ActualReturn.Value > previousDate && e.ActualReturn.Value <= milestone.Date).ToList();
            string medicalSummary = "\n\n메디컬 보고: 신규 부상 " + newInjuries.Count + "건 / 복귀 가능 " + returned.Count + "건 / 현재 재활·복귀 대기 " + _session.Injuries.OwnActive(milestone.Date).Count() + "명";
            if (newInjuries.Count > 0) medicalSummary += "\n" + string.Join(", ", newInjuries.Take(4).Select(e => e.Player.Name + " " + e.Diagnosis + " (" + e.ExpectedReturn.ToString("M/d") + ")")) + (newInjuries.Count > 4 ? " 외 " + (newInjuries.Count - 4) + "건" : "");
            string gameSummary = leagueReport.OwnGames > 0 ? "\n\n정규시즌: " + leagueReport.Summary : "";
            if (leagueReport.OwnFuturesGames > 0)
            {
                gameSummary += "\n\n퓨처스리그: " + leagueReport.FuturesSummary;
                var secondSeason = _session.League.Futures.Current;
                var secondStanding = secondSeason.Standings[0];
                int divisionRank = secondSeason.DivisionRanked(FuturesLeague.Division(0)).FindIndex(t => t.Club.Id == 0) + 1;
                gameSummary += " / " + FuturesLeague.DivisionName(FuturesLeague.Division(0)) + " " + divisionRank + "위 (" + WinLine(secondStanding) + ")";
                var candidates = _session.Roster.SecondTeam.Where(p => !_session.Injuries.IsUnavailable(p, milestone.Date) && _session.League.Futures.FormLabel(p, milestone.Date) == "승격 후보").Take(4).ToList();
                if (candidates.Count > 0) gameSummary += "\n승격 관찰 후보: " + string.Join(", ", candidates.Select(p => p.Name));
            }
            if (leagueReport.TiebreakGames > 0) gameSummary += "\n순위 결정전 " + leagueReport.TiebreakGames + "경기 종료";
            if (leagueReport.PostseasonGames > 0) gameSummary += "\n\n포스트시즌: " + leagueReport.PostseasonSummary;
            if (leagueReport.Champion != null) gameSummary += "\n한국시리즈 우승: " + LeagueName(leagueReport.Champion);
            if (leagueReport.AwardsPublished)
            {
                var awards = _session.League.Current.Awards;
                if (awards != null) gameSummary += "\n\n정규시즌 MVP: " + (awards.Mvp?.Player.Name ?? "후보 부족") +
                    "\n신인상: " + (awards.Rookie?.Player.Name ?? "후보 부족");
            }
            string nextStep = milestone.Phase == SeasonPhase.StoveLeague ? "\n\nFA 시장 및 연봉 협상 진행 가능" :
                milestone.Phase == SeasonPhase.PostSeason ? "\n\n리그 센터에서 포스트시즌 대진을 확인하세요." :
                showAwards ? "\n\n시상식 탭에서 수상자와 기록을 확인할 수 있습니다." : "";
            ShowModal(milestone.Title, $"{FormatDate(milestone.Date)}\n\n{milestone.Description}" + gameSummary +
                financeSummary + rosterSummary + medicalSummary + faSummary + draftSummary + careerSummary + rivalSummary + clubhouseSummary + newsSummary + boardSummary + delegationSummary + internationalSummary + nextStep + saveMessage, "확인");
        }

        private void ShowSchedule() => OpenLeagueSchedule();

        private void ShowSeasonMilestones()
        {
            if (_session == null)
                return;

            var schedule = _session.Calendar.GetSchedule(_session.Calendar.CurrentDate.Year);
            string body = "";

            foreach (var item in schedule)
            {
                string state = item.Date <= _session.Calendar.CurrentDate ? "완료" : "예정";
                body += $"{item.Date:MM.dd}   {item.Title}   [{state}]\n";
            }

            ShowModal($"{_session.Calendar.CurrentDate.Year} 시즌 일정", body.TrimEnd(), "닫기");
        }

        private void ShowComingSoon(string feature)
        {
            ShowModal(feature, "이 메뉴는 이후 개발 단계에서 구현됩니다.", "확인");
        }

        private void ShowModal(string title, string body, string closeText)
        {
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.68f);

            var dialog = RuntimeUI.Panel(_modalLayer.transform, "Dialog", new Color(0.075f, 0.093f, 0.13f, 1f),
                new Vector2(0.30f, 0.27f), new Vector2(0.70f, 0.73f), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(dialog.transform, title, 36, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.08f, 0.75f), new Vector2(0.92f, 0.92f), Vector2.zero, Vector2.zero);

            var bodyContent = RuntimeUI.ScrollArea(dialog.transform, "ModalBody",
                new Vector2(0.08f, 0.26f), new Vector2(0.92f, 0.72f), Vector2.zero, Vector2.zero,
                Mathf.Max(200f, body.Split('\n').Sum(line => Mathf.Max(1, Mathf.CeilToInt(line.Length / 27f))) * 30f));
            RuntimeUI.Label(bodyContent, body, 24, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Button(dialog.transform, closeText, _accent, Color.white,
                new Vector2(0.58f, 0.08f), new Vector2(0.92f, 0.22f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private static string FormatUsd(int value)
        {
            if (value >= 1000000)
                return "$" + (value / 1000000f).ToString("0.00") + "M";

            return "$" + (value / 1000f).ToString("0") + "K";
        }

        private static string FormatMoney(float value)
        {
            return value.ToString("0.0") + "억";
        }

        private static string FormatSignedMoney(float value)
        {
            string sign = value >= 0f ? "+" : "";
            return sign + value.ToString("0.0") + "억";
        }

        private static string FormatDate(DateTime date)
        {
            var culture = CultureInfo.GetCultureInfo("ko-KR");
            return date.ToString("yyyy년 M월 d일 (ddd)", culture);
        }
    }

    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (UnityEngine.Object.FindFirstObjectByType<BaseballDynastyApp>() != null)
                return;

            var root = new GameObject("BaseballDynastyApp");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<BaseballDynastyApp>();
        }
    }
}
