using System;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenOwnerProfile()
        {
            var owner = _session.Owner;
            var dialog = RosterDialog("OwnerProfile", .08f, .055f);
            TradeLabel(dialog.transform, _session.OwnerName + " / 구단주 프로필", 36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, (owner.Chosen ? OwnerProfile.StyleLabel(owner.Style) : "경영 특성 미선택 (균형형 적용)") +
                "  /  성장 포인트 " + owner.Points + "  /  연말 경영 평가에 따라 3~5점 획득", 22, _muted, .035f, .835f, .965f, .91f);
            string[] effects = {
                "선수 계약·FA·트레이드의 단장 협상 보정 " + owner.NegotiationBonus.ToString("+0;-0;0"),
                "모기업 신임 상승률 " + owner.LeadershipFactor.ToString("+0.0%;-0.0%;0%") + " / 하락률 반대 보정",
                "스카우팅 평가 능력 보정 " + owner.NetworkBonus.ToString("+0;-0;0"),
                "스폰서 협상·중계권 계약 보정 " + owner.BusinessBonus.ToString("+0.0%;-0.0%;0%")
            };
            for (int i = 0; i < 4; i++)
            {
                var skill = (OwnerSkill)i;
                float top = .81f - i * .147f;
                var row = RuntimeUI.Panel(dialog.transform, "OwnerSkill" + i, _panel2, new Vector2(.035f, top - .135f), new Vector2(.965f, top), Vector2.zero, Vector2.zero);
                TradeLabel(row.transform, OwnerProfile.SkillLabel(skill) + "  " + owner.Value(skill) + " / " + OwnerProfile.SkillCap,
                    27, _white, .025f, .48f, .78f, .94f, true);
                TradeLabel(row.transform, effects[i], 20, _muted, .025f, .06f, .78f, .48f);
                var improve = RuntimeUI.Button(row.transform, "+1 (1점)", _session.ClubColor, _white,
                    new Vector2(.80f,.15f), new Vector2(.975f,.85f), Vector2.zero, Vector2.zero, () =>
                    {
                        if (!owner.Improve(skill)) return;
                        string saved = AutoSaveReport();
                        OpenOwnerProfile();
                        if (saved.Contains("실패")) ShowModal("자동 저장 실패", saved.Trim(), "확인");
                    });
                improve.interactable = owner.Chosen && owner.Points > 0 && owner.Value(skill) < OwnerProfile.SkillCap;
            }
            TradeLabel(dialog.transform, "구단주 능력은 프런트 업무를 보조하며 경기·선수 기용은 감독의 권한입니다. 특성은 한 번만 확정할 수 있습니다.",
                20, _muted, .035f, .13f, .965f, .225f);
            var choose = RuntimeUI.Button(dialog.transform, owner.Chosen ? "특성 확정됨" : "경영 특성 선택", _session.ClubColor, _white,
                new Vector2(.035f,.035f), new Vector2(.32f,.12f), Vector2.zero, Vector2.zero, ShowOwnerStyles);
            choose.interactable = !owner.Chosen;
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.76f,.035f), new Vector2(.965f,.12f), Vector2.zero, Vector2.zero, ShowClubStatus);
        }

        private void ShowOwnerStyles()
        {
            if (_session.Owner.Chosen) { OpenOwnerProfile(); return; }
            var dialog = RosterDialog("OwnerStyles", .10f, .055f);
            TradeLabel(dialog.transform, "경영 특성 선택", 36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, "모든 유형의 초기 능력치 합계는 200입니다. 확정 후 변경 불가 · 보유 성장 포인트는 유지됩니다.",
                22, _muted, .035f, .835f, .965f, .91f);
            for (int i = 0; i < 5; i++)
            {
                var style = (OwnerStyle)i;
                float top = .81f - i * .135f;
                var row = RuntimeUI.Panel(dialog.transform, "OwnerStyle" + i, _panel2, new Vector2(.035f, top - .122f), new Vector2(.965f, top), Vector2.zero, Vector2.zero);
                TradeLabel(row.transform, OwnerProfile.StyleLabel(style), 26, _white, .025f,.49f,.78f,.95f,true);
                string detail = "";
                for (int j = 0; j < 4; j++)
                {
                    var skill = (OwnerSkill)j;
                    detail += (j == 0 ? "" : " / ") + OwnerProfile.SkillLabel(skill) + " " + OwnerProfile.StartingValue(style,skill);
                }
                TradeLabel(row.transform, detail, 20, _muted, .025f,.05f,.78f,.49f);
                RuntimeUI.Button(row.transform, "선택", _session.ClubColor, _white, new Vector2(.80f,.14f), new Vector2(.975f,.86f), Vector2.zero, Vector2.zero, () =>
                    ShowConfirmModal("경영 특성 확정", OwnerProfile.StyleLabel(style) + "을 선택합니다. 이후 변경할 수 없습니다.", "확정", () =>
                    {
                        if (!_session.Owner.Choose(style)) return;
                        string saved = AutoSaveReport();
                        OpenOwnerProfile();
                        if (saved.Contains("실패")) ShowModal("자동 저장 실패", saved.Trim(), "확인");
                    }));
            }
            RuntimeUI.Button(dialog.transform, "돌아가기", _panel2, _white, new Vector2(.76f,.035f), new Vector2(.965f,.12f), Vector2.zero, Vector2.zero, OpenOwnerProfile);
        }
    }
}
