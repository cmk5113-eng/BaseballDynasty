using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // Snapshots contain only values, never PlayerData/LeagueClub references. A cup does
    // not alter domestic schedules, player records, workload, contracts or random streams.
    public sealed class WorldCupRanking
    {
        public string Code;
        public double Points;
    }

    // Historical display values are detached from the live player and club objects.
    public sealed class WorldCupOverseasPlayer
    {
        public string Name, OriginClubName, Position, Role;
        public int OriginClubId = -1;
        public float BattingDelta, FieldingDelta, StarterDelta, BullpenDelta;
        public string Contribution
        {
            get
            {
                var parts=new List<string>();
                if(BattingDelta>.005f)parts.Add("타격 +"+BattingDelta.ToString("0.00"));
                if(FieldingDelta>.005f)parts.Add("수비 +"+FieldingDelta.ToString("0.00"));
                if(StarterDelta>.005f)parts.Add("선발 +"+StarterDelta.ToString("0.00"));
                if(BullpenDelta>.005f)parts.Add("불펜 +"+BullpenDelta.ToString("0.00"));
                return parts.Count==0?"전력 유지":string.Join(" / ",parts);
            }
        }
    }

    public sealed class WorldCupEntry
    {
        public string Code, ClubName;
        public int Rank, DomesticClubId = -1;
        public float Batting, Fielding, Bullpen;
        public List<float> Starters = new();
        public List<WorldCupOverseasPlayer> OverseasPlayers = new();
        public string Label => WorldChampionsCup.Country(Code) + " " + ClubName;
    }

    public sealed class WorldCupGame
    {
        public int A, B;
    }

    public sealed class WorldCupSeries
    {
        public string Stage, A, B, Winner;
        public int WinsA, WinsB;
        public List<WorldCupGame> Games = new();
    }

    public sealed class WorldCupEdition
    {
        public int Year;
        public string Champion, RunnerUp;
        public List<WorldCupEntry> Entries = new();
        public List<WorldCupSeries> Series = new();
        public WorldCupEntry Entry(string code) => Entries.First(e => e.Code == code);
        public WorldCupSeries ReunionSeries(WorldCupEntry entry, WorldCupOverseasPlayer player)
        {
            if(entry==null||entry.Code=="KR"||player==null||player.OriginClubId<0||
                player.OriginClubId!=Entry("KR").DomesticClubId) return null;
            return Series.FirstOrDefault(x=>(x.A=="KR"&&x.B==entry.Code)||(x.B=="KR"&&x.A==entry.Code));
        }
        public string Result(string code)
        {
            if (Champion == code) return "우승";
            if (RunnerUp == code) return "준우승";
            var last = Series.LastOrDefault(s => s.A == code || s.B == code);
            return last == null ? "미참가" : last.Stage + " 탈락";
        }
    }

    public sealed class WorldChampionsCup
    {
        public const int FirstYear = 2030;
        private static readonly string[] Codes = { "US","MX","TW","JP","KR","VE","CU","PR","DO","IT","AU","IL" };
        private static readonly string[] Countries = { "미국","멕시코","대만","일본","한국","베네수엘라","쿠바","푸에르토리코","도미니카","이탈리아","호주","이스라엘" };
        private static readonly int[] Regions = { 0,0,1,1,1,0,0,0,0,2,1,2 };
        private static readonly float[] Strengths = { 80,73,72,77,70,72,71,70,74,63,64,60 };
        private static readonly string[][] Clubs =
        {
            Array.Empty<string>(), // US: shared OverseasData.MajorClubs
            new[] {"몬테레이 콘도르스", "과달라하라 솔스", "푸에블라 재규어스"},
            new[] {"타이베이 제이드스", "타이난 웨이브스", "가오슝 스카이호크스"},
            Array.Empty<string>(), // JP: shared OverseasData.JapanClubs
            Array.Empty<string>(),
            new[] {"카라카스 카이만스", "마라카이 오셀롯츠", "발렌시아 스파크스"},
            new[] {"아바나 카퍼스", "산티아고 코럴스", "마탄사스 세이버스"},
            new[] {"산후안 펠리컨스", "폰세 웨일스", "카과스 이클립스"},
            new[] {"산토도밍고 플레어스", "라로마나 레이서스", "산티아고 카이츠"},
            new[] {"로마 아퀼라스", "밀라노 아치스", "토리노 루포스"},
            new[] {"시드니 코스트럴스", "멜버른 크레스트", "퍼스 스톰버즈"},
            new[] {"텔아비브 샌드스", "하이파 헤론스", "예루살렘 시더스"}
        };

        public List<WorldCupRanking> Rankings = new();
        public List<WorldCupEdition> History = new();

        public WorldChampionsCup()
        {
            for (int i = 0; i < Codes.Length; i++)
                Rankings.Add(new WorldCupRanking { Code = Codes[i], Points = 1640 - i * 25 });
        }

        public static string Country(string code)
        {
            int i = Array.IndexOf(Codes, code);
            return i < 0 ? code : Countries[i];
        }

        private static int Region(string code) => Regions[Array.IndexOf(Codes, code)];
        public static bool IsCupYear(int year) => year >= FirstYear && (year - FirstYear) % 4 == 0;
        public static DateTime EventDate(int year) => new DateTime(year, 11, 28);
        public static int NextYear(DateTime now)
        {
            int year = Math.Max(now.Year, FirstYear);
            while (!IsCupYear(year) || EventDate(year) <= now.Date) year++;
            return year;
        }
        public List<WorldCupRanking> Ordered() => Rankings.OrderByDescending(r => r.Points)
            .ThenBy(r => Array.IndexOf(Codes,r.Code)).ToList();

        public string Advance(GameSession s, DateTime from, DateTime to)
        {
            if (!IsCupYear(to.Year) || from >= EventDate(to.Year) || to < EventDate(to.Year) || History.Any(e => e.Year == to.Year))
                return "";
            // Never substitute a regular-season first-place club for the KS champion.
            var champion = s.League.Seasons.LastOrDefault(x => x.Year == to.Year)?.Postseason?.Champion;
            if (champion == null)
            {
                s.Newsroom.Publish(to, NewsCategory.League, "월드 챔피언스 컵 개최 취소", "한국시리즈 우승 구단이 확정되지 않아 이번 대회가 취소되었습니다.");
                return "\n월드 챔피언스 컵 개최 취소 · 한국시리즈 미확정";
            }
            var domestic = Snapshot(s, champion, to);
            var edition = RunEdition(to.Year, domestic, s);
            string result = edition.Result("KR");
            bool own = champion.Id == 0;
            var winner = edition.Entry(edition.Champion);
            s.Newsroom.Publish(to, NewsCategory.League, to.Year + " 월드 챔피언스 컵 · " + winner.Label + " 우승",
                "결승: " + winner.Label + " vs " + edition.Entry(edition.RunnerUp).Label +
                "\n한국 대표 " + domestic.ClubName + " · " + result + "\n리그 > WCC에서 예선, 본선 및 역대 결과를 확인할 수 있습니다.",
                champion.Id, own);
            PublishOverseasNews(s,edition,to);
            return "\n월드 챔피언스 컵 · " + winner.Label + " 우승\n한국 대표 " + domestic.ClubName + " · " + result;
        }

        private static void PublishOverseasNews(GameSession s,WorldCupEdition edition,DateTime date)
        {
            var korean=edition.Entry("KR");
            foreach(var entry in edition.Entries.Where(e=>e.OverseasPlayers.Count>0))
            {
                var reunited=entry.OverseasPlayers.Where(p=>edition.ReunionSeries(entry,p)!=null).ToList();
                if(reunited.Count>0)
                {
                    var series=edition.ReunionSeries(entry,reunited[0]);
                    string names=string.Join(", ",reunited.Select(p=>p.Name));
                    string score=string.Join(" / ",series.Games.Select(g=>g.A+":"+g.B));
                    s.Newsroom.Publish(date,NewsCategory.League,"WCC · "+names+", 친정팀 "+korean.ClubName+"과 재회",
                        entry.Label+" 소속으로 "+series.Stage+"에서 맞붙었습니다.\n"+
                        edition.Entry(series.A).ClubName+" "+series.WinsA+"-"+series.WinsB+" "+edition.Entry(series.B).ClubName+" · 경기별 "+score+" · 승자 "+edition.Entry(series.Winner).ClubName+
                        "\n"+string.Join("\n",reunited.Select(p=>p.Name+" · "+p.Role+" · "+p.Contribution)),
                        korean.DomesticClubId,korean.DomesticClubId==0);
                }
                var other=entry.OverseasPlayers.Except(reunited).ToList();
                if(other.Count==0)continue;
                bool own=other.Any(p=>p.OriginClubId==0);
                int origin=own?0:other[0].OriginClubId;
                s.Newsroom.Publish(date,NewsCategory.League,"WCC · 국내 리그 출신 선수 "+other.Count+"명, "+entry.ClubName+"에서 활약",
                    entry.Label+" · "+edition.Result(entry.Code)+"\n"+
                    string.Join("\n",other.Select(p=>p.Name+" ("+p.OriginClubName+" 출신) · "+p.Role+" · "+p.Contribution)),origin,own);
            }
        }

        private static float Bat(PlayerData p) => .40f*p.Contact + .32f*p.Power + .23f*p.Discipline + .05f*p.Athleticism + (p.Clutch-50)*.035f;
        private static float Arm(PlayerData p) => .40f*p.Stuff + .34f*p.Control + .20f*p.Velocity + .06f*p.Stamina + (p.Clutch-50)*.035f;
        public static WorldCupEntry Snapshot(GameSession s, LeagueClub club, DateTime date)
        {
            var all = club.Roster.FirstTeam.Concat(club.Roster.SecondTeam).Distinct().Where(p =>
                !p.Retired && p.ContractYears > 0 && p.DraftEntrySeason <= date.Year &&
                !MilitaryRules.IsServing(p,date) && !PlayerLifeEvents.IsSuspended(p,date) && !s.Injuries.IsUnavailable(p,date)).ToList();
            var batters = all.Where(p => !p.IsPitcher).ToList();
            float bat = 0, field = 0;
            foreach (var pos in new[] {"C","SS","CF","2B","3B","RF","LF","1B","DH"})
            {
                var p = batters.OrderByDescending(x => Bat(x) + (pos=="DH" ? 0 : FieldingAptitude.Fit(x,pos)*1.1f)).FirstOrDefault();
                if (p == null) { bat += 25; if (pos!="DH") field += 20; continue; }
                batters.Remove(p);
                bat += Bat(p);
                if (pos!="DH") field += 29 + FieldingAptitude.Grade(p,pos)*7 + p.Athleticism*.10f;
            }
            var pitchers = all.Where(p => p.IsPitcher).ToList();
            var rotation = pitchers.OrderByDescending(p => Arm(p) + (p.PrimaryPosition=="SP"?14:0) + p.Stamina*.08f).Take(4).ToList();
            var relief = pitchers.Except(rotation).OrderByDescending(Arm).Take(6).Select(Arm).ToList();
            while (relief.Count < 6) relief.Add(29);
            var entry = new WorldCupEntry { Code="KR", ClubName=club.Name(s.ClubName), DomesticClubId=club.Id,
                Batting=bat/9, Fielding=field/8, Bullpen=relief.Average(), Starters=rotation.Select(Arm).ToList() };
            while (entry.Starters.Count < 4) entry.Starters.Add(29);
            return entry;
        }

        private static WorldCupEntry Foreign(string code, int year, int rank)
        {
            int i = Array.IndexOf(Codes,code);
            var rng = new GameRandom(unchecked(year*100003 + GameRandom.StableHash(code)));
            float basePower = Strengths[i] + rng.Next(-5,6);
            var e = new WorldCupEntry { Code=code, ClubName=Clubs[i][rng.Next(Clubs[i].Length)], Rank=rank,
                Batting=basePower+rng.Next(-4,5), Fielding=basePower+rng.Next(-5,6), Bullpen=basePower+rng.Next(-5,6) };
            for (int j=0;j<4;j++) e.Starters.Add(basePower+rng.Next(-5,6)+4-j*2);
            return e;
        }

        // Only live contracts that have actually started by the tournament qualify.
        // A November signing is for next season, and a player waiting for return is not on a foreign roster.
        private static List<OverseasCase> ActiveTransfers(GameSession session,DateTime date)
        {
            if(session==null)return new List<OverseasCase>();
            return session.Overseas.Cases.Where(c=>c!=null&&c.Player!=null&&c.Status==OverseasStatus.Abroad&&
                c.Accepted!=null&&c.Offseason<date.Year&&c.Resolved!=default&&c.Resolved<date&&c.ContractEnd>date&&
                c.OriginClubId>=0&&c.OriginClubId<session.League.Clubs.Count&&
                !c.Player.Retired&&!MilitaryRules.IsServing(c.Player,date)&&
                !PlayerLifeEvents.IsSuspended(c.Player,date)&&!session.Injuries.IsUnavailable(c.Player,date))
                .OrderByDescending(c=>c.Resolved).GroupBy(c=>c.Player).Select(g=>g.First()).ToList();
        }

        private sealed class OverseasContribution
        {
            public OverseasCase Case;
            public string Role;
            public float Share, LevelBonus, Ability;
        }

        // The existing overseas season settles on Dec 1, three days after WCC.
        // Use only already-recorded performance; a new Major contract gets a provisional role.
        // Minor contracts without proven MLB reserve/regular status do not enter the WCC roster.
        private static OverseasContribution Evaluate(OverseasCase c,int year)
        {
            var p=c.Player;
            float ability=p.IsPitcher?Arm(p):Bat(p);
            if(c.Accepted.League==OverseasLeague.Japan)
                return new OverseasContribution { Case=c,Ability=ability,
                    Role=ability>=85?"일본 주축(추정)":ability>=73?"일본 주전(추정)":"일본 백업(추정)",
                    Share=ability>=85?.95f:ability>=73?.75f:.35f,LevelBonus=ability>=85?3f:0f };
            var result=c.MajorSeasons?.Where(x=>x.Season<=year).OrderByDescending(x=>x.Season).FirstOrDefault();
            if(result==null)
                return c.Accepted.League!=OverseasLeague.Major?null:new OverseasContribution {
                    Case=c,Ability=ability,Role="MLB 계약(전력 추정)",Share=.60f };
            switch(result.Outcome)
            {
                case MajorSeasonOutcome.Star: return new OverseasContribution { Case=c,Ability=ability,Role="MLB 올스타급",Share=1f,LevelBonus=5f };
                case MajorSeasonOutcome.Regular: return new OverseasContribution { Case=c,Ability=ability,Role="MLB 주전",Share=.85f,LevelBonus=2f };
                case MajorSeasonOutcome.Reserve: return new OverseasContribution { Case=c,Ability=ability,Role="MLB 백업·중간계투",Share=.40f,LevelBonus=-2f };
                default:return null; // short call-up or minor-only season
            }
        }

        private static float Gain(float ability,float baseline,float share) =>
            Math.Max(0f,Math.Min(99f,ability)-baseline)*share;

        private static WorldCupOverseasPlayer PlayerSnapshot(GameSession session,OverseasContribution p)
        {
            var c=p.Case;
            return new WorldCupOverseasPlayer { Name=c.Player.Name,OriginClubId=c.OriginClubId,
                OriginClubName=session.League.Clubs[c.OriginClubId].Name(session.ClubName),
                Position=c.Player.PrimaryPosition,Role=p.Role };
        }

        // Match players to genuine openings: at most one hitter per position, four
        // starters and six relievers. Replace a synthetic counterpart, not add a whole new team.
        private static void ApplyOverseas(GameSession session,WorldCupEntry entry,List<OverseasCase> cases,int year)
        {
            if(session==null||cases.Count==0)return;
            var contributions=cases.Select(c=>Evaluate(c,year)).Where(c=>c!=null)
                .OrderByDescending(c=>(c.Ability+c.LevelBonus)*c.Share).ThenBy(c=>c.Case.Player.Name,StringComparer.Ordinal).ToList();
            float baseBat=entry.Batting,baseField=entry.Fielding,baseRelief=entry.Bullpen;
            var hitters=contributions.Where(x=>!x.Case.Player.IsPitcher).ToList();
            foreach(string pos in new[]{"C","SS","CF","2B","3B","RF","LF","1B","DH"})
            {
                var player=hitters.FirstOrDefault(x=>x.Case.Player.PrimaryPosition==pos);
                if(player==null&&pos!="DH")
                    player=hitters.Where(x=>FieldingAptitude.CanCover(x.Case.Player,pos))
                        .OrderByDescending(x=>FieldingAptitude.Grade(x.Case.Player,pos)).ThenByDescending(x=>x.Ability).FirstOrDefault();
                if(player==null&&pos=="DH")player=hitters.FirstOrDefault();
                if(player==null)continue;
                hitters.Remove(player);
                var snapshot=PlayerSnapshot(session,player);
                snapshot.Position=pos;
                snapshot.BattingDelta=Gain(player.Ability+player.LevelBonus,baseBat,player.Share)/9f;
                if(pos!="DH")
                {
                    var p=player.Case.Player;
                    float field=29+FieldingAptitude.Grade(p,pos)*7+p.Athleticism*.10f;
                    snapshot.FieldingDelta=Gain(field,baseField,player.Share)/8f;
                }
                entry.Batting+=snapshot.BattingDelta;entry.Fielding+=snapshot.FieldingDelta;
                entry.OverseasPlayers.Add(snapshot);
            }
            var arms=contributions.Where(x=>x.Case.Player.IsPitcher).ToList();
            var rotation=entry.Starters.Select((value,index)=>(value,index)).OrderBy(x=>x.value).Select(x=>x.index).ToList();
            int slot=0;
            foreach(var player in arms.Where(x=>x.Case.Player.PrimaryPosition=="SP").Take(4).ToList())
            {
                var snapshot=PlayerSnapshot(session,player);
                int index=rotation[slot++];
                snapshot.StarterDelta=Gain(player.Ability+player.LevelBonus,entry.Starters[index],player.Share);
                entry.Starters[index]+=snapshot.StarterDelta;
                entry.OverseasPlayers.Add(snapshot);arms.Remove(player);
            }
            foreach(var player in arms.Take(6))
            {
                var snapshot=PlayerSnapshot(session,player);
                snapshot.BullpenDelta=Gain(player.Ability+player.LevelBonus,baseRelief,player.Share)/6f;
                entry.Bullpen+=snapshot.BullpenDelta;entry.OverseasPlayers.Add(snapshot);
            }
        }

        private static bool SharedLeague(string code)=>code=="US"||code=="JP";
        private static IReadOnlyList<string> SharedClubs(string code)=>code=="US"?OverseasData.MajorClubs:OverseasData.JapanClubs;

        private static WorldCupEntry LinkedClub(GameSession session,string code,string club,int year,int rank,List<OverseasCase> active)
        {
            int i=Array.IndexOf(Codes,code);
            var rng=new GameRandom(unchecked(year*100003+GameRandom.StableHash(code+"|"+club)));
            float strength=Strengths[i]+rng.Next(-5,6);
            var entry=new WorldCupEntry { Code=code,ClubName=club,Rank=rank,
                Batting=strength+rng.Next(-4,5),Fielding=strength+rng.Next(-5,6),Bullpen=strength+rng.Next(-5,6) };
            for(int j=0;j<4;j++)entry.Starters.Add(strength+rng.Next(-5,6)+4-j*2);
            var cases=active.Where(c=>c.Accepted.Club==club&&
                (code=="JP"?c.Accepted.League==OverseasLeague.Japan:c.Accepted.League!=OverseasLeague.Japan)).ToList();
            ApplyOverseas(session,entry,cases,year);
            return entry;
        }

        // Lightweight per-edition domestic champion selection. It uses the complete
        // shared club pool, their own seeded seasonal strength, and player contributions.
        // No foreign games or season records are persisted.
        private static WorldCupEntry LinkedChampion(GameSession session,string code,int year,int rank,List<OverseasCase> active)
        {
            return SharedClubs(code).Select(club=>LinkedClub(session,code,club,year,rank,active))
                .OrderByDescending(e=>
                {
                    var rng=new GameRandom(unchecked(year*34123+GameRandom.StableHash(e.Code+"|"+e.ClubName+"|champion")));
                    return .44*e.Batting+.12*e.Fielding+.30*e.Starters.Average()+.14*e.Bullpen+(rng.NextDouble()-.5)*20;
                }).First();
        }

        // Exposed to the editor checks, using the exact same production model as the champion selection.
        public static WorldCupEntry PreviewSharedClub(GameSession session,string code,string club,int year)
        {
            if(!SharedLeague(code)||!SharedClubs(code).Contains(club))throw new ArgumentException("WCC 해외 구단 정보가 유효하지 않습니다.");
            return LinkedClub(session,code,club,year,0,ActiveTransfers(session,EventDate(year)));
        }

        // Four same-region pairs where possible; if a ranking change leaves an odd
        // number in a region, leftover clubs play an intercontinental qualifier.
        private static List<(WorldCupEntry A, WorldCupEntry B)> Qualifiers(List<WorldCupEntry> entries)
        {
            var pairs = new List<(WorldCupEntry A, WorldCupEntry B)>();
            var remaining = entries.OrderBy(e => e.Rank).ToList();
            while (remaining.Count > 0)
            {
                var a = remaining[0]; remaining.RemoveAt(0);
                var b = remaining.FirstOrDefault(e => Region(e.Code)==Region(a.Code));
                if (b == null)
                {
                    // Preserve same-region pairs first, pairing leftovers at the end.
                    int pairIndex = remaining.FindIndex(e => remaining.Any(x => x != e && Region(x.Code)==Region(e.Code)));
                    if (pairIndex >= 0)
                    {
                        var x = remaining[pairIndex]; remaining.RemoveAt(pairIndex);
                        var y = remaining.First(e => Region(e.Code)==Region(x.Code)); remaining.Remove(y);
                        pairs.Add((x,y)); remaining.Insert(0,a); continue;
                    }
                    b = remaining[0];
                }
                remaining.Remove(b); pairs.Add((a,b));
            }
            return pairs;
        }

        // Public for deterministic DEV/editor verification. The domestic champion
        // is supplied by Advance, and only one edition can ever be recorded per year.
        public WorldCupEdition RunEdition(int year, WorldCupEntry domestic, GameSession session = null)
        {
            var existing = History.FirstOrDefault(e => e.Year==year);
            if (existing != null) return existing;
            if (!IsCupYear(year) || domestic == null || domestic.Code != "KR" || domestic.Starters.Count != 4)
                throw new ArgumentException("WCC 개최 연도 또는 국내 우승 구단 정보가 유효하지 않습니다.");
            var edition = new WorldCupEdition { Year=year };
            var ranked = Ordered();
            var active=ActiveTransfers(session,EventDate(year));
            for (int i=0;i<ranked.Count;i++)
            {
                string code = ranked[i].Code;
                var e = code=="KR" ? new WorldCupEntry { Code=domestic.Code, ClubName=domestic.ClubName, DomesticClubId=domestic.DomesticClubId,
                    Batting=domestic.Batting, Fielding=domestic.Fielding, Bullpen=domestic.Bullpen, Starters=new List<float>(domestic.Starters) }
                    : SharedLeague(code)?LinkedChampion(session,code,year,i+1,active):Foreign(code,year,i+1);
                e.Rank=i+1; edition.Entries.Add(e);
            }
            var rng = new GameRandom(unchecked(year*7919 + 0x574343));
            var automatic = edition.Entries.Take(4).ToList();
            var winners = Qualifiers(edition.Entries.Skip(4).ToList()).Select(pair => Play(edition,"플레이오프",pair.A,pair.B,2,rng)).OrderBy(e=>e.Rank).ToList();
            var q1=Play(edition,"8강",automatic[0],winners[3],2,rng);
            var q2=Play(edition,"8강",automatic[3],winners[0],2,rng);
            var q3=Play(edition,"8강",automatic[1],winners[2],2,rng);
            var q4=Play(edition,"8강",automatic[2],winners[1],2,rng);
            var f1=Play(edition,"4강",q1,q2,2,rng);
            var f2=Play(edition,"4강",q3,q4,2,rng);
            var champion=Play(edition,"결승",f1,f2,3,rng);
            edition.Champion=champion.Code; edition.RunnerUp=champion==f1?f2.Code:f1.Code;
            History.Add(edition);
            return edition;
        }

        private WorldCupEntry Play(WorldCupEdition edition,string stage,WorldCupEntry a,WorldCupEntry b,int target,GameRandom rng)
        {
            var series=new WorldCupSeries { Stage=stage,A=a.Code,B=b.Code };
            while (series.WinsA<target && series.WinsB<target)
            {
                int ga=edition.Series.Where(x=>x.A==a.Code||x.B==a.Code).Sum(x=>x.Games.Count)+series.Games.Count;
                int gb=edition.Series.Where(x=>x.A==b.Code||x.B==b.Code).Sum(x=>x.Games.Count)+series.Games.Count;
                double defenseA=.65*a.Starters[ga%4]+.25*a.Bullpen+.10*a.Fielding;
                double defenseB=.65*b.Starters[gb%4]+.25*b.Bullpen+.10*b.Fielding;
                int ra=Runs(rng,a.Batting,defenseB), rb=Runs(rng,b.Batting,defenseA);
                // Tied games go to extra innings, never end in a series draw.
                if(ra==rb)
                {
                    double advantage=Math.Max(-.30,Math.Min(.30,(a.Batting-defenseB-b.Batting+defenseA)*.008));
                    if(rng.NextDouble()<.50+advantage)ra++;else rb++;
                }
                series.Games.Add(new WorldCupGame { A=ra,B=rb });
                if(ra>rb)series.WinsA++;else series.WinsB++;
            }
            bool aWins=series.WinsA==target;
            series.Winner=aWins?a.Code:b.Code; edition.Series.Add(series);
            var ratingA=Rankings.First(r=>r.Code==a.Code); var ratingB=Rankings.First(r=>r.Code==b.Code);
            double expected=1/(1+Math.Pow(10,(ratingB.Points-ratingA.Points)/400));
            double change=48*((aWins?1:0)-expected);
            ratingA.Points+=change; ratingB.Points-=change;
            return aWins?a:b;
        }

        private static int Runs(GameRandom rng,double batting,double defense)
        {
            double mean=Math.Max(1.0,Math.Min(9.5,4.35*Math.Exp((batting-defense)*.027)));
            // Vary scoring conditions and draw from a Poisson run distribution.
            mean*=.75+rng.NextDouble()*.50;
            double cutoff=Math.Exp(-mean), product=1;
            int n=0;
            do { n++; product*=rng.NextDouble(); } while(product>cutoff && n<40);
            return n-1;
        }
    }
}
