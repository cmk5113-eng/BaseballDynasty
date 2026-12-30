using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // Player-owned persistent data. A transfer or retirement does not erase the player's story.
    public enum PlayerLifeEventKind
    {
        Personality, Relationship, Development, Popularity, SpecialSkill, Donation,
        Doping, MatchFixing, Drugs, Gambling, DrunkDriving
    }

    public sealed class PlayerLifeEvent
    {
        public DateTime Date, SuspensionEnd;
        public int ClubId, ArticleId;
        public PlayerLifeEventKind Kind;
        public string Key, Title, Detail;
        public float ReputationChange, DonationEok;
    }

    public sealed class PlayerLifeData
    {
        public int Ethics, SelfControl, Generosity;
        public float Reputation = 50f, TotalDonatedEok;
        public DateTime LastEvent, LastDiscipline, SuspensionStart, SuspensionEnd;
        public readonly List<PlayerLifeEvent> History = new();
        // Once-only milestones survive the bounded recent history.
        public bool DebutStory, LatePickStory, FanClubStory;
    }

    public static class PlayerLifeEvents
    {
        public const string NewsPrefix = "선수 이벤트 · ";
        public const string DisciplinePrefix = "선수 징계 · ";
        public const string DonationPrefix = "사회공헌 · ";
        private const int HistoryLimit = 24, CooldownDays = 90;
        private static float Clip(float v) => Math.Max(0f,Math.Min(100f,v));
        private static int Trait(float v) => Math.Max(10,Math.Min(95,(int)Math.Round(v)));
        private static string Identity(PlayerData p) => (p.Name ?? "")+"|"+(p.Nationality ?? "")+"|"+
            p.DraftEntrySeason+"|"+p.DraftOverall+"|"+p.Growth+"|"+p.Clutch;

        private static PlayerLifeData Initial(PlayerData p)
        {
            // Independent of match RNG; a profile preview never consumes a simulation roll.
            var rng=new GameRandom(GameRandom.StableHash(Identity(p)+"|life-traits"));
            return new PlayerLifeData {
                Ethics=Trait(35f+p.Professionalism*.35f+rng.Next(-24,25)),
                SelfControl=Trait(30f+p.Consistency*.25f+p.Professionalism*.2f+rng.Next(-25,26)),
                Generosity=Trait(20f+p.Teamwork*.45f+rng.Next(-29,30))
            };
        }
        public static PlayerLifeData Ensure(PlayerData p) => p.Life ??= Initial(p);
        public static float Reputation(PlayerData p) => p?.Life?.Reputation ?? 50f;
        public static string ReputationLabel(float v) => v>=80?"매우 존경받음":v>=65?"좋은 평판":
            v>=40?"보통":v>=25?"논란":"평판 악화";
        public static string ReputationDisplay(PlayerData p) => Reputation(p).ToString("0.0")+" / 100 · "+ReputationLabel(Reputation(p));

        // Expanded enum values are appended, not renumbered. Existing personalities
        // can be refined into a subtype during legacy migration; mood values are untouched.
        public static PlayerPersonality ExpandPersonality(PlayerData p, PlayerPersonality original)
        {
            uint roll=(uint)GameRandom.StableHash(Identity(p)+"|temperament")%100u;
            switch(original)
            {
                case PlayerPersonality.Professional: return roll<35?PlayerPersonality.Diligent:original;
                case PlayerPersonality.TeamOriented: return roll<25?PlayerPersonality.Loyal:roll<50?PlayerPersonality.Sociable:original;
                case PlayerPersonality.Competitive: case PlayerPersonality.Ambitious: return roll<28?PlayerPersonality.Perfectionist:original;
                case PlayerPersonality.Sensitive: return roll<38?PlayerPersonality.Impulsive:original;
                case PlayerPersonality.Calm: return roll<12?PlayerPersonality.Loyal:roll<24?PlayerPersonality.Sociable:roll<33?PlayerPersonality.Impulsive:original;
                default: return original;
            }
        }

        // End is exclusive. Keep historical intervals so retrospective All-Star
        // selections remain correct even if another incident occurs years later.
        public static bool IsSuspended(PlayerData p, DateTime date)
        {
            var life=p?.Life;
            if(life==null) return false;
            if(date.Date>=life.SuspensionStart && date.Date<life.SuspensionEnd) return true;
            if(date.Date>=life.SuspensionStart || life.LastDiscipline==default) return false;
            return life.History.Any(e=>e.SuspensionEnd>e.Date && date.Date>=e.Date && date.Date<e.SuspensionEnd);
        }
        public static int SuspendedDays(PlayerData p, DateTime from, DateTime to)
        {
            var life=p?.Life;
            if(life==null || to<=from || life.LastDiscipline==default) return 0;
            int days=0;
            foreach(var e in life.History)
            {
                if(e.SuspensionEnd<=e.Date) continue;
                var low=from>e.Date?from:e.Date; var high=to<e.SuspensionEnd?to:e.SuspensionEnd;
                days+=Math.Max(0,(high.Date-low.Date).Days-MilitaryRules.ServiceDays(p,low,high));
            }
            return Math.Min(days,(to.Date-from.Date).Days);
        }
        public static string DisciplineStatus(PlayerData p, DateTime date) => IsSuspended(p,date)?
            "출장 정지 중 · "+p.Life.SuspensionEnd.ToString("yyyy.MM.dd")+"부터 복귀 가능":"현재 출장 정지 없음";

        public static string RecentHistory(PlayerData p, int count=8)
        {
            if(p?.Life==null || p.Life.History.Count==0) return "선수 이벤트 이력 없음";
            return (p.Life.TotalDonatedEok>0?"개인 기부 누적 "+p.Life.TotalDonatedEok.ToString("0.00")+"억원\n":"")+
                string.Join("\n",p.Life.History.AsEnumerable().Reverse().Take(count).Select(e=>
                e.Date.ToString("yyyy.MM.dd")+" · "+e.Title+
                (e.SuspensionEnd>e.Date?" (정지 종료 "+e.SuspensionEnd.ToString("yyyy.MM.dd")+")":"")+"\n"+e.Detail));
        }
        public static string HiddenTraits(PlayerData p)
        {
            var d=p.Life ?? Initial(p);
            return "윤리의식 "+d.Ethics+" · 자기통제력 "+d.SelfControl+" · 사회공헌성 "+d.Generosity;
        }

        private sealed class Candidate
        {
            public PlayerData Player, Other;
            public TeammateRelationship Pair;
            public PlayerLifeEventKind Kind;
            public string Key, Title, Detail;
            public float Morale, Trust, Unrest, Reputation, Popularity, Affinity, Donation;
        }

        private static bool Active(PlayerData p, DateTime date) => p!=null && !p.Retired &&
            p.ContractYears>0 && p.DraftEntrySeason<=date.Year && !MilitaryRules.IsServing(p,date) && !IsSuspended(p,date);
        private static bool Ready(PlayerData p, DateTime date) => Active(p,date) &&
            (p.Life==null || p.Life.LastEvent==default || (date-p.Life.LastEvent).TotalDays>=CooldownDays);
        private static bool Repeated(PlayerData p, string key, DateTime date) => p.Life!=null &&
            p.Life.History.Any(e=>e.Key==key && (date-e.Date).TotalDays<365);
        private static Candidate Story(PlayerData p, PlayerLifeEventKind kind, string key, string title,
            string detail, float morale=0, float trust=0, float unrest=0, float reputation=0, float popularity=0)
            => new Candidate {Player=p,Kind=kind,Key=key,Title=title,Detail=detail,Morale=morale,
                Trust=trust,Unrest=unrest,Reputation=reputation,Popularity=popularity};
        private static void Mood(PlayerData p,float morale,float trust,float unrest)
        {
            var m=ClubhouseData.Profile(p);
            m.Morale=Clip(m.Morale+morale); m.ManagerTrust=Clip(m.ManagerTrust+trust); m.Unrest=Clip(m.Unrest+unrest);
        }
        private static PlayerLifeEvent SaveStory(PlayerData p, int club, DateTime date, Candidate c, string detail,
            DateTime suspensionEnd=default)
        {
            var life=Ensure(p);
            float old=life.Reputation; life.Reputation=Clip(old+c.Reputation);
            life.LastEvent=date; life.TotalDonatedEok+=c.Donation;
            if(c.Key=="debut") life.DebutStory=true;
            if(c.Key=="late-pick") life.LatePickStory=true;
            if(c.Key=="fan-club") life.FanClubStory=true;
            var e=new PlayerLifeEvent {Date=date,ClubId=club,Kind=c.Kind,Key=c.Key,Title=c.Title,
                Detail=detail,ReputationChange=life.Reputation-old,DonationEok=c.Donation,SuspensionEnd=suspensionEnd};
            life.History.Add(e);
            // Keep all actual disciplinary intervals; ordinary stories are bounded by the recent limit.
            while(life.History.Count(x=>x.SuspensionEnd<=x.Date)>HistoryLimit)
                life.History.RemoveAt(life.History.FindIndex(x=>x.SuspensionEnd<=x.Date));
            return e;
        }

        private static Candidate Personality(PlayerData p, DateTime date)
        {
            var m=ClubhouseData.Profile(p);
            switch(m.Personality)
            {
                case PlayerPersonality.Professional:
                    return Story(p,PlayerLifeEventKind.Personality,"professional","프로의식으로 모범","훈련과 준비 과정에 충실한 모습이 선수단의 모범이 됐다.",3,1,-2,1);
                case PlayerPersonality.Diligent:
                    return Story(p,PlayerLifeEventKind.Personality,"diligent","꾸준한 자기관리","자발적으로 훈련 계획을 점검하며 컨디션 관리에 힘썼다.",4,1,-2,1);
                case PlayerPersonality.Competitive:
                    if(m.LastFirstAppearances==0 && m.Role==RoleExpectation.Depth) return null;
                    return Story(p,PlayerLifeEventKind.Personality,"competitive","승부욕이 만든 동기","다음 경기에서 더 나은 결과를 내겠다는 각오로 훈련에 임했다.",4,0,-1);
                case PlayerPersonality.TeamOriented:
                    return Story(p,PlayerLifeEventKind.Personality,"team-first","팀을 먼저 생각하는 선수","개인 성적보다 팀의 목표를 강조하며 동료들을 격려했다.",3,2,-2,1);
                case PlayerPersonality.Ambitious:
                    if(m.Unrest<30 && m.LastFirstAppearances>0) return null;
                    return Story(p,PlayerLifeEventKind.Personality,"ambition","더 많은 출전 기회에 대한 열망","감독에게 자신의 역할과 향후 발전 방향에 대해 면담을 요청했다.",-1,-1,4);
                case PlayerPersonality.Sensitive:
                    if(m.Morale>=58) return null;
                    return Story(p,PlayerLifeEventKind.Personality,"sensitive","심리적 부담 호소","최근 사기 저하로 코칭스태프와 심리적 부담에 대해 상담했다.",2,1,-2);
                case PlayerPersonality.Calm:
                    return Story(p,PlayerLifeEventKind.Personality,"calm","흔들리지 않는 태도","팀의 분위기에 휩쓸리지 않고 평정심을 유지했다.",2,1,-2);
                case PlayerPersonality.Loyal:
                    if(TeamCulture.Tenure(p,date)<2) return null;
                    return Story(p,PlayerLifeEventKind.Personality,"loyal","구단에 대한 애정","오랜 소속 구단과 팬에 대한 감사 인사를 전했다.",3,2,-4,2,1);
                case PlayerPersonality.Sociable:
                    return Story(p,PlayerLifeEventKind.Personality,"sociable","선수단 분위기 메이커","동료들과 소통하며 훈련장 분위기를 밝게 만들었다.",3,1,-2,1);
                case PlayerPersonality.Impulsive:
                    if(m.Unrest<30 || m.ManagerTrust>65) return null;
                    return Story(p,PlayerLifeEventKind.Personality,"impulsive","감독과 의견 충돌","역할에 대한 의견 차이로 감독과 관계가 다소 악화됐다.",-3,-4,5);
                case PlayerPersonality.Perfectionist:
                    if(m.Morale<58)
                        return Story(p,PlayerLifeEventKind.Personality,"perfection-pressure","자신에게 엄격한 선수","결과에 대한 부담을 느껴 코칭스태프가 심리 관리 필요성을 전했다.",-2,0,2);
                    return Story(p,PlayerLifeEventKind.Personality,"perfection","세밀한 경기 준비","개인 경기 영상을 복기하며 세부적인 개선점을 찾았다.",3,1,-1);
                default:return null;
            }
        }

        private static Candidate Relationship(LeagueClub club, List<PlayerData> ready, GameRandom rng, DateTime date)
        {
            var culture=club.Roster.Culture;
            if(culture==null) return null;
            var pool=new HashSet<PlayerData>(ready);
            var mentors=culture.Mentors.Where(m=>m.Months>=2 && pool.Contains(m.Mentor) && pool.Contains(m.Pupil) &&
                !Repeated(m.Pupil,"mentor-bond",date) && !Repeated(m.Mentor,"mentor-bond",date)).ToList();
            if(mentors.Count>0 && rng.Next(100)<45)
            {
                var m=mentors[rng.Next(mentors.Count)];
                var c=Story(m.Pupil,PlayerLifeEventKind.Relationship,"mentor-bond","선배와 후배의 사제 관계",
                    m.Mentor.Name+"의 "+m.Months+"개월 멘토링을 통해 "+m.Pupil.Name+"이 훈련에 자신감을 얻었다.",5,1,-3,1);
                c.Other=m.Mentor; c.Pair=TeamCulture.Relation(club.Roster,m.Mentor,m.Pupil); c.Affinity=3;
                return c;
            }
            var pairs=culture.Relationships.Where(r=>pool.Contains(r.A) && pool.Contains(r.B) &&
                (r.Affinity>=77 || r.Affinity<=25) && !Repeated(r.A,"teammate-bond",date) && !Repeated(r.B,"teammate-bond",date)).ToList();
            if(pairs.Count==0) return null;
            var pair=pairs[rng.Next(pairs.Count)]; bool good=pair.Affinity>=77;
            var candidate=Story(pair.A,PlayerLifeEventKind.Relationship,"teammate-bond",good?"두 선수의 신뢰":"동료 사이의 긴장",
                pair.A.Name+"과 "+pair.B.Name+(good?"이 함께 훈련하며 서로를 격려했다.":" 사이에 훈련과 역할을 둘러싼 의견 차이가 생겼다."),
                good?3:-3,0,good?-2:3);
            candidate.Other=pair.B;candidate.Pair=pair;candidate.Affinity=good?2:-2;
            return candidate;
        }

        private static bool Played(SeasonPlayerRecord r) => r!=null && (r.BattingGames>0 || r.PitchingGames>0);
        private static bool Good(PlayerData p,SeasonPlayerRecord r) => r!=null && (p.IsPitcher?
            r.Pitching.Outs>=90 && r.Pitching.ERA<=3.5f:r.Batting.PA>=100 && r.Batting.OPS>=.85f);
        private static Candidate Development(GameSession s, PlayerData p, DateTime month, DateTime date)
        {
            var season=s.League.Seasons.FirstOrDefault(x=>x.Year==month.Year);
            var record=season?.Record(p);
            if(p.Age<=27 && !(p.Life?.DebutStory??false) && Played(record) &&
                (p.IsPitcher?record.PitchingGames<=8:record.BattingGames<=15) &&
                !s.League.Seasons.Any(x=>x.Year<month.Year && Played(x.Record(p))))
                return Story(p,PlayerLifeEventKind.Development,"debut","첫 1군 무대의 기대",
                    month.Year+"년 처음 1군 무대에 오른 선수로, 현재 "+(p.IsPitcher?record.PitchingGames:record.BattingGames)+"경기를 경험했다.",5,2,-3,1,2);
            if(p.DraftRound>=6 && p.Age<=28 && !(p.Life?.LatePickStory??false) && Good(p,record))
                return Story(p,PlayerLifeEventKind.Development,"late-pick","하위 라운드 출신의 반전",
                    p.DraftRound+"라운드 지명 선수가 1군에서 좋은 성적으로 기대 이상의 활약을 보였다.",5,2,-4,2,3);
            if(p.MilitaryReturn>=month && p.MilitaryReturn<=date && !MilitaryRules.IsServing(p,date))
                return Story(p,PlayerLifeEventKind.Development,"military-return","군 복무 후 새로운 출발","군 복무를 마치고 다시 선수 생활에 집중하고 있다.",4,1,-2,1,1);
            var injury=s.Injuries?.LastAt(p,date);
            if(injury!=null && injury.ActualReturn.HasValue && injury.ActualReturn.Value>=month &&
                injury.ActualReturn.Value<=date && (injury.ActualReturn.Value-injury.Start).Days>=28)
                return Story(p,PlayerLifeEventKind.Development,"injury-return","긴 재활 끝의 재도전","장기간 부상에서 복귀해 훈련과 경기 출전을 준비하고 있다.",5,2,-3,1,2);
            if(p.Age<=25 && p.Growth>=75 && record!=null && (p.IsPitcher?
                record.Pitching.Outs>=45 && record.Pitching.ERA>=6:record.Batting.PA>=70 && record.Batting.OPS<.6))
                return Story(p,PlayerLifeEventKind.Development,"prospect-slump","유망주의 성장통","기대에 비해 낮은 이번 시즌 1군 성적을 두고 육성 과정의 어려움을 겪고 있다.",-2,0,2);
            return null;
        }

        private static Candidate PopularityStory(PlayerData p)
        {
            float fame=PlayerPopularity.Score(p);
            if(fame>=65 && ClubhouseData.Profile(p).Morale<55)
                return Story(p,PlayerLifeEventKind.Popularity,"fan-support","팬들의 응원 물결","팬들이 최근 침체된 선수에게 응원 메시지를 전했다.",5,0,-3,1,2);
            if(fame>=50 && !(p.Life?.FanClubStory??false))
                return Story(p,PlayerLifeEventKind.Popularity,"fan-club","개인 팬클럽 결성","높아진 인지도와 함께 팬들이 자발적인 응원 모임을 만들었다.",4,0,-2,1,3);
            if(fame>=70)
                return Story(p,PlayerLifeEventKind.Popularity,"fan-meet","인기 선수의 팬 교류","팬들과의 만남에서 감사 인사를 전하고 교류를 이어갔다.",3,0,-1,2,2);
            return null;
        }

        private static Candidate Skill(LeagueClub club, PlayerData p, DateTime date)
        {
            if(PlayerSkillRules.Has(p,PlayerSpecialSkill.Mentor) && club.Roster.Culture?.Mentors.Any(m=>m.Mentor==p && m.Months>=2)==true)
                return Story(p,PlayerLifeEventKind.SpecialSkill,"skill-mentor","멘토의 영향력","멘토 특성을 가진 베테랑이 후배들에게 훈련 노하우를 공유했다.",3,1,-2,2);
            if(PlayerSkillRules.Has(p,PlayerSpecialSkill.FranchiseStar) && TeamCulture.FranchiseLevel(p,date)>0)
                return Story(p,PlayerLifeEventKind.SpecialSkill,"skill-franchise","프랜차이즈 스타에 대한 애정","오랜 기간 구단을 지켜온 선수에게 팬들이 응원을 보냈다.",3,1,-2,2,2);
            if(PlayerPopularity.Score(p)>=65 && (PlayerSkillRules.Has(p,PlayerSpecialSkill.Superstar)||PlayerSkillRules.Has(p,PlayerSpecialSkill.BoxOfficeStar)))
                return Story(p,PlayerLifeEventKind.SpecialSkill,"skill-star","스타 선수의 대외 활동","높은 인지도와 스타성을 바탕으로 야구 홍보 활동에 참여했다.",2,0,-1,1,2);
            if(PlayerSkillRules.Has(p,PlayerSpecialSkill.IronMan) && p.TrainingFatigue<45)
                return Story(p,PlayerLifeEventKind.SpecialSkill,"skill-iron","꾸준한 컨디션 관리","금강불괴 특성을 가진 선수가 안정적인 몸 관리로 훈련을 이어가고 있다.",3,1,-1,1);
            if(PlayerSkillRules.Has(p,PlayerSpecialSkill.BigGamePlayer) && date.Month>=10 && date.Month<=11)
                return Story(p,PlayerLifeEventKind.SpecialSkill,"skill-big-game","큰 경기를 준비하는 자세","큰경기 체질을 가진 선수의 집중력과 준비 태도가 주목받았다.",3,1,-1);
            return null;
        }

        private static Candidate Donation(PlayerData p)
        {
            var traits=p.Life??Initial(p);
            if(traits.Generosity<65 || p.SalaryEok<.3f) return null;
            float donation=(float)Math.Round(Math.Min(.5f,Math.Max(.01f,p.SalaryEok*.025f)),2);
            var c=Story(p,PlayerLifeEventKind.Donation,"donation","선수 개인 기부",
                "유소년 야구 및 취약계층 지원을 위해 개인 자금 "+donation.ToString("0.00")+"억원을 기부했다. 구단 예산 지출은 없다.",
                3,0,-1,5,2);
            c.Donation=donation; return c;
        }

        private static void Publish(GameSession s, LeagueClub club, DateTime date, Candidate c)
        {
            var p=c.Player; string clubName=club.Name(s.ClubName);
            string detail=clubName+" "+p.Name+" · "+c.Detail;
            var record=SaveStory(p,club.Id,date,c,detail);
            Mood(p,c.Morale,c.Trust,c.Unrest);
            PlayerPopularity.Change(p,c.Popularity,date,c.Title);
            if(c.Other!=null)
            {
                Mood(c.Other,c.Morale,0,c.Unrest);
                SaveStory(c.Other,club.Id,date,c,detail);
            }
            if(c.Pair!=null) c.Pair.Affinity=Clip(c.Pair.Affinity+c.Affinity);
            if(c.Kind==PlayerLifeEventKind.Donation)
                s.Business.ApplyPlayerPublicEvent(club.Id,date,.3f,.35f);
            string prefix=c.Kind==PlayerLifeEventKind.Donation?DonationPrefix:NewsPrefix;
            var article=s.Newsroom.Publish(date,NewsCategory.Event,prefix+p.Name+" · "+c.Title,detail+
                "\n사회적 평판 "+ReputationDisplay(p),club.Id,club.Id==0,player:p);
            record.ArticleId=article.Id;
        }

        private static bool TryClubStory(GameSession s, LeagueClub club, DateTime month, DateTime date, GameRandom rng)
        {
            var ready=RosterManagement.Players(club.Roster).Where(p=>Ready(p,date)).Distinct().ToList();
            if(ready.Count==0) return false;
            // Only clubs passing the monthly gate are scanned. Rotate category order for variety.
            int start=rng.Next(6);
            for(int offset=0;offset<6;offset++)
            {
                int category=(start+offset)%6;
                if(category==1)
                {
                    var relation=Relationship(club,ready,rng,date);
                    if(relation!=null) { Publish(s,club,date,relation);return true; }
                    continue;
                }
                int first=rng.Next(ready.Count);
                for(int i=0;i<ready.Count;i++)
                {
                    var p=ready[(first+i)%ready.Count];
                    Candidate c=category switch {
                        0=>Personality(p,date), 2=>Development(s,p,month,date), 3=>PopularityStory(p),
                        4=>Skill(club,p,date), 5=>Donation(p), _=>null
                    };
                    if(c==null || Repeated(p,c.Key,date)) continue;
                    Publish(s,club,date,c);return true;
                }
            }
            return false;
        }

        // Fictional league-wide disciplinary sanctions. Only adjudicated violations
        // are reported; no allegations, wrongdoing methods, or real-world legal claims.
        private static int Sanction(PlayerLifeEventKind kind) => kind switch {
            PlayerLifeEventKind.Doping=>180, PlayerLifeEventKind.MatchFixing=>730,
            PlayerLifeEventKind.Drugs=>365, PlayerLifeEventKind.Gambling=>120,
            PlayerLifeEventKind.DrunkDriving=>90, _=>0
        };
        public static string IncidentLabel(PlayerLifeEventKind kind) => kind switch {
            PlayerLifeEventKind.Doping=>"금지약물 위반", PlayerLifeEventKind.MatchFixing=>"승부조작",
            PlayerLifeEventKind.Drugs=>"마약 관련 징계", PlayerLifeEventKind.Gambling=>"불법 도박",
            PlayerLifeEventKind.DrunkDriving=>"음주운전", _=>"징계"
        };

        internal static bool ApplyDiscipline(GameSession s, LeagueClub club, PlayerData p, DateTime date, PlayerLifeEventKind kind)
        {
            int days=Sanction(kind);
            if(days==0 || !Active(p,date) || !RosterManagement.Players(club.Roster).Contains(p)) return false;
            var life=Ensure(p);
            if(life.LastDiscipline!=default && (date-life.LastDiscipline).TotalDays<365) return false;
            // Suspensions travel with the player, and cannot be cleared by promotion or a trade.
            life.LastDiscipline=life.SuspensionStart=date.Date;
            life.SuspensionEnd=date.Date.AddDays(days);
            float reputation=kind==PlayerLifeEventKind.MatchFixing?-40:kind==PlayerLifeEventKind.Drugs?-30:kind==PlayerLifeEventKind.Doping?-28:-20;
            var c=Story(p,kind,"discipline-"+kind,IncidentLabel(kind),
                "가상 리그 조사 결과 위반 사실이 확정됐다. 리그는 "+days+"일 출장 정지 처분을 내렸다.",-8,-5,6,reputation,-12);
            string detail=club.Name(s.ClubName)+" "+p.Name+" · "+c.Detail+
                "\n"+date.ToString("yyyy.MM.dd")+"부터 "+life.SuspensionEnd.ToString("yyyy.MM.dd")+" 전일까지 1·2군 및 대표팀 출장 불가.";
            var record=SaveStory(p,club.Id,date,c,detail,life.SuspensionEnd);
            Mood(p,c.Morale,c.Trust,c.Unrest); PlayerPopularity.Change(p,c.Popularity,date,c.Title);
            s.Business.ApplyPlayerPublicEvent(club.Id,date,-2f,-2.5f);
            if(club.Id==0) s.Newsroom.PublicApproval=Clip(s.Newsroom.PublicApproval-8);
            var article=s.Newsroom.Publish(date,NewsCategory.Event,DisciplinePrefix+p.Name+" · "+c.Title,detail+
                "\n사회적 평판 "+ReputationDisplay(p),club.Id,club.Id==0,player:p);
            record.ArticleId=article.Id;
            return true;
        }

        private static void TryDiscipline(GameSession s, DateTime date, GameRandom rng)
        {
            // Roughly one confirmed case per league-year at most in expectation; severe types are much rarer.
            if(rng.Next(1000)>=75) return;
            var options=new List<(LeagueClub Club,PlayerData Player,int Weight)>();
            int total=0;
            foreach(var club in s.League.Clubs)
            foreach(var p in RosterManagement.Players(club.Roster).Distinct())
            {
                if(!Active(p,date) || p.Age<20 || p.Life!=null && p.Life.LastDiscipline!=default &&
                    (date-p.Life.LastDiscipline).TotalDays<365) continue;
                var traits=p.Life??Initial(p);
                // Lower ethics/self-control raise risk, but neither personality nor one
                // low value determines a criminal act. No player is assigned a guaranteed incident.
                int weight=Math.Max(1,(100-traits.Ethics)+(100-traits.SelfControl)-65);
                options.Add((club,p,weight)); total+=weight;
            }
            if(total<=0) return;
            int pick=rng.Next(total); var chosen=options[0];
            foreach(var option in options) { if(pick<option.Weight){chosen=option;break;}pick-=option.Weight; }
            // Prevention reduces this club's absolute event chance, not by diverting cases to other clubs.
            float prevention=s.Facilities.SupportAt(date,chosen.Club.Id).DisciplineReduction;
            if(prevention>0f&&rng.Next(1000)<prevention*1000f)return;
            int type=rng.Next(100);
            var kind=type<3?PlayerLifeEventKind.MatchFixing:type<12?PlayerLifeEventKind.Drugs:
                type<28?PlayerLifeEventKind.Doping:type<55?PlayerLifeEventKind.Gambling:PlayerLifeEventKind.DrunkDriving;
            ApplyDiscipline(s,chosen.Club,chosen.Player,date,kind);
        }

        public static void Advance(GameSession s, DateTime from, DateTime to)
        {
            if(s==null || to<=from) return;
            for(var boundary=new DateTime(from.Year,from.Month,1).AddMonths(1);boundary<=to;boundary=boundary.AddMonths(1))
            {
                int key=boundary.Year*100+boundary.Month;
                if(s.LastPlayerEventMonth>=key) continue;
                s.LastPlayerEventMonth=key;
                // Never backdate a penalty into games that have already been simulated.
                DateTime date=to.Date, month=boundary.AddMonths(-1);
                var leagueRng=new GameRandom(GameRandom.StableHash("life-league|"+key));
                TryDiscipline(s,date,leagueRng);
                foreach(var club in s.League.Clubs)
                {
                    var rng=new GameRandom(GameRandom.StableHash("life-club|"+key+"|"+club.OriginalIndex));
                    if(rng.Next(100)>=(club.Id==0?65:10)) continue;
                    TryClubStory(s,club,month,date,rng);
                }
            }
        }
    }
}
