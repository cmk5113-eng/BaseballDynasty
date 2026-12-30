using System;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEngine;

public static class BaseballDynastyCareerSmokeTest
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [MenuItem("Baseball Dynasty/Tests/Career Pay History")]
    public static void RunCareerPayHistory()
    {
        var s = new GameSession(); var date = s.Calendar.CurrentDate; int year = date.Year;
        var p = s.Roster.FirstTeam.First(x => !x.IsForeignPlayer && x.ContractYears > 0);
        p.Name = "커리어연봉검증선수"; p.SalaryEok = 4f; p.ContractYears = 3; p.SalaryEffectiveSeason = year;
        var offer = new FAOffer { Years = 3, SalaryEok = 4f, BonusEok = 6f, OptionEok = 1f };
        CareerPayHistory.RecordFA(p, date, year, s.ClubName, offer);
        var fixture = new RosterData(); fixture.FirstTeam.Add(p);
        CareerPayHistory.RecordMonth(fixture, year, 1);
        CareerPayHistory.RecordMonth(fixture, year, 1); // no double count on a repeated month
        CareerPayHistory.RecordMonth(fixture, year, 2);
        var pay = p.CareerPayYears.Single(x => x.Year == year);
        Check(pay.AnnualSalaryEok == 4f && Math.Abs(pay.PaidSalaryEok - 8f/12f) < .0001f &&
            pay.PaidMonthMask == 3, "Contract rate and posted base payroll are separate and idempotent");
        Check(p.CareerFADeals.Single().GuaranteedEok == 18f && p.CareerFADeals.Single().MaximumEok == 21f,
            "FA guaranteed and base-term maximum saved separately");
        s.FreeAgents.History.Add(new FARecord { Date = date, Headline = p.Name + " / " + s.ClubName + " 재계약",
            Detail = s.ClubName + " → " + s.ClubName + " · " + FAMarket.OfferText(offer) });
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(s));
        var saved = restored.Roster.FirstTeam.Single(x => x.Name == p.Name);
        Check(saved.CareerFADeals.Single().GuaranteedEok == 18f &&
            Math.Abs(saved.CareerPayYears.Single(x => x.Year == year).PaidSalaryEok - 8f/12f) < .0001f, "Career pay roundtrip");
        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeV52ForTest(s), 52);
        var old = legacy.Roster.FirstTeam.Single(x => x.Name == p.Name);
        Check(old.CareerFADeals.Single().MaximumEok == 21f &&
            old.CareerPayYears.Single(x => x.Year == year).PaidSalaryEok == 0f, "Legacy FA terms recover without inventing past paid salary");
    }

    [MenuItem("Baseball Dynasty/Tests/Club Achievement Progress")]
    public static void RunClubAchievementProgress()
    {
        var s = new GameSession(); int year = s.Calendar.CurrentDate.Year;
        var a = new FAOffer { Years = 2, SalaryEok = 200f, BonusEok = 100f, OptionEok = 50f };
        var b = new FAOffer { Years = 2, SalaryEok = 150f, BonusEok = 100f };
        void AddSigned(string buyer, DateTime date, FAOffer offer)
        {
            s.FreeAgents.History.Add(new FARecord { Date = date, Headline = "업적 선수 / " + buyer + " 이적",
                Detail = "원소속 → " + buyer + " · " + FAMarket.OfferText(offer) });
        }
        AddSigned(s.ClubName, new DateTime(year - 1, 12, 2), a);
        AddSigned(s.ClubName, new DateTime(year, 1, 5), b);
        AddSigned(s.Trades.Clubs[0].Name, new DateTime(year, 1, 5), a);
        AddSigned(s.ClubName, new DateTime(year, 12, 2), b);
        var saved = GameSaveStore.Decode(GameSaveStore.EncodeV53ForTest(s), 53);
        Check(saved.FreeAgents.OwnFAContractTotalEok(year) == 1000d &&
            saved.FreeAgents.OwnFAContractTotalEok(year + 1) == 400d &&
            saved.FreeAgents.BestOwnFAWindowTotalEok == 1000d && saved.FreeAgents.OwnSuperiorBids == 0,
            "Legacy FA market totals include only owner contracts, merge December and January, and do not invent bids");
        var again = GameSaveStore.Decode(GameSaveStore.Encode(saved));
        Check(again.FreeAgents.BestOwnFAWindowTotalEok == 1000d, "Achievement dollar ledger survives current save");

        var own = s.League.Clubs[0]; var rival = s.League.Clubs[1]; var other = s.League.Clubs[2];
        var date = new DateTime(year, 10, 1);
        var final = new PostseasonSeries(3, own, rival, date);
        var playoff = new PostseasonSeries(2, own, rival, date);
        var otherFinal = new PostseasonSeries(3, rival, other, date);
        final.Games.Add(new BallGame { Home=own, Away=rival, Played=true, HomeRuns=4, AwayRuns=1 });
        final.Games.Add(new BallGame { Home=rival, Away=own, Played=true, HomeRuns=1, AwayRuns=2 });
        final.Games.Add(new BallGame { Home=own, Away=rival, Played=true, HomeRuns=1, AwayRuns=3 });
        final.Games.Add(new BallGame { Home=own, Away=rival, Played=true, HomeRuns=2, AwayRuns=2 });
        final.Games.Add(new BallGame { Home=own, Away=rival, Played=false, HomeRuns=5, AwayRuns=1 });
        playoff.Games.Add(new BallGame { Home=own, Away=rival, Played=true, HomeRuns=2, AwayRuns=1 });
        var progress = ClubAchievementProgress.KoreanSeries(new[]{final,playoff,otherFinal},0);
        Check(progress.Appearances == 1 && progress.Wins == 2, "Count only own Korean Series entries and completed wins");
    }

    private static void VerifyHallReview()
    {
        var star=new PlayerData{Name="Short career star",Type=PlayerType.Batter,IsForeignPlayer=true,Age=32,Retired=true};
        var victor=new CareerTotals{Player=star,Seasons=7,BattingGames=969};
        victor.Batting.H=1703;victor.Batting.HR=215;victor.Batting.PA=4819;
        var review=HallReviewContext.Assess(victor,new[]{3f,3f,3f,3f,3f,3f,3f},7,0,0,0);
        Check(review.Qualified&&review.Achievement.Contains("단기 커리어 특례"),"7-season exceptional foreign hitter");
        Check(!HallReviewContext.Assess(victor,new[]{8f,8f,8f,8f},4,0,0,0).Qualified,"insufficient meaningful seasons");

        var peak=new CareerTotals{Player=star,Seasons=6,BattingGames=750};
        peak.Batting.H=950;peak.Batting.PA=3200;peak.Batting.HR=120;
        var dominant=HallReviewContext.Assess(peak,new[]{8f,8f,8f,8f,8f,5f},6,0,0,0);
        Check(dominant.Qualified&&dominant.Achievement.Contains("종합 심사")&&dominant.Score>=75&&dominant.PeakWar==40,
            "WAR-based peak path without career milestones");
        Check(!HallReviewContext.Assess(peak,new[]{1f,1f,1f,1f,1f,1f},6,0,0,0).Qualified,"ordinary player rejected");
        var closer=new CareerTotals{Player=new PlayerData{Name="Reliever",Type=PlayerType.Pitcher},Seasons=6,PitchingGames=300};
        closer.Pitching.Saves=150;closer.Pitching.Holds=120;closer.Pitching.Outs=1200;closer.MvpAwards=1;
        var relief=HallReviewContext.Assess(closer,new[]{4f,4f,4f,4f,4f,3f},6,2,0,3);
        Check(relief.Reliever&&relief.Qualified&&relief.Score<=100,"relief pitcher role-adjusted review");
        var trophy=HallReviewContext.Assess(peak,new[]{1f},6,20,20,20);
        Check(trophy.AwardPoints==10f,"awards cannot exceed ten points");

        // Real career records (not a synthetic award) feed the annual induction path.
        var s=new GameSession();var league=s.League;int firstYear=league.Seasons[0].Year;
        for(int i=0;i<7;i++)
        {
            var season=i==0?league.Seasons[0]:new LeagueSeason(firstYear+i,league.Clubs);
            if(i>0)league.Seasons.Add(season);
            var record=new SeasonPlayerRecord{Player=star,BattingGames=140,LastClubId=0};
            record.Batting.Player=star;record.Batting.PA=650;record.Batting.AB=600;record.Batting.H=244;
            record.Batting.HR=30;record.Batting.BB=50;season.Players.Add(star,record);
        }
        var date=new DateTime(firstYear+6,12,20);
        var r=new RetirementRecord{Player=star,Date=date,Age=32,LastClubId=0};
        s.Career.Retirements.Add(r);
        Check(s.Career.ReviewHallOfFame(league,date.AddYears(3).AddDays(-1))==0,"exact three-year retirement wait");
        Check(s.Career.ReviewHallOfFame(league,date.AddYears(3))==1&&s.Career.Induction(star)!=null,
            "real previously unqualified seven-season career inducted");
        Check(s.Career.ReviewHallOfFame(league,date.AddYears(4))==0&&s.Career.HallOfFame.Count==1,"no duplicated or revoked induction");
    }

    private static void VerifyActiveHall()
    {
        var s=new GameSession();var league=s.League;
        var active=s.Roster.FirstTeam.First(p=>!p.IsPitcher);
        var late=new PlayerData{Name="Late retiree",Type=PlayerType.Batter,Retired=true};
        var weak=new PlayerData{Name="Ordinary active",Type=PlayerType.Batter};
        var shortCareer=new PlayerData{Name="Four season star",Type=PlayerType.Batter};
        int year=league.Seasons[0].Year;
        for(int i=0;i<7;i++)
        {
            var season=i==0?league.Seasons[0]:new LeagueSeason(year+i,league.Clubs);
            if(i>0)league.Seasons.Add(season);
            void AddRecord(PlayerData p,int hits)
            {
                var record=new SeasonPlayerRecord{Player=p,BattingGames=140,LastClubId=0};
                record.Batting.Player=p;record.Batting.PA=650;record.Batting.AB=600;
                record.Batting.H=hits;record.Batting.HR=hits>200?30:0;record.Batting.BB=50;
                record.ClubSplit(0).Batting.Add(record.Batting);
                season.Players.Add(p,record);
            }
            AddRecord(active,244);AddRecord(late,244);AddRecord(weak,20);
            if(i<4)AddRecord(shortCareer,244);
        }
        var date=new DateTime(year+6,12,20);
        var lateDate=DynastyEnding.EndDate.AddYears(-1);
        s.Career.Retirements.Add(new RetirementRecord{Player=late,Date=lateDate,LastClubId=0});
        Check(s.Career.HallStatus(active,league,date)=="현역 헌액 대상","active eligibility is visible");
        Check(s.Career.ReviewHallOfFame(league,date)==1,"same qualifying standards apply to active players");
        var honor=s.Career.Induction(active);
        Check(honor!=null&&honor.WhileActive&&honor.Date==date&&!active.Retired&&s.Roster.FirstTeam.Contains(active),
            "induction does not end a playing career");
        Check(s.Career.Induction(weak)==null&&s.Career.Induction(shortCareer)==null,"unqualified and short active careers rejected");
        active.Retired=true;
        s.Career.Retirements.Add(new RetirementRecord{Player=active,Date=date.AddYears(1),LastClubId=0});
        Check(s.Career.ReviewHallOfFame(league,date.AddYears(4))==0&&s.Career.Induction(active)==honor,"retirement never duplicates active induction");
        Check(s.Career.ReviewHallOfFame(league,DynastyEnding.EndDate.AddDays(-1))==0,"late retiree still waits before ending");
        Check(s.Career.ReviewHallOfFame(league,DynastyEnding.EndDate)==1&&s.Career.Induction(late)!=null,
            "ending grants final review to waiting retirees");
        Check(DynastyEnding.Summarize(s).HallOfFamers==2,"ending credits both active and late retired honorees");
        Check(s.Career.ReviewHallOfFame(league,DynastyEnding.EndDate)==0,"final review is idempotent");
    }

    private static void VerifySangmuCareer()
    {
        var session = new GameSession();
        var league = session.League;
        var season = league.Futures.Current;
        var start = new DateTime(season.Year, 3, 20);
        var hitter = session.Roster.FirstTeam.First(p => !p.IsPitcher);
        var pitcher = session.Roster.FirstTeam.First(p => p.IsPitcher);
        var ordinary = session.Roster.FirstTeam.First(p => !p.IsPitcher && p != hitter);
        foreach (var p in new[] { hitter, pitcher, ordinary })
        {
            p.MilitaryState = MilitaryDuty.Serving;
            p.MilitarySangmu = p != ordinary;
            p.IsForeignPlayer = false;
            p.MilitaryStart = start.AddDays(7);
            p.MilitaryReturn = start.AddDays(70);
        }
        // A player's ordinary minor league career before enlistment remains separate.
        var game = season.Schedule.First(g => g.Involves(0));
        (game.Home.Id == 0 ? game.HomeBatters : game.AwayBatters).Add(new BattingLine
        { Player = hitter, Position = hitter.PrimaryPosition, PA = 4, AB = 4, H = 2 });
        league.Futures.ApplyResult(game);
        int games = season.GamesPlayed;
        for (int day = 0; day < 85; day++) league.Futures.RecordSangmuDay(start.AddDays(day));
        var bat = season.SangmuRecord(hitter); var arm = season.SangmuRecord(pitcher);
        Check(bat != null && bat.BattingGames > 0 && arm != null && arm.PitchingGames > 0, "Sangmu batter and pitcher career");
        Check(season.SangmuRecord(ordinary) == null && season.GamesPlayed == games && season.Record(pitcher) == null,
            "ordinary service excluded; Sangmu cannot alter the standings or ordinary farm records");
        var split = bat.ClubSplits[FuturesLeague.SangmuClubId];
        Check(split.LastGameDate < hitter.MilitaryReturn && bat.BattingGames <= 63 && split.Batting.H == bat.Batting.H,
            "Sangmu records restricted to service dates");
        int appearances = bat.BattingGames;
        league.Futures.RecordSangmuDay(start.AddDays(50));
        Check(bat.BattingGames == appearances, "repeated or stale fixture date cannot double count");
        var combined = CareerData.Totals(league, hitter, null, true);
        Check(combined.Seasons == 1 && combined.BattingGames == appearances + 1 &&
            combined.Batting.H == bat.Batting.H + 2 &&
            CareerData.Totals(league, hitter, FuturesLeague.SangmuClubId, true).BattingGames == appearances &&
            !CareerData.Totals(league, hitter).Played, "mixed club and Sangmu season is counted once; 1군 untouched");
        var restored = GameSaveStore.Decode(GameSaveStore.Encode(session), GameSaveStore.FormatVersion);
        var restoredHitter = restored.Roster.FirstTeam.First(p => p.Name == hitter.Name && p.JerseyNumber == hitter.JerseyNumber);
        Check(CareerData.Totals(restored.League, restoredHitter, null, true).BattingGames == combined.BattingGames,
            "Sangmu record and identity survive save/load");
        restored.League.Futures.RecordSangmuDay(start.AddDays(50));
        Check(restored.League.Futures.Current.SangmuRecord(restoredHitter).BattingGames == appearances,
            "Sangmu date guard survives save/load");
        var old = GameSaveStore.Decode(GameSaveStore.EncodeV46ForTest(session), 46);
        Check(old.League.Futures.Current.SangmuPlayers.Count == 0 &&
            old.League.Futures.Current.Players.Count == season.Players.Count, "v46 save migration preserves existing records");
    }

    [MenuItem("Baseball Dynasty/Tests/Permanent Gold WAR Milestone")]
    public static void RunGoldWarMilestone()
    {
        var s=new GameSession();var season=s.League.Current;
        var star=s.Roster.FirstTeam.First(p=>!p.IsPitcher);
        var ordinary=s.Roster.FirstTeam.First(p=>!p.IsPitcher&&p!=star);
        var exact=new PlayerData{Name="Boundary"};
        Check(!CareerWarMilestones.TryEarn(exact,10f)&&!exact.OverTenWar,"exact ten is not above ten");
        Check(CareerWarMilestones.TryEarn(exact,10.01f)&&exact.OverTenWar,"strictly over ten earns gold");
        Check(!CareerWarMilestones.TryEarn(exact,-5f)&&exact.OverTenWar,"earned flag never resets");
        SeasonPlayerRecord Add(PlayerData p,int hits,int hr)
        {
            var record=new SeasonPlayerRecord{Player=p,BattingGames=144,LastClubId=0};
            record.Batting.Player=p;record.Batting.PA=600;record.Batting.AB=600;
            record.Batting.H=hits;record.Batting.HR=hr;
            season.Players[p]=record;
            return record;
        }
        var strong=Add(star,400,100);Add(ordinary,80,0);
        Check(new LeagueWarModel(season).War(strong)>10f,"gold test fixture");
        CareerWarMilestones.Refresh(s.League);
        Check(star.OverTenWar&&!ordinary.OverTenWar,"only qualified player gets gold");
        var legacy=GameSaveStore.Decode(GameSaveStore.EncodeV50ForTest(s),50);
        Check(RosterManagement.Players(legacy.Roster).Single(p=>p.Name==star.Name).OverTenWar,"v50 backfill");
        strong.Batting.H=0;strong.Batting.HR=0;
        CareerWarMilestones.Refresh(s.League);
        Check(star.OverTenWar,"later WAR decline cannot revoke gold");
        var saved=GameSaveStore.Decode(GameSaveStore.Encode(s));
        Check(RosterManagement.Players(saved.Roster).Single(p=>p.Name==star.Name).OverTenWar,"gold flag survives save/load even after WAR falls");
        Debug.Log("Permanent WAR milestone threshold, sticky flag and v50 save migration passed.");
    }

    [MenuItem("Baseball Dynasty/Tests/Club WAR and Jersey Merit")]
    public static void RunClubWar()
    {
        var session=new GameSession();var league=session.League;var season=league.Current;
        var player=session.Roster.FirstTeam.First(p=>!p.IsPitcher);
        var pitcher=session.Roster.FirstTeam.First(p=>p.IsPitcher);
        var first=season.Schedule.First(g=>g.Involves(0));
        int other=first.Home.Id==0?first.Away.Id:first.Home.Id;
        var second=season.Schedule.First(g=>g.Date>first.Date&&g.Involves(other));
        void Add(BallGame game,int club,bool strong)
        {
            var bats=game.Home.Id==club?game.HomeBatters:game.AwayBatters;
            var arms=game.Home.Id==club?game.HomePitchers:game.AwayPitchers;
            var b=new BattingLine{Player=player,Position=strong?"SS":"DH",LineupSlot=1,FieldingOuts=strong?27:0,
                PA=4,AB=4,H=strong?4:0,HR=strong?2:0,R=strong?2:0};
            if(strong)b.FieldingRecord().RecordRange(true,.2f);
            bats.Add(b);
            arms.Add(new PitchingLine{Player=pitcher,Outs=strong?24:3,Starts=strong?1:0,K=strong?8:0,HR=strong?0:2,ER=strong?0:3,R=strong?0:3});
            game.HomeRuns=strong?5:1;game.AwayRuns=strong?0:3;
            season.ApplyResult(game);
        }
        Add(first,0,true);Add(second,other,false);
        var context=new CareerWarContext(league);
        foreach(var p in new[]{player,pitcher})
        {
            var record=season.Record(p);var splits=context.SeasonClubWars(season,record);
            Check(splits.Count==2&&Mathf.Abs(splits.Values.Sum()-context.SeasonWar(season,record))<.0001f,"split WAR reconciles with season WAR, including pitcher role");
            Check(splits[0]>splits[other]&&record.LastClubId==other&&context.Representative(p).ClubId==0,"best WAR club differs from last team");
        }
        var history=ClubHistorySummary.Build(league,0);
        Check(history.Wins==season.Standings[0].Wins&&history.Losses==season.Standings[0].Losses&&history.Ties==season.Standings[0].Ties&&history.Seasons==1,"club history aggregates standings");
        var totals=new CareerTotals{Player=player,Seasons=8,BattingGames=800};
        totals.Batting.H=1100;totals.Batting.HR=160;
        var club=new ClubCareerWar{ClubId=0,Seasons=8,MeaningfulSeasons=8,War=40};
        club.SeasonWars.AddRange(new[]{6f,6f,6f,5f,5f,4f,4f,4f});
        var review=CareerData.AssessJersey(totals,club,3,2);
        Check(review.Qualified&&!review.Traditional&&review.Score>=70,"WAR merit path for a high-impact franchise player");
        totals.Batting.H=1600;club.War=2;
        Check(!CareerData.AssessJersey(totals,club,10,6).Qualified,"volume and trophies alone cannot bypass club WAR floor");
        club.War=40;club.MeaningfulSeasons=7;
        Check(!CareerData.AssessJersey(totals,club,10,6).Qualified,"long service minimum");
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(session));
        var restoredPlayer=RosterManagement.Players(restored.Roster).First(x=>x.Name==player.Name);
        Check(new CareerWarContext(restored.League).Representative(restoredPlayer).ClubId==0,"derived club WAR survives current save roundtrip");
        Debug.Log("Club history, additive traded-player WAR, representative club and jersey review passed.");
    }

    private static void VerifyRetiredNumberConflicts()
    {
        var roster = new RosterData();
        var first = new PlayerData { JerseyNumber = 10, ContractYears = 1 };
        var unsigned = new PlayerData { JerseyNumber = 10, ContractYears = 0 };
        var unaffected = new PlayerData { JerseyNumber = 1, ContractYears = 1 };
        roster.FirstTeam.Add(first);
        roster.FirstTeam.Add(unaffected);
        roster.SecondTeam.Add(unsigned);
        roster.RetiredNumbers.Add(2);
        Check(roster.PlanRetiredNumberChanges(10).Count == 2 && first.JerseyNumber == 10 && unsigned.JerseyNumber == 10,
            "중복 번호도 실제 지정 전까지 변경하지 않음");
        Check(roster.ReserveRetiredNumber(10) && first.JerseyNumber == 3 && unsigned.JerseyNumber == 4 &&
            unaffected.JerseyNumber == 1 && roster.RetiredNumbers.SequenceEqual(new[] { 2, 10 }),
            "1·2군 및 미계약 보유 선수의 빈 번호 자동 배정");
        Check(!roster.ReserveRetiredNumber(10) && !roster.ReserveRetiredNumber(0) && !roster.ReserveRetiredNumber(100) &&
            first.JerseyNumber == 3 && unsigned.JerseyNumber == 4,
            "이미 결번된 번호 또는 범위 외 번호 재지정 차단");
        var crowded = new RosterData();
        for (int n = 1; n <= 99; n++) crowded.FirstTeam.Add(new PlayerData { JerseyNumber = n });
        Check(crowded.ReserveRetiredNumber(10) && crowded.FirstTeam[9].JerseyNumber == 100,
            "1~99번이 모두 사용 중인 경우 기존 등록 규칙처럼 100번 이상 사용");
    }

    [MenuItem("Baseball Dynasty/Tests/Career and Legacy Migration")]
    public static void Run()
    {
        RunCareerPayHistory();
        RunClubAchievementProgress();
        var session = new GameSession();
        var league = session.League;
        var season = league.Seasons[0];
        var player = session.Roster.FirstTeam.First(p => !p.IsPitcher);
        int originalNumber = player.JerseyNumber;

        // 두 구단에서 같은 선수 객체가 기록되는 이적 상황을 합성한다.
        var game1 = season.Schedule.First(g => g.Involves(0));
        int otherId = game1.Home.Id == 0 ? game1.Away.Id : game1.Home.Id;
        (game1.Home.Id == 0 ? game1.HomeBatters : game1.AwayBatters).Add(new BattingLine
        {
            Player = player, Position = player.PrimaryPosition, PA = 4, AB = 4, H = 1
        });
        game1.AwayRuns = 1; game1.HomeRuns = 2;
        season.ApplyResult(game1);

        var game2 = season.Schedule.First(g => g.Date > game1.Date && g.Involves(otherId));
        player.JerseyNumber = 77;
        (game2.Home.Id == otherId ? game2.HomeBatters : game2.AwayBatters).Add(new BattingLine
        {
            Player = player, Position = player.PrimaryPosition, PA = 2, AB = 2, H = 2, HR = 1, RBI = 1
        });
        game2.AwayRuns = 3; game2.HomeRuns = 2;
        season.ApplyResult(game2);
        player.JerseyNumber = originalNumber;

        var total = CareerData.Totals(league, player);
        var own = CareerData.Totals(league, player, 0);
        var other = CareerData.Totals(league, player, otherId);
        Check(total.Seasons == 1 && total.BattingGames == 2 && total.Batting.H == 3 &&
            total.Batting.PA == 6 && total.Batting.AB == 6 && total.Batting.HR == 1 &&
            total.Batting.RBI == 1 && Mathf.Abs(total.Batting.AVG - 0.5f) < 0.0001f &&
            Mathf.Abs(total.Batting.OPS - 1.5f) < 0.0001f,
            "통산 누적 기록 또는 타율/OPS 가중 합산 오류");
        Check(own.Batting.H == 1 && other.Batting.H == 2 && other.Batting.HR == 1 &&
            own.LastJerseyNumber == originalNumber && other.LastJerseyNumber == 77, "구단별 성적/등번호 스냅샷 오류");
        Check(!CareerData.Totals(league, player, null, true).Played, "퓨처스 기록 분리 오류");

        var legacy = GameSaveStore.Decode(GameSaveStore.EncodeLegacyForTest(session), 1);
        var legacyPlayer = legacy.Roster.FirstTeam.First(p => p.Name == player.Name && p.JerseyNumber == originalNumber);
        var legacyOwn = CareerData.Totals(legacy.League, legacyPlayer, 0);
        var legacyOther = CareerData.Totals(legacy.League, legacyPlayer, otherId);
        Check(legacy.Career != null && !legacyPlayer.Retired && legacy.Roster.RetiredNumbers.Count == 0 &&
            legacyOwn.Batting.H == 1 && legacyOther.Batting.H == 2 && legacyOther.LastJerseyNumber == 0,
            "v1 저장본의 구단별 기록 재구성 또는 과거 등번호 처리 오류");

        // 계약 중인 고령 선수는 은퇴시키지 않고, 만료되면 은퇴 이력으로 이동한다.
        var date = new DateTime(season.Year, 12, 1);
        player.Age = 44;
        player.ContractYears = 1;
        Check(!session.Career.TryRetireFromRoster(player, session.Roster, 0, league, date), "계약 중 은퇴 오류");
        player.ContractYears = 0;
        Check(session.Career.TryRetireFromRoster(player, session.Roster, 0, league, date) &&
            player.Retired && !session.Roster.FirstTeam.Contains(player), "계약 만료 고령 선수 은퇴 오류");
        Check(!session.Career.TryRetireFromRoster(player, session.Roster, 0, league, date), "중복 은퇴 오류");

        // 은퇴 선수가 쓰던 번호를 이미 다른 선수가 사용하는 상황에서도 예약을 허용한다.
        var wearer = session.Roster.SecondTeam.First();
        wearer.JerseyNumber = originalNumber;
        var move = session.Roster.PlanRetiredNumberChanges(originalNumber).Single();
        Check(move.Player == wearer && wearer.JerseyNumber == originalNumber &&
            !session.Roster.CanRetireNumber(originalNumber) && session.Roster.CanReserveRetiredNumber(originalNumber),
            "영구결번 변경 미리보기와 등번호 계승 조건 분리");
        Check(session.Roster.ReserveRetiredNumber(originalNumber) &&
            wearer.JerseyNumber == move.NewNumber && wearer.JerseyNumber != originalNumber &&
            !session.Roster.RetiredNumbers.Contains(wearer.JerseyNumber) &&
            RosterManagement.Players(session.Roster).Count(p => p.JerseyNumber == wearer.JerseyNumber) == 1,
            "사용 중인 번호의 영구결번 예약과 현역 선수 번호 변경");
        Check(CareerData.Totals(league, player, 0).LastJerseyNumber == originalNumber,
            "번호 변경 후 은퇴 선수 과거 등번호 기록 유지");
        VerifyRetiredNumberConflicts();

        // 번호 예약 후 새 선수의 등록 및 저장본에서 번호가 재사용되지 않아야 한다.
        var newPlayer = new PlayerData { Name = "번호검증", Age = 24 };
        session.Roster.AddToSecondTeam(newPlayer);
        Check(newPlayer.JerseyNumber != originalNumber && !session.Roster.ReserveRetiredNumber(originalNumber),
            "영구결번 재사용 오류");
        var v2 = GameSaveStore.Decode(GameSaveStore.Encode(session), GameSaveStore.FormatVersion);
        var retired = v2.Career.Retirements.Single();
        Check(v2.Roster.SecondTeam.Any(p => p.Name == wearer.Name && p.JerseyNumber == move.NewNumber),
            "자동 변경된 등번호 저장 및 불러오기");
        Check(retired.Player.Retired && retired.LastJerseyNumber == originalNumber && v2.Roster.RetiredNumbers.Contains(originalNumber) &&
            v2.League.Seasons[0].Record(retired.Player) != null &&
            CareerData.Totals(v2.League, retired.Player, otherId).LastJerseyNumber == 77,
            "v2 커리어 저장/공유 참조 복구 오류");

        var milestone = new CareerTotals { Player = player, Seasons = 7 };
        milestone.Batting.H = 1500;
        Check(CareerData.HallAchievement(milestone) == null, "최소 시즌 미달 헌액 오류");
        milestone.Seasons = 8;
        Check(CareerData.HallAchievement(milestone) != null, "헌액 기준 오류");
        Check(session.Career.HallStatus(player, league, date.AddYears(2)) == "은퇴 후 3년 대기", "헌액 대기 기간 오류");

        VerifyHallReview();
        VerifyActiveHall();
        VerifySangmuCareer();
        // The historical active induction marker uses the existing achievement field.
        var active=session.Roster.FirstTeam.First(p=>!p.Retired);
        session.Career.HallOfFame.Add(new HallInduction{Player=active,Date=session.Calendar.CurrentDate,Achievement=HallInduction.ActivePrefix+"테스트 업적"});
        var restored=GameSaveStore.Decode(GameSaveStore.Encode(session),GameSaveStore.FormatVersion);
        var activeHonor=restored.Career.HallOfFame.Single();
        Check(activeHonor.WhileActive&&!activeHonor.Player.Retired&&restored.Roster.FirstTeam.Contains(activeHonor.Player),
            "active induction survives save and load with roster reference");
        Debug.Log("Baseball Dynasty career, retirement, number reservation, Hall review and v1/v2 save smoke tests passed.");
    }
}

