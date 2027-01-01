using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _draftFilter;
        private int DraftScoutEvaluation => ScoutingData.FieldEvaluation(_session);
        private int DraftNegotiation => _session.Staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50;
        private string DraftBonus(float eok) => eok.ToString("0.00", CultureInfo.InvariantCulture) + "억";

        private void OpenDraftMarket()
        {
            _draftFilter = 0;
            ShowDraftMarket();
        }

        private void ShowDraftMarket()
        {
            ClearScreen();
            var draft = _session.Draft;
            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);
            DrawMainNavigation(sidebar.transform, MainSection.Roster, 4);

            var top = RuntimeUI.Panel(_screen.transform, "DraftTop", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(top.transform, "신인 드래프트", 28, _white, 0.03f, 0f, 0.42f, 1f, true);
            BindRecruitmentDateLabel(TradeLabel(top.transform, FormatDate(_session.Calendar.CurrentDate), 20, _muted, 0.36f, 0f, 0.63f, 1f), false);
            var classReport = RuntimeUI.Button(top.transform, "신인 분석", _panel2, _white,
                new Vector2(0.64f, 0.16f), new Vector2(0.80f, 0.84f), Vector2.zero, Vector2.zero,
                () => ShowModal(draft.ClassYear + " 신인 분석", draft.RemainingClassReport(DraftScoutEvaluation), "닫기"));
            classReport.GetComponentInChildren<Text>().fontSize = 22;
            RuntimeUI.Button(top.transform, "시장 복귀", _session.ClubColor, _white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, ShowTransferMarket);

            var main = RuntimeUI.Panel(_screen.transform, "DraftMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));
            TradeLabel(main.transform, draft.ClassYear + " 신인 드래프트", 40, _white, 0.035f, 0.9f, 0.74f, 0.98f, true);
            string phase = draft.Complete ? "지명 종료 · 계약 협상 가능" : draft.InProgress ?
                draft.CurrentRound + "R / 전체 " + draft.NextOverall + "순위 / " + (draft.IsOwnTurn ? "우리 구단 차례" : draft.ClubName(draft.CurrentClub, _session.ClubName)) :
                FormatDate(DraftMarket.EventDate(draft.ClassYear - 1)) + " 개최 예정 · 사전 스카우팅";
            TradeLabel(main.transform, phase, 23, draft.IsOwnTurn ? _green : _muted, 0.035f, 0.84f, 0.74f, 0.90f);
            RuntimeUI.Button(main.transform, "지명 기록", _panel2, _white,
                new Vector2(0.72f, 0.88f), new Vector2(0.835f, 0.96f), Vector2.zero, Vector2.zero, () => ShowDraftHistory(false));
            int pending = draft.History.Count(p => p.IsOwn && p.Status == DraftPickStatus.Pending);
            RuntimeUI.Button(main.transform, "신인 계약 (" + pending + ")", _session.ClubColor, _white,
                new Vector2(0.845f, 0.88f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, () => ShowDraftHistory(true));

            AddMetricCard(main.transform, "잔여 유망주", draft.Prospects.Count + "명", "초기 200명", 0.035f, 0.71f, 0.255f, 0.82f);
            AddMetricCard(main.transform, "지명 진행", draft.PicksMade + " / 110", "11라운드 / 10구단", 0.272f, 0.71f, 0.492f, 0.82f);
            AddMetricCard(main.transform, "우리 지명순번", draft.OwnOrder + "번째", draft.OrderFromLeagueResults ? "직전 시즌 실제 순위 역순" : "초기 전력 기준 가상 순위", 0.509f, 0.71f, 0.729f, 0.82f);
            AddMetricCard(main.transform, "국내 선수단", DraftMarket.DomesticCount(_session.Roster) + " / 68명",
                "현금 " + FormatMoney(_session.Finance.CashEok), 0.746f, 0.71f, 0.965f, 0.82f);

            string[] filters = { "전체", "투수", "야수", "2세 선수" };
            for (int i = 0; i < filters.Length; i++)
            {
                int filter = i;
                float x = 0.035f + i * 0.12f;
                RuntimeUI.Button(main.transform, filters[i], _draftFilter == i ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.638f), new Vector2(x + 0.11f, 0.692f), Vector2.zero, Vector2.zero,
                    () => { _draftFilter = filter; ShowDraftMarket(); });
            }
            TradeLabel(main.transform, "잠재력 비공개 · 관찰 2회", 17, _muted, 0.52f, 0.64f, 0.715f, 0.692f);
            var header = RuntimeUI.Panel(main.transform, "DraftHeader", _panel2,
                new Vector2(0.035f, 0.578f), new Vector2(0.715f, 0.627f), Vector2.zero, Vector2.zero);
            TradeLabel(header.transform, "순위 / 선수", 18, _muted, 0.025f, 0, 0.28f, 1, true);
            TradeLabel(header.transform, "출신 / 나이", 18, _muted, 0.29f, 0, 0.50f, 1, true);
            TradeLabel(header.transform, "아마추어 성적", 18, _muted, 0.51f, 0, 0.79f, 1, true);
            TradeLabel(header.transform, "현재 / 측정", 18, _muted, 0.80f, 0, 0.98f, 1, true);
            var prospects = draft.Prospects.FindAll(c => _draftFilter == 0 ||
                (_draftFilter == 1 && c.Player.IsPitcher) || (_draftFilter == 2 && !c.Player.IsPitcher) ||
                (_draftFilter == 3 && c.Player.LegacyFather != null));
            var content = RuntimeUI.ScrollArea(main.transform, "ProspectList",
                new Vector2(0.035f, 0.035f), new Vector2(0.715f, 0.57f), Vector2.zero, Vector2.zero, Mathf.Max(450f, prospects.Count * 64f));
            if (prospects.Count == 0)
                TradeLabel(content, _draftFilter == 3 ? "올해 남아 있는 야구인 2세 유망주가 없습니다." : "해당 유망주가 없습니다.",
                    22, _muted, .03f,.83f,.97f,.98f);
            for (int i = 0; i < prospects.Count; i++)
            {
                var c = prospects[i];
                float y = -i * 64f;
                var row = RuntimeUI.Button(content, "", i % 2 == 0 ? _panel : _panel2, _white,
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 60f), new Vector2(0, y), () => ShowDraftProspect(c));
                var father = c.Player.LegacyFather;
                TradeLabel(row.transform, c.PublicRank + "  " + c.Player.Name + "  " + c.Player.PrimaryPosition +
                    (father == null ? "" : "\n" + father.Name + "의 아들"), father == null ? 20 : 17,
                    father == null ? _white : _green, 0.025f, 0, 0.28f, 1, true);
                TradeLabel(row.transform, c.School + " / " + c.Player.Age, 18, _muted, 0.29f, 0, 0.50f, 1);
                TradeLabel(row.transform, c.AmateurStats, 17, _muted, 0.51f, 0, 0.79f, 1);
                var rating = draft.StarRating(c, DraftScoutEvaluation);
                DrawScoutStars(row.transform, rating.Current, .80f, .50f, .98f, .98f);
                TradeLabel(row.transform, c.Combine?.ShortMetric??"측정 기록 없음", 16, _muted, .80f, .02f, .98f, .50f);
            }

            var rail = RuntimeUI.Panel(main.transform, "DraftOrder", _panel, new Vector2(0.73f, 0.035f), new Vector2(0.965f, 0.692f), Vector2.zero, Vector2.zero);
            TradeLabel(rail.transform, "라운드별 지명 순서", 25, _white, 0.06f, 0.89f, 0.94f, 0.99f, true);
            for (int i = 0; i < draft.Order.Count; i++)
            {
                var club = draft.Order[i];
                float upper = 0.87f - i * 0.052f;
                bool current = draft.InProgress && draft.PicksMade % DraftMarket.ClubCount == i;
                TradeLabel(rail.transform, (i + 1) + ". " + draft.ClubName(club, _session.ClubName),
                    19, current ? _green : club == null ? _white : _muted, 0.06f, upper - 0.05f, 0.94f, upper, current || club == null);
            }
            TradeLabel(rail.transform, "직전 지명", 22, _white, 0.06f, 0.27f, 0.94f, 0.344f, true);
            var last = draft.History.LastOrDefault(p => p.ClassYear == draft.ClassYear);
            string recent = last == null ? "대기 중" : last.Overall + "순위  " + (last.Prospect == null ? "패스" : last.Prospect.Player.Name + " " + last.Prospect.Player.PrimaryPosition) +
                "\n" + draft.ClubName(last.Club, _session.ClubName);
            TradeLabel(rail.transform, recent, 20, _muted, 0.06f, 0.17f, 0.94f, 0.27f);
            var delegateButton = RuntimeUI.Button(rail.transform, "남은 지명 단장 일임", _session.ClubColor, _white,
                new Vector2(0.05f, 0.09f), new Vector2(0.95f, 0.16f), Vector2.zero, Vector2.zero, ConfirmDraftDelegation);
            delegateButton.GetComponentInChildren<Text>().fontSize = 20;
            delegateButton.interactable = draft.IsOwnTurn;
            var pass = RuntimeUI.Button(rail.transform, "이번 순번 패스", _panel2, _white,
                new Vector2(0.05f, 0.015f), new Vector2(0.95f, 0.08f), Vector2.zero, Vector2.zero,
                () => ShowConfirmModal("지명권 포기", "이번 순번을 사용하지 않겠습니까?", "패스", () => { draft.PassOwn(); AutoSaveAfterDraft(); ShowDraftMarket(); }));
            pass.GetComponentInChildren<Text>().fontSize = 19;
            pass.interactable = draft.IsOwnTurn;
        }

        private void ConfirmDraftDelegation()
        {
            ShowConfirmModal("드래프트 위임", "남은 순번은 단장이 평가와 포지션 수요를 바탕으로 지명합니다.\n계약금은 신인 계약 화면에서 개별 또는 일괄 승인합니다.", "일임",
                () => { _session.Draft.DelegateRemaining(DraftScoutEvaluation); AutoSaveAfterDraft(); ShowDraftMarket(); });
        }

        private void ShowDraftProspect(DraftProspect c,Action onBack=null,bool allowPick=true,string notice="")
        {
            CloseModal();
            var draft=_session.Draft;var p=c.Player;
            var record=c.Combine;
            bool active=draft.UncontractedProspect(p)==c;
            bool canObserve=draft.ObservationProblem(c)==null;
            Action close=onBack??(()=>RefreshPagePreservingScroll(ShowDraftMarket));
            Action again=()=>ShowDraftProspect(c,onBack,allowPick);
            var dialog=RosterDialog("ProspectDetail",.085f,.045f);
            TradeLabel(dialog.transform,p.Name+"  /  "+p.PrimaryPosition,38,_white,.035f,.91f,.965f,.98f,true);
            string age=record!=null?record.AgeAtTest+"세 (측정 당시)":p.Age+"세";
            TradeLabel(dialog.transform,c.School+" ("+c.Education+")  ·  "+age+"  ·  "+p.HandednessLabel+
                "  ·  공개 순위 "+c.PublicRank+"위"+(record!=null?"  ·  "+record.HeightCm+"cm / "+record.WeightKg+"kg":""),
                22,_muted,.035f,.855f,.965f,.91f);
            var father=p.LegacyFather;
            DrawCandidatePortrait(dialog.transform,p,.035f,.635f,.235f,.85f);
            if(father!=null)
                RuntimeUI.Button(dialog.transform,"부친 커리어",_panel2,_white,new Vector2(.035f,.575f),new Vector2(.235f,.63f),
                    Vector2.zero,Vector2.zero,()=>ShowCareerPlayer(father,false,again));
            if(active)
            {
                var rating=draft.StarRating(c,DraftScoutEvaluation);
                StarCard(dialog.transform,"현재 기량 추정",rating.Current,"추가 관찰로 오차 감소",.255f,.715f,.59f,.85f);
                AddMetricCard(dialog.transform,"평가 신뢰도",draft.Confidence(c,DraftScoutEvaluation),
                    "관찰 "+c.ObservationLevel+"/2  ·  잠재력 비공개",.61f,.715f,.965f,.85f);
                TradeLabel(dialog.transform,draft.DetailedGrades(c,DraftScoutEvaluation),23,_white,.255f,.645f,.965f,.715f,true);
            }
            else
                TradeLabel(dialog.transform,"지명 당시 아마추어 자료",27,_white,.255f,.72f,.965f,.85f,true);
            TradeLabel(dialog.transform,(father!=null?"야구인 2세 · "+father.Name+"의 아들  /  ":"")+
                "현재 기량과 측정 자료로 판단하세요. 잠재력은 입단 전에는 공개하지 않습니다.",
                19,_muted,.255f,.575f,.965f,.645f);

            var sections=new List<(string Title,string Body)>();
            if(record!=null)
            {
                sections.Add(("아마추어 성적",record.Year+"년 · "+c.AmateurStats+"\n"+(record.Year-1)+"년 · "+record.PreviousSeason));
                sections.Add(("신체 측정 · "+record.Year+"년",record.Body+"\n"+record.Running));
                sections.Add(("근력 및 순발력",record.Strength));
                sections.Add(("송구 및 야구 측정",record.Throwing+
                    "\n제자리: 정지 상태에서 송구 / 도움닫기: 이동 후 스텝으로 송구"));
                sections.Add(("선수 일화",record.Anecdote+(father!=null?"\n"+p.FamilySummary:"")));
                if(active)sections.Add(("스카우터 소견",DraftCombine.ObservationNote(c,c.ObservationLevel)));
            }
            else sections.Add(("아마추어 성적",c.AmateurStats+"\n이전 세이브의 지난 지명 기록은 당시 신체 측정 자료가 없습니다."));
            if(active)sections.Add(("특수능력","관찰된 특수능력: "+p.SpecialSkillText));
            DrawDraftReportSections(dialog,sections);

            var feedback=TradeLabel(dialog.transform,string.IsNullOrEmpty(notice)?
                (canObserve?"추가 관찰은 현재 기량의 추정 오차를 줄입니다.":draft.ObservationProblem(c)):notice,
                18,_muted,.035f,.104f,.965f,.148f);
            var observe=RuntimeUI.Button(dialog.transform,"추가 관찰 "+draft.ObservationPriceEok.ToString("0.000",CultureInfo.InvariantCulture)+"억",
                _panel2,_white,new Vector2(.035f,.025f),new Vector2(.29f,.098f),Vector2.zero,Vector2.zero,()=>
                {
                    string failure=draft.Observe(c);
                    if(failure==null)AutoSaveAfterDraft();
                    ShowDraftProspect(c,onBack,allowPick,failure??"추가 관찰 완료");
                });
            observe.interactable=canObserve;
            Button watch=null;
            watch=RuntimeUI.Button(dialog.transform,_session.Scouting.IsWatched(p)?"관심 해제":"관심 등록",_panel2,_white,
                new Vector2(.30f,.025f),new Vector2(.50f,.098f),Vector2.zero,Vector2.zero,()=>
                {
                    if(!_session.Scouting.ToggleWatch(p)) { feedback.text="관심 목록은 최대 50명입니다.";return; }
                    QueueFavoriteAutoSave();
                    watch.GetComponentInChildren<Text>().text=_session.Scouting.IsWatched(p)?"관심 해제":"관심 등록";
                    feedback.text="관심 목록 갱신 · 저장 대기";
                });
            if(allowPick)
            {
                var pick=RuntimeUI.Button(dialog.transform,"지명 확정",_session.ClubColor,_white,
                    new Vector2(.51f,.025f),new Vector2(.73f,.098f),Vector2.zero,Vector2.zero,()=>
                    ShowConfirmModal("신인 지명",draft.CurrentRound+"라운드 / "+draft.NextOverall+"순위\n"+p.Name+
                        " 선수를 지명하시겠습니까?\n선택 후 변경할 수 없습니다.","지명",()=>
                        {
                            string error=draft.SelectOwn(c);
                            if(error==null)AutoSaveAfterDraft();
                            RefreshPagePreservingScroll(ShowDraftMarket);
                            if(error!=null)ShowModal("지명 불가",error,"확인");
                        }));
                pick.interactable=draft.IsOwnTurn&&draft.Prospects.Contains(c);
            }
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.74f,.025f),new Vector2(.965f,.098f),
                Vector2.zero,Vector2.zero,close);
        }

        private void DrawDraftReportSections(GameObject dialog,List<(string Title,string Body)> sections)
        {
            Canvas.ForceUpdateCanvases();
            float width=Mathf.Max(220f,RuntimeUI.Rect(dialog).rect.width*.93f-42f);
            var settings=new TextGenerationSettings {font=RuntimeUI.Font,fontSize=22,scaleFactor=1f,color=_white,
                fontStyle=FontStyle.Normal,textAnchor=TextAnchor.UpperLeft,lineSpacing=1.1f,richText=true,
                horizontalOverflow=HorizontalWrapMode.Wrap,verticalOverflow=VerticalWrapMode.Overflow,
                generationExtents=new Vector2(width,0f),pivot=new Vector2(0,1)};
            using var generator=new TextGenerator();
            var heights=sections.Select(x=>Mathf.Max(105f,generator.GetPreferredHeight(x.Body,settings)+65f)).ToArray();
            var content=RuntimeUI.ScrollArea(dialog.transform,"DraftReport",new Vector2(.035f,.15f),new Vector2(.965f,.57f),
                Vector2.zero,Vector2.zero,Mathf.Max(1f,heights.Sum()+sections.Count*9f));
            float y=0;
            for(int i=0;i<sections.Count;i++)
            {
                var section=sections[i];float height=heights[i];
                var card=RuntimeUI.Panel(content,"DraftSection_"+i,_panel2,new Vector2(0,1),new Vector2(1,1),
                    new Vector2(0,y-height),new Vector2(0,y));
                RuntimeUI.Label(card.transform,section.Title,23,_white,TextAnchor.MiddleLeft,FontStyle.Bold,
                    new Vector2(0,1),new Vector2(1,1),new Vector2(16,-42),new Vector2(-16,-6));
                var body=RuntimeUI.Label(card.transform,section.Body,22,_muted,TextAnchor.UpperLeft,FontStyle.Normal,
                    Vector2.zero,Vector2.one,new Vector2(16,10),new Vector2(-16,-47));
                body.lineSpacing=1.1f;body.verticalOverflow=VerticalWrapMode.Overflow;
                y-=height+9f;
            }
        }

        private void ShowDraftHistory(bool ownOnly)
        {
            CloseModal();
            var draft = _session.Draft;
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "DraftHistory", _panel,
                new Vector2(0.12f, 0.08f), new Vector2(0.88f, 0.92f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, ownOnly ? "우리 구단 신인 지명 및 계약" : "리그 전체 지명 기록", 34, _white, 0.04f, 0.89f, 0.96f, 0.98f, true);
            TradeLabel(dialog.transform, ownOnly ? "계약금 협상 후 훈련 선수단 2군에 합류 · 입단 연도부터 연봉 반영" : "최신 지명부터 표시 / 패스 및 계약 여부 포함",
                21, _muted, 0.04f, 0.82f, 0.96f, 0.89f);
            var records = draft.History.Where(p => !ownOnly || p.IsOwn).Reverse().ToList();
            var content = RuntimeUI.ScrollArea(dialog.transform, "DraftRecords", new Vector2(0.04f, 0.14f), new Vector2(0.96f, 0.80f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, records.Count * 72f));
            if (records.Count == 0) TradeLabel(content, "아직 지명 기록이 없습니다.", 25, _muted, 0.02f, 0.82f, 0.98f, 1f);
            for (int i = 0; i < records.Count; i++)
            {
                var pick = records[i];
                float y = -i * 72f;
                var row = RuntimeUI.Panel(content, "DraftPickRow", i % 2 == 0 ? _panel2 : _bg, new Vector2(0, 1), new Vector2(1, 1),
                    new Vector2(0, y - 68f), new Vector2(0, y));
                TradeLabel(row.transform, pick.ClassYear + "  " + pick.Round + "R / " + pick.Overall + "번",
                    20, _muted, 0.02f, 0, 0.18f, 1, true);
                TradeLabel(row.transform, draft.ClubName(pick.Club, _session.ClubName), 20, _muted, 0.19f, 0, 0.37f, 1);
                if(pick.Prospect==null)TradeLabel(row.transform,"패스",22,_muted,.38f,0,.59f,1,true);
                else
                {
                    var info=RuntimeUI.Button(row.transform,pick.Prospect.Player.Name+"  "+pick.Prospect.Player.PrimaryPosition+
                        (pick.Prospect.Player.LegacyFather==null?"":" (2세)"),_panel2,_white,
                        new Vector2(.375f,.08f),new Vector2(.596f,.92f),Vector2.zero,Vector2.zero,
                        ()=>ShowDraftProspect(pick.Prospect,()=>ShowDraftHistory(ownOnly),false));
                    info.GetComponentInChildren<Text>().fontSize=19;
                }
                TradeLabel(row.transform, pick.Status == DraftPickStatus.Signed ? "계약금 " + DraftBonus(pick.PaidBonusEok) :
                    pick.Status == DraftPickStatus.Pending ? "희망 " + DraftBonus(pick.AskingBonusEok) : pick.StatusLabel, 20, _muted, 0.60f, 0, 0.79f, 1);
                if (pick.IsOwn && pick.Status == DraftPickStatus.Pending)
                    RuntimeUI.Button(row.transform, "계약 협상", _session.ClubColor, _white,
                        new Vector2(0.81f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero, () => ShowDraftContract(pick));
                else TradeLabel(row.transform, pick.StatusLabel, 20, pick.Status == DraftPickStatus.Signed ? _green : _muted, 0.81f, 0, 0.98f, 1);
            }
            if (ownOnly)
            {
                int pending=records.Count(p=>p.Status==DraftPickStatus.Pending);
                var batch=RuntimeUI.Button(dialog.transform, "일괄계약 ("+pending+")", _session.ClubColor, _white,
                    new Vector2(.04f,.04f),new Vector2(.30f,.12f),Vector2.zero,Vector2.zero,ShowDraftBatchContract);
                batch.interactable=pending>0;
                batch.GetComponentInChildren<Text>().fontSize=23;
            }
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.80f, 0.04f), new Vector2(0.96f, 0.12f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ShowDraftBatchContract()
        {
            var draft=_session.Draft;
            var date=_session.Calendar.CurrentDate;
            var plan=draft.PlanOwnBatch(DraftNegotiation,date);
            var approved=plan.Where(x=>x.Problem==null).Select(x=>x.Pick).ToList();
            float total=approved.Sum(p=>p.AskingBonusEok);
            var dialog=RosterDialog("DraftBatchContract",.12f,.08f);
            TradeLabel(dialog.transform,"신인 일괄계약",35,_white,.04f,.90f,.96f,.98f,true);
            TradeLabel(dialog.transform,"희망 계약금 기준 · 지명 순서 우선 · 계약 불가 선수는 교섭 대기 유지",21,_muted,.04f,.83f,.96f,.90f);
            AddMetricCard(dialog.transform,"계약 가능",approved.Count+" / "+plan.Count+"명","미계약 "+(plan.Count-approved.Count)+"명",.04f,.685f,.33f,.815f);
            AddMetricCard(dialog.transform,"지급 계약금",DraftBonus(total),"잔여 현금 "+DraftBonus(_session.Finance.CashEok-total),.355f,.685f,.645f,.815f);
            AddMetricCard(dialog.transform,"국내 선수단", (DraftMarket.DomesticCount(_session.Roster)+approved.Count)+"/68명",
                "추가 연봉 "+DraftBonus(approved.Sum(p => LeagueEconomy.MinimumDomesticSalary(p.ClassYear))),.67f,.685f,.96f,.815f);
            var content=RuntimeUI.ScrollArea(dialog.transform,"DraftBatchRows",new Vector2(.04f,.15f),new Vector2(.96f,.665f),
                Vector2.zero,Vector2.zero,Mathf.Max(340f,plan.Count*64f));
            for(int i=0;i<plan.Count;i++)
            {
                var entry=plan[i]; var p=entry.Pick; float y=-i*64f;
                var row=RuntimeUI.Panel(content,"DraftBatchRow",i%2==0?_panel2:_bg,new Vector2(0,1),new Vector2(1,1),
                    new Vector2(0,y-60f),new Vector2(0,y));
                TradeLabel(row.transform,p.ClassYear+" · "+p.Round+"R",19,_muted,.02f,0,.19f,1);
                TradeLabel(row.transform,(p.Prospect?.Player?.Name??"미확인")+" "+(p.Prospect?.Player?.PrimaryPosition??""),22,_white,.20f,0,.46f,1,true);
                TradeLabel(row.transform,DraftBonus(p.AskingBonusEok),20,_white,.47f,0,.60f,1);
                TradeLabel(row.transform,entry.Problem??"계약 예정",18,entry.Problem==null?_green:_muted,.61f,0,.98f,1);
            }
            if(plan.Count==0)TradeLabel(content,"계약 대기 중인 선수가 없습니다.",23,_muted,.02f,.82f,.98f,.98f);
            var confirm=RuntimeUI.Button(dialog.transform,approved.Count+"명 계약 확정",_session.ClubColor,_white,
                new Vector2(.04f,.04f),new Vector2(.39f,.12f),Vector2.zero,Vector2.zero,()=>
                {
                    var results=draft.SignOwnBatch(approved,DraftNegotiation,_session.Calendar.CurrentDate);
                    var signed=results.Where(x=>x.Problem==null).Select(x=>x.Pick).ToList();
                    var failed=plan.Where(x=>x.Problem!=null).Concat(results.Where(x=>x.Problem!=null)).ToList();
                    // One queued autosave and one UI rebuild for the entire operation.
                    string saved=signed.Count>0?QueueRecruitmentAutoSave():"";
                    ShowDraftMarket();
                    string body=signed.Count+"명 계약 완료 · 2군 합류\n계약금 "+DraftBonus(signed.Sum(p=>p.PaidBonusEok))+
                        " / 추가 연봉 "+DraftBonus(signed.Sum(p => LeagueEconomy.MinimumDomesticSalary(p.ClassYear)))+
                        "\n미계약 "+failed.Count+"명"+(failed.Count==0?"":"\n"+string.Join("\n",failed.Select(x=>(x.Pick.Prospect?.Player?.Name??"미확인")+" · "+x.Problem)))+saved;
                    // Preserve the original per-player signing news without forcing every ceremony to play.
                    if(signed.Count>0)
                        ShowModal("신인 일괄계약 결과",body,"확인","입단식 보기",()=>
                        {
                            if(!TryShowJoiningCeremony(signed.Select(p=>p.Prospect.Player),saved))ShowDraftHistory(true);
                        });
                    else ShowModal("신인 일괄계약 결과",body,"확인");
                });
            confirm.interactable=approved.Count>0;
            RuntimeUI.Button(dialog.transform,"목록",_panel2,_white,new Vector2(.75f,.04f),new Vector2(.96f,.12f),
                Vector2.zero,Vector2.zero,()=>ShowDraftHistory(true));
        }

        private void ShowDraftContract(DraftPick pick, Action refreshAfterContract = null)
        {
            CloseModal();
            var draft = _session.Draft;
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "DraftContract", _panel,
                new Vector2(0.23f, 0.16f), new Vector2(0.77f, 0.84f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, pick.Prospect.Player.Name + " 입단 협상", 36, _white, 0.05f, 0.87f, 0.95f, 0.97f, true);
            TradeLabel(dialog.transform, pick.ClassYear + "년 신인 · " + pick.Round + "라운드 / 전체 " + pick.Overall + "순위\n희망 계약금 " +
                DraftBonus(pick.AskingBonusEok) + " / 신인 연봉 " + DraftBonus(LeagueEconomy.MinimumDomesticSalary(pick.ClassYear)) +
                "\n교섭권 기한: " + FormatDate(pick.RightsDeadline), 23, _muted, 0.05f, 0.62f, 0.72f, 0.85f);
            RuntimeUI.Button(dialog.transform,"선수 자료",_panel2,_white,new Vector2(.74f,.78f),new Vector2(.95f,.85f),
                Vector2.zero,Vector2.zero,()=>ShowDraftProspect(pick.Prospect,()=>ShowDraftContract(pick,refreshAfterContract),false));
            TradeLabel(dialog.transform, "제안 계약금 (억 원)", 21, _white, 0.05f, 0.53f, 0.95f, 0.61f, true);
            var input = RuntimeUI.Input(dialog.transform, "계약금", new Vector2(0.05f, 0.40f), new Vector2(0.50f, 0.52f), Vector2.zero, Vector2.zero);
            input.text = pick.AskingBonusEok.ToString("0.00", CultureInfo.InvariantCulture);
            TradeLabel(dialog.transform, "보유 현금 " + FormatMoney(_session.Finance.CashEok) +
                "\n국내 선수 " + DraftMarket.DomesticCount(_session.Roster) + "/68명", 21, _muted, 0.55f, 0.40f, 0.95f, 0.52f);
            var feedback = TradeLabel(dialog.transform, "계약금은 즉시 지급하고 입단 연도부터 연봉을 반영합니다.", 21, _muted, 0.05f, 0.17f, 0.95f, 0.37f);
            RuntimeUI.Button(dialog.transform, "제안 및 계약", _session.ClubColor, _white,
                new Vector2(0.05f, 0.04f), new Vector2(0.36f, 0.13f), Vector2.zero, Vector2.zero, () =>
                {
                    if (!float.TryParse(input.text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float bonus))
                    {
                        feedback.text = "계약금을 숫자로 입력하세요.";
                        return;
                    }
                    string error = draft.ReviewContract(pick, bonus, DraftNegotiation, _session.Calendar.CurrentDate);
                    if (error != null) { feedback.text = error; return; }
                    ShowConfirmModal("입단 계약 확정", pick.Prospect.Player.Name + " 선수와 계약금 " + DraftBonus(bonus) +
                        " 및 연봉 " + DraftBonus(LeagueEconomy.MinimumDomesticSalary(pick.ClassYear)) + "으로 계약하시겠습니까?", "확정", () =>
                        {
                            string result = draft.SignOwn(pick, bonus, DraftNegotiation, _session.Calendar.CurrentDate);
                            if (result != null) { ShowDraftContract(pick,refreshAfterContract); return; }
                            string saved = QueueRecruitmentAutoSave();
                            if(refreshAfterContract!=null)RefreshPagePreservingScroll(refreshAfterContract);else ShowDraftMarket();
                            if (!TryShowJoiningCeremony(new[] { pick.Prospect.Player }, saved))
                                ShowModal("신인 계약 완료", pick.Prospect.Player.Name + " 선수가 2군에 합류했습니다.\n계약금: " + DraftBonus(bonus) + saved, "확인");
                        });
                });
            RuntimeUI.Button(dialog.transform, "교섭권 포기", _panel2, _white,
                new Vector2(0.40f, 0.04f), new Vector2(0.67f, 0.13f), Vector2.zero, Vector2.zero, () =>
                ShowConfirmModal("교섭권 포기", "이 선수의 계약교섭권을 포기하시겠습니까? 되돌릴 수 없습니다.", "포기",
                    () => { draft.DeclineOwn(pick); AutoSaveAfterDraft(); if(refreshAfterContract!=null)RefreshPagePreservingScroll(refreshAfterContract);else ShowDraftHistory(true); }));
            RuntimeUI.Button(dialog.transform, "목록", _panel2, _white,
                new Vector2(0.72f, 0.04f), new Vector2(0.95f, 0.13f), Vector2.zero, Vector2.zero, () => { if(refreshAfterContract!=null)CloseModal();else ShowDraftHistory(true); });
        }
    }
}

