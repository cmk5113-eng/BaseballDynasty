using System;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _clubhouseTab, _clubhouseFilter;
        private string _clubhouseNotice = "";

        private void OpenClubhouseCenter()
        {
            _clubhouseTab = 0; _clubhouseFilter = 0; _clubhouseNotice = "";
            _session.Clubhouse.CaptureRosters(_session, _session.Calendar.CurrentDate);
            ShowClubhouseCenter();
        }

        private void ShowClubhouseCenter()
        {
            var s = _session; var date = s.Calendar.CurrentDate;
            var roster = RosterManagement.Players(s.Roster).Where(p => !p.Retired && p.DraftEntrySeason <= date.Year).ToList();
            int concerns = roster.Count(p => ClubhouseData.Profile(p).Unrest >= 35f);
            int requests = roster.Count(p => ClubhouseData.Profile(p).TradeRequest);
            var dialog = RosterDialog("Clubhouse", .075f, .045f);
            TradeLabel(dialog.transform, "선수단 분위기", 36, _white, .035f, .92f, .965f, .985f, true);
            TradeLabel(dialog.transform, "프런트 면담과 소통 관리 · 엔트리 및 경기 기용은 감독 권한", 21, _muted, .035f, .87f, .96f, .92f);
            AddMetricCard(dialog.transform, "1군 팀 케미스트리", ClubhouseData.Cohesion(s.Roster).ToString("0") + " / 100",
                ClubhouseData.MoraleLabel(ClubhouseData.Cohesion(s.Roster)), .035f, .735f, .25f, .865f);
            AddMetricCard(dialog.transform, "2군 팀 케미스트리", ClubhouseData.Cohesion(s.Roster, true).ToString("0") + " / 100",
                "육성 분위기", .265f, .735f, .48f, .865f);
            AddMetricCard(dialog.transform, "선수 불만", concerns + "명", "이적 요청 " + requests + "명", .495f, .735f, .71f, .865f);
            AddMetricCard(dialog.transform, "주장", s.Roster.Culture?.Captain?.Name ?? "공석",
                s.Roster.Culture?.Captain == null ? "자동 선임 대기" : "리더십 " + TeamCulture.LeadershipLabel(s.Roster.Culture.Captain), .725f, .735f, .965f, .865f);

            RuntimeUI.Button(dialog.transform, "선수별 상태", _clubhouseTab == 0 ? s.ClubColor : _panel2, _white,
                new Vector2(.035f, .66f), new Vector2(.185f, .725f), Vector2.zero, Vector2.zero,
                () => { _clubhouseTab = 0; ShowClubhouseCenter(); });
            RuntimeUI.Button(dialog.transform, "면담·불만 기록", _clubhouseTab == 1 ? s.ClubColor : _panel2, _white,
                new Vector2(.195f, .66f), new Vector2(.365f, .725f), Vector2.zero, Vector2.zero,
                () => { _clubhouseTab = 1; ShowClubhouseCenter(); });
            if (_clubhouseTab == 0)
            {
                string[] labels = { "전체", "1군", "2군", "불만 선수", "주의·심각", "긍정" };
                RuntimeUI.Button(dialog.transform, labels[_clubhouseFilter], _panel2, _white,
                    new Vector2(.375f, .66f), new Vector2(.515f, .725f), Vector2.zero, Vector2.zero,
                    () => { _clubhouseFilter = (_clubhouseFilter + 1) % labels.Length; ShowClubhouseCenter(); });
            }
            string meetingProblem = s.Clubhouse.MeetingProblem(date);
            var meeting = RuntimeUI.Button(dialog.transform, meetingProblem == null ? "선수단 간담회" : "간담회 대기 중",
                _panel2, _white, new Vector2(.755f, .66f), new Vector2(.965f, .725f), Vector2.zero, Vector2.zero,
                () => ShowConfirmModal("선수단 간담회", "구단주·프런트가 공통 목표와 어려움을 공유합니다. 45일에 한 번 진행할 수 있습니다.", "진행", () =>
                {
                    string error = s.Clubhouse.TeamMeeting(s, date);
                    _clubhouseNotice = error ?? "선수단 간담회 완료 · 사기와 조직 분위기를 개선했습니다.";
                    ShowClubhouseCenter();
                }));
            meeting.interactable = meetingProblem == null;
            RuntimeUI.Button(dialog.transform, "팀 문화", _session.ClubColor, _white,
                new Vector2(.53f,.66f),new Vector2(.745f,.725f),Vector2.zero,Vector2.zero,OpenCultureCenter);
            if (_clubhouseTab == 0)
            {
                var snapshots=PlayerThoughts.ForRoster(s,roster);
                var players = roster.Where(p=>snapshots.ContainsKey(p)).Where(p => _clubhouseFilter == 0 ||
                    _clubhouseFilter == 1 && s.Roster.FirstTeam.Contains(p) ||
                    _clubhouseFilter == 2 && s.Roster.SecondTeam.Contains(p) ||
                    _clubhouseFilter == 3 && (ClubhouseData.ReadProfile(p).Unrest>=35f||ClubhouseData.ReadProfile(p).TradeRequest) ||
                    _clubhouseFilter == 4 && (snapshots[p].Primary.Mood==ThoughtMood.Concern||snapshots[p].Primary.Mood==ThoughtMood.Urgent) ||
                    _clubhouseFilter == 5 && snapshots[p].Primary.Mood==ThoughtMood.Positive)
                    .OrderByDescending(p=>snapshots[p].Primary.Priority).ThenBy(p=>p.JerseyNumber).ToList();
                string[] headers = { "선수", "성격", "기대 역할", "사기", "감독 관계", "현재 생각" };
                float[] bounds = { 0, .18f, .31f, .46f, .55f, .66f, 1f };
                var content = CareerTable(dialog.transform, headers, bounds, players.Count, .65f);
                for (int i = 0; i < players.Count; i++)
                {
                    var p=players[i];var m=ClubhouseData.ReadProfile(p);
                    var thought=snapshots[p].Primary;
                    var row=LeagueRow(content,i,m.TradeRequest,()=>ShowClubhousePlayer(p,returnToList:RememberModalScroll(ShowClubhouseCenter)));
                    LeagueColumns(row.transform,new[]{"#"+p.JerseyNumber+" "+DisplayPlayerName(p),ClubhouseData.PersonalityLabel(p),ClubhouseData.RoleLabel(m.Role),
                        ClubhouseData.MoraleLabel(m.Morale),ClubhouseData.TrustLabel(m.ManagerTrust),""},bounds);
                    DrawThoughtBadge(row.transform,thought,bounds[5]+.006f,.09f,.987f,.91f);
                }
                if (players.Count == 0) TradeLabel(content, "해당하는 선수가 없습니다.", 23, _muted, .02f, .83f, .98f, .99f);
            }
            else
            {
                var events = s.Clubhouse.History.Where(e => e.ClubId == 0).Reverse().Take(150).ToList();
                float[] bounds = { 0, .15f, .34f, .53f, 1f };
                var content = CareerTable(dialog.transform, new[] { "날짜", "선수", "유형", "내용" }, bounds, events.Count, .65f);
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    var row = LeagueRow(content, i, false);
                    LeagueColumns(row.transform, new[] { e.Date.ToString("yyyy.MM.dd"), e.Player?.Name ?? "선수단", e.Kind, e.Detail }, bounds);
                }
                if (events.Count == 0) TradeLabel(content, "아직 기록된 면담이나 불만이 없습니다.", 23, _muted, .02f, .83f, .98f, .99f);
            }
            TradeLabel(dialog.transform, _clubhouseNotice.Length == 0 ? "선수를 선택해 생각의 근거 및 개별 면담을 확인하세요." : _clubhouseNotice,
                19, _muted, .035f, .025f, .76f, .095f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.79f, .025f), new Vector2(.965f, .095f),
                Vector2.zero, Vector2.zero, CloseModal);
        }

        private int _cultureTab;
        private string _cultureNotice = "";

        private void OpenCultureCenter()
        {
            _cultureTab = 0; _cultureNotice = "";
            ShowCultureCenter();
        }

        private void ShowCultureCenter()
        {
            var s = _session; var date = s.Calendar.CurrentDate;
            s.Clubhouse.CaptureRosters(s,date);
            var c = TeamCulture.Ensure(s.Roster);
            var dialog = RosterDialog("TeamCulture", .075f,.045f);
            TradeLabel(dialog.transform,"선수단 문화",36,_white,.035f,.92f,.965f,.985f,true);
            string[] tabs = { "프랜차이즈 스타", "인간관계", "주장", "멘토링" };
            for (int i=0;i<tabs.Length;i++)
            {
                int selected=i; float left=.035f+i*.235f;
                RuntimeUI.Button(dialog.transform,tabs[i],_cultureTab==i?s.ClubColor:_panel2,_white,
                    new Vector2(left,.83f),new Vector2(left+.22f,.91f),Vector2.zero,Vector2.zero,
                    ()=>{_cultureTab=selected;_cultureNotice="";ShowCultureCenter();});
            }
            if (_cultureTab == 0)
            {
                int stars=c.Members.Count(p=>TeamCulture.FranchiseLevel(p,date)>0);
                TradeLabel(dialog.transform, "구단 상징 선수 " + stars + "명 · 상품 매출 추가 +" +
                    ((TeamCulture.FranchiseMerchandise(s.Roster,date)-1f)*100f).ToString("0")+"% · 장기 소속과 인기도에 따라 선정",
                    20,_muted,.035f,.745f,.965f,.825f);
                var rows=c.Members.OrderByDescending(p=>TeamCulture.FranchiseLevel(p,date)).ThenByDescending(p=>TeamCulture.Tenure(p,date))
                    .ThenByDescending(PlayerPopularity.Score).ToList();
                float[] bounds={0,.22f,.32f,.48f,.67f,.82f,1f};
                var content=CareerTable(dialog.transform,new[]{"선수","나이","연속 소속","구단 내 위상","인기도","역할"},bounds,rows.Count,.735f);
                for(int i=0;i<rows.Count;i++)
                {
                    var p=rows[i];
                    LeagueColumns(LeagueRow(content,i,TeamCulture.FranchiseLevel(p,date)>0,
                        ()=>ShowPlayerDetail(p,RememberModalScroll(ShowCultureCenter))).transform,
                        new[]{p.Name,p.Age.ToString(),TeamCulture.Tenure(p,date).ToString("0.0")+"년"+(p.ClubIdentity?.EstimatedTenure==true?"*":""),
                        TeamCulture.FranchiseLabel(p,date),PlayerPopularity.Score(p).ToString("0.0"),c.Captain==p?"주장":s.Roster.FirstTeam.Contains(p)?"1군":"2군"},bounds);
                }
                TradeLabel(dialog.transform,"* 기존 소속 기간 추정 · 이탈 시 팬 충성도 및 팬 수 감소",19,_muted,.035f,.025f,.74f,.095f);
            }
            else if (_cultureTab == 1)
            {
                int friends=c.Relationships.Count(r=>r.Affinity>=65f), conflicts=c.Relationships.Count(r=>r.Affinity<25f);
                TradeLabel(dialog.transform,"친밀 관계 "+friends+"쌍 / 갈등 "+conflicts+"쌍 · 선수 쌍을 눌러 관계 중재",21,_muted,.035f,.745f,.965f,.825f);
                var rows=c.Relationships.OrderBy(r=>r.Affinity).ToList();
                DrawRelationRows(dialog.transform,rows.ToArray(),.735f,ShowCultureCenter);
            }
            else if (_cultureTab == 2)
            {
                TradeLabel(dialog.transform,c.Captain==null?"현재 주장 공석":("현재 주장 "+c.Captain.Name+" · 리더십 "+TeamCulture.LeadershipLabel(c.Captain)+
                    " · 선임 "+c.CaptainSince.ToString("yyyy.MM.dd")),24,_white,.035f,.745f,.965f,.825f,true);
                var rows=s.Roster.FirstTeam.Where(p=>TeamCulture.CaptainEligible(s.Roster,p,date)).OrderByDescending(p=>p==c.Captain)
                    .ThenByDescending(TeamCulture.Leadership).ToList();
                float[] bounds={0,.23f,.33f,.50f,.68f,.84f,1f};
                var content=CareerTable(dialog.transform,new[]{"선수","나이","리더십","소속 기간","사기","상태"},bounds,rows.Count,.735f);
                for(int i=0;i<rows.Count;i++)
                {
                    var p=rows[i]; string problem=TeamCulture.CaptainProblem(s,p,date);
                    LeagueColumns(LeagueRow(content,i,p==c.Captain,()=>
                    {
                        if(problem!=null){_cultureNotice=problem;ShowCultureCenter();return;}
                        ShowConfirmModal("주장 선임",p.Name+"을 주장으로 선임할까요? 주장은 1군 팀 케미스트리와 사기에 영향을 줍니다.","선임",()=>
                        {
                            _cultureNotice=TeamCulture.AppointCaptain(s,p,date)??"주장 선임 완료";
                            AutoSaveReport();ShowCultureCenter();
                        });
                    }).transform,new[]{p.Name,p.Age.ToString(),TeamCulture.LeadershipLabel(p),TeamCulture.Tenure(p,date).ToString("0.0")+"년",
                        ClubhouseData.MoraleLabel(ClubhouseData.Profile(p).Morale),p==c.Captain?"현재 주장":problem==null?"선임 가능":"교체 대기"},bounds);
                }
            }
            else
            {
                TradeLabel(dialog.transform,"25세 이하 선수 · 멘토당 최대 2명 · 특수능력 5개까지 반복 전수",20,_muted,.035f,.745f,.70f,.825f);
                RuntimeUI.Button(dialog.transform,"자동 배정",_panel2,_white,new Vector2(.73f,.75f),new Vector2(.965f,.825f),Vector2.zero,Vector2.zero,()=>
                {
                    _cultureNotice="멘토링 "+TeamCulture.AutoMentors(s.Roster,date)+"쌍 신규 지정"; AutoSaveReport();ShowCultureCenter();
                });
                var rows=c.Members.Where(p=>TeamCulture.PupilEligible(p,date)).OrderBy(p=>p.Age).ThenBy(p=>p.Name).ToList();
                float[] bounds={0,.19f,.27f,.38f,.58f,.70f,.82f,1f};
                var content=CareerTable(dialog.transform,new[]{"유망주","나이","포지션","멘토","교류 월수","기술전수","상태"},bounds,rows.Count,.735f);
                for(int i=0;i<rows.Count;i++)
                {
                    var p=rows[i]; var pair=TeamCulture.Mentoring(s.Roster,p);
                    string progress=PlayerSkillRules.Count(p)>=PlayerSkillRules.MaxSkills?"5/5 완료":pair==null?"-":!TeamCulture.CanLearnSkill(pair)?"조언":(TeamCulture.MentorProgress(pair)/6f*100f).ToString("0")+"% ("+PlayerSkillRules.Count(p)+"/5)";
                    LeagueColumns(LeagueRow(content,i,pair!=null,()=>
                    {
                        if(pair==null)ShowMentorPicker(p);
                        else ShowConfirmModal("멘토링 해제",pair.Mentor.Name+"과 "+p.Name+"의 멘토링을 종료할까요? 기술 전수 진행은 초기화됩니다.","해제",()=>
                        {
                            TeamCulture.RemoveMentor(s.Roster,p);_cultureNotice="멘토링 해제 완료";AutoSaveReport();ShowCultureCenter();
                        });
                    }).transform,new[]{p.Name,p.Age.ToString(),p.PrimaryPosition,pair?.Mentor.Name??"미지정",
                        pair==null?"-":pair.Months.ToString(),progress,pair==null?"지정": "관리 / 해제"},bounds);
                }
            }
            if (_cultureTab != 0) TradeLabel(dialog.transform,_cultureNotice.Length>0?_cultureNotice:
                _cultureTab==1?"갈등 관계를 중재하면 월간 면담 기회 1회 사용":_cultureTab==2?"주장 교체는 30일 간격 · 선수 선발권은 감독에게 있음":"유망주를 선택해 멘토 지정 또는 해제",19,_muted,.035f,.025f,.72f,.095f);
            RuntimeUI.Button(dialog.transform,"선수단 분위기",_panel2,_white,new Vector2(.73f,.025f),new Vector2(.965f,.095f),Vector2.zero,Vector2.zero,ShowClubhouseCenter);
        }

        private void ShowMentorPicker(PlayerData pupil)
        {
            var s=_session;var date=s.Calendar.CurrentDate;
            var dialog=RosterDialog("MentorPicker",.12f,.06f);
            TradeLabel(dialog.transform,pupil.Name+" · 멘토 지정",34,_white,.035f,.91f,.965f,.985f,true);
            TradeLabel(dialog.transform,"같은 투타 유형 · 만 30세 이상 또는 만 27세 이상 경력 7년 · 담당 2명까지",20,_muted,.035f,.825f,.965f,.905f);
            var rows=RosterManagement.Players(s.Roster).Where(p=>TeamCulture.MentorProblem(s.Roster,p,pupil,date)==null)
                .OrderByDescending(p=>TeamCulture.CanLearnSkill(new MentorPair{Mentor=p,Pupil=pupil}))
                .ThenByDescending(TeamCulture.Leadership).ToList();
            float[] bounds={0,.25f,.36f,.51f,.68f,.84f,1f};
            var content=CareerTable(dialog.transform,new[]{"선수","나이","포지션","리더십","현재 관계","담당"},bounds,rows.Count,.81f);
            for(int i=0;i<rows.Count;i++)
            {
                var p=rows[i]; var relation=TeamCulture.Relation(s.Roster,p,pupil);
                LeagueColumns(LeagueRow(content,i,false,()=>
                {
                    _cultureNotice=TeamCulture.AssignMentor(s.Roster,p,pupil,date)??(p.Name+" → "+pupil.Name+" 멘토링 시작");
                    AutoSaveReport();ShowCultureCenter();
                }).transform,new[]{p.Name,p.Age.ToString(),p.PrimaryPosition,TeamCulture.LeadershipLabel(p),
                    relation==null?"교류 전":TeamCulture.RelationLabel(relation.Affinity),
                    s.Roster.Culture.Mentors.Count(m=>m.Mentor==p)+"/2"},bounds);
            }
            if(rows.Count==0)TradeLabel(content,"현재 지정 가능한 베테랑이 없습니다.",23,_muted,.035f,.83f,.965f,.99f);
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.73f,.025f),new Vector2(.965f,.095f),Vector2.zero,Vector2.zero,ShowCultureCenter);
        }

        private void DrawRelationRows(Transform parent,TeammateRelationship[] rows,float top,Action back)
        {
            float[] bounds={0,.24f,.48f,.62f,.83f,1f};
            var content=CareerTable(parent,new[]{"선수","동료","친밀도","관계","최근 중재"},bounds,rows.Length,top);
            for(int i=0;i<rows.Length;i++)
            {
                var r=rows[i];
                LeagueColumns(LeagueRow(content,i,r.Affinity<25f,()=>ShowRelationDetail(r,RememberModalScroll(back))).transform,
                    new[]{r.A.Name,r.B.Name,r.Affinity.ToString("0"),TeamCulture.RelationLabel(r.Affinity),
                    r.LastMediation==default?"-":r.LastMediation.ToString("MM.dd")},bounds);
            }
            if(rows.Length==0)TradeLabel(content,"아직 확인된 관계가 없습니다.",23,_muted,.035f,.83f,.965f,.99f);
        }

        private void ShowPlayerRelationships(PlayerData player,Action back)
        {
            var club=_session.League.Clubs.FirstOrDefault(c=>RosterManagement.Players(c.Roster).Contains(player));
            var dialog=RosterDialog("PlayerRelationships",.12f,.06f);
            TradeLabel(dialog.transform,DisplayPlayerName(player)+" · 인간관계",34,_white,.035f,.91f,.965f,.985f,true);
            var pair=club==null?null:TeamCulture.Mentoring(club.Roster,player);
            var rows=club?.Roster.Culture?.Relationships.Where(r=>r.Other(player)!=null).OrderByDescending(r=>r.Affinity).ToArray()??Array.Empty<TeammateRelationship>();
            TradeLabel(dialog.transform,"멘토: "+(pair?.Mentor.Name??"미지정")+" · 리더십: "+TeamCulture.LeadershipLabel(player),21,_muted,.035f,.825f,.965f,.905f);
            DrawRelationRows(dialog.transform,rows,.81f,()=>ShowPlayerRelationships(player,back));
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.73f,.025f),new Vector2(.965f,.095f),Vector2.zero,Vector2.zero,back);
        }

        private void ShowRelationDetail(TeammateRelationship relation,Action back)
        {
            var s=_session;var date=s.Calendar.CurrentDate;
            var dialog=RosterDialog("RelationshipDetail",.22f,.19f);
            TradeLabel(dialog.transform,relation.A.Name+" · "+relation.B.Name,33,_white,.045f,.83f,.955f,.97f,true);
            TradeLabel(dialog.transform,"친밀도 "+relation.Affinity.ToString("0.0")+" / 100 · "+TeamCulture.RelationLabel(relation.Affinity),28,_white,.045f,.63f,.955f,.80f);
            TradeLabel(dialog.transform,"경쟁 포지션, 성격, 사기, 같은 훈련 그룹, 멘토링에 따라 관계가 달라집니다.",21,_muted,.045f,.43f,.955f,.62f);
            string error=TeamCulture.MediationProblem(s,relation,date);
            TradeLabel(dialog.transform,error??"감독 중재는 개별 면담 기회 1회를 사용하며 동일 관계는 45일마다 가능합니다.",20,_muted,.045f,.24f,.955f,.42f);
            RuntimeUI.Button(dialog.transform,"감독과 관계 중재",s.ClubColor,_white,new Vector2(.045f,.055f),new Vector2(.55f,.22f),Vector2.zero,Vector2.zero,()=>
            {
                _cultureNotice=TeamCulture.Mediate(s,relation,date)??"관계 중재 완료";AutoSaveReport();ShowRelationDetail(relation,back);
            }).interactable=error==null;
            RuntimeUI.Button(dialog.transform,"돌아가기",_panel2,_white,new Vector2(.65f,.055f),new Vector2(.955f,.22f),Vector2.zero,Vector2.zero,back);
        }

        private void ShowClubhousePlayer(PlayerData player, string notice = "", Action returnToList = null)
        {
            var s = _session; var date = s.Calendar.CurrentDate;
            s.Clubhouse.CaptureRosters(s, date);
            var m = ClubhouseData.Profile(player);
            var dialog = RosterDialog("PlayerPsychology", .13f, .055f);
            TradeLabel(dialog.transform, DisplayPlayerName(player) + " · " + player.PrimaryPosition + " · 심리 및 면담", 36, _white, .035f, .91f, .96f, .985f, true);
            TradeLabel(dialog.transform, ClubhouseData.RoleLabel(m.Role) + "   /   " + (s.Roster.FirstTeam.Contains(player) ? "1군 소속" : s.Roster.SecondTeam.Contains(player) ? "2군 소속" : "미소속"),
                23, _muted, .035f, .85f, .965f, .91f);
            AddMetricCard(dialog.transform, "성격", ClubhouseData.PersonalityLabel(player), "스카우트 관찰 성향", .035f, .70f, .255f, .83f);
            AddMetricCard(dialog.transform, "사기", ClubhouseData.MoraleLabel(m.Morale), "경기·훈련 컨디션", .27f, .70f, .49f, .83f);
            AddMetricCard(dialog.transform, "감독 신뢰", ClubhouseData.TrustLabel(m.ManagerTrust), "기용·소통 관계", .505f, .70f, .725f, .83f);
            AddMetricCard(dialog.transform, "불만 상태", m.TradeRequest ? "이적 요청" : m.Unrest >= 62f ? "심각" : m.Unrest >= 35f ? "불만" : "안정",
                ClubhouseData.ConcernLabel(m), .74f, .70f, .965f, .83f);
            var report = RuntimeUI.Panel(dialog.transform, "PsychReport", _panel2, new Vector2(.035f, .47f), new Vector2(.965f, .685f), Vector2.zero, Vector2.zero);
            var thought=PlayerThoughts.ForOwned(s,player)?.Primary;
            DrawThoughtBadge(report.transform,thought,.03f,.69f,.97f,.96f);
            TradeLabel(report.transform,thought?.Reason??"관찰 정보 없음",20,_white,.03f,.43f,.97f,.68f);
            string usage="최근 정기 평가: 1군 "+m.LastFirstAppearances+"경기"+
                (player.IsPitcher&&player.PrimaryPosition=="SP"?" (선발 "+m.LastFirstStarts+")":"")+
                " / 건강한 1군 경기 "+m.LastFirstGames+" · 2군 "+m.LastFarmAppearances+"경기";
            TradeLabel(report.transform,usage,19,_muted,.03f,.22f,.97f,.43f);
            TradeLabel(report.transform,m.LastReport+" · 최근 면담 "+
                (m.LastConversation==default?"-":m.LastConversation.ToString("yyyy.MM.dd")),18,_muted,.03f,.02f,.97f,.22f);

            string[] names = { "격려", "출전 역할 면담", "육성 계획 공유", "감독과 중재" };
            string[] details = { "사기 회복", "기대 역할 조율", "성장 방향 논의", "감독 신뢰 회복" };
            for (int i = 0; i < names.Length; i++)
            {
                var action = (ClubhouseTalk)i; float x = .035f + .235f * i;
                var b = RuntimeUI.Button(dialog.transform, names[i], s.ClubColor, _white,
                    new Vector2(x, .32f), new Vector2(x + .22f, .42f), Vector2.zero, Vector2.zero, () =>
                    {
                        string error = s.Clubhouse.Talk(s, player, date, action, out string result);
                        ShowClubhousePlayer(player, error ?? result, returnToList);
                    });
                b.interactable = s.Clubhouse.TalkProblem(s, player, date, action) == null;
                TradeLabel(dialog.transform, details[i], 20, _muted, x, .265f, x + .22f, .32f);
            }
            string problem = s.Clubhouse.TalkProblem(s, player, date, ClubhouseTalk.Encourage);
            TradeLabel(dialog.transform, notice.Length > 0 ? notice : problem ?? "월 4회 · 동일 선수 30일 재면담 제한. 기용 약속이 아닌 대화와 관계 개선입니다.",
                21, _muted, .035f, .105f, .965f, .25f);
            RuntimeUI.Button(dialog.transform, returnToList == null ? "선수단 분위기" : "목록으로", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.28f, .095f),
                Vector2.zero, Vector2.zero, returnToList ?? (Action)ShowClubhouseCenter);
            RuntimeUI.Button(dialog.transform, "인간관계", _panel2, _white, new Vector2(.30f,.025f),new Vector2(.53f,.095f), Vector2.zero,Vector2.zero,
                ()=>ShowPlayerRelationships(player,()=>ShowClubhousePlayer(player,returnToList:returnToList)));
            RuntimeUI.Button(dialog.transform, "선수 정보", _panel2, _white, new Vector2(.55f, .025f), new Vector2(.75f, .095f),
                Vector2.zero, Vector2.zero, () => ShowPlayerDetail(player, returnToList));
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.77f, .025f), new Vector2(.965f, .095f),
                Vector2.zero, Vector2.zero, returnToList ?? (Action)CloseModal);
        }
    }
}
