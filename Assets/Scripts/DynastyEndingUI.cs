using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void DrawDynastyArchive()
        {
            int years=DynastyEnding.SeasonCount(_session);
            string period=DynastyEnding.StartYear+"–"+DynastyEnding.LastYearFor(_session);
            var page = CreateWorkspacePage(MainSection.Home, -1, "DynastyArchive", years+"년 운영 완료");
            var gold = new Color(.94f, .76f, .38f);
            TradeLabel(page.transform, _session.ClubName + " · "+years+"년의 역사", 48, gold, .06f, .73f, .94f, .91f, true);
            TradeLabel(page.transform, period+" 시즌 완료"+(_session.IsIronman?" · 철인 도전 완주":"")+"\n시간은 더 이상 진행되지 않지만, 우리가 함께 만든 기록은 남아 있습니다.",
                31, _white, .06f, .50f, .94f, .73f);
            ProgressButton(page.transform, "엔딩 다시보기", _session.ClubColor, .06f, .30f, .46f, .42f, () => ShowDynastyEnding(), 29);
            ProgressButton(page.transform, "구단 역사 · 기록실", _panel2, .54f, .30f, .94f, .42f, OpenCareerCenter, 28);
            ProgressButton(page.transform, _session.IsIronman?"철인 저장 정보":"저장 / 불러오기", _panel2, .06f, .14f, .32f, .26f, () => ShowSaveCenter(false), 24);
            ProgressButton(page.transform, "구단주 명예의 전당", new Color(.36f,.27f,.12f), .35f, .14f,.65f,.26f, () => { if (_ownerHallFinalCheckpoint) RegisterCompletedOwnerCareer(); ShowOwnerHallOfFame(); }, 24);
            ProgressButton(page.transform, "타이틀 복귀", _panel2, .68f, .14f, .94f, .26f, () => OpenExitDialog(false), 26);
            TradeLabel(page.transform, OwnerHallArchiveStatus, 21, _muted, .06f,.04f,.94f,.12f);
        }

        private void ShowDynastyEnding(string saveMessage = "")
        {
            if (!DynastyEnding.IsComplete(_session)) return;
            DrawDynastyArchive();
            var dialog = RosterDialog("DynastyEnding", .09f, .045f);
            BeginRetirementMusic();
            var gold = new Color(.94f, .76f, .38f);
            var legacy = _ownerHallEndingSummary ??= DynastyEnding.Summarize(_session);
            int years=DynastyEnding.SeasonCount(_session);
            string period=DynastyEnding.StartYear+"–"+DynastyEnding.LastYearFor(_session);
            void Label(string value, int size, Color color, float left, float bottom, float right, float top, bool bold = false)
            {
                RuntimeUI.Label(dialog.transform, value, size, color, TextAnchor.MiddleCenter,
                    bold ? FontStyle.Bold : FontStyle.Normal, new Vector2(left, bottom), new Vector2(right, top), Vector2.zero, Vector2.zero);
            }

            Label("BASEBALL DYNASTY  ·  "+years+" YEARS"+(_session.IsIronman?"  ·  IRONMAN":""), 28, gold, .04f, .925f, .96f, .985f, true);
            Label(_session.ClubName, 56, _white, .04f, .82f, .96f, .925f, true);
            Label(period+"  ·  " + _session.OwnerName + " 구단주  ·  "+years+"년의 운영 완료", 26, _muted, .04f, .755f, .96f, .82f);
            AddMetricCard(dialog.transform, "한국시리즈 우승", legacy.Championships + "회", "정규시즌 1위 " + legacy.RegularFirsts + "회 · WCC "+legacy.WorldCupTitles+"회", .04f, .56f, .33f, .74f);
            AddMetricCard(dialog.transform, "정규시즌 통산", legacy.Wins.ToString("N0") + "승", legacy.Losses.ToString("N0") + "패 / " + legacy.Ties.ToString("N0") + "무", .355f, .56f, .645f, .74f);
            AddMetricCard(dialog.transform, "누적 홈 관중", legacy.Attendance.ToString("N0") + "명", years+"년간의 응원", .67f, .56f, .96f, .74f);
            Label("정규시즌 MVP " + legacy.MvpAwards + "회  ·  영구결번 " + legacy.JerseyHonors + "명  ·  구단 출신 명예의 전당 " + legacy.HallOfFamers + "명",
                23, gold, .04f, .475f, .96f, .55f, true);
            Label("구단 안타왕  " + legacy.HitLeader + "\n구단 홈런왕  " + legacy.HomeRunLeader, 25, _white, .04f, .34f, .49f, .47f);
            Label("구단 다승왕  " + legacy.WinLeader + "\n구단 세이브왕  " + legacy.SaveLeader, 25, _white, .51f, .34f, .96f, .47f);
            Label("누적 손익 " + legacy.NetIncomeEok.ToString("+#,##0.0;-#,##0.0;0.0") + "억  ·  결산 시즌 " + legacy.Seasons + "개", 21, _muted, .04f, .29f, .96f, .34f);
            Label("선수는 떠나도 역사는 남는다.", 35, _white, .04f, .205f, .96f, .29f, true);
            Label("Legends Never Fade", 22, gold, .04f, .145f, .96f, .205f);
            string checkpoint = string.IsNullOrWhiteSpace(saveMessage) ? OwnerHallArchiveStatus : saveMessage.Trim() + " · " + OwnerHallArchiveStatus;
            Label(checkpoint, 18, checkpoint.Contains("실패") ? new Color(1f, .55f, .40f) : _muted, .04f, .11f, .96f, .145f);
            ProgressButton(dialog.transform, "음악 다시 듣기", _panel2, .04f, .025f, .32f, .10f, ReplayRetirementMusic, 22).interactable = _retirementMusicActive;
            ProgressButton(dialog.transform, "기록실", _panel2, .36f, .025f, .64f, .10f, OpenCareerCenter, 22);
            ProgressButton(dialog.transform, "엔딩 종료", _session.ClubColor, .68f, .025f, .96f, .10f, CloseModal, 22);
        }
    }
}
