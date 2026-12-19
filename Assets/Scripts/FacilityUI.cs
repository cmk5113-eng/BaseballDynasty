using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void ShowFacilities()
        {
            ClearScreen();
            if (_session == null) _session = new GameSession();
            var facilities = _session.Facilities;
            var date = _session.Calendar.CurrentDate;
            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);
            AddNav(sidebar.transform, "홈 / 뉴스피드", 0.78f, false, ShowHome);
            AddNav(sidebar.transform, "구단 현황", 0.70f, false, ShowClubStatus);
            AddNav(sidebar.transform, "프런트", 0.62f, false, ShowFrontOffice);
            AddNav(sidebar.transform, "선수단", 0.54f, false, () => SetRosterLevel(RosterLevel.FirstTeam));
            AddNav(sidebar.transform, "이적시장", 0.46f, false, ShowTransferMarket);
            AddNav(sidebar.transform, "육성 / 2군", 0.38f, false, () => SetRosterLevel(RosterLevel.SecondTeam));
            AddNav(sidebar.transform, "일정 / 리그", 0.30f, false, OpenLeague);
            AddNav(sidebar.transform, "재무 / 사업", 0.22f, false, ShowFinance);
            AddNav(sidebar.transform, "시설", 0.14f, true, ShowFacilities);

            var top = RuntimeUI.Panel(_screen.transform, "FacilitiesTop", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(top.transform, "시설 관리", 27, _white, 0.03f, 0f, 0.34f, 1f, true);
            TradeLabel(top.transform, FormatDate(date), 23, _muted, 0.34f, 0f, 0.65f, 1f);
            TradeLabel(top.transform, "현금 " + FormatMoney(_session.Finance.CashEok), 21, _white, 0.65f, 0f, 0.80f, 1f);
            RuntimeUI.Button(top.transform, "진행 ▶", _session.ClubColor, _white,
                new Vector2(0.81f, 0.16f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero, AdvanceSchedule);
            var main = RuntimeUI.Panel(_screen.transform, "FacilitiesMain", _bg,
                new Vector2(0.16f, 0f), Vector2.one, Vector2.zero, new Vector2(0f, -97f));

            TradeLabel(main.transform, _session.ClubName + " 시설 관리", 37, _white, 0.035f, 0.90f, 0.56f, 0.98f, true);
            TradeLabel(main.transform, "착공 시 전액 지출 · 완공일부터 성능과 유지비 반영", 21, _muted, 0.035f, 0.84f, 0.76f, 0.90f);
            RuntimeUI.Button(main.transform, "신구장 / 이전", _panel2, _white, new Vector2(.58f,.90f),new Vector2(.78f,.97f),Vector2.zero,Vector2.zero,OpenVenueCenter);
            RuntimeUI.Button(main.transform, "공사 이력", _panel2, _white,
                new Vector2(0.79f, 0.90f), new Vector2(0.965f, 0.97f), Vector2.zero, Vector2.zero, ShowFacilityHistory);

            AddMetricCard(main.transform, "홈구장", facilities.StadiumCapacityAt(date).ToString("N0") + "석", "현재 수용 인원", 0.035f, 0.72f, 0.245f, 0.83f);
            AddMetricCard(main.transform, "공사 진행", facilities.ActiveCount(date) + " / " + FacilityData.MaxConcurrentProjects, "동시 착공 가능", 0.265f, 0.72f, 0.475f, 0.83f);
            AddMetricCard(main.transform, "월 유지비", Money2(facilities.MonthlyMaintenance(date)), "기본비 포함", 0.495f, 0.72f, 0.705f, 0.83f);
            AddMetricCard(main.transform, "연간 시설 투자", Money2(facilities.YearCapitalSpent(date.Year)), "착공 지출액", 0.725f, 0.72f, 0.965f, 0.83f);

            for (int i = 0; i < facilities.Definitions.Length; i++)
            {
                var definition = facilities.Definitions[i];
                float x = 0.035f + (i % 3) * 0.31f;
                float upper = i < 3 ? 0.699f : 0.376f;
                DrawFacilityCard(main.transform, definition, x, upper, date);
            }
        }

        private void DrawFacilityCard(Transform parent, FacilityDefinition definition, float x, float upper, DateTime date)
        {
            var facilities = _session.Facilities;
            int level = facilities.LevelAt(definition.Kind, date);
            var project = facilities.ActiveProject(definition.Kind, date);
            var quote = facilities.Quote(definition.Kind, date);
            var panel = RuntimeUI.Panel(parent, "Facility_" + definition.Kind, _panel,
                new Vector2(x, upper - 0.302f), new Vector2(x + 0.29f, upper), Vector2.zero, Vector2.zero);
            TradeLabel(panel.transform, definition.Name, 26, _white, 0.055f, 0.79f, 0.76f, 0.96f, true);
            TradeLabel(panel.transform, "Lv." + level, 25, _green, 0.77f, 0.79f, 0.94f, 0.96f, true);
            for (int i = 0; i < FacilityData.MaxLevel; i++)
            {
                float a = 0.055f + i * 0.18f;
                RuntimeUI.Panel(panel.transform, "LevelSegment", i < level ? _session.ClubColor : _panel2,
                    new Vector2(a, 0.735f), new Vector2(a + 0.168f, 0.765f), Vector2.zero, Vector2.zero);
            }

            TradeLabel(panel.transform, facilities.EffectLabel(definition.Kind, level), 21, _white, 0.055f, 0.51f, 0.945f, 0.71f, true);
            if (project != null)
            {
                int remaining = Math.Max(0, (project.Finish - date).Days);
                TradeLabel(panel.transform, "공사 Lv." + project.TargetLevel + " · " + project.Finish.ToString("yy.MM.dd") + " 완공 (" + remaining + "일)", 19, _muted, 0.055f, 0.31f, 0.945f, 0.50f);
                var progress = RuntimeUI.Panel(panel.transform, "BuildProgress", _panel2,
                    new Vector2(0.055f, 0.273f), new Vector2(0.945f, 0.307f), Vector2.zero, Vector2.zero);
                RuntimeUI.Panel(progress.transform, "Fill", _green, Vector2.zero, new Vector2(project.Progress(date), 1f), Vector2.zero, Vector2.zero);
            }
            else if (quote == null)
                TradeLabel(panel.transform, "최고 단계 완료", 21, _green, 0.055f, 0.31f, 0.945f, 0.50f, true);
            else
                TradeLabel(panel.transform, "다음 Lv." + quote.TargetLevel + "  /  " + Money2(quote.CostEok) + "  /  " + quote.BuildDays + "일",
                    20, _muted, 0.055f, 0.31f, 0.945f, 0.50f);
            RuntimeUI.Button(panel.transform, project != null ? "공사 상세" : quote == null ? "시설 상세" : "증축 검토",
                project != null || quote == null ? _panel2 : _session.ClubColor, _white,
                new Vector2(0.055f, 0.065f), new Vector2(0.945f, 0.24f), Vector2.zero, Vector2.zero,
                () => ShowFacilityDetail(definition.Kind));
        }

        private void ShowFacilityDetail(FacilityKind kind)
        {
            var facilities = _session.Facilities;
            var date = _session.Calendar.CurrentDate;
            var definition = facilities.Definition(kind);
            int level = facilities.LevelAt(kind, date);
            var project = facilities.ActiveProject(kind, date);
            var quote = facilities.Quote(kind, date);
            var dialog = RosterDialog("FacilityDetail", 0.19f, 0.12f);
            TradeLabel(dialog.transform, definition.Name + " · Lv." + level, 36, _white, 0.045f, 0.85f, 0.95f, 0.98f, true);
            TradeLabel(dialog.transform, definition.Description, 23, _muted, 0.045f, 0.75f, 0.95f, 0.84f);
            var current = RuntimeUI.Panel(dialog.transform, "CurrentFacility", _panel2,
                new Vector2(0.045f, 0.38f), new Vector2(0.47f, 0.73f), Vector2.zero, Vector2.zero);
            TradeLabel(current.transform, "현재 Lv." + level, 25, _muted, 0.07f, 0.76f, 0.94f, 0.94f, true);
            TradeLabel(current.transform, facilities.EffectLabel(kind, level), 28, _white, 0.07f, 0.43f, 0.94f, 0.75f, true);
            TradeLabel(current.transform, "추가 월 유지비 " + Money2(definition.Maintenance[level - 1]), 22, _muted, 0.07f, 0.12f, 0.94f, 0.41f);
            var next = RuntimeUI.Panel(dialog.transform, "NextFacility", _panel2, new Vector2(0.50f, 0.38f), new Vector2(0.95f, 0.73f), Vector2.zero, Vector2.zero);
            int target = project != null ? project.TargetLevel : quote != null ? quote.TargetLevel : level;
            TradeLabel(next.transform, quote == null ? "최고 단계" : "다음 Lv." + target, 25, _muted, 0.07f, 0.76f, 0.94f, 0.94f, true);
            TradeLabel(next.transform, facilities.EffectLabel(kind, target), 28, _green, 0.07f, 0.43f, 0.94f, 0.75f, true);
            TradeLabel(next.transform, "추가 월 유지비 " + Money2(definition.Maintenance[target - 1]), 22, _muted, 0.07f, 0.12f, 0.94f, 0.41f);
            string status;
            if (project != null) status = "공사 진행률 " + (project.Progress(date) * 100f).ToString("0") + "%  /  착공 " + project.Start.ToString("yyyy.MM.dd") +
                "  /  완공 " + project.Finish.ToString("yyyy.MM.dd") + "\n지급 완료 " + Money2(project.CostEok);
            else if (quote == null) status = "모든 확장 단계가 완료되었습니다.";
            else status = "착공비 " + Money2(quote.CostEok) + " / 소요 기간 " + quote.BuildDays + "일 / 월 유지비 +" + Money2(quote.ExtraMonthlyEok) +
                "\n오늘 착공 시 " + date.AddDays(quote.BuildDays).ToString("yyyy.MM.dd") + " 완공";
            TradeLabel(dialog.transform, status, 22, _white, 0.045f, 0.23f, 0.95f, 0.36f, true);
            string failure = facilities.CanStart(kind, date);
            TradeLabel(dialog.transform, project != null ? "공사 중에도 기존 시설은 운영됩니다." : failure ?? "착공비는 즉시 지급하며 공사 시작 후 취소할 수 없습니다.",
                20, failure == null ? _muted : project != null ? _muted : new Color(0.95f, 0.68f, 0.52f), 0.045f, 0.15f, 0.95f, 0.23f);
            if (kind == FacilityKind.Medical)
                RuntimeUI.Button(dialog.transform, "부상·재활 관리", _panel2, _white,
                    new Vector2(0.045f, 0.045f), new Vector2(0.35f, 0.13f), Vector2.zero, Vector2.zero, ShowInjuryCenter);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.60f, 0.045f), new Vector2(0.77f, 0.13f), Vector2.zero, Vector2.zero, CloseModal);
            var start = RuntimeUI.Button(dialog.transform, "착공", _session.ClubColor, _white,
                new Vector2(0.79f, 0.045f), new Vector2(0.95f, 0.13f), Vector2.zero, Vector2.zero,
                () => ConfirmFacilityProject(kind));
            start.interactable = failure == null && quote != null;
        }

        private void ConfirmFacilityProject(FacilityKind kind)
        {
            var facilities = _session.Facilities;
            var date = _session.Calendar.CurrentDate;
            var quote = facilities.Quote(kind, date);
            string failure = facilities.CanStart(kind, date);
            if (failure != null || quote == null) { ShowModal("착공 불가", failure ?? "최고 단계입니다.", "닫기"); return; }
            ShowConfirmModal(facilities.Definition(kind).Name + " 증축", "Lv." + quote.TargetLevel + " 공사비 " + Money2(quote.CostEok) +
                "\n완공 예정 " + date.AddDays(quote.BuildDays).ToString("yyyy.MM.dd") + "\n완공 후 월 유지비 +" + Money2(quote.ExtraMonthlyEok) +
                "\n공사비는 즉시 지급됩니다.", "착공", () =>
                {
                    bool success = facilities.TryStart(kind, _session.Calendar.CurrentDate, out FacilityProject project, out string reason);
                    ShowFacilities();
                    ShowModal(success ? "착공 완료" : "착공 불가", success ? facilities.Definition(kind).Name + " Lv." + project.TargetLevel +
                        " 공사가 시작되었습니다.\n완공 " + project.Finish.ToString("yyyy.MM.dd") : reason, "확인");
                });
        }

        private void ShowFacilityHistory()
        {
            var facilities = _session.Facilities;
            var date = _session.Calendar.CurrentDate;
            var dialog = RosterDialog("FacilityHistory", 0.10f, 0.10f);
            TradeLabel(dialog.transform, "시설 투자 및 공사 이력", 34, _white, 0.035f, 0.88f, 0.965f, 0.98f, true);
            TradeLabel(dialog.transform, "누적 투자 " + Money2(facilities.TotalInvestedEok) + " / 공사비는 착공 시 지급", 21, _muted, 0.035f, 0.80f, 0.965f, 0.88f);
            string[] headers = { "시설", "단계", "착공일", "완공일", "비용", "진행" };
            float[] bounds = { 0f, .22f, .34f, .51f, .68f, .84f, 1f };
            var header = RuntimeUI.Panel(dialog.transform, "FacilityHistoryHeader", _panel2, new Vector2(0.035f, 0.725f), new Vector2(0.965f, 0.79f), Vector2.zero, Vector2.zero);
            LeagueColumns(header.transform, headers, bounds, true);
            var projects = facilities.Projects.OrderByDescending(p => p.Start).ToList();
            var content = RuntimeUI.ScrollArea(dialog.transform, "FacilityHistoryRows", new Vector2(0.035f, 0.13f), new Vector2(0.965f, 0.715f),
                Vector2.zero, Vector2.zero, Mathf.Max(420f, projects.Count * 59f));
            for (int i = 0; i < projects.Count; i++)
            {
                var project = projects[i];
                var row = LeagueRow(content, i, project.Active(date), () => ShowFacilityDetail(project.Kind));
                LeagueColumns(row.transform, new[] { facilities.Definition(project.Kind).Name, project.FromLevel + " → " + project.TargetLevel,
                    project.Start.ToString("yy.MM.dd"), project.Finish.ToString("yy.MM.dd"), Money2(project.CostEok),
                    project.Complete(date) ? "완공" : (project.Progress(date) * 100f).ToString("0") + "%" }, bounds);
            }
            if (projects.Count == 0) TradeLabel(content, "아직 착공한 시설이 없습니다.", 24, _muted, 0.025f, 0.80f, 0.95f, 0.98f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.82f, 0.035f), new Vector2(0.965f, 0.11f), Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}
