using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _tradeClubIndex;
        private readonly List<PlayerData> _tradeSent = new();
        private readonly List<PlayerData> _tradeReceived = new();
        private Text _tradeSentText;
        private Text _tradeReceivedText;
        private Text _tradePayrollText;
        private Text _tradeOwnCapText, _tradeRivalCapText;
        private Button _tradeReviewButton;

        private TradeClub CurrentTradeClub => _session.Trades.Clubs[_tradeClubIndex];

        private void OpenTradeMarket()
        {
            _tradeClubIndex = 0;
            ClearTradeSelection();
            ShowTradeMarket();
        }

        private string WatchedTradeProblem(PlayerData player, out int clubIndex)
        {
            clubIndex = -1;
            if (player == null || player.Retired) return "현역 상대 구단 선수가 아닙니다.";
            var date = _session.Calendar.CurrentDate;
            clubIndex = _session.Trades.Clubs.FindIndex(c =>
                c.Roster.FirstTeam.Contains(player) || c.Roster.SecondTeam.Contains(player));
            if (clubIndex < 0) return "상대 구단 소속 선수만 트레이드를 요청할 수 있습니다.";
            if (!TradeMarket.IsOpen(date)) return "트레이드 기간이 아닙니다. 11월에 시장이 다시 열립니다.";
            if (player.IsForeignPlayer || player.DraftEntrySeason > date.Year || player.ContractYears <= 0 || MilitaryRules.IsServing(player, date) ||
                player.FACompensationReserved || player.PostingNegotiation || date < player.TradeBlockedUntil)
                return "현재 계약·신분상 트레이드할 수 없는 선수입니다.";
            if (_session.Injuries.Active(player, date) != null || _session.Injuries.IsUnavailable(player, date))
                return "부상·재활 중인 선수는 현재 트레이드할 수 없습니다.";
            return null;
        }

        private void OpenWatchedTrade(PlayerData player)
        {
            string problem = WatchedTradeProblem(player, out int index);
            if (problem != null)
            {
                ShowModal("트레이드 요청 불가", problem, "확인");
                return;
            }
            if (!FlushPendingRecruitmentSave(true)) return;
            _tradeClubIndex = index;
            ClearTradeSelection();
            _tradeReceived.Add(player);
            ShowTradeMarket();
        }

        private void ClearTradeSelection()
        {
            _tradeSent.Clear();
            _tradeReceived.Clear();
        }

        private void ChangeTradeClub(int step)
        {
            int count = _session.Trades.Clubs.Count;
            _tradeClubIndex = (_tradeClubIndex + step + count) % count;
            ClearTradeSelection();
            ShowTradeMarket();
        }

        private void ShowTradeMarket()
        {
            ClearScreen();
            var club = CurrentTradeClub;
            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);
            DrawMainNavigation(sidebar.transform, MainSection.Roster, 4);

            var top = RuntimeUI.Panel(_screen.transform, "TradeTop", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(top.transform, "트레이드", 28, _white, 0.03f, 0f, 0.36f, 1f, true);
            TradeLabel(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, 0.39f, 0f, 0.71f, 1f);
            RuntimeUI.Button(top.transform, "시장 복귀", _session.ClubColor, _white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, ShowTransferMarket);

            var main = RuntimeUI.Panel(_screen.transform, "TradeMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));

            TradeLabel(main.transform, "선수 교환 협상", 38, _white, 0.035f, 0.89f, 0.48f, 0.97f, true);
            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            string gmText = gm == null ? "단장 공석 (기본 협상)" : gm.Name + " 단장 / 협상 " + gm.GetGrade(gm.Negotiation);
            bool open = TradeMarket.IsOpen(_session.Calendar.CurrentDate);
            TradeLabel(main.transform, gmText + "  ·  " + (open ? "시장 개방 / 7월 31일 마감" : "시장 폐쇄 / 11월 재개"),
                21, open ? _muted : new Color(1f, 0.55f, 0.50f), 0.035f, 0.84f, 0.77f, 0.89f);
            RuntimeUI.Button(main.transform, "거래 내역 (" + _session.Trades.History.Count + ")", _panel2, _white,
                new Vector2(0.78f, 0.88f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, ShowTradeHistory);

            var left = RuntimeUI.Panel(main.transform, "OwnTradeRoster", _panel,
                new Vector2(0.035f, 0.24f), new Vector2(0.49f, 0.82f), Vector2.zero, Vector2.zero);
            var right = RuntimeUI.Panel(main.transform, "RivalTradeRoster", _panel,
                new Vector2(0.51f, 0.24f), new Vector2(0.965f, 0.82f), Vector2.zero, Vector2.zero);

            var ownCrest = ClubEmblems.ForClub(_session.League.Clubs[0], _session.ClubName);
            var rivalCrest = ClubEmblems.ForClub(_session.League.Clubs[_tradeClubIndex + 1], _session.ClubName);
            if (ownCrest != null) ClubEmblems.Add(left.transform, ownCrest, .035f, .875f, .115f, .975f);
            if (rivalCrest != null) ClubEmblems.Add(right.transform, rivalCrest, .12f, .885f, .20f, .975f);
            var ownName=TradeLabel(left.transform,_session.ClubName,27,_white,ownCrest == null ? .04f : .12f,.87f,.49f,.98f,true);
            ownName.resizeTextForBestFit=true;ownName.resizeTextMinSize=16;ownName.resizeTextMaxSize=27;
            _tradeOwnCapText=TradeCapLabel(left.transform,.49f,.96f,.87f,.98f);
            TradeLabel(left.transform,"이름: 상세 보기 · 선택: 최대 3명",18,_muted,.04f,.79f,.96f,.87f);
            RuntimeUI.Button(right.transform, "◀", _panel2, _white,
                new Vector2(0.02f, 0.88f), new Vector2(0.11f, 0.98f), Vector2.zero, Vector2.zero, () => ChangeTradeClub(-1));
            RuntimeUI.Button(right.transform, "▶", _panel2, _white,
                new Vector2(0.89f, 0.88f), new Vector2(0.98f, 0.98f), Vector2.zero, Vector2.zero, () => ChangeTradeClub(1));
            var rivalName=RuntimeUI.Label(right.transform,club.Name+" ("+(_tradeClubIndex+1)+"/"+_session.Trades.Clubs.Count+")",
                24,_white,TextAnchor.MiddleCenter,FontStyle.Bold,new Vector2(rivalCrest == null ? .12f : .205f,.88f),new Vector2(.51f,.98f),Vector2.zero,Vector2.zero);
            rivalName.resizeTextForBestFit=true;rivalName.resizeTextMinSize=15;rivalName.resizeTextMaxSize=24;
            _tradeRivalCapText=TradeCapLabel(right.transform,.515f,.885f,.87f,.98f);
            TradeLabel(right.transform, club.Strategy + " / 보강 희망: " + club.PriorityPosition + "  ·  이름: 상세 보기",
                18, _muted, 0.04f, 0.79f, 0.96f, 0.87f);

            var scout = _session.Staff.GetByRole(StaffRole.ScoutingDirector);
            int scoutEval = ScoutingData.FieldEvaluation(_session);
            BuildTradeRoster(left.transform, _session.Roster, _tradeSent, false, scoutEval);
            BuildTradeRoster(right.transform, club.Roster, _tradeReceived, true, scoutEval);

            var footer = RuntimeUI.Panel(main.transform, "TradePackage", _panel2,
                new Vector2(0.035f, 0.035f), new Vector2(0.965f, 0.22f), Vector2.zero, Vector2.zero);
            _tradeSentText = TradeLabel(footer.transform, "", 20, _white, 0.025f, 0.54f, 0.48f, 0.95f, true);
            _tradeReceivedText = TradeLabel(footer.transform, "", 20, _white, 0.50f, 0.54f, 0.975f, 0.95f, true);
            _tradePayrollText = TradeLabel(footer.transform, "", 20, _muted, 0.025f, 0.08f, 0.66f, 0.50f);
            RuntimeUI.Button(footer.transform, "초기화", _panel, _white,
                new Vector2(0.67f, 0.09f), new Vector2(0.78f, 0.47f), Vector2.zero, Vector2.zero,
                () => { ClearTradeSelection(); ShowTradeMarket(); });
            _tradeReviewButton = RuntimeUI.Button(footer.transform, "협상 요청", _session.ClubColor, _white,
                new Vector2(0.80f, 0.09f), new Vector2(0.975f, 0.47f), Vector2.zero, Vector2.zero, ReviewTrade);
            UpdateTradeSummary();
        }

        private Text TradeCapLabel(Transform parent,float left,float right,float bottom,float top)
        {
            var label=RuntimeUI.Label(parent,"",21,_muted,TextAnchor.MiddleRight,FontStyle.Bold,
                new Vector2(left,bottom),new Vector2(right,top),Vector2.zero,Vector2.zero);
            label.resizeTextForBestFit=true;label.resizeTextMinSize=14;label.resizeTextMaxSize=21;
            return label;
        }

        private Text TradeLabel(Transform parent, string value, int size, Color color,
            float x1, float y1, float x2, float y2, bool bold = false)
        {
            return RuntimeUI.Label(parent, value, size, color, TextAnchor.MiddleLeft, bold ? FontStyle.Bold : FontStyle.Normal,
                new Vector2(x1, y1), new Vector2(x2, y2), Vector2.zero, Vector2.zero);
        }

        private void BuildTradeRoster(Transform parent, RosterData roster, List<PlayerData> selection, bool rival, int scoutEval)
        {
            var content = RuntimeUI.ScrollArea(parent, "TradeRoster", new Vector2(0.025f, 0.025f), new Vector2(0.975f, 0.775f),
                Vector2.zero, Vector2.zero, Mathf.Max(420f, (roster.FirstTeam.Count + roster.SecondTeam.Count) * 72f));
            int rowIndex = 0;
            foreach (var player in roster.FirstTeam)
                AddTradeRow(content, player, selection, rowIndex++, true, rival, scoutEval);
            foreach (var player in roster.SecondTeam)
                AddTradeRow(content, player, selection, rowIndex++, false, rival, scoutEval);
        }

        private void AddTradeRow(RectTransform content, PlayerData player, List<PlayerData> selection, int index, bool firstTeam, bool rival, int scoutEval)
        {
            float top = -index * 72f;
            var normal = index % 2 == 0 ? _panel2 : _bg;
            var selected = new Color(0.10f, 0.31f, 0.22f);
            var row = RuntimeUI.Panel(content, "TradePlayer_" + player.Name,
                selection.Contains(player) ? selected : normal,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, top - 68f), new Vector2(0, top));
            bool tradeLocked = player.Retired || player.DraftEntrySeason > _session.Calendar.CurrentDate.Year || _session.Calendar.CurrentDate < player.TradeBlockedUntil || player.ContractYears <= 0 ||
                MilitaryRules.IsServing(player, _session.Calendar.CurrentDate) || player.FACompensationReserved || player.PostingNegotiation;
            var injury = _session.Injuries.Active(player, _session.Calendar.CurrentDate);
            bool unavailable = injury != null || _session.Injuries.IsUnavailable(player, _session.Calendar.CurrentDate);
            var action = RuntimeUI.Button(row.transform, player.IsForeignPlayer || tradeLocked || unavailable ? "제외" : selection.Contains(player) ? "해제" : "선택",
                _session.ClubColor, _white, new Vector2(0.83f, 0.06f), new Vector2(0.99f, 0.94f), Vector2.zero, Vector2.zero, null);
            var actionText = action.GetComponentInChildren<Text>();
            actionText.fontSize = 19;
            action.interactable = !player.IsForeignPlayer && !tradeLocked && !unavailable;
            action.onClick.AddListener(() =>
            {
                if (selection.Contains(player)) selection.Remove(player);
                else
                {
                    if (selection.Count >= TradeMarket.MaxPlayersPerSide)
                    {
                        ShowModal("선택 제한", "한 구단당 최대 3명까지 교환할 수 있습니다.", "확인");
                        return;
                    }
                    selection.Add(player);
                }
                bool active = selection.Contains(player);
                row.GetComponent<Image>().color = active ? selected : normal;
                actionText.text = active ? "해제" : "선택";
                UpdateTradeSummary();
            });
            string prefix=(firstTeam?"1군":"2군")+"  ";
            string suffix="  "+player.PrimaryPosition+"  "+player.Age+"세  ·  "+player.SalaryLabel+" / "+player.ContractYears+"년";
            string desc=prefix+player.Name+suffix;
            // The name/details and selection are independent hit targets, including ineligible trade players.
            var profile = RuntimeUI.Button(row.transform, desc, Color.clear, new Color(.65f,.83f,1f),
                new Vector2(.025f,.50f),new Vector2(.82f,.99f),Vector2.zero,Vector2.zero,
                () => ShowPlayerDetail(player, CloseModal, readOnly:true));
            var profileText=profile.GetComponentInChildren<Text>();
            profileText.fontSize=19; profileText.alignment=TextAnchor.MiddleLeft; profileText.raycastTarget=false;
            if(player.OverTenWar)profileText.text=prefix+DisplayPlayerName(player)+suffix;
            string report = injury != null ? injury.Diagnosis + " · 복귀 예정 " + injury.ExpectedReturn.ToString("M/d") : unavailable ? "부상·재활 중" : player.IsForeignPlayer ? "외국인 선수 교환 제외" : player.ContractYears <= 0 ? "계약 만료 · 교환 제외" : tradeLocked ? "현재 계약·신분상 트레이드 제한" :
                rival ? TradeMarket.ScoutSummary(player, scoutEval) : player.GetVisibleSummary();
            TradeLabel(row.transform, report, 18, _muted, 0.025f, 0.02f, 0.82f, 0.50f);
        }

        private void UpdateTradeSummary()
        {
            _tradeSentText.text = "보낼 선수 (" + _tradeSent.Count + "/3)\n" +
                (_tradeSent.Count == 0 ? "선택 없음" : TradeMarket.PlayerNames(_tradeSent));
            _tradeReceivedText.text = "받을 선수 (" + _tradeReceived.Count + "/3)\n" +
                (_tradeReceived.Count == 0 ? "선택 없음" : TradeMarket.PlayerNames(_tradeReceived));
            float delta = TradeMarket.PayrollDelta(_tradeSent, _tradeReceived);
            float projected = _session.Finance.GetAnnualPlayerPayroll(_session.Roster) + delta;
            int year=ForeignPlayerMarket.ContractSeason(_session.Calendar.CurrentDate);
            var band=_session.Finance.GetDomesticCapBand(year);
            float limit=band.UpperEok;
            bool selected=_tradeSent.Count>0||_tradeReceived.Count>0;
            void DrawCap(Text label,RosterData roster,IReadOnlyList<PlayerData> outgoing,IReadOnlyList<PlayerData> incoming)
            {
                float used=_session.Finance.GetDomesticCapPayroll(roster,year);
                float expected=selected?_session.Finance.GetDomesticCapAfterTrade(roster,year,outgoing,incoming).TotalEok:used;
                label.text="샐캡 "+used.ToString("0.0")+"억 / "+band.LowerEok.ToString("0.0")+"~"+limit.ToString("0.0")+"억"+
                    (selected?"\n교환 후 "+expected.ToString("0.0")+"억":"");
                if(expected>limit+.0001f)label.text+=" · 초과";
                else if(expected<band.LowerEok-.0001f)label.text+=" · 미달";
                label.color=expected>limit+.0001f||expected<band.LowerEok-.0001f?new Color(1f,.60f,.48f):_green;
            }
            DrawCap(_tradeOwnCapText,_session.Roster,_tradeSent,_tradeReceived);
            DrawCap(_tradeRivalCapText,CurrentTradeClub.Roster,_tradeReceived,_tradeSent);
            _tradePayrollText.text = "연봉 변화 " + FormatSignedMoney(delta) + "  /  예상 총연봉 " + FormatMoney(projected) +
                "\n"+year+"년 국내 샐캡 · 상위 40명·예외 적용 / 미지급 옵션 제외";
            _tradeReviewButton.interactable = TradeMarket.IsOpen(_session.Calendar.CurrentDate) &&
                _tradeSent.Count > 0 && _tradeReceived.Count > 0;
        }

        private int TradeNegotiation()
        {
            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            return _session.Owner.EffectiveNegotiation(gm?.Negotiation ?? 50);
        }

        private void ReviewTrade()
        {
            var club = CurrentTradeClub;
            var decision = _session.Trades.Evaluate(_session.Calendar.CurrentDate, club, _session.Roster,
                _tradeSent, _tradeReceived, TradeNegotiation(), _session.Difficulty, _session.League);
            if (!decision.Accepted)
            {
                ShowModal("트레이드 협상", decision.Message + "\n\n선수 조합을 바꿔 다시 제안할 수 있습니다.", "확인");
                return;
            }
            float delta = TradeMarket.PayrollDelta(_tradeSent, _tradeReceived);
            ShowConfirmModal("상대 구단 수락", club.Name + " 단장이 조건에 동의했습니다." +
                "\n보내기: " + TradeMarket.PlayerNames(_tradeSent) +
                "\n받기: " + TradeMarket.PlayerNames(_tradeReceived) +
                "\n연봉 변화: " + FormatSignedMoney(delta) + "\n교환을 확정하시겠습니까?", "확정", ConfirmTrade);
        }

        private void ConfirmTrade()
        {
            var joining = _tradeReceived.ToArray();
            var result = _session.Trades.Execute(_session.Calendar.CurrentDate, CurrentTradeClub, _session.Roster,
                _tradeSent, _tradeReceived, TradeNegotiation(), _session.Difficulty, _session);
            if (!result.Accepted)
            {
                ShowModal("트레이드 불가", result.Message, "확인");
                return;
            }
            ClearTradeSelection();
            _session.RosterManagement.ReviewAll(_session.Calendar.CurrentDate);
            string saved = QueueRecruitmentAutoSave();
            ShowTradeMarket();
            if (!TryShowJoiningCeremony(joining, saved))
                ShowModal("트레이드 완료", "선수 교환이 완료되었습니다. 양쪽 선수단과 연봉에 반영했습니다.\n\n계약은 유지되며 등번호는 새로 배정되고 감독이 선수단을 재편합니다." + saved, "확인");
        }

        private void ShowTradeHistory()
        {
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "TradeHistory", _panel,
                new Vector2(0.18f, 0.13f), new Vector2(0.82f, 0.87f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, "트레이드 거래 내역", 34, _white, 0.05f, 0.87f, 0.95f, 0.97f, true);
            var history = _session.Trades.History;
            if (history.Count == 0)
                TradeLabel(dialog.transform, "아직 성사된 거래가 없습니다.", 24, _muted, 0.05f, 0.50f, 0.95f, 0.65f);
            else
            {
                var content = RuntimeUI.ScrollArea(dialog.transform, "HistoryScroll",
                    new Vector2(0.05f, 0.14f), new Vector2(0.95f, 0.86f), Vector2.zero, Vector2.zero, Mathf.Max(500f, history.Count * 110f));
                for (int i = 0; i < history.Count; i++)
                {
                    var entry = history[history.Count - 1 - i];
                    float y = -i * 110f;
                    var row = RuntimeUI.Panel(content, "TradeRecord", _panel2,
                        new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 104f), new Vector2(0, y));
                    TradeLabel(row.transform, FormatDate(entry.Date) + "  /  " + entry.ClubName + "  /  연봉 " + FormatSignedMoney(entry.PayrollChangeEok),
                        22, _white, 0.02f, 0.62f, 0.98f, 0.98f, true);
                    TradeLabel(row.transform, "보냄: " + entry.Sent + "\n받음: " + entry.Received, 20, _muted, 0.02f, 0.05f, 0.98f, 0.62f);
                }
            }
            RuntimeUI.Button(dialog.transform, "닫기", _session.ClubColor, _white,
                new Vector2(0.80f, 0.035f), new Vector2(0.95f, 0.12f), Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}

