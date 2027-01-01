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

    public sealed class WorldCupEntry
    {
        public string Code, ClubName;
        public int Rank, DomesticClubId = -1;
        public float Batting, Fielding, Bullpen;
        public List<float> Starters = new();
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
            new[] {"보스턴 하버스", "시카고 아이언스", "로스앤젤레스 코멧츠"},
            new[] {"몬테레이 콘도르스", "과달라하라 솔스", "푸에블라 재규어스"},
            new[] {"타이베이 제이드스", "타이난 웨이브스", "가오슝 스카이호크스"},
            new[] {"도쿄 오리온스", "오사카 블레이즈", "후쿠오카 크레인스"},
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
            var edition = RunEdition(to.Year, domestic);
            string result = edition.Result("KR");
            bool own = champion.Id == 0;
            var winner = edition.Entry(edition.Champion);
            s.Newsroom.Publish(to, NewsCategory.League, to.Year + " 월드 챔피언스 컵 · " + winner.Label + " 우승",
                "결승: " + winner.Label + " vs " + edition.Entry(edition.RunnerUp).Label +
                "\n한국 대표 " + domestic.ClubName + " · " + result + "\n리그 > WCC에서 예선, 본선 및 역대 결과를 확인할 수 있습니다.",
                champion.Id, own);
            return "\n월드 챔피언스 컵 · " + winner.Label + " 우승\n한국 대표 " + domestic.ClubName + " · " + result;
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
        public WorldCupEdition RunEdition(int year, WorldCupEntry domestic)
        {
            var existing = History.FirstOrDefault(e => e.Year==year);
            if (existing != null) return existing;
            if (!IsCupYear(year) || domestic == null || domestic.Code != "KR" || domestic.Starters.Count != 4)
                throw new ArgumentException("WCC 개최 연도 또는 국내 우승 구단 정보가 유효하지 않습니다.");
            var edition = new WorldCupEdition { Year=year };
            var ranked = Ordered();
            for (int i=0;i<ranked.Count;i++)
            {
                string code = ranked[i].Code;
                var e = code=="KR" ? new WorldCupEntry { Code=domestic.Code, ClubName=domestic.ClubName, DomesticClubId=domestic.DomesticClubId,
                    Batting=domestic.Batting, Fielding=domestic.Fielding, Bullpen=domestic.Bullpen, Starters=new List<float>(domestic.Starters) }
                    : Foreign(code,year,i+1);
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
