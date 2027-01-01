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
        private int RosterNegotiation => _session.Owner.EffectiveNegotiation(_session.Staff.GetByRole(StaffRole.GeneralManager)?.Negotiation ?? 50);
        private static string ExactEok(float value) => value.ToString("0.00", CultureInfo.InvariantCulture) + "억";

        private GameObject RosterDialog(string name, float left = 0.18f, float bottom = 0.12f)
        {
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            return RuntimeUI.Panel(_modalLayer.transform, name, _panel, new Vector2(left, bottom),
                new Vector2(1f - left, 1f - bottom), Vector2.zero, Vector2.zero);
        }

        private void ShowRosterControl()
        {
            var management = _session.RosterManagement;
            var dialog = RosterDialog("RosterControl");
            var manager = _session.Staff.GetByRole(StaffRole.Manager);
            var development = _session.Staff.GetByRole(StaffRole.DevelopmentDirector);
            TradeLabel(dialog.transform, "선수단 운영", 36, _white, 0.05f, 0.88f, 0.59f, 0.97f, true);
            RuntimeUI.Button(dialog.transform,"감독과 상담하기",_session.ClubColor,_white,new Vector2(.61f,.885f),
                new Vector2(.95f,.97f),Vector2.zero,Vector2.zero,OpenManagerConsultation);
            TradeLabel(dialog.transform, "감독: " + (manager == null ? "공석 / 대행 체제" : manager.Name + "  평가 " + manager.GetGrade(manager.PlayerEvaluation)) +
                "  ·  육성팀장: " + (development == null ? "공석" : development.Name + "  육성 " + development.GetGrade(development.Development)),
                24, _muted, 0.05f, 0.80f, 0.95f, 0.88f);
            AddMetricCard(dialog.transform, "1군 등록", _session.Roster.FirstTeam.Count + " / " + RosterManagement.FirstTeamLimit(_session.Calendar.CurrentDate),
                "감독이 편성", 0.05f, 0.64f, 0.33f, 0.78f);
            AddMetricCard(dialog.transform, "국내 선수", RosterManagement.DomesticCount(_session.Roster) + " / 68", "국내 소속 선수", 0.36f, 0.64f, 0.64f, 0.78f);
            AddMetricCard(dialog.transform, "연봉 협상", management.PendingCount + "명", "만료 계약 대상", 0.67f, 0.64f, 0.95f, 0.78f);
            TradeLabel(dialog.transform, "구단 육성 방침", 26, _white, 0.05f, 0.55f, 0.95f, 0.63f, true);
            var policies = new[] { DevelopmentPolicy.Balanced, DevelopmentPolicy.Youth, DevelopmentPolicy.Recovery };
            string[] notes = { "표준 훈련과 피로 관리", "젊은 선수 성장 및 기회 확대", "피로 회복과 기량 유지 우선" };
            for (int i = 0; i < policies.Length; i++)
            {
                var selected = policies[i];
                float x = 0.05f + i * 0.305f;
                RuntimeUI.Button(dialog.transform, RosterManagement.PolicyLabel(selected), management.Policy == selected ? _session.ClubColor : _panel2, _white,
                    new Vector2(x, 0.44f), new Vector2(x + 0.285f, 0.54f), Vector2.zero, Vector2.zero,
                    () => { management.Policy = selected; ShowRosterControl(); });
                TradeLabel(dialog.transform, notes[i], 18, _muted, x, 0.36f, x + 0.285f, 0.44f);
            }
            TradeLabel(dialog.transform,"감독이 기량·피로·포지션에 따라 1군을 구성합니다.",21,_muted,.05f,.23f,.57f,.34f);
            SupportButton(dialog.transform,"특별 지원 / 전지훈련",.59f,.24f,.95f,.33f,()=>OpenPremiumSupportCenter(0,ShowRosterControl));
            RuntimeUI.Button(dialog.transform, "감독 재편 요청", _session.ClubColor, _white,
                new Vector2(0.05f, 0.12f), new Vector2(0.33f, 0.22f), Vector2.zero, Vector2.zero, () =>
                {
                    string result = management.ReviewOwn(_session.Calendar.CurrentDate);
                    RefreshPagePreservingScroll(ShowRoster);
                    ShowModal("감독 보고", result, "확인");
                });
            RuntimeUI.Button(dialog.transform, "연봉 협상 목록", _panel2, _white,
                new Vector2(0.36f, 0.12f), new Vector2(0.64f, 0.22f), Vector2.zero, Vector2.zero, ShowRenewalList);
            RuntimeUI.Button(dialog.transform, "운영 기록", _panel2, _white,
                new Vector2(0.67f, 0.12f), new Vector2(0.95f, 0.22f), Vector2.zero, Vector2.zero, ShowRosterHistory);
            RuntimeUI.Button(dialog.transform, "퓨처스리그", _panel2, _white,
                new Vector2(0.05f, 0.025f), new Vector2(0.33f, 0.10f), Vector2.zero, Vector2.zero, OpenFutures);
            RuntimeUI.Button(dialog.transform, "육성 센터", _panel2, _white,
                new Vector2(0.36f, 0.025f), new Vector2(0.57f, 0.10f), Vector2.zero, Vector2.zero, OpenDevelopmentCenter);
            RuntimeUI.Button(dialog.transform, "팀 문화", _panel2, _white,
                new Vector2(.59f,.025f), new Vector2(.75f,.10f), Vector2.zero,Vector2.zero, OpenCultureCenter);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.77f, 0.025f), new Vector2(0.95f, 0.10f), Vector2.zero, Vector2.zero, () => RefreshPagePreservingScroll(ShowRoster));
        }

        private void ShowFieldingTraining(PlayerData p,Action back,string notice="")
        {
            var s=_session;var management=s.RosterManagement;
            if(!management.Owns(p)||p.IsPitcher||p.Retired){(back??(Action)CloseModal)();return;}
            var dialog=RosterDialog("FieldingTraining",.09f,.06f);
            TradeLabel(dialog.transform,DisplayPlayerName(p)+" · 수비 포지션 훈련",36,_white,.035f,.91f,.965f,.985f,true);
            string current=FieldingAptitude.HasTraining(p)?p.FieldingTrainingPosition+" 훈련 중 · 다음 "+FieldingAptitude.NextGrade(p,p.FieldingTrainingPosition)+" / "+FieldingAptitude.ProgressPercent(p,p.FieldingTrainingPosition)+"%":"지정된 포지션 없음";
            if(FieldingAptitude.HasTraining(p))
            {
                var date=s.Calendar.CurrentDate;
                if(s.Injuries.IsUnavailable(p,date))current+=" · 재활 중";
                else if(p.TrainingFatigue>=75f)current+=" · 피로 회복 중";
                else if(MilitaryRules.IsServing(p,date)&&!p.MilitarySangmu)current+=" · 군 복무 중";
                else if(p.ContractYears<=0)current+=" · 계약 대기";
            }
            TradeLabel(dialog.transform,p.PrimaryPosition+" · "+p.Age+"세 / "+current,25,_white,.035f,.84f,.965f,.905f);
            TradeLabel(dialog.transform,"외야 호환: LF/RF 교차 및 CF→코너 1등급, 코너→CF 2등급 하락.\n훈련은 건강한 기간에만 진행하며 타격 성장 시간이 줄고 피로가 늘어납니다. A등급까지 습득 가능.",20,_muted,.035f,.735f,.965f,.84f);
            float[] bounds={0,.13f,.26f,.43f,.57f,.76f,1f};
            var content=CareerTable(dialog.transform,new[]{"포지션","현재 등급","적성 구분","다음 등급","진척","훈련 요청"},bounds,FieldingAptitude.Positions.Length,.715f);
            for(int i=0;i<FieldingAptitude.Positions.Length;i++)
            {
                string pos=FieldingAptitude.Positions[i];
                int grade=FieldingAptitude.Grade(p,pos);
                bool active=FieldingAptitude.HasTraining(p)&&p.FieldingTrainingPosition==pos;
                bool trainable=FieldingAptitude.CanTrain(p,pos);
                string type=grade==0?"미숙련":p.PrimaryPosition==pos?"주 포지션":FieldingAptitude.Derived(p,pos)?"외야 호환":"등록 적성";
                var row=LeagueRow(content,i,active);
                LeagueColumns(row.transform,new[]{pos,FieldingAptitude.Label(grade),type,FieldingAptitude.NextGrade(p,pos),
                    trainable?FieldingAptitude.ProgressPercent(p,pos)+"%":"-",""},bounds,false,active?_green:_white);
                if(active||!trainable)
                    TradeLabel(row.transform,active?"훈련 중":"완료",20,active?_green:_muted,bounds[5]+.01f,0,bounds[6]-.01f,1);
                else
                    ScoutRowAction(row.transform,"이 포지션 훈련",bounds[5],bounds[6],()=>{
                        string error=management.SetFieldingTraining(p,pos,s.Calendar.CurrentDate);
                        ShowFieldingTraining(p,back,error??(pos+" 수비 훈련 요청"+AutoSaveReport()));
                    });
            }
            var stop=RuntimeUI.Button(dialog.transform,"수비 훈련 중단",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.255f,.10f),
                Vector2.zero,Vector2.zero,()=>{
                    string error=management.SetFieldingTraining(p,null,s.Calendar.CurrentDate);
                    ShowFieldingTraining(p,back,error??("훈련 중단 · 기존 진척 보존"+AutoSaveReport()));
                });
            stop.interactable=FieldingAptitude.HasTraining(p);
            TradeLabel(dialog.transform,string.IsNullOrEmpty(notice)?"훈련 위치를 바꿔도 기존 진척은 유지됩니다.":notice,19,_muted,.27f,.025f,.745f,.10f);
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.76f,.025f),new Vector2(.965f,.10f),
                Vector2.zero,Vector2.zero,back??(Action)CloseModal);
        }

        private void ShowRenewalList()
        {
            var dialog = RosterDialog("RenewalList", 0.14f, 0.09f);
            if (_session.RosterManagement.PendingCount > 0 && _session.Tutorial.Queue(TutorialTip.Renewal)) SaveTutorialProgress();
            TradeLabel(dialog.transform, "비FA 연봉 협상", 36, _white, 0.045f, 0.89f, 0.95f, 0.97f, true);
            TradeLabel(dialog.transform, "국내 미협상은 개막 시 단장 갱신 · 외국인은 직접 재계약하지 않으면 개막일 계약 종료",
                22, _muted, 0.045f, 0.82f, 0.95f, 0.89f);
            var management = _session.RosterManagement;
            var pending = RosterManagement.Players(_session.Roster).Where(p => p.RenewalPendingSeason > 0).OrderByDescending(p => p.SalaryEok).ToList();
            int unsigned = management.PreviewUnsignedReleases(_session.Calendar.CurrentDate).Count;
            var content = RuntimeUI.ScrollArea(dialog.transform, "RenewalRows", new Vector2(0.045f, 0.15f), new Vector2(0.955f, 0.80f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, pending.Count * 64f));
            if (pending.Count == 0)
                TradeLabel(content, "현재 협상할 만료 계약이 없습니다.", 25, _muted, 0.025f, 0.83f, 0.95f, 1f);
            var batch = new Dictionary<LeagueSeason, LeagueAnalytics>();
            int negotiation = RosterNegotiation;
            for (int i = 0; i < pending.Count; i++)
            {
                var p = pending[i];
                float y = -i * 64f;
                var row = RuntimeUI.Panel(content, "RenewalRow", i % 2 == 0 ? _panel2 : _bg,
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 60f), new Vector2(0, y));
                TradeLabel(row.transform, (p.IsForeignPlayer ? "[외국인] " : "") + DisplayPlayerName(p) + "  " + p.PrimaryPosition + " / " + p.Age + "세", 22, _white, 0.025f, 0, 0.40f, 1, true);
                TradeLabel(row.transform, p.RenewalPendingSeason + "년 / " + (p.ContractYears <= 0 ? "미계약" : "연봉 협상"), 20, _muted, 0.40f, 0, 0.68f, 1);
                var quote = management.RenewalQuote(p, negotiation, batch);
                TradeLabel(row.transform, (p.IsForeignPlayer ? "희망 총액 " : "희망 ") + ExactEok(quote.AskingTotalEok), 18, _white, 0.65f, 0, 0.83f, 1);
                var button = RuntimeUI.Button(row.transform, "협상", _session.ClubColor, _white,
                    new Vector2(0.84f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero, () => ShowPlayerRenewal(p, returnToList: RememberModalScroll(ShowRenewalList)));
                button.GetComponentInChildren<Text>().fontSize = 22;
            }
            var auto = RuntimeUI.Button(dialog.transform, "국내 협상 일임", _session.ClubColor, _white,
                new Vector2(0.045f, 0.035f), new Vector2(0.225f, 0.12f), Vector2.zero, Vector2.zero,
                () => ShowConfirmModal("일괄 연봉 갱신", "단장이 국내 미협상 선수의 희망 연봉으로 1년 계약을 갱신합니다. 외국인은 각 선수와 직접 재계약해야 합니다.", "일임", () =>
                {
                    int count = management.AutoRenewAll(_session.Calendar.CurrentDate);
                    string saved = count > 0 ? QueueRecruitmentAutoSave() : PendingRecruitmentSaveReport();
                    RefreshPagePreservingScroll(ShowRoster);
                    ShowModal("연봉 협상 완료", count + "명과 1년 계약을 갱신했습니다." + saved, "확인");
                }));
            auto.interactable = pending.Any(p => !p.IsForeignPlayer);
            var release = RuntimeUI.Button(dialog.transform, "미계약 일괄 방출 ("+unsigned+")", new Color(.45f,.12f,.15f), _white,
                new Vector2(.235f,.035f),new Vector2(.455f,.12f),Vector2.zero,Vector2.zero,ShowUnsignedReleasePreview);
            release.interactable = unsigned > 0;
            release.GetComponentInChildren<Text>().fontSize = 22;
            RuntimeUI.Button(dialog.transform, "협상 이력", _panel2, _white,
                new Vector2(.465f,.035f),new Vector2(.615f,.12f),Vector2.zero,Vector2.zero,ShowSalaryOfferHistory);
            RuntimeUI.Button(dialog.transform,"연장 옵션",_panel2,_white,new Vector2(.625f,.035f),new Vector2(.775f,.12f),Vector2.zero,Vector2.zero,ShowContractOptionCenter);
            RuntimeUI.Button(dialog.transform, "운영 메뉴", _panel2, _white,
                new Vector2(.785f,.035f),new Vector2(.955f,.12f),Vector2.zero,Vector2.zero,ShowRosterControl);
        }

        private void ShowUnsignedReleasePreview() => ShowUnsignedReleasePreview(ShowRenewalList);

        private void ShowUnsignedReleasePreview(Action back)
        {
            var management = _session.RosterManagement;
            var date = _session.Calendar.CurrentDate;
            var plan = management.PreviewUnsignedReleases(date);
            var approved = plan.Where(x => x.BlockReason == null).Select(x => x.Player).ToList();
            var dialog = RosterDialog("UnsignedReleasePreview", .14f, .09f);
            var danger = new Color(1f,.55f,.49f);
            TradeLabel(dialog.transform,"미계약 선수 일괄 방출",36,_white,.045f,.89f,.955f,.97f,true);
            TradeLabel(dialog.transform,"방출 "+approved.Count+"명 / 보호 "+(plan.Count-approved.Count)+"명 · 추가 연봉 정산 0억",25,_white,.045f,.81f,.955f,.89f,true);
            TradeLabel(dialog.transform,"계약기간 0년인 선수만 해당 · 국내 선수는 트라이아웃 이동, 외국인은 슬롯 해제\n최소 인원 보호 시 2군·낮은 현재 기량 순으로 방출 가능 여부를 확인합니다.",20,_muted,.045f,.70f,.955f,.81f);
            var content=RuntimeUI.ScrollArea(dialog.transform,"UnsignedReleaseRows",new Vector2(.045f,.15f),new Vector2(.955f,.685f),
                Vector2.zero,Vector2.zero,Mathf.Max(480f,plan.Count*64f));
            if(plan.Count==0) TradeLabel(content,"현재 미계약 선수가 없습니다.",24,_muted,.025f,.80f,.975f,1f);
            for(int i=0;i<plan.Count;i++)
            {
                var item=plan[i]; var p=item.Player; float y=-i*64f;
                var row=RuntimeUI.Panel(content,"UnsignedReleaseRow",i%2==0?_panel2:_bg,
                    new Vector2(0,1),new Vector2(1,1),new Vector2(0,y-60f),new Vector2(0,y));
                TradeLabel(row.transform,DisplayPlayerName(p)+" · "+p.PrimaryPosition+" · "+p.Age+"세"+(p.IsForeignPlayer?" · 외국인":""),22,_white,.025f,0,.47f,1,true);
                TradeLabel(row.transform,item.BlockReason==null?"방출 예정":"유지 · "+item.BlockReason,20,
                    item.BlockReason==null?danger:_muted,.47f,0,.98f,1);
            }
            var confirm=RuntimeUI.Button(dialog.transform,approved.Count+"명 방출 확정",new Color(.45f,.12f,.15f),_white,
                new Vector2(.045f,.035f),new Vector2(.46f,.12f),Vector2.zero,Vector2.zero,()=>{
                    int count=management.ReleaseUnsigned(_session.Calendar.CurrentDate,approved);
                    if(count==0){ShowUnsignedReleasePreview(back);return;}
                    string saved=QueueRecruitmentAutoSave();
                    RefreshPagePreservingScroll(ShowRoster);
                    ShowModal("일괄 방출 완료",count+"명의 미계약 선수를 방출했습니다.\n추가 연봉 정산 0억"+saved,"확인","연봉 협상 목록",ShowRenewalList);
                });
            confirm.interactable=approved.Count>0;
            RuntimeUI.Button(dialog.transform,"취소",_panel2,_white,new Vector2(.54f,.035f),new Vector2(.955f,.12f),Vector2.zero,Vector2.zero,back);
        }

        private PlayerData _renewalTermsPlayer;
        private ContractTerms _renewalTerms;
        private float? _renewalSalaryDraft;

        private void ShowPlayerRenewal(PlayerData player, string message = null, Action returnToList = null, bool profileOrigin = false, Action refreshAfterContract = null)
        {
            if(_renewalTermsPlayer!=player){_renewalTermsPlayer=player;_renewalTerms=new ContractTerms();_renewalSalaryDraft=null;}
            var management = _session.RosterManagement;
            if (!management.Owns(player) || player.RenewalPendingSeason <= 0) { (returnToList ?? (Action)ShowRenewalList)(); return; }
            var dialog = RosterDialog("PlayerRenewal", 0.17f, 0.10f);
            var quote = management.RenewalQuote(player, RosterNegotiation);
            TradeLabel(dialog.transform, DisplayPlayerName(player) + (player.IsForeignPlayer ? " 외국인 재계약" : " 연봉 협상"), 36, _white, 0.05f, 0.88f, 0.95f, 0.97f, true);
            bool foreign = player.IsForeignPlayer;
            string requested = foreign
                ? "직전 총액 " + FormatUsd(ForeignPlayerMarket.PreviousContractUsd(player)) + " · 희망 연봉 " + ExactEok(quote.AskingEok) +
                    " / 계약금 " + ExactEok(quote.AskingBonusEok) + " / 합계 " + ExactEok(quote.AskingTotalEok)
                : "기존 " + player.SalaryLabel + " / 희망 " + ExactEok(quote.AskingEok) + " / 등록 " + player.LastSeasonRegistrationDays + "일";
            TradeLabel(dialog.transform, player.RenewalPendingSeason + "년 1년 계약 · " + requested,
                foreign ? 20 : 24, _muted, 0.05f, 0.80f, 0.95f, 0.88f);
            TradeLabel(dialog.transform, quote.Evidence + "\n" + PlayerAgent.Description(player) + " · 야망 " + ContractRules.AmbitionLabel(player) + " · 거절 " + quote.Rejections + "회 · " +
                (quote.Rejections >= 3 ? "추가 사기 불이익 없이 협상 계속 가능" : "단장 및 구단주 협상력에 따라 조정 가능"),
                22, _muted, 0.05f, 0.65f, 0.95f, 0.79f);
            TradeLabel(dialog.transform, "제안 연봉 (억 원)", 22, _white, 0.05f, 0.55f, 0.48f, 0.64f, true);
            var input = RuntimeUI.Input(dialog.transform, "연봉", new Vector2(0.05f, 0.42f), new Vector2(0.48f, 0.54f), Vector2.zero, Vector2.zero);
            input.text = (_renewalSalaryDraft ?? (quote.Rejections > 0 ? quote.CounterEok : quote.AskingEok)).ToString("0.00", CultureInfo.InvariantCulture);
            InputField bonusInput = null;
            if (foreign)
            {
                TradeLabel(dialog.transform, "제안 계약금 (억 원)", 22, _white, 0.51f, 0.55f, 0.95f, 0.64f, true);
                bonusInput = RuntimeUI.Input(dialog.transform, "계약금", new Vector2(0.51f, 0.42f), new Vector2(0.95f, 0.54f), Vector2.zero, Vector2.zero);
                bonusInput.text = (quote.Rejections > 0 ? quote.CounterBonusEok : quote.AskingBonusEok).ToString("0.00", CultureInfo.InvariantCulture);
            }
            bool ReadOffer(out float amount, out float bonus)
            {
                bonus = 0f;
                return float.TryParse(input.text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount) &&
                    !float.IsNaN(amount) && !float.IsInfinity(amount) && amount >= (foreign ? RosterManagement.MinimumSalaryEok : LeagueEconomy.MinimumDomesticSalary(player.RenewalPendingSeason)) && amount <= 1000f &&
                    (!foreign || (float.TryParse(bonusInput.text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out bonus) &&
                        !float.IsNaN(bonus) && !float.IsInfinity(bonus) && bonus >= 0f && bonus <= 1000f));
            }
            if(!foreign) RuntimeUI.Button(dialog.transform,"계약 세부 조건",_panel2,_white,new Vector2(.51f,.55f),new Vector2(.95f,.64f),Vector2.zero,Vector2.zero,()=>
            {
                if(!ReadOffer(out float amount,out _)){ShowPlayerRenewal(player,"유효한 연봉을 먼저 입력하세요.",returnToList,profileOrigin,refreshAfterContract);return;}
                _renewalSalaryDraft=amount;
                ShowContractTermsEditor(player,_renewalTerms,amount,0f,1,t=>{_renewalTerms=t;ShowPlayerRenewal(player,null,returnToList,profileOrigin,refreshAfterContract);},()=>ShowPlayerRenewal(player,null,returnToList,profileOrigin,refreshAfterContract));
            });
            var preview = TradeLabel(dialog.transform, "", 20, _muted, foreign ? 0.05f : 0.51f, foreign ? 0.28f : 0.39f, 0.95f, foreign ? 0.42f : 0.55f);
            Action update = () =>
            {
                if (!ReadOffer(out float amount, out float bonus))
                { preview.text = "유효한 계약 조건을 입력하세요."; return; }
                if (foreign)
                {
                    var roster = _session.Roster;
                    int season = player.RenewalPendingSeason;
                    int used = ForeignPlayerMarket.UsedUsd(roster, season, player.IsAsianQuota) + ForeignPlayerMarket.EokToUsd(amount + bonus);
                    int limit = ForeignPlayerMarket.RenewalTotalLimitUsd(roster, player, season);
                    preview.text = "계약 총액 " + ExactEok(amount + bonus) + " · 즉시 지급 " + ExactEok(bonus) +
                        " · 보유 현금 " + ExactEok(_session.Finance.CashEok) + "\n예상 외국인 한도 " + FormatUsd(used) + " / " + FormatUsd(limit) +
                        (used > limit ? (player.IsAsianQuota ? " · 계약 불가" : " · 초과 제재 대상") : "");
                    return;
                }
                float total = _session.Finance.GetAnnualPlayerPayroll(_session.Roster) - (player.ContractYears > 0 ? player.SalaryEok : 0f) + amount;
                float expected = SalaryNegotiationData.ExpectedAnnualOptions(player, _session.League, player.RenewalPendingSeason, _renewalTerms);
                preview.text = "연봉 증감 " + (amount - player.SalaryEok).ToString("+0.00;-0.00;0.00") + "억\n성과급 최대 " + ExactEok(_renewalTerms?.IncentiveTotal??0f) + " / 예상 " + ExactEok(expected);
            };
            input.onValueChanged.AddListener(_ => update());
            if (foreign) bonusInput.onValueChanged.AddListener(_ => update());
            update();
            TradeLabel(dialog.transform, message ?? (foreign ? "계약금은 체결 시 지급 · 3월 24일까지 미계약이면 슬롯 해제" : "실제 제안 시 협상 이력이 남으며 반복 거절은 선수 사기에 영향을 줍니다."), 21, _muted,
                0.05f, 0.15f, 0.95f, foreign ? 0.28f : 0.38f);
            RuntimeUI.Button(dialog.transform, "협상 요청", _session.ClubColor, _white,
                new Vector2(0.05f, 0.045f), new Vector2(0.34f, 0.14f), Vector2.zero, Vector2.zero, () =>
                {
                    if (!ReadOffer(out float salary, out float bonus))
                    { ShowPlayerRenewal(player, "유효한 계약 조건을 입력하세요.", returnToList,profileOrigin,refreshAfterContract); return; }
                    ShowConfirmModal(foreign ? "외국인 재계약 제안" : "연봉 제안", player.Name + " 선수에게 연봉 " + ExactEok(salary) +
                        (foreign ? "\n계약금 " + ExactEok(bonus) + " · 총액 " + ExactEok(salary + bonus) : "\n"+ContractRules.TermsText(_renewalTerms)) + "을 제안합니다.", "제안", () =>
                    {
                        _renewalSalaryDraft=null;
                        int offersBefore = management.SalaryNegotiations.Offers.Count;
                        string result = management.Renew(player, salary, bonus, RosterNegotiation, _session.Calendar.CurrentDate, foreign?null:_renewalTerms);
                        if(result==null){_renewalTermsPlayer=null;_renewalTerms=null;}
                        string saved = result == null || management.SalaryNegotiations.Offers.Count != offersBefore
                            ? QueueRecruitmentAutoSave(result == null) : PendingRecruitmentSaveReport();
                        if (result != null) { ShowPlayerRenewal(player, result + saved, returnToList,profileOrigin,refreshAfterContract); return; }
                        if(profileOrigin&&returnToList!=null){returnToList();return;}
                        if(refreshAfterContract!=null)RefreshPagePreservingScroll(refreshAfterContract);
                        else if (player.IsForeignPlayer) RefreshPagePreservingScroll(ShowForeignPlayerMarket);
                        else RefreshPagePreservingScroll(ShowRoster);
                        ShowModal("재계약 완료", player.Name + " / 연봉 " + ExactEok(salary) + (foreign ? " / 계약금 " + ExactEok(bonus) : "") + saved, "확인");
                    });
                });
            RuntimeUI.Button(dialog.transform, player.IsForeignPlayer ? "재계약 포기" : "선수 상세", _panel2, _white,
                new Vector2(0.38f, 0.045f), new Vector2(0.65f, 0.14f), Vector2.zero, Vector2.zero, () =>
                {
                    if (!player.IsForeignPlayer) { if(profileOrigin&&returnToList!=null)returnToList();else ShowPlayerDetail(player,returnToList,tab:6); return; }
                    ShowConfirmModal("외국인 재계약 포기", player.Name + " 선수의 계약을 종료하고 슬롯을 비웁니다. 추가 정산금 없음.", "포기", () =>
                    {
                        string result = management.DeclineForeignRenewal(player, _session.Calendar.CurrentDate);
                        if (result != null) { ShowPlayerRenewal(player, result, returnToList,profileOrigin,refreshAfterContract); return; }
                        string saved = QueueRecruitmentAutoSave();
                        RefreshPagePreservingScroll(refreshAfterContract ?? (Action)ShowForeignPlayerMarket);
                        ShowModal("계약 종료", player.Name + " 재계약 포기 · 외국인 슬롯 해제" + saved, "확인");
                    });
                });
            RuntimeUI.Button(dialog.transform, "돌아가기", _panel2, _white,
                new Vector2(0.68f, 0.045f), new Vector2(0.95f, 0.14f), Vector2.zero, Vector2.zero, returnToList ?? (Action)ShowRenewalList);
        }

        private void ShowSalaryOfferHistory()
        {
            var dialog = RosterDialog("SalaryOfferHistory", 0.14f, 0.09f);
            TradeLabel(dialog.transform, "연봉 협상 이력", 36, _white, 0.045f, 0.89f, 0.95f, 0.97f, true);
            var offers = _session.RosterManagement.SalaryNegotiations.Offers.AsEnumerable().Reverse().ToList();
            var content = RuntimeUI.ScrollArea(dialog.transform, "SalaryOfferRows", new Vector2(0.045f, 0.15f), new Vector2(0.955f, 0.87f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, offers.Count * 72f));
            if (offers.Count == 0) TradeLabel(content, "아직 협상 기록이 없습니다.", 24, _muted, 0.02f, 0.82f, 0.95f, 1);
            for (int i = 0; i < offers.Count; i++)
            {
                var o = offers[i];
                float y = -i * 72f;
                var row = RuntimeUI.Panel(content, "SalaryOfferRow", i % 2 == 0 ? _panel2 : _bg,
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 68f), new Vector2(0, y));
                TradeLabel(row.transform, FormatDate(o.Date) + " · " + DisplayPlayerName(o.Player) + " / " + o.Season + "년", 21, _white, 0.02f, 0.52f, 0.98f, 1f, true);
                TradeLabel(row.transform, o.Outcome + " · 희망 연봉 " + ExactEok(o.AskingEok) + " / 제안 " + ExactEok(o.OfferedEok) +
                    (o.Player.IsForeignPlayer ? " · 계약금 " + ExactEok(o.AskingBonusEok) + " → " + ExactEok(o.OfferedBonusEok) : " · 기존 " + ExactEok(o.PreviousEok)),
                    18, _muted, 0.02f, 0.04f, 0.98f, 0.52f);
            }
            RuntimeUI.Button(dialog.transform, "협상 목록", _panel2, _white,
                new Vector2(0.77f, 0.035f), new Vector2(0.955f, 0.12f), Vector2.zero, Vector2.zero, ShowRenewalList);
        }

        private void ConfirmPlayerRelease(PlayerData player)
        {
            var management = _session.RosterManagement;
            string failure = management.CanRelease(player, _session.Calendar.CurrentDate);
            if (failure != null)
            {
                ShowModal("방출 불가", failure, "확인");
                return;
            }
            float cost = management.ReleaseCost(player, _session.Calendar.CurrentDate);
            ShowConfirmModal("선수 방출", player.Name + " 선수의 계약을 종료하시겠습니까?\n잔여 보장연봉 정산 " + ExactEok(cost) +
                "\n" + (player.IsForeignPlayer ? "외국인 보유 슬롯이 해제됩니다." : "선수는 트라이아웃 시장에 편입됩니다.") +
                "\n※ 프로토타입은 잔여 보장연봉 전액 정산 방식을 사용합니다.", "방출", () =>
                {
                    string result = management.Release(player, _session.Calendar.CurrentDate);
                    RefreshPagePreservingScroll(ShowRoster);
                    ShowModal(result == null ? "방출 완료" : "방출 실패", result ?? player.Name + " 계약 종료 / " + ExactEok(cost) + " 정산", "확인");
                });
        }

        private void ShowRosterHistory()
        {
            var dialog = RosterDialog("RosterHistory", 0.15f, 0.09f);
            TradeLabel(dialog.transform, "선수단 운영 기록", 36, _white, 0.045f, 0.89f, 0.95f, 0.97f, true);
            var history = _session.RosterManagement.History;
            var content = RuntimeUI.ScrollArea(dialog.transform, "RosterHistoryRows", new Vector2(0.045f, 0.15f), new Vector2(0.955f, 0.87f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, history.Count * 96f));
            if (history.Count == 0) TradeLabel(content, "아직 운영 기록이 없습니다.", 24, _muted, 0.02f, 0.82f, 0.95f, 1);
            for (int i = 0; i < history.Count; i++)
            {
                var record = history[history.Count - i - 1];
                float y = -i * 96f;
                var row = RuntimeUI.Panel(content, "RosterHistoryRow", _panel2,
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 90f), new Vector2(0, y));
                TradeLabel(row.transform, FormatDate(record.Date) + "  ·  " + record.Title, 22, _white, 0.025f, 0.52f, 0.98f, 1f, true);
                TradeLabel(row.transform, record.Detail, 20, _muted, 0.025f, 0.06f, 0.98f, 0.52f);
            }
            RuntimeUI.Button(dialog.transform, "운영 메뉴", _panel2, _white,
                new Vector2(0.77f, 0.035f), new Vector2(0.955f, 0.12f), Vector2.zero, Vector2.zero, ShowRosterControl);
        }
    }
}


