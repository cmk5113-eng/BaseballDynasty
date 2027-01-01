#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyAnalyticsSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Analytics test: " + message);
    }
    private static bool Near(float a, float b) => Math.Abs(a - b) < .0001f;

    [MenuItem("Baseball Dynasty/Tests/Contract Terms and Ambitions")]
    public static void RunContractTerms()
    {
        var s=new GameSession();
        var p=s.Roster.FirstTeam.First(x=>!x.IsPitcher&& !x.IsForeignPlayer);
        var season=s.League.Current; int year=season.Year;
        var date=new DateTime(year,12,1);
        p.MilitaryState=MilitaryDuty.Completed;p.PrimaryPosition="CF";p.SalaryEok=10f;p.SalaryEffectiveSeason=year;p.ContractYears=1;p.RenewalPendingSeason=0;
        p.RegistrationSeason=year;p.RegistrationDays=145;
        p.Ambition=new PlayerAmbitionState{Kind=PlayerAmbitionKind.PlayingTime,Satisfaction=60};
        season.Schedule.Clear();
        var record=new SeasonPlayerRecord{Player=p,BattingGames=110,LastClubId=0};
        record.Batting.Player=p;record.Batting.PA=500;record.Batting.AB=450;record.Batting.H=150;record.Batting.HR=30;
        record.Batting.RBI=90;record.Batting.R=80;record.PositionOuts["CF"]=2000;
        record.FieldingByPosition=new System.Collections.Generic.Dictionary<string,FieldingLine>{{"CF",new FieldingLine{Chances=180,RangeRuns=14f,SecondaryRuns=3f}}};
        season.Players[p]=record;
        var awards=new ChampionshipAwards(season,s.League.Seasons);
        typeof(LeagueSeason).GetProperty(nameof(LeagueSeason.Awards)).SetValue(season,awards);
        Check(ContractRules.Met(season,p,0,ContractMetric.HomeRuns,30)&&!ContractRules.Met(season,p,0,ContractMetric.HomeRuns,31),"classic stat thresholds");
        Check(ContractRules.Met(season,p,0,ContractMetric.Average,.300f)&&ContractRules.Met(season,p,0,ContractMetric.DefenseAward,0),"qualified batting and defensive award");
        Check(ContractRules.WonAward(season,p,ContractMetric.Mvp)&&ContractRules.WonAward(season,p,ContractMetric.TitleHolder),"MVP and title incentives");
        record.Batting.PA=100;
        Check(!ContractRules.Met(season,p,0,ContractMetric.Average,.300f),"small sample rate excluded");
        record.Batting.PA=500;
        var terms=new ContractTerms{StarterPromise=false,ChampionshipPromise=true,Extension=ContractExtensionKind.Performance,ExtensionSalaryEok=11f,ExtensionMetric=ContractMetric.HomeRuns,ExtensionThreshold=25f};
        terms.Incentives.Add(new ContractIncentive{Metric=ContractMetric.HomeRuns,Threshold=25f,AmountEok=1.5f});
        terms.Incentives.Add(new ContractIncentive{Metric=ContractMetric.Mvp,Threshold=0f,AmountEok=2f});
        terms.Incentives.Add(new ContractIncentive{Metric=ContractMetric.DefenseAward,Threshold=0f,AmountEok=1f});
        terms.Incentives.Add(new ContractIncentive{Metric=ContractMetric.Hits,Threshold=200f,AmountEok=1f});
        Check(ContractRules.Validate(p,terms,10f,1f,1)==null,"valid detailed offer");
        var bad=ContractRules.Clone(terms);bad.Incentives.Add(new ContractIncentive{Metric=ContractMetric.HomeRuns,Threshold=10f,AmountEok=1f});
        Check(ContractRules.Validate(p,bad,10f,1f,1)!=null,"duplicate condition validation");
        var offer=new FAOffer{Years=1,SalaryEok=10f,OptionEok=1f,Terms=terms};
        Check(Near(offer.AnnualOptions,6.5f)&&Near(offer.Maximum,34f),"maximum includes optional year and all options");
        ContractRules.Apply(p,terms,year,1,1f);
        terms.Incentives.Clear();
        Check(p.ContractDetails.Terms.Incentives.Count==4,"signed terms cloned");
        float paid=ContractRules.Paid(p,season,year,0);
        Check(Near(paid,5.5f),"only achieved clauses paid");
        float unrest=ClubhouseData.Profile(p).Unrest;
        ContractRules.Settle(p,season,0,date,paid,null);
        Check(ClubhouseData.Profile(p).Unrest>unrest&&p.ContractDetails.Results.Count==1,"failed championship promise");
        ContractRules.Settle(p,season,0,date,paid,null);
        Check(p.ContractDetails.Results.Count==1,"settlement idempotent");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s),GameSaveStore.FormatVersion);
        var rp=restored.Roster.FirstTeam.First(x=>x.JerseyNumber==p.JerseyNumber);
        Check(rp.Ambition.Kind==PlayerAmbitionKind.PlayingTime&&rp.ContractDetails.Results.Count==1&&
            Near(rp.ContractDetails.Results[0].PaidEok,paid)&&rp.ContractDetails.Terms.Incentives.Count==4,"contract save roundtrip");
        var old=GameSaveStore.Decode(GameSaveStore.EncodeV32ForTest(s));
        var op=old.Roster.FirstTeam.First(x=>x.JerseyNumber==p.JerseyNumber);
        Check(op.ContractDetails==null&&Near(op.FAAnnualOptionEok,p.FAAnnualOptionEok),"v32 legacy options retained");
        Check(ContractRules.TryExtension(p,season,0,date,true,0,0)&&p.ContractYears==1&&p.SalaryEffectiveSeason==year+1&&Near(p.SalaryEok,11f),"performance triggered extension");
        Check(!ContractRules.TryExtension(p,season,0,date,true,0,0),"option consumed once");
        var clubTerms=new ContractTerms{Extension=ContractExtensionKind.Club,ExtensionSalaryEok=12f};
        p.ContractYears=1;ContractRules.Apply(p,clubTerms,year,1,0f);
        Check(ContractRules.Decide(p,new DateTime(year,11,20),true)==null&&ContractRules.TryExtension(p,season,0,date,true,0,0),"manual club option");
        var f=new PlayerData{IsForeignPlayer=true};Check(ContractRules.Validate(f,clubTerms,10,0,1)!=null,"no foreign multi-year option");
        Debug.Log("Contract incentives, ambitions, award thresholds, promises, extension options and save migration passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Team Culture and Mentoring")]
    public static void RunTeamCulture()
    {
        var s=new GameSession();
        var date=s.Calendar.CurrentDate;
        var roster=s.Roster;
        var c=roster.Culture;
        Check(c!=null && c.Members.Count>0 && c.Relationships.Count>0,"initial culture populated");
        Check(s.League.Clubs.All(x=>x.Roster.Culture!=null),"ten clubs initialized");
        var mentor=roster.FirstTeam.First(p=>!p.IsPitcher);
        var pupil=roster.SecondTeam.First(p=>!p.IsPitcher);
        mentor.Age=34; mentor.ContractYears=2; mentor.MilitaryState=MilitaryDuty.Completed;
        mentor.SpecialSkills=PlayerSpecialSkill.SprayHitter;
        pupil.Age=21; pupil.ContractYears=2; pupil.MilitaryState=MilitaryDuty.Exempt; pupil.SpecialSkills=PlayerSpecialSkill.LoneAce | PlayerSpecialSkill.GiantKiller | PlayerSpecialSkill.RivalrySpirit;
        mentor.ClubIdentity.Joined=date.AddYears(-10); mentor.ClubIdentity.EstimatedTenure=false;
        mentor.Popularity=new PlayerPopularityData { Score=82f, Peak=82f };
        Check(TeamCulture.FranchiseLevel(mentor,date)==2 && Near(TeamCulture.FranchiseMerchandise(roster,date),1.1f),"club legend and merchandise");
        Check(TeamCulture.AssignMentor(roster,mentor,pupil,date)==null,"mentoring assigned");
        Check(TeamCulture.AssignMentor(roster,mentor,pupil,date)!=null,"one mentor per pupil");
        Check(TeamCulture.TrainingFactor(roster,pupil,date,date.AddMonths(1),null)>1f,"growth multiplier");
        var relation=TeamCulture.Relation(roster,mentor,pupil);
        Check(relation!=null && ReferenceEquals(relation,TeamCulture.Relation(roster,pupil,mentor)),"symmetric identity");
        relation.Affinity=20f;
        Check(TeamCulture.Mediate(s,relation,date)==null && relation.Affinity>20f &&
            TeamCulture.Mediate(s,relation,date)!=null,"mediation and cooldown");
        var captain=roster.FirstTeam.First(p=>p!=c.Captain && TeamCulture.CaptainEligible(roster,p,date));
        Check(TeamCulture.AppointCaptain(s,captain,date)==null && c.Captain==captain,"manual captain");
        Check(TeamCulture.CaptainProblem(s,roster.FirstTeam.First(p=>p!=captain&&TeamCulture.CaptainEligible(roster,p,date)),date)!=null,"captain change cooldown");
        var pair=TeamCulture.Mentoring(roster,pupil);
        pair.Months=5;pair.SkillProgress=5.95f;
        TeamCulture.Advance(s,date,date.AddMonths(1));
        Check(pair.Months==6 && pupil.ClubIdentity.LearnedMentorSkill && PlayerSkillRules.Has(pupil,PlayerSpecialSkill.SprayHitter),"rare bounded skill transfer");
        TeamCulture.Advance(s,date,date.AddMonths(1));
        Check(pair.Months==6,"monthly processing idempotent");
        Check(Near(pair.SkillProgress,0f), "learning resets progress");
        mentor.SpecialSkills |= PlayerSpecialSkill.WalkMachine;
        Check(TeamCulture.CanLearnSkill(pair) && TeamCulture.NextMentorSkill(pair) == PlayerSpecialSkill.WalkMachine, "a former pupil may learn another skill");
        pair.SkillProgress=5.95f;
        TeamCulture.Advance(s,date.AddMonths(1),date.AddMonths(2));
        Check(PlayerSkillRules.Has(pupil,PlayerSpecialSkill.WalkMachine) && PlayerSkillRules.Count(pupil)==PlayerSkillRules.MaxSkills &&
            PlayerSkillRules.Grade(pupil,PlayerSpecialSkill.WalkMachine)==SpecialSkillGrade.C && Near(pair.SkillProgress,0f), "second transfer after previous completion");
        mentor.SpecialSkills |= PlayerSpecialSkill.IronMan | PlayerSpecialSkill.ChanceMaker;
        Check(!TeamCulture.CanLearnSkill(pair), "mentoring cannot exceed five slots");
        pair.SkillProgress=6f; // v36 legacy completed-lesson state
        Check(Near(TeamCulture.MentorProgress(pair),0f), "legacy completed progress does not grant instant next trait");

        var loaded=GameSaveStore.Decode(GameSaveStore.Encode(s),GameSaveStore.FormatVersion);
        var lc=loaded.Roster.Culture;
        var lp=loaded.Roster.SecondTeam.First(p=>p.JerseyNumber==pupil.JerseyNumber);
        var lm=loaded.Roster.FirstTeam.First(p=>p.JerseyNumber==mentor.JerseyNumber);
        Check(ReferenceEquals(TeamCulture.Mentoring(loaded.Roster,lp).Mentor,lm) && TeamCulture.FranchiseLevel(lm,date)==2 &&
            lp.ClubIdentity.LearnedMentorSkill && lc.Captain.JerseyNumber==captain.JerseyNumber,"saved player references");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV31ForTest(s));
        Check(legacy.Roster.Culture!=null && legacy.Roster.Culture.Members.Count>0 &&
            legacy.Roster.Culture.Mentors.Count==0 && !legacy.Roster.SecondTeam.First(p=>p.JerseyNumber==pupil.JerseyNumber).ClubIdentity.LearnedMentorSkill,
            "v31 migration no fabricated mentorship");
        float priorFans=s.Business.Own.Fans, priorLoyalty=s.Business.Own.Loyalty;
        roster.FirstTeam.Remove(mentor);
        s.League.Clubs[1].Roster.AddToSecondTeam(mentor);
        s.Clubhouse.CaptureRosters(s,date);
        Check(s.Business.Own.Fans<priorFans && s.Business.Own.Loyalty<priorLoyalty,"franchise departure reaction");
        float fans=s.Business.Own.Fans;
        s.Clubhouse.CaptureRosters(s,date);
        Check(Near(fans,s.Business.Own.Fans) && mentor.ClubIdentity.ClubId==1 && Near(TeamCulture.Tenure(mentor,date),0f) &&
            TeamCulture.Mentoring(roster,pupil)==null && roster.Culture.Relationships.All(r=>r.Other(mentor)==null),"transfer cleans links and applies backlash once");
        Debug.Log("Team culture, relationships, captaincy, mentoring, franchise departure, and save migration passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Player Popularity")]
    public static void RunPlayerPopularity()
    {
        var s = new GameSession();
        var season = s.League.Current;
        var date = new DateTime(season.Year, 3, 25);
        var own = s.League.Clubs[0]; var rival = s.League.Clubs[1];
        var good = own.Roster.FirstTeam.First(p => !p.IsPitcher);
        var poor = rival.Roster.FirstTeam.First(p => !p.IsPitcher);
        float before = PlayerPopularity.Score(good), poorBefore = PlayerPopularity.Score(poor);
        Check(good.Popularity == null || Near(before, good.Popularity.Score), "read does not mutate");
        var game = new BallGame { Date = date, Away = own, Home = rival, AwayRuns = 6, HomeRuns = 0 };
        game.AwayBatters.Add(new BattingLine { Player = good, Position = "DH", PA = 4, AB = 4, H = 3, HR = 2, RBI = 5, R = 3 });
        game.HomeBatters.Add(new BattingLine { Player = poor, Position = "DH", PA = 4, AB = 4, K = 4 });
        PlayerPopularity.ApplyGame(game);
        Check(PlayerPopularity.Score(good) > before && PlayerPopularity.Score(poor) < poorBefore, "performance changes popularity");
        Check(good.Popularity.LastReason == "수훈선수" && game.PopularitySettled, "match honor and settlement");
        float after = PlayerPopularity.Score(good);
        PlayerPopularity.ApplyGame(game);
        Check(Near(after, PlayerPopularity.Score(good)), "no duplicate popularity");
        PlayerPopularity.ApplyGame(new BallGame { Date = date, Away = own, Home = rival, Forfeit = true });
        Check(Near(after, PlayerPopularity.Score(good)), "no forfeit rewards");
        var ordinary = new PlayerData { Name = "일반", ContractYears = 1, Popularity = new PlayerPopularityData { Score = 50, Peak = 50 } };
        var star = new PlayerData { Name = "스타", ContractYears = 1, SpecialSkills = PlayerSpecialSkill.Superstar, Popularity = new PlayerPopularityData { Score = 50, Peak = 50 } };
        PlayerPopularity.Change(ordinary, 2, date, "수상"); PlayerPopularity.Change(star, 2, date, "수상");
        Check(PlayerPopularity.Score(star) > PlayerPopularity.Score(ordinary), "superstar gains faster");
        PlayerPopularity.Change(star, 1000, date, "수상");
        Check(Near(PlayerPopularity.Score(star),100) && Near(PlayerPopularity.Peak(star),100),"popularity upper bound");
        var roster = new RosterData();
        roster.FirstTeam.Add(star);
        Check(PlayerPopularity.MerchandiseMultiplier(roster) > 1 && PlayerPopularity.AttendanceBonus(roster) > 0,"star revenue");
        roster.FirstTeam.Clear(); roster.SecondTeam.Add(star);
        Check(Near(PlayerPopularity.MerchandiseMultiplier(roster),1),"reserve players do not change first-team merchandise");
        PlayerPopularity.Change(star,-1000,date,"감소");
        Check(Near(PlayerPopularity.Score(star),0) && Near(PlayerPopularity.Peak(star),100), "lower bound and peak");
        var april=new DateTime(season.Year,4,1);
        season.Schedule.Clear(); game.Played=true; season.Schedule.Add(game);
        // The game itself is below the existing monthly MVP eligibility threshold.
        var saved = GameSaveStore.Decode(GameSaveStore.Encode(s),GameSaveStore.FormatVersion);
        var loaded = saved.League.Clubs[0].Roster.FirstTeam.First(p => p.JerseyNumber == good.JerseyNumber);
        Check(Near(PlayerPopularity.Score(loaded),PlayerPopularity.Score(good)) && Near(PlayerPopularity.Peak(loaded),PlayerPopularity.Peak(good)) &&
            loaded.Popularity.LastReason == good.Popularity.LastReason && saved.League.Current.Schedule[0].PopularitySettled,"popularity saved with identity and game flag");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV30ForTest(s));
        var old=legacy.League.Clubs[0].Roster.FirstTeam.First(p=>p.JerseyNumber==good.JerseyNumber);
        Check(old.Popularity==null && !legacy.League.Current.Schedule[0].PopularitySettled && Near(PlayerPopularity.Score(old),before),"v30 migration deterministic baseline without fabricated history");
        PlayerPopularity.AdvanceCalendar(s.League,date,april);
        Check(PlayerPopularity.Score(good)<after && good.Popularity.LastChangeDate==april,"monthly fame decay");
        Debug.Log("Individual popularity, game honors, superstar, revenue, decay, save and legacy migration passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Player Honors and Interviews")]
    public static void RunPlayerHonors()
    {
        var session = new GameSession();
        var season = session.League.Current;
        var our = session.League.Clubs[0]; var rival = session.League.Clubs[1];
        var batter = new PlayerData { Name = "수훈타자", Type = PlayerType.Batter };
        var losingBatter = new PlayerData { Name = "패전타자", Type = PlayerType.Batter };
        var pitcher = new PlayerData { Name = "선발투수", Type = PlayerType.Pitcher };
        BallGame MakeGame(DateTime day)
        {
            var game = new BallGame { Date = day, Away = our, Home = rival, AwayRuns = 9, HomeRuns = 6, Played = true };
            game.AwayBatters.Add(new BattingLine { Player = batter, Position = "C", PA = 6, AB = 6, H = 4, HR = 2, RBI = 5, R = 3, LineupSlot = 1, FieldingOuts = 27 });
            game.AwayPitchers.Add(new PitchingLine { Player = pitcher, Outs = 18, R = 5, ER = 5, K = 5, Pitches = 90, Starts = 1, W = 1 });
            game.HomeBatters.Add(new BattingLine { Player = losingBatter, Position = "DH", PA = 6, AB = 6, H = 6, HR = 4, RBI = 6, R = 4 });
            return game;
        }
        var first = MakeGame(new DateTime(season.Year, 3, 25));
        var winner = PlayerHonors.Match(first);
        Check(winner != null && winner.Player == batter && winner.ClubId == 0 && winner.Interview.Contains("Q.") && winner.Record.Contains("2홈런"), "match honors use winning club boxscore");
        Check(PlayerHonors.Match(first).Interview == winner.Interview, "interview deterministic");
        first.Played = false; Check(PlayerHonors.Match(first) == null, "future game has no honors");
        first.Played = true; first.Forfeit = true; Check(PlayerHonors.Match(first) == null, "forfeit has no honors");
        first.Forfeit = false; first.HomeRuns = first.AwayRuns;
        Check(PlayerHonors.Match(first).Player == losingBatter, "tied game considers both teams");
        first.HomeRuns = 6;
        var second = MakeGame(new DateTime(season.Year, 3, 26));
        season.Schedule.Clear(); season.Schedule.Add(first); season.Schedule.Add(second);
        var april = new DateTime(season.Year, 4, 1);
        Check(PlayerHonors.Monthly(season, 3, april.AddDays(-1)) == null, "monthly no premature award");
        var monthly = PlayerHonors.Monthly(season, 3, april);
        Check(monthly != null && monthly.Category == "월간 MVP" && monthly.Interview.Contains("이달"), "monthly closed-month award");
        Check(PlayerHonors.AllStars(season, PlayerHonors.AllStarDate(season.Year).AddDays(-1)).Count == 0, "allstar no premature award");
        var stars = PlayerHonors.AllStars(season, PlayerHonors.AllStarDate(season.Year));
        Check(stars.Any(h => h.Player == batter && h.Position == "C") && stars.Any(h => h.Player == pitcher && h.Position == "SP") &&
            stars.Select(h => h.Player).Distinct().Count() == stars.Count, "allstar actual positions and unique selections");
        var newsroom = session.Newsroom;
        newsroom.Advance(session, first.Date, april, null);
        Check(newsroom.Articles.Count(a => a.Headline.StartsWith("수훈선수 인터뷰")) == 2 &&
            newsroom.Articles.Count(a => a.Headline.StartsWith("3월 MVP")) == 1, "game and monthly news");
        int count = newsroom.Articles.Count;
        newsroom.Advance(session, first.Date, april, null);
        Check(newsroom.Articles.Count == count, "interviews not duplicated");
        newsroom.Advance(session, april, PlayerHonors.AllStarDate(season.Year), null);
        Check(newsroom.Articles.Any(a => a.Headline.Contains("올스타 명단 발표")) &&
            newsroom.Articles.Any(a => a.Headline.StartsWith("올스타 선정 인터뷰")), "allstar news and interviews");
        Debug.Log("Player honors, monthly awards, allstars and deterministic interviews passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Military and FA Compensation")]
    public static void RunMilitaryAndCompensation()
    {
        var date = new DateTime(2027, 1, 1);
        var p = new PlayerData { Name = "군역 테스트", Age = 20, ContractYears = 2, MilitaryState = MilitaryDuty.Waiting, MilitaryNoticeDate = date };
        Check(!MilitaryRules.IssueNotice(p,date), "no notice at age 20");
        p.Age=21;
        Check(MilitaryRules.IssueNotice(p,date) && MilitaryRules.CanDecide(p), "notice after 20");
        Check(MilitaryRules.DeferChance(p)==80,"first delay chance");
        p.MilitaryDeferrals=1; Check(MilitaryRules.DeferChance(p)==50,"second delay");
        p.MilitaryDeferrals=2; Check(MilitaryRules.DeferChance(p)==25,"third delay");
        p.MilitaryDeferrals=3; Check(MilitaryRules.DeferChance(p)==0,"no fourth delay");
        var roster=new RosterData(); roster.FirstTeam.Add(p);
        Check(MilitaryRules.Decide(p,roster,date,MilitaryDecision.Defer).Contains("최대"),"over-limit rejection");
        MilitaryRules.Decide(p,roster,date,MilitaryDecision.Enlist);
        Check(!roster.FirstTeam.Contains(p) && roster.SecondTeam.Contains(p) && MilitaryRules.IsServing(p,date), "service removes first-team player");
        Check(MilitaryRules.TrainingDays(p,date,date.AddDays(10),10)==0,"regular service no training");
        p.MilitarySangmu=true;
        Check(MilitaryRules.TrainingDays(p,date,date.AddDays(20),20)==13,"Sangmu development");
        Check(!MilitaryRules.Finish(p,date.AddMonths(17)) && MilitaryRules.Finish(p,date.AddMonths(18)) && !MilitaryRules.IsServing(p,date.AddMonths(18)), "18 month return");
        var medal=new PlayerData { Name="대표 테스트", Age=21, MilitaryState=MilitaryDuty.Notice };
        Check(!MilitaryRules.GrantMedalExemption(medal,4,date) && MilitaryRules.GrantMedalExemption(medal,3,date) && medal.MilitaryState==MilitaryDuty.Exempt, "top-three exemption");
        Check(FAMarket.FirstGrade(2,70)=="B" && FAMarket.FirstGrade(12,10)=="B" && FAMarket.FirstGrade(1,5)=="A" && FAMarket.FirstGrade(5,70)=="C", "FA rank mismatch rule");

        var session=new GameSession(); var market=session.FreeAgents; var buyer=session.Trades.Clubs[0];
        var active=session.Roster.FirstTeam.First(x=>!x.IsForeignPlayer);
        active.MilitaryState=MilitaryDuty.Notice;
        MilitaryRules.Decide(active,session.Roster,date,MilitaryDecision.Enlist);
        Check(!market.ProtectionPool().Contains(active),"military excluded from protection pool");
        var candidate=new FACandidate { Player=new PlayerData {Name="보상 계약 테스트",Age=30,PrimaryPosition="1B"},
            Grade="B", PreviousSalaryEok=5f, Origin=null, Asking=new FAOffer {Years=3,SalaryEok=5f,BonusEok=1f} };
        market.Candidates.Add(candidate);
        var protection=market.RecommendedProtection(candidate,buyer);
        var available=market.ProtectionPool(buyer).Where(x=>!protection.Contains(x)).ToList();
        Check(available.Count>0,"unprotected candidates available");
        float buyerCash=buyer.CashEok, ownCash=session.Finance.CashEok;
        var complete=typeof(FAMarket).GetMethod("Complete",BindingFlags.Instance|BindingFlags.NonPublic);
        complete.Invoke(market,new object[]{date,session.ClubName,candidate,buyer,candidate.Asking,protection});
        Check(market.PendingCompensations.Count==1 && Near(buyer.CashEok,buyerCash-11f) && Near(session.Finance.CashEok,ownCash),"manual compensation escrow");
        Check(market.PendingCompensations[0].EligiblePlayers.All(x=>x.FACompensationReserved) &&
            protection.All(x=>!x.FACompensationReserved),"only unprotected players reserved");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(session),GameSaveStore.FormatVersion);
        var restoredMarket=restored.FreeAgents; var pending=restoredMarket.PendingCompensations.Single();
        var chosen=pending.EligiblePlayers.First();
        Check(pending.Buyer.Roster.FirstTeam.Contains(chosen)||pending.Buyer.Roster.SecondTeam.Contains(chosen),"pending candidate shared reference");
        Check(restored.Roster.SecondTeam.Any(x=>x.Name==active.Name&&MilitaryRules.IsServing(x,date)),"military state roundtrip");
        Check(restoredMarket.ResolveCompensation(pending,chosen,date)==null &&
            restoredMarket.PendingCompensations.Count==0 && !chosen.FACompensationReserved &&
            RosterManagement.Players(restored.Roster).Contains(chosen) && Near(restored.Finance.CashEok,ownCash+5f) &&
            Near(pending.Buyer.CashEok,buyerCash-6f),"manual player compensation and escrow refund");
        Check(restoredMarket.ResolveCompensation(pending,null,date)!=null,"no duplicate compensation");
        var old=GameSaveStore.Decode(GameSaveStore.EncodeV24ForTest(new GameSession()),24);
        Check(old.FreeAgents.PendingCompensations.Count==0&&RosterManagement.Players(old.Roster).All(x=>x.MilitaryState!=MilitaryDuty.Unassigned),"v24 migration");
        Debug.Log("Military service, medal exemptions, FA grades, protection, compensation and save migration passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Player Special Skills")]
    public static void RunSpecialSkills()
    {
        var hitter = new PlayerData { Type = PlayerType.Batter, BatSide = "좌", Contact = 75, Power = 80, Athleticism = 75 };
        var pitcher = new PlayerData { Type = PlayerType.Pitcher, ThrowHand = "좌", PrimaryPosition = "CP", Stuff = 80 };
        PlayerSkillRules.Boost Bat(int inning = 1, int lead = 0, bool stronger = false, bool rival = false, bool ace = false) =>
            PlayerSkillRules.Batting(hitter, pitcher, inning, lead, stronger, rival, ace);
        PlayerSkillRules.Boost Pitch(int inning = 1, int lead = 0, bool stronger = false, bool rival = false, bool closer = false) =>
            PlayerSkillRules.Pitching(pitcher, hitter, inning, lead, stronger, rival, closer);
        Check(Bat().Power == 0 && Pitch().Stuff == 0, "no special skill baseline");
        pitcher.SpecialSkills = PlayerSpecialSkill.LeftBatterKiller;
        Check(Pitch().Stuff == 5 && Pitch().Command == 5, "left hitter");
        hitter.BatSide = "양";
        Check(Pitch().Stuff == 0, "switch hitter bats right against LHP");
        pitcher.ThrowHand = "우";
        Check(Pitch().Stuff == 5, "switch hitter bats left against RHP");
        hitter.BatSide = "우";
        Check(Pitch().Stuff == 0, "right hitter");
        hitter.SpecialSkills = PlayerSpecialSkill.LeftPitcherKiller;
        Check(Bat().Contact == 0, "right pitcher");
        pitcher.ThrowHand = "좌";
        Check(Bat().Contact == 5 && Bat().Power == 5 && Bat().Discipline == 5, "left pitcher");
        hitter.SpecialSkills = pitcher.SpecialSkills = PlayerSpecialSkill.LoneAce;
        Check(Bat(lead: -1).Power == 4 && Pitch(lead: -1).Stuff == 4 && Bat(lead: 0).Power == 0 && Pitch(lead: 1).Stuff == 0, "trailing only");
        hitter.SpecialSkills = pitcher.SpecialSkills = PlayerSpecialSkill.GiantKiller;
        Check(Bat(stronger: true).Contact == 4 && Pitch(stronger: true).Stuff == 4 && Bat().Power == 0, "higher-ranked opponent");
        hitter.SpecialSkills = PlayerSpecialSkill.AceKiller;
        Check(Bat(ace: true).Contact == 5 && Bat().Contact == 0, "actual ace starter only");
        hitter.SpecialSkills = pitcher.SpecialSkills = PlayerSpecialSkill.RivalrySpirit;
        Check(Bat(rival: true).Power == 4 && Pitch(rival: true).Stuff == 4 && Pitch().Stuff == 0, "rival only");
        hitter.SpecialSkills = PlayerSpecialSkill.Slugger;
        Check(Bat().Power == 7 && Bat().Contact == 0, "slugger");
        hitter.SpecialSkills = pitcher.SpecialSkills = PlayerSpecialSkill.Superstar;
        Check(Bat(7, -2).Power == 5 && Pitch(9, 2).Stuff == 5 && Bat(6, 0).Power == 0 && Pitch(7, 3).Stuff == 0, "late close superstar");
        hitter.SpecialSkills = PlayerSpecialSkill.SprayHitter;
        Check(Bat().Contact == 5 && Bat().Discipline == 2 && Bat().Power == 0, "spray hitter");
        hitter.SpecialSkills = PlayerSpecialSkill.LaserThrow;
        Check(Near(PlayerSkillRules.LaserAdvance(hitter, "RF"), .05f) && Near(PlayerSkillRules.LaserSteal(hitter, "C"), .06f)
            && Near(PlayerSkillRules.LaserDoublePlay(hitter, "SS"), .025f) && PlayerSkillRules.LaserAdvance(hitter, "DH") == 0
            && PlayerSkillRules.LaserSteal(hitter, "RF") == 0, "laser actual position");
        pitcher.SpecialSkills = PlayerSpecialSkill.Closer;
        Check(Pitch(9, 2, closer: true).Stuff == 7 && Pitch(9, 2).Stuff == 0, "actual closer assignment");
        hitter.SpecialSkills = PlayerSpecialSkill.LoneAce | PlayerSpecialSkill.GiantKiller | PlayerSpecialSkill.RivalrySpirit | PlayerSpecialSkill.Superstar | PlayerSpecialSkill.Slugger;
        Check(Bat(9, -1, true, true).Power == 12 && Bat(9, -1, true, true).Contact == 12 && hitter.Power == 80 && pitcher.Stuff == 80, "stack cap and immutable ratings");

        // New match context, real rate calculations, grade scaling, and no base-stat mutation.
        hitter.SpecialSkills = PlayerSpecialSkill.ChanceMaker | PlayerSpecialSkill.PinchHitSpecialist;
        pitcher.SpecialSkills = PlayerSpecialSkill.CrisisManager | PlayerSpecialSkill.BullpenHeart;
        Check(Bat().Contact == 0 && Pitch().Stuff == 0, "new situational skills inactive without context");
        Check(PlayerSkillRules.Batting(hitter,pitcher,5,0,false,false,false,scoringPosition:true).Contact == 5, "runner on second or third");
        Check(PlayerSkillRules.Batting(hitter,pitcher,8,0,false,false,false,pinchHit:true).Power == 6, "first pinch-hit plate appearance");
        Check(PlayerSkillRules.Pitching(pitcher,hitter,5,0,false,false,false,scoringPosition:true).Stuff == 5, "pitcher in scoring-position crisis");
        Check(PlayerSkillRules.Pitching(pitcher,hitter,7,0,false,false,false,middleRelief:true).Command == 5 &&
            PlayerSkillRules.Pitching(pitcher,hitter,9,2,false,false,true,middleRelief:true).Command == 0, "middle relief excludes closing assignment");
        hitter.SpecialSkills = PlayerSpecialSkill.RightPitcherKiller;
        pitcher.SpecialSkills = PlayerSpecialSkill.RightBatterKiller;
        pitcher.ThrowHand = "우"; hitter.BatSide = "우";
        Check(Bat().Contact == 5 && Pitch().Stuff == 5, "right-handed matchups");
        hitter.BatSide = "양"; Check(Pitch().Stuff == 0, "switch hitter bats left against right pitcher");
        pitcher.ThrowHand = "좌"; Check(Bat().Contact == 0 && Pitch().Stuff == 5, "right batting side against left pitcher");

        hitter.SpecialSkills = PlayerSpecialSkill.WalkMachine | PlayerSpecialSkill.ContactHitter;
        pitcher.SpecialSkills = PlayerSpecialSkill.None;
        Check(Near(PlateAppearanceModel.WalkChance(70,70,1,hitter,pitcher), .1072f) &&
            Near(PlateAppearanceModel.StrikeoutChance(70,70,70,hitter,pitcher), .1716f), "hitter rate effects");
        pitcher.SpecialSkills = PlayerSpecialSkill.CommandMaster | PlayerSpecialSkill.StrikeoutMachine;
        Check(Near(PlateAppearanceModel.WalkChance(70,70,1,hitter,pitcher), .0872f) &&
            Near(PlateAppearanceModel.StrikeoutChance(70,70,70,hitter,pitcher), .1966f), "opposing equal skills cancel");
        hitter.SpecialSkills = PlayerSpecialSkill.None;
        Check(Near(PlateAppearanceModel.WalkChance(70,70,1,hitter,pitcher), .0672f) &&
            Near(PlateAppearanceModel.StrikeoutChance(70,70,70,hitter,pitcher), .2216f), "pitcher rate effects");
        PlayerSkillRules.SetGrade(pitcher, PlayerSpecialSkill.StrikeoutMachine, SpecialSkillGrade.S);
        Check(Near(PlateAppearanceModel.StrikeoutChance(70,70,70,hitter,pitcher), .2366f), "S grade scales actual strikeout chance");

        pitcher.SpecialSkills = PlayerSpecialSkill.InningsEater | PlayerSpecialSkill.GroundBallInducer;
        Check(Near(PlayerSkillRules.PitchFatigueMultiplier(pitcher), .8f) &&
            Near(PlayerSkillRules.GroundBallWeight(pitcher,"SS"), 1.25f) &&
            Near(PlayerSkillRules.GroundBallWeight(pitcher,"RF"), 1f) &&
            Near(PlayerSkillRules.GroundBallDoublePlay(pitcher), .03f), "fatigue and ground-ball model");
        hitter.SpecialSkills = PlayerSpecialSkill.BaseStealer | PlayerSpecialSkill.IronWall | PlayerSpecialSkill.Utility;
        pitcher.Control = 65; hitter.Athleticism = 60;
        Check(Near(ManagerTactics.StealSuccess(hitter,pitcher), .72f), "base-stealing success");
        Check(Near(PlayerSkillRules.FieldingBonus(hitter,"CF"),20f) && PlayerSkillRules.FieldingBonus(hitter,"DH")==0f &&
            Near(PlayerSkillRules.UtilityFit(hitter,"SS",-18f),-4.7f) && Near(PlayerSkillRules.UtilityFit(hitter,"SS",20f),20f),
            "actual fielding position and utility");
        hitter.SpecialSkills = pitcher.SpecialSkills = PlayerSpecialSkill.BigGamePlayer;
        PlayerSkillRules.SetGrade(hitter,PlayerSpecialSkill.BigGamePlayer,SpecialSkillGrade.S);
        Check(Bat().Contact == 0 && Pitch().Stuff == 0 &&
            PlayerSkillRules.Batting(hitter,pitcher,1,0,false,false,false,postseason:true).Contact == 8 &&
            PlayerSkillRules.Pitching(pitcher,hitter,1,0,false,false,false,postseason:true).Stuff == 5, "postseason only with rating grade");
        hitter.SpecialSkills = PlayerSpecialSkill.IronMan;
        PlayerSkillRules.SetGrade(hitter,PlayerSpecialSkill.IronMan,SpecialSkillGrade.S);
        Check(Near(PlayerSkillRules.InjuryMultiplier(hitter),.68f) && PlayerSkillRules.Text(hitter).Contains("금강불괴 [S]"), "high bit grade and injury reduction");

        var date = new DateTime(2027,5,1);
        var roster = new RosterData();
        var veteran = new PlayerData { Name = "멘토", Type = PlayerType.Batter, Age = 33, PrimaryPosition = "SS", ContractYears = 2,
            SpecialSkills = PlayerSpecialSkill.Mentor | PlayerSpecialSkill.FranchiseStar | PlayerSpecialSkill.BoxOfficeStar };
        var pupil = new PlayerData { Name = "후배", Type = PlayerType.Batter, Age = 22, PrimaryPosition = "SS", ContractYears = 2 };
        roster.FirstTeam.Add(veteran); roster.SecondTeam.Add(pupil);
        Check(Near(TeamCulture.TrainingFactor(roster,pupil,date,date.AddMonths(1),null),1.10f), "passive same-position mentor");
        pupil.PrimaryPosition = "CF";
        Check(Near(TeamCulture.TrainingFactor(roster,pupil,date,date.AddMonths(1),null),1f), "different position has no mentor trait bonus");
        Check(Near(PlayerSkillRules.FranchiseLoyalty(roster,date),.012f) &&
            Near(PlayerSkillRules.BoxOfficeAttendance(roster,date),.02f) && Near(PlayerSkillRules.BoxOfficeMerchandise(roster,date),1.08f), "club business trait contributions");
        veteran.Retired = true;
        Check(Near(PlayerSkillRules.FranchiseLoyalty(roster,date),0f) && Near(PlayerSkillRules.BoxOfficeMerchandise(roster,date),1f), "inactive stars do not contribute");

        var session = new GameSession();
        var players = session.Roster.FirstTeam.Concat(session.Roster.SecondTeam).ToList();
        foreach (var player in players)
        {
            var traits = player.SpecialSkills;
            var gradeBits = player.SpecialSkillGrades;
            PlayerSkillRules.Assign(player);
            Check(player.SpecialSkills == traits && player.SpecialSkillGrades == gradeBits, "deterministic initial traits and grades");
            int count = Enum.GetValues(typeof(PlayerSpecialSkill)).Cast<PlayerSpecialSkill>().Count(skill => PlayerSkillRules.Has(player, skill));
            Check(count <= 3, "max generated traits");
            if (player.IsPitcher) Check(!PlayerSkillRules.Has(player, PlayerSpecialSkill.Slugger | PlayerSpecialSkill.LaserThrow | PlayerSpecialSkill.LeftPitcherKiller | PlayerSpecialSkill.AceKiller | PlayerSpecialSkill.SprayHitter | PlayerSpecialSkill.ChanceMaker | PlayerSpecialSkill.WalkMachine | PlayerSpecialSkill.PinchHitSpecialist | PlayerSpecialSkill.BaseStealer | PlayerSpecialSkill.IronWall | PlayerSpecialSkill.RightPitcherKiller | PlayerSpecialSkill.ContactHitter | PlayerSpecialSkill.Utility), "pitcher trait eligibility");
            else Check(!PlayerSkillRules.Has(player, PlayerSpecialSkill.LeftBatterKiller | PlayerSpecialSkill.Closer | PlayerSpecialSkill.CrisisManager | PlayerSpecialSkill.InningsEater | PlayerSpecialSkill.RightBatterKiller | PlayerSpecialSkill.CommandMaster | PlayerSpecialSkill.StrikeoutMachine | PlayerSpecialSkill.GroundBallInducer | PlayerSpecialSkill.BullpenHeart), "hitter trait eligibility");
        }
        var first = players[0];
        var initial = first.SpecialSkills;
        first.SpecialSkills = PlayerSpecialSkill.Superstar | PlayerSpecialSkill.LoneAce;
        var saved = GameSaveStore.Decode(GameSaveStore.Encode(session), GameSaveStore.FormatVersion);
        Check(saved.Roster.FirstTeam[0].SpecialSkills == first.SpecialSkills, "v24 save trait roundtrip");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV23ForTest(session), 23);
        Check(legacy.Roster.FirstTeam[0].SpecialSkills == initial, "v23 migration generates stable traits");
        var graded = session.Roster.FirstTeam.First(x => !x.IsPitcher);
        graded.SpecialSkills = PlayerSpecialSkill.IronMan | PlayerSpecialSkill.BoxOfficeStar | PlayerSpecialSkill.ContactHitter;
        graded.SpecialSkillGrades = 0;
        PlayerSkillRules.SetGrade(graded, PlayerSpecialSkill.IronMan, SpecialSkillGrade.S);
        PlayerSkillRules.SetGrade(graded, PlayerSpecialSkill.BoxOfficeStar, SpecialSkillGrade.A);
        PlayerSkillRules.SetGrade(graded, PlayerSpecialSkill.ContactHitter, SpecialSkillGrade.C);
        int gradedIndex = session.Roster.FirstTeam.IndexOf(graded);
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(session),GameSaveStore.FormatVersion).Roster.FirstTeam[gradedIndex];
        Check(restored.SpecialSkills == graded.SpecialSkills && restored.SpecialSkillGrades == graded.SpecialSkillGrades &&
            PlayerSkillRules.Grade(restored, PlayerSpecialSkill.IronMan) == SpecialSkillGrade.S, "v36 packed grade save roundtrip");
        graded.SpecialSkills = PlayerSpecialSkill.SprayHitter;
        PlayerSkillRules.SetGrade(graded, PlayerSpecialSkill.SprayHitter, SpecialSkillGrade.S);
        var old35 = GameSaveStore.Decode(GameSaveStore.EncodeV35ForTest(session),35).Roster.FirstTeam[gradedIndex];
        Check(old35.SpecialSkills == PlayerSpecialSkill.SprayHitter && PlayerSkillRules.Grade(old35,PlayerSpecialSkill.SprayHitter) == SpecialSkillGrade.B, "v35 legacy B grade");
        Debug.Log("31 special skills, rate/context effects, grades, eligibility, stacking cap and save migration passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Skill Learning Events")]
    public static void RunSkillLearning()
    {
        var player = new PlayerData { Name = "학습 검사", Type = PlayerType.Batter, PrimaryPosition = "SS" };
        var five = new[] { PlayerSpecialSkill.Slugger, PlayerSpecialSkill.WalkMachine, PlayerSpecialSkill.ChanceMaker,
            PlayerSpecialSkill.Utility, PlayerSpecialSkill.IronWall };
        for(int i=0;i<five.Length;i++)
            Check(PlayerSkillRules.TryLearn(player,five[i],SpecialSkillGrade.C) && PlayerSkillRules.Count(player)==i+1,"five-slot acquisition " + i);
        Check(!PlayerSkillRules.TryLearn(player,PlayerSpecialSkill.Superstar,SpecialSkillGrade.S) &&
            !PlayerSkillRules.TryLearn(player,PlayerSpecialSkill.Slugger,SpecialSkillGrade.S) &&
            PlayerSkillRules.Grade(player,PlayerSpecialSkill.Slugger)==SpecialSkillGrade.C,"sixth trait and duplicate rejected");
        Check(!PlayerSkillRules.TryLearn(new PlayerData { Type = PlayerType.Pitcher },PlayerSpecialSkill.Slugger,SpecialSkillGrade.B),"role legality");

        // Isolate a real recorded month: no fabricated awards for unplayed games,
        // one successful discovery at most, no repeat on the same date.
        var sim = new GameSession();
        var p = sim.Roster.FirstTeam.First(x=>!x.IsPitcher);
        p.SpecialSkills=PlayerSpecialSkill.None; p.SpecialSkillGrades=0; p.MilitaryState=MilitaryDuty.Exempt; p.ContractYears=2;
        var april = new DateTime(2027,4,1); var may = april.AddMonths(1);
        SkillLearningEvents.Advance(sim,april,may);
        Check(PlayerSkillRules.Count(p)==0,"no event on unplayed games");
        var games = sim.League.Current.Schedule.Where(g=>g.Involves(0) && g.Date.Month==4).Take(12).ToList();
        Check(games.Count==12,"monthly record fixture");
        foreach (var game in games)
        {
            game.Played=true;
            var batters = game.Home.Id==0 ? game.HomeBatters : game.AwayBatters;
            batters.Add(new BattingLine { Player=p, Position=p.PrimaryPosition, PA=5, AB=4, H=2, HR=1, BB=1, RBI=2 });
        }
        // The outcome is reproducible for each seed; try distinct fixture identities
        // to exercise the rare-success branch without using the match random stream.
        for(int i=0;i<300 && PlayerSkillRules.Count(p)==0;i++)
        {
            p.Name="습득 테스트"+i;
            SkillLearningEvents.Advance(sim,april,may);
        }
        Check(PlayerSkillRules.Count(p)==1 && sim.Clubhouse.History.Count(e=>e.Player==p && e.Kind==SkillLearningEvents.EventKind)==1,
            "actual monthly performance event");
        var learned = p.SpecialSkills;
        SkillLearningEvents.Advance(sim,april,may);
        Check(p.SpecialSkills==learned && sim.Clubhouse.History.Count(e=>e.Player==p && e.Kind==SkillLearningEvents.EventKind)==1,
            "duplicate monthly processing");
        Check(SkillLearningEvents.RecentHistory(sim,p).Contains("특수능력 습득 이력"),"player history");

        // Persist an acquisition in a fresh valid session without changing the graph schema.
        var saved = new GameSession(); var date=saved.Calendar.CurrentDate;
        var learner=saved.Roster.FirstTeam.First(x=>!x.IsPitcher);
        learner.SpecialSkills=PlayerSpecialSkill.None; learner.SpecialSkillGrades=0; learner.MilitaryState=MilitaryDuty.Exempt; learner.ContractYears=2;
        Check(SkillLearningEvents.TryAward(saved,learner,0,date,PlayerSpecialSkill.WalkMachine,SpecialSkillGrade.A,"테스트 훈련 성과"),"event grant");
        Check(!SkillLearningEvents.TryAward(saved,learner,0,date,PlayerSpecialSkill.Slugger,SpecialSkillGrade.B,"중복 검사"),"one event per month");
        saved.Newsroom.Synchronize(saved,date);
        Check(saved.Newsroom.Articles.Any(n=>n.Player==learner && n.Headline.Contains(SkillLearningEvents.EventKind)),"event reaches news");
        int index=saved.Roster.FirstTeam.IndexOf(learner);
        var loaded=GameSaveStore.Decode(GameSaveStore.Encode(saved));
        var restored=loaded.Roster.FirstTeam[index];
        Check(PlayerSkillRules.Grade(restored,PlayerSpecialSkill.WalkMachine)==SpecialSkillGrade.A &&
            loaded.Clubhouse.History.Any(e=>e.Player==restored && e.Kind==SkillLearningEvents.EventKind) &&
            !SkillLearningEvents.TryAward(loaded,restored,0,date,PlayerSpecialSkill.Slugger,SpecialSkillGrade.B,"재로딩 검사"),"skill, grade, history and dedup survive load");
        Debug.Log("Five skill slots, repeated mentoring, monthly discovery, news and save persistence passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/FA Contract Window")]
    public static void RunFAContractWindow()
    {
        const int year = 2027;
        var deadline = FAMarket.DeadlineDate(year);
        var opening = deadline.AddDays(1);
        var nextWindow = FAMarket.OpeningDate(year);
        Check(FAMarket.IsOpen(new DateTime(year, 1, 1)) &&
            FAMarket.IsOpen(new DateTime(year, 2, 1)) && FAMarket.IsOpen(deadline) &&
            FAMarket.IsOpen(nextWindow) && FAMarket.IsOpen(nextWindow.AddMonths(1)), "FA offseason window");
        Check(!FAMarket.IsOpen(opening) && !FAMarket.IsOpen(new DateTime(year, 7, 1)) &&
            !FAMarket.IsOpen(new DateTime(year, 10, 1)) && !FAMarket.IsOpen(nextWindow.AddDays(-1)), "FA season and postseason closed");
        var calendar = new SeasonCalendar(year);
        Check(calendar.GetSchedule(year).Single(m => m.Phase == SeasonPhase.FADeadline).Date == deadline, "FA calendar deadline");
        while (calendar.CurrentDate < deadline)
            calendar.AdvanceThrough(opening);
        Check(calendar.CurrentDate == deadline && calendar.GetNextTurn().Date == opening, "fast progress cannot skip FA deadline");

        var session = new GameSession();
        var market = session.FreeAgents;
        market.Candidates.Clear();
        // Use players already removed from their old roster, as in a real FA declaration.
        FACandidate DeclareForTest(TradeClub origin)
        {
            var roster = origin == null ? session.Roster : origin.Roster;
            var p = roster.FirstTeam.First(x => !x.IsForeignPlayer);
            roster.FirstTeam.Remove(p);
            p.ContractYears = 0;
            var c = new FACandidate { Player = p, Origin = origin, Grade = "C", PreviousSalaryEok = 1f,
                Asking = new FAOffer { Years = 2, SalaryEok = 1f, BonusEok = 1f }, Preference = "원소속 선호" };
            market.Candidates.Add(c);
            return c;
        }
        var own = DeclareForTest(null);
        var offer = new FAOffer { Years = 2, SalaryEok = 10f, BonusEok = 10f };
        var none = Array.Empty<PlayerData>();
        float cash = session.Finance.CashEok;
        int history = market.History.Count;
        foreach (var date in new[] { opening, opening.AddDays(1), new DateTime(year, 10, 1), nextWindow.AddDays(-1) })
        {
            Check(market.Review(date, own, offer, none, 70, session.Difficulty) == FAMarket.ClosedMessage, "closed review rejected");
            Check(market.Sign(date, session.ClubName, own, offer, none, 70, session.Difficulty) == FAMarket.ClosedMessage, "closed signing rejected");
            Check(market.BestRivalBid(date, own) == null, "closed rival offers");
            market.Advance(date, session.ClubName);
            Check(market.Candidates.Contains(own) && own.Player.ContractYears == 0 &&
                market.History.Count == history && Near(session.Finance.CashEok, cash) &&
                !RosterManagement.Players(session.Roster).Contains(own.Player), "closed market leaves contracts and finances unchanged");
        }
        Check(market.Sign(deadline, session.ClubName, own, offer, none, 70, session.Difficulty) == null &&
            session.Roster.FirstTeam.Contains(own.Player) && own.Player.ContractYears == 2 &&
            market.History.Count == history + 1 && !market.Candidates.Contains(own), "player may sign on last day");

        var buyer = session.Trades.Clubs[0];
        buyer.PayrollBudgetEok = 10000f;
        buyer.CashEok = 320f;
        var ai = DeclareForTest(buyer);
        Check(market.BestRivalBid(deadline, ai) != null, "eligible rival bidder on deadline");
        market.Advance(deadline, session.ClubName);
        Check(!market.Candidates.Contains(ai) && ai.Player.ContractYears > 0 &&
            market.History.Count == history + 2 && market.History.Last().Date == deadline, "AI signs before opening");
        var remaining = DeclareForTest(buyer);
        market.Advance(opening, session.ClubName);
        Check(market.Candidates.Contains(remaining) && remaining.Player.ContractYears == 0 &&
            market.History.Count == history + 2, "AI cannot sign from opening day");
        Debug.Log("FA contract window, signing deadline, closed-market guards and AI signing passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Bullpen Recovery")]
    public static void RunBullpenRecovery()
    {
        var s = new GameSession();
        var p = s.Roster.FirstTeam.First(x => x.IsPitcher && x.PrimaryPosition=="RP");
        p.Stamina=70; p.Recovery=70; p.SpecialSkills=PlayerSpecialSkill.None;
        var day = new DateTime(s.League.Current.Year,7,1);
        s.League.RecentPitchWorkload[p] = new System.Collections.Generic.List<PitchWork>
        {
            new PitchWork { Date=day, Pitches=20 },
            new PitchWork { Date=day.AddDays(1), Pitches=20 },
            new PitchWork { Date=day.AddDays(2), Pitches=20 },
            new PitchWork { Date=day.AddDays(3), Pitches=0 }
        };
        var league=s.League;
        float fresh=league.Wear(p,day,out int n0);
        float one=league.Wear(p,day.AddDays(1),out int n1);
        float two=league.Wear(p,day.AddDays(2),out int n2);
        float three=league.Wear(p,day.AddDays(3),out int n3);
        float rested=league.Wear(p,day.AddDays(4),out int restDays);
        Check(n0==0&&n1==1&&n2==2&&n3==3&&restDays==0&&Near(fresh,0f)&&
            Near(one,25.2f)&&Near(two,52.6f)&&Near(three,77f)&&rested<two&&
            Near(league.Wear(p,day.AddDays(8)),0f), "Consecutive workload, zero-pitch exclusion and rest recovery");
        Check(!league.BullpenRestRecommended(p,day.AddDays(1))&&
            league.BullpenRestRecommended(p,day.AddDays(2)), "Rest recommendation");
        int Limit(float wear) => PlateAppearanceModel.PitchChangeLimit(false,70,wear,0,1,1,1);
        float Penalty(float wear) => PlateAppearanceModel.PitchFatiguePenalty(0,false,70,wear,1,1);
        Check(Limit(fresh)>Limit(one)&&Limit(one)>Limit(two)&&Limit(two)>Limit(three)&&Limit(rested)>Limit(three)&&
            Penalty(fresh)<Penalty(one)&&Penalty(one)<Penalty(two)&&Penalty(two)<Penalty(three),
            "Consecutive games reduce available pitch count and first-pitch ratings");
        Check(PlateAppearanceModel.BullpenUsageTier(one,1,false,false)==0&&
            PlateAppearanceModel.BullpenUsageTier(two,2,false,false)==1&&
            PlateAppearanceModel.BullpenUsageTier(three,3,true,true)==2&&
            PlateAppearanceModel.BullpenUsageTier(35,2,true,true)==0, "Eligible, rest, emergency and recovered closer tiers");
        Check(InjuryData.PitcherExposure(p,20,three)>InjuryData.PitcherExposure(p,20,fresh), "Recent workload increases injury exposure");
        p.Recovery=90;
        Check(league.Wear(p,day.AddDays(3))<three, "Higher recovery reduces effective wear");
        p.Recovery=70;
        Check(p.Stamina==70&&Near(league.Wear(p,day.AddDays(3)),three), "No permanent stamina loss");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(s),GameSaveStore.FormatVersion);
        var arm=restored.Roster.FirstTeam.First(x=>x.JerseyNumber==p.JerseyNumber);
        Check(Near(restored.League.Wear(arm,day.AddDays(3),out int savedStreak),three)&&savedStreak==3,
            "Consecutive workload persists through save/load");
        Debug.Log("Bullpen workload, recovery, usage, injury and save tests passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Advanced Analytics")]
    public static void Run()
    {
        RunSpecialSkills();
        RunSkillLearning();
        RunMilitaryAndCompensation();
        RunPlayerHonors();
        RunFAContractWindow();
        RunBullpenRecovery();
        var b = new BattingLine { PA = 115, AB = 100, H = 30, Doubles = 6, Triples = 1, HR = 3, K = 20, BB = 12, HBP = 1, SF = 2 };
        Check(Near(LeagueAnalytics.Iso(b), .17f), "ISO");
        Check(Near(LeagueAnalytics.Babip(b), 27f / 79f), "BABIP");
        Check(Near(LeagueAnalytics.PerNine(10, 30), 9f), "K/9");
        Check(LeagueAnalytics.Babip(new BattingLine()) == 0f, "empty denominator");
        var neutral = PlateAppearanceModel.ContactHits(.184f, .082f, .008f, .027f, 70, 70, 13, 68, 0, false, .046f, .005f);
        Check(Near(neutral.Single + neutral.Double + neutral.Triple, .699f * .2896f), "conditional contact baseline");
        var highContact = PlateAppearanceModel.ContactHits(.184f, .082f, .008f, .027f, 90, 70, 13, 68, 0, false, .046f, .005f);
        var highStuff = PlateAppearanceModel.ContactHits(.184f, .082f, .008f, .027f, 70, 90, 13, 68, 0, false, .046f, .005f);
        Check(Near(highContact.Single + highContact.Double + highContact.Triple, .699f * .3326f) &&
            Near(highStuff.Single + highStuff.Double + highStuff.Triple, .699f * .2496f), "contact and effective stuff BABIP slopes");
        var neutralHitter = new PlayerData { SpecialSkills = PlayerSpecialSkill.None };
        var neutralPitcher = new PlayerData { SpecialSkills = PlayerSpecialSkill.None };
        float K(float stuff, float contact, float discipline) => PlateAppearanceModel.StrikeoutChance(stuff,contact,discipline,neutralHitter,neutralPitcher);
        float BB(float discipline, float command) => PlateAppearanceModel.WalkChance(discipline,command,1f,neutralHitter,neutralPitcher);
        Check(Near(K(70,70,70),.1966f) && Near(BB(70,70),.0872f) &&
            Near(K(70,70,70)-K(70,90,70),.040f) &&
            Near(K(90,70,70)-K(70,70,70),.060f) &&
            Near(K(70,70,70)-K(70,70,90),.020f) &&
            Near(BB(90,70)-BB(70,70),.036f) && Near(BB(70,70)-BB(70,90),.042f),
            "neutral rates and contact/stuff/discipline/command slopes");
        Check(Near(PlateAppearanceModel.EffectiveStuff(90,70),82f) &&
            Near(PlateAppearanceModel.EffectiveStuff(70,90),78f) &&
            Near(PlateAppearanceModel.HomeRunChance(70,70,1f),.0229f) &&
            Near(PlateAppearanceModel.HomeRunChance(90,70,1f),.0439f) &&
            Near(PlateAppearanceModel.HomeRunChance(70,90,1f),.0079f) &&
            Near(PlateAppearanceModel.DoubleWeight(70,70,1f),.046f) &&
            Near(PlateAppearanceModel.DoubleWeight(70,90,1f),.052f), "velocity, power and extra-base hit weights");
        Check(Near(PlateAppearanceModel.StaminaWearFactor(70),1f) &&
            Near(PlateAppearanceModel.StaminaWearFactor(90),.78f) &&
            PlateAppearanceModel.StaminaWearFactor(50)>1f, "stamina-dependent recovery");
        foreach (bool isStarter in new[] { true, false })
        {
            int pitches = isStarter ? 90 : 28;
            float Fatigue(int stamina, float wear) => PlateAppearanceModel.PitchFatiguePenalty(pitches, isStarter, stamina, wear, 1f, 1f);
            Check(Near(Fatigue(70,40f),(pitches-(isStarter?58:16))*.11f+40f*(isStarter?.025f:.095f)) &&
                Fatigue(90,40f*PlateAppearanceModel.StaminaWearFactor(90)) < Fatigue(70,40f) &&
                Fatigue(50,40f*PlateAppearanceModel.StaminaWearFactor(50)) > Fatigue(70,40f),
                "neutral fatigue and stamina-dependent pitching performance");
            Check(Near(PlateAppearanceModel.BasePitchLimit(isStarter,70,0,0),isStarter?87f:29f) &&
                PlateAppearanceModel.BasePitchLimit(isStarter,90,0,0)>PlateAppearanceModel.BasePitchLimit(isStarter,70,0,0) &&
                PlateAppearanceModel.BasePitchLimit(isStarter,50,0,0)<PlateAppearanceModel.BasePitchLimit(isStarter,70,0,0),
                "stamina-dependent pitch limit");
            int Limit(int stamina, float wear, float load, float patience = 1f, float skill = 1f) =>
                PlateAppearanceModel.PitchChangeLimit(isStarter, stamina, wear, load, patience, 1f, skill);
            Check(Limit(70,0,0)==(isStarter?87:29) &&
                Limit(90,0,0)>Limit(70,0,0) && Limit(50,0,0)<Limit(70,0,0), "Actual pitch change threshold follows stamina");
            Check(Limit(70,40,0)<Limit(70,0,0) && Limit(70,0,40)<Limit(70,0,0),
                "Previous appearances and chronic load shorten the outing");
            Check(Limit(70,0,0,1f,.8f)>Limit(70,0,0) &&
                Limit(99,0,0,1.18f,.8f)<=(isStarter?112:40), "InningsEater remains useful without exceeding actual pitch limit");
        }
        var strong = PlateAppearanceModel.ContactHits(.075f, .035f, .008f, .007f, 99, 30, -18, 99, .012f, true, .085f, .012f);
        Check(strong.Single >= 0 && strong.Double >= 0 && strong.Triple >= 0 &&
            strong.Single + strong.Double + strong.Triple <= .875f, "probability bound");
        Check(PlateAppearanceModel.ExtraBaseChance(.42f, 90, 2) > PlateAppearanceModel.ExtraBaseChance(.42f, 50, 0) &&
            PlateAppearanceModel.DoublePlayChance(90, 90, 13) < PlateAppearanceModel.DoublePlayChance(50, 50, 13), "runner speed");
        var session = new GameSession();
        var season = session.League.Current;
        var july=new DateTime(2027,7,15);
        Check(ParkWeatherModel.RegionForCity("서울")==WeatherRegion.Capital&&ParkWeatherModel.RegionForCity("창원")==WeatherRegion.Busan&&
            ParkWeatherModel.RegionForCity("대구")==WeatherRegion.Daegu&&ParkWeatherModel.RegionForCity("광주")==WeatherRegion.Jeolla&&
            ParkWeatherModel.RegionForCity("대전")==WeatherRegion.Chungcheong,"five weather regions");
        var environments=session.League.Clubs.Select(c=>ParkWeatherModel.Create(c,session.Facilities,july)).ToList();
        Check(environments.Select(x=>x.Region).Distinct().Count()==5&&environments.Select(x=>x.ParkHR).Distinct().Count()>5,"stadium identity and regional weather");
        var dome=environments.Single(x=>x.Dome);
        Check(Near(dome.ParkHR,dome.EffectiveHR)&&Near(dome.ParkRuns,dome.EffectiveRuns)&&Near(dome.FatigueFactor,1f),"dome weather insulation");
        var repeat=ParkWeatherModel.Create(session.League.Clubs[0],session.Facilities,july);
        Check(Near(repeat.TemperatureC,environments[0].TemperatureC)&&Near(repeat.EffectiveRuns,environments[0].EffectiveRuns),"deterministic weather");
        Check(Near(ParkWeatherModel.Create(session.League.Clubs[0],session.Facilities,july,true).ParkRuns,1f),"futures neutral park");
        var moved=new GameSession();
        moved.Facilities.Venues.Add(new VenueProject{City="대전",Name="대전 신구장",Start=july.AddYears(-2),Finish=july});
        var oldPark=ParkWeatherModel.Create(moved.League.Clubs[0],moved.Facilities,july.AddDays(-1));
        var newPark=ParkWeatherModel.Create(moved.League.Clubs[0],moved.Facilities,july);
        Check(oldPark.City=="서울"&&newPark.Region==WeatherRegion.Chungcheong&&Near(newPark.ParkRuns,1f),"dated venue relocation");
        var empty = new LeagueAnalytics(season);
        Check(empty.Fip(new PitchingLine()) == 0f && empty.WrcPlus(new BattingLine()) == 0, "empty season");
        var emptyWar = new LeagueWarModel(season, empty);
        Check(!emptyWar.HasLeagueSample && Near(emptyWar.War(new SeasonPlayerRecord()), 0f) &&
            emptyWar.RunsPerWin > 0f && emptyWar.ReplacementWrcPlus("C") < emptyWar.ReplacementWrcPlus("DH"),
            "WAR empty season / replacement targets");
        var simulate = typeof(LeagueSimulation).GetMethod("Simulate", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var game in season.Schedule.Where(g => g.Involves(0)).Take(12))
        {
            simulate.Invoke(session.League, new object[] { game, 11 });
            season.ApplyResult(game);
            Check(!game.Forfeit, "initial roster playable");
            Check(game.Environment!=null&&game.Environment.EffectiveRuns>.5f&&game.Environment.EffectiveRuns<1.5f,"game environment snapshot");
            Check(game.AwayBatters.Concat(game.HomeBatters).All(b=>Near(b.ParkRunDelta,b.PA*(game.Environment.EffectiveRuns-1f))),"actual batter park exposure");
            Check(game.AwayPitchers.Concat(game.HomePitchers).All(p=>Near(p.ParkHrOutDelta,p.Outs*(game.Environment.EffectiveHR-1f))),"actual pitcher park exposure");
            void Side(System.Collections.Generic.List<BattingLine> bats, System.Collections.Generic.List<PitchingLine> opponents, int runs)
            {
                Check(bats.Sum(x => x.R) == runs && opponents.Sum(x => x.R) == runs, "run conservation");
                Check(bats.Sum(x => x.H) == opponents.Sum(x => x.H) && bats.Sum(x => x.HR) == opponents.Sum(x => x.HR)
                    && bats.Sum(x => x.K) == opponents.Sum(x => x.K) && bats.Sum(x => x.BB) == opponents.Sum(x => x.BB)
                    && bats.Sum(x => x.HBP) == opponents.Sum(x => x.HBP), "opposing totals");
                Check(bats.All(x => x.PA == x.AB + x.BB + x.HBP + x.SF + x.SH && x.Singles >= 0), "plate appearances");
            }
            Side(game.AwayBatters, game.HomePitchers, game.AwayRuns);
            Side(game.HomeBatters, game.AwayPitchers, game.HomeRuns);
            void Defense(System.Collections.Generic.List<BattingLine> defenders, System.Collections.Generic.List<BattingLine> opponents)
            {
                Check(defenders.Where(x => x.Position == "DH").All(x => x.Defense == null), "DH gets no defense");
                var totalFielding = new FieldingLine();
                foreach (var f in defenders.Where(x=>x.Defense != null).Select(x=>x.Defense))
                {
                    Check(f.Converted >= 0 && f.Converted <= f.Chances && f.ExpectedOuts >= 0 &&
                        f.ExpectedOuts <= f.Chances + .0001f && f.SecondarySuccesses <= f.SecondaryChances, "fielding opportunity bounds");
                    totalFielding.Add(f);
                }
                Check(totalFielding.Chances - totalFielding.Converted == opponents.Sum(x => x.H - x.HR), "every non-HR hit has a missed fielding opportunity");
            }
            Defense(game.AwayBatters,game.HomeBatters);
            Defense(game.HomeBatters,game.AwayBatters);
        }
        var analytics = new LeagueAnalytics(season);
        var total = new PitchingLine();
        foreach (var record in season.Players.Values) total.Add(record.Pitching);
        Check(total.Outs > 0 && Near(analytics.Fip(total), total.ERA), "league FIP calibration");
        var aggregate = new BattingLine();
        foreach (var record in season.Players.Values) aggregate.Add(record.Batting);
        Check(analytics.WrcPlus(aggregate) == 100, "league wRC+ baseline");
        Check(Near(analytics.ParkAdjustedFip(total),total.ERA),"park adjusted league FIP remains centered");
        var hitterA=new BattingLine{PA=600,AB=550,H=160,HR=20,BB=50,ParkRunDelta=-60};
        var hitterB=new BattingLine{PA=600,AB=550,H=160,HR=20,BB=50,ParkRunDelta=60};
        Check(analytics.WrcPlus(hitterA)>analytics.WrcPlus(hitterB),"same batting output pitcher park valued higher");
        var armA=new PitchingLine{Outs=300,HR=10,BB=25,K=100,ER=40,ParkHrOutDelta=-30};
        var armB=new PitchingLine{Outs=300,HR=10,BB=25,K=100,ER=40,ParkHrOutDelta=30};
        Check(analytics.ParkAdjustedFip(armB)<analytics.ParkAdjustedFip(armA),"same pitching output hitter park valued higher");
        var war = new LeagueWarModel(season, analytics);
        var all = season.Players.Values.ToList();
        Check(all.Any(LeagueWarModel.HasFielding), "actual fielding tracked");
        Check(Math.Abs(all.Sum(x => war.FieldingRuns(x))) < .001f, "fielding runs center by position");
        foreach(var r in all.Where(LeagueWarModel.HasFielding))
        {
            Check(r.FieldingByPosition != null && r.FieldingByPosition.Values.Sum(x=>x.Chances)==r.Batting.Defense.Chances &&
                r.FieldingByPosition.Values.Sum(x=>x.SecondaryChances)==r.Batting.Defense.SecondaryChances,
                "per-position aggregates conserve chances");
        }
        var good = new SeasonPlayerRecord();
        var poor = new SeasonPlayerRecord();
        foreach (var r in new[]{good,poor})
        {
            var line=new BattingLine{Position="SS",PA=100,AB=90,H=25,BB=10};
            for(int i=0;i<20;i++)line.FieldingRecord().RecordRange(i<(r==good?18:10),.70f);
            r.Batting.Add(line);r.RecordFielding("SS",line.Defense);
            r.RecordPosition("SS",27*20,100);
        }
        Check(Near(war.FieldingRuns(good)-war.FieldingRuns(poor),6f),"actual fielding outcomes create six-run difference");
        Check(Near(war.BattingWar(good)-war.BattingWar(poor),6f/war.RunsPerWin),"fielding contributes directly to WAR");
        Check(PlateAppearanceModel.IndividualFieldingFit(20,90)>PlateAppearanceModel.IndividualFieldingFit(20,50)&&
            PlateAppearanceModel.IndividualFieldingFit(20,68)>PlateAppearanceModel.IndividualFieldingFit(-18,68),"individual fielding ability");
        float totalBatterWar = all.Sum(x => war.BattingWar(x));
        float totalPitcherWar = all.Sum(x => war.PitchingWar(x));
        Check(Math.Abs(totalBatterWar - war.ReplacementWins * LeagueWarModel.BatterShare) < .001f, "batter WAR pool calibration");
        Check(Math.Abs(totalPitcherWar - war.ReplacementWins * (1f - LeagueWarModel.BatterShare)) < .001f, "pitcher WAR pool calibration");
        Check(Near(war.ReplacementWins, 24f * (.5f - LeagueWarModel.ReplacementWinPct)), "league .294 replacement baseline");
        var catcher = new SeasonPlayerRecord();
        var dh = new SeasonPlayerRecord();
        foreach (var r in new[]{catcher,dh}) r.Batting.Add(new BattingLine { PA=600, AB=550,H=150,HR=15,BB=50 });
        catcher.RecordPosition("C",27 * LeagueSeason.GamesPerTeam,600);
        dh.RecordPosition("DH",0,600);
        Check(Near(war.PositionalRuns(catcher) - war.PositionalRuns(dh),30f) &&
            war.BattingWar(catcher)>war.BattingWar(dh),"position-adjusted WAR");
        Check(war.ReplacementWrcPlus("C") < war.ReplacementWrcPlus("DH"), "scarce position has lower replacement batting target");
        var starter = new SeasonPlayerRecord {PitchingGames=20};
        var reliever = new SeasonPlayerRecord {PitchingGames=20};
        foreach (var r in new[]{starter,reliever}) r.Pitching.Add(new PitchingLine { Outs=300, H=95,HR=10,BB=25,K=100,ER=40 });
        starter.Pitching.Starts=20;
        Check(war.PitchingWar(starter)>war.PitchingWar(reliever)&&war.ReplacementFip(true)>war.ReplacementFip(false),"pitcher role baseline");
        var zeroOut = new SeasonPlayerRecord {PitchingGames=1};
        zeroOut.Pitching.HR=1;
        Check(war.PitchingWar(zeroOut)<0f,"zero-out HR is negative WAR");
        Check(Near(war.War(starter),war.BattingWar(starter)+war.PitchingWar(starter)), "combined WAR");
        // WAR is derived from the saved aggregate fielding records.
        var loaded = GameSaveStore.Decode(GameSaveStore.Encode(session), GameSaveStore.FormatVersion);
        var restored = new LeagueAnalytics(loaded.League.Current);
        Check(Near(restored.FipConstant, analytics.FipConstant) && Near(restored.LeagueWoba, analytics.LeagueWoba), "derived statistics after load");
        var restoredWar = new LeagueWarModel(loaded.League.Current, restored);
        Check(Math.Abs(loaded.League.Current.Players.Values.Sum(x => restoredWar.War(x)) - all.Sum(x=>war.War(x))) < .001f,"WAR save round trip");
        Check(loaded.League.Current.Players.Values.Sum(x=>x.Batting.Defense?.Chances??0)==all.Sum(x=>x.Batting.Defense?.Chances??0),"fielding save round trip");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV28ForTest(session));
        Check(legacy.League.Current.Players.Values.All(x=>x.Batting.Defense==null&&x.FieldingByPosition==null),"v28 migration has no fabricated fielding history");
        Check(legacy.League.Current.Players.Values.Sum(x=>x.Batting.H)==all.Sum(x=>x.Batting.H),"v28 retains batting history");
        var savedGame=loaded.League.Current.Schedule.First(x=>x.Played);
        var originalGame=season.Schedule.First(x=>x.Played);
        Check(savedGame.Environment!=null&&Near(savedGame.Environment.EffectiveRuns,originalGame.Environment.EffectiveRuns)&&
            savedGame.Environment.City==originalGame.Environment.City,"environment save roundtrip");
        var v29=GameSaveStore.Decode(GameSaveStore.EncodeV29ForTest(session));
        Check(v29.League.Current.Schedule.Where(x=>x.Played).All(x=>x.Environment==null)&&
            v29.League.Current.Players.Values.All(x=>x.Batting.ParkRunDelta==0&&x.Pitching.ParkRunOutDelta==0&&x.Pitching.ParkHrOutDelta==0&&x.Pitching.ParkWalkOutDelta==0),"v29 migration neutral legacy exposure");
        Debug.Log("Advanced analytics, individual fielding, park-weather WAR and save round trip passed.");
    }
}
#endif


