using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void OpenPersonnelCenter()
        {
            var d = RosterDialog("Personnel", 0.14f, 0.09f);
            TradeLabel(d.transform, "조직 및 인사 관리", 36, _white, .045f, .89f, .95f, .97f, true);
            TradeLabel(d.transform, "부서별 핵심 보직 · 공석 · 연봉 · 연수 · 포상", 22, _muted, .045f, .82f, .95f, .89f);
            var roles = (StaffRole[])Enum.GetValues(typeof(StaffRole));
            var rows = RuntimeUI.ScrollArea(d.transform, "PersonnelRows", new Vector2(.045f,.15f), new Vector2(.955f,.81f),
                Vector2.zero, Vector2.zero, Mathf.Max(500f, roles.Length * 64f));
            int year = _session.Calendar.CurrentDate.Year;
            for (int i = 0; i < roles.Length; i++)
            {
                var role = roles[i];
                var member = _session.Staff.GetByRole(role);
                float y = -i * 64f;
                string label = StaffData.Department(role) + " / " + (member?.RoleLabel ?? role.ToString()) + "  ·  " +
                    (member == null ? "공석" : member.Name + " / " + ExactEok(member.SalaryEok) + " / 연수 " +
                    (member.LastTrainingYear == year ? "완료" : "가능") + " / 포상 " + (member.LastRewardYear == year ? "완료" : "가능"));
                RuntimeUI.Button(rows, label, i % 2 == 0 ? _panel : _panel2, _white,
                    new Vector2(0,1), new Vector2(1,1), new Vector2(0,y-60f), new Vector2(0,y),
                    () => { if (member == null) { CloseModal(); ShowHiringMarket(); } else ShowStaffDetail(member); });
            }
            RuntimeUI.Button(d.transform, "닫기", _panel2, _white, new Vector2(.72f,.035f), new Vector2(.95f,.12f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void RewardStaff(StaffMember staff)
        {
            ShowConfirmModal("직원 포상", staff.Name + "에게 " + ExactEok(StaffData.RewardCost(staff)) +
                " 포상금을 지급합니다. 올해와 다음 해 재계약 연봉 인상률이 5%에서 2%로 완화됩니다.", "포상", () =>
            {
                string error = _session.Staff.Reward(staff, _session.Finance, _session.Calendar.CurrentDate);
                if (error != null) { ShowModal("포상 불가", error, "확인"); return; }
                string saved = AutoSaveReport();
                ShowFrontOffice();
                ShowModal("포상 완료", staff.Name + " 포상 완료" + saved, "확인");
            });
        }
    }
}
