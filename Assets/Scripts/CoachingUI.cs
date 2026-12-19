using System;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenCoachingCenter()
        {
            var s = _session; var m = s.RosterManagement;
            var dialog = RosterDialog("CoachingCenter", .08f, .06f);
            TradeLabel(dialog.transform, "코칭스태프 운영", 36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, "투수·타격 코치의 지도 시간을 배분합니다. 수석코치는 1군, 육성팀장은 2군을 지원합니다.", 22, _muted, .035f, .83f, .965f, .91f);
            for (int group = 0; group < 2; group++)
            {
                bool pitchers = group == 0; float top = .81f - group * .32f;
                var coach = s.Staff.GetByRole(pitchers ? StaffRole.PitchingCoach : StaffRole.HittingCoach);
                var priority = pitchers ? m.PitchingPriority : m.HittingPriority;
                TradeLabel(dialog.transform, (pitchers ? "투수" : "타격") + " 코치 · " + (coach == null ? "공석 / 대행" : coach.Name + " · 육성 " + coach.GetGrade(coach.Development)),
                    26, _white, .035f, top - .07f, .965f, top, true);
                for (int i = 0; i < 3; i++)
                {
                    var choice = (CoachingPriority)i; float x = .035f + i * .31f;
                    RuntimeUI.Button(dialog.transform, CoachingData.Label(choice), choice == priority ? s.ClubColor : _panel2, _white,
                        new Vector2(x, top - .16f), new Vector2(x + .30f, top - .08f), Vector2.zero, Vector2.zero, () =>
                        {
                            if (pitchers) m.PitchingPriority = choice; else m.HittingPriority = choice;
                            AutoSaveReport(); OpenCoachingCenter();
                        });
                }
                for (int team = 0; team < 2; team++)
                {
                    bool first = team == 0; float x = .035f + team * .47f;
                    var support = s.Staff.GetByRole(first ? StaffRole.BenchCoach : StaffRole.DevelopmentDirector);
                    int count = CoachingData.Workload(s.Roster, pitchers, first);
                    string load = CoachingData.LoadLabel(CoachingData.EffectiveLoad(s.Staff, s.Roster, pitchers, first, priority));
                    TradeLabel(dialog.transform, (first ? "1군" : "2군") + " " + count + "명 / " + load + "\n지원: " + (support?.Name ?? "공석") +
                        " · 배분 " + (CoachingData.Allocation(priority, first) * 100f).ToString("0") + "%",
                        22, _muted, x, top - .29f, x + .45f, top - .17f);
                }
            }
            TradeLabel(dialog.transform, "과부하는 훈련 효율을 낮춥니다. 배분은 훈련 지도 시간에만 적용되며, 경기 출전은 감독 권한입니다.", 20, _muted, .035f, .10f, .965f, .17f);
            RuntimeUI.Button(dialog.transform, "육성 센터", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.26f, .10f), Vector2.zero, Vector2.zero, OpenDevelopmentCenter);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.74f, .025f), new Vector2(.965f, .10f), Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}
