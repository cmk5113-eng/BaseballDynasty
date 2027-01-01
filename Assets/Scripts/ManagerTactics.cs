using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum ManagerPhilosophy { Balanced, Matchup, Trust, SmallBall, Power, Development }

    // A snapshot per game. Changing managers later cannot rewrite previous game tactics.
    public sealed class ManagerPlan
    {
        public string ManagerName;
        public ManagerPhilosophy Philosophy;
        public int Evaluation, Tactics, RotationSize = 5;
        public float Platoon, BenchUse, StarterPatience, BullpenAggression, Steal, Bunt, Power, Rest, FormWeight, Youth;
        public string StyleLabel => ManagerTactics.Label(Philosophy);
    }

    public sealed class TacticalEvent
    {
        public int ClubId, Inning, Outs, Lead;
        public bool Top;
        public string Kind, Detail;
        public PlayerData Outgoing, Incoming;
    }

    public sealed class ManagerGameReport
    {
        public ManagerPlan Away, Home;
        public readonly List<TacticalEvent> Events = new();
        public void Add(int club, int inning, bool top, int outs, int lead, string kind, string detail,
            PlayerData outgoing = null, PlayerData incoming = null)
        {
            Events.Add(new TacticalEvent { ClubId = club, Inning = inning, Top = top, Outs = outs, Lead = lead,
                Kind = kind, Detail = detail, Outgoing = outgoing, Incoming = incoming });
        }
    }

    public sealed class PitchWork
    {
        public DateTime Date;
        public int Pitches;
    }

    public static class ManagerTactics
    {
        public static string Label(ManagerPhilosophy philosophy) => philosophy switch
        {
            ManagerPhilosophy.Matchup => "데이터·매치업형", ManagerPhilosophy.Trust => "선수 신뢰형",
            ManagerPhilosophy.SmallBall => "기동력·스몰볼형", ManagerPhilosophy.Power => "장타 우선형",
            ManagerPhilosophy.Development => "육성·로테이션형", _ => "균형형"
        };
        public static string Rate(float value) => value >= 1.15f ? "적극적" : value <= .85f ? "보수적" : "균형";
        public static float Clip(float value, float min, float max) => Math.Max(min, Math.Min(max, value));

        public static ManagerPhilosophy Classify(StaffMember staff)
        {
            string style = staff?.Style ?? "";
            if (style.Contains("매치업") || style.Contains("데이터")) return ManagerPhilosophy.Matchup;
            if (style.Contains("신뢰") || style.Contains("장악")) return ManagerPhilosophy.Trust;
            if (style.Contains("기동력") || style.Contains("스몰볼")) return ManagerPhilosophy.SmallBall;
            if (style.Contains("장타")) return ManagerPhilosophy.Power;
            if (style.Contains("육성") || style.Contains("로테이션") || staff?.Role == StaffRole.DevelopmentDirector) return ManagerPhilosophy.Development;
            return ManagerPhilosophy.Balanced;
        }

        public static ManagerPlan ForStaff(StaffMember staff, bool futures = false, float preparation = 0f)
            => Create(staff?.Name ?? "감독 대행", futures ? ManagerPhilosophy.Development : Classify(staff),
                staff?.Tactics ?? 45, (staff?.PlayerEvaluation ?? 45) + (int)preparation, futures, preparation);

        public static ManagerPlan ForClub(LeagueClub club, StaffData staff, bool futures = false, float preparation = 0f)
        {
            if (club.Id == 0) return ForStaff(staff.GetByRole(futures ? StaffRole.DevelopmentDirector : StaffRole.Manager), futures, preparation);
            var styles = new[] { ManagerPhilosophy.Matchup, ManagerPhilosophy.Trust, ManagerPhilosophy.SmallBall,
                ManagerPhilosophy.Power, ManagerPhilosophy.Balanced };
            var philosophy = futures || club.Rival.Strategy == "리빌딩" ? ManagerPhilosophy.Development : styles[(club.Id - 1) % styles.Length];
            return Create(club.Rival.Name + (futures ? " 퓨처스 감독" : " 감독"), philosophy, club.Rival.Negotiation,
                club.Rival.Negotiation, futures, 0f);
        }

        private static ManagerPlan Create(string name, ManagerPhilosophy style, int tactics, int evaluation, bool futures, float preparation)
        {
            var p = new ManagerPlan { ManagerName = name, Philosophy = style, Tactics = (int)Clip(tactics + preparation, 35, 99),
                Evaluation = (int)Clip(evaluation, 35, 99), RotationSize = futures ? 6 : 5,
                Platoon = 1f, BenchUse = 1f, StarterPatience = 1f, BullpenAggression = 1f,
                Steal = 1f, Bunt = 1f, Power = 1f, Rest = 1f, FormWeight = 1f };
            switch (style)
            {
                case ManagerPhilosophy.Matchup:
                    p.Platoon = 1.65f; p.BenchUse = 1.45f; p.StarterPatience = .84f; p.BullpenAggression = 1.28f; p.FormWeight = 1.35f; p.Bunt = .7f; break;
                case ManagerPhilosophy.Trust:
                    p.Platoon = .65f; p.BenchUse = .63f; p.StarterPatience = 1.18f; p.BullpenAggression = .78f; p.FormWeight = .72f; p.Rest = .8f; break;
                case ManagerPhilosophy.SmallBall:
                    p.Platoon = 1.12f; p.BenchUse = 1.3f; p.Steal = 1.8f; p.Bunt = 1.85f; p.Power = .7f; p.BullpenAggression = 1.18f; break;
                case ManagerPhilosophy.Power:
                    p.Platoon = 1.12f; p.BenchUse = .9f; p.Steal = .66f; p.Bunt = .38f; p.Power = 1.48f; p.StarterPatience = 1.05f; break;
                case ManagerPhilosophy.Development:
                    p.RotationSize = 6; p.Rest = 1.55f; p.Youth = 1f; p.StarterPatience = .83f; p.BenchUse = 1.1f; p.FormWeight = .75f; break;
            }
            return p;
        }

        // Evaluation quality determines stable scouting error, not the player's actual ability.
        public static float EvaluationBias(ManagerPlan plan, PlayerData p, int year)
        {
            int seed = unchecked(GameRandom.StableHash(plan.ManagerName ?? "") * 31 + GameRandom.StableHash(p.Name ?? "") + year * 53);
            var random = new GameRandom(seed);
            float error = Clip(10f - (plan.Evaluation - 45) * .14f, 2f, 12f);
            return ((float)random.NextDouble() * 2f - 1f) * error;
        }

        public static float PlatoonFit(ManagerPlan plan, PlayerData hitter, PlayerData pitcher)
            => pitcher == null ? 0f : (hitter.BatSide == "양" || hitter.BatSide != pitcher.ThrowHand ? 2.3f : -1.2f) * plan.Platoon;

        public static float StealChance(ManagerPlan plan, PlayerData runner, PlayerData pitcher, int inning, int lead, int outs)
        {
            if (inning >= 7 && Math.Abs(lead) >= 5) return 0f;
            float chance = (.012f + Math.Max(0, runner.Athleticism - 60) * .0037f) * plan.Steal;
            if (outs == 2) chance *= .68f;
            if (inning >= 7 && Math.Abs(lead) <= 1) chance *= 1.22f;
            if (lead <= -3) chance *= .45f;
            float success = StealSuccess(runner, pitcher);
            if (success < .65f) chance *= plan.Tactics >= 72 ? .35f : .62f;
            return Clip(chance, 0f, .22f);
        }
        public static float StealSuccess(PlayerData runner, PlayerData pitcher)
            => Clip(.68f + (runner.Athleticism - 60) * .006f - (pitcher.Control - 65) * .0015f + PlayerSkillRules.StealBonus(runner), .45f, .88f);
    }

    public enum ManagerConsultTopic { Overview, Results, Depth, Lineup, Health, Youth, Clubhouse }

    // A read-only, on-demand meeting. Nothing is stored or simulated just by asking a question.
    // Explicit roster-review requests use the existing manager decision path in RosterManagement.
    public sealed class ManagerConsultation
    {
        private readonly GameSession _session;
        private readonly DateTime _date;
        private readonly LeagueClub _club;
        private readonly List<PlayerData> _owned, _first, _farm;
        private readonly Dictionary<PlayerData,ScoutStarRating> _ratings = new();
        public readonly ManagerPlan Plan;
        public readonly LineupSnapshot Lineup;

        private static readonly string[] Positions = { "C","1B","2B","3B","SS","LF","CF","RF","DH" };
        public ManagerConsultation(GameSession session, DateTime date)
        {
            _session=session; _date=date.Date; _club=session.League.Clubs[0];
            Plan=ManagerTactics.ForClub(_club,session.Staff,false,
                session.Finance.Facilities?.AnalyticsPreparation(_date)??0f);
            _owned=RosterManagement.Players(_club.Roster).Where(p=>p!=null&&!p.Retired).Distinct().ToList();
            _first=_owned.Where(p=>_club.Roster.FirstTeam.Contains(p)&&ReviewProblem(p)==null).ToList();
            _farm=_owned.Where(p=>_club.Roster.SecondTeam.Contains(p)&&ReviewProblem(p)==null).ToList();
            Lineup=session.League.PreviewLineup(_club,_date);
        }

        public static string Question(ManagerConsultTopic topic) => topic switch
        {
            ManagerConsultTopic.Results => "최근 성적은 어떻게 평가합니까?",
            ManagerConsultTopic.Depth => "어떤 포지션을 보강할까요?",
            ManagerConsultTopic.Lineup => "주전과 백업 운용 계획은?",
            ManagerConsultTopic.Health => "부상·피로·슬럼프 관리는?",
            ManagerConsultTopic.Youth => "기회를 줄 유망주가 있습니까?",
            ManagerConsultTopic.Clubhouse => "선수단 분위기는 어떻습니까?",
            _ => "현재 팀 전력은 어떻습니까?"
        };

        private ScoutStarRating Rating(PlayerData p)
        {
            if(!_ratings.TryGetValue(p,out var rating))
            {
                int seed=unchecked(ScoutingStars.Seed(p)+GameRandom.StableHash(Plan.ManagerName??"")*31);
                _ratings[p]=rating=ScoutingStars.EstimateRating(p,Plan.Evaluation,0,seed);
            }
            return rating;
        }
        public string Grade(PlayerData p) => ScoutingStars.GradeLabel(Rating(p).Current);
        private string Names(IEnumerable<PlayerData> players, int limit=4)
        {
            var list=players.Take(limit).Select(p=>p.Name+" ("+p.PrimaryPosition+" "+Grade(p)+")").ToArray();
            return list.Length==0?"없음":string.Join(", ",list);
        }
        private string Philosophy => Plan.Philosophy switch
        {
            ManagerPhilosophy.Matchup=>"상대 선발의 유형과 최근 경기력을 비교해 매치업에 맞춰 기용하겠습니다.",
            ManagerPhilosophy.Trust=>"기존 주전의 경험과 신뢰를 중시하되 몸 상태가 좋지 않으면 교체하겠습니다.",
            ManagerPhilosophy.SmallBall=>"출루와 주루, 수비를 살려 접전에서 승부하겠습니다.",
            ManagerPhilosophy.Power=>"장타력과 득점 생산력을 중심으로 타선을 구성하겠습니다.",
            ManagerPhilosophy.Development=>"젊은 선수에게 기회를 주고 넓은 로테이션으로 시즌을 운영하겠습니다.",
            _=>"기량, 최근 성적, 체력, 수비 적성을 균형 있게 고려하겠습니다."
        };

        // Same eligibility gates as roster management; also reject future entry-year rookies.
        public string ReviewProblem(PlayerData p)
        {
            if(p==null||p.Retired||!_session.RosterManagement.Owns(p))return "현재 우리 구단 선수가 아닙니다.";
            if(p.DraftEntrySeason>_date.Year)return "입단 연도까지 1군 등록이 불가능합니다.";
            if(p.ContractYears<=0)return "계약 갱신이 먼저 필요합니다.";
            if(MilitaryRules.IsServing(p,_date))return "군 복무 중입니다.";
            if(PlayerLifeEvents.IsSuspended(p,_date))return PlayerLifeEvents.DisciplineStatus(p,_date);
            var injury=_session.Injuries?.Active(p,_date);
            if(injury!=null)return injury.Diagnosis+" · 복귀 예상 "+injury.ExpectedReturn.ToString("yyyy.MM.dd");
            return null;
        }

        private List<BallGame> Recent()
        {
            var season=_session.League.Current;
            if(season==null)return new List<BallGame>();
            var games=season.Schedule.AsEnumerable();
            if(season.Postseason!=null)games=games.Concat(season.Postseason.Tiebreakers)
                .Concat(season.Postseason.Series.SelectMany(x=>x.Games));
            return games.Where(g=>g.Played&&!g.Forfeit&&g.Involves(0)&&g.Date.Date<=_date)
                .OrderByDescending(g=>g.Date).Take(10).ToList();
        }

        private List<(string Position,int Priority,string Detail)> Needs()
        {
            var result=new List<(string Position,int Priority,string Detail)>();
            foreach(string pos in Positions)
            {
                var starter=Lineup.At(pos)?.Player;
                var backup=Lineup.BackupAt(pos);
                if(starter==null||!FieldingAptitude.CanCover(starter,pos))
                    result.Add((pos,120,pos+" · 적합한 주전 확보 필요"));
                else if(backup==null)
                    result.Add((pos,pos=="C"?110:95,pos+" · "+starter.Name+"의 직접 대체 후보 없음"));
                else
                {
                    int gap=Rating(starter).Current-Rating(backup).Current;
                    if(gap>=3||Rating(backup).Current<=4)
                        result.Add((pos,40+Math.Max(0,gap)*8,pos+" · 주전 "+starter.Name+" "+Grade(starter)+
                            " / 백업 "+backup.Name+" "+Grade(backup)+" (감독 평가 격차)"));
                }
            }
            int natural=_first.Count(p=>p.IsPitcher&&p.PrimaryPosition=="SP");
            if(natural<Plan.RotationSize)
                result.Add(("SP",105+(Plan.RotationSize-natural)*5,"SP · 가용 1군 전문 선발 "+natural+"명 / 감독 구상 "+Plan.RotationSize+"명"));
            if(Lineup.Bullpen.Count<6)
                result.Add(("RP",90+(6-Lineup.Bullpen.Count)*5,"RP · 예상 불펜 "+Lineup.Bullpen.Count+"명, 시즌 소화에 여유가 부족합니다."));
            if(!_first.Any(p=>p.IsPitcher&&p.PrimaryPosition=="CP"))
                result.Add(("CP",75,"CP · 전문 마무리 후보 부족"));
            return result.OrderByDescending(x=>x.Priority).ThenBy(x=>x.Position,StringComparer.Ordinal).ToList();
        }

        public string Answer(ManagerConsultTopic topic)
        {
            switch(topic)
            {
                case ManagerConsultTopic.Results: return Results();
                case ManagerConsultTopic.Depth: return Depth();
                case ManagerConsultTopic.Lineup: return Usage();
                case ManagerConsultTopic.Health: return Health();
                case ManagerConsultTopic.Youth: return Youth();
                case ManagerConsultTopic.Clubhouse: return Clubhouse();
                default: return Overview();
            }
        }
        private string Overview()
        {
            var standing=_session.League.Current.Standings.FirstOrDefault(x=>x.Club.Id==0);
            string record=standing==null||standing.Games==0?"아직 정규시즌 성적을 판단할 표본이 없습니다.":
                "현재 정규시즌 "+(_session.League.Current.Ranked().FindIndex(x=>x.Club.Id==0)+1)+"위, "+
                standing.Wins+"승 "+standing.Losses+"패 "+standing.Ties+"무입니다. 득실차 "+standing.RunDiff.ToString("+0;-0;0")+".";
            int rank=standing==null||standing.Games==0?0:_session.League.Current.Ranked().FindIndex(x=>x.Club.Id==0)+1;
            string aim=rank==0?"개막 전에는 주전과 대체 자원을 충분히 준비하는 것이 목표입니다.":
                _session.League.Current.Complete?"정규시즌이 끝났으니 남은 일정과 다음 시즌 준비에 집중하겠습니다.":
                rank<=2?"상위권 유지와 장기적인 체력 관리에 집중하겠습니다.":
                rank<=5?"가을야구 경쟁권을 지키고 상위권에 도전하겠습니다.":"가을야구 경쟁권을 추격하되 주전의 혹사는 피하겠습니다.";
            var needs=Needs();
            string priority=needs.Count>0?"가장 먼저 "+needs[0].Position+" 선수층을 점검하고 싶습니다. "+needs[0].Detail:
                "현재 직접 대체 가능한 선수층에는 뚜렷한 공백이 없습니다. 큰 지출보다 컨디션 관리가 우선입니다.";
            return record+"\n"+aim+"\n\n가용 1군 "+_first.Count+"명, 가용 2군 "+_farm.Count+"명입니다. "+
                "다음 경기 기준 야수 백업 "+Lineup.Bench.Count+"명, 추가 선발 "+Lineup.Rotation.Count+"명, 불펜 "+Lineup.Bullpen.Count+"명입니다.\n\n"+
                priority+"\n\n"+Philosophy;
        }
        private string Results()
        {
            var games=Recent();
            if(games.Count==0)return "아직 이번 시즌 정상 종료 경기 기록이 없습니다. 개막 이후 경기 결과를 바탕으로 다시 판단하겠습니다.\n\n"+Philosophy;
            int wins=games.Count(g=>g.ResultFor(0)>0), losses=games.Count(g=>g.ResultFor(0)<0);
            int ties=games.Count-wins-losses;
            float scored=(float)games.Average(g=>g.Home.Id==0?g.HomeRuns:g.AwayRuns);
            float allowed=(float)games.Average(g=>g.Home.Id==0?g.AwayRuns:g.HomeRuns);
            string judgment=wins>losses?"최근 승수가 패수보다 많지만 선수층을 유지해야 합니다.":wins<losses?
                "최근 결과가 기대에 미치지 못합니다. 원인을 성급히 특정 선수에게 돌리지는 않겠습니다.":"최근 승패가 비슷합니다.";
            var last=games[0];var opponent=last.Home.Id==0?last.Away:last.Home;
            return "최근 "+games.Count+"경기 "+wins+"승 "+losses+"패 "+ties+"무. "+judgment+
                "\n경기당 득점 "+scored.ToString("0.0")+", 실점 "+allowed.ToString("0.0")+
                "\n직전 경기 "+last.Date.ToString("MM.dd")+" "+opponent.Name(_session.ClubName)+"전 "+
                (last.Home.Id==0?last.HomeRuns:last.AwayRuns)+":"+(last.Home.Id==0?last.AwayRuns:last.HomeRuns)+
                "\n\n"+(scored+0.7f<allowed?"득점보다 실점이 많습니다. 투수진과 수비, 타선 생산력을 함께 점검하겠습니다.":
                    scored>allowed+0.7f?"득실 흐름은 양호합니다. 피로 누적을 막아 이 흐름을 유지하겠습니다.":"공수 균형과 접전 운용을 점검하겠습니다.")+
                "\n\n"+Philosophy;
        }
        private string Depth()
        {
            var needs=Needs();
            if(needs.Count==0)return "현재 1군의 직접 대체 후보와 투수진 구성을 확인했지만 급하게 보강할 공백은 없습니다. 계약 비용을 고려해 좋은 시장 기회를 기다려도 됩니다.\n\n"+Philosophy;
            return "한 명의 스타에게 의존하지 않으려면 아래 순서로 보강을 검토하고 싶습니다. "+
                "선발과 백업에 대한 추정 기량, 수비 적성, 가용 인원을 함께 고려했습니다.\n\n"+
                string.Join("\n",needs.Take(6).Select((x,i)=>(i+1)+". "+x.Detail))+
                "\n\n포지션이 부족하면 2군 승격과 수비 훈련부터 검토하고, 비용 대비 전력이 개선될 때 외부 영입을 요청하겠습니다.";
        }
        private string Usage()
        {
            return Philosophy+"\n\n기준일: "+Lineup.Date.ToString("yyyy.MM.dd")+
                "\n예상 선발: "+(Lineup.StartingPitcher==null?"미정":Lineup.StartingPitcher.Name)+
                "\n선발진: "+Names(Lineup.Rotation,6)+"\n불펜: "+Names(Lineup.Bullpen,6)+
                "\n\n예상 타순\n"+string.Join("\n",Lineup.Batters.Select(b=>b.Order+"번 "+b.Position+" "+b.Player.Name+
                    " / 백업 "+(Lineup.BackupAt(b.Position)?.Name??"없음")))+
                "\n\n예상 명단일 뿐입니다. 부상과 당일 상태, 상대 투수에 따라 기용을 조정하겠습니다.";
        }
        private string Health()
        {
            var injured=_owned.Select(p=>_session.Injuries?.Active(p,_date)).Where(e=>e!=null)
                .OrderByDescending(e=>e.WasFirstTeam).ThenByDescending(e=>e.ExpectedReturn).ToList();
            var tired=_first.Where(p=>p.TrainingFatigue>=50f||p.IsPitcher&&
                (_session.League.Wear(p,_date)>=65f||_session.League.BullpenRestRecommended(p,_date)))
                .OrderByDescending(p=>p.TrainingFatigue+(_session.League.Wear(p,_date)*.25f)).ToList();
            var slumping=_first.Where(p=>_date.Month>=3&&_date.Month<=10&&PlayerForm.Modifier(p,_date)<=-2.5f).OrderBy(p=>PlayerForm.Modifier(p,_date)).ToList();
            if(injured.Count==0&&tired.Count==0&&slumping.Count==0)return "현재 부상, 과도한 피로 또는 뚜렷한 슬럼프에 해당하는 가용 1군 선수가 없습니다. 무리한 사용은 피하겠습니다.";
            return "부상 중 "+injured.Count+"명 / 피로·투구 부담 주의 "+tired.Count+"명 / 경기 감각 저하 "+slumping.Count+"명입니다.\n\n"+
                "[부상]\n"+(injured.Count==0?"없음":string.Join("\n",injured.Take(6).Select(e=>e.Player.Name+" · "+e.Diagnosis+" · 복귀 예상 "+e.ExpectedReturn.ToString("MM.dd"))))+
                "\n\n[휴식 검토]\n"+(tired.Count==0?"없음":string.Join("\n",tired.Take(6).Select(p=>p.Name+" · 피로 "+p.TrainingFatigue.ToString("0")+
                    (p.IsPitcher?(p.PrimaryPosition=="SP"?" / 투구 부담 "+_session.League.Wear(p,_date).ToString("0"):
                        " / "+_session.League.BullpenConditionLabel(p,_date)):""))))+
                "\n\n[경기 감각 저하]\n"+Names(slumping,6)+"\n\n복귀는 의료진 판단을 따르고, 피로가 큰 선수는 휴식과 백업 기용을 검토하겠습니다.";
        }
        private string Youth()
        {
            var farm=_session.League.Futures;
            var needs=new HashSet<string>(Needs().Select(x=>x.Position));
            var young=_farm.Where(p=>p.Age<=25)
                .OrderByDescending(p=>farm.PromotionBonus(p,_date)*1.4f+Rating(p).Current+
                    (needs.Contains(p.PrimaryPosition)?2f:0f)+(Plan.Philosophy==ManagerPhilosophy.Development?Math.Max(0,25-p.Age)*.4f:0f))
                .Take(5).ToList();
            if(young.Count==0)return "현재 출전 가능한 25세 이하 2군 선수가 없어 즉시 승격을 추천하기 어렵습니다. 드래프트와 육성 계획을 함께 검토해 주세요.";
            return (Plan.Philosophy==ManagerPhilosophy.Development?"젊은 선수의 실전 기회를 우선 고려하고 있습니다.":"젊은 선수는 실전 성적과 준비 상태를 확인한 뒤 승격하겠습니다.")+
                "\n\n관찰할 2군 선수\n"+string.Join("\n",young.Select(p=>p.Name+" · "+p.Age+"세 "+p.PrimaryPosition+" · 현재 평가 "+Grade(p)+
                    " · 퓨처스 최근 60일 "+farm.FormLabel(p,_date)))+
                "\n\n표본이 부족한 선수는 추가 관찰 대상입니다. 잠재력 수치나 승격을 보장하는 보고는 아닙니다.";
        }
        private string Clubhouse()
        {
            var known=_first.Where(p=>p.Psychology!=null).ToList();
            if(known.Count==0)return "현재 확인된 1군 심리 상태 기록이 없습니다. 훈련과 경기에서 선수들의 반응을 더 관찰하겠습니다.";
            var concerns=known.Where(p=>p.Psychology.ManagerTrust<43f||p.Psychology.Unrest>=35f||p.Psychology.TradeRequest)
                .OrderByDescending(p=>p.Psychology.Unrest+(p.Psychology.TradeRequest?40f:0f)).ToList();
            string morale=ClubhouseData.MoraleLabel(known.Average(p=>p.Psychology.Morale));
            string trust=ClubhouseData.TrustLabel(known.Average(p=>p.Psychology.ManagerTrust));
            return "확인된 가용 1군 "+known.Count+"명의 사기는 "+morale+", 감독과의 관계는 "+trust+" 수준입니다."+
                "\n\n"+(concerns.Count==0?"현재 뚜렷한 불만이나 관계 악화가 확인된 선수는 없습니다.":
                    "면담·역할 조율 검토 "+concerns.Count+"명\n"+string.Join("\n",concerns.Take(6).Select(p=>p.Name+" · "+
                        ClubhouseData.ConcernLabel(p.Psychology)+" / 감독 관계 "+ClubhouseData.TrustLabel(p.Psychology.ManagerTrust))))+
                "\n\n역할에 대한 기대를 조율하고, 불필요한 약속보다 선수의 컨디션과 경기 기여도를 살피겠습니다.";
        }

        public string PlayerAnswer(PlayerData p)
        {
            if(p==null||!_owned.Contains(p))return "현재 우리 구단 소속 선수에 대해서만 상담할 수 있습니다.";
            string problem=ReviewProblem(p);
            string header=p.Name+" · "+p.PrimaryPosition+" · "+p.Age+"세\n현재 기량 감독 추정 "+Grade(p)+" / "+
                RosterManagement.ConditionLabel(p)+(p.IsPitcher&&p.PrimaryPosition!="SP"?
                    "\n"+_session.League.BullpenConditionLabel(p,_date):"")+"\n\n";
            if(problem!=null)return header+"현재 기용 검토 제한: "+problem+"\n출전이 가능해진 뒤 다시 평가하겠습니다.";
            var slot=Lineup.Batters.FirstOrDefault(b=>b.Player==p);
            string role;
            if(slot!=null)role="다음 경기 예상 "+slot.Order+"번 "+slot.Position+" 선발입니다.";
            else if(Lineup.StartingPitcher==p)role="다음 경기의 예상 선발투수입니다.";
            else if(Lineup.Rotation.Contains(p))role="선발 로테이션의 다른 등판 순번을 준비하고 있습니다.";
            else if(Lineup.Bullpen.Contains(p))role="불펜·추가 투수 후보로 보고 있습니다. 최근 투구 부담 "+_session.League.Wear(p,Lineup.Date).ToString("0")+".";
            else if(Lineup.Bench.Contains(p))
            {
                var fits=Lineup.Backups.Where(b=>b.Player==p).Select(b=>b.Position).Distinct().ToArray();
                role="당일 야수 백업으로 고려하고 있습니다."+(fits.Length==0?"":" 대체 가능: "+string.Join(", ",fits)+".");
            }
            else if(_farm.Contains(p))role="현재 2군에서 기회를 준비하는 선수입니다. 퓨처스 최근 60일 평가: "+
                _session.League.Futures.FormLabel(p,_date)+".";
            else role="현재 예상 경기 명단에 포함되지 않았습니다. 등록 상태와 포지션 경쟁을 다시 확인하겠습니다.";
            var main=p.IsPitcher?Lineup.StartingPitcher:Lineup.At(p.PrimaryPosition)?.Player;
            string competition=main!=null&&main!=p&&!p.IsPitcher?
                "\n같은 주 포지션 예상 선발: "+main.Name+" (감독 추정 "+Grade(main)+").":"";
            float form=PlayerForm.Modifier(p,_date);
            string concern=p.TrainingFatigue>=75f?"피로가 높아 휴식 또는 회복 지원이 우선입니다.":
                form<=-2.5f?"현재 경기 감각이 떨어져 있습니다. 일시적 슬럼프로 보고 반등을 지켜보겠습니다.":
                form>=2f?"최근 경기 감각이 좋은 편입니다.": "현재 특별히 우려할 급격한 컨디션 변화는 없습니다.";
            string current=ScoutingData.Performance(_session.League.Current,p);
            return header+role+competition+"\n\n"+concern+"\n시즌 1군 성적: "+current+
                (_farm.Contains(p)?"\n시즌 2군 성적: "+ScoutingData.Performance(_session.League.Futures.Current,p):"")+
                "\n\n"+Philosophy+"\n승격·강등 요청은 검토하되 직접 기용을 보장할 수는 없습니다.";
        }
    }
}

