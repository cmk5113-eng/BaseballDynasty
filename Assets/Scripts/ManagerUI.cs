using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void OpenManagerCenter()
        {
            var dialog = RosterDialog("ManagerCenter", .075f, .055f);
            TradeLabel(dialog.transform, "감독 전술 및 경기 운용", 38, _white, .035f, .92f, .965f, .985f, true);
            TradeLabel(dialog.transform, "구단주가 감독을 선임합니다. 실제 타순·투수 운용·작전 선택은 감독의 권한입니다.", 22, _muted, .035f, .86f, .965f, .92f);
            var league = _session.League;
            var plan = ManagerTactics.ForClub(league.Clubs[0], _session.Staff);
            AddMetricCard(dialog.transform, "우리 감독", plan.ManagerName, plan.StyleLabel, .035f, .71f, .265f, .84f);
            AddMetricCard(dialog.transform, "선발 운용", plan.RotationSize + "인 로테이션", "선발 인내 " + ManagerTactics.Rate(plan.StarterPatience), .28f, .71f, .5f, .84f);
            AddMetricCard(dialog.transform, "불펜·대타", ManagerTactics.Rate(plan.BullpenAggression), "야수 교체 " + ManagerTactics.Rate(plan.BenchUse), .515f, .71f, .73f, .84f);
            AddMetricCard(dialog.transform, "주루·번트", ManagerTactics.Rate(plan.Steal), "희생번트 " + ManagerTactics.Rate(plan.Bunt), .745f, .71f, .965f, .84f);
            string[] headers = { "구단", "감독 유형", "선발", "교체", "매치업", "도루", "번트", "장타" };
            float[] bounds = { 0, .21f, .40f, .49f, .60f, .70f, .80f, .90f, 1f };
            var content = CareerTable(dialog.transform, headers, bounds, league.Clubs.Count, .69f);
            for (int i = 0; i < league.Clubs.Count; i++)
            {
                var team = league.Clubs[i]; var m = ManagerTactics.ForClub(team, _session.Staff);
                var row = LeagueRow(content, i, team.Id == 0, () => ShowManagerTeam(team));
                LeagueColumns(row.transform, new[] { LeagueName(team), m.StyleLabel, m.RotationSize + "인",
                    ManagerTactics.Rate(m.BenchUse), ManagerTactics.Rate(m.Platoon), ManagerTactics.Rate(m.Steal),
                    ManagerTactics.Rate(m.Bunt), ManagerTactics.Rate(m.Power) }, bounds);
            }
            TradeLabel(dialog.transform, "구단 선택 → 실제 전술 기록", 20, _muted, .035f, .025f, .47f, .095f);
            RuntimeUI.Button(dialog.transform, "감독과 상담하기", _session.ClubColor, _white,
                new Vector2(.49f,.025f),new Vector2(.77f,.095f),Vector2.zero,Vector2.zero,OpenManagerConsultation);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .095f), Vector2.zero, Vector2.zero, CloseModal);
        }


        private void OpenManagerConsultation() => ShowManagerConsultation(ManagerConsultTopic.Overview);

        private void ShowManagerConsultation(ManagerConsultTopic topic, string notice = "")
        {
            var meeting=new ManagerConsultation(_session,_session.Calendar.CurrentDate);
            var dialog=RosterDialog("ManagerConsultation",.075f,.055f);
            TradeLabel(dialog.transform,"감독과 상담하기",38,_white,.035f,.91f,.58f,.985f,true);
            TradeLabel(dialog.transform,FormatDate(_session.Calendar.CurrentDate),22,_muted,.68f,.91f,.965f,.985f);
            TradeLabel(dialog.transform,meeting.Plan.ManagerName+" · "+meeting.Plan.StyleLabel,25,_green,.035f,.84f,.965f,.905f,true);
            var menu=RuntimeUI.Panel(dialog.transform,"ConsultTopics",_bg,new Vector2(.035f,.14f),new Vector2(.34f,.82f),
                Vector2.zero,Vector2.zero);
            var questions=(ManagerConsultTopic[])Enum.GetValues(typeof(ManagerConsultTopic));
            for(int i=0;i<questions.Length;i++)
            {
                var choice=questions[i];
                float top=.975f-i*.115f;
                var q=RuntimeUI.Button(menu.transform,ManagerConsultation.Question(choice),
                    topic==choice?_session.ClubColor:_panel2,_white,new Vector2(.035f,top-.101f),new Vector2(.965f,top),
                    Vector2.zero,Vector2.zero,()=>ShowManagerConsultation(choice));
                var label=q.GetComponentInChildren<Text>();
                label.fontSize=22;label.resizeTextForBestFit=true;label.resizeTextMinSize=15;label.resizeTextMaxSize=22;
            }
            var playerButton=RuntimeUI.Button(menu.transform,"개별 선수 기용 상담",_panel2,_white,new Vector2(.035f,.055f),
                new Vector2(.965f,.155f),Vector2.zero,Vector2.zero,()=>ShowManagerConsultPlayers(0));
            playerButton.GetComponentInChildren<Text>().fontSize=22;

            var reply=RuntimeUI.Panel(dialog.transform,"ConsultReply",_bg,new Vector2(.36f,.14f),new Vector2(.965f,.82f),
                Vector2.zero,Vector2.zero);
            TradeLabel(reply.transform,"구단주  ·  "+ManagerConsultation.Question(topic),24,_white,.04f,.86f,.96f,.98f,true);
            TradeLabel(reply.transform,meeting.Plan.ManagerName+"의 답변",22,_green,.04f,.755f,.96f,.855f,true);
            string body=(string.IsNullOrEmpty(notice)?"":"[감독 검토 결과]\n"+notice+"\n\n")+meeting.Answer(topic);
            DrawManagerConsultBody(reply.transform,body,.04f,.04f,.96f,.745f);
            RuntimeUI.Button(dialog.transform,"선수단 재편 검토 요청",_session.ClubColor,_white,
                new Vector2(.035f,.035f),new Vector2(.32f,.115f),Vector2.zero,Vector2.zero,()=>
                ShowConfirmModal("감독에게 선수단 재편 요청","감독이 현재 선수단을 다시 평가합니다. 1·2군 편성이 달라질 수 있으며 감독이 최종 결정합니다.",
                    "요청",()=>
                    {
                        string result=_session.RosterManagement.ReviewOwn(_session.Calendar.CurrentDate);
                        string saved=AutoSaveReport();
                        ShowRoster();ShowManagerConsultation(topic,result+saved);
                    }));
            RuntimeUI.Button(dialog.transform,"감독 전술",_panel2,_white,new Vector2(.34f,.035f),new Vector2(.51f,.115f),
                Vector2.zero,Vector2.zero,OpenManagerCenter);
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.79f,.035f),new Vector2(.965f,.115f),
                Vector2.zero,Vector2.zero,CloseModal);
        }

        private void DrawManagerConsultBody(Transform parent,string body,float left,float bottom,float right,float top)
        {
            float lines=body.Split('\n').Sum(l=>Mathf.Max(1,Mathf.CeilToInt(l.Length/35f)));
            var content=RuntimeUI.ScrollArea(parent,"ConsultBody",new Vector2(left,bottom),new Vector2(right,top),
                Vector2.zero,Vector2.zero,Mathf.Max(400f,lines*34f+40f));
            var text=RuntimeUI.Label(content,body,24,_white,TextAnchor.UpperLeft,FontStyle.Normal,
                new Vector2(.01f,0),new Vector2(.985f,1),new Vector2(0,5),new Vector2(0,-8));
            text.raycastTarget=false;
        }

        private void ShowManagerConsultPlayers(int filter)
        {
            var meeting=new ManagerConsultation(_session,_session.Calendar.CurrentDate);
            var dialog=RosterDialog("ManagerConsultPlayers",.11f,.07f);
            TradeLabel(dialog.transform,"개별 선수 기용 상담",36,_white,.035f,.91f,.965f,.985f,true);
            TradeLabel(dialog.transform,meeting.Plan.ManagerName+" · 선수 선택 시 현재 등록·기용 구상과 최근 기록을 확인합니다.",21,_muted,.035f,.84f,.965f,.905f);
            string[] filters={"전체","1군","2군"};
            for(int i=0;i<filters.Length;i++)
            {
                int pick=i;float x=.035f+i*.19f;
                RuntimeUI.Button(dialog.transform,filters[i],filter==i?_session.ClubColor:_panel2,_white,
                    new Vector2(x,.76f),new Vector2(x+.18f,.825f),Vector2.zero,Vector2.zero,()=>ShowManagerConsultPlayers(pick));
            }
            var first=_session.Roster.FirstTeam;
            var players=RosterManagement.Players(_session.Roster).Where(p=>!p.Retired&&
                (filter==0||(filter==1?first.Contains(p):!first.Contains(p))))
                .Distinct().OrderBy(p=>first.Contains(p)?0:1).ThenBy(p=>p.PrimaryPosition).ThenBy(p=>p.Name).ToList();
            float[] bounds={0,.10f,.36f,.48f,.62f,1f};
            var content=CareerTable(dialog.transform,new[]{"소속","선수","POS","감독 평가","상태"},bounds,players.Count,.735f);
            for(int i=0;i<players.Count;i++)
            {
                var p=players[i];
                var issue=meeting.ReviewProblem(p);
                var row=LeagueRow(content,i,first.Contains(p),()=>ShowManagerPlayerConsultation(p,filter));
                LeagueColumns(row.transform,new[]{first.Contains(p)?"1군":"2군",p.Name,p.PrimaryPosition,
                    meeting.Grade(p),issue??RosterManagement.ConditionLabel(p)},bounds);
            }
            if(players.Count==0)TradeLabel(content,"해당 선수단에 소속된 선수가 없습니다.",22,_muted,.03f,.84f,.97f,.98f);
            RuntimeUI.Button(dialog.transform,"상담 목록",_panel2,_white,new Vector2(.035f,.035f),new Vector2(.25f,.105f),
                Vector2.zero,Vector2.zero,OpenManagerConsultation);
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.79f,.035f),new Vector2(.965f,.105f),
                Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowManagerPlayerConsultation(PlayerData player,int filter=0,string notice="")
        {
            if(!_session.RosterManagement.Owns(player)||player.Retired){ShowManagerConsultPlayers(filter);return;}
            var meeting=new ManagerConsultation(_session,_session.Calendar.CurrentDate);
            var dialog=RosterDialog("ManagerPlayerConsult",.16f,.08f);
            TradeLabel(dialog.transform,player.Name+" 기용 상담",36,_white,.045f,.91f,.955f,.985f,true);
            TradeLabel(dialog.transform,meeting.Plan.ManagerName+" · "+meeting.Plan.StyleLabel,23,_green,.045f,.84f,.955f,.91f,true);
            string body=(string.IsNullOrEmpty(notice)?"":"[감독 결정]\n"+notice+"\n\n")+meeting.PlayerAnswer(player);
            DrawManagerConsultBody(dialog.transform,body,.045f,.19f,.955f,.82f);
            var problem=meeting.ReviewProblem(player);
            bool promote=!_session.Roster.FirstTeam.Contains(player);
            string action=promote?"1군 승격 검토":"2군 강등 검토";
            var move=RuntimeUI.Button(dialog.transform,action+" 요청",_session.ClubColor,_white,new Vector2(.045f,.045f),
                new Vector2(.35f,.135f),Vector2.zero,Vector2.zero,()=>
                ShowConfirmModal(action,player.Name+" 선수의 "+action+"을 감독에게 요청하시겠습니까?\n전체 선수단을 함께 재평가하며 감독이 최종 결정합니다.",
                    "요청",()=>
                    {
                        var currentMeeting=new ManagerConsultation(_session,_session.Calendar.CurrentDate);
                        var issue=currentMeeting.ReviewProblem(player);
                        if(issue!=null){ShowManagerPlayerConsultation(player,filter,issue);return;}
                        string result=_session.RosterManagement.RequestPlayerMove(player,_session.Calendar.CurrentDate);
                        string saved=AutoSaveReport();
                        ShowRoster();ShowManagerPlayerConsultation(player,filter,result+saved);
                    }));
            move.interactable=problem==null;
            RuntimeUI.Button(dialog.transform,"선수 프로필",_panel2,_white,new Vector2(.37f,.045f),new Vector2(.59f,.135f),
                Vector2.zero,Vector2.zero,()=>ShowPlayerDetail(player,()=>ShowManagerPlayerConsultation(player,filter)));
            RuntimeUI.Button(dialog.transform,"선수 목록",_panel2,_white,new Vector2(.61f,.045f),new Vector2(.955f,.135f),
                Vector2.zero,Vector2.zero,()=>ShowManagerConsultPlayers(filter));
        }

        private void ShowManagerTeam(LeagueClub team)
        {
            var plan = ManagerTactics.ForClub(team, _session.Staff);
            var dialog = RosterDialog("ManagerTeam", .075f, .055f);
            TradeLabel(dialog.transform, LeagueName(team) + " · " + plan.ManagerName, 36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, plan.StyleLabel + " / " + plan.RotationSize + "인 선발 / 선발 인내 " + ManagerTactics.Rate(plan.StarterPatience) +
                " / 불펜 " + ManagerTactics.Rate(plan.BullpenAggression), 22, _muted, .035f, .845f, .965f, .91f);
            var regular = _session.League.Seasons.SelectMany(s => s.Schedule.Concat(s.Postseason?.Series.SelectMany(x => x.Games) ?? Enumerable.Empty<BallGame>()));
            var games = regular.Where(g => g.Played && g.Involves(team.Id) && g.TacticalReport != null)
                .OrderByDescending(g => g.Date).Take(30).ToList();
            int changes = games.Sum(g => g.TacticalReport.Events.Count(e => e.ClubId == team.Id && e.Kind == "투수 교체"));
            int bench = games.Sum(g => g.TacticalReport.Events.Count(e => e.ClubId == team.Id && (e.Kind == "대타" || e.Kind == "대주자" || e.Kind == "대수비")));
            int tactics = games.Sum(g => g.TacticalReport.Events.Count(e => e.ClubId == team.Id && (e.Kind == "도루" || e.Kind == "도루 실패" || e.Kind == "희생번트" || e.Kind == "고의4구")));
            AddMetricCard(dialog.transform, "표본 경기", games.Count + "경기", "최근 최대 30경기", .035f, .705f, .25f, .835f);
            AddMetricCard(dialog.transform, "투수 교체", changes + "회", "실제 경기 기록", .265f, .705f, .48f, .835f);
            AddMetricCard(dialog.transform, "야수 교체", bench + "회", "대타·대주자·수비", .495f, .705f, .71f, .835f);
            AddMetricCard(dialog.transform, "작전 실행", tactics + "회", "도루·번트·고의4구", .725f, .705f, .965f, .835f);
            string[] headers = { "일자", "상대", "결과", "선발 투수", "선발 이닝 / 투구", "교체·작전" };
            float[] bounds = { 0, .15f, .35f, .46f, .65f, .82f, 1f };
            var content = CareerTable(dialog.transform, headers, bounds, games.Count, .69f);
            for (int i = 0; i < games.Count; i++)
            {
                var g = games[i]; bool home = g.Home.Id == team.Id;
                var pitcher = (home ? g.HomePitchers : g.AwayPitchers).FirstOrDefault(x => x.Starts > 0);
                int ownRuns = home ? g.HomeRuns : g.AwayRuns, otherRuns = home ? g.AwayRuns : g.HomeRuns;
                var row = LeagueRow(content, i, ownRuns > otherRuns, () => ShowTacticsReport(g));
                LeagueColumns(row.transform, new[] { g.Date.ToString("yyyy.MM.dd"), LeagueName(home ? g.Away : g.Home), ownRuns + ":" + otherRuns,
                    pitcher?.Player.Name ?? "-", pitcher == null ? "-" : pitcher.IP + "IP / " + pitcher.Pitches,
                    g.TacticalReport.Events.Count(e => e.ClubId == team.Id) + "건" }, bounds);
            }
            if (games.Count == 0) TradeLabel(content, "v0.23 이후 진행된 경기가 없습니다.", 24, _muted, .02f, .83f, .98f, .99f);
            RuntimeUI.Button(dialog.transform, "감독 비교", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.23f, .095f), Vector2.zero, Vector2.zero, OpenManagerCenter);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .095f), Vector2.zero, Vector2.zero, CloseModal);
        }

        private void ShowTacticsReport(BallGame game)
        {
            if (game.TacticalReport == null) { ShowModal("전술 기록 없음", "v0.23 이전 경기입니다.", "확인"); return; }
            var report = game.TacticalReport;
            var dialog = RosterDialog("GameTactics", .075f, .055f);
            TradeLabel(dialog.transform, LeagueName(game.Away) + "  " + game.AwayRuns + " : " + game.HomeRuns + "  " + LeagueName(game.Home),
                36, _white, .035f, .91f, .965f, .985f, true);
            TradeLabel(dialog.transform, game.Date.ToString("yyyy.MM.dd") + " · " + (game.IsFutures ? "퓨처스" : "1군") + " · 실제 전술 기록",
                22, _muted, .035f, .85f, .965f, .91f);
            AddMetricCard(dialog.transform, "원정 감독", report.Away?.StyleLabel ?? "-", report.Away?.ManagerName ?? "-", .035f, .705f, .48f, .835f);
            AddMetricCard(dialog.transform, "홈 감독", report.Home?.StyleLabel ?? "-", report.Home?.ManagerName ?? "-", .495f, .705f, .965f, .835f);
            float[] bounds = { 0, .10f, .27f, .43f, .52f, 1f };
            var content = CareerTable(dialog.transform, new[] { "이닝", "구단", "결정", "점수차", "내용" }, bounds, report.Events.Count, .69f);
            for (int i = 0; i < report.Events.Count; i++)
            {
                var e = report.Events[i]; var row = LeagueRow(content, i, e.ClubId == 0);
                LeagueColumns(row.transform, new[] { e.Inning + (e.Top ? "초" : "말"), LeagueName(_session.League.Clubs[e.ClubId]),
                    e.Kind, e.Lead.ToString("+0;-0;0"), e.Detail }, bounds);
            }
            if (report.Events.Count == 0) TradeLabel(content, "기록할 교체나 작전이 없었습니다.", 23, _muted, .02f, .83f, .98f, .99f);
            RuntimeUI.Button(dialog.transform, "박스스코어", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.23f, .095f), Vector2.zero, Vector2.zero, () => ShowBoxScore(game));
            RuntimeUI.Button(dialog.transform, "감독 비교", _panel2, _white, new Vector2(.25f, .025f), new Vector2(.44f, .095f), Vector2.zero, Vector2.zero, OpenManagerCenter);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .095f), Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}
