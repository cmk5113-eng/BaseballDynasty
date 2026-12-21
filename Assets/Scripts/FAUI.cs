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
        private int _faFilter;
        private FACandidate _faCandidate;
        private FAOffer _faDraft;
        private readonly List<PlayerData> _faProtected = new();
        private InputField _faYears, _faSalary, _faBonus, _faOption;
        private Text _faFeedback;
        private Text _faProtectionCount;

        private void OpenFAMarket()
        {
            _faFilter = 0;
            ShowFAMarket();
        }

        private void ShowFAMarket()
        {
            ClearScreen();
            RecordTutorial(TutorialAction.FA);
            var market = _session.FreeAgents;
            bool open = FAMarket.IsOpen(_session.Calendar.CurrentDate);
            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);
            DrawMainNavigation(sidebar.transform, MainSection.Roster, 4);

            var top = RuntimeUI.Panel(_screen.transform, "FATop", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(top.transform, "자유계약 선수 (FA)", 28, _white, 0.03f, 0f, 0.39f, 1f, true);
            TradeLabel(top.transform, FormatDate(_session.Calendar.CurrentDate), 24, _muted, 0.42f, 0f, 0.72f, 1f);
            RuntimeUI.Button(top.transform, "시장 복귀", _session.ClubColor, _white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, ShowTransferMarket);

            var main = RuntimeUI.Panel(_screen.transform, "FAMain", _bg,
                new Vector2(0.16f, 0), Vector2.one, Vector2.zero, new Vector2(0, -97));
            TradeLabel(main.transform, market.WindowYear + " FA 시장", 40, _white, 0.035f, 0.88f, 0.65f, 0.97f, true);
            TradeLabel(main.transform, open ? "계약 가능 · 12/1~다음 해 3/24" : "계약 기간 종료 · 12/1 재개 · 명단 열람 가능", 21, open ? _green : _muted, 0.035f, 0.83f, 0.75f, 0.88f);
            RuntimeUI.Button(main.transform, "FA 계약 내역", _panel2, _white,
                new Vector2(0.78f, 0.88f), new Vector2(0.965f, 0.96f), Vector2.zero, Vector2.zero, ShowFAHistory);
            AddMetricCard(main.transform, "공시 선수", market.DeclaredCount + "명", "미계약 " + market.Candidates.Count + "명", 0.035f, 0.70f, 0.255f, 0.81f);
            AddMetricCard(main.transform, "외부 영입", market.OwnAcquisitions + " / " + market.ExternalLimit, "내부 FA는 별도", 0.272f, 0.70f, 0.492f, 0.81f);
            AddMetricCard(main.transform, "보유 현금", FormatMoney(_session.Finance.CashEok), "계약금·보상금 재원", 0.509f, 0.70f, 0.729f, 0.81f);
            float cap = _session.Finance.GetDomesticCapPayroll(_session.Roster, market.WindowYear);
            float limit = LeagueEconomy.PayrollThreshold(market.WindowYear);
            AddMetricCard(main.transform, "국내 샐러리캡", FormatMoney(cap) + " / " + FormatMoney(limit),
                (cap > limit ? "초과 " + FormatMoney(cap - limit) : "잔여 " + FormatMoney(limit - cap)) + " · 상위 40명",
                0.746f, 0.70f, 0.965f, 0.81f);

            string[] tabs = { "전체", "내부 FA", "외부 FA" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int filter = i;
                float x = 0.035f + i * 0.16f;
                RuntimeUI.Button(main.transform, tabs[i], _faFilter == i ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.625f), new Vector2(x + 0.15f, 0.685f), Vector2.zero, Vector2.zero,
                    () => { _faFilter = filter; ShowFAMarket(); });
            }
            if (market.PendingCompensations.Count > 0)
                RuntimeUI.Button(main.transform, "보상 선택 대기 (" + market.PendingCompensations.Count + ")", _session.ClubColor, _white,
                    new Vector2(.53f,.625f),new Vector2(.965f,.685f),Vector2.zero,Vector2.zero,()=>ShowPendingFACompensation());
            else TradeLabel(main.transform, "A: 20명 보호 / B: 25명 보호 / C: 금전 보상", 19, _muted, 0.53f, 0.625f, 0.965f, 0.685f);
            var header = RuntimeUI.Panel(main.transform, "FAHeader", _panel2, new Vector2(0.035f, 0.56f), new Vector2(0.965f, 0.615f), Vector2.zero, Vector2.zero);
            TradeLabel(header.transform, "선수 / 포지션", 19, _muted, 0.025f, 0, 0.21f, 1, true);
            TradeLabel(header.transform, "원소속", 19, _muted, 0.23f, 0, 0.37f, 1, true);
            TradeLabel(header.transform, "등급", 19, _muted, 0.38f, 0, 0.44f, 1, true);
            TradeLabel(header.transform, "나이 / 연수", 19, _muted, 0.45f, 0, 0.57f, 1, true);
            TradeLabel(header.transform, "계약 만료일", 19, _muted, 0.58f, 0, 0.73f, 1, true);
            TradeLabel(header.transform, "희망 계약", 19, _muted, 0.74f, 0, 0.95f, 1, true);
            var rows = market.Candidates.FindAll(c => _faFilter == 0 || (_faFilter == 1 ? c.IsOwn : !c.IsOwn));
            var content = RuntimeUI.ScrollArea(main.transform, "FARows", new Vector2(0.035f, 0.055f), new Vector2(0.965f, 0.55f),
                Vector2.zero, Vector2.zero, Mathf.Max(430f, rows.Count * 64f));
            if (rows.Count == 0)
                TradeLabel(content, "현재 미계약 FA 선수가 없습니다. 다음 스토브리그에서 새 자격 선수가 공시됩니다.",
                    22, _muted, 0.025f, 0.80f, 0.95f, 1f);
            for (int i = 0; i < rows.Count; i++)
            {
                var c = rows[i];
                float y = -i * 64;
                var row = RuntimeUI.Button(content, "", i % 2 == 0 ? _panel : _panel2, _white,
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 60f), new Vector2(0, y), () => BeginFANegotiation(c));
                TradeLabel(row.transform, (_session.Injuries.IsUnavailable(c.Player, _session.Calendar.CurrentDate) ? "[부상] " : "") + c.Player.Name + "  " + c.Player.PrimaryPosition, 22, _white, 0.025f, 0, 0.22f, 1, true);
                TradeLabel(row.transform, market.OriginName(c, _session.ClubName), 18, _muted, 0.23f, 0, 0.37f, 1);
                TradeLabel(row.transform, c.Grade, 23, c.Grade == "A" ? new Color(1f, 0.79f, 0.35f) : c.Grade == "B" ? new Color(0.48f, 0.68f, 1f) : _muted,
                    0.38f, 0, 0.44f, 1, true);
                TradeLabel(row.transform, c.Player.Age + "세 / " + c.Player.ServiceSeasons + "년", 18, _muted, 0.45f, 0, 0.57f, 1);
                TradeLabel(row.transform, FAExpiry(c, market), 18, _muted, 0.58f, 0, 0.73f, 1);
                TradeLabel(row.transform, c.Asking.Years + "년 / " + FormatMoney(c.Asking.Maximum), 18, _white, 0.74f, 0, 0.90f, 1);
                TradeLabel(row.transform, open ? "협상 ▶" : "열람 ▶", 19, open ? _green : _muted, 0.90f, 0, 0.98f, 1);
            }
        }

        private static string FAExpiry(FACandidate c, FAMarket market) =>
            (c.PreviousContractEnd == DateTime.MinValue ? new DateTime(market.WindowYear - 1, 12, 1) : c.PreviousContractEnd).ToString("yyyy-MM-dd");

        private void BeginFANegotiation(FACandidate c)
        {
            _faCandidate = c;
            _faDraft = new FAOffer { Years = c.Asking.Years, SalaryEok = c.Asking.SalaryEok, BonusEok = c.Asking.BonusEok, OptionEok = c.Asking.OptionEok };
            _faProtected.Clear();
            if (!c.IsOwn) _faProtected.AddRange(_session.FreeAgents.RecommendedProtection(c));
            ShowFANegotiation();
        }

        private InputField FAField(Transform parent, string title, string value, float x, float width)
        {
            TradeLabel(parent, title, 20, _muted, x, 0.52f, x + width, 0.57f, true);
            var field = RuntimeUI.Input(parent, title, new Vector2(x, 0.425f), new Vector2(x + width, 0.515f), Vector2.zero, Vector2.zero);
            field.text = value;
            return field;
        }

        private void ShowFANegotiation()
        {
            CloseModal();
            var c = _faCandidate;
            var market = _session.FreeAgents;
            bool open = FAMarket.IsOpen(_session.Calendar.CurrentDate);
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "FANegotiation", _panel,
                new Vector2(0.13f, 0.07f), new Vector2(0.87f, 0.93f), Vector2.zero, Vector2.zero);
            var injury = _session.Injuries.Active(c.Player, _session.Calendar.CurrentDate);
            TradeLabel(dialog.transform, c.Player.Name + "  /  " + c.Grade + "등급 FA" + (injury == null ? "" : "  ·  부상"), 38, _white, 0.045f, 0.90f, 0.95f, 0.98f, true);
            var scout = _session.Staff.GetByRole(StaffRole.ScoutingDirector);
            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            string eval = c.IsOwn ? c.Player.GetVisibleSummary() : TradeMarket.ScoutSummary(c.Player, ScoutingData.FieldEvaluation(_session));
            TradeLabel(dialog.transform, market.OriginName(c, _session.ClubName) + "  ·  " + c.Player.PrimaryPosition + "  ·  " +
                c.Player.Age + "세  ·  만료일 " + FAExpiry(c, market) + "  ·  이전 연봉 " + FormatMoney(c.PreviousSalaryEok) + "  ·  " + (injury == null ? eval : injury.Diagnosis + " / 복귀 예정 " + injury.ExpectedReturn.ToString("M/d")),
                22, _muted, 0.045f, 0.84f, 0.95f, 0.90f);
            TradeLabel(dialog.transform, "선호: " + c.Preference + "  /  희망 " + FAMarket.OfferText(c.Asking) +
                "  /  최대 " + FormatMoney(c.Asking.Maximum), 22, _white, 0.045f, 0.77f, 0.95f, 0.84f, true);

            var bid = market.BestRivalBid(_session.Calendar.CurrentDate, c);
            string bidText = !open ? "FA 계약 기간 종료 · 12월 1일 재개" : bid == null ? "현재 경쟁 구단의 확인된 제안 없음" : bid.Club.Name + "의 제안: " + FAMarket.OfferText(bid.Offer);
            TradeLabel(dialog.transform, bidText + "\n특수능력: " + c.Player.SpecialSkillText + "\n" + PlayerAgent.Label(c.Player) + " / 단장: " + (gm == null ? "공석" : gm.Name + " / 협상 " + gm.GetGrade(gm.Negotiation)),
                21, _muted, 0.045f, 0.66f, 0.95f, 0.76f);
            TradeLabel(dialog.transform, open ? "계약 조건 제안  (단위: 억 원)" : "희망 계약 조건  (열람 전용 · 억 원)", 24, _white, 0.045f, 0.58f, 0.95f, 0.65f, true);

            _faYears = FAField(dialog.transform, "계약 기간 (년)", _faDraft.Years.ToString(CultureInfo.InvariantCulture), 0.045f, 0.18f);
            _faSalary = FAField(dialog.transform, "연봉", DecimalText(_faDraft.SalaryEok), 0.245f, 0.22f);
            _faBonus = FAField(dialog.transform, "일시 계약금", DecimalText(_faDraft.BonusEok), 0.485f, 0.22f);
            _faOption = FAField(dialog.transform, "연간 성과 옵션", DecimalText(_faDraft.OptionEok), 0.725f, 0.23f);
            _faFeedback = TradeLabel(dialog.transform, "", 21, _muted, 0.045f, 0.145f, 0.955f, 0.325f);
            TradeLabel(dialog.transform, "옵션: 시즌 1군 등록 145일 이상 및 기량 평가 B 이상이면 지급 (경기 기록 시스템 전 임시 기준)",
                19, _muted, 0.045f, 0.325f, 0.955f, 0.41f);
            foreach (var field in new[] { _faYears, _faSalary, _faBonus, _faOption })
            {
                field.interactable = open;
                field.onValueChanged.AddListener(_ => UpdateFAPreview());
            }
            if (open && !c.IsOwn && FAMarket.ProtectionLimit(c) > 0)
            {
                RuntimeUI.Button(dialog.transform, "보호선수 (" + _faProtected.Count + "명)", _panel2, _white,
                    new Vector2(0.045f, 0.045f), new Vector2(0.30f, 0.12f), Vector2.zero, Vector2.zero,
                    () => { if (ReadFAOffer()) ShowFAProtection(); });
            }
            RuntimeUI.Button(dialog.transform, open ? "협상 요청" : "계약 불가", open ? _session.ClubColor : _panel2, _white,
                new Vector2(0.60f, 0.045f), new Vector2(0.77f, 0.12f), Vector2.zero, Vector2.zero, ReviewFAOffer).interactable = open;
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.79f, 0.045f), new Vector2(0.955f, 0.12f), Vector2.zero, Vector2.zero, CloseModal);
            UpdateFAPreview();
        }

        private static string DecimalText(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);
        private static bool ParseFAAmount(string value, out float parsed)
            => float.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed);
        private bool ReadFAOffer()
        {
            if (!FAMarket.IsOpen(_session.Calendar.CurrentDate))
            {
                _faFeedback.text = FAMarket.ClosedMessage;
                return false;
            }
            if (!int.TryParse(_faYears.text, out int years) || years < 1 || years > 6 ||
                !ParseFAAmount(_faSalary.text, out float salary) || salary < RosterManagement.MinimumSalaryEok || salary > 1000f ||
                !ParseFAAmount(_faBonus.text, out float bonus) || bonus < 0 || bonus > 5000f ||
                !ParseFAAmount(_faOption.text, out float option) || option < 0 || option > salary)
            {
                _faFeedback.text = "1~6년, 연봉 0.33억 이상, 계약금 0 이상 및 연봉 이하의 연간 옵션을 입력하세요.";
                return false;
            }
            _faDraft = new FAOffer { Years = years, SalaryEok = salary, BonusEok = bonus, OptionEok = option };
            return true;
        }

        private void UpdateFAPreview()
        {
            if (!ReadFAOffer()) return;
            var comp = _session.FreeAgents.Compensation(_faCandidate, null, _faProtected);
            int year = _session.FreeAgents.WindowYear;
            float max = _session.Finance.GetDomesticCapPayroll(_session.Roster, year, true, comp.Player,
                _faDraft.SalaryEok + _faDraft.BonusEok / _faDraft.Years + _faDraft.OptionEok);
            float limit = LeagueEconomy.PayrollThreshold(year);
            _faFeedback.text = "보장 총액 " + FormatMoney(_faDraft.Guaranteed) + "  /  최대 총액 " + FormatMoney(_faDraft.Maximum) +
                "\n즉시 지출 " + FormatMoney(_faDraft.BonusEok + comp.CashEok) +
                "  (계약금 " + FormatMoney(_faDraft.BonusEok) + " + 예상 보상금 " + FormatMoney(comp.CashEok) + ")" +
                "\n예상 보상선수: " + (comp.Player == null ? "없음" : comp.Player.Name + " / " + comp.Player.PrimaryPosition) +
                "  ·  보상 방식은 원소속 단장이 결정" + "\n영입 후 샐러리캡(옵션 전액) " + FormatMoney(max) + " / " + FormatMoney(limit) +
                (max > limit ? " · 초과 " + FormatMoney(max - limit) : " · 잔여 " + FormatMoney(limit - max));
        }

        private void ReviewFAOffer()
        {
            if (!ReadFAOffer()) return;
            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            int negotiation = _session.Owner.EffectiveNegotiation(gm?.Negotiation ?? 50);
            var market = _session.FreeAgents;
            string rejection = market.Review(_session.Calendar.CurrentDate, _faCandidate, _faDraft, _faProtected, negotiation, _session.Difficulty);
            if (rejection != null)
            {
                _faFeedback.text = rejection;
                return;
            }
            var comp = market.Compensation(_faCandidate, null, _faProtected);
            ShowConfirmModal("FA 계약 제안 수락", _faCandidate.Player.Name + " 선수와 계약하시겠습니까?\n" +
                FAMarket.OfferText(_faDraft) + "\n즉시 지출 " + FormatMoney(_faDraft.BonusEok + comp.CashEok) +
                (comp.Player == null ? "" : "\n보상선수: " + comp.Player.Name), "확정", () =>
                {
                    string result = market.Sign(_session.Calendar.CurrentDate, _session.ClubName, _faCandidate, _faDraft, _faProtected, negotiation, _session.Difficulty);
                    if (result != null) { ShowFANegotiation(); _faFeedback.text = result; return; }
                    string playerName = _faCandidate.Player.Name;
                    _session.RosterManagement.ReviewOwn(_session.Calendar.CurrentDate);
                    RefreshPagePreservingScroll(ShowFAMarket);
                    ShowModal("FA 계약 완료", playerName + "의 계약과 선수단 이동, 계약금 및 보상금이 반영되었습니다.", "확인");
                });
        }

        private void ShowFAProtection()
        {
            CloseModal();
            var market = _session.FreeAgents;
            int limit = Math.Min(FAMarket.ProtectionLimit(_faCandidate), market.ProtectionPool().Count);
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "FAProtection", _panel,
                new Vector2(0.18f, 0.08f), new Vector2(0.82f, 0.92f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, "보호선수 명단", 36, _white, 0.05f, 0.88f, 0.95f, 0.97f, true);
            _faProtectionCount = TradeLabel(dialog.transform, "", 22, _muted, 0.05f, 0.81f, 0.95f, 0.88f);
            var pool = market.ProtectionPool();
            var content = RuntimeUI.ScrollArea(dialog.transform, "ProtectionList", new Vector2(0.05f, 0.15f), new Vector2(0.95f, 0.80f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, pool.Count * 58f));
            void RefreshCount() => _faProtectionCount.text = _faProtected.Count + " / " + limit + "명 선택  ·  미보호 선수는 원소속 구단의 보상선수 후보";
            RefreshCount();
            for (int i = 0; i < pool.Count; i++)
            {
                var player = pool[i];
                float y = -i * 58f;
                var row = RuntimeUI.Panel(content, "ProtectionRow", _panel2, new Vector2(0, 1), new Vector2(1, 1),
                    new Vector2(0, y - 54f), new Vector2(0, y));
                TradeLabel(row.transform, player.Name + "  " + player.PrimaryPosition + "  " + player.Age + "세  /  " + player.SalaryLabel +
                    "  /  " + player.GetVisibleSummary(), 20, _white, 0.025f, 0, 0.76f, 1);
                var b = RuntimeUI.Button(row.transform, _faProtected.Contains(player) ? "보호 중" : "미보호", _panel, _white,
                    new Vector2(0.79f, 0.06f), new Vector2(0.98f, 0.94f), Vector2.zero, Vector2.zero, null);
                var label = b.GetComponentInChildren<Text>();
                label.fontSize = 19;
                b.onClick.AddListener(() =>
                {
                    if (_faProtected.Contains(player)) _faProtected.Remove(player);
                    else if (_faProtected.Count < limit) _faProtected.Add(player);
                    else { _faProtectionCount.text = "이미 최대 인원입니다. 먼저 다른 선수의 보호를 해제하세요."; return; }
                    label.text = _faProtected.Contains(player) ? "보호 중" : "미보호";
                    RefreshCount();
                });
            }
            RuntimeUI.Button(dialog.transform, "단장 추천", _panel2, _white,
                new Vector2(0.05f, 0.035f), new Vector2(0.24f, 0.115f), Vector2.zero, Vector2.zero,
                () => { _faProtected.Clear(); _faProtected.AddRange(market.RecommendedProtection(_faCandidate)); ShowFAProtection(); });
            RuntimeUI.Button(dialog.transform, "명단 확정", _session.ClubColor, _white,
                new Vector2(0.73f, 0.035f), new Vector2(0.95f, 0.115f), Vector2.zero, Vector2.zero,
                () => { if (_faProtected.Count == limit) ShowFANegotiation(); else _faProtectionCount.text = limit + "명을 선택해야 합니다."; });
        }

        private void ShowPendingFACompensation(int index = 0)
        {
            var market = _session.FreeAgents;
            if (market.PendingCompensations.Count == 0) { ShowFAMarket(); return; }
            index = Math.Max(0, Math.Min(index, market.PendingCompensations.Count - 1));
            var pending = market.PendingCompensations[index];
            var dialog = RosterDialog("PendingFACompensation",.10f,.065f);
            TradeLabel(dialog.transform, pending.Entry.Player.Name + " FA 보상 선택", 36,_white,.035f,.91f,.965f,.985f,true);
            TradeLabel(dialog.transform,pending.Buyer.Name+" / "+pending.Entry.Grade+"등급 / 선택 기한 "+pending.Deadline.ToString("yyyy.MM.dd")+" · "+(index+1)+"/"+market.PendingCompensations.Count,22,_muted,.035f,.84f,.965f,.91f);
            TradeLabel(dialog.transform,"보상선수 1명 + "+FormatMoney(pending.PlayerCash)+" 또는 현금 "+FormatMoney(pending.CashOnly)+"\n미결정 시 기한 만료 후 단장이 결정 · 국내 정원 "+RosterManagement.DomesticCount(_session.Roster)+"/68",22,_white,.035f,.72f,.965f,.835f);
            void Select(PlayerData player)
            {
                var message=player == null ? "현금 "+FormatMoney(pending.CashOnly) : player.Name+" + "+FormatMoney(pending.PlayerCash);
                ShowConfirmModal("FA 보상 확정", message+"으로 결정하시겠습니까?","확정",()=>
                {
                    string error=market.ResolveCompensation(pending,player,_session.Calendar.CurrentDate);
                    if(error==null)
                    {
                        _session.RosterManagement.ReviewAll(_session.Calendar.CurrentDate);
                        ShowFAMarket(); ShowModal("보상 완료",message+AutoSaveReport(),"확인");
                    }
                    else ShowModal("보상 불가",error,"확인");
                });
            }
            var content=RuntimeUI.ScrollArea(dialog.transform,"CompensationCandidates",new Vector2(.035f,.16f),new Vector2(.965f,.71f),Vector2.zero,Vector2.zero,Mathf.Max(500f,pending.EligiblePlayers.Count*58f));
            int i=0;
            foreach(var p in pending.EligiblePlayers)
            {
                bool allowed=market.CanSelectCompensation(pending,p);
                var row=LeagueRow(content,i++,false,()=> { if(allowed) Select(p); else ShowModal("선택 불가","국내 선수 정원 또는 선수 상태를 확인하세요.","확인"); });
                LeagueColumns(row.transform,new[]{p.Name,p.PrimaryPosition,p.Age+"세",p.SalaryLabel,TradeMarket.ScoutSummary(p,ScoutingData.FieldEvaluation(_session)),allowed?"선택 ▶":"선택 불가"},new[]{0f,.18f,.25f,.33f,.43f,.83f,1f});
            }
            var prev=RuntimeUI.Button(dialog.transform,"이전",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.15f,.14f),Vector2.zero,Vector2.zero,()=>ShowPendingFACompensation(index-1));
            prev.interactable=index>0;
            var next=RuntimeUI.Button(dialog.transform,"다음",_panel2,_white,new Vector2(.17f,.025f),new Vector2(.285f,.14f),Vector2.zero,Vector2.zero,()=>ShowPendingFACompensation(index+1));
            next.interactable=index+1<market.PendingCompensations.Count;
            RuntimeUI.Button(dialog.transform,"현금 보상 선택",_session.ClubColor,_white,new Vector2(.31f,.025f),new Vector2(.65f,.14f),Vector2.zero,Vector2.zero,()=>Select(null));
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.67f,.025f),new Vector2(.965f,.14f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowFAHistory()
        {
            CloseModal();
            var history = _session.FreeAgents.History;
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "FAHistory", _panel,
                new Vector2(0.15f, 0.1f), new Vector2(0.85f, 0.9f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, "FA 계약 내역", 36, _white, 0.05f, 0.88f, 0.95f, 0.97f, true);
            var content = RuntimeUI.ScrollArea(dialog.transform, "FAHistoryScroll", new Vector2(0.05f, 0.14f), new Vector2(0.95f, 0.86f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, history.Count * 100f));
            if (history.Count == 0) TradeLabel(content, "아직 체결된 FA 계약이 없습니다.", 24, _muted, 0.025f, 0.82f, 0.95f, 1);
            for (int i = 0; i < history.Count; i++)
            {
                var h = history[history.Count - i - 1];
                float y = -i * 100f;
                var row = RuntimeUI.Panel(content, "FAHistoryRow", _panel2, new Vector2(0, 1), new Vector2(1, 1),
                    new Vector2(0, y - 94f), new Vector2(0, y));
                TradeLabel(row.transform, FormatDate(h.Date) + "  ·  " + h.Headline, 22, _white, 0.02f, 0.58f, 0.98f, 0.98f, true);
                TradeLabel(row.transform, h.Detail, 20, _muted, 0.02f, 0.03f, 0.98f, 0.58f);
            }
            RuntimeUI.Button(dialog.transform, "닫기", _session.ClubColor, _white,
                new Vector2(0.80f, 0.035f), new Vector2(0.95f, 0.12f), Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}
