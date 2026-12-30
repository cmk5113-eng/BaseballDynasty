using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _scoutingMarket, _scoutingPage, _scoutingType;
        private string _scoutingSearch = "";
        private void OpenScoutingCenter()
        {
            _scoutingMarket = 7; _scoutingPage = 0; _scoutingType = 0; _scoutingSearch = ""; _searchSort = 0; _searchDescending = false;
            ShowScoutingCenter();
        }
        // The foreign-player market already delegates dispatch rules and candidate
        // generation to ForeignPlayerMarket. Keep this screen as a UI entry point.
        private void OpenOverseasScouting() => ShowOverseasScouting();

        private void ShowOverseasScouting(string notice = "")
        {
            var s = _session;
            var market = s.ForeignMarket;
            var date = s.Calendar.CurrentDate;
            var scout = s.Staff.GetByRole(StaffRole.ScoutingDirector);
            var dialog = RosterDialog("OverseasScouting", .15f, .09f);
            TradeLabel(dialog.transform, "해외 스카우트 파견", 37, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, date.ToString("yyyy.MM") + "  ·  스카우트팀장: " + (scout?.Name ?? "공석") +
                "  ·  현금 " + FormatMoney(s.Finance.CashEok) + "  ·  현재 후보 " + market.Candidates.Count + "명",
                20, _muted, .035f, .84f, .965f, .91f);
            TradeLabel(dialog.transform, "지역별 월 1회 파견 · 최대 4명의 신규 후보 발굴", 21, _muted,
                .035f, .77f, .965f, .84f);

            var regions = (OverseasRegion[])Enum.GetValues(typeof(OverseasRegion));
            for (int i = 0; i < regions.Length; i++)
            {
                var region = regions[i];
                var mission = market.Missions.LastOrDefault(m => m.Region == region &&
                    m.Date.Year == date.Year && m.Date.Month == date.Month);
                float top = .75f - i * .135f;
                var row = RuntimeUI.Panel(dialog.transform, "ScoutRegion" + i, _panel2,
                    new Vector2(.035f, top - .115f), new Vector2(.965f, top), Vector2.zero, Vector2.zero);
                TradeLabel(row.transform, ForeignPlayerMarket.RegionLabel(region), 25, _white,
                    .025f, .08f, .28f, .92f, true);
                TradeLabel(row.transform, mission == null ? "파견비 " + ForeignPlayerMarket.MissionCost(region).ToString("0.0") + "억" :
                    "이번 달 완료 · " + mission.Found + "명 발굴", 20, _muted, .30f, .08f, .69f, .92f);
                var dispatch = RuntimeUI.Button(row.transform, mission == null ? "파견" : "파견 완료",
                    mission == null ? s.ClubColor : _panel, _white,
                    new Vector2(.72f, .14f), new Vector2(.98f, .86f), Vector2.zero, Vector2.zero,
                    () => DispatchOverseasScout(region));
                dispatch.interactable = mission == null && scout != null;
            }

            TradeLabel(dialog.transform, string.IsNullOrEmpty(notice) ?
                (scout == null ? "스카우트팀장을 먼저 고용하세요." : "파견으로 발견한 선수는 외국인 선수 후보 명단에 추가됩니다.") : notice,
                20, _muted, .035f, .115f, .965f, .215f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(.74f, .025f), new Vector2(.965f, .105f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void DispatchOverseasScout(OverseasRegion region)
        {
            var market = _session.ForeignMarket;
            int before = market.Candidates.Count;
            string error = market.Dispatch(_session, region);
            if (error != null)
            {
                ShowOverseasScouting(error);
                return;
            }
            int found = market.Candidates.Count - before;
            string saved = AutoSaveReport();
            RefreshPagePreservingScroll(ShowForeignPlayerMarket);
            ShowModal("해외 파견 완료", ForeignPlayerMarket.RegionLabel(region) + "에서 신규 후보 " + found +
                "명을 발견했습니다.\n파견비: " + ForeignPlayerMarket.MissionCost(region).ToString("0.0") + "억" + saved, "확인");
        }

        private void ShowScoutingCenter()
        {
            var s = _session; var data = s.Scouting; var date = s.Calendar.CurrentDate;
            var dialog = CreateWorkspacePage(MainSection.Search, -1, "ScoutingCenter", "검색");
            TradeLabel(dialog.transform, "스카우팅 · 전력분석 센터", 37, _white, .035f, .91f, .965f, .985f, true);
            var scout = s.Staff.GetByRole(StaffRole.ScoutingDirector);
            var analyst = s.Staff.GetByRole(StaffRole.AnalyticsDirector);
            TradeLabel(dialog.transform, "스카우트: " + (scout?.Name ?? "공석") + " / 분석: " + (analyst?.Name ?? "공석")
                + "  ·  이번 달 관찰 " + data.Used(date) + "/" + ScoutingData.MonthlyCapacity(s) + "회  ·  관심 " + data.Watchlist.Count + "/50",
                22, _muted, .035f, .855f, .965f, .91f);
            int[] markets = { 7, 0, 1, 2, 3, 4, 5, ScoutingData.OverseasMarket, ScoutingData.RetiredMarket, 6 };
            for (int i = 0; i < markets.Length; i++)
            {
                int tab = markets[i]; float width = .93f / markets.Length; float x = .035f + i * width;
                var marketButton = RuntimeUI.Button(dialog.transform, ScoutingData.Markets[tab], tab == _scoutingMarket ? s.ClubColor : _panel2, _white,
                    new Vector2(x, .77f), new Vector2(x + width - .008f, .845f), Vector2.zero, Vector2.zero,
                    () =>
                    {
                        if (_scoutingMarket == ScoutingData.RetiredMarket || tab == ScoutingData.RetiredMarket)
                        { _searchSort = 0; _searchDescending = false; }
                        _scoutingMarket = tab; _scoutingPage = 0; ShowScoutingCenter();
                    });
                var marketText = marketButton.GetComponentInChildren<UnityEngine.UI.Text>();
                marketText.resizeTextForBestFit = true; marketText.resizeTextMinSize = 14; marketText.resizeTextMaxSize = marketText.fontSize;
            }
            var search = RuntimeUI.Input(dialog.transform, "이름 / 포지션 / 소속", new Vector2(.035f, .69f), new Vector2(.34f, .755f), Vector2.zero, Vector2.zero);
            search.text = _scoutingSearch;
            RuntimeUI.Button(dialog.transform, "검색", _panel2, _white, new Vector2(.35f, .69f), new Vector2(.45f, .755f), Vector2.zero, Vector2.zero,
                () => { _scoutingSearch = search.text.Trim(); _scoutingPage = 0; ShowScoutingCenter(); });
            string[] types = { "전체", "투수", "타자" };
            for (int i = 0; i < types.Length; i++)
            {
                int type = i; float x = .47f + i * .105f;
                RuntimeUI.Button(dialog.transform, types[i], type == _scoutingType ? s.ClubColor : _panel2, _white,
                    new Vector2(x, .69f), new Vector2(x + .098f, .755f), Vector2.zero, Vector2.zero,
                    () => { _scoutingType = type; _scoutingPage = 0; ShowScoutingCenter(); });
            }
            var candidates = data.Targets(s, _scoutingMarket)
                .Where(t => (_scoutingType == 0 || t.Player.IsPitcher == (_scoutingType == 1)) && ScoutingData.Matches(t, _scoutingSearch));
            if(_scoutingMarket==2&&_searchSort==5)_searchSort=4;
            var targets = SortedScoutTargets(candidates);
            const int pageSize = 20;
            int pages = Math.Max(1, (targets.Count + pageSize - 1) / pageSize);
            _scoutingPage = Math.Max(0, Math.Min(_scoutingPage, pages - 1));
            TradeLabel(dialog.transform, targets.Count + "명 / " + (_scoutingPage + 1) + " / " + pages + "쪽", 20, _muted, .80f, .69f, .965f, .755f);
            var visible = targets.Skip(_scoutingPage * pageSize).Take(pageSize).ToList();
            bool watchlist = _scoutingMarket == 6;
            bool retiredOnly = _scoutingMarket == ScoutingData.RetiredMarket;
            float[] bounds = retiredOnly ? new[] { 0f,.22f,.48f,.59f,.69f,.87f,1f } : watchlist
                ? new[] { 0f,.13f,.27f,.32f,.38f,.50f,.62f,.68f,.76f,.86f,1f }
                : new[] { 0f,.14f,.30f,.36f,.43f,.58f,.73f,.81f,.89f,1f };
            string[] headers = retiredOnly ? new[] { "선수","마지막 소속","은퇴 나이","POS","은퇴일","커리어" } : watchlist
                ? new[] { "선수","소속","나이","POS","종합","잠재","관찰","신뢰도","커리어","트레이드" }
                : new[] { "선수","소속","나이","POS","종합","잠재","관찰","신뢰도","커리어" };
            if(_scoutingMarket==2){headers[5]="잠재 비공개";headers[8]="자료";}
            var content = CareerTable(dialog.transform, headers,
                bounds, visible.Count, .67f, index =>
                {
                    if (index >= (retiredOnly ? 5 : 8) || (_scoutingMarket==2&&index==5)) return;
                    ChangeSort(ref _searchSort, ref _searchDescending, index, index >= 4);
                    _scoutingPage = 0; ShowScoutingCenter();
                }, _searchSort, _searchDescending);
            for (int i = 0; i < visible.Count; i++)
            {
                var target = visible[i]; var p = target.Player;
                var prospect=p.Retired?null:s.Draft.UncontractedProspect(p);
                Action profile=()=>ShowPlayerDetail(p,()=>RefreshPagePreservingScroll(ShowScoutingCenter),readOnly:p.Retired);
                var row = LeagueRow(content, i, data.IsWatched(p), profile);
                string name=DisplayPlayerName(p) + (data.IsWatched(p) ? " ★" : "");
                string age=(target.Retirement?.Age??p.Age).ToString();
                if(retiredOnly)
                {
                    LeagueColumns(row.transform,new[]{name,target.Source,age,p.PrimaryPosition,
                        target.Retirement?.Date.ToString("yyyy.MM.dd")??"-",""},bounds);
                    ScoutRowAction(row.transform,"보기",bounds[5],bounds[6],()=>ShowCareerPlayer(p,false,CloseModal));
                    continue;
                }
                LeagueColumns(row.transform, new[] { name, target.Source, age, p.PrimaryPosition,
                    "", "",
                    data.ObservationLabel(s,p),
                    p.Retired?"-":target.Overseas!=null?"해외":prospect!=null?s.Draft.Confidence(prospect,DraftScoutEvaluation):data.Confidence(s,p) }, bounds);
                if (target.Overseas == null && !p.Retired)
                {
                    var rating = ScoutingStars.Get(s, p);
                    DrawScoutStars(row.transform, rating.Current, bounds[4]+.008f, .14f, bounds[5]-.008f, .86f);
                    DrawScoutStars(row.transform, rating.Potential, bounds[5]+.008f, .14f, bounds[6]-.008f, .86f);
                }
                else
                {
                    TradeLabel(row.transform,"-",20,_muted,bounds[4]+.01f,0,bounds[5]-.01f,1);
                    TradeLabel(row.transform,"-",20,_muted,bounds[5]+.01f,0,bounds[6]-.01f,1);
                }
                ScoutRowAction(row.transform, prospect!=null?"자료":"보기", bounds[8], bounds[9], () =>
                {
                    if(prospect!=null)profile();
                    else ShowCareerPlayer(p,false,CloseModal);
                });
                if (watchlist)
                {
                    if(!p.Retired&&target.Market==1&&prospect==null&&target.Overseas==null)ScoutRowAction(row.transform, "트레이드 요청", bounds[9], bounds[10], () => OpenWatchedTrade(p));
                    else TradeLabel(row.transform,"-",18,_muted,bounds[9]+.01f,0,bounds[10]-.01f,1);
                }
            }
            if (visible.Count == 0) TradeLabel(content, "조건에 맞는 선수가 없습니다.", 23, _muted, .02f, .82f, .98f, .98f);
            var prev = RuntimeUI.Button(dialog.transform, "이전", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.18f, .09f), Vector2.zero, Vector2.zero,
                () => { _scoutingPage--; ShowScoutingCenter(); });
            var next = RuntimeUI.Button(dialog.transform, "다음", _panel2, _white, new Vector2(.19f, .025f), new Vector2(.335f, .09f), Vector2.zero, Vector2.zero,
                () => { _scoutingPage++; ShowScoutingCenter(); });
            prev.interactable = _scoutingPage > 0; next.interactable = _scoutingPage + 1 < pages;
            TradeLabel(dialog.transform, retiredOnly ? "선수 이름: 프로필 · 커리어: 연도별 기록" : watchlist ? "관심 선수 프로필 · 상대 구단만 트레이드 가능" : "선수 프로필에서 관찰 · 관심 등록 · 성적 확인", 19, _muted, .35f, .025f, .77f, .09f);
            RuntimeUI.Button(dialog.transform, "홈", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .09f), Vector2.zero, Vector2.zero, ShowHome);
        }
        private void ScoutRowAction(Transform parent, string title, float left, float right, Action action)
        {
            var button = RuntimeUI.Button(parent, title, _panel2, _white,
                new Vector2(left+.004f,.08f), new Vector2(right-.006f,.92f), Vector2.zero, Vector2.zero, action);
            var text = button.GetComponentInChildren<UnityEngine.UI.Text>();
            text.fontSize = 20; text.resizeTextForBestFit = true; text.resizeTextMinSize = 12; text.resizeTextMaxSize = 20;
        }

    }
}
