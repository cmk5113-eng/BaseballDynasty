using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum ThoughtMood { Positive, Neutral, Concern, Urgent }

    // Read-only interpretation of existing simulation state, not another set of
    // psychological variables. A panel refresh cannot change a player or roll RNG.
    public sealed class PlayerThought
    {
        public readonly ThoughtMood Mood;
        public readonly int Priority;
        public readonly string Topic, Text, Reason;
        public PlayerThought(ThoughtMood mood,int priority,string topic,string text,string reason)
        { Mood=mood;Priority=priority;Topic=topic;Text=text;Reason=reason; }
    }

    public sealed class PlayerThoughtSnapshot
    {
        public readonly IReadOnlyList<PlayerThought> Items;
        public PlayerThought Primary => Items[0];
        public PlayerThoughtSnapshot(IEnumerable<PlayerThought> items)
        {
            Items=items.OrderByDescending(x=>x.Priority).ThenByDescending(x=>x.Mood)
                .ThenBy(x=>x.Topic,StringComparer.Ordinal).Take(5).ToArray();
        }
        public string Summary => string.Join("\n\n",Items.Select(x=>
            "["+PlayerThoughts.MoodLabel(x.Mood)+" · "+x.Topic+"] "+x.Text+"\n"+x.Reason));
    }

    public static class PlayerThoughts
    {
        public static string MoodLabel(ThoughtMood mood) => mood switch
        {
            ThoughtMood.Urgent=>"심각",ThoughtMood.Concern=>"주의",ThoughtMood.Positive=>"긍정",_=>"안정"
        };
        private sealed class Form
        {
            public int Games, Wins, Losses, RecentWins, RecentLosses;
            public float WinPct;
            public DateTime? Next;
            public bool PlayoffNext, Champion;
            public string Record => Wins+"승 "+Losses+"패";
            public string Recent => "최근 경기 "+RecentWins+"승 "+RecentLosses+"패";
        }

        private sealed class Context
        {
            public GameSession Session;
            public DateTime Date;
            public HashSet<PlayerData> Own;
            public HashSet<PlayerData> First;
            public Form Major, Farm;
            public readonly Dictionary<PlayerData,TeammateRelationship> Conflict=new();
            public readonly Dictionary<PlayerData,TeammateRelationship> Friend=new();
            public readonly Dictionary<PlayerData,MentorPair> Mentors=new();
            public readonly Dictionary<PlayerData,LegendSuccessionRecord> Legacies=new();
        }

        private static Form TeamForm(LeagueSeason season,DateTime date)
        {
            var f=new Form();
            if(season==null||season.Year!=date.Year)return f;
            var standing=season.Standings.FirstOrDefault(x=>x.Club.Id==0);
            if(standing!=null)
            {
                f.Games=standing.Games;f.Wins=standing.Wins;f.Losses=standing.Losses;f.WinPct=standing.WinPct;
            }
            // Compute once per rendered roster, never per player or simulated game.
            IEnumerable<BallGame> games=season.Schedule;
            var playoff=season.Postseason;
            if(playoff!=null)
            {
                games=games.Concat(playoff.Tiebreakers).Concat(playoff.Series.SelectMany(x=>x.Games));
                f.Champion=playoff.Complete&&playoff.Champion?.Id==0;
            }
            var recent=games.Where(g=>g.Played&&g.Date<=date&&g.Involves(0)&&!g.Forfeit)
                .OrderByDescending(g=>g.Date).Take(5);
            foreach(var game in recent)
            {
                int result=game.ResultFor(0);
                if(result>0)f.RecentWins++;else if(result<0)f.RecentLosses++;
            }
            f.Next=season.Schedule.Where(g=>!g.Played&&g.Date>=date&&g.Involves(0)).Select(g=>(DateTime?)g.Date).Min();
            var nextPlayoff=playoff!=null&&!playoff.Complete?playoff.Current?.NextGame:null;
            if(nextPlayoff!=null&&!nextPlayoff.Played&&nextPlayoff.Involves(0)&&nextPlayoff.Date>=date)
            {
                f.Next=nextPlayoff.Date;f.PlayoffNext=true;
            }
            return f;
        }

        private static Context Build(GameSession s)
        {
            var date=s.Calendar.CurrentDate;
            var c=new Context{Session=s,Date=date,Own=new HashSet<PlayerData>(RosterManagement.Players(s.Roster)),
                First=new HashSet<PlayerData>(s.Roster.FirstTeam),Major=TeamForm(s.League.Current,date),
                Farm=TeamForm(s.League.Futures.ForYear(date.Year),date)};
            var roster=s.Roster.Culture;
            bool Here(PlayerData p)=>p!=null&&c.Own.Contains(p)&&TeamCulture.Member(p,date)&&!MilitaryRules.IsServing(p,date);
            void Link(PlayerData p,TeammateRelationship r)
            {
                if(r.Affinity<25f&&(!c.Conflict.TryGetValue(p,out var worst)||r.Affinity<worst.Affinity))
                    c.Conflict[p]=r;
                if(r.Affinity>=65f&&(!c.Friend.TryGetValue(p,out var best)||r.Affinity>best.Affinity))
                    c.Friend[p]=r;
            }
            if(roster!=null)
            {
                foreach(var r in roster.Relationships)
                {
                    if(!Here(r.A)||!Here(r.B))continue;
                    Link(r.A,r);Link(r.B,r);
                }
                foreach(var m in roster.Mentors)
                    if(Here(m.Mentor)&&Here(m.Pupil))c.Mentors[m.Pupil]=m;
            }
            var records=s.Career.Successions?.Records;
            if(records!=null)
            {
                // The short-lived reaction is based on an actual recorded designation.
                for(int i=records.Count-1;i>=0;i--)
                {
                    var r=records[i];
                    if(r.ClubId!=0||!Here(r.Successor)||r.Date>date||(date-r.Date).TotalDays>75)continue;
                    if(!c.Legacies.ContainsKey(r.Successor))c.Legacies[r.Successor]=r;
                }
            }
            return c;
        }

        // Only the user's roster is entitled to private thoughts; unsigned draft
        // prospects, rivals, departed and retired players receive no inner report.
        public static Dictionary<PlayerData,PlayerThoughtSnapshot> ForRoster(GameSession s,IEnumerable<PlayerData> players)
        {
            var c=Build(s);
            return players.Where(p=>p!=null&&!p.Retired&&c.Own.Contains(p)).Distinct()
                .ToDictionary(p=>p,p=>Evaluate(c,p));
        }
        public static PlayerThoughtSnapshot ForOwned(GameSession s,PlayerData p)
        {
            if(p==null||p.Retired||!s.RosterManagement.Owns(p))return null;
            var c=Build(s);return Evaluate(c,p);
        }

        private static PlayerThoughtSnapshot Evaluate(Context c,PlayerData p)
        {
            var date=c.Date;
            var s=c.Session;
            var m=ClubhouseData.ReadProfile(p);
            bool first=c.First.Contains(p);
            // During an immediate transfer, the old club's frustrations/expectations
            // must not be interpreted as feelings about the new employer.
            bool settled=m.ClubId==0;
            var form=first?c.Major:c.Farm;
            var items=new List<PlayerThought>();
            void Add(ThoughtMood mood,int priority,string topic,string text,string why)
            {
                if(items.Any(x=>x.Topic==topic))return;
                items.Add(new PlayerThought(mood,priority,topic,text,why));
            }
            if(settled&&m.TradeRequest)
                Add(ThoughtMood.Urgent,100,"이적","다른 구단에서 뛰고 싶어 함",
                    "실제 이적 요청 상태 · "+ClubhouseData.ConcernLabel(m));
            if(PlayerLifeEvents.IsSuspended(p,date))
                Add(ThoughtMood.Urgent,98,"징계","징계 종료를 기다리고 있음",PlayerLifeEvents.DisciplineStatus(p,date));
            bool serving=MilitaryRules.IsServing(p,date);
            if(serving)
                Add(ThoughtMood.Neutral,96,"병역","군 복무를 마치고 복귀하고 싶어 함",MilitaryRules.Label(p));
            else if(p.MilitaryState==MilitaryDuty.Notice)
                Add(ThoughtMood.Concern,85,"병역","입영 시기를 고민하고 있음",MilitaryRules.Label(p));

            if(p.DraftEntrySeason>date.Year)
            {
                Add(ThoughtMood.Positive,90,"입단","프로 첫 시즌을 기대하고 있음",p.DraftEntrySeason+"년 입단 예정 · 아직 출전 평가 대상이 아님");
                return new PlayerThoughtSnapshot(items);
            }
            if(p.RenewalPendingSeason>0)
                Add(ThoughtMood.Concern,89,"계약","재계약 협의가 신경 쓰임","재계약 대기 · "+p.RenewalPendingSeason+"시즌");
            else if(p.ContractYears<=0)
                Add(ThoughtMood.Concern,88,"계약","새 계약을 기다리고 있음","유효한 선수 계약 없음");
            else if(p.PostingNegotiation)
                Add(ThoughtMood.Neutral,73,"해외","해외 구단과의 협상에 집중하고 있음","포스팅 협상 진행 중");
            else if(p.ContractYears==1&&date.Month>=10&&date.Month<=12)
                Add(ThoughtMood.Neutral,46,"계약","다음 시즌 계약을 생각하고 있음","계약 "+p.ContractYears+"년 남음");

            var injury=s.Injuries.Active(p,date);
            if(injury!=null)
            {
                bool stillRehab=injury.NeedsRehab(date);
                Add(injury.Severity==InjurySeverity.Major?ThoughtMood.Concern:ThoughtMood.Neutral,
                    injury.Severity==InjurySeverity.Major?91:82,"몸 상태",
                    stillRehab?(injury.Progress>=.75f?"부상 복귀를 준비하고 있음":"재활에 집중하고 있음"):"경기 등록을 기다리고 있음",
                    (injury.Diagnosis??"부상")+" · 재활 "+(injury.Progress*100f).ToString("0")+"% · 복귀 예상 "+injury.ExpectedReturn.ToString("yyyy.MM.dd"));
            }
            else if(p.TrainingFatigue>=75f&&!serving&&p.ContractYears>0)
                Add(ThoughtMood.Concern,70,"몸 상태","피로가 쌓여 휴식이 필요함","현재 선수 컨디션: "+RosterManagement.ConditionLabel(p));

            if(!serving&&injury==null&&!PlayerLifeEvents.IsSuspended(p,date)&&p.ContractYears>0)
            {
                if (date.Month >= 3 && date.Month <= 10)
                {
                    float temporaryForm = PlayerForm.Modifier(p, date);
                    if (temporaryForm <= -2.5f)
                        Add(ThoughtMood.Concern,temporaryForm <= -6f ? 78 : 64,"경기 감각","최근 경기 감각이 좋지 않아 반등을 기대함",PlayerForm.Label(temporaryForm)+" · 일시적인 기량 변화");
                    else if (temporaryForm >= 2f)
                        Add(ThoughtMood.Positive,55,"경기 감각","최근 경기 감각에 자신감이 있음",PlayerForm.Label(temporaryForm));
                }
                var support=s.RosterManagement.Development.Support;
                if(support.HasTraining(p,date))Add(ThoughtMood.Positive,51,"특별 훈련","구단의 맞춤 훈련 지원을 기대하고 있음",support.Status(p,date,SupportService.Training));
                if(support.HasCamp(p,date))Add(ThoughtMood.Positive,53,"전지훈련","전지훈련에 집중하고 있음","예약한 전지훈련 기간");
            }

            if(!settled)
                Add(ThoughtMood.Neutral,74,"적응","새 구단에 적응하고 있음","현재 소속과 마지막 심리 평가 구단이 다름");
            else
            {
                if(m.Unrest>=35f)
                {
                    string reason=string.IsNullOrWhiteSpace(m.Concern)?"누적 불만":m.Concern;
                    string text=reason.Contains("약속")?"계약 당시 약속에 불만이 있음":
                        reason.Contains("재계약")||reason.Contains("보상")?"계약 또는 보상에 불만이 있음":
                        reason.Contains("출전")||reason.Contains("육성")||reason.Contains("기용")?"출전 기회와 역할에 불만이 있음":
                        reason.Contains("감독")?"감독과의 관계가 불편함":
                        reason.Contains("야망")?"개인 목표가 이루어지지 않아 아쉬워함":"구단 생활에 불만이 쌓여 있음";
                    Add(m.Unrest>=62f?ThoughtMood.Urgent:ThoughtMood.Concern,m.Unrest>=62f?95:81,
                        "불만",text,"정기 평가: "+reason+" · "+ClubhouseData.ConcernLabel(m));
                }
                if(m.Morale<47f)
                    Add(m.Morale<32f?ThoughtMood.Urgent:ThoughtMood.Concern,m.Morale<32f?92:68,
                        "사기",m.Morale<32f?"의욕이 크게 떨어져 있음":"기운이 떨어져 있음","선수 사기 "+ClubhouseData.MoraleLabel(m.Morale));
                if(m.ManagerTrust<43f)
                    Add(m.ManagerTrust<28f?ThoughtMood.Urgent:ThoughtMood.Concern,m.ManagerTrust<28f?90:76,
                        "감독","감독과의 관계 개선을 원함","감독 신뢰 "+ClubhouseData.TrustLabel(m.ManagerTrust));

                // Use the same expected-role thresholds and healthy-game denominator
                // as the simulation, falling back only to a recent real evaluation.
                if(injury==null&&!serving&&!PlayerLifeEvents.IsSuspended(p,date)&&p.ContractYears>0&&
                    m.ExpectationSeason==date.Year&&InjuryData.RegularSeason(date))
                {
                    float role=ClubhouseData.AssessUsage(p,m,first,false,out bool sample);
                    bool last=false;
                    if(!sample&&m.LastFirstTeam==first&&s.Clubhouse.Cursor!=default&&date>=s.Clubhouse.Cursor&&
                        (date-s.Clubhouse.Cursor).TotalDays<=40&&s.Clubhouse.Cursor.Year==date.Year)
                    { role=ClubhouseData.AssessUsage(p,m,first,true,out sample);last=sample; }
                    if(sample)
                    {
                        string evidence=(last?"최근 정기 평가":"현재 평가 구간")+" · "+ClubhouseData.RoleLabel(m.Role);
                        if(role<-.25f)Add(ThoughtMood.Concern,78,"출전",m.Role==RoleExpectation.Development?
                            "성장할 경기 기회를 더 원함":"더 많은 출전 기회를 원함",evidence+" 대비 출전 부족");
                        else if(role>=-.05f&&m.Morale>=47f)Add(ThoughtMood.Positive,55,"출전",
                            "현재 출전 기회에 만족함",evidence+" 충족");
                    }
                }
                if(c.Conflict.TryGetValue(p,out var conflict))
                    Add(ThoughtMood.Concern,72,"동료",conflict.Other(p).Name+"과의 관계가 불편함",
                        "기록된 동료 관계: "+TeamCulture.RelationLabel(conflict.Affinity));
                else if(c.Friend.TryGetValue(p,out var friend)&&m.Morale>=47f)
                    Add(ThoughtMood.Positive,40,"동료",friend.Other(p).Name+"에게 의지하고 있음",
                        "기록된 동료 관계: "+TeamCulture.RelationLabel(friend.Affinity));
                if(c.Mentors.TryGetValue(p,out var mentor)&&m.Morale>=47f)
                    Add(ThoughtMood.Positive,50,"성장",mentor.Mentor.Name+"에게 배우는 중임",
                        "실제 멘토링 "+mentor.Months+"개월");
                if(c.Legacies.TryGetValue(p,out var legacy))
                {
                    bool pressure=m.Personality==PlayerPersonality.Sensitive||m.Personality==PlayerPersonality.Perfectionist;
                    Add(pressure?ThoughtMood.Neutral:ThoughtMood.Positive,pressure?59:58,"후계자",
                        pressure?"레전드 후계자라는 기대를 의식하고 있음":"후계자로서 의욕을 다지고 있음",
                        legacy.Legend.Name+"이 "+legacy.Date.ToString("yyyy.MM.dd")+" 후계자로 지목");
                }
            }

            if(p.Ambition!=null)
            {
                var ambition=p.Ambition;
                string goal=ContractRules.AmbitionLabel(p);
                string evidence="개인 야망: "+goal+" · "+ContractRules.AmbitionStatus(p);
                if(!string.IsNullOrEmpty(ambition.LastReport))evidence+=" · "+ambition.LastReport;
                if(ambition.Achieved)
                    Add(ThoughtMood.Positive,53,"목표",goal+" 목표를 달성함",evidence);
                else if(ambition.Satisfaction<45f)
                    Add(ThoughtMood.Concern,66,"목표",goal+" 목표가 아직 멀다고 느낌",evidence);
                else
                    Add(ThoughtMood.Neutral,m.Personality==PlayerPersonality.Ambitious?42:32,"목표",goal+" 목표를 향해 노력하고 있음",evidence);
            }

            // Match expectations reflect real form and fixture context, with
            // varied focus according to personality, not fabricated predictions.
            if(!serving&&p.ContractYears>0&&injury==null&&!PlayerLifeEvents.IsSuspended(p,date)&&settled)
            {
                bool competitive=m.Personality==PlayerPersonality.Competitive||m.Personality==PlayerPersonality.Ambitious;
                if(first&&form.Champion&&m.Morale>=47f)
                    Add(ThoughtMood.Positive,67,"팀 성적","한국시리즈 우승을 기뻐하고 있음","실제 한국시리즈 우승 · "+date.Year+"시즌");
                else if(form.PlayoffNext&&form.Next.HasValue&&(form.Next.Value-date).TotalDays<=7&&m.Morale>=47f)
                    Add(ThoughtMood.Positive,competitive?65:54,"경기","포스트시즌 경기를 기대하고 있음","다음 포스트시즌 경기 "+form.Next.Value.ToString("yyyy.MM.dd"));
                else if(form.RecentLosses>=4&&(competitive||m.Personality==PlayerPersonality.Perfectionist||m.Personality==PlayerPersonality.Sensitive))
                    Add(ThoughtMood.Concern,64,"팀 성적","팀이 반등하기를 바라고 있음",form.Recent+" · "+form.Record);
                else if(form.RecentWins>=4&&m.Morale>=62f)
                    Add(ThoughtMood.Positive,competitive?63:49,"팀 성적","팀의 상승세에 자신감을 느낌",form.Recent+" · "+form.Record);
                else if(first&&c.Major.Games>=25&&c.Major.WinPct>=.58f&&(competitive||p.Ambition?.Kind==PlayerAmbitionKind.Championship)&&m.Morale>=62f)
                    Add(ThoughtMood.Positive,competitive?57:48,"팀 성적","팀이 우승 경쟁을 할 수 있다고 생각함","정규시즌 "+c.Major.Record+" · 승률 "+c.Major.WinPct.ToString("0.000"));
                else if(form.Next.HasValue&&(form.Next.Value-date).TotalDays<=7&&m.Unrest<35f&&m.Morale>=62f)
                    Add(ThoughtMood.Positive,competitive?56:37,"경기","다가오는 경기를 기대하고 있음","다음 경기 "+form.Next.Value.ToString("yyyy.MM.dd"));
            }
            if(settled&&m.Morale>=78f)
                Add(ThoughtMood.Positive,52,"사기","자신감과 의욕이 넘침","선수 사기 "+ClubhouseData.MoraleLabel(m.Morale));
            if(settled&&m.ManagerTrust>=78f)
                Add(ThoughtMood.Positive,43,"감독","감독을 신뢰하고 있음","감독 신뢰 "+ClubhouseData.TrustLabel(m.ManagerTrust));
            if(settled&&m.LastConversation!=default&&date>=m.LastConversation&&(date-m.LastConversation).TotalDays<=14)
                Add(ThoughtMood.Neutral,31,"면담","최근 프런트와 대화했음","최근 면담 "+m.LastConversation.ToString("yyyy.MM.dd"));

            // The neutral fallback ensures meaningful variety without rolling a
            // new random quote whenever the UI is reopened.
            string normal=m.Personality switch
            {
                PlayerPersonality.Professional=>"차분하게 자신의 역할에 집중하고 있음",
                PlayerPersonality.Diligent=>"꾸준한 훈련에 집중하고 있음",
                PlayerPersonality.Perfectionist=>"경기 준비를 꼼꼼하게 하고 있음",
                PlayerPersonality.TeamOriented=>"팀에 도움이 되고 싶어 함",
                PlayerPersonality.Loyal=>"구단에서 맡은 역할을 해내고 싶어 함",
                PlayerPersonality.Competitive=>"좋은 경기 결과를 바라고 있음",
                PlayerPersonality.Ambitious=>"더 나은 성과를 목표로 하고 있음",
                PlayerPersonality.Sociable=>"동료들과 잘 지내고 싶어 함",
                PlayerPersonality.Sensitive=>"안정적으로 경기 준비를 하려 함",
                PlayerPersonality.Impulsive=>"좋은 흐름을 만들어 가고 싶어 함",
                _=>"균형 잡힌 기대를 가지고 있음"
            };
            Add(ThoughtMood.Neutral,35,"일상",normal,settled?"현재 사기 "+ClubhouseData.MoraleLabel(m.Morale):"소속 적응 중");
            return new PlayerThoughtSnapshot(items);
        }
    }
}
