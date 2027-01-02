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
        ExpandedRoster,
        GameTurn,
        FADeadline,
        International,
        OverseasPosting,
        WorldCup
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
            var schedule = new List<SeasonMilestone>
            {
                new(SeasonPhase.SpringCamp, new DateTime(year, 2, 1), "스프링캠프", "새 시즌 준비를 위한 스프링캠프가 시작됩니다."),
                new(SeasonPhase.FADeadline, FAMarket.DeadlineDate(year), "FA 계약 마감일", "오늘까지 FA 계약을 체결할 수 있습니다. 개막일부터 FA 계약이 제한됩니다."),
                new(SeasonPhase.OpeningDay, FAMarket.DeadlineDate(year).AddDays(1), "정규시즌 개막", "정규시즌이 개막합니다."),
                new(SeasonPhase.AllStarBreak, new DateTime(year, 7, 15), "올스타 브레이크", "전반기가 종료되고 올스타 휴식기에 들어갑니다."),
                new(SeasonPhase.TradeDeadline, new DateTime(year, 7, 31), "트레이드 마감일", "오늘까지 국내 선수 트레이드를 확정할 수 있습니다."),
                new(SeasonPhase.ExpandedRoster, new DateTime(year, 8, 25), "확대 엔트리", "정규시즌 막바지 확대 엔트리를 운영합니다."),
                new(SeasonPhase.Draft, DraftMarket.EventDate(year), "신인 드래프트", "다음 시즌 신인 선수 11라운드 지명을 진행합니다."),
                new(SeasonPhase.PostSeason, new DateTime(year, 10, 1), "포스트시즌", "가을야구 일정이 시작됩니다."),
                new(SeasonPhase.OverseasPosting,OverseasRules.Opening(year),"해외 포스팅 시작","구단 승인 하에 해외 진출을 신청할 수 있습니다."),
                new(SeasonPhase.Awards, new DateTime(year, 11, 20), "시상식", "시즌을 결산하는 시상식이 열립니다."),
                new(SeasonPhase.OverseasPosting,OverseasRules.Closing(year),"해외 포스팅 신청 마감","오늘까지 해외 포스팅 및 일본 구단 양도 승인을 검토할 수 있습니다."),
                new(SeasonPhase.StoveLeague, FAMarket.OpeningDate(year), "스토브리그", "FA 계약 기간이 시작됩니다. 다음 해 3월 24일까지 FA 계약을 체결할 수 있습니다.")
            };
            var eventDate = InternationalData.EventDate(year);
            var kind = InternationalData.KindForYear(year);
            if (eventDate.HasValue)
            {
                if (InternationalData.YouthOnly(kind))
                {
                    var allStar = schedule.Find(x => x.Phase == SeasonPhase.AllStarBreak);
                    allStar.Title += " / " + InternationalData.Name(kind);
                    allStar.Description += " " + InternationalData.Name(kind) + " 개최: " + InternationalData.SelectionRule(kind) + ".";
                }
                else schedule.Add(new SeasonMilestone(SeasonPhase.International, eventDate.Value, InternationalData.Name(kind),
                    "국가대표 선발 및 국제대회 개최. 경기 결과와 FA 포상일수를 확인할 수 있습니다."));
            }
            if (WorldChampionsCup.IsCupYear(year))
                schedule.Add(new SeasonMilestone(SeasonPhase.WorldCup, WorldChampionsCup.EventDate(year), "월드 챔피언스 컵",
                    "12개 리그 우승 구단의 세계 클럽 챔피언 결정전. 리그 > WCC에서 결과를 확인합니다."));
            return schedule.OrderBy(x => x.Date).ToList();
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

        // A requested date is a start-of-day boundary: games strictly before it are played.
        // Never cross a required calendar event in one turn (in particular the draft).
        public SeasonMilestone GetTurnThrough(DateTime target)
        {
            target = target.Date;
            if (target <= CurrentDate) throw new ArgumentOutOfRangeException(nameof(target), "미래 날짜를 선택하세요.");
            var scheduled = GetNextTurn();
            return target >= scheduled.Date ? scheduled :
                new SeasonMilestone(SeasonPhase.GameTurn, target, "일정 진행", "선택한 날짜까지 경기와 구단 운영을 진행합니다.");
        }

        public SeasonMilestone AdvanceThrough(DateTime target)
        {
            var milestone = GetTurnThrough(target);
            CurrentDate = milestone.Date;
            return milestone;
        }

        public SeasonMilestone AdvanceToNextMilestone() => AdvanceThrough(GetNextTurn().Date);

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
        // Null for ordinary games and all pre-v64 saves. A dedicated run ID and
        // revision prevent stale in-process checkpoints from replacing the current one.
        public string IronmanRunId;
        public string OwnerCampaignId = Guid.NewGuid().ToString("N");
        public int IronmanRevision;
        public bool IsIronman => !string.IsNullOrEmpty(IronmanRunId);
        public Color ClubColor = new(0.10f, 0.33f, 0.72f);
        public readonly SeasonCalendar Calendar = new(DynastyEnding.StartYear);
        public readonly RosterData Roster;
        public readonly FinanceData Finance = new();
        public readonly StaffData Staff = StaffGenerator.Generate();
        public readonly TryoutMarket Tryouts = new();
        public readonly ForeignPlayerMarket ForeignMarket = new();
        public readonly TradeMarket Trades;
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
        public int LastPlayerEventMonth; // monthly event idempotency, saved with the session
        public NewsroomData Newsroom = new();
        public OwnerBoardData Board = new();
        public ScoutingData Scouting = new();
        public GmDelegation Delegation = new();
        public InternationalData International = new();
        public WorldChampionsCup WorldCup = new();
        public OverseasData Overseas = new();
        public OwnerProfile Owner = new();
        public TutorialProgress Tutorial = new();
        public UniformSet Uniforms; // null = current club defaults
        public int FanCount => Business.Own.FanCount;
        public int Popularity => (int)Math.Round(Business.Own.Popularity);
        public float ClubValueEok => Math.Max(100f, 520f + (Finance.CashEok - 320f) * 0.65f + Facilities.CurrentAssetValueEok(Calendar.CurrentDate) * 0.75f + (FanCount - 128000) / 650f + (Popularity - 52) * 2.5f);
        public string SeasonGoal = "중위권 경쟁";

        public GameSession() : this(0) { }

        public GameSession(int ownerIndex)
        {
            var identity = StartingClubCatalog.Get(ownerIndex);
            ClubName = identity.Name; HomeCity = identity.City; ClubColor = identity.Color;
            Roster = identity.GenerateRoster();
            Trades = new TradeMarket(ownerIndex);
            Finance.DifficultySession = this;
            // Capture the opening league before players are removed for the initial FA market.
            Finance.InitializeDomesticCapBand(Calendar.CurrentDate.Year, new[] { Roster }.Concat(Trades.Clubs.Select(c => c.Roster)));
            Finance.FACompensationTrackingSince = Calendar.CurrentDate.Date;
            Finance.CareerPayTrackingSince = Calendar.CurrentDate.Date;
            Facilities = new FacilityData(Finance, Calendar.CurrentDate, identity.StadiumSeats) { BaseStadiumCity = identity.City };
            Finance.Facilities = Facilities;
            FreeAgents = new FAMarket(Roster, Finance, Trades, Calendar.CurrentDate, ownerIndex);
            Draft = new DraftMarket(Roster, Trades, Finance, Calendar.CurrentDate);
            RosterManagement = new RosterManagement(Roster, Trades, Staff, Finance, Tryouts, Calendar.CurrentDate);
            League = new LeagueSimulation(Roster, Trades, Staff, Calendar.CurrentDate.Year, ownerIndex);
            Business = new BusinessData(League, Finance, Staff, Calendar.CurrentDate, ownerIndex);
            League.Business = Business; League.Facilities = Facilities; Finance.Business = Business;
            Injuries = new InjuryData(League, RosterManagement, Staff, Facilities, Calendar.CurrentDate);
            League.Injuries = Injuries; RosterManagement.Injuries = Injuries; Trades.Injuries = Injuries;
            RosterManagement.Futures = League.Futures;
            RosterManagement.RenewalLeague = League;
            foreach (var club in League.Clubs) foreach (var p in RosterManagement.Players(club.Roster)) MilitaryRules.Initialize(p);
            foreach (var c in FreeAgents.Candidates) MilitaryRules.Initialize(c.Player);
            Clubhouse.Initialize(this, Calendar.CurrentDate);
            CareerPayHistory.CaptureSession(this, Calendar.CurrentDate);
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
        public static Font Font => _font ??= (Resources.Load<Font>("BaseballDynastyUI") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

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
            label.supportRichText = true;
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

        // ScrollArea uses top-anchored content. Store the actual offset rather than
        // a percentage so a growing/shrinking list does not jump to another row.
        public static Dictionary<string, float> CaptureScrollPositions(Transform root)
        {
            var positions = new Dictionary<string, float>();
            if (root == null) return positions;
            foreach (var scroll in root.GetComponentsInChildren<ScrollRect>(false))
            {
                if (scroll.content == null || scroll.viewport == null) continue;
                scroll.StopMovement();
                positions[ScrollPath(root, scroll.transform)] = Mathf.Max(0f, scroll.content.anchoredPosition.y);
            }
            return positions;
        }

        public static void RestoreScrollPositions(Transform root, Dictionary<string, float> positions)
        {
            if (root == null || positions == null || positions.Count == 0) return;
            Canvas.ForceUpdateCanvases();
            foreach (var scroll in root.GetComponentsInChildren<ScrollRect>(false))
            {
                if (scroll.content == null || scroll.viewport == null ||
                    !positions.TryGetValue(ScrollPath(root, scroll.transform), out float offset)) continue;
                float maximum = Mathf.Max(0f, scroll.content.rect.height - scroll.viewport.rect.height);
                var position = scroll.content.anchoredPosition;
                position.y = Mathf.Clamp(offset, 0f, maximum);
                scroll.content.anchoredPosition = position;
                scroll.StopMovement();
            }
        }

        public static void StopScrollMovement(Transform root)
        {
            if (root == null) return;
            foreach (var scroll in root.GetComponentsInChildren<ScrollRect>(false))
                scroll.StopMovement();
        }

        private static string ScrollPath(Transform root, Transform node)
        {
            var path = "";
            for (var current = node; current != root && current != null; current = current.parent)
            {
                int ordinal = 0;
                var parent = current.parent;
                if (parent != null)
                    for (int i = 0; i < current.GetSiblingIndex(); i++)
                    {
                        var sibling = parent.GetChild(i);
                        // Ignore old panels disabled before deferred destruction.
                        if (sibling.gameObject.activeSelf && sibling.name == current.name) ordinal++;
                    }
                path = "/" + current.name + "#" + ordinal + path;
            }
            return path;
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

        // Only the name receives the milestone color; never alter identity or
        // sorting keys, and never calculate WAR while drawing a name.
        private static string DisplayPlayerName(PlayerData p)
            => p==null?"":p.OverTenWar?"<color=#F5C85B>"+p.Name+"</color>":p.Name;

        private Canvas _canvas;
        private GameObject _screen;
        private GameObject _modalLayer;
        private RectTransform _safeArea;
        private Rect _lastSafeArea;
        private int _lastScreenWidth, _lastScreenHeight;
        private readonly List<Button> _colorChoices = new();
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
            InitializeBgm();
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

            var background = RuntimeUI.Panel(_canvas.transform, "FullBackground", _bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            background.GetComponent<Image>().raycastTarget = false;
            var safe = new GameObject("SafeArea", typeof(RectTransform));
            safe.transform.SetParent(_canvas.transform, false);
            _safeArea = safe.GetComponent<RectTransform>();
            UpdateSafeArea();
            _screen = RuntimeUI.Panel(_safeArea, "Screen", _bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _modalLayer = RuntimeUI.Panel(_safeArea, "ModalLayer", Color.clear, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _modalLayer.GetComponent<Image>().raycastTarget = false;
            _modalLayer.transform.SetAsLastSibling();
        }

        private void LateUpdate()
        {
            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight || Screen.safeArea != _lastSafeArea)
                UpdateSafeArea();
            UpdateTutorialUI();
            EnforceIronmanCheckpoint();
        }

        private void UpdateSafeArea()
        {
            if (_safeArea == null) return;
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            _lastSafeArea = Screen.safeArea;
            var rect = SafeAreaLayout.Normalize(_lastSafeArea, _lastScreenWidth, _lastScreenHeight);
            _safeArea.anchorMin = rect.min;
            _safeArea.anchorMax = rect.max;
            _safeArea.offsetMin = _safeArea.offsetMax = Vector2.zero;
        }

        // Destroy is deferred until the end of the frame. Disable old panels immediately so
        // they cannot overlap or receive additional taps after a navigation/confirmation.
        private static void RemoveChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        private void ClearScreen()
        {
            RemoveChildren(_screen.transform);
            CloseModal();
        }

        private void CloseModal()
        {
            EndRetirementMusic();
            // Also called immediately before opening/replacing every popup.
            RuntimeUI.StopScrollMovement(_screen.transform);
            RemoveChildren(_modalLayer.transform);

            _modalLayer.GetComponent<Image>().raycastTarget = false;
            _modalLayer.GetComponent<Image>().color = Color.clear;
            InvalidateTutorialUI();
        }

        private void RefreshPagePreservingScroll(Action refresh)
        {
            var positions = RuntimeUI.CaptureScrollPositions(_screen.transform);
            refresh();
            RuntimeUI.RestoreScrollPositions(_screen.transform, positions);
        }

        // Capture a scrollable modal list before replacing it with a detail popup.
        private Action RememberModalScroll(Action rebuild)
        {
            var positions = RuntimeUI.CaptureScrollPositions(_modalLayer.transform);
            return () =>
            {
                rebuild();
                RuntimeUI.RestoreScrollPositions(_modalLayer.transform, positions);
            };
        }

        private void ClosePlayerModal()
        {
            // Refresh changed roster data without losing the offset. Other origin
            // screens (e.g. Futures) must not be replaced with the roster.
            if (_screen.GetComponentsInChildren<ScrollRect>(false).Any(scroll => scroll.name == "RosterScroll"))
                RefreshPagePreservingScroll(ShowRoster);
            else CloseModal();
        }

        private void ShowTitle()
        {
            _creatingIronman = false;
            ClearScreen();

            // The title is a navigation hub, not a save/settings dashboard.
            RuntimeUI.Panel(_screen.transform, "TitleIdentity", new Color(.045f,.09f,.17f,1f),
                Vector2.zero, new Vector2(.565f,1f), Vector2.zero, Vector2.zero);
            RuntimeUI.Panel(_screen.transform, "TitleAccent", new Color(.10f,.26f,.55f,1f),
                new Vector2(.08f,.66f),new Vector2(.135f,.667f),Vector2.zero,Vector2.zero);
            TradeLabel(_screen.transform,"BASEBALL",42,new Color(.48f,.66f,1f),.08f,.57f,.53f,.66f,true);
            TradeLabel(_screen.transform,"DYNASTY",82,_white,.08f,.41f,.55f,.57f,true);
            TradeLabel(_screen.transform,"구단주가 되어 왕조를 건설하십시오.",24,_muted,.08f,.32f,.53f,.40f);
            TradeLabel(_screen.transform,GameVersion.Display,20,_muted,.08f,.055f,.53f,.12f);

            var gold = new Color(.36f,.27f,.12f);
            string[] labels = { "일반", "다이너스티", "명예의전당", "옵션", "종료" };
            Action[] actions = { ShowNormalModeMenu, ShowIronmanModeMenu, ShowOwnerHallOfFame, ShowTitleOptions, () => OpenExitDialog(true) };
            Color[] colors = { _accent, gold, _panel2, _panel2, _panel2 };
            for (int i = 0; i < labels.Length; i++)
            {
                float top = .865f - i * .147f;
                SessionButton(_screen.transform, labels[i], colors[i], .625f, top-.12f, .92f, top, actions[i], 34);
            }
        }

        // Nested menus use the screen layer so their dialogs close back to the
        // correct parent rather than revealing the title underneath.
        private Transform DrawTitleSection(string title, string subtitle, Action back)
        {
            ClearScreen();
            var root = _screen.transform;
            TradeLabel(root,title,46,_white,.08f,.865f,.92f,.97f,true);
            if (!string.IsNullOrWhiteSpace(subtitle))
                TradeLabel(root,subtitle,24,_muted,.08f,.80f,.92f,.865f);
            SessionButton(root,"뒤로",_panel2,.08f,.045f,.24f,.13f,back,25);
            return root;
        }

        private void ShowNormalModeMenu()
        {
            _creatingIronman = false;
            var root = DrawTitleSection("일반","100년 구단 운영",ShowTitle);
            var latest = LatestSaveForResume();
            var card = RuntimeUI.Panel(root,"NormalResume",_panel,new Vector2(.08f,.47f),new Vector2(.92f,.76f),
                Vector2.zero,Vector2.zero);
            TradeLabel(card.transform,"최근 저장 기록",27,_white,.04f,.65f,.64f,.94f,true);
            var detail = TradeLabel(card.transform,latest == null ? "이어갈 저장 기록이 없습니다." :
                latest.ClubName+" · "+latest.OwnerName+" 구단주\n"+latest.GameDate.ToString("yyyy.MM.dd")+" · "+latest.Label+(latest.Backup?" 백업":""),
                25,_muted,.04f,.13f,.63f,.65f);
            detail.supportRichText=false;
            SessionButton(card.transform,"이어하기",_accent,.68f,.20f,.96f,.80f,()=>ResumeLatest(latest),31).interactable=latest!=null;

            SessionButton(root,"기존 구단 시작",_panel2,.08f,.25f,.35f,.40f,ShowExistingClubSelection,29);
            SessionButton(root,"새 구단 창단",_panel2,.365f,.25f,.635f,.40f,ShowClubCreation,29);
            SessionButton(root,"저장 슬롯",_panel2,.65f,.25f,.92f,.40f,()=>ShowSaveCenter(true),29);
        }

        private void ReturnFromClubSetup()
        {
            if (_creatingIronman) ShowIronmanModeMenu();
            else ShowNormalModeMenu();
        }

        private void ShowTitleOptions()
        {
            var root = DrawTitleSection("옵션","",ShowTitle);
            SessionButton(root,"음악 설정",_panel2,.22f,.63f,.78f,.75f,ShowBgmSettings,30);
            SessionButton(root,"게임 안내",_panel2,.22f,.48f,.78f,.60f,ShowAlphaGuide,30);
            SessionButton(root,"폰트 라이선스",_panel2,.22f,.33f,.78f,.45f,()=>ShowModal("폰트 라이선스 (OFL 1.1)",
                Resources.Load<TextAsset>("BaseballDynastyUI-LICENSE")?.text ?? "폰트 라이선스는 프로젝트 Assets/Resources에서 확인할 수 있습니다.","확인"),30);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            SessionButton(root,"개발자 도구",_panel2,.22f,.18f,.78f,.30f,ShowTitleDevTools,30);
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void ShowTitleDevTools()
        {
            var root = DrawTitleSection("개발자 도구","DEV 빌드 전용",ShowTitleOptions);
            SessionButton(root,"장기 진행 검증",_panel2,.22f,.58f,.78f,.73f,ShowDevLongRunSetup,30);
            SessionButton(root,"2구단 가상 실험",_panel2,.22f,.39f,.78f,.54f,ShowDevDuelSetup,30);
        }
#endif

        private void ShowAlphaGuide()
        {
            ShowModal("구단주 운영 안내",
                "1. 기존 10개 구단 중 하나를 선택하거나 새 구단을 창단한 뒤 난이도를 선택합니다.\n" +
                "2. 뉴스(N)에서 소식을, 홈(H)에서 경기·주요 일정·만료 계약을 확인합니다. 구단(C)에서 모기업 목표를 확인합니다.\n" +
                "3. 구단(C)·선수단(T)에서 경영을 결정하고, 검색(F)과 리그(L)에서 선수와 기록을 살펴봅니다. 감독이 경기를 맡습니다.\n" +
                "4. 일반진행은 경기별 중계, 빠른진행은 달력에서 선택한 날짜까지 이동합니다. 드래프트 중에는 지명을 마쳐야 합니다.\n" +
                "5. 일정 진행과 드래프트 후 자동 저장됩니다. 다른 운영 변경은 설정(O)에서 수동 저장하세요.\n" +
                "알파 버전은 개발 중인 밸런스를 포함합니다. 중요한 구단 기록은 수동 슬롯에 별도로 보관하세요.",
                "확인");
        }

        private void ShowClubCreation()
        {
            ClearScreen();
            _colorChoices.Clear();

            RuntimeUI.Label(_screen.transform, _creatingIronman?"철인 도전 · 구단 창단":"구단 생성", 52, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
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
            _clubInput.characterLimit = 20;
            _ownerInput.characterLimit = 20;
            _cityInput.characterLimit = 16;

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
                new Vector2(0.08f, 0.05f), new Vector2(0.19f, 0.11f), Vector2.zero, Vector2.zero, ReturnFromClubSetup);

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
                () => { _selectedClubColor = color; RefreshColorChoices(); });
            _colorChoices.Add(button);
            button.GetComponentInChildren<Text>().fontSize = 20;
        }

        private void RefreshColorChoices()
        {
            foreach (var button in _colorChoices)
                button.GetComponentInChildren<Text>().text =
                    button.GetComponent<Image>().color == _selectedClubColor ? "선택" : "";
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
            string name = _clubInput.text.Trim();
            if (StartingClubCatalog.All.Any(c => c.Index != 0 && c.Name == name))
            {
                ShowModal("구단명 중복", "이미 리그에 존재하는 이름입니다. 기존 구단 시작에서 해당 팀을 선택하거나 다른 구단명을 사용하세요.", "확인");
                return;
            }
            if(_creatingIronman){ConfirmIronmanStart(CreateClubConfirmed);return;}
            if (GameSaveStore.Inspect(0).Exists || GameSaveStore.Inspect(0, true).Exists)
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
            _session.Facilities.BaseStadiumCity = _session.HomeCity;
            _session.ClubColor = _selectedClubColor;
            BeginNewClubSession(false);
        }

        private GameSession _portraitWarmSession;
        private void ShowHome()
        {
            if (_session == null) _session = new GameSession();
            if(!ReferenceEquals(_portraitWarmSession,_session))
            {
                _portraitWarmSession=_session;
                foreach(var club in _session.League.Clubs.OrderBy(c=>c.Id==0?0:1))
                {
                    var kit=UniformCatalog.ForClub(_session,club.Id).Home;
                    foreach(var player in RosterManagement.Players(club.Roster))
                        BoZoPortraitService.Preload(AppearanceRules.Ensure(player),player.Age,kit);
                }
            }
            DrawDashboard();
        }

        private void ShowClubStatus()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var clock=System.Diagnostics.Stopwatch.StartNew();
#endif
            ClearScreen();
            if (_session == null)
                _session = new GameSession();

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            DrawMainNavigation(sidebar.transform, MainSection.Club, 0);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, _session.Calendar.CurrentDate.Year + " 시즌  ·  " + _session.Calendar.GetPhaseLabel(),
                26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceDate(top.transform, .42f, .65f);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceButtons(top.transform);

            var main = RuntimeUI.Panel(_screen.transform, "ClubStatusMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "구단 현황", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.26f, 0.97f), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(main.transform, "유니폼 디자인", _panel2, _white,
                new Vector2(.275f,.885f), new Vector2(.46f,.96f), Vector2.zero, Vector2.zero, () => ShowUniformCenter());
            RuntimeUI.Button(main.transform, "선수단 분위기", _panel2, _white,
                new Vector2(0.48f, 0.885f), new Vector2(0.70f, 0.96f), Vector2.zero, Vector2.zero, OpenClubhouseCenter);
            RuntimeUI.Button(main.transform, "구단 역사 / 10개 구단", _session.ClubColor, _white,
                new Vector2(0.72f, 0.885f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero,()=>OpenClubHistory(0));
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

            int capYear = ForeignPlayerMarket.ContractSeason(_session.Calendar.CurrentDate);
            float capPayroll = _session.Finance.GetDomesticCapPayroll(_session.Roster, capYear);
            var domesticBand = _session.Finance.GetDomesticCapBand(capYear);
            float capRate = capPayroll / domesticBand.UpperEok * 100f;

            AddInfoLine(rosterCard.transform, "1군 등록", _session.Roster.FirstTeam.Count + "명", 0.62f);
            AddInfoLine(rosterCard.transform, "2군 등록", _session.Roster.GetPlayers(RosterLevel.SecondTeam).Count + "명", 0.49f);
            AddInfoLine(rosterCard.transform, "국내 상위 40명 샐러리캡", FormatMoney(capPayroll), 0.36f);
            AddInfoLine(rosterCard.transform, "상한 기준 사용률", capRate.ToString("0.0") + "%", 0.23f);
            AddInfoLine(rosterCard.transform, capYear + " 하한 / 상한", FormatMoney(domesticBand.LowerEok) + " / " + FormatMoney(domesticBand.UpperEok), 0.10f);

            var ownerCard = RuntimeUI.Panel(main.transform, "OwnerSummary", _panel,
                new Vector2(0.63f, 0.39f), new Vector2(0.965f, 0.70f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(ownerCard.transform, "구단 정보", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.07f, 0.78f), new Vector2(0.93f, 0.94f), Vector2.zero, Vector2.zero);
            AddInfoLine(ownerCard.transform, "구단주", _session.OwnerName, 0.66f);
            AddInfoLine(ownerCard.transform, "단장", _session.Staff.GetRoleName(StaffRole.GeneralManager), 0.53f);
            AddInfoLine(ownerCard.transform, "감독", _session.Staff.GetRoleName(StaffRole.Manager), 0.40f);
            AddInfoLine(ownerCard.transform, "연고지", _session.HomeCity, 0.27f);
            AddInfoLine(ownerCard.transform, "모기업 지원 잔액", FormatMoney(_session.Board.Current?.RemainingSupportEok ?? _session.Finance.ParentCompanySupportLimitEok), 0.14f);

            var history=ClubHistorySummary.Build(_session.League,0);
            var legacy=ClubLegacyPlayers(0);
            var outlook=RuntimeUI.Panel(main.transform,"ClubHistorySummary",_panel,
                new Vector2(.035f,.08f),new Vector2(.965f,.34f),Vector2.zero,Vector2.zero);
            TradeLabel(outlook.transform,"구단 역사",27,_white,.04f,.73f,.60f,.93f,true);
            RuntimeUI.Button(outlook.transform,"전체 구단 역사 보기",_panel2,_white,new Vector2(.72f,.73f),new Vector2(.96f,.93f),
                Vector2.zero,Vector2.zero,()=>OpenClubHistory(0));
            TradeLabel(outlook.transform,"통산 "+history.Wins+"승 "+history.Losses+"패 "+history.Ties+"무 · 승률 "+(history.Wins+history.Losses==0?"-":BaseballRate(history.WinPct))+
                "     /     우승 "+history.Championships+"회 · 준우승 "+history.RunnersUp+"회",24,_white,.04f,.48f,.96f,.72f,true);
            string LegacyNames(int level)
            {
                var list=legacy.Where(x=>x.Level==level).ToList();
                return list.Count==0?"없음":string.Join(", ",list.Take(3).Select(x=>x.Player.Name))+(list.Count>3?" 외 "+(list.Count-3)+"명":"");
            }
            TradeLabel(outlook.transform,"레전드 · "+LegacyNames(2),22,_muted,.04f,.25f,.96f,.48f);
            TradeLabel(outlook.transform,"프랜차이즈 스타 · "+LegacyNames(1),22,_muted,.04f,.03f,.96f,.25f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[Interaction] club overview "+clock.ElapsedMilliseconds+" ms");
#endif
        }

        private int _financePeriod;
        private void ShowFinance()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();
            RecordTutorial(TutorialAction.Finance);

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            DrawMainNavigation(sidebar.transform, MainSection.Club, 2);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, _session.Calendar.CurrentDate.Year + " 시즌  ·  " + _session.Calendar.GetPhaseLabel(),
                26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceDate(top.transform, .42f, .65f);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceButtons(top.transform);

            var main = RuntimeUI.Panel(_screen.transform, "FinanceMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            var finance=_session.Finance;
            var now=_session.Calendar.CurrentDate.Date;
            TradeLabel(main.transform,"재무",38,_white,.035f,.89f,.24f,.97f,true);
            string[] menus={"예산 편성","모기업","사업 센터","결산 내역","리그 경제"};
            Action[] routes={OpenBudget,OpenOwnerBoard,OpenBusiness,OpenFinanceHistory,OpenLeagueEconomy};
            for(int i=0;i<menus.Length;i++)
            {
                float x=.27f+i*.14f;
                RuntimeUI.Button(main.transform,menus[i],_panel2,_white,new Vector2(x,.89f),new Vector2(x+.135f,.965f),
                    Vector2.zero,Vector2.zero,routes[i]);
            }

            var latest=finance.GetLatestReport();
            if(_financePeriod==2&&latest==null)_financePeriod=0;
            DateTime from=new DateTime(now.Year,1,1),through=now;
            if(_financePeriod==1)from=new DateTime(now.Year,now.Month,1);
            else if(_financePeriod==2)
            {
                from=new DateTime(latest.Year,latest.Month,1);
                through=from.AddMonths(1).AddDays(-1);
            }
            string[] periods={"올해 누계","이번 달","최근 결산월"};
            for(int i=0;i<periods.Length;i++)
            {
                int mode=i;float x=.035f+i*.166f;
                var btn=RuntimeUI.Button(main.transform,periods[i],_financePeriod==i?_session.ClubColor:_panel2,_white,
                    new Vector2(x,.802f),new Vector2(x+.157f,.875f),Vector2.zero,Vector2.zero,()=>{_financePeriod=mode;ShowFinance();});
                btn.interactable=i!=2||latest!=null;
            }
            var breakdown=finance.PeriodBreakdown(_session,from,through,_financePeriod!=2);
            string periodLabel=_financePeriod==0?now.Year+"년 1월 ~ "+now.ToString("MM.dd"):
                _financePeriod==1?now.ToString("yyyy년 M월")+" (현재까지)":latest.MonthLabel+" 결산";
            TradeLabel(main.transform,periodLabel+" · "+breakdown.SettledMonths+"개월 결산"+
                (breakdown.IncludesUnsettled?" + 미결산 발생":""),20,_muted,.545f,.802f,.965f,.875f);
            DrawFinanceSummaryStrip(main.transform,breakdown,.737f,.793f);
            DrawFinanceBreakdownList(main.transform,"수익 항목",breakdown.Revenue,breakdown.DirectIncome,true,.035f,.49f,.245f,.728f);
            DrawFinanceBreakdownList(main.transform,"지출 항목",breakdown.Expense,breakdown.DirectExpense,false,.505f,.965f,.245f,.728f);
            string note=breakdown.IncludesUnsettled?
                "미결산: 입장·상품·스폰서 및 경기·홍보비 발생액만 반영. 급여·중계권·유지비는 월말 정산. 별도 현금흐름은 영업손익 제외.":
                "확정 결산 기준 · 별도 현금 유입·지출은 영업손익에 포함하지 않습니다.";
            if(breakdown.IncompleteReceiptHistory)note+="\n이전 저장의 원장 시작 전 FA 보상금·직접 거래 일부는 미집계될 수 있습니다.";
            var noteLabel=TradeLabel(main.transform,note,18,_muted,.035f,.177f,.965f,.238f);
            noteLabel.resizeTextForBestFit=true;noteLabel.resizeTextMinSize=14;noteLabel.resizeTextMaxSize=18;

            var capCard = RuntimeUI.Panel(main.transform, "CapSummary", _panel,
                new Vector2(0.035f, 0.025f), new Vector2(0.965f, 0.169f), Vector2.zero, Vector2.zero);
            int capYear = ForeignPlayerMarket.ContractSeason(_session.Calendar.CurrentDate);
            var capSummary = _session.Finance.GetDomesticCapSummary(_session.Roster, capYear);
            float capPayroll = capSummary.TotalEok;
            float capMax = _session.Finance.GetDomesticCapPayroll(_session.Roster, capYear, true);
            var domesticBand = _session.Finance.GetDomesticCapBand(capYear);
            var roster = _session.Roster;
            int upper = roster.DomesticCapPenaltySeason == capYear - 1 ? roster.DomesticCapUpperStreak + 1 : 1;
            int lower = roster.DomesticCapPenaltySeason == capYear - 1 ? roster.DomesticCapLowerStreak + 1 : 1;
            float projectedFine = domesticBand.Penalty(capPayroll, upper, lower);
            RuntimeUI.Label(capCard.transform, "국내 샐러리캡", 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.58f), new Vector2(0.25f, 0.90f), Vector2.zero, Vector2.zero);
            var exemptionLabel = capSummary.ExemptName == null ? "예외 선수 없음" :
                "예외 선수 " + capSummary.ExemptName + " · " + FormatMoney(capSummary.ExemptEok) + " 제외" + (capSummary.Manual ? " (지정)" : " (자동)");
            var capLabel=RuntimeUI.Label(capCard.transform,
                capYear+"년 국내 상위 40명 " + FormatMoney(capPayroll) + " / 하한 " + FormatMoney(domesticBand.LowerEok) +
                " · 상한 " + FormatMoney(domesticBand.UpperEok) + " · 리그 기준 평균 " + FormatMoney(domesticBand.AverageEok) +
                "\n옵션 전액 지급 시 " + FormatMoney(capMax) + " · 예상 제재금 " + FormatMoney(projectedFine) +
                " (옵션 전액 시 " + FormatMoney(domesticBand.Penalty(capMax, upper, lower)) + ")" +
                "\n" + exemptionLabel+" · 외국인·신인 제외" +
                (roster.DomesticCapPenaltySeason > 0 ? " · 최근 제재금 " + FormatMoney(roster.DomesticCapPenaltyEok) : ""),
                21, projectedFine>0f?new Color(1f,.60f,.48f):_muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.28f, 0.08f), new Vector2(0.96f, 0.93f), Vector2.zero, Vector2.zero);
            capLabel.resizeTextForBestFit=true;capLabel.resizeTextMinSize=16;capLabel.resizeTextMaxSize=21;
            RuntimeUI.Button(capCard.transform, "예외 선수 지정", _panel2, _white,
                new Vector2(.035f,.12f), new Vector2(.25f,.54f), Vector2.zero, Vector2.zero,
                () => ShowFranchiseCapSelection(capYear));
        }

        private void ShowFranchiseCapSelection(int year)
        {
            var roster = _session.Roster;
            var candidates = FinanceData.FranchiseCapCandidates(roster, year);
            var result = _session.Finance.GetDomesticCapSummary(roster, year);
            var dialog = RosterDialog("FranchiseCap", .12f, .07f);
            TradeLabel(dialog.transform, year + "년 프랜차이즈 예외 선수", 36, _white, .035f,.89f,.965f,.98f,true);
            TradeLabel(dialog.transform, "동일 구단 등록 7시즌 이상 · 1명 · 연봉·연평균 계약금·실지급 옵션의 50% 제외", 21,_muted,.035f,.82f,.965f,.89f);
            TradeLabel(dialog.transform, "상위 40명 보수 " + FormatMoney(result.GrossEok) + " → " + FormatMoney(result.TotalEok) +
                "  /  " + (result.ExemptName ?? "지정 가능 선수 없음") + " · 제외 " + FormatMoney(result.ExemptEok),
                23, _white, .035f,.74f,.965f,.82f,true);
            var content = RuntimeUI.ScrollArea(dialog.transform,"FranchiseCapRows",new Vector2(.035f,.14f),new Vector2(.965f,.73f),
                Vector2.zero,Vector2.zero,Mathf.Max(420f,candidates.Count*56f));
            for (int i=0;i<candidates.Count;i++)
            {
                var p=candidates[i];
                var row=LeagueRow(content,i,result.ExemptPlayer==p,()=>ChooseFranchiseCap(p,year));
                LeagueColumns(row.transform,new[]{DisplayPlayerName(p),p.PrimaryPosition,
                    FinanceData.FranchiseRegisteredSeasons(p,roster.FranchiseCapClubId,year,true)+"시즌",
                    "보수 "+FormatMoney(FinanceData.DomesticCapAmount(p,year)),
                    p == result.ExemptPlayer ? "적용 중" : "지정"},new[]{0f,.25f,.36f,.53f,.80f,1f});
            }
            if(candidates.Count==0) TradeLabel(content,"등록 7시즌 이상인 계약 선수가 없습니다.",23,_muted,.02f,.82f,.98f,.98f);
            // The year-end ledger cannot be retroactively changed.
            RuntimeUI.Button(dialog.transform,"자동 지정",_session.ClubColor,_white,new Vector2(.035f,.025f),new Vector2(.29f,.105f),
                Vector2.zero,Vector2.zero,()=>ChooseFranchiseCap(null,year));
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.72f,.025f),new Vector2(.965f,.105f),
                Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ChooseFranchiseCap(PlayerData player,int year)
        {
            var roster=_session.Roster;
            if(roster.DomesticCapSettledSeason==year) return;
            if(player!=null&&!FinanceData.FranchiseCapCandidates(roster,year).Contains(player)) return;
            roster.FranchiseCapChoiceSeason=year; roster.FranchiseCapChoice=player;
            QueueRecruitmentAutoSave();
            CloseModal(); ShowFinance(); ShowFranchiseCapSelection(year);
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
            RecordTutorial(TutorialAction.Market);

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            DrawMainNavigation(sidebar.transform, MainSection.Roster, 4);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "이적시장", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceDate(top.transform, .42f, .65f);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceButtons(top.transform);

            var main = RuntimeUI.Panel(_screen.transform, "TransferMarketMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "선수 영입 시장", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.87f), new Vector2(0.40f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(main.transform, "트라이아웃, 외국인 계약, 트레이드, FA 및 신인 드래프트 시장을 이용할 수 있습니다.",
                21, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.81f), new Vector2(0.85f, 0.87f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(main.transform,"해외 진출 · 포스팅 ("+_session.Overseas.OwnPending+")",_session.ClubColor,_white,
                new Vector2(.41f,.885f),new Vector2(.715f,.96f),Vector2.zero,Vector2.zero,OpenOverseasCenter);
            RuntimeUI.Button(main.transform, "스카우팅 · 전력분석", _panel2, _white,
                new Vector2(0.72f, 0.885f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, OpenScoutingCenter);
            var scout = _session.Staff.GetByRole(StaffRole.ScoutingDirector);
            string scoutLabel = scout == null ? "스카우트팀장 공석" : scout.Name + "  평가 " + scout.GetGrade(scout.PlayerEvaluation);
            AddMetricCard(main.transform, "스카우팅 책임자", scoutLabel, "평가 오차에 반영", 0.035f, 0.70f, 0.29f, 0.80f);
            AddMetricCard(main.transform, "2군 인원", _session.Roster.GetPlayers(RosterLevel.SecondTeam).Count + "명", "계약 선수는 2군 합류", 0.31f, 0.70f, 0.50f, 0.80f);
            AddMetricCard(main.transform, "트라이아웃 후보", _session.Tryouts.Candidates.Count + "명", "저비용·고위험 시장", 0.52f, 0.70f, 0.72f, 0.80f);
            AddMetricCard(main.transform, "보유 현금", FormatMoney(_session.Finance.CashEok), "관찰·계약 재원", 0.74f, 0.70f, 0.965f, 0.80f);

            AddMarketCard(main.transform, "트라이아웃", "미지명·방출·독립리그·군 전역·해외복귀 선수",
                "평가가 불확실하지만 낮은 비용으로 뎁스를 보강하거나 숨은 자원을 찾을 수 있습니다.",
                0.035f, 0.40f, ShowTryoutMarket, true);
            AddMarketCard(main.transform, "외국인 선수", "일반 3명 + 아시아쿼터 1명",
                "일반 외국인은 투수 최대 2명. 고액 즉시전력 시장입니다.",
                0.355f, 0.40f, ShowForeignPlayerMarket, true);
            AddMarketCard(main.transform, "트레이드", "9개 상대 구단과 선수 교환", "단장 협상과 구단별 전력 보강 목표를 반영합니다.", 0.675f, 0.40f, OpenTradeMarket, true);

            AddMarketCard(main.transform, "FA 시장", "보상 등급과 장기계약 협상", "FA 계약 기간: 12월 1일~다음 해 3월 24일", 0.035f, 0.13f, OpenFAMarket, true);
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

            DrawMainNavigation(sidebar.transform, MainSection.Roster, 4);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "트라이아웃 시장", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceDate(top.transform, .42f, .65f);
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
                new Vector2(0, yTop - 58f), new Vector2(0, yTop), () => ShowPlayerDetail(candidate.Player, () => RefreshPagePreservingScroll(ShowTryoutMarket)));

            var blank = row.GetComponentInChildren<Text>();
            if (blank != null)
                blank.text = "";

            RuntimeUI.Label(row.transform, DisplayPlayerName(candidate.Player), 20, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.02f, 0), new Vector2(0.18f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Source, 17, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.19f, 0), new Vector2(0.35f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Player.PrimaryPosition, 18, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.36f, 0), new Vector2(0.43f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Player.Age.ToString(), 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.44f, 0), new Vector2(0.51f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, FormatMoney(candidate.AskingSalaryEok), 18, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.52f, 0), new Vector2(0.63f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, _session.Tryouts.GetVisibleSummary(_session.Scouting.TryoutEvaluation(candidate), scoutEval), 17,
                new Color(0.70f, 0.78f, 0.90f), TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.65f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);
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
            if(_session.IsIronman)AutoSaveReport();
            ShowTryoutMarket();
            ShowModal("새 트라이아웃 개최",
                "새로운 참가자 명단이 생성되었습니다.\n기존 일반 참가자는 교체되며 실제 미지명·미계약 신인과 구단 방출 선수는 유지됩니다.\n비용: 0.3억",
                "확인");
        }

        private void SignTryoutCandidate(TryoutCandidate candidate, Action<string> onFailure = null, Action refreshAfterContract = null)
        {
            string error = PlayerRecruitment.SignTryout(_session, candidate, out var contract);
            if (error != null) { if(onFailure!=null)onFailure(error);else ShowModal("계약 불가", error, "확인"); return; }
            string saved = QueueRecruitmentAutoSave();
            RefreshPagePreservingScroll(refreshAfterContract ?? (Action)ShowTryoutMarket);
            if (!TryShowJoiningCeremony(new[] { candidate.Player }, saved))
                ShowModal("트라이아웃 계약 완료", candidate.Player.Name + "과 1년 계약했습니다." +
                    "\n연봉: " + FormatMoney(contract.SalaryEok) + "\n계약금: " + FormatMoney(contract.SigningBonusEok) + saved, "확인");
        }

        private void ShowForeignPlayerMarket()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();
            RecordTutorial(TutorialAction.Foreign);

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            DrawMainNavigation(sidebar.transform, MainSection.Roster, 4);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            RuntimeUI.Label(top.transform, "외국인 선수 시장", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceDate(top.transform, .42f, .65f);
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
                "일반 3명 · 신규 $1,000,000 / 아시아 1명 · 신규 $200,000 / 관찰 0.3억",
                20, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.82f), new Vector2(0.70f, 0.88f), Vector2.zero, Vector2.zero);

            RuntimeUI.Button(main.transform, "해외 파견", _panel2, _white, new Vector2(.49f,.88f),new Vector2(.71f,.96f),Vector2.zero,Vector2.zero,OpenOverseasScouting);
            RuntimeUI.Button(main.transform, "후보 풀 갱신  ·  0.8억~", _panel2, _white,
                new Vector2(0.73f, 0.86f), new Vector2(0.965f, 0.94f), Vector2.zero, Vector2.zero, RefreshForeignMarket);

            int capYear = ForeignPlayerMarket.ContractSeason(_session.Calendar.CurrentDate);
            var roster = _session.Roster;
            int regularUsed = ForeignPlayerMarket.UsedUsd(roster, capYear, false);
            int regularLimit = ForeignPlayerMarket.LimitUsd(roster, capYear, false);
            int asianUsed = ForeignPlayerMarket.UsedUsd(roster, capYear, true);
            int asianLimit = ForeignPlayerMarket.LimitUsd(roster, capYear, true);
            AddMetricCard(main.transform, capYear + " 일반 외국인 샐러리캡",
                FormatUsd(regularUsed) + " / " + FormatUsd(regularLimit),
                "잔여 " + FormatUsd(Math.Max(0, regularLimit - regularUsed)) +
                (regularUsed > regularLimit ? " · 초과 " + FormatUsd(regularUsed - regularLimit) : ""),
                0.035f, 0.715f, 0.49f, 0.81f);
            AddMetricCard(main.transform, capYear + " 아시아쿼터 계약 한도",
                FormatUsd(asianUsed) + " / " + FormatUsd(asianLimit),
                "잔여 " + FormatUsd(Math.Max(0, asianLimit - asianUsed)),
                0.51f, 0.715f, 0.965f, 0.81f);

            var regularSlots = RosterManagement.Players(roster).Where(p => p.IsForeignPlayer && !p.IsAsianQuota).ToList();
            var asianSlots = RosterManagement.Players(roster).Where(p => p.IsForeignPlayer && p.IsAsianQuota).ToList();
            for (int slot = 0; slot < 4; slot++)
            {
                float x = 0.035f + slot * 0.235f;
                var p = slot < 3 ? (slot < regularSlots.Count ? regularSlots[slot] : null) : asianSlots.FirstOrDefault();
                bool pending = p != null && p.RenewalPendingSeason == capYear;
                var slotPanel = RuntimeUI.Button(main.transform, "", _panel, _white,
                    new Vector2(x, 0.595f), new Vector2(x + 0.225f, 0.705f), Vector2.zero, Vector2.zero,
                    () => { if (pending) ShowPlayerRenewal(p, returnToList: CloseModal); else if (p != null) ShowPlayerDetail(p); });
                slotPanel.name = "ForeignSlot" + slot;
                slotPanel.interactable = p != null;
                TradeLabel(slotPanel.transform, slot < 3 ? "일반 외국인 " + (slot + 1) : "아시아쿼터", 17, _muted, 0.04f, 0.68f, 0.96f, 0.98f);
                TradeLabel(slotPanel.transform, p == null ? "빈 슬롯" : DisplayPlayerName(p) + " · " + p.PrimaryPosition, 20, p == null ? _muted : _white, 0.04f, 0.31f, 0.96f, 0.69f, true);
                TradeLabel(slotPanel.transform, p == null ? "영입 가능" : pending ? "미계약 · 재계약/포기 ▶" : FormatUsd(ForeignPlayerMarket.ContractUsd(p, capYear)) + " · 1년", 16, pending ? _green : _muted, 0.04f, 0.04f, 0.96f, 0.32f);
            }

            var header = RuntimeUI.Panel(main.transform, "ForeignHeader", _panel2,
                new Vector2(0.035f, 0.53f), new Vector2(0.965f, 0.585f), Vector2.zero, Vector2.zero);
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
                new Vector2(0.035f, 0.06f), new Vector2(0.965f, 0.52f), Vector2.zero, Vector2.zero, contentHeight);

            for (int i = 0; i < _session.ForeignMarket.Candidates.Count; i++)
                AddForeignCandidateRow(content, _session.ForeignMarket.Candidates[i], i, scoutEval);
        }

        private void AddForeignCandidateRow(RectTransform content, ForeignPlayerCandidate candidate, int index, int scoutEval)
        {
            float yTop = -index * 64f;
            Color rowColor = index % 2 == 0 ? _panel : new Color(0.055f, 0.070f, 0.100f, 1f);

            var row = RuntimeUI.Button(content, "", rowColor, _white,
                new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, yTop - 58f), new Vector2(0, yTop), () => ShowPlayerDetail(candidate.Player, () => RefreshPagePreservingScroll(ShowForeignPlayerMarket)));

            var blank = row.GetComponentInChildren<Text>();
            if (blank != null)
                blank.text = "";

            RuntimeUI.Label(row.transform, candidate.QuotaLabel, 17,
                candidate.IsAsianQuota ? new Color(0.54f, 0.82f, 0.62f) : new Color(0.48f, 0.68f, 1f),
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.01f, 0), new Vector2(0.11f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, DisplayPlayerName(candidate.Player), 20, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.12f, 0), new Vector2(0.27f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Player.Nationality + " / " + candidate.SourceLeague, 16, _muted,
                TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.28f, 0), new Vector2(0.47f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, candidate.Player.PrimaryPosition, 18, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.48f, 0), new Vector2(0.55f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, FormatUsd(candidate.AskingTotalUsd), 17, _muted, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.56f, 0), new Vector2(0.66f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(row.transform, _session.ForeignMarket.GetVisibleSummary(_session.Scouting.ForeignEvaluation(candidate), scoutEval), 16,
                new Color(0.70f, 0.78f, 0.90f), TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.68f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero);
        }

        private void RefreshForeignMarket()
        {
            if (_session == null) return;
            var root = RosterDialog("ForeignRefreshConditions", .19f, .15f).transform;
            TradeLabel(root, "외국인 후보 풀 갱신", 36, _white, .05f, .89f, .95f, .98f, true);
            TradeLabel(root, "원하는 후보 유형을 선택하세요. 같은 분류에서 둘 다 선택하거나 해제하면 전체를 검색합니다.",
                21, _muted, .05f, .80f, .95f, .89f);
            TradeLabel(root, "계약 구분", 25, _white, .05f, .72f, .95f, .80f, true);
            TradeLabel(root, "선수 유형", 25, _white, .05f, .54f, .95f, .62f, true);

            const string preferenceKey = "BaseballDynasty.ForeignRefreshConditions";
            var selection = (ForeignSearchConditions)(PlayerPrefs.GetInt(preferenceKey,0) & 15);
            var flags = new[] { ForeignSearchConditions.Asian, ForeignSearchConditions.Regular,
                ForeignSearchConditions.Batter, ForeignSearchConditions.Pitcher };
            string[] labels = { "아시아쿼터", "일반 외국인", "타자", "투수" };
            var buttons = new Button[flags.Length];
            var preview = TradeLabel(root, "", 24, _white, .05f, .34f, .95f, .43f, true);
            var costLabel = TradeLabel(root, "", 22, _muted, .05f, .25f, .95f, .34f);
            TradeLabel(root, "기존 후보는 새 명단으로 교체됩니다. 이후 정기 시장 보충에는 다른 유형도 추가될 수 있습니다.",
                18, _muted, .05f, .175f, .95f, .25f);
            var notice = TradeLabel(root, "", 19, _white, .05f, .10f, .95f, .175f);
            Button confirm = null;

            void UpdateOptions()
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    bool selected = (selection & flags[i]) != ForeignSearchConditions.None;
                    buttons[i].GetComponentInChildren<Text>().text = (selected ? "☑ " : "☐ ") + labels[i];
                    buttons[i].GetComponent<Image>().color = selected ? _accent : _panel2;
                }
                float cost = ForeignPlayerMarket.RefreshCost(selection), cash = _session.Finance.CashEok;
                preview.text = ForeignPlayerMarket.RefreshConditionLabel(selection) + " · 신규 " + ForeignPlayerMarket.RefreshCandidateCount + "명";
                costLabel.text = "기본 " + FormatMoney(ForeignPlayerMarket.RefreshBaseCostEok) +
                    " + 조건 " + FormatMoney(cost - ForeignPlayerMarket.RefreshBaseCostEok) +
                    " = " + FormatMoney(cost) + "  /  보유 " + FormatMoney(cash);
                bool affordable = !float.IsNaN(cash) && !float.IsInfinity(cash) && cash + .0001f >= cost;
                notice.text = affordable ? "" : "갱신 비용이 부족합니다.";
                confirm.interactable = affordable;
                confirm.GetComponentInChildren<Text>().text = "갱신 · " + FormatMoney(cost);
            }

            for (int i = 0; i < flags.Length; i++)
            {
                var flag = flags[i];
                float x = i % 2 == 0 ? .05f : .51f, y = i < 2 ? .63f : .45f;
                buttons[i] = RuntimeUI.Button(root, labels[i], _panel2, _white,
                    new Vector2(x, y), new Vector2(x + .44f, y + .085f), Vector2.zero, Vector2.zero,
                    () => { selection ^= flag; UpdateOptions(); });
                buttons[i].GetComponentInChildren<Text>().fontSize = 26;
            }
            ProgressButton(root, "취소", _panel2, .05f, .025f, .34f, .10f, CloseModal, 24);
            confirm = ProgressButton(root, "", _accent, .36f, .025f, .95f, .10f, () =>
            {
                float cost = ForeignPlayerMarket.RefreshCost(selection);
                string error = _session.ForeignMarket.RefreshPaid(_session, selection, out int found);
                if (error != null) { notice.text = error; return; }
                try { PlayerPrefs.SetInt(preferenceKey,(int)selection);PlayerPrefs.Save(); }
                catch (Exception ex) { Debug.LogWarning("외국인 검색 조건 저장 실패: "+ex.Message); }
                string saved = QueueRecruitmentAutoSave(false);
                ShowForeignPlayerMarket();
                ShowModal("해외 후보 풀 갱신",
                    ForeignPlayerMarket.RefreshConditionLabel(selection) + " · 신규 후보 " + found +
                    "명\n지출: " + FormatMoney(cost) + saved, "확인");
            }, 24);
            UpdateOptions();
        }

        private void SignForeignCandidate(ForeignPlayerCandidate candidate, Action<string> onFailure = null, Action refreshAfterContract = null)
        {
            string error = PlayerRecruitment.SignForeign(_session, candidate, out var contract);
            if (error != null) { if(onFailure!=null)onFailure(error);else ShowModal("계약 불가", error, "확인"); return; }
            string saved = QueueRecruitmentAutoSave();
            RefreshPagePreservingScroll(refreshAfterContract ?? (Action)ShowForeignPlayerMarket);
            if (!TryShowJoiningCeremony(new[] { candidate.Player }, saved))
                ShowModal("외국인 선수 계약 완료", candidate.Player.Name + "과 1년 계약했습니다." +
                    "\n구분: " + candidate.QuotaLabel + "\n총액: " + FormatUsd(contract.TotalUsd) +
                    "\n연봉: " + FormatMoney(contract.SalaryEok) + "\n계약금: " + FormatMoney(contract.SigningBonusEok) + saved, "확인");
        }

        private void ShowFrontOffice()
        {
            ClearScreen();
            if (_session == null)
                _session = new GameSession();
            if (_session.Staff.Members.Count == 0) RecordTutorial(TutorialAction.StaffDetail);

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            DrawMainNavigation(sidebar.transform, MainSection.Club, 1);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, _session.Calendar.CurrentDate.Year + " 시즌  ·  " + _session.Calendar.GetPhaseLabel(),
                26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceDate(top.transform, .42f, .65f);
            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceButtons(top.transform);

            var main = RuntimeUI.Panel(_screen.transform, "FrontOfficeMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "프런트 / 직원", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.32f, 0.97f), Vector2.zero, Vector2.zero);
            RuntimeUI.Button(main.transform, "스카우팅 · 전력분석", _panel2, _white,
                new Vector2(.33f,.885f),new Vector2(.54f,.96f),Vector2.zero,Vector2.zero,OpenScoutingCenter);
            RuntimeUI.Button(main.transform, "감독 전술 / 운용", _panel2, _white,
                new Vector2(.55f,.885f),new Vector2(.745f,.96f),Vector2.zero,Vector2.zero,OpenManagerCenter);
            RuntimeUI.Button(main.transform, "감독과 상담하기", _session.ClubColor, _white,
                new Vector2(.755f,.885f),new Vector2(.965f,.96f),Vector2.zero,Vector2.zero,OpenManagerConsultation);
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
            _session.Staff.SyncRetiredCandidates(_session.Career, _session.Calendar.CurrentDate);

            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);

            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);

            DrawMainNavigation(sidebar.transform, MainSection.Club, 1);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, "인사 시장  ·  후보 검색", 26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.42f, 1), Vector2.zero, Vector2.zero);
            DrawAdvanceDate(top.transform, .42f, .65f);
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
            AddMetricCard(main.transform, "후보 수", _session.Staff.Candidates.Count + "명", "은퇴 선수 출신 " + _session.Staff.Candidates.Count(c => c.FormerPlayer != null) + "명", 0.32f, 0.715f, 0.52f, 0.81f);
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
            RuntimeUI.Label(row.transform, candidate.Name + (candidate.FormerPlayer != null ? "\n은퇴 선수" : ""), candidate.FormerPlayer != null ? 17 : 20, candidate.FormerPlayer != null ? new Color(.54f,.82f,.62f) : _white, TextAnchor.MiddleLeft, FontStyle.Bold,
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
            if(_session.IsIronman)AutoSaveReport();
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
            body = StaffCareerText(candidate) + body;

            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);

            var dialog = RuntimeUI.Panel(_modalLayer.transform, "CandidateDialog", new Color(0.075f, 0.093f, 0.13f, 1f),
                new Vector2(0.18f, 0.08f), new Vector2(0.82f, 0.92f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(dialog.transform, candidate.Name + "  ·  " + candidate.RoleLabel, 36, _white,
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.06f, 0.85f), new Vector2(0.94f, 0.96f), Vector2.zero, Vector2.zero);
            DrawStaffProfile(dialog.transform, candidate, body);

            RuntimeUI.Button(dialog.transform, "계약 제안", _session.ClubColor, Color.white,
                new Vector2(0.54f, 0.045f), new Vector2(0.74f, 0.13f), Vector2.zero, Vector2.zero,
                () => HireStaffCandidate(candidate));
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.76f, 0.045f), new Vector2(0.94f, 0.13f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void HireStaffCandidate(StaffMember candidate)
        {
            if (!_session.Staff.Candidates.Contains(candidate) ||
                (candidate.FormerPlayer != null && _session.Staff.Members.Any(m => m.FormerPlayer == candidate.FormerPlayer)))
            {
                ShowModal("계약 실패", "이미 고용되었거나 채용 시장에서 제외된 후보입니다.", "확인");
                return;
            }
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
            if(_session.IsIronman)AutoSaveReport();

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
            RuntimeUI.Label(row.transform, staff.Name + (staff.FormerPlayer != null ? "\n은퇴 선수 출신" : ""), staff.FormerPlayer != null ? 17 : 20, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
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

        private string StaffCareerText(StaffMember staff)
        {
            if (staff.FormerPlayer == null) return "";
            var player = staff.FormerPlayer;
            var retired = _session.Career.Retirement(player);
            var career = CareerData.Totals(_session.League, player);
            return "[선수 출신] " + player.PrimaryPosition +
                (retired == null ? "" : " · " + retired.Date.Year + "년 은퇴 / 마지막 구단 " + CareerClub(retired.LastClubId)) +
                "\n통산 " + (career.Played ? career.Brief : "1군 기록 없음") + "\n\n";
        }

        private void DrawStaffProfile(Transform parent, StaffMember staff, string body)
        {
            if (staff.FormerPlayer == null)
            {
                RuntimeUI.Label(parent, body, 22, _muted, TextAnchor.UpperLeft, FontStyle.Normal,
                    new Vector2(.05f,.17f), new Vector2(.95f,.84f), Vector2.zero,Vector2.zero);
                return;
            }
            var retired = _session.Career.Retirement(staff.FormerPlayer);
            var snapshot = retired?.LastAppearance;
            var face = snapshot != null && snapshot.IsValid() ? snapshot.Face : AppearanceRules.Ensure(staff.FormerPlayer);
            DrawPlayerPortrait(parent, face, staff.Age, null, 0, .05f,.40f,.30f,.84f);
            var report = RuntimeUI.ScrollArea(parent,"FormerPlayerStaffReport",new Vector2(.33f,.17f),new Vector2(.95f,.84f),
                Vector2.zero,Vector2.zero,Mathf.Max(580f,body.Split('\n').Sum(line=>Mathf.Max(1,Mathf.CeilToInt(line.Length/38f)))*30f));
            RuntimeUI.Label(report,body,21,_muted,TextAnchor.UpperLeft,FontStyle.Normal,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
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

            ShowStaffActionModal(staff, StaffCareerText(staff) + body);
            RecordTutorial(TutorialAction.StaffDetail);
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
            DrawStaffProfile(dialog.transform, staff, body);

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
            if(_session.IsIronman)AutoSaveReport();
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
            if (_rosterLevel != level) ResetRosterBatchSelection();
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

            DrawMainNavigation(sidebar.transform, MainSection.Roster, _rosterLevel == RosterLevel.FirstTeam ? 0 : 1);

            var top = RuntimeUI.Panel(_screen.transform, "TopBar", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);

            RuntimeUI.Label(top.transform, _session.Calendar.CurrentDate.Year + " 시즌  ·  " + _session.Calendar.GetPhaseLabel(),
                26, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);

            DrawAdvanceDate(top.transform, .42f, .65f);

            RuntimeUI.Label(top.transform, "현금  " + FormatMoney(_session.Finance.CashEok), 22, _white,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.65f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero);

            DrawAdvanceButtons(top.transform);

            var main = RuntimeUI.Panel(_screen.transform, "RosterMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            RuntimeUI.Label(main.transform, "선수단", 42, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.035f, 0.88f), new Vector2(0.19f, 0.97f), Vector2.zero, Vector2.zero);
            var view=RuntimeUI.Button(main.transform,_rosterThoughtView?"기량 보기":"생각 보기",
                _rosterThoughtView?_session.ClubColor:_panel2,_white,new Vector2(.195f,.89f),new Vector2(.30f,.96f),
                Vector2.zero,Vector2.zero,()=>{_rosterThoughtView=!_rosterThoughtView;ShowRoster();});
            var viewText=view.GetComponentInChildren<Text>();
            viewText.resizeTextForBestFit=true;viewText.resizeTextMinSize=15;viewText.resizeTextMaxSize=23;

            var rosterPlayers = _session.Roster.GetRosterDisplayPlayers(_rosterLevel);
            var players = _rosterThoughtView?rosterPlayers.ToList():SortedRoster(rosterPlayers);
            PrepareRosterBatchRows(players,true);
            DrawRosterBatchToolbar(main.transform);
            int registered = _session.Roster.GetPlayers(_rosterLevel).Count;
            int pendingRenewals = _session.Roster.UnsignedRenewals().Count;
            if (!RosterManagement.Players(_session.Roster).Any()) RecordTutorial(TutorialAction.PotentialSort | TutorialAction.PlayerDetail | TutorialAction.RecentGames | TutorialAction.Career);
            string rosterName = _rosterLevel == RosterLevel.FirstTeam ? "1군" : "2군";

            string rosterSummary = rosterName + " " + registered + "명 · 국내 " + RosterManagement.DomesticCount(_session.Roster) + "/68" +
                (pendingRenewals > 0 ? " · 재계약 대기 " + pendingRenewals + "명 (2군 목록)" :
                    _rosterThoughtView?" · 선수 선택 시 생각과 원인 확인":" · 열 제목 클릭 정렬 · 별점은 추정");
            int unsignedCount = RosterManagement.Players(_session.Roster).Count(p => !p.Retired && p.ContractYears <= 0);
            bool showRelease = _rosterLevel == RosterLevel.SecondTeam && unsignedCount > 0;
            if (showRelease) rosterSummary=rosterName+" "+registered+"명 · 국내 "+RosterManagement.DomesticCount(_session.Roster)+"/68 · 미계약 "+unsignedCount+"명";
            var rosterSummaryText=RuntimeUI.Label(main.transform, rosterSummary,
                21, _muted, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.035f, 0.82f), new Vector2(showRelease ? .375f : .53f, 0.88f), Vector2.zero, Vector2.zero);
            if (showRelease)
            {
                rosterSummaryText.resizeTextForBestFit=true;rosterSummaryText.resizeTextMinSize=15;rosterSummaryText.resizeTextMaxSize=21;
                var release=RuntimeUI.Button(main.transform,"미계약 일괄 방출",new Color(.45f,.12f,.15f),_white,
                    new Vector2(.385f,.82f),new Vector2(.52f,.88f),Vector2.zero,Vector2.zero,()=>ShowUnsignedReleasePreview(CloseModal));
                var releaseText=release.GetComponentInChildren<Text>();
                releaseText.resizeTextForBestFit=true;releaseText.resizeTextMinSize=14;releaseText.resizeTextMaxSize=21;
            }
            RuntimeUI.Button(main.transform, "병역 관리 (" + RosterManagement.Players(_session.Roster).Count(MilitaryRules.CanDecide) + ")", _panel2, _white,
                new Vector2(.53f,.82f), new Vector2(.71f,.88f), Vector2.zero, Vector2.zero, ShowMilitaryCenter);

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
                    new Vector2(0.72f, 0.82f), new Vector2(0.955f, 0.855f), Vector2.zero, Vector2.zero, OpenFutures);
            var header = RuntimeUI.Panel(main.transform, "RosterHeader", _panel2,
                new Vector2(0.035f, 0.755f), new Vector2(0.965f, 0.815f), Vector2.zero, Vector2.zero);

            if(_rosterThoughtView)
            {
                DrawRosterThoughtTable(main.transform,header.transform,players);
                return;
            }
            string[] columns = { "#", "선수", "POS", "나이", "투타", "연봉", "종합", "잠재", "경기", "인기도" };
            float[] bounds = RosterBatchBounds(new[] { 0f, .045f, .195f, .26f, .325f, .395f, .50f, .65f, .80f, .88f, 1f });
            DrawRosterBatchHeader(header.transform);
            SortColumns(header.transform, columns, bounds, _rosterSort, _rosterDescending, index =>
            {
                ChangeSort(ref _rosterSort, ref _rosterDescending, index, index >= 5);
                ShowRoster();
                if (index == 7) RecordTutorial(TutorialAction.PotentialSort);
            });
            float contentHeight = Mathf.Max(500f, players.Count * 62f);
            var content = RuntimeUI.ScrollArea(main.transform, "RosterScroll",
                new Vector2(0.035f, 0.125f), new Vector2(0.965f, 0.745f), Vector2.zero, Vector2.zero, contentHeight);

            for (int i = 0; i < players.Count; i++)
                AddRosterRow(content, players[i], i,bounds);
        }

        private void AddRosterRow(RectTransform content, PlayerData player, int index,float[] bounds)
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

            DrawRosterBatchCheckbox(row.transform,player);
            bool unsigned = player.ContractYears <= 0 && player.RenewalPendingSeason > 0;
            LeagueColumns(row.transform, new[] { player.JerseyNumber.ToString(), (unsigned ? "[미계약] " : MilitaryRules.IsServing(player) ? "[군] " : player.MilitaryState == MilitaryDuty.Notice ? "[입영] " : injury == null ? "" : "[부상] ") + DisplayPlayerName(player),
                player.PrimaryPosition, player.Age.ToString(), player.HandednessLabel, unsigned ? "미계약" : player.SalaryLabel, "", "", RosterGames(player).ToString(), PlayerPopularity.Score(player).ToString("0.0") }, bounds);
            var rating = ScoutingStars.Get(_session, player);
            DrawScoutStars(row.transform, rating.Current, bounds[6]+.005f, .14f, bounds[7]-.005f, .86f);
            DrawScoutStars(row.transform, rating.Potential, bounds[7]+.005f, .14f, bounds[8]-.005f, .86f);

        }

        private void ShowMilitaryCenter()
        {
            var dialog = RosterDialog("MilitaryCenter", .12f, .07f);
            var players = RosterManagement.Players(_session.Roster).Where(p => !p.IsForeignPlayer)
                .OrderBy(p => p.MilitaryState == MilitaryDuty.Notice ? 0 : MilitaryRules.IsServing(p) ? 1 : p.MilitaryState == MilitaryDuty.Deferred ? 2 : 3)
                .ThenBy(p => p.Age).ToList();
            TradeLabel(dialog.transform, "병역 관리", 36, _white, .035f,.90f,.965f,.98f,true);
            TradeLabel(dialog.transform, "입영 결정 " + players.Count(MilitaryRules.CanDecide) + "명 · 복무 " + players.Count(p => MilitaryRules.IsServing(p)) +
                "명 · 미결정 영장은 다음 진행 시 단장이 상무 시험을 신청합니다.", 21,_muted,.035f,.82f,.965f,.90f);
            var content = RuntimeUI.ScrollArea(dialog.transform,"MilitaryRows",new Vector2(.035f,.13f),new Vector2(.965f,.81f),Vector2.zero,Vector2.zero,Mathf.Max(500f,players.Count*56f));
            for (int i=0;i<players.Count;i++)
            {
                var p=players[i]; var row=LeagueRow(content,i,MilitaryRules.CanDecide(p),()=>ShowMilitaryPlayer(p));
                LeagueColumns(row.transform,new[]{DisplayPlayerName(p),p.PrimaryPosition,p.Age+"세",MilitaryRules.Label(p)},new[]{0f,.20f,.30f,.42f,1f});
            }
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.65f,.025f),new Vector2(.965f,.105f),Vector2.zero,Vector2.zero,CloseModal);
        }
        private void ShowMilitaryPlayer(PlayerData p, Action back = null)
        {
            var dialog=RosterDialog("MilitaryPlayer",.18f,.13f);
            TradeLabel(dialog.transform,DisplayPlayerName(p)+" · "+p.PrimaryPosition+" · "+p.Age+"세",36,_white,.04f,.84f,.96f,.97f,true);
            TradeLabel(dialog.transform,MilitaryRules.Label(p),28,_white,.04f,.71f,.96f,.83f,true);
            TradeLabel(dialog.transform,"21세부터 입영 대상 · 연기 최대 3회 (80% → 50% → 25%)\n상무 시험 합격 시 18개월 복무하며 평소의 65% 훈련일수로 육성됩니다.\n불합격 또는 연기 실패 시 일반 복무 18개월. 입대 중 원소속 경기·FA 보상 제외.",22,_muted,.04f,.35f,.96f,.70f);
            bool can=_session.RosterManagement.Owns(p)&&MilitaryRules.CanDecide(p);
            void Choose(MilitaryDecision decision, string title)
            {
                ShowConfirmModal(title,p.Name+"의 병역 결정을 확정하시겠습니까? 실패 시 일반 복무가 시작됩니다.","확정",()=>
                {
                    if (!_session.RosterManagement.Owns(p)) { ShowModal("결정 불가","소속 선수만 결정할 수 있습니다.","확인"); return; }
                    string message=MilitaryRules.Decide(p,_session.Roster,_session.Calendar.CurrentDate,decision);
                    _session.RosterManagement.History.Add(new RosterActionRecord { Date=_session.Calendar.CurrentDate,Title="병역 결정",Detail=message });
                    _session.RosterManagement.ReviewAll(_session.Calendar.CurrentDate);
                    RefreshPagePreservingScroll(ShowRoster);
                    ShowModal("병역 결정",message+AutoSaveReport(),"확인");
                });
            }
            var defer=RuntimeUI.Button(dialog.transform,"1년 연기 "+MilitaryRules.DeferChance(p)+"%",_panel2,_white,new Vector2(.04f,.22f),new Vector2(.33f,.33f),Vector2.zero,Vector2.zero,()=>Choose(MilitaryDecision.Defer,"입영 연기"));
            defer.interactable=can&&MilitaryRules.DeferChance(p)>0;
            var exam=RuntimeUI.Button(dialog.transform,"상무 시험 "+MilitaryRules.ExamChance(p)+"%",_session.ClubColor,_white,new Vector2(.35f,.22f),new Vector2(.65f,.33f),Vector2.zero,Vector2.zero,()=>Choose(MilitaryDecision.SangmuExam,"상무 시험"));
            exam.interactable=can;
            var enlist=RuntimeUI.Button(dialog.transform,"일반 입대",_panel2,_white,new Vector2(.67f,.22f),new Vector2(.96f,.33f),Vector2.zero,Vector2.zero,()=>Choose(MilitaryDecision.Enlist,"일반 입대"));
            enlist.interactable=can;
            RuntimeUI.Button(dialog.transform,back==null?"병역 목록":"선수 프로필",_panel2,_white,new Vector2(.04f,.045f),new Vector2(.40f,.15f),Vector2.zero,Vector2.zero,back??(Action)ShowMilitaryCenter);
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.65f,.045f),new Vector2(.96f,.15f),Vector2.zero,Vector2.zero,back??(Action)CloseModal);
        }

        // Keep the player's identity and portrait fixed while changing the information tab.
        private static readonly string[] PlayerProfileTabs = { "개요", "능력", "기록", "훈련", "메디컬", "심리·관계", "계약", "병역", "해외 진출", "이력" };
        private const int PlayerProfileDevTab = 10;

        private void ShowPlayerDetail(PlayerData player, Action returnToList = null, int tab = 0, bool readOnly = false, string notice = "")
        {
            if (player == null) return;
            var retirement=player.Retired?_session.Career.Retirement(player):null;
            readOnly=readOnly||player.Retired||(_session.IsIronman&&DynastyEnding.IsComplete(_session));
            var draftProspect=player.Retired?null:_session.Draft.UncontractedProspect(player);
            if(draftProspect!=null)
            {
                ShowDraftProspect(draftProspect,returnToList??(Action)CloseModal,false);
                return;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            tab = Mathf.Clamp(tab, 0, _session.IsIronman?PlayerProfileTabs.Length-1:PlayerProfileDevTab);
#else
            tab = Mathf.Clamp(tab, 0, PlayerProfileTabs.Length - 1);
#endif
            bool own = _session.RosterManagement.Owns(player) && !player.Retired;
            var tryout = player.Retired?null:_session.Tryouts.Candidates.FirstOrDefault(c=>c.Player==player);
            var foreign = player.Retired?null:_session.ForeignMarket.Candidates.FirstOrDefault(c=>c.Player==player);
            var scoutData = _session.Scouting;
            var club = _session.League.Clubs.FirstOrDefault(c => RosterManagement.Players(c.Roster).Contains(player));
            var date = _session.Calendar.CurrentDate;
            var overseas = _session.Overseas.Active(player);
            Action back = () => ShowPlayerDetail(player, returnToList, tab, readOnly);
            Action close = returnToList ?? (Action)ClosePlayerModal;
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);

            var dialog = RuntimeUI.Panel(_modalLayer.transform, "PlayerDialog", new Color(.075f,.093f,.13f),
                new Vector2(.09f,.045f), new Vector2(.91f,.955f), Vector2.zero, Vector2.zero);
            string title = PlayerTitles.Primary(player);
            TradeLabel(dialog.transform, DisplayPlayerName(player) + "  ·  " + player.PrimaryPosition, 40, _white, .045f,.895f,.73f,.975f,true);
            TradeLabel(dialog.transform, (title.Length == 0 ? "" : "「" + title + "」  ·  ") +
                (retirement?.Age??player.Age) + "세  /  " + player.HandednessLabel + (player.Retired ? "  ·  은퇴" : overseas?.Away==true ? "  ·  "+overseas.SearchClubLabel : ""), 21, _muted,
                .045f,.845f,.73f,.895f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(!_session.IsIronman)RuntimeUI.Button(dialog.transform, tab == PlayerProfileDevTab ? "DEV 닫기" : "DEV 실제 능력치", new Color(.40f,.23f,.13f), _white,
                new Vector2(.76f,.875f),new Vector2(.955f,.96f),Vector2.zero,Vector2.zero,
                () => ShowPlayerDetail(player, returnToList, tab == PlayerProfileDevTab ? 1 : PlayerProfileDevTab, readOnly));
#endif

            DrawPlayerAppearanceCard(dialog.transform,player,club?.Id ?? -1);
            // Player-level actions stay in the same place on every profile tab.
            // A favorite is independent of club membership, contract or market.
            var watched = scoutData.IsWatched(player);
            var profileNotice=TradeLabel(dialog.transform,notice??"",18,_muted,.325f,.035f,.78f,.12f);
            Button watch=null;
            watch = RuntimeUI.Button(dialog.transform,watched?"★ 관심 해제":"☆ 관심 등록",
                watched?_session.ClubColor:_panel2,_white,new Vector2(.05f,.12f),new Vector2(.30f,.185f),Vector2.zero,Vector2.zero,()=>
                {
                    if(!scoutData.ToggleWatch(player)) { profileNotice.text="관심 목록은 최대 50명입니다."; return; }
                    QueueFavoriteAutoSave();
                    bool isWatched=scoutData.IsWatched(player);
                    var color=isWatched?_session.ClubColor:_panel2;
                    watch.GetComponentInChildren<Text>().text=isWatched?"★ 관심 해제":"☆ 관심 등록";
                    watch.GetComponent<Image>().color=color;
                    var colors=watch.colors;
                    colors.highlightedColor=new Color(Mathf.Min(color.r+.08f,1f),Mathf.Min(color.g+.08f,1f),Mathf.Min(color.b+.08f,1f),1f);
                    colors.pressedColor=color*.85f;watch.colors=colors;
                    profileNotice.text=(isWatched?"관심 선수 등록":"관심 선수 해제")+" · 저장 대기";
                });
            watch.GetComponentInChildren<Text>().fontSize=23;
            if(!own && !player.Retired)
            {
                string reason=scoutData.CanObserve(_session,player);
                var observe=RuntimeUI.Button(dialog.transform,reason==null?"관찰 "+Money2(scoutData.Price(_session,player)):"관찰 불가",
                    _session.ClubColor,_white,new Vector2(.05f,.035f),new Vector2(.30f,.105f),Vector2.zero,Vector2.zero,()=>
                    {
                        string error=scoutData.Observe(_session,player);
                        ShowPlayerDetail(player,returnToList,1,readOnly,error??("관찰 정보 갱신"+AutoSaveReport()));
                    });
                observe.interactable=reason==null;
                var label=observe.GetComponentInChildren<Text>();
                label.resizeTextForBestFit=true;label.resizeTextMinSize=16;label.resizeTextMaxSize=23;
                if(reason!=null)label.text=scoutData.ObservationLabel(_session,player)=="2/2"?"관찰 완료":"관찰 불가 · 능력 탭";
            }
            if (player.Retired)
            {
                AddMetricCard(dialog.transform,"은퇴일",retirement?.Date.ToString("yyyy.MM.dd")??"기록 없음",
                    (retirement?.Age??player.Age)+"세 은퇴",.325f,.755f,.625f,.85f);
                AddMetricCard(dialog.transform,"마지막 소속",CareerClub(retirement?.LastClubId??-1),
                    (retirement?.LastJerseyNumber??0)>0?"#"+retirement.LastJerseyNumber:"등번호 기록 없음",.65f,.755f,.955f,.85f);
            }
            else if (overseas?.Away==true)
            {
                AddMetricCard(dialog.transform,"해외 활동",overseas.Accepted?.LeagueLabel??"해외","해외 경기 미집계",.325f,.755f,.625f,.85f);
                AddMetricCard(dialog.transform,"계약 종료",overseas.ContractEnd.ToString("yyyy.MM.dd"),overseas.StatusLabel,.65f,.755f,.955f,.85f);
            }
            else
            {
                var rating = ScoutingStars.Get(_session, player);
                StarCard(dialog.transform,"종합 기량",rating.Current,"스카우터 추정",.325f,.755f,.625f,.85f);
                StarCard(dialog.transform,"잠재력",rating.Potential,"스카우터 추정",.65f,.755f,.955f,.85f);
            }
            var injury = _session.Injuries.Active(player,date);
            bool manage = own && !readOnly;
            // All information and actions use the same ten destinations. A second
            // tab row keeps labels readable alongside the existing portrait.
            for (int i = 0; i < PlayerProfileTabs.Length; i++)
            {
                int index = i;
                float x = .325f + (i % 5) * .126f;
                float y = i < 5 ? .685f : .62f;
                bool attention = index==4&&injury!=null ||
                    manage&&(index==6&&player.RenewalPendingSeason>0 || index==7&&MilitaryRules.CanDecide(player) ||
                    index==5&&ClubhouseData.ReadProfile(player).TradeRequest);
                var label = PlayerProfileTabs[i]+(attention?" !":"");
                var button = RuntimeUI.Button(dialog.transform,label,tab == i ? _session.ClubColor : _panel2,_white,
                    new Vector2(x,y),new Vector2(x+.12f,y+.06f),Vector2.zero,Vector2.zero,
                    ()=>ShowPlayerDetail(player,returnToList,index,readOnly));
                var text=button.GetComponentInChildren<Text>();
                text.resizeTextForBestFit=true;text.resizeTextMinSize=15;text.resizeTextMaxSize=22;
                if(attention&&tab!=i)text.color=new Color(1f,.78f,.38f);
            }
            DrawProfileSections(dialog, PlayerProfileSections(player, tab, own));

            // Each action is located inside its relevant tab; no miscellaneous
            // buttons below the portrait compete with the information navigation.
            var actions=new List<(string Name,Action Click,bool Enabled)>();
            void AddAction(string label,Action action,bool enabled=true)=>actions.Add((label,action,enabled));
            switch(tab)
            {
                case 0:
                    if(player.Retired)AddAction("연도별·통산 기록",()=>ShowCareerPlayer(player,false,RememberModalScroll(back)));
                    if(club!=null&&!player.Retired)AddAction("유니폼 보기",()=>ShowPlayerUniform(player,club.Id,false,RememberModalScroll(back)));
                    if(tryout!=null||foreign!=null)AddAction("계약 조건 보기",()=>ShowPlayerDetail(player,returnToList,6,readOnly));
                    break;
                case 2:
                    AddAction("연도별·통산 기록",()=>ShowCareerPlayer(player,false,RememberModalScroll(back)));
                    AddAction("최근 경기 기록",()=>ShowRecentPlayerGames(player,0,RememberModalScroll(back)));
                    break;
                case 3:
                    if(manage)
                    {
                        AddAction("개인 육성 프로그램",()=>ShowDevelopmentProgram(player,back:RememberModalScroll(back)));
                        if(!player.IsPitcher)AddAction("수비 훈련",()=>ShowFieldingTraining(player,RememberModalScroll(back)));
                        AddAction("특별 훈련",()=>{var ret=RememberModalScroll(back);ShowPremiumIndividual(player,SupportService.Training,()=>LeavePremiumSupport(ret));});
                    }
                    break;
                case 4:
                    var episode=injury??_session.Injuries.PlayerHistory(player).LastOrDefault();
                    if(episode!=null && (manage || !own))
                        AddAction(injury!=null?"재활 상세":"최근 부상 상세",()=>ShowInjuryDetail(episode,RememberModalScroll(back)));
                    if(manage)AddAction("특별 회복",()=>{var ret=RememberModalScroll(back);ShowPremiumIndividual(player,SupportService.Recovery,()=>LeavePremiumSupport(ret));});
                    break;
                case 5:
                    if(manage)
                    {
                        AddAction("개인 면담",()=>ShowClubhousePlayer(player,returnToList:RememberModalScroll(back)));
                        AddAction("인간관계",()=>ShowPlayerRelationships(player,RememberModalScroll(back)));
                    }
                    break;
                case 6:
                    if(!readOnly&&tryout!=null)
                        AddAction("트라이아웃 계약",()=>SignTryoutCandidate(tryout,error=>ShowPlayerDetail(player,returnToList,6,readOnly,error)));
                    else if(!readOnly&&foreign!=null)
                    {
                        int negotiation=_session.Owner.EffectiveNegotiation(_session.Staff.GetByRole(StaffRole.GeneralManager)?.Negotiation??50);
                        int total=_session.ForeignMarket.GetNegotiatedTotalUsd(foreign,negotiation);
                        bool canSign=_session.ForeignMarket.CanSign(foreign,_session.Roster,ForeignPlayerMarket.ContractSeason(date),total,out _);
                        AddAction("외국인 계약",()=>SignForeignCandidate(foreign,error=>ShowPlayerDetail(player,returnToList,6,readOnly,error)),canSign);
                    }
                    else if(manage)
                    {
                        AddAction("계약 상세·옵션",()=>ShowPlayerContract(player,RememberModalScroll(back)));
                        AddAction("재계약 협상",()=>ShowPlayerRenewal(player,returnToList:RememberModalScroll(back),profileOrigin:true),player.RenewalPendingSeason>0);
                        AddAction("방출",()=>ConfirmPlayerRelease(player));
                    }
                    break;
                case 7:
                    if(manage && !player.IsForeignPlayer)
                        AddAction("병역 관리",()=>ShowMilitaryPlayer(player,RememberModalScroll(back)),MilitaryRules.CanDecide(player)||MilitaryRules.IsServing(player));
                    break;
                case 8:
                    if(overseas?.Away==true || manage&&!player.IsForeignPlayer)
                        AddAction(overseas?.Away==true?"해외 계약 상세":"해외 진출 관리",()=>ShowOverseasDetail(player,overseas,RememberModalScroll(back)));
                    break;
                case 9:
                    AddAction("커리어·명전 심사",()=>ShowCareerPlayer(player,false,RememberModalScroll(back)));
                    break;
            }
            if(actions.Count>0)
            {
                float width=.63f/actions.Count;
                for(int i=0;i<actions.Count;i++)
                {
                    var action=actions[i];float x=.325f+i*width;
                    var button=RuntimeUI.Button(dialog.transform,action.Name,action.Name=="방출"?new Color(.45f,.12f,.15f):_panel2,_white,
                        new Vector2(x,.15f),new Vector2(x+width-.006f,.216f),Vector2.zero,Vector2.zero,action.Click);
                    button.interactable=action.Enabled;var label=button.GetComponentInChildren<Text>();
                    label.resizeTextForBestFit=true;label.resizeTextMinSize=15;label.resizeTextMaxSize=23;
                }
            }
            RuntimeUI.Button(dialog.transform,"닫기",_accent,Color.white,new Vector2(.79f,.035f),new Vector2(.955f,.12f),
                Vector2.zero,Vector2.zero,close);
            if (own) RecordTutorial(TutorialAction.PlayerDetail);
        }

        private List<(string Title,string Body)> PlayerProfileSections(PlayerData p, int tab, bool own)
        {
            var sections = new List<(string,string)>();
            void Add(string title,string body) => sections.Add((title,string.IsNullOrWhiteSpace(body)?"기록 없음":body));
            if(p.Retired)
            {
                // Retired profiles are a historical record, not a live scouting or recruitment card.
                if(tab==0||tab==2)
                {
                    var retired=_session.Career.Retirement(p);
                    if(tab==0)
                    {
                        Add("은퇴 정보",(retired==null?"은퇴일 기록 없음":retired.Date.ToString("yyyy.MM.dd")+" · "+retired.Age+"세 은퇴")+
                            " / "+CareerClub(retired?.LastClubId??-1)+"\n"+(retired?.Reason??"사유 기록 없음"));
                        Add("기본 정보",p.PrimaryPosition+" · "+p.HandednessLabel+
                            (string.IsNullOrWhiteSpace(p.Nationality)?"":" · "+p.Nationality));
                    }
                    var regular=CareerData.Totals(_session.League,p);
                    var minor=CareerData.Totals(_session.League,p,null,true);
                    Add("1군 통산",regular.Played?regular.Seasons+"시즌 / "+regular.Brief:"기록 없음");
                    Add("퓨처스 통산",minor.Played?minor.Seasons+"시즌 / "+minor.Brief:"기록 없음");
                    if(tab==0)Add("획득 칭호",PlayerTitles.Profile(p));
                    return sections;
                }
                if(tab==1||tab==3||tab==6)
                {
                    Add("은퇴 선수",tab==6?"현역 계약이 없습니다. 과거 연봉·FA 계약은 커리어에서 확인할 수 있습니다.":
                        "은퇴한 선수는 추가 관찰 및 훈련 대상이 아닙니다.");
                    if(tab==1)Add("특수능력",p.SpecialSkillDescription);
                    return sections;
                }
            }
            var season = _session.League.Current;
            var date = _session.Calendar.CurrentDate;
            var scouting = _session.Scouting;
            var report = scouting.Latest(p);
            var tryout = scouting.TryoutEvaluation(_session.Tryouts.Candidates.FirstOrDefault(c=>c.Player==p));
            var foreign = scouting.ForeignEvaluation(_session.ForeignMarket.Candidates.FirstOrDefault(c=>c.Player==p));
            var target = ScoutingData.ActiveTargets(_session).FirstOrDefault(t=>t.Player==p);
            var overseas = _session.Overseas.Active(p);
            int scoutEval = ScoutingData.FieldEvaluation(_session);
            string CandidateContract()
            {
                int negotiation=_session.Owner.EffectiveNegotiation(_session.Staff.GetByRole(StaffRole.GeneralManager)?.Negotiation??50);
                if(tryout!=null)
                {
                    float salary=_session.Tryouts.GetNegotiatedSalary(tryout,negotiation,_session.Calendar.CurrentDate.Year);
                    return "트라이아웃 · "+tryout.Source+" · 1년 계약\n희망 연봉 "+FormatMoney(tryout.AskingSalaryEok)+
                        " → 제안 "+FormatMoney(salary)+" · 계약금 "+FormatMoney(salary*.20f);
                }
                if(foreign!=null)
                {
                    int total=_session.ForeignMarket.GetNegotiatedTotalUsd(foreign,negotiation);
                    int bonus=(int)Math.Round(total*.20);
                    // The real market instance, not the evaluation copy, is used for eligibility checks.
                    var original=_session.ForeignMarket.Candidates.First(c=>c.Player==p);
                    _session.ForeignMarket.CanSign(original,_session.Roster,ForeignPlayerMarket.ContractSeason(date),total,out string eligibility);
                    return foreign.QuotaLabel+" · "+foreign.SourceLeague+" · 1년 계약\n희망 총액 "+FormatUsd(foreign.AskingTotalUsd)+
                        " → 협상 총액 "+FormatUsd(total)+"\n연봉 "+FormatUsd(total-bonus)+" ("+FormatMoney(ForeignPlayerMarket.UsdToEok(total-bonus))+")"+
                        " · 계약금 "+FormatUsd(bonus)+" ("+FormatMoney(ForeignPlayerMarket.UsdToEok(bonus))+")\n"+eligibility;
                }
                return null;
            }
            var labels = p.IsPitcher ? new[]{"구위","제구","구속","체력"} : new[]{"컨택","파워","선구안","운동능력"};
            string ScoutTools()
            {
                if (tryout!=null) return _session.Tryouts.GetVisibleSummary(tryout,scoutEval);
                if (foreign!=null) return _session.ForeignMarket.GetVisibleSummary(foreign,scoutEval);
                if (report != null && !string.IsNullOrEmpty(report.Tools)) return report.Tools;
                int error = ScoutingStars.Error(ScoutingData.FieldEvaluation(_session),0);
                var values = ScoutingStars.CoreValues(p);
                return string.Join("  /  ", labels.Select((label,i)=>label+" "+p.GetGrade(ScoutingStars.Estimate(values[i],ScoutingStars.Seed(p),i,error)))) +
                    "\n기본 스카우트 추정 · 추가 관찰 전";
            }
            switch(tab)
            {
                case 0:
                    if(own)
                    {
                        var thought=PlayerThoughts.ForOwned(_session,p)?.Primary;
                        if(thought!=null)Add("현재 생각 · "+PlayerThoughts.MoodLabel(thought.Mood),
                            thought.Text+"\n"+thought.Reason+"\n심리·관계 탭에서 다른 생각과 상태를 확인할 수 있습니다.");
                    }
                    Add("기본 정보",p.Age+"세 · "+p.HandednessLabel+" · "+p.PrimaryPosition+
                        (string.IsNullOrWhiteSpace(p.Nationality)?"":" · "+p.Nationality)+"\n"+
                        (overseas?.Away==true ? overseas.SearchClubLabel+" · "+overseas.StatusLabel+"\n국내 경기 기록만 집계" :
                            tryout!=null||foreign!=null?"영입 후보 · 미계약":"연봉 "+p.SalaryLabel+" / "+(p.ContractYears>0?p.ContractYears+"년 계약":"미계약"))+
                        "\n"+MilitaryRules.Label(p));
                    if(target!=null)Add("소속 / 출처",target.Source);
                    if(tryout!=null||foreign!=null)Add("계약 요구",CandidateContract());
                    Add("현재 시즌 성적", "1군: "+ScoutingData.Performance(season,p)+
                        "\n2군: "+ScoutingData.Performance(_session.League.Futures.ForYear(date.Year),p));
                    Add("스카우트 기량",ScoutTools());
                    Add("인기도 / 소속",PlayerPopularity.Display(p)+" · 최고 "+PlayerPopularity.Peak(p).ToString("0.0")+
                        "\n소속 "+TeamCulture.Tenure(p,date).ToString("0.0")+"년"+(p.ClubIdentity?.EstimatedTenure==true?" (추정)":"")+" · "+TeamCulture.FranchiseLabel(p,date));
                    Add("성격 / 사회적 평판",ClubhouseData.PersonalityLabel(p)+" · "+PlayerLifeEvents.ReputationDisplay(p)+"\n"+PlayerLifeEvents.DisciplineStatus(p,date));
                    if (!string.IsNullOrEmpty(p.FamilySummary)) Add("야구인 가족",p.FamilySummary);
                    break;
                case 1:
                    Add("기량 추정",ScoutTools());
                    Add(p.IsPitcher?"구종 / 구속":"수비 적성",p.IsPitcher?p.PitchSkillText+"\n평균 구속 "+p.AverageVelocityKmh.ToString("0.0")+" km/h":p.PositionSkillText+
                        (own&&FieldingAptitude.HasTraining(p)?"\n"+p.FieldingTrainingPosition+" 훈련 중 · "+FieldingAptitude.NextGrade(p,p.FieldingTrainingPosition)+"까지 "+FieldingAptitude.ProgressPercent(p,p.FieldingTrainingPosition)+"%":""));
                    Add("특수능력 "+PlayerSkillRules.Count(p)+"/"+PlayerSkillRules.MaxSkills,p.SpecialSkillDescription+
                        "\nB 기준 효과 · C ×0.70 / A ×1.30 / S ×1.60");
                    if(tryout!=null)Add("관찰된 성향",_session.Tryouts.ObservationTraits(tryout,scoutEval));
                    else if(foreign!=null)Add("관찰된 성향",_session.ForeignMarket.ObservationTraits(foreign,scoutEval));
                    else Add("스카우터 소견",report!=null?report.Traits:own?p.GetScoutingComment():"추가 관찰로 성향과 히든 능력의 추정 정보를 확인할 수 있습니다.");
                    if(!own)
                    {
                        string problem=scouting.CanObserve(_session,p);
                        string info="평가 신뢰도 "+scouting.Confidence(_session,p,scoutEval)+" · 관찰 "+scouting.ObservationLabel(_session,p);
                        if(report!=null)info+="\n기존 관찰일 "+report.Date.ToString("yyyy.MM.dd")+" · "+report.Scout+" / "+report.Analyst;
                        sections.Insert(1,("관찰 상태",info+"\n"+(problem??"다음 관찰 비용 "+Money2(scouting.Price(_session,p)))));
                    }

                    break;
                case 2:
                    var r=season.Record(p);
                    string regular="이번 시즌 기록 없음";
                    if(r!=null)
                    {
                        if(p.IsPitcher)
                        {
                            var a=r.Pitching;
                            regular=r.PitchingGames+"경기 / 선발 "+a.Starts+" / "+a.IP+"이닝\n"+a.W+"승 "+a.L+"패 "+a.Saves+"세이브 "+a.Holds+"홀드\n"+
                                "ERA "+(a.Outs==0?"-":a.ERA.ToString("0.00"))+" · WHIP "+(a.Outs==0?"-":a.WHIP.ToString("0.00"))+"\n탈삼진 "+a.K+" · 볼넷 "+a.BB+" · 피홈런 "+a.HR;
                        }
                        else
                        {
                            var b=r.Batting;
                            regular=r.BattingGames+"경기 / "+b.PA+"타석 / "+b.AB+"타수\n"+b.H+"안타 · "+b.HR+"홈런 · "+b.RBI+"타점 · "+b.SB+"도루\n"+
                                "AVG "+b.AVG.ToString("0.000")+" · OBP "+b.OBP.ToString("0.000")+" · SLG "+b.SLG.ToString("0.000")+"\nOPS "+b.OPS.ToString("0.000")+" · ~wRC+ "+season.ApproxWrcPlus(b);
                        }
                        var war=new LeagueWarModel(season);
                        regular+="\n~WAR "+war.War(r).ToString("0.00");
                        if(LeagueWarModel.HasFielding(r))
                        {
                            var f=r.Batting.Defense;
                            Add("수비 기여","수비득점 "+war.FieldingRuns(r).ToString("+0.0;-0.0;0.0")+" · 수비 WAR "+war.FieldingWar(r).ToString("+0.00;-0.00;0.00")+
                                "\n타구 "+f.Chances+"회 · 아웃 "+f.Converted+" · ~OAA "+f.OutsAboveExpected.ToString("+0.0;-0.0;0.0")+"\n보조 수비 "+f.SecondarySuccesses+"/"+f.SecondaryChances);
                        }
                    }
                    sections.Insert(0,("1군 정규시즌 · "+season.Year,regular));
                    var totals=CareerData.Totals(_session.League,p);
                    Add("1군 통산",totals.Played?totals.Seasons+"시즌 / "+totals.Brief:"기록 없음");
                    Add("퓨처스리그",FuturesRecordSummary(_session.League.Futures.ForYear(date.Year)?.Record(p))+
                        "\n최근 60일 감독 평가: "+_session.League.Futures.FormLabel(p,date));
                    if(season.Postseason!=null&&season.Postseason.Players.TryGetValue(p,out var playoff)) Add("포스트시즌",ChampionshipAwards.Summary(playoff));
                    break;
                case 3:
                    if(own)
                    {
                        var development=_session.RosterManagement.Development;
                        Add("컨디션 및 육성 요청",RosterManagement.ConditionLabel(p)+" · "+RosterManagement.FocusLabel(p)+
                            "\n요청 강도 "+DevelopmentData.Label(development.Requested(p))+" / 실제 "+DevelopmentData.Label(development.Effective(p))+
                            "\n최근 훈련 "+p.LatestTrainingReport);
                        Add("멘토 및 특수능력 습득",(TeamCulture.Mentoring(_session.Roster,p)?.Mentor.Name??"멘토 미지정")+SkillLearningEvents.RecentHistory(_session,p));
                        if(!p.IsPitcher)Add("수비 적성",p.PositionSkillText+(FieldingAptitude.HasTraining(p)?
                            "\n"+p.FieldingTrainingPosition+" 훈련 · 진척 "+FieldingAptitude.ProgressPercent(p,p.FieldingTrainingPosition)+"%":""));
                        Add("등록 및 선수 이동",p.LastRosterMovement+" / 등록 "+p.RegistrationDays+"일");
                        Add("특별 훈련",development.Support.Status(p,date,SupportService.Training));
                    }
                    else Add("훈련 정보","타구단 선수의 개인 훈련 계획은 공개되지 않습니다.");
                    break;
                case 4:
                    var injury=_session.Injuries.Active(p,date);
                    Add("현재 메디컬 상태",_session.Injuries.Status(p,date)+(injury==null?"":" / "+injury.Diagnosis+
                        "\n복귀 예정 "+injury.ExpectedReturn.ToString("yyyy-MM-dd")+" · 진행률 "+Math.Round(injury.Progress*100f)+"%"+
                        "\n"+InjuryData.PlanLabel(injury.Plan))+(own?"\n재부상 위험 "+_session.Injuries.RecurrenceRiskLabel(p,date):""));
                    var history=_session.Injuries.PlayerHistory(p);
                    Add("부상 이력 · "+history.Count+"건",history.Count==0?"기록 없음":
                        string.Join("\n",history.Reverse().Take(12).Select(x=>x.Start.ToString("yyyy.MM.dd")+" · "+x.Diagnosis+" · "+
                            InjuryData.SeverityLabel(x.Severity)+" / "+(x.ActualReturn.HasValue?"복귀 "+x.ActualReturn.Value.ToString("yyyy.MM.dd"):"복귀 예정 "+x.ExpectedReturn.ToString("yyyy.MM.dd")))));
                    if(own && p.IsPitcher && p.PrimaryPosition!="SP" && !p.Retired)
                        Add("불펜 경기 체력",_session.League.BullpenConditionLabel(p,date)+"\n연투와 투구 부담에 따라 감소하며 휴식으로 회복합니다. 기본 체력 능력치와 별도입니다.");
                    if(own)Add("특별 회복",_session.RosterManagement.Development.Support.Status(p,date,SupportService.Recovery));
                    break;
                case 5:
                    if(own)
                    {
                        var thoughts=PlayerThoughts.ForOwned(_session,p);
                        if(thoughts!=null)Add("현재 생각 및 관심사",thoughts.Summary);
                        var psych=ClubhouseData.Profile(p);
                        Add("심리와 관계","멘탈 "+p.Mental+" / 100\n"+ClubhouseData.PersonalityLabel(p)+" / 사기 "+ClubhouseData.MoraleLabel(psych.Morale)+
                            " / 감독 관계 "+ClubhouseData.TrustLabel(psych.ManagerTrust)+" / "+ClubhouseData.ConcernLabel(psych));
                        Add("최근 면담·평가",psych.LastReport);
                    }
                    else Add("공개 성향",ClubhouseData.PersonalityLabel(p)+" · "+PlayerLifeEvents.ReputationDisplay(p));
                    break;
                case 6:
                    if(tryout!=null||foreign!=null)
                    {
                        Add("영입 계약 조건",CandidateContract());
                        break;
                    }
                    Add("계약 현황","연봉 "+p.SalaryLabel+" / "+(p.ContractYears>0?p.ContractYears+"년 남음":"계약 만료 · 미계약")+
                        (p.IsForeignPlayer?"":"\nFA 인정 "+p.ServiceSeasons+"/"+FAMarket.RequiredService(p)+"년\n대표팀 FA 잔여 포상 "+p.NationalFAPoints+"일"));
                    if(own)
                    {
                        Add("선수 야망",ContractRules.AmbitionLabel(p)+" · 만족도 "+ContractRules.AmbitionStatus(p));
                        if(p.ContractDetails?.Terms!=null) Add("계약 세부 조건",ContractRules.TermsText(p.ContractDetails.Terms));
                        Add("재계약 상태",p.RenewalPendingSeason>0?p.RenewalPendingSeason+"년 연봉 협상 대기":"협상 대기 아님");
                    }
                    if(!p.IsForeignPlayer)
                    {
                        var capClub=_session.League.Clubs.FirstOrDefault(c=>RosterManagement.Players(c.Roster).Contains(p));
                        if (capClub != null)
                        {
                            int capYear=ForeignPlayerMarket.ContractSeason(date);
                            int years=FinanceData.FranchiseRegisteredSeasons(p,capClub.Id,capYear,p.ContractYears>0);
                            Add("프랜차이즈 예외 자격", "해당 구단 등록 "+years+" / 7시즌"+(years>=7?" · 지정 가능":" · "+(7-years)+"시즌 남음")+
                                "\n구단당 1명 · 보수 50% 샐러리캡 제외 (실제 지급액 유지)");
                        }
                    }
                    break;
                case 7:
                    Add("병역 상태",MilitaryRules.Label(p));
                    if(own&&!p.IsForeignPlayer&&MilitaryRules.CanDecide(p))
                        Add("가능한 결정","입영 연기 "+MilitaryRules.DeferChance(p)+"% · 상무 시험 "+MilitaryRules.ExamChance(p)+"% · 일반 입대");
                    break;
                case 8:
                    Add("해외 진출 현황",p.IsForeignPlayer?"외국인 선수의 국내 계약은 계약 탭에서 확인합니다.":_session.Overseas.PlayerSummary(p,date));
                    if(overseas?.Away==true)Add("해외 계약",(overseas.Accepted?.LeagueLabel??"해외")+" · "+overseas.StatusLabel+
                        "\n계약 종료 "+overseas.ContractEnd.ToString("yyyy.MM.dd"));
                    break;
                case 9:
                    Add("입단 / 소속",(p.DraftEntrySeason>0?p.DraftEntrySeason+"년 드래프트 "+p.DraftRound+"R / "+p.DraftOverall+"순위\n":"")+
                        TeamCulture.Tenure(p,date).ToString("0.0")+"년 · "+TeamCulture.FranchiseLabel(p,date)+
                        (_session.League.Clubs.Any(c=>c.Roster.Culture?.Captain==p)?" · 주장":""));
                    if(!string.IsNullOrEmpty(p.FamilySummary)) Add("야구인 가족",p.FamilySummary);
                    var combine=p.DraftOverall>0?_session.Draft.History.LastOrDefault(h=>h.Prospect?.Player==p)?.Prospect?.Combine:null;
                    if(combine!=null)Add(combine.Year+"년 신인 측정 기록",combine.Body+"\n"+combine.Running+"\n"+combine.Strength+"\n"+combine.Throwing+"\n"+combine.Anecdote);
                    var national=_session.International.History.SelectMany(t=>t.Roster.Where(x=>x.Player==p).Select(x=>new{Tournament=t,Selection=x})).OrderByDescending(x=>x.Tournament.Date).ToList();
                    Add("선수 이벤트 이력",PlayerLifeEvents.RecentHistory(p,12));
                    string lineage=LegendSuccession.Profile(_session,p);
                    if (!string.IsNullOrEmpty(lineage)) Add("레전드 계보",lineage);
                    Add("국가대표 커리어 · "+national.Count+"회 선발",national.Count==0?"선발 이력 없음":
                        "우승 "+national.Count(x=>x.Tournament.Rank==1)+"회 / 3위 이내 "+national.Count(x=>x.Tournament.Rank>=1&&x.Tournament.Rank<=3)+"회 / FA 포상 누적 "+national.Sum(x=>x.Selection.FAPoints)+"일");
                    foreach(var entry in national)
                        Add(entry.Tournament.Year+"년 "+InternationalData.Name(entry.Tournament.Kind),
                            entry.Selection.Position+" · "+entry.Selection.AgeAtSelection+"세"+(entry.Selection.Wildcard?" · 와일드카드":"")+
                            " / 대한민국 "+entry.Tournament.Rank+"위"+(entry.Selection.ExemptionGranted?" · 병역 혜택":" · FA +"+entry.Selection.FAPoints+"일"));
                    Add("획득 칭호 · "+PlayerTitles.Earned(p).Count+"개",PlayerTitles.Profile(p));
                    var honors=_session.League.Seasons.Where(x=>x.Awards!=null).Select(x=>new{ x.Year,Titles=x.Awards.Awards.Where(a=>a.Winners.Any(w=>w.Player==p)).Select(a=>a.Category).ToList() })
                        .Where(x=>x.Titles.Count>0).Reverse().Take(3).ToList();
                    if(honors.Count>0) Add("주요 수상 이력",string.Join("\n",honors.Select(x=>x.Year+"년 "+string.Join(", ",x.Titles))));
                    if(p.Popularity?.LastChangeDate>DateTime.MinValue) Add("인기도 최근 변동",p.Popularity.LastChangeDate.ToString("MM.dd")+" "+p.Popularity.LastChange.ToString("+0.00;-0.00;0.00")+" · "+p.Popularity.LastReason);
                    break;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                case PlayerProfileDevTab:
                    if(_session.IsIronman)break;
                    var raw=ScoutingStars.CoreValues(p);
                    Add("DEV · 실제 원본 수치","종합(4개 평균) "+raw.Average().ToString("0.00")+" / 잠재 상한 "+(p.PotentialOverall>0?p.PotentialOverall.ToString():"0 (미설정)")+
                        "\n"+string.Join("  /  ",labels.Select((label,i)=>label+" "+raw[i]))+
                        (p.IsPitcher?"\n평균 구속 "+p.AverageVelocityKmh.ToString("0.0")+" km/h":""));
                    Add("히든 능력치","내구성 "+p.Durability+" · 회복력 "+p.Recovery+" · 프로의식 "+p.Professionalism+" · 성장성 "+p.Growth+
                        "\n일관성 "+p.Consistency+" · 클러치 "+p.Clutch+" · 팀워크 "+p.Teamwork+" · 적응력 "+p.Adaptability);
                    Add("사회적 행동 히든 능력치",PlayerLifeEvents.HiddenTraits(p));
                    Add("내부 상태","멘탈 "+p.Mental+" · 훈련 피로 "+p.TrainingFatigue.ToString("0.0")+"\n특수능력 "+p.SpecialSkillText);
                    break;
#endif
            }
            return sections;
        }

        private void DrawProfileSections(GameObject dialog,List<(string Title,string Body)> sections)
        {
            // Measure preferred heights at the actual canvas width, including Korean wrapping.
            Canvas.ForceUpdateCanvases();
            float width=Mathf.Max(220f,RuntimeUI.Rect(dialog).rect.width*.63f-42f);
            var settings=new TextGenerationSettings { font=RuntimeUI.Font,fontSize=22,scaleFactor=1f,
                color=_white,fontStyle=FontStyle.Normal,textAnchor=TextAnchor.UpperLeft,lineSpacing=1.1f,
                richText=true,horizontalOverflow=HorizontalWrapMode.Wrap,verticalOverflow=VerticalWrapMode.Overflow,
                generationExtents=new Vector2(width,0f),pivot=new Vector2(0,1) };
            using var generator=new TextGenerator();
            var heights=sections.Select(x=>Mathf.Max(100f,generator.GetPreferredHeight(x.Body,settings)+66f)).ToArray();
            var content=RuntimeUI.ScrollArea(dialog.transform,"PlayerReport",new Vector2(.325f,.23f),new Vector2(.955f,.605f),
                Vector2.zero,Vector2.zero,Mathf.Max(1f,heights.Sum()+sections.Count*9f));
            float y=0;
            for(int i=0;i<sections.Count;i++)
            {
                var section=sections[i];float height=heights[i];
                var card=RuntimeUI.Panel(content,"ProfileSection_"+i,_panel2,new Vector2(0,1),new Vector2(1,1),
                    new Vector2(0,y-height),new Vector2(0,y));
                RuntimeUI.Label(card.transform,section.Title,23,_white,TextAnchor.MiddleLeft,FontStyle.Bold,
                    new Vector2(0,1),new Vector2(1,1),new Vector2(16,-42),new Vector2(-16,-6));
                var body=RuntimeUI.Label(card.transform,section.Body,22,_muted,TextAnchor.UpperLeft,FontStyle.Normal,
                    Vector2.zero,Vector2.one,new Vector2(16,10),new Vector2(-16,-47));
                body.lineSpacing=1.1f; body.verticalOverflow=VerticalWrapMode.Overflow;
                y-=height+9f;
            }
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

        private void PresentTurn(SeasonTurnResult turn, string saveMessage, bool showSummary = true)
        {
            if (DynastyEnding.IsComplete(_session)) { ShowDynastyEnding(saveMessage); return; }
            var previousDate = turn.PreviousDate;
            var milestone = turn.Milestone;
            var leagueReport = turn.LeagueReport;
            var completedFacilities = turn.CompletedFacilities;
            var settledMonths = turn.SettledMonths;
            var clubhouseSummary = turn.ClubhouseSummary;
            var rosterSummary = turn.RosterSummary;
            var faSummary = turn.FaSummary;
            var draftSummary = turn.DraftSummary;
            var careerSummary = turn.CareerSummary;
            var rivalSummary = turn.RivalSummary;
            var newsSummary = turn.NewsSummary;
            var boardSummary = turn.BoardSummary;
            var delegationSummary = turn.DelegationSummary;
            var internationalSummary = turn.InternationalSummary;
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
                financeSummary += "\n\n시설 완공: " + string.Join(", ", completedFacilities.Select(project => _session.Facilities.Definition(project.Kind).Name + (project.FromLevel == project.TargetLevel ? " 개보수" : " Lv." + project.TargetLevel)));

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
            if (showAwards || showPlayoffs)
            {
                _viewFutures = false;
                _leagueSeasonIndex = _session.League.Seasons.Count - 1;
                _leagueTab = showAwards ? 5 : showPlayoffs ? 4 : 0;
                ShowLeague();
            }
            else ShowHome();
            if (!showSummary && !saveMessage.Contains("실패")) return;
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
                int divisionRank = secondSeason.DivisionRanked(FuturesLeague.Division(secondSeason.Standings[0].Club)).FindIndex(t => t.Club.Id == 0) + 1;
                gameSummary += " / " + FuturesLeague.DivisionName(FuturesLeague.Division(secondSeason.Standings[0].Club)) + " " + divisionRank + "위 (" + WinLine(secondStanding) + ")";
                var candidates = _session.Roster.SecondTeam.Where(p => p.ContractYears > 0 && !_session.Injuries.IsUnavailable(p, milestone.Date) && _session.League.Futures.FormLabel(p, milestone.Date) == "승격 후보").Take(4).ToList();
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
            var body = $"{FormatDate(milestone.Date)}\n\n{milestone.Description}" + gameSummary +
                financeSummary + rosterSummary + medicalSummary + faSummary + draftSummary + careerSummary + rivalSummary + clubhouseSummary + newsSummary + boardSummary + delegationSummary + internationalSummary + nextStep + saveMessage;
            // The ceremony is optional: normal/quick progression and auto-save never
            // wait for audio playback, and older retirements remain viewable in history.
            var farewells = _session.Career.Retirements
                .Where(r => r.Date > previousDate && r.Date <= milestone.Date &&
                    (r.LastClubId == 0 || CareerData.Totals(_session.League, r.Player, 0).Played))
                .OrderByDescending(r => CareerData.Totals(_session.League, r.Player, 0).Seasons)
                .ThenBy(r => r.Player.Name).ToList();
            if (farewells.Count > 0)
                ShowModal(milestone.Title, body, "확인", "은퇴식 (" + farewells.Count + "명)", () => ShowRetirementCeremony(farewells, CloseModal));
            else ShowModal(milestone.Title, body, "확인");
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
            => ShowModal(title, body, closeText, null, null);

        private void ShowModal(string title, string body, string closeText, string extraText, Action extraAction)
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

            if (extraAction != null)
                RuntimeUI.Button(dialog.transform, extraText, _panel2, _white,
                    new Vector2(.08f, .08f), new Vector2(.54f, .22f), Vector2.zero, Vector2.zero, extraAction);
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

string sceneName = UnityEngine.SceneManagement
    .SceneManager.GetActiveScene().name;

if (sceneName == "StylizedCharacterCreator" ||
    sceneName == "ScreenshotScene")
{
    return;
}
            if (UnityEngine.Object.FindFirstObjectByType<BaseballDynastyApp>() != null)
                return;

            var root = new GameObject("BaseballDynastyApp");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<BaseballDynastyApp>();
        }
    }
}

