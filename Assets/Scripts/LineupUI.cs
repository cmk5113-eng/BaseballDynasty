using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _lineupClubId;
        private bool _lineupActual, _analysisActual, _lineupDepth, _analysisDepth;

        private void OpenLineup()
        {
            _lineupActual = false; _lineupDepth = false;
            ShowLineupPage(false);
        }

        private void OpenLineupAnalysis()
        {
            _lineupClubId = 0; _analysisActual = false; _analysisDepth = false;
            ShowLineupPage(true);
        }

        private void ShowLineupPage(bool analysis)
        {
            var league = _session.League;
            if (league.Clubs.Count == 0) return;
            _lineupClubId = Mathf.Clamp(_lineupClubId, 0, league.Clubs.Count - 1);
            var club = league.Clubs[analysis ? _lineupClubId : 0];
            bool actual = analysis ? _analysisActual : _lineupActual;
            bool depth = analysis ? _analysisDepth : _lineupDepth;
            var today = _session.Calendar.CurrentDate;
            var lineup = actual ? league.LatestActualLineup(club, today) : league.PreviewLineup(club, today);
            var page = CreateWorkspacePage(MainSection.Roster, analysis ? 6 : 5, "LineupPage", analysis ? "전력분석실" : "라인업");
            var parent = page.transform;
            if (!analysis) RecordTutorial(TutorialAction.Lineup);
            else if (club.Id != 0) RecordTutorial(TutorialAction.RivalLineup);

            TradeLabel(parent, LeagueName(club) + " · 1군 라인업", 36, _white, .035f, .92f, .57f, .985f, true);
            var mode = RuntimeUI.Button(parent, "예상 주전", !actual ? _session.ClubColor : _panel2, _white,
                new Vector2(.60f, .918f), new Vector2(.775f, .985f), Vector2.zero, Vector2.zero, () =>
                {
                    if (analysis) _analysisActual = false; else _lineupActual = false;
                    ShowLineupPage(analysis);
                });
            mode.GetComponentInChildren<Text>().fontSize = 24;
            var last = RuntimeUI.Button(parent, "최근 실제", actual ? _session.ClubColor : _panel2, _white,
                new Vector2(.785f, .918f), new Vector2(.965f, .985f), Vector2.zero, Vector2.zero, () =>
                {
                    if (analysis) _analysisActual = true; else _lineupActual = true;
                    ShowLineupPage(analysis);
                });
            last.GetComponentInChildren<Text>().fontSize = 24;

            float fieldTop = .77f;
            if (analysis)
            {
                const int columns = 5;
                float step = .93f / columns;
                for (int i = 0; i < league.Clubs.Count; i++)
                {
                    int index = i;
                    float x = .035f + (i % columns) * step, y = .85f - (i / columns) * .063f;
                    var button = RuntimeUI.Button(parent, (i == 0 ? "우리 · " : "") + LeagueName(league.Clubs[i]),
                        i == _lineupClubId ? _session.ClubColor : _panel2, _white,
                        new Vector2(x, y), new Vector2(x + step - .008f, y + .056f), Vector2.zero, Vector2.zero,
                        () => { _lineupClubId = index; ShowLineupPage(true); });
                    button.gameObject.name = "TutorialRivalClub_" + index;
                    var label = button.GetComponentInChildren<Text>();
                    label.fontSize = 20; label.resizeTextForBestFit = true; label.resizeTextMinSize = 14; label.resizeTextMaxSize = 20;
                }
                fieldTop = .715f;
            }
            else
            {
                var compare = RuntimeUI.Button(parent, "10개 구단 전력분석실", _panel2, _white,
                    new Vector2(.035f, .84f), new Vector2(.31f, .905f), Vector2.zero, Vector2.zero, OpenLineupAnalysis);
                compare.GetComponentInChildren<Text>().fontSize = 23;
                var consult = RuntimeUI.Button(parent,"감독과 상담하기",_session.ClubColor,_white,
                    new Vector2(.33f,.84f),new Vector2(.58f,.905f),Vector2.zero,Vector2.zero,OpenManagerConsultation);
                consult.GetComponentInChildren<Text>().fontSize=23;
                TradeLabel(parent, "선수 기용은 감독의 권한입니다.", 19, _muted, .60f, .84f, .965f, .905f);
            }

            string when = lineup.Actual && !lineup.HasGame ? "실제 출전 기록 없음" :
                (lineup.HasGame ? (actual ? "최근 실제 경기 " : "다음 경기 예상 ") : "현재 선수단 기준 예상 ") +
                lineup.Date.ToString("yyyy.MM.dd") + (lineup.Opponent == null ? "" : " · vs " + LeagueName(lineup.Opponent)) +
                (lineup.Postseason ? " · 포스트시즌" : "");
            TradeLabel(parent, when, 22, _white, .035f, fieldTop + .002f, .60f, fieldTop + .065f, true);
            TradeLabel(parent, string.IsNullOrEmpty(lineup.ManagerName) ? "" : lineup.ManagerName + " · " + lineup.ManagerStyle,
                19, _muted, .615f, fieldTop + .002f, .965f, fieldTop + .065f);

            var field = RuntimeUI.Panel(parent, "LineupField", new Color(.045f, .13f, .10f), new Vector2(.035f, .075f),
                new Vector2(.665f, fieldTop), Vector2.zero, Vector2.zero);
            var diamond = new GameObject("BaseballDiamond", typeof(RectTransform), typeof(CanvasRenderer), typeof(LineupDiamondGraphic));
            diamond.transform.SetParent(field.transform, false);
            var rect = RuntimeUI.Rect(diamond);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            diamond.GetComponent<LineupDiamondGraphic>().raycastTarget = false;

            // Catcher at home plate; outfield is farthest from home.
            LineupFieldPosition(field.transform, lineup, "LF", "좌익수", .175f, .78f);
            LineupFieldPosition(field.transform, lineup, "CF", "중견수", .50f, .89f);
            LineupFieldPosition(field.transform, lineup, "RF", "우익수", .825f, .78f);
            LineupFieldPosition(field.transform, lineup, "SS", "유격수", .30f, .615f);
            LineupFieldPosition(field.transform, lineup, "2B", "2루수", .70f, .615f);
            LineupFieldPosition(field.transform, lineup, "3B", "3루수", .165f, .405f);
            LineupFieldPosition(field.transform, lineup, "1B", "1루수", .835f, .405f);
            LineupFieldPosition(field.transform, lineup, "P", "선발투수", .50f, .41f);
            LineupFieldPosition(field.transform, lineup, "C", "포수", .50f, .115f);
            LineupFieldPosition(field.transform, lineup, "DH", "지명타자", .155f, .115f);

            var order = RuntimeUI.Panel(parent, "BattingOrder", _panel,
                new Vector2(.68f, .075f), new Vector2(.965f, fieldTop), Vector2.zero, Vector2.zero);
            void SetDepth(bool value)
            {
                if (analysis) _analysisDepth = value; else _lineupDepth = value;
                ShowLineupPage(analysis);
            }
            var orderTab = RuntimeUI.Button(order.transform, "선발 타순", !depth ? _session.ClubColor : _panel2, _white,
                new Vector2(.04f, .89f), new Vector2(.47f, .98f), Vector2.zero, Vector2.zero, () => SetDepth(false));
            orderTab.GetComponentInChildren<Text>().fontSize = 20;
            var depthTab = RuntimeUI.Button(order.transform, actual ? "실제 교체" : "백업 · 투수진", depth ? _session.ClubColor : _panel2, _white,
                new Vector2(.49f, .89f), new Vector2(.96f, .98f), Vector2.zero, Vector2.zero, () => SetDepth(true));
            depthTab.GetComponentInChildren<Text>().fontSize = 20;
            if (depth) DrawLineupDepth(order.transform, lineup);
            else DrawLineupOrder(order.transform, lineup);
            string footer = actual ? (!lineup.HasGame ? "아직 치른 경기가 없습니다." :
                !lineup.KnownOrder ? "이전 저장 형식: 타순·야수 교체 미기록." : "최근 실제 경기 · 출전한 교체 선수만 표시 (미출전 백업 미기록).") :
                "감독 AI 예상 · 포지션별 출전 가능한 백업 후보 · 동일 유틸리티 선수는 여러 포지션에 표시될 수 있습니다.";
            if ((!lineup.Actual || lineup.HasGame) && !lineup.Complete) footer += "  /  일부 선발 정보 없음";
            TradeLabel(parent, footer, 19, _muted, .035f, .012f, .965f, .065f);
        }

        private void DrawLineupOrder(Transform parent, LineupSnapshot lineup)
        {
            float[] bounds = { 0, .15f, .35f, 1f };
            var header = RuntimeUI.Panel(parent, "Columns", _panel2, new Vector2(.04f, .81f), new Vector2(.96f, .88f), Vector2.zero, Vector2.zero);
            LeagueColumns(header.transform, new[] { "순", "POS", "선수" }, bounds, true);
            // Keep the nine order slots visible even if the team cannot field a full lineup.
            var hitters = lineup.Batters.ToList();
            for (int i = 0; i < 9; i++)
            {
                int slot = i + 1;
                var entry = lineup.KnownOrder ? hitters.FirstOrDefault(x => x.Order == slot) : hitters.ElementAtOrDefault(i);
                float top = .8f - i * .073f;
                var row = RuntimeUI.Panel(parent, "Batter" + slot, i % 2 == 0 ? _panel2 : _bg,
                    new Vector2(.04f, top - .068f), new Vector2(.96f, top), Vector2.zero, Vector2.zero);
                LeagueColumns(row.transform, new[] { lineup.KnownOrder ? slot.ToString() : "-", entry?.Position ?? "-", entry?.Player==null?"미정":DisplayPlayerName(entry.Player) }, bounds);
            }
            TradeLabel(parent, "선발투수  " + (lineup.StartingPitcher==null?"미정":DisplayPlayerName(lineup.StartingPitcher)), 23, _white, .045f, .035f, .955f, .13f, true);
        }

        private void DrawLineupDepth(Transform parent, LineupSnapshot lineup)
        {
            string summary = lineup.Actual ? "교체 야수 " + lineup.Bench.Count + "명 · 계투 " + lineup.Bullpen.Count + "명" :
                "백업 야수 " + lineup.Bench.Count + "명 · 선발진 +" + lineup.Rotation.Count + " · 불펜 " + lineup.Bullpen.Count;
            var summaryLabel = TradeLabel(parent, summary, 18, _muted, .045f, .81f, .955f, .885f);
            summaryLabel.resizeTextForBestFit = true; summaryLabel.resizeTextMinSize = 13; summaryLabel.resizeTextMaxSize = 18;
            float height = (lineup.Bench.Count + lineup.Rotation.Count + lineup.Bullpen.Count) * 56f + (lineup.Actual ? 2 : 3) * 85f;
            var content = RuntimeUI.ScrollArea(parent, "LineupDepth", new Vector2(.04f,.04f), new Vector2(.96f,.805f),
                Vector2.zero, Vector2.zero, Mathf.Max(420f,height));
            float y = 0f;
            void Group(string title, System.Collections.Generic.IReadOnlyList<PlayerData> players, bool hitter)
            {
                var heading = RuntimeUI.Panel(content, "DepthGroup", _panel2, new Vector2(0,1), new Vector2(1,1),
                    new Vector2(0,y-34f), new Vector2(0,y));
                TradeLabel(heading.transform, title + " (" + players.Count + ")", 19, _white, .035f,0,.97f,1,true);
                y -= 36f;
                if (players.Count == 0)
                {
                    var empty = RuntimeUI.Panel(content, "DepthEmpty", _bg, new Vector2(0,1), new Vector2(1,1),
                        new Vector2(0,y-36f), new Vector2(0,y));
                    TradeLabel(empty.transform, lineup.Actual ? "출전 기록 없음" : "출전 가능 후보 없음", 17, _muted, .035f,0,.97f,1);
                    y -= 38f;
                }
                for (int i=0;i<players.Count;i++)
                {
                    var p=players[i];
                    var positions=lineup.Backups.Where(b=>b.Player==p).Select(b=>b.Position).Distinct().ToArray();
                    string pos = hitter && lineup.Actual && positions.Length>0 ? positions[0] : p.PrimaryPosition;
                    var row = RuntimeUI.Button(content, "", i%2==0 ? _bg : _panel2, _white,
                        new Vector2(0,1),new Vector2(1,1),new Vector2(0,y-52f),new Vector2(0,y),
                        () => ShowLineupPlayer(lineup,p,pos));
                    string grade = lineup.Actual ? "" : " · " + ScoutingStars.GradeLabel(ScoutingStars.Get(_session,p).Current);
                    var name=TradeLabel(row.transform,DisplayPlayerName(p)+"  "+pos+grade,20,_white,.035f,.50f,.965f,.98f,true);
                    name.resizeTextForBestFit=true;name.resizeTextMinSize=14;name.resizeTextMaxSize=20;
                    string detail = hitter ? (positions.Length==0 ? (lineup.Actual ? "교체 출전" : "수비 대체 포지션 없음") :
                        (lineup.Actual ? "교체: " : "대체: ")+string.Join(" · ",positions)) : (lineup.Actual ? "계투 출전" :
                        "피로 "+p.TrainingFatigue.ToString("0")+" · 최근 투구부담 "+_session.League.Wear(p,lineup.Date).ToString("0"));
                    if(hitter&&!lineup.Actual) detail += " / 피로 "+p.TrainingFatigue.ToString("0");
                    var sub=TradeLabel(row.transform,detail,16,_muted,.035f,.02f,.965f,.50f);
                    sub.resizeTextForBestFit=true;sub.resizeTextMinSize=11;sub.resizeTextMaxSize=16;
                    // Labels must not swallow clicks to the player card.
                    name.raycastTarget=false;sub.raycastTarget=false;
                    y -= 56f;
                }
                y -= 7f;
            }
            Group(lineup.Actual ? "실제 교체 야수" : "야수 백업",lineup.Bench,true);
            if(!lineup.Actual)Group("선발 로테이션 (당일 선발 제외)",lineup.Rotation,false);
            Group(lineup.Actual ? "실제 계투" : "불펜 · 추가 투수",lineup.Bullpen,false);
        }

        private void LineupFieldPosition(Transform parent, LineupSnapshot lineup, string pos, string korean, float x, float y)
        {
            var entry = pos == "P" ? null : lineup.At(pos);
            var player = pos == "P" ? lineup.StartingPitcher : entry?.Player;
            float w = .235f, h = .132f;
            Color color = player == null ? new Color(.12f, .19f, .18f) :
                pos == "P" ? new Color(.12f, .30f, .43f) : pos == "DH" ? new Color(.14f, .19f, .24f) : new Color(.055f, .15f, .12f, .97f);
            var button = RuntimeUI.Button(parent, "", color, _white, new Vector2(x - w / 2f, y - h / 2f),
                new Vector2(x + w / 2f, y + h / 2f), Vector2.zero, Vector2.zero,
                player == null ? null : (Action)(() => ShowLineupPlayer(lineup, player, pos)));
            button.interactable = player != null;
            string label = pos + " " + korean + (entry != null && entry.Order > 0 ? " · " + entry.Order + "번" : "");
            bool emergency = !lineup.Actual && player != null && pos != "P" && pos != "DH" && !FieldingAptitude.CanCover(player, pos);
            if (!lineup.Actual && player != null && pos != "P" && pos != "DH")
                label += emergency ? " · 임시 수비" : " · 수비 " + FieldingAptitude.Label(FieldingAptitude.Grade(player, pos));
            var role = RuntimeUI.Label(button.transform, label, 17, emergency ? new Color(.98f, .72f, .35f) : new Color(.69f, .83f, .75f), TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(.02f, .70f), new Vector2(.98f, .98f), Vector2.zero, Vector2.zero);
            role.resizeTextForBestFit = true; role.resizeTextMinSize = 11; role.resizeTextMaxSize = 17; role.raycastTarget = false;
            string grade = player != null && !lineup.Actual ? " · " + ScoutingStars.GradeLabel(ScoutingStars.Get(_session,player).Current) : "";
            var name = RuntimeUI.Label(button.transform, player == null ? "미정" : DisplayPlayerName(player)+grade, 25, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(.02f, .33f), new Vector2(.98f, .71f), Vector2.zero, Vector2.zero);
            name.resizeTextForBestFit = true; name.resizeTextMinSize = 14; name.resizeTextMaxSize = 25; name.raycastTarget = false;
            var backup = lineup.BackupAt(pos);
            string prefix = lineup.Actual ? (pos=="P" ? "계투 " : "교체 ") :
                pos=="P" ? (lineup.Rotation.Count>0 ? "선발진 " : "불펜 ") : "백업 ";
            string backupLabel = backup == null ? (lineup.Actual ? "교체 기록 없음" : "백업 없음") : prefix + backup.Name + (!lineup.Actual ? " · "+ScoutingStars.GradeLabel(ScoutingStars.Get(_session,backup).Current) : "");
            var sub = RuntimeUI.Label(button.transform, backupLabel, 16, backup==null ? new Color(.86f,.70f,.43f) : new Color(.64f,.85f,.76f),
                TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(.015f,.02f),new Vector2(.985f,.33f),Vector2.zero,Vector2.zero);
            sub.resizeTextForBestFit=true;sub.resizeTextMinSize=11;sub.resizeTextMaxSize=16;sub.raycastTarget=false;
        }

        private void ShowLineupPlayer(LineupSnapshot lineup, PlayerData player, string position)
        {
            var dialog = RosterDialog("LineupPlayer", .16f, .12f);
            TradeLabel(dialog.transform, DisplayPlayerName(player) + " · " + position, 38, _white, .045f, .91f, .955f, .98f, true);
            TradeLabel(dialog.transform, LeagueName(lineup.Club) + (lineup.Actual ? " (경기 당시 소속)" : "") +
                "  /  " + player.Age + "세  /  " + player.HandednessLabel, 23, _muted, .045f, .83f, .955f, .91f);
            if (!player.Retired)
            {
                var rating = ScoutingStars.Get(_session, player);
                StarCard(dialog.transform, "현재 기량 추정", rating.Current, "스카우터 평가", .045f, .62f, .48f, .81f);
                StarCard(dialog.transform, "잠재력 추정", rating.Potential, "스카우터 평가", .52f, .62f, .955f, .81f);
            }
            TradeLabel(dialog.transform, "[현재 시즌 정규시즌 기록]\n" + ScoutingData.Performance(_session.League.Current, player),
                24, _white, .045f, .38f, .955f, .59f);
            RuntimeUI.Button(dialog.transform, "최근 경기", _panel2, _white, new Vector2(.045f, .07f), new Vector2(.32f, .16f),
                Vector2.zero, Vector2.zero, () => ShowRecentPlayerGames(player, 0, () => ShowLineupPlayer(lineup, player, position)));
            RuntimeUI.Button(dialog.transform, "커리어", _panel2, _white, new Vector2(.34f, .07f), new Vector2(.60f, .16f),
                Vector2.zero, Vector2.zero, () => ShowCareerPlayer(player, false));
            RuntimeUI.Button(dialog.transform, "닫기", _session.ClubColor, _white, new Vector2(.73f, .07f), new Vector2(.955f, .16f),
                Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}
