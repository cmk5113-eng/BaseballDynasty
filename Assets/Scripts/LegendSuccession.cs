using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum LegacyMetric { Hits, HomeRuns, Wins, Saves, Strikeouts, Games }

    // Persist the actual chosen pair and achievements, not a name-based reconstruction.
    public sealed class LegendSuccessionRecord
    {
        public PlayerData Legend, Successor;
        public int ClubId, LegendNumber, InheritedNumber, FormerSuccessorNumber;
        public DateTime Date, NumberDate, EstablishedDate, SurpassedDate, DepartureDate, ReturnDate, EndDate;
        public int LastEvaluationYear, Benchmark, AtDesignation, LastValue;
        public LegacyMetric Metric;
        public float Affinity;
        public int MentorMonths;
        public bool Recommended, MetExpectations;
        public PlayerSpecialSkill InheritedSkill;
        public string SelectionReason, DepartureClub;
    }

    public sealed class LegendRecommendation
    {
        public PlayerData Legend, Candidate;
        public int ClubId;
        public DateTime Date;
    }

    public sealed class LegendSuccessionData
    {
        public readonly List<LegendSuccessionRecord> Records = new();
        public readonly List<LegendRecommendation> Recommendations = new();
        // Only genuine on-roster retirement operations register a pending decision.
        // Resolve after every club's year-end contract/retirement work is complete.
        public readonly List<RetirementRecord> Pending = new();
    }

    public sealed class LegendCandidate
    {
        public PlayerData Player;
        public float Affinity, Score, Style;
        public int MentorMonths;
        public bool SamePosition, Recommended;
        public string Evidence => (SamePosition?"동일 포지션":"유사 플레이 스타일")+" · "+
            TeamCulture.RelationLabel(Affinity)+(MentorMonths>0?" · 멘토링 "+MentorMonths+"개월":"");
    }

    public static class LegendSuccession
    {
        public const string NewsPrefix = "레전드 계보 · ";
        public const int MaximumSuccessorAge = 27;
        public const int RecommendationAge = 34;

        public static LegendSuccessionData Data(CareerData career) => career.Successions ??= new LegendSuccessionData();
        private static float Clip(float value,float low=0f,float high=100f) => Math.Max(low,Math.Min(high,value));
        private static bool OnRoster(LeagueClub club,PlayerData p) => p!=null &&
            (club.Roster.FirstTeam.Contains(p)||club.Roster.SecondTeam.Contains(p));
        private static bool Active(LeagueClub club,PlayerData p,DateTime date) => OnRoster(club,p) && !p.Retired &&
            (p.ContractYears>0 || p.RenewalPendingSeason>date.Year) && p.DraftEntrySeason<=date.Year &&
            !MilitaryRules.IsServing(p,date) && !PlayerLifeEvents.IsSuspended(p,date);
        public static bool LegendEligible(GameSession s,PlayerData p,int clubId,DateTime date)
        {
            if(p==null || clubId<0 || clubId>=s.League.Clubs.Count || p.Age<30) return false;
            // Demand actual service and results with that club, not fame acquired elsewhere.
            var t=CareerData.Totals(s.League,p,clubId);
            if(t.Seasons<5) return false;
            bool foundation=p.IsPitcher?t.Pitching.W>=60||t.Pitching.Saves>=100||t.Pitching.K>=600:
                t.Batting.H>=600||t.Batting.HR>=100;
            return foundation && (t.Seasons>=8 || t.MvpAwards>0 || PlayerPopularity.Peak(p)>=70 ||
                p.ClubIdentity?.ClubId==clubId && TeamCulture.FranchiseLevel(p,date)>=1);
        }

        private static int[] Tools(PlayerData p) => p.IsPitcher?new[]{p.Stuff,p.Control,p.Velocity,p.Stamina}:
            new[]{p.Contact,p.Power,p.Discipline,p.Athleticism};
        private static float Similarity(PlayerData a,PlayerData b)
        {
            var x=Tools(a);var y=Tools(b);
            float ax=(float)x.Average(),ay=(float)y.Average();
            return Clip(100f-2.3f*Enumerable.Range(0,4).Average(i=>Math.Abs((x[i]-ax)-(y[i]-ay))));
        }
        private static float Potential(PlayerData p)
        {
            float current=(float)Tools(p).Average();
            return Clip(p.PotentialOverall>0?Math.Max(current,p.PotentialOverall):current+p.Growth*.15f);
        }
        public static LegendRecommendation Recommendation(GameSession s,PlayerData legend,int clubId) =>
            Data(s.Career).Recommendations.FirstOrDefault(x=>x.Legend==legend&&x.ClubId==clubId);

        // The owner's suggestion boosts one eligible candidate; it is not an automatic appointment.
        public static List<LegendCandidate> Candidates(GameSession s,PlayerData legend,int clubId,DateTime date)
        {
            var list=new List<LegendCandidate>();
            if(legend==null || clubId<0 || clubId>=s.League.Clubs.Count) return list;
            var club=s.League.Clubs[clubId];var data=Data(s.Career);
            if(data.Records.Any(r=>r.Legend==legend)) return list;
            var recommendation=Recommendation(s,legend,clubId);
            var existing=new HashSet<PlayerData>(data.Records.Where(r=>r.ClubId==clubId).Select(r=>r.Successor));
            foreach(var p in RosterManagement.Players(club.Roster).Distinct())
            {
                if(p==legend || p.IsPitcher!=legend.IsPitcher || p.Age>MaximumSuccessorAge ||
                    !Active(club,p,date) || existing.Contains(p)) continue;
                var relation=TeamCulture.Relation(club.Roster,legend,p);
                float affinity=relation?.Affinity??50f;
                var mentor=club.Roster.Culture?.Mentors.FirstOrDefault(m=>m.Mentor==legend&&m.Pupil==p);
                int months=mentor?.Months??0;
                bool same=p.PrimaryPosition==legend.PrimaryPosition;
                float style=Similarity(legend,p);
                if((!same && style<75f) || (affinity<58f && months<3)) continue;
                bool suggested=recommendation?.Candidate==p;
                float score=affinity*.43f+style*.14f+Potential(p)*.18f+p.Professionalism*.08f+
                    (same?20f:8f)+Math.Min(15f,months*1.8f)+(suggested?12f:0f);
                list.Add(new LegendCandidate {Player=p,Affinity=affinity,MentorMonths=months,SamePosition=same,
                    Style=style,Recommended=suggested,Score=score});
            }
            return list.OrderByDescending(c=>c.Score).ThenBy(c=>c.Player.Name,StringComparer.Ordinal)
                .ThenBy(c=>c.Player.JerseyNumber).ToList();
        }
        public static string RecommendationProblem(GameSession s,PlayerData legend,DateTime date)
        {
            if(s==null || legend==null || date.Date!=s.Calendar.CurrentDate.Date) return "현재 일정에서만 추천할 수 있습니다.";
            if(!Active(s.League.Clubs[0],legend,date) || legend.Age<RecommendationAge)
                return "우리 구단의 활동 중인 "+RecommendationAge+"세 이상 선수만 추천할 수 있습니다.";
            if(!LegendEligible(s,legend,0,date)) return "구단 5시즌 이상 활약과 레전드 기록·인지도 기준이 필요합니다.";
            if(Data(s.Career).Records.Any(r=>r.Legend==legend)) return "이미 후계자가 지정되었습니다.";
            return null;
        }
        public static string Recommend(GameSession s,PlayerData legend,PlayerData candidate,DateTime date)
        {
            var problem=RecommendationProblem(s,legend,date);if(problem!=null)return problem;
            if(!Candidates(s,legend,0,date).Any(c=>c.Player==candidate)) return "현재 후계자 후보 조건을 충족하지 않습니다.";
            var data=Data(s.Career);data.Recommendations.RemoveAll(r=>r.Legend==legend&&r.ClubId==0);
            data.Recommendations.Add(new LegendRecommendation{Legend=legend,Candidate=candidate,ClubId=0,Date=date.Date});
            return null;
        }
        public static bool ClearRecommendation(GameSession s,PlayerData legend) =>
            Data(s.Career).Recommendations.RemoveAll(r=>r.Legend==legend&&r.ClubId==0)>0;

        internal static void QueueRetirement(GameSession s,RetirementRecord retirement)
        {
            if(s==null || retirement==null || !LegendEligible(s,retirement.Player,retirement.LastClubId,retirement.Date)) return;
            var data=Data(s.Career);
            if(!data.Records.Any(r=>r.Legend==retirement.Player) && !data.Pending.Contains(retirement)) data.Pending.Add(retirement);
        }

        private static int Value(CareerTotals t,LegacyMetric metric) => metric switch {
            LegacyMetric.Hits=>t.Batting.H,LegacyMetric.HomeRuns=>t.Batting.HR,LegacyMetric.Wins=>t.Pitching.W,
            LegacyMetric.Saves=>t.Pitching.Saves,LegacyMetric.Strikeouts=>t.Pitching.K,_=>t.Games
        };
        public static string MetricLabel(LegacyMetric m) => m switch {
            LegacyMetric.Hits=>"안타", LegacyMetric.HomeRuns=>"홈런",LegacyMetric.Wins=>"승리",
            LegacyMetric.Saves=>"세이브",LegacyMetric.Strikeouts=>"탈삼진",_=>"출전"
        };
        private static LegacyMetric PickMetric(CareerTotals a,CareerTotals b)
        {
            var metrics=a.Player.IsPitcher?
                new[]{(LegacyMetric.Wins,60f),(LegacyMetric.Saves,100f),(LegacyMetric.Strikeouts,600f),(LegacyMetric.Games,180f)}:
                new[]{(LegacyMetric.Hits,600f),(LegacyMetric.HomeRuns,100f),(LegacyMetric.Games,500f)};
            return metrics.Where(m=>Value(a,m.Item1)>Value(b,m.Item1)).OrderByDescending(m=>Value(a,m.Item1)/m.Item2)
                .Select(m=>m.Item1).DefaultIfEmpty(LegacyMetric.Games).First();
        }
        public static int CurrentValue(GameSession s,LegendSuccessionRecord r) =>
            Value(CareerData.Totals(s.League,r.Successor,r.ClubId),r.Metric);
        private static void News(GameSession s,LegendSuccessionRecord r,DateTime date,string title,string detail,int otherClub=-1)
        {
            s.Newsroom.Publish(date,NewsCategory.Event,NewsPrefix+title,
                s.League.Clubs[r.ClubId].Name(s.ClubName)+" · "+detail,r.ClubId,r.ClubId==0||otherClub==0,player:r.Successor);
        }
        private static void Mood(PlayerData p,float delta,float unrest)
        {
            var m=ClubhouseData.Profile(p);
            m.Morale=Clip(m.Morale+delta);m.Unrest=Clip(m.Unrest+unrest);
        }
        private static void ApplyDesignation(GameSession s,LegendSuccessionRecord r,DateTime date)
        {
            var p=r.Successor;
            var type=ClubhouseData.Profile(p).Personality;
            bool pressure=type==PlayerPersonality.Sensitive||type==PlayerPersonality.Perfectionist;
            Mood(p,pressure?-3f:type==PlayerPersonality.Competitive||type==PlayerPersonality.Diligent?5f:3f,pressure?5f:-2f);
            PlayerPopularity.Change(p,4f,date,"레전드 후계자 지목");
            PlayerTitles.Grant(p,"legend-successor:"+r.ClubId,r.Legend.Name+"의 후계자",
                r.Legend.Name+"이 은퇴하며 직접 선택한 후계자 · "+r.SelectionReason,date,74,r.ClubId);

            // This is a single farewell lesson, not a guarantee of inheriting all traits.
            // Only a genuine prior mentoring relationship or strong affinity permits a roll.
            var skill=TeamCulture.NextMentorSkill(new MentorPair{Mentor=r.Legend,Pupil=p});
            var rng=new GameRandom(GameRandom.StableHash((r.Legend.Name??"")+"|"+(p.Name??"")+"|"+r.ClubId+"|"+date.Year+"|legacy-lesson"));
            if(skill!=PlayerSpecialSkill.None && (r.MentorMonths>=3||r.Affinity>=75f) &&
                rng.Next(100)<Math.Min(75,25+r.MentorMonths*4+(int)Math.Max(0,r.Affinity-65)) &&
                PlayerSkillRules.TryLearn(p,skill,SpecialSkillGrade.C))
            {
                r.InheritedSkill=skill;
                s.Clubhouse.History.Add(new ClubhouseEvent{Date=date,ClubId=r.ClubId,Player=p,Kind=SkillLearningEvents.MentorKind,
                    Detail=r.Legend.Name+" → "+p.Name+" · 은퇴 전수 "+PlayerSkillRules.Name(skill)+" [C]"});
            }
            string detail=r.Legend.Name+"이 은퇴하며 "+p.Name+"을 후계자로 지목했다. "+r.SelectionReason+
                (r.Recommended?" · 구단주 추천 수용":"")+"\n"+MetricLabel(r.Metric)+" 계승 기준: 구단 통산 "+r.Benchmark+" / 지목 당시 "+r.AtDesignation+
                (r.InheritedSkill==PlayerSpecialSkill.None?"":"\n전수 특수능력: "+PlayerSkillRules.Name(r.InheritedSkill)+" [C]")+
                (pressure?"\n후계자라는 기대에 부담을 느끼고 있다.":"\n후배는 새로운 동기를 얻었다.");
            News(s,r,date,r.Legend.Name+"의 후계자 "+p.Name,detail);
        }

        // Called during career settlement after the complete FA loop, before AI jersey retirement.
        internal static void ResolveRetirements(GameSession s,DateTime date)
        {
            var data=Data(s.Career);
            foreach(var retired in data.Pending.ToList())
            {
                if(retired.Date>date)continue;
                data.Pending.Remove(retired);
                var legend=retired.Player;
                if(!legend.Retired||data.Records.Any(r=>r.Legend==legend))continue;
                int clubId=retired.LastClubId;
                var chosen=Candidates(s,legend,clubId,date).FirstOrDefault();
                data.Recommendations.RemoveAll(x=>x.Legend==legend);
                if(chosen==null)continue; // Not every legend finds a worthy successor.
                var a=CareerData.Totals(s.League,legend,clubId);
                var b=CareerData.Totals(s.League,chosen.Player,clubId);
                var metric=PickMetric(a,b);
                var record=new LegendSuccessionRecord{
                    Legend=legend,Successor=chosen.Player,ClubId=clubId,Date=date.Date,
                    LegendNumber=retired.LastJerseyNumber,Affinity=chosen.Affinity,MentorMonths=chosen.MentorMonths,
                    Recommended=chosen.Recommended,SelectionReason=chosen.Evidence,Metric=metric,
                    Benchmark=Value(a,metric),AtDesignation=Value(b,metric),LastValue=Value(b,metric),LastEvaluationYear=date.Year
                };
                data.Records.Add(record);
                ApplyDesignation(s,record,date);
                // AI clubs can pass an available number down instead of retiring it.
                if(clubId!=0 && (chosen.MentorMonths>=3 || chosen.Affinity>=75f) &&
                    (uint)GameRandom.StableHash(legend.Name+"|"+date.Year+"|legacy-number")%100u<55u)
                    AssignNumber(s,record,date);
            }
            data.Recommendations.RemoveAll(x=>x.Legend.Retired || x.Candidate.Retired ||
                !OnRoster(s.League.Clubs[x.ClubId],x.Legend) || !OnRoster(s.League.Clubs[x.ClubId],x.Candidate));
        }

        public static string NumberProblem(GameSession s,LegendSuccessionRecord r,DateTime date)
        {
            if(r==null||!Data(s.Career).Records.Contains(r))return "후계자 지목 기록이 없습니다.";
            if(date.Date!=s.Calendar.CurrentDate.Date || date.Date<r.Date) return "현재 일정 이후에만 등번호 계승이 가능합니다.";
            if(r.InheritedNumber>0)return "이미 등번호를 계승했습니다.";
            if(r.LegendNumber<1||r.LegendNumber>99)return "계승할 등번호 기록이 없습니다.";
            var club=s.League.Clubs[r.ClubId];
            if(!Active(club,r.Successor,date))return "후계자가 현재 해당 구단에서 활동 중이어야 합니다.";
            if(!club.Roster.CanRetireNumber(r.LegendNumber))return "이미 사용 중이거나 영구결번된 등번호입니다.";
            return null;
        }
        private static string AssignNumber(GameSession s,LegendSuccessionRecord r,DateTime date)
        {
            string problem=NumberProblem(s,r,date);if(problem!=null)return problem;
            r.FormerSuccessorNumber=r.Successor.JerseyNumber;
            r.InheritedNumber=r.LegendNumber;r.NumberDate=date.Date;r.Successor.JerseyNumber=r.LegendNumber;
            PlayerPopularity.Change(r.Successor,1.5f,date,"레전드 등번호 계승");
            News(s,r,date,r.Successor.Name+" 등번호 #"+r.InheritedNumber+" 계승",
                r.Legend.Name+"의 등번호 #"+r.InheritedNumber+"을 물려받았다. 영구결번이 아닌 현역 계승이다.");
            return null;
        }
        public static string InheritNumber(GameSession s,LegendSuccessionRecord r,DateTime date)
        {
            if(r==null||r.ClubId!=0||date.Date!=s.Calendar.CurrentDate.Date)return "우리 구단의 현재 일정에서만 계승할 수 있습니다.";
            return AssignNumber(s,r,date);
        }

        private static void Evaluate(GameSession s,LegendSuccessionRecord r,DateTime date)
        {
            int old=r.LastValue,value=CurrentValue(s,r);r.LastValue=value;
            if(r.Benchmark<=0)return;
            bool progress=value-r.AtDesignation>=Math.Max(1,(int)Math.Ceiling(r.Benchmark*.20f));
            bool established=value>=r.Benchmark*.60f&&progress;
            bool crossed=old<=r.Benchmark&&value>r.Benchmark&&r.AtDesignation<=r.Benchmark;
            if(r.SurpassedDate==default&&crossed)
            {
                r.SurpassedDate=date;r.MetExpectations=true;
                if(r.EstablishedDate==default)r.EstablishedDate=date;
                PlayerTitles.Grant(r.Successor,"legacy-surpassed:"+r.ClubId,"스승을 넘어선 후계자",
                    r.Legend.Name+"의 구단 통산 "+MetricLabel(r.Metric)+" "+r.Benchmark+" 경신",date,88,r.ClubId);
                PlayerPopularity.Change(r.Successor,4,date,"스승의 기록 경신");
                News(s,r,date,r.Successor.Name+", 스승의 기록 경신",
                    r.Legend.Name+"의 구단 통산 "+MetricLabel(r.Metric)+" "+r.Benchmark+" 기록을 "+value+"로 넘어섰다.");
            }
            else if(r.EstablishedDate==default&&established)
            {
                r.EstablishedDate=date;r.MetExpectations=true;
                Mood(r.Successor,3f,-3f);
                PlayerPopularity.Change(r.Successor,2,date,"후계자의 성장");
                News(s,r,date,r.Successor.Name+", 후계자의 성장",
                    "지목 당시 "+r.AtDesignation+"에서 구단 통산 "+MetricLabel(r.Metric)+" "+value+"까지 성장하며 기대에 부응했다.");
            }
        }

        // Called once after actual turn settlement. No historical scans per game:
        // transfer detection is a roster-membership check and records are evaluated annually.
        public static void Advance(GameSession s,DateTime from,DateTime date)
        {
            if(s==null || date<=from)return;
            var data=Data(s.Career);
            foreach(var r in data.Records.Where(r=>r.EndDate==default))
            {
                if(r.Successor.Retired)
                {
                    Evaluate(s,r,date);
                    r.EndDate=date;
                    if(!r.MetExpectations)
                        News(s,r,date,r.Successor.Name+", 미완의 계승",
                            r.Legend.Name+"의 후계자로 지목되었던 선수가 목표 기록에 도달하지 못한 채 은퇴했다. 계보는 역사에 남는다.");
                    else News(s,r,date,r.Successor.Name+", 계보의 한 시대 마감","후계자로 지목되었던 선수의 현역 생활이 마무리됐다.");
                    continue;
                }
                if(!OnRoster(s.League.Clubs[r.ClubId],r.Successor))
                {
                    var destination=s.League.Clubs.FirstOrDefault(c=>c.Id!=r.ClubId && Active(c,r.Successor,date));
                    if(destination!=null&&(r.DepartureDate==default||r.ReturnDate!=default))
                    {
                        r.DepartureDate=date;r.ReturnDate=default;r.DepartureClub=destination.Name(s.ClubName);
                        s.Business.ApplyPlayerPublicEvent(r.ClubId,date,-.45f,-1f);
                        News(s,r,date,r.Successor.Name+"의 이적, 팬들의 아쉬움",r.Legend.Name+"의 후계자가 "+
                            r.DepartureClub+"로 이적했다. 계보와 과거 기록은 유지된다.",destination.Id);
                    }
                }
                else if(r.DepartureDate!=default && r.ReturnDate==default)
                {
                    r.ReturnDate=date;News(s,r,date,r.Successor.Name+", 친정 복귀","후계자가 자신을 지목한 레전드의 구단으로 돌아왔다.");
                }
                if(date.Month==12 && date.Year>r.LastEvaluationYear)
                {
                    r.LastEvaluationYear=date.Year;Evaluate(s,r,date);
                }
            }
        }

        public static string Status(LegendSuccessionRecord r)
        {
            if(r.EndDate!=default)return r.SurpassedDate!=default?"기록 경신 · 은퇴":r.MetExpectations?"계승 완수 · 은퇴":"미완의 계승 · 은퇴";
            if(r.DepartureDate!=default&&r.ReturnDate==default)return "타 구단 이적";
            if(r.SurpassedDate!=default)return "스승 기록 경신";
            if(r.EstablishedDate!=default)return "기대에 부응";
            return "성장 중";
        }
        public static string Summary(LegendSuccessionRecord r) => r.Date.ToString("yyyy.MM.dd")+" · "+
            r.Legend.Name+" → "+r.Successor.Name+" · "+Status(r)+"\n"+"최근 결산 "+MetricLabel(r.Metric)+" "+r.LastValue+" / "+r.Benchmark+
            (r.InheritedNumber>0?" · #"+r.InheritedNumber+" 계승":"")+
            (r.InheritedSkill!=PlayerSpecialSkill.None?" · "+PlayerSkillRules.Name(r.InheritedSkill)+" [C]":"");

        public static List<PlayerData> Chain(GameSession s,LegendSuccessionRecord link)
        {
            var rows=Data(s.Career).Records.Where(x=>x.ClubId==link.ClubId).ToList();
            var start=link.Legend;var visited=new HashSet<PlayerData>();
            while(visited.Add(start))
            {
                var before=rows.FirstOrDefault(x=>x.Successor==start);
                if(before==null||visited.Contains(before.Legend))break;
                start=before.Legend;
            }
            var result=new List<PlayerData>();visited.Clear();
            while(start!=null&&visited.Add(start))
            {
                result.Add(start);start=rows.FirstOrDefault(x=>x.Legend==start)?.Successor;
            }
            return result;
        }
        public static string Profile(GameSession s,PlayerData p)
        {
            var rows=Data(s.Career).Records.Where(r=>r.Legend==p||r.Successor==p).OrderByDescending(r=>r.Date).ToList();
            if(rows.Count==0)return "";
            return string.Join("\n\n",rows.Select(r=>s.League.Clubs[r.ClubId].Name(s.ClubName)+" · "+Summary(r)+
                "\n계보: "+string.Join(" → ",Chain(s,r).Select(x=>x.Name))));
        }
    }
}
