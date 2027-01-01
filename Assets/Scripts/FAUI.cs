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
        private Action _faRefreshAfterContract;
        private FAOffer _faDraft;
        private readonly List<PlayerData> _faProtected = new();
        private InputField _faYears, _faSalary, _faBonus, _faOption;
        private Text _faFeedback;
        private Text _faProtectionCount;

        private void OpenFAMarket()
        {
            _faFilter = 0;
            // Reprice unsigned players in existing saves when returning to the market.
            // A tab switch or typing an offer never rerolls the market.
            _session.FreeAgents.RefreshMarketQuotes(_session.Calendar.CurrentDate, _session.League);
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
            var band = _session.Finance.GetDomesticCapBand(market.WindowYear);
            float limit = band.UpperEok;
            AddMetricCard(main.transform, "국내 샐러리캡", FormatMoney(cap) + " / " + FormatMoney(limit),
                "하한 " + FormatMoney(band.LowerEok) + " · " + (cap > limit ? "초과 " + FormatMoney(cap - limit) : cap < band.LowerEok ? "미달 " + FormatMoney(band.LowerEok - cap) : "정상"),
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
                TradeLabel(row.transform, (_session.Injuries.IsUnavailable(c.Player, _session.Calendar.CurrentDate) ? "[부상] " : "") + DisplayPlayerName(c.Player) + "  " + c.Player.PrimaryPosition, 22, _white, 0.025f, 0, 0.22f, 1, true);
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

        private void BeginFANegotiation(FACandidate c, Action refreshAfterContract = null)
        {
            _faRefreshAfterContract = refreshAfterContract;
            _faCandidate = c;
            _faDraft = new FAOffer { Years = c.Asking.Years, SalaryEok = c.Asking.SalaryEok, BonusEok = c.Asking.BonusEok, OptionEok = c.Asking.OptionEok, Terms = ContractRules.Clone(c.Asking.Terms) ?? new ContractTerms() };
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

        private void ShowFANegotiation() => ShowFANegotiation(null);

        private void ShowFANegotiation(string[] draftInput)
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
            TradeLabel(dialog.transform, DisplayPlayerName(c.Player) + "  /  " + c.Grade + "등급 FA" + (injury == null ? "" : "  ·  부상"), 38, _white, 0.045f, 0.90f, 0.70f, 0.98f, true);
            RuntimeUI.Button(dialog.transform, "커리어", _panel2, _white,
                new Vector2(.75f,.91f), new Vector2(.955f,.975f), Vector2.zero, Vector2.zero, () =>
                {
                    // Preserve even unfinished/invalid text, not just the last valid offer.
                    var input = new[] { _faYears.text, _faSalary.text, _faBonus.text, _faOption.text };
                    ShowCareerPlayer(c.Player, false, () => ShowFANegotiation(input));
                });
            var scout = _session.Staff.GetByRole(StaffRole.ScoutingDirector);
            var gm = _session.Staff.GetByRole(StaffRole.GeneralManager);
            string eval = c.IsOwn ? c.Player.GetVisibleSummary() : TradeMarket.ScoutSummary(c.Player, ScoutingData.FieldEvaluation(_session));
            TradeLabel(dialog.transform, market.OriginName(c, _session.ClubName) + "  ·  " + c.Player.PrimaryPosition + "  ·  " +
                c.Player.Age + "세  ·  만료일 " + FAExpiry(c, market) + "  ·  이전 연봉 " + FormatMoney(c.PreviousSalaryEok) + "  ·  " + (injury == null ? eval : injury.Diagnosis + " / 복귀 예정 " + injury.ExpectedReturn.ToString("M/d")),
                22, _muted, 0.045f, 0.84f, 0.95f, 0.90f);
            TradeLabel(dialog.transform, "야망: " + ContractRules.AmbitionLabel(c.Player) + " · " + c.Preference + " / 희망 " + c.Asking.Years + "년 · 최대 " + FormatMoney(c.Asking.Maximum), 22, _white, 0.045f, 0.77f, 0.95f, 0.84f, true);

            var bids = market.RivalBids(_session.Calendar.CurrentDate, c);
            var bid = bids.FirstOrDefault();
            string bidText = !open ? "FA 계약 기간 종료 · 12월 1일 재개" : bid == null ? "현재 경쟁 구단의 예상 제안 없음" :
                "경쟁 " + bids.Count + "개 구단 · 최고 " + bid.Club.Name + ((c.CounterBids?.Contains(bid) ?? false) ? " (재입찰)" : " (예상)") +
                " / 보장 " + FormatMoney(bid.Offer.Guaranteed);
            if (open) bidText += " · 재입찰 " + c.CounterRounds + "/" + FAMarket.MaxCounterRounds;
            var rivalLabel = TradeLabel(dialog.transform, bidText, 21, _white, .045f, .715f, bids.Count > 0 ? .755f : .95f, .76f, true);
            rivalLabel.resizeTextForBestFit = true; rivalLabel.resizeTextMinSize = 16; rivalLabel.resizeTextMaxSize = 21;
            if (bids.Count > 0)
                RuntimeUI.Button(dialog.transform, "경쟁 제안 " + bids.Count + "건", _panel2, _white,
                    new Vector2(.77f,.715f), new Vector2(.955f,.765f), Vector2.zero, Vector2.zero, () =>
                    {
                        var input = new[] { _faYears.text, _faSalary.text, _faBonus.text, _faOption.text };
                        ShowFARivalBids(c, bids, input);
                    });
            TradeLabel(dialog.transform, "특수능력: " + c.Player.SpecialSkillText + "\n" + PlayerAgent.Label(c.Player) + " / 단장: " + (gm == null ? "공석" : gm.Name + " / 협상 " + gm.GetGrade(gm.Negotiation)),
                20, _muted, .045f, .66f, .95f, .715f);
            TradeLabel(dialog.transform, open ? "계약 조건 제안  (단위: 억 원)" : "희망 계약 조건  (열람 전용 · 억 원)", 24, _white, 0.045f, 0.58f, 0.95f, 0.65f, true);

            _faYears = FAField(dialog.transform, "계약 기간 (년)", _faDraft.Years.ToString(CultureInfo.InvariantCulture), 0.045f, 0.18f);
            _faSalary = FAField(dialog.transform, "연봉", DecimalText(_faDraft.SalaryEok), 0.245f, 0.22f);
            _faBonus = FAField(dialog.transform, "일시 계약금", DecimalText(_faDraft.BonusEok), 0.485f, 0.22f);
            _faOption = FAField(dialog.transform, "연 등록 옵션", DecimalText(_faDraft.OptionEok), 0.725f, 0.23f);
            _faFeedback = TradeLabel(dialog.transform, "", 21, _muted, 0.045f, 0.145f, 0.955f, 0.325f);
            _faFeedback.resizeTextForBestFit = true; _faFeedback.resizeTextMinSize = 16; _faFeedback.resizeTextMaxSize = 21;
            TradeLabel(dialog.transform, "등록 145일 기본 옵션 · 세부 성과급 " + _faDraft.Terms.IncentiveTotal.ToString("0.00") + "억 / " + ContractRules.ExtensionLabel(_faDraft.Terms.Extension),
                19, _muted, 0.045f, 0.325f, 0.69f, 0.41f);
            RuntimeUI.Button(dialog.transform,"세부 조건",_session.ClubColor,_white,new Vector2(.71f,.33f),new Vector2(.955f,.41f),Vector2.zero,Vector2.zero,()=>
            {
                if(!ReadFAOffer())return;
                ShowContractTermsEditor(c.Player,_faDraft.Terms,_faDraft.SalaryEok,_faDraft.OptionEok,_faDraft.Years,
                    t=>{_faDraft.Terms=t;ShowFANegotiation();},ShowFANegotiation);
            }).interactable=open;
            var fields = new[] { _faYears, _faSalary, _faBonus, _faOption };
            if (draftInput != null)
                for (int i = 0; i < fields.Length; i++) fields[i].text = draftInput[i];
            foreach (var field in fields)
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

        private void ShowFARivalBids(FACandidate candidate, List<FABid> bids, string[] draftInput)
        {
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "FARivalBids", _panel,
                new Vector2(.13f,.07f), new Vector2(.87f,.93f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, DisplayPlayerName(candidate.Player) + " · 경쟁 제안 " + bids.Count + "건",
                34, _white, .045f,.90f,.95f,.98f,true);
            TradeLabel(dialog.transform, "선수 선호 조건을 반영한 순위 · 예상 제안은 확정 계약이 아닙니다.",
                21, _muted, .045f,.83f,.95f,.90f);
            var content = RuntimeUI.ScrollArea(dialog.transform, "RivalBidRows", new Vector2(.045f,.15f),
                new Vector2(.955f,.82f), Vector2.zero, Vector2.zero, Mathf.Max(500f,bids.Count*110f));
            for (int i = 0; i < bids.Count; i++)
            {
                var bid = bids[i];
                float y = -i * 110f;
                var row = RuntimeUI.Panel(content,"RivalBidRow",_panel2,new Vector2(0,1),new Vector2(1,1),
                    new Vector2(0,y-104f),new Vector2(0,y));
                bool actual = candidate.CounterBids?.Contains(bid) ?? false;
                TradeLabel(row.transform, (i == 0 ? "최고 제안 · " : "") + bid.Club.Name +
                    (actual ? " · 실제 재입찰" : " · 예상 제안"), 24,_white,.025f,.68f,.98f,.99f,true);
                int year = _session.FreeAgents.WindowYear;
                float capRoom = _session.Finance.GetDomesticCapBand(year).UpperEok -
                    _session.Finance.GetDomesticCapPayroll(bid.Club.Roster, year, true);
                TradeLabel(row.transform, bid.Club.Strategy + " / 우선 보강 " + bid.Club.PriorityPosition +
                    (RivalOperations.IsPriorityPosition(bid.Club,candidate.Player) ? " (일치)" : "") +
                    " · 샐캡 " + (capRoom < 0f ? "초과 " : "잔여 ") + FormatMoney(Math.Abs(capRoom)),
                    20,_muted,.025f,.37f,.98f,.68f);
                TradeLabel(row.transform, bid.Offer.Years + "년 · 연봉 " + FormatMoney(bid.Offer.SalaryEok) +
                    " / 보장 " + FormatMoney(bid.Offer.Guaranteed) + " / 최대 " + FormatMoney(bid.Offer.Maximum),
                    21,_white,.025f,.02f,.98f,.37f);
            }
            RuntimeUI.Button(dialog.transform,"협상으로 돌아가기",_session.ClubColor,_white,
                new Vector2(.67f,.035f),new Vector2(.955f,.12f),Vector2.zero,Vector2.zero,
                () => ShowFANegotiation(draftInput));
        }

        private static string DecimalText(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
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
                !ParseFAAmount(_faSalary.text, out float salary) || salary < LeagueEconomy.MinimumDomesticSalary(_session.FreeAgents.WindowYear) || salary > 1000f ||
                !ParseFAAmount(_faBonus.text, out float bonus) || bonus < 0 || bonus > 5000f ||
                !ParseFAAmount(_faOption.text, out float option) || option < 0 || option > salary)
            {
                _faFeedback.text = "1~6년, 연봉 " + LeagueEconomy.MinimumDomesticSalary(_session.FreeAgents.WindowYear).ToString("0.00") + "억 이상, 계약금 0 이상 및 연봉 이하의 연간 옵션을 입력하세요.";
                return false;
            }
            _faDraft = new FAOffer { Years = years, SalaryEok = salary, BonusEok = bonus, OptionEok = option, Terms = _faDraft.Terms ?? new ContractTerms() };
            return true;
        }

        private void UpdateFAPreview()
        {
            if (!ReadFAOffer()) return;
            string termsProblem=ContractRules.Validate(_faCandidate.Player,_faDraft.Terms,_faDraft.SalaryEok,_faDraft.OptionEok,_faDraft.Years,_session.FreeAgents.WindowYear);
            if(termsProblem!=null){_faFeedback.text=termsProblem;return;}
            var comp = _session.FreeAgents.Compensation(_faCandidate, null, _faProtected);
            int year = _session.FreeAgents.WindowYear;
            var capProjection = _session.Finance.GetDomesticCapSummary(_session.Roster, year, true, comp.Player,
                _faDraft.SalaryEok + _faDraft.BonusEok / _faDraft.Years + _faDraft.AnnualOptions, _faCandidate.Player);
            float max = capProjection.TotalEok;
            var band = _session.Finance.GetDomesticCapBand(year);
            float limit = band.UpperEok;
            float expectedOptions = SalaryNegotiationData.ExpectedAnnualOptions(_faCandidate.Player, _session.League, year, _faDraft.Terms, _faDraft.OptionEok);
            _faFeedback.text = "보장 총액 " + FormatMoney(_faDraft.Guaranteed) + "  /  최대 총액 " + FormatMoney(_faDraft.Maximum) + "  /  연간 예상 옵션 " + ExactEok(expectedOptions) +
                "\n즉시 지출 " + FormatMoney(_faDraft.BonusEok + comp.CashEok) +
                "  (계약금 " + FormatMoney(_faDraft.BonusEok) + " + 예상 보상금 " + FormatMoney(comp.CashEok) + ")" +
                "\n예상 보상선수: " + (comp.Player == null ? "없음" : comp.Player.Name + " / " + comp.Player.PrimaryPosition) +
                "  ·  보상 방식은 원소속 단장이 결정" + "\n영입 후 샐러리캡(옵션 전액) " + FormatMoney(max) + " / " + FormatMoney(limit) +
                " · 하한 " + FormatMoney(band.LowerEok) +
                (max > limit ? " · 초과 " + FormatMoney(max - limit) : max < band.LowerEok ? " · 미달 " + FormatMoney(band.LowerEok - max) : " · 잔여 " + FormatMoney(limit - max)) +
                (capProjection.ExemptEok > 0f ? "\n예외 선수 " + capProjection.ExemptName + " · " + FormatMoney(capProjection.ExemptEok) + " 제외" : "");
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
            ShowConfirmModal("FA 최종 제안 제출", _faCandidate.Player.Name + " 선수에게 최종 조건을 제시하시겠습니까?\nAI 구단이 재입찰할 수 있습니다.\n" +
                FAMarket.OfferText(_faDraft) + "\n즉시 지출 " + FormatMoney(_faDraft.BonusEok + comp.CashEok) +
                (comp.Player == null ? "" : "\n보상선수: " + comp.Player.Name), "확정", () =>
                {
                    bool newSigning = !_faCandidate.IsOwn;
                    var joining = _faCandidate.Player;
                    int counterBefore = _faCandidate.CounterRounds;
                    string result = market.Sign(_session.Calendar.CurrentDate, _session.ClubName, _faCandidate, _faDraft, _faProtected, negotiation, _session.Difficulty);
                    if (result != null)
                    {
                        if (_faCandidate.CounterRounds != counterBefore) QueueRecruitmentAutoSave(false); // persist a real counteroffer
                        ShowFANegotiation();
                        _faFeedback.text = result;
                        return;
                    }
                    string playerName = _faCandidate.Player.Name;
                    _session.RosterManagement.ReviewOwn(_session.Calendar.CurrentDate);
                    string saved=QueueRecruitmentAutoSave();
                    RefreshPagePreservingScroll(_faRefreshAfterContract ?? (Action)ShowFAMarket);
                    _faRefreshAfterContract=null;
                    if (!newSigning || !TryShowJoiningCeremony(new[] { joining }, saved))
                        ShowModal("FA 계약 완료", playerName + "의 계약과 선수단 이동, 계약금 및 보상금이 반영되었습니다." + saved, "확인");
                });
        }

        private InputField ContractInput(Transform parent,float value,float left,float bottom,float right,float top,Action<float> update)
        {
            var field=RuntimeUI.Input(parent,"값",new Vector2(left,bottom),new Vector2(right,top),Vector2.zero,Vector2.zero);
            field.text=float.IsNaN(value)?"":value.ToString("0.###",CultureInfo.InvariantCulture);
            field.onValueChanged.AddListener(v=>
            {
                bool valid=float.TryParse(v,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out float n)&&!float.IsNaN(n)&&!float.IsInfinity(n);
                update(valid?n:float.NaN);
            });
            return field;
        }

        private void ShowContractMetricPicker(PlayerData player,Action<ContractMetric> selected,Action back)
        {
            var dialog=RosterDialog("ContractMetricPicker",.17f,.07f);
            TradeLabel(dialog.transform,"성과 지표 선택",35,_white,.035f,.91f,.965f,.985f,true);
            TradeLabel(dialog.transform,"수상 및 타이틀 · 클래식 스탯 · 투타 유형에 맞는 지표",21,_muted,.035f,.83f,.965f,.905f);
            var metrics=ContractRules.Metrics(player);
            var content=RuntimeUI.ScrollArea(dialog.transform,"ContractMetricRows",new Vector2(.035f,.12f),new Vector2(.965f,.81f),Vector2.zero,Vector2.zero,Mathf.Max(500f,metrics.Length*60f));
            for(int i=0;i<metrics.Length;i++)
            {
                var m=metrics[i];float y=-i*60f;
                RuntimeUI.Button(content,ContractRules.MetricLabel(m),_panel2,_white,new Vector2(0,1),new Vector2(1,1),new Vector2(0,y-55f),new Vector2(0,y),()=>selected(m));
            }
            RuntimeUI.Button(dialog.transform,"취소",_panel2,_white,new Vector2(.70f,.025f),new Vector2(.965f,.095f),Vector2.zero,Vector2.zero,back);
        }

        private void ShowContractTermsEditor(PlayerData player,ContractTerms current,float salary,float baseOption,int years,Action<ContractTerms> apply,Action cancel)
        {
            var draft=ContractRules.Clone(current)??new ContractTerms();
            void Draw()
            {
                var dialog=RosterDialog("ContractTerms",.095f,.035f);
                TradeLabel(dialog.transform,DisplayPlayerName(player)+" · 세부 계약 조건",35,_white,.035f,.925f,.965f,.99f,true);
                TradeLabel(dialog.transform,"야망 "+ContractRules.AmbitionLabel(player)+" · 연봉 "+ExactEok(salary)+" · 등록 옵션 "+ExactEok(baseOption)+
                    " · 세부 성과급은 연봉 이하 한도",20,_muted,.035f,.86f,.965f,.92f);
                RuntimeUI.Button(dialog.transform,"주전 약속: "+(draft.StarterPromise?"수락":"없음"),draft.StarterPromise?_session.ClubColor:_panel2,_white,
                    new Vector2(.035f,.785f),new Vector2(.48f,.85f),Vector2.zero,Vector2.zero,()=>{draft.StarterPromise=!draft.StarterPromise;Draw();});
                RuntimeUI.Button(dialog.transform,"계약 기간 내 우승 약속: "+(draft.ChampionshipPromise?"수락":"없음"),draft.ChampionshipPromise?_session.ClubColor:_panel2,_white,
                    new Vector2(.50f,.785f),new Vector2(.965f,.85f),Vector2.zero,Vector2.zero,()=>{draft.ChampionshipPromise=!draft.ChampionshipPromise;Draw();});
                RuntimeUI.Button(dialog.transform,"연장: "+ContractRules.ExtensionLabel(draft.Extension),_panel2,_white,
                    new Vector2(.035f,.71f),new Vector2(.34f,.775f),Vector2.zero,Vector2.zero,()=>
                    {
                        draft.Extension=(ContractExtensionKind)(((int)draft.Extension+1)%5);
                        if(draft.Extension!=ContractExtensionKind.None&&(draft.ExtensionSalaryEok<=0f||float.IsNaN(draft.ExtensionSalaryEok)))draft.ExtensionSalaryEok=salary;
                        if(draft.Extension==ContractExtensionKind.Performance&&!ContractRules.ValidMetric(player,draft.ExtensionMetric,draft.ExtensionThreshold))
                        {draft.ExtensionMetric=ContractMetric.Games;draft.ExtensionThreshold=ContractRules.DefaultThreshold(ContractMetric.Games,player);}
                        Draw();
                    });
                if(draft.Extension!=ContractExtensionKind.None)
                {
                    TradeLabel(dialog.transform,"+1년 연봉(억)",19,_muted,.35f,.71f,.49f,.775f);
                    ContractInput(dialog.transform,draft.ExtensionSalaryEok,.49f,.71f,.63f,.775f,v=>draft.ExtensionSalaryEok=v);
                    if(draft.Extension==ContractExtensionKind.Performance)
                    {
                        RuntimeUI.Button(dialog.transform,ContractRules.MetricLabel(draft.ExtensionMetric),_panel2,_white,
                            new Vector2(.645f,.71f),new Vector2(.83f,.775f),Vector2.zero,Vector2.zero,()=>
                                ShowContractMetricPicker(player,m=>{draft.ExtensionMetric=m;draft.ExtensionThreshold=ContractRules.DefaultThreshold(m,player);Draw();},Draw));
                        if(!ContractRules.IsAward(draft.ExtensionMetric))
                            ContractInput(dialog.transform,draft.ExtensionThreshold,.84f,.71f,.965f,.775f,v=>draft.ExtensionThreshold=v);
                        else TradeLabel(dialog.transform,"달성",19,_muted,.84f,.71f,.965f,.775f);
                    }
                    else TradeLabel(dialog.transform,"최종 보장연도 12월 결산 시 판정",19,_muted,.65f,.71f,.965f,.775f);
                }
                TradeLabel(dialog.transform,"매년 성과급 지급 기준",23,_white,.035f,.645f,.42f,.705f,true);
                TradeLabel(dialog.transform,"수상 / 기준 수치(이상·이하) / 금액(억)",18,_muted,.43f,.645f,.78f,.705f);
                RuntimeUI.Button(dialog.transform,"+ 성과급",_panel2,_white,new Vector2(.80f,.645f),new Vector2(.965f,.705f),Vector2.zero,Vector2.zero,()=>
                {
                    if(draft.Incentives.Count>=6)return;
                    var unused=ContractRules.Metrics(player).Where(m=>draft.Incentives.All(v=>v.Metric!=m)).ToArray();
                    if(unused.Length==0)return;
                    var m=unused[0];draft.Incentives.Add(new ContractIncentive{Metric=m,Threshold=ContractRules.DefaultThreshold(m,player),AmountEok=Math.Max(.01f,Math.Min(1f,salary*.1f))});Draw();
                }).interactable=draft.Incentives.Count<6;
                for(int i=0;i<draft.Incentives.Count;i++)
                {
                    var clause=draft.Incentives[i];
                    float top=.635f-i*.073f,bottom=top-.063f;
                    RuntimeUI.Button(dialog.transform,ContractRules.MetricLabel(clause.Metric),_panel2,_white,new Vector2(.035f,bottom),new Vector2(.32f,top),Vector2.zero,Vector2.zero,()=>
                        ShowContractMetricPicker(player,m=>{clause.Metric=m;clause.Threshold=ContractRules.DefaultThreshold(m,player);Draw();},Draw));
                    if(ContractRules.IsAward(clause.Metric))TradeLabel(dialog.transform,"달성",20,_muted,.34f,bottom,.56f,top);
                    else
                    {
                        ContractInput(dialog.transform,clause.Threshold,.34f,bottom,.49f,top,v=>clause.Threshold=v);
                        TradeLabel(dialog.transform,ContractRules.LowIsBetter(clause.Metric)?"이하":"이상",18,_muted,.50f,bottom,.57f,top);
                    }
                    ContractInput(dialog.transform,clause.AmountEok,.59f,bottom,.79f,top,v=>clause.AmountEok=v);
                    RuntimeUI.Button(dialog.transform,"삭제",_panel2,_white,new Vector2(.81f,bottom),new Vector2(.965f,top),Vector2.zero,Vector2.zero,()=>{draft.Incentives.Remove(clause);Draw();});
                }
                var notice=TradeLabel(dialog.transform,"동일 지표 중복 불가 · 비율 성적은 규정 타석/이닝 · 약속 불이행 시 불만 발생",19,_muted,.035f,.105f,.965f,.18f);
                var save=RuntimeUI.Button(dialog.transform,"조건 적용",_session.ClubColor,_white,new Vector2(.035f,.025f),new Vector2(.48f,.095f),Vector2.zero,Vector2.zero,()=>
                {
                    var problem=ContractRules.Validate(player,draft,salary,baseOption,years,player.RenewalPendingSeason>0?player.RenewalPendingSeason:_session.FreeAgents.WindowYear);
                    if(problem!=null){notice.text=problem;return;}
                    apply(ContractRules.Clone(draft));
                });
                RuntimeUI.Button(dialog.transform,"취소",_panel2,_white,new Vector2(.51f,.025f),new Vector2(.965f,.095f),Vector2.zero,Vector2.zero,cancel);
            }
            Draw();
        }

        private void ShowContractOptionCenter()
        {
            var date=_session.Calendar.CurrentDate;
            var dialog=RosterDialog("ContractOptionCenter",.10f,.06f);
            TradeLabel(dialog.transform,"계약 연장 옵션 관리",35,_white,.035f,.91f,.965f,.985f,true);
            TradeLabel(dialog.transform,"최종 보장 시즌 종료 전에 구단·상호 옵션 결정 / 12월 1일 결산 / 미결정 구단 옵션은 미행사",20,_muted,.035f,.83f,.965f,.905f);
            var rows=RosterManagement.Players(_session.Roster).Where(p=>p.ContractDetails?.Terms!=null&&
                p.ContractDetails.Terms.Extension!=ContractExtensionKind.None&&p.ContractYears>0)
                .OrderBy(p=>p.ContractDetails.ExtensionResolved).ThenBy(p=>p.ContractYears).ThenBy(p=>p.Name).ToList();
            float[] bounds={0,.20f,.35f,.55f,.69f,.84f,1f};
            var content=CareerTable(dialog.transform,new[]{"선수","남은 기간","연장 유형","연장 연봉","결정","기한"},bounds,rows.Count,.81f);
            for(int i=0;i<rows.Count;i++)
            {
                var p=rows[i];var d=p.ContractDetails;
                LeagueColumns(LeagueRow(content,i,ContractRules.DecisionProblem(p,date)==null,()=>ShowPlayerContract(p,RememberModalScroll(ShowContractOptionCenter))).transform,
                    new[]{p.Name,p.ContractYears+"년",ContractRules.ExtensionLabel(d.Terms.Extension),ExactEok(d.Terms.ExtensionSalaryEok),
                    d.ExtensionResolved?(d.ExtensionExercised?"행사 완료":"미행사"):d.ClubOptionDecision>0?"행사":d.ClubOptionDecision<0?"미행사":"미결정/자동",
                    d.GuaranteedEndSeason+"년 11/30"},bounds);
            }
            if(rows.Count==0)TradeLabel(content,"연장 옵션이 포함된 활동 계약이 없습니다.",23,_muted,.035f,.83f,.965f,.99f);
            RuntimeUI.Button(dialog.transform,"연봉 협상",_panel2,_white,new Vector2(.73f,.025f),new Vector2(.965f,.095f),Vector2.zero,Vector2.zero,ShowRenewalList);
        }

        private void ShowPlayerContract(PlayerData player,Action back)
        {
            var date=_session.Calendar.CurrentDate;
            var d=player.ContractDetails;
            var dialog=RosterDialog("PlayerContract",.12f,.06f);
            TradeLabel(dialog.transform,DisplayPlayerName(player)+" · 계약 및 야망",35,_white,.035f,.91f,.965f,.985f,true);
            TradeLabel(dialog.transform,"야망 "+ContractRules.AmbitionLabel(player)+" · 만족 "+ContractRules.AmbitionStatus(player)+
                " / "+(player.Ambition?.LastReport??"시즌 평가 전"),22,_muted,.035f,.83f,.965f,.905f);
            AddMetricCard(dialog.transform,"보장 잔여 기간",player.ContractYears>0?player.ContractYears+"년":"만료",player.SalaryLabel,.035f,.70f,.33f,.82f);
            AddMetricCard(dialog.transform,"연간 성과급 한도",ExactEok(player.FAAnnualOptionEok),"실제 조건 충족 시 지급",.35f,.70f,.65f,.82f);
            AddMetricCard(dialog.transform,"연장 옵션",d?.Terms==null?"없음":ContractRules.ExtensionLabel(d.Terms.Extension),
                d?.Terms==null||d.Terms.Extension==ContractExtensionKind.None?"-":ExactEok(d.Terms.ExtensionSalaryEok)+" / 1년",.67f,.70f,.965f,.82f);
            var text=new System.Collections.Generic.List<string>();
            if(d?.Terms==null)
                text.Add(player.FAAnnualOptionEok>0?"기존 계약: 등록일 및 기존 기량 기준 성과 옵션":"별도로 체결된 세부 조건이 없습니다.");
            else
            {
                text.Add("보장 계약: "+d.StartSeason+"~"+d.GuaranteedEndSeason+"년"+(d.ExtensionExercised?" · +1년 연장 행사":""));
                text.Add("주전 약속: "+(d.Terms.StarterPromise?"약속 있음":"없음")+"  /  우승 약속: "+(d.Terms.ChampionshipPromise?(d.ChampionshipAchieved?"달성":"진행 중"):"없음"));
                if(d.BaseOptionEok>0f)text.Add("등록 145일: "+ExactEok(d.BaseOptionEok));
                foreach(var x in d.Terms.Incentives)text.Add(ContractRules.ConditionLabel(x.Metric,x.Threshold)+" · "+ExactEok(x.AmountEok));
                if(d.Terms.Extension!=ContractExtensionKind.None)
                {
                    text.Add("연장: "+ContractRules.ExtensionLabel(d.Terms.Extension)+(d.Terms.Extension==ContractExtensionKind.Performance?
                        " / "+ContractRules.ConditionLabel(d.Terms.ExtensionMetric,d.Terms.ExtensionThreshold):""));
                    text.Add(d.ExtensionResolved?d.ExtensionReport:"구단 결정: "+(d.ClubOptionDecision>0?"행사":d.ClubOptionDecision<0?"미행사":"미결정"));
                }
                foreach(var result in d.Results.AsEnumerable().Reverse())text.Add(result.Season+"년 정산: "+ExactEok(result.PaidEok)+"\n"+result.Report);
            }
            var report=RuntimeUI.ScrollArea(dialog.transform,"ContractReport",new Vector2(.035f,.17f),new Vector2(.965f,.68f),Vector2.zero,Vector2.zero,Mathf.Max(500f,text.Sum(line=>Mathf.Max(2,Mathf.CeilToInt(line.Length/48f)))*34f));
            RuntimeUI.Label(report,string.Join("\n\n",text),23,_white,TextAnchor.UpperLeft,FontStyle.Normal,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            bool own=_session.RosterManagement.Owns(player);
            string problem=ContractRules.DecisionProblem(player,date);
            if(own&&problem==null)
            {
                RuntimeUI.Button(dialog.transform,"연장 행사",_session.ClubColor,_white,new Vector2(.035f,.035f),new Vector2(.32f,.12f),Vector2.zero,Vector2.zero,()=>
                {
                    ShowConfirmModal("연장 옵션 결정","최종 시즌 결산에 연장 의사를 반영합니다. 상호 옵션은 선수도 동의해야 합니다.","행사",()=>
                    {ContractRules.Decide(player,date,true);AutoSaveReport();ShowPlayerContract(player,back);});
                });
                RuntimeUI.Button(dialog.transform,"연장 미행사",_panel2,_white,new Vector2(.34f,.035f),new Vector2(.62f,.12f),Vector2.zero,Vector2.zero,()=>
                    {ContractRules.Decide(player,date,false);AutoSaveReport();ShowPlayerContract(player,back);});
            }
            else TradeLabel(dialog.transform,problem??"타구단 옵션은 열람만 가능합니다.",19,_muted,.035f,.035f,.65f,.12f);
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.69f,.035f),new Vector2(.965f,.12f),Vector2.zero,Vector2.zero,back??(Action)CloseModal);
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
                TradeLabel(row.transform, DisplayPlayerName(player) + "  " + player.PrimaryPosition + "  " + player.Age + "세  /  " + player.SalaryLabel +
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
                        string saved = QueueRecruitmentAutoSave();
                        ShowFAMarket();
                        if (player == null || !TryShowJoiningCeremony(new[] { player }, saved))
                            ShowModal("보상 완료", message + saved, "확인");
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
                LeagueColumns(row.transform,new[]{DisplayPlayerName(p),p.PrimaryPosition,p.Age+"세",p.SalaryLabel,TradeMarket.ScoutSummary(p,ScoutingData.FieldEvaluation(_session)),allowed?"선택 ▶":"선택 불가"},new[]{0f,.18f,.25f,.33f,.43f,.83f,1f});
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


