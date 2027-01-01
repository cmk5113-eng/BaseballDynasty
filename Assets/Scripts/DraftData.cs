using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public sealed class DraftProspect
    {
        public PlayerData Player;
        public string School;
        public string AmateurStats;
        public int PublicRank;
        public int ScoutSeed;
        public int ObservationLevel;
        public DraftCombineReport Combine;
        public string Education => Player.IsCollegeGraduate ? "대학" : "고교";
    }

    public enum DraftPickStatus { Pending, Signed, Passed, Expired, Declined }

    public sealed class DraftPick
    {
        public int ClassYear;
        public int Overall;
        public TradeClub Club; // null = 사용자 구단
        public DraftProspect Prospect;
        public float AskingBonusEok;
        public float PaidBonusEok;
        public DraftPickStatus Status;
        public int Round => (Overall - 1) / DraftMarket.ClubCount + 1;
        public bool IsOwn => Club == null;
        public DateTime RightsDeadline => new DateTime(ClassYear, 1, 31);
        public string StatusLabel => Status == DraftPickStatus.Signed ? "계약 완료" :
            Status == DraftPickStatus.Passed ? "패스" : Status == DraftPickStatus.Declined ? "포기" :
            Status == DraftPickStatus.Expired ? "교섭권 만료" : "계약 대기";
    }

    public sealed class DraftMarket
    {
        public const int ClubCount = 10;
        public const int Rounds = 11;
        public const int ProspectCount = 200;
        public const int DomesticRosterLimit = 68;
        public const float RookieSalaryEok = 0.33f;
        public const float ObservationCostEok = 0.1f;
        public float ObservationPriceEok => ObservationCostEok * (1f - (_finance.Facilities?.ObservationDiscount(_finance.Facilities.CurrentDate) ?? 0f));

        private readonly RosterData _own;
        private readonly TradeMarket _trade;
        private readonly FinanceData _finance;
        public readonly List<DraftProspect> Prospects = new();
        public readonly List<DraftPick> History = new();
        public readonly List<TradeClub> Order = new();
        public int ClassYear { get; private set; }
        public int PicksMade { get; private set; }
        public bool Started { get; private set; }
        public bool OrderFromLeagueResults { get; private set; }
        public bool Complete => Started && PicksMade >= ClubCount * Rounds;
        public bool InProgress => Started && !Complete;
        public int NextOverall => PicksMade + 1;
        public int CurrentRound => Math.Min(Rounds, PicksMade / ClubCount + 1);
        public TradeClub CurrentClub => InProgress ? Order[PicksMade % ClubCount] : null;
        public bool IsOwnTurn => InProgress && CurrentClub == null;

        public DraftMarket(RosterData own, TradeMarket trade, FinanceData finance, DateTime start)
        {
            _own = own; _trade = trade; _finance = finance;
            Generate(start.Year + 1);
        }

        public static DateTime EventDate(int seasonYear) => new DateTime(seasonYear, 9, 21);
        public string ClubName(TradeClub club, string ownName) => club == null ? ownName : club.Name;
        private RosterData Roster(TradeClub club) => club == null ? _own : club.Roster;
        private static IEnumerable<PlayerData> Players(RosterData r) => r.FirstTeam.Concat(r.SecondTeam);
        public static int DomesticCount(RosterData roster) => Players(roster).Count(p => !p.IsForeignPlayer);
        private static int Clamp(int n, int min, int max) => Math.Max(min, Math.Min(max, n));
        private static float Round(float n) => (float)Math.Round(n, 2);
        private static float Ability(PlayerData p) => p.IsPitcher ?
            (p.Stuff + p.Control + p.Velocity + p.Stamina) / 4f :
            (p.Contact + p.Power + p.Discipline + p.Athleticism) / 4f;

        public const int AnnualLegacySonLimit = 2;
        public const double LegacySonAnnualChance = 0.08;

        // The father must plausibly have a high-school graduate and already have earned
        // a legendary career. Use a separate stable stream so reloading won't reroll the family.
        public static double LegacySonDraw(PlayerData father, int classYear) =>
            new GameRandom(unchecked(GameRandom.StableHash(father.Name) * 397 +
                AppearanceRules.Ensure(father).Seed + classYear * 1039)).NextDouble();

        private static string LegacyAchievement(GameSession session, PlayerData father)
        {
            var hall = session.Career.Induction(father);
            if (hall != null) return "명예의 전당 · " + hall.Achievement;
            var honor = session.Career.JerseyHonors.FirstOrDefault(h => h.Player == father);
            if (honor != null) return "영구결번 #" + honor.Number;
            var title = father.Titles?.FirstOrDefault(t => t.Id != null && t.Id.StartsWith("legend:", StringComparison.Ordinal));
            if (title != null) return title.Name;
            var merit = CareerData.HallAchievement(CareerData.Totals(session.League, father));
            return merit == null ? null : "통산 " + merit;
        }

        private static Queue<(PlayerData Father, string Achievement)> LegacyFathers(GameSession session, int classYear)
        {
            var result = new List<(PlayerData Father, string Achievement, double Draw)>();
            if (session == null || session.League == null) return new Queue<(PlayerData, string)>();
            int year = classYear - 1;
            var retired = session.Career.Retirements.Where(r => r.Player != null && r.Date.Year <= year)
                .GroupBy(r => r.Player).ToDictionary(g => g.Key, g => g.First());
            var players = session.League.Clubs.SelectMany(c => Players(c.Roster)).Concat(retired.Keys).Distinct();
            foreach (var p in players)
            {
                if (p.IsForeignPlayer || p.LegacySon != null || string.IsNullOrEmpty(p.Name) ||
                    p.Name[0] < '가' || p.Name[0] > '힣') continue;
                int age = retired.TryGetValue(p, out var retirement) ? retirement.Age + year - retirement.Date.Year : p.Age;
                if (age < 39 || age > 58) continue;
                double draw = LegacySonDraw(p, classYear);
                if (draw >= LegacySonAnnualChance) continue;
                string achievement = LegacyAchievement(session, p);
                if (!string.IsNullOrEmpty(achievement)) result.Add((p, achievement, draw));
            }
            return new Queue<(PlayerData, string)>(result.OrderBy(x => x.Draw).ThenBy(x => x.Father.Name, StringComparer.Ordinal)
                .Take(AnnualLegacySonLimit).Select(x => (x.Father, x.Achievement)));
        }

        private static string LegacyName(PlayerData father, HashSet<string> usedNames, GameRandom nameRng)
        {
            usedNames.Add(father.Name);
            return KoreanNamePool.NextUnique(nameRng,usedNames,father.Name.Substring(0,1));
        }

        private static void InheritTool(PlayerData son, PlayerData father, GameRandom rng)
        {
            if (son.IsPitcher != father.IsPitcher) return;
            var tools = father.IsPitcher ? new[] { father.Stuff, father.Control, father.Velocity, father.Stamina } :
                new[] { father.Contact, father.Power, father.Discipline, father.Athleticism };
            int best = Array.IndexOf(tools, tools.Max());
            int boost = rng.Next(4, 10);
            if (son.IsPitcher)
            {
                if (best == 0) son.Stuff = Clamp(son.Stuff + boost, 35, 96);
                else if (best == 1) son.Control = Clamp(son.Control + boost, 35, 96);
                else if (best == 2) son.Velocity = Clamp(son.Velocity + boost, 35, 96);
                else son.Stamina = Clamp(son.Stamina + boost, 35, 96);
                son.PitchSkills[0] = "포심 " + son.GetGrade(son.Stuff);
            }
            else
            {
                if (best == 0) son.Contact = Clamp(son.Contact + boost, 35, 96);
                else if (best == 1) son.Power = Clamp(son.Power + boost, 35, 96);
                else if (best == 2) son.Discipline = Clamp(son.Discipline + boost, 35, 96);
                else son.Athleticism = Clamp(son.Athleticism + boost, 35, 96);
            }
        }

        // These are the hidden potential bands, not the public scouting grades.
        // Exact annual quotas prevent unusually lucky classes from flooding the league.
        private static readonly int[] PotentialFloors = { 52, 68, 73, 78, 83, 88 };
        private static readonly int[] PotentialCeilings = { 67, 72, 77, 82, 87, 98 };

        private static int[] PotentialQuota(double classStrength)
        {
            int InRange(int min, int max) => min + Math.Min(max - min, (int)(classStrength * (max - min + 1)));
            int s = InRange(3, 4), aPlus = InRange(8, 9), a = InRange(20, 30), bPlus = InRange(60, 70);
            int remaining = ProspectCount - s - aPlus - a - bPlus;
            // Preserve room for ordinary regulars and lower-ceiling depth prospects.
            int b = remaining / 3;
            return new[] { remaining - b, b, bPlus, a, aPlus, s };
        }

        private static int DrawPotential(GameRandom rng, GameRandom familyRng, int[] quota, out int band)
        {
            // Sample without replacement, so the order and role/age of elite players
            // remain unpredictable even though the completed class has bounded counts.
            int pick = (int)(rng.NextDouble() * quota.Sum());
            band = 0;
            while (pick >= quota[band])
            {
                pick -= quota[band];
                band++;
            }
            quota[band]--;
            int ceiling = rng.Next(PotentialFloors[band], PotentialCeilings[band] + 1);
            if (familyRng == null) return ceiling;

            // A legacy son can move up a band only by using an existing remaining
            // slot. Inheritance still helps, but cannot create extra S-tier players.
            int boosted = Math.Min(98, ceiling + familyRng.Next(3, 13));
            int target = band;
            for (int i = quota.Length - 1; i > band; i--)
                if (quota[i] > 0 && boosted >= PotentialFloors[i])
                {
                    target = i;
                    break;
                }
            if (target != band)
            {
                quota[band]++;
                quota[target]--;
                band = target;
            }
            return Math.Min(boosted, PotentialCeilings[band]);
        }

        private static void FitPotentialBand(PlayerData p, int maxPotential)
        {
            // A polished college player may already be close to the ceiling. Trim
            // only exceptional overflow, keeping the standout tool intact when possible.
            int[] skills = p.IsPitcher ? new[] { p.Stuff, p.Control, p.Velocity, p.Stamina } :
                new[] { p.Contact, p.Power, p.Discipline, p.Athleticism };
            int excess = skills.Sum() - 4 * maxPotential;
            if (excess <= 0) return;
            int best = Array.IndexOf(skills, skills.Max());
            while (excess > 0)
            {
                int chosen = -1;
                for (int i = 0; i < skills.Length; i++)
                    if (i != best && skills[i] > 35 && (chosen < 0 || skills[i] > skills[chosen]))
                        chosen = i;
                if (chosen < 0) chosen = best;
                skills[chosen]--;
                excess--;
            }
            if (p.IsPitcher)
            {
                p.Stuff = skills[0]; p.Control = skills[1]; p.Velocity = skills[2]; p.Stamina = skills[3];
                p.PitchSkills[0] = "포심 " + p.GetGrade(p.Stuff);
            }
            else
            {
                p.Contact = skills[0]; p.Power = skills[1]; p.Discipline = skills[2]; p.Athleticism = skills[3];
            }
        }

        private void Generate(int year, GameSession session = null)
        {
            ClassYear = year;
            Started = false;
            OrderFromLeagueResults = false;
            PicksMade = 0;
            Prospects.Clear();
            Order.Clear();
            // 경기/순위 엔진 전까지 전력 약한 팀부터 지명하는 고정 가상 순위를 만든다.
            var teams = new List<TradeClub>(_trade.Clubs) { null };
            Order.AddRange(teams.OrderBy(c =>
            {
                var roster = Roster(c);
                return roster.FirstTeam.Count == 0 ? 0f : roster.FirstTeam.Average(Ability) + roster.FirstTeam.Count * 0.08f;
            }));
            // Independent annual cohort and player streams: save/load and scouting do not reroll talent.
            var cohort = new GameRandom(unchecked(year * 1039 + 71129));
            var rng = new GameRandom(unchecked(year * 479 + 20270101));
            double classStrength = cohort.NextDouble();
            var potentialQuota = PotentialQuota(classStrength);
            double pitcherShare = 0.45 + cohort.NextDouble() * 0.17;
            double collegeShare = 0.19 + cohort.NextDouble() * 0.14;
            string[] high = { "한빛고","청해고","백운고","남강고","성원고","동명고","서린고","해솔고","한결고","금호고","은산고","푸른고" };
            string[] college = { "한빛대","청해대","태원대","동명대","서린대","해솔대","연성대","은산대" };
            string[] positions = { "C","1B","2B","3B","SS","LF","CF","RF" };
            string[] pitches = { "슬라이더","커브","체인지업","포크","투심","커터" };
            // Preserve the old 600-name shuffle's draw count for talent generation.
            // Names now use a separate annual stream and are reserved against
            // every active domestic roster, FA, tryout and unsigned draft right.
            for(int i=599;i>0;i--)rng.Next(i+1);
            var nameRng=new GameRandom(unchecked(year*1879+63119));
            var usedNames=new HashSet<string>(teams.SelectMany(c=>Players(Roster(c))).Select(p=>p.Name));
            usedNames.UnionWith(PendingProspects().Select(c=>c.Player.Name));
            var nameSession=session??_finance.DifficultySession;
            if(nameSession?.FreeAgents!=null)usedNames.UnionWith(nameSession.FreeAgents.Candidates.Select(c=>c.Player.Name));
            if(nameSession?.Tryouts!=null)usedNames.UnionWith(nameSession.Tryouts.Candidates.Select(c=>c.Player.Name));
            var names=new string[ProspectCount];
            for(int i=0;i<names.Length;i++)names[i]=KoreanNamePool.NextUnique(nameRng,usedNames);
            var legacy = LegacyFathers(session, year);
            var publicScores = new Dictionary<DraftProspect, float>();
            for (int i = 0; i < ProspectCount; i++)
            {
                bool isCollege = rng.NextDouble() < collegeShare;
                bool pitcher = rng.NextDouble() < pitcherShare;
                PlayerData father = null;
                string achievement = null;
                GameRandom familyRng = null;
                if (!isCollege && legacy.Count > 0)
                {
                    (father, achievement) = legacy.Dequeue();
                    familyRng = new GameRandom(unchecked(AppearanceRules.Ensure(father).Seed * 31 + year * 479 + i));
                    if (familyRng.NextDouble() < 0.70) pitcher = father.IsPitcher;
                }
                // Draw the hidden ceiling from this year's remaining grade quota.
                // Current ability still depends on college/high-school readiness and tool variation.
                int ceiling = DrawPotential(rng, familyRng, potentialQuota, out int potentialBand);
                int gap = rng.Next(isCollege ? 5 : 12, isCollege ? 22 : 34);
                if (rng.NextDouble() < 0.13) gap -= 5; // polished prospects
                int baseline = Clamp(ceiling - gap, 38, 76);
                int archetype = rng.Next(5);
                var p = new PlayerData
                {
                    Name = names[i], Age = isCollege ? rng.Next(21, 24) : 18, IsCollegeGraduate = isCollege,
                    Type = pitcher ? PlayerType.Pitcher : PlayerType.Batter, ThrowHand = rng.NextDouble() < 0.72 ? "우" : "좌",
                    BatSide = rng.NextDouble() < 0.5 ? "우" : "좌", Nationality = "한국",
                    SalaryEok = LeagueEconomy.MinimumDomesticSalary(year), ContractYears = 1, PotentialOverall = ceiling,
                    Growth = Clamp(42 + (ceiling - baseline) + rng.Next(-12, 21), 35, 96),
                    Mental = rng.Next(52, 88), Durability = rng.Next(45, 94), Recovery = rng.Next(48, 94),
                    Professionalism = rng.Next(40, 94), Consistency = rng.Next(42, 90), Clutch = rng.Next(42, 91),
                    Teamwork = rng.Next(48, 94), Adaptability = rng.Next(45, 93)
                };
                if (pitcher)
                {
                    // Keep the starter share unchanged; reserve a quarter of relief prospects for CP.
                    double roleRoll = rng.NextDouble();
                    p.PrimaryPosition = roleRoll < .60 ? "SP" : roleRoll < .90 ? "RP" : "CP";
                    p.Stuff = RookieSkill(rng, baseline, archetype, 0);
                    p.Control = RookieSkill(rng, baseline, archetype, 1);
                    p.Velocity = RookieSkill(rng, baseline, archetype, 2);
                    p.Stamina = RookieSkill(rng, baseline, archetype, 3);
                    if (p.PrimaryPosition == "SP") p.Stamina = Clamp(p.Stamina + 4, 35, 94);
                    else p.Stamina = Clamp(p.Stamina - 4, 35, 94);
                    p.PitchSkills.Add("포심 " + p.GetGrade(p.Stuff));
                    var repertoire = pitches.ToList();
                    int pitchCount = p.PrimaryPosition == "SP" ? rng.Next(2, 4) : rng.Next(1, 3);
                    for (int j = 0; j < pitchCount; j++)
                    {
                        int index = rng.Next(repertoire.Count);
                        p.PitchSkills.Add(repertoire[index] + " " + p.GetGrade(Clamp(p.Stuff - j * 4 + rng.Next(-8, 5), 35, 95)));
                        repertoire.RemoveAt(index);
                    }
                }
                else
                {
                    p.PrimaryPosition = positions[rng.Next(positions.Length)];
                    p.Contact = RookieSkill(rng, baseline, archetype, 0);
                    p.Power = RookieSkill(rng, baseline, archetype, 1);
                    p.Discipline = RookieSkill(rng, baseline, archetype, 2);
                    p.Athleticism = RookieSkill(rng, baseline, archetype, 3);
                }
                p.PositionSkills.Add(p.PrimaryPosition + " A");
                if (father != null)
                {
                    usedNames.Remove(p.Name);
                    familyRng.Next(30); // preserve the former family-name draw before inherited skills
                    p.Name = LegacyName(father, usedNames, nameRng);
                    p.LegacyFather = father;
                    p.LegacyFatherAchievement = achievement;
                    p.LegacyDraftClassYear = year;
                    father.LegacySon = p;
                    InheritTool(p, father, familyRng);
                }
                FitPotentialBand(p, PotentialCeilings[potentialBand]);
                p.PotentialOverall = Math.Max(ceiling, (int)Math.Ceiling(Ability(p)));
                PlayerSkillRules.Assign(p);
                var face = AppearanceRules.Ensure(p, unchecked(year * 1009 + i));
                if (father != null)
                {
                    var parentFace = AppearanceRules.Ensure(father);
                    face.Eyes = parentFace.Eyes;
                    face.Nose = parentFace.Nose;
                    if (familyRng.NextDouble() < 0.55) face.Face = parentFace.Face;
                    if (familyRng.NextDouble() < 0.55) face.Skin = parentFace.Skin;
                }
                // Amateur results reflect current skills, opposition and small-sample noise,
                // not the hidden career ceiling.
                float apparent = Ability(p) + rng.Next(-14, 15) - (isCollege ? 4 : 0);
                int games = rng.Next(12, 38);
                string stats = pitcher ?
                    games + "G  ERA " + Math.Max(0.35f, 6.4f - apparent * 0.073f + rng.Next(-6, 7) * 0.08f).ToString("0.00") +
                    "  K/9 " + Math.Max(3.5f, (p.Stuff + p.Velocity) * 0.09f + rng.Next(-15, 16) * 0.1f).ToString("0.0") :
                    games + "G  OPS " + Math.Max(0.35f, 0.35f + apparent * 0.009f + rng.Next(-8, 9) * 0.01f).ToString("0.000") +
                    "  AVG " + Math.Max(0.14f, 0.10f + p.Contact * 0.0035f + rng.Next(-30, 31) * 0.001f).ToString("0.000");
                var prospect = new DraftProspect
                {
                    Player = p, School = isCollege ? college[rng.Next(college.Length)] : high[rng.Next(high.Length)],
                    AmateurStats = stats, ScoutSeed = rng.Next(1, int.MaxValue)
                };
                prospect.Combine = DraftCombine.Generate(prospect,year-1);
                Prospects.Add(prospect);
                // Rankings use noisy present-day evidence only. Keep the same
                // talent-generation RNG consumption for the subsequent prospects.
                float observation = Ability(p) + rng.Next(-15, 16);
                publicScores[prospect] = apparent * .56f + observation * .32f +
                    DraftCombine.AthleticSignal(prospect.Combine) * .12f + rng.Next(-6, 7);
            }
            Prospects.Sort((a, b) => publicScores[b].CompareTo(publicScores[a]));
            for (int i = 0; i < Prospects.Count; i++) Prospects[i].PublicRank = i + 1;
        }

        private static int RookieSkill(GameRandom rng, int baseline, int archetype, int slot)
        {
            // Four specialist profiles and one balanced profile. A standout skill
            // is offset by weaker tools; the overall ceiling still bounds the average.
            int modifier = archetype == 4 ? 0 : archetype == slot ? 13 : -4;
            return Clamp(baseline + modifier + rng.Next(-8, 9), 35, 96);
        }

        public string RemainingClassReport(int evaluation)
        {
            if (Prospects.Count == 0) return "잔여 유망주가 없습니다.";
            var grades = Prospects.GroupBy(c => StarRating(c, evaluation).Current)
                .ToDictionary(g => g.Key, g => g.Count());
            var positions = Prospects.GroupBy(c => c.Player.PrimaryPosition)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                .Select(g => g.Key + " " + g.Count() + "명");
            int pitchers = Prospects.Count(c => c.Player.IsPitcher);
            int college = Prospects.Count(c => c.Player.IsCollegeGraduate);
            int top = Prospects.Count(c => c.PublicRank <= 20);
            return "잔여 " + Prospects.Count + "명 / 공개 상위 20위 중 " + top + "명\n" +
                "야구인 2세 " + Prospects.Count(c => c.Player.LegacyFather != null) + "명\n" +
                "투수 " + pitchers + "명 / 야수 " + (Prospects.Count - pitchers) + "명\n" +
                "고교 " + (Prospects.Count - college) + "명 / 대학 " + college + "명\n\n" +
                "현재 기량 추정 등급\n" + string.Join("  ", Enumerable.Range(1, 10).Reverse()
                    .Select(g => ScoutingStars.Label(g) + "별 " + (grades.TryGetValue(g, out int n) ? n : 0) + "명")) +
                "\n\n포지션별 잔여 인원\n" + string.Join("  ", positions) +
                "\n\n현재 기량의 추정치입니다. 잠재력은 지명 및 계약 전에는 공개하지 않습니다.";
        }

        private static int Estimate(DraftProspect c, float actual, int evaluation, int slot, int observation)
        {
            int error = Clamp(19 - (evaluation - 40) / 4 - observation * 5, 2, 19);
            int seed = unchecked(c.ScoutSeed + slot * 809);
            var rng = new Random(seed);
            return Clamp((int)Math.Round(actual + (rng.NextDouble() * 2 - 1) * error), 35, 99);
        }

        public ScoutStarRating StarRating(DraftProspect c, int evaluation)
        {
            int current = Estimate(c, Ability(c.Player), evaluation, 0, c.ObservationLevel);
            return new ScoutStarRating(ScoutingStars.Tier(current), 0);
        }
        public string CurrentGrade(DraftProspect c, int evaluation) => ScoutingStars.GradeLabel(StarRating(c, evaluation).Current);
        public string PotentialGrade(DraftProspect c, int evaluation) => "비공개";
        public string Confidence(DraftProspect c, int evaluation)
        {
            int value = evaluation + c.ObservationLevel * 12;
            return value >= 95 ? "높음" : value >= 75 ? "보통" : "낮음";
        }
        public string DetailedGrades(DraftProspect c, int evaluation)
        {
            var p = c.Player;
            var labels = p.IsPitcher ? new[] { "구위","제구","구속","체력" } : new[] { "컨택","파워","선구","운동" };
            var stats = p.IsPitcher ? new[] { p.Stuff,p.Control,p.Velocity,p.Stamina } : new[] { p.Contact,p.Power,p.Discipline,p.Athleticism };
            return string.Join("   ", labels.Select((label, i) => label + " " + p.GetGrade(Estimate(c, stats[i], evaluation, 3 + i, c.ObservationLevel))));
        }

        // Current market and outstanding signing rights. A signed rookie is
        // evaluated normally in the professional roster; never scan all historic
        // classes for every player in the league search.
        public IEnumerable<DraftProspect> PendingProspects()
        {
            for(int i=History.Count-1;i>=0;i--)
            {
                var pick=History[i];
                if(pick.ClassYear<ClassYear-1)yield break;
                if(pick.Status==DraftPickStatus.Pending&&pick.Prospect!=null)yield return pick.Prospect;
            }
        }
        public DraftProspect UncontractedProspect(PlayerData p)
        {
            if(p==null||p.Retired||p.IsForeignPlayer||p.DraftOverall>0||p.Age>25)return null;
            return Prospects.FirstOrDefault(c=>c.Player==p)??PendingProspects().FirstOrDefault(c=>c.Player==p);
        }
        public void BackfillCombineReports()
        {
            // Do not invent old measurements for players whose pro careers have
            // already begun. Existing visible rankings and stats remain unchanged.
            foreach(var c in Prospects)
                if(c.Combine==null)c.Combine=DraftCombine.Generate(c,ClassYear-1);
            foreach(var pick in History.Where(h=>h.Status==DraftPickStatus.Pending&&h.Prospect!=null))
                if(pick.Prospect.Combine==null)pick.Prospect.Combine=DraftCombine.Generate(pick.Prospect,pick.ClassYear-1);
        }
        public string ObservationProblem(DraftProspect c)
        {
            if(c==null||Complete||!Prospects.Contains(c))return "지명 전 유망주만 추가 관찰할 수 있습니다.";
            if(c.ObservationLevel>=2)return "추가 관찰은 두 번까지 가능합니다.";
            if(_finance.CashEok+.0001f<ObservationPriceEok)return "스카우팅 비용을 지출할 현금이 부족합니다.";
            return null;
        }
        public string Observe(DraftProspect c)
        {
            string problem=ObservationProblem(c);
            if(problem!=null)return problem;
            if (!_finance.TrySpend(ObservationPriceEok, _finance.Facilities?.CurrentDate ?? new DateTime(ClassYear - 1, 1, 1), BudgetCategory.Recruitment, "신인 추가 관찰")) return "스카우팅 비용을 지출할 현금이 부족합니다.";
            c.ObservationLevel++;
            return null;
        }

        public int OwnOrder => Order.IndexOf(null) + 1;

        public void ApplyLeagueOrder(IEnumerable<TradeClub> worstFirst)
        {
            if (Started) return;
            var order = worstFirst.ToList();
            if (order.Count != ClubCount || order.Distinct().Count() != ClubCount ||
                order.Count(c => c == null) != 1 || order.Any(c => c != null && !_trade.Clubs.Contains(c))) return;
            Order.Clear(); Order.AddRange(order);
            OrderFromLeagueResults = true;
        }
        public void Start(DateTime date, GameSession session = null)
        {
            if (Started || date != EventDate(ClassYear - 1)) return;
            session?.Rivals.PrepareDraft(session, date);
            Started = true;
            AutoUntilOwnTurn();
        }

        public string Advance(DateTime date, TryoutMarket tryouts = null, GameSession session = null)
        {
            // High-school prospects are 18 in the draft year and 19 in their entry year.
            // Only touch the entry-year class; normal annual aging remains in FA settlement.
            foreach(var pick in History)
                if(pick.ClassYear==date.Year && pick.Prospect?.Player!=null &&
                    !pick.Prospect.Player.IsCollegeGraduate && pick.Prospect.Player.Age==18)
                    pick.Prospect.Player.Age=19;
            if(ClassYear==date.Year)
                foreach(var prospect in Prospects)
                    if(!prospect.Player.IsCollegeGraduate && prospect.Player.Age==18)
                        prospect.Player.Age=19;
            int exited = tryouts?.Supply.Advance(tryouts, date) ?? 0;
            int expired = 0, entrants = 0;
            foreach (var pick in History)
            {
                if (pick.Status == DraftPickStatus.Pending && date.Date > pick.RightsDeadline)
                {
                    pick.Status = DraftPickStatus.Expired;
                    if (pick.IsOwn) expired++;
                }
            }
            foreach (var pick in History)
            {
                if (pick.IsOwn || pick.Status != DraftPickStatus.Pending || date.Date > pick.RightsDeadline) continue;
                if (DomesticCount(pick.Club.Roster) < DomesticRosterLimit && pick.Club.CashEok + 0.0001f >= pick.AskingBonusEok)
                    CompleteContract(pick, pick.AskingBonusEok);
            }
            if (tryouts != null) entrants += tryouts.Supply.ImportUnsigned(tryouts, History, date);
            if (date.Year + 1 > ClassYear && Complete)
            {
                if (tryouts != null) entrants += tryouts.Supply.ImportUndrafted(tryouts, Prospects, ClassYear, date);
                Generate(date.Year + 1, session);
                if (session != null)
                    foreach (var prospect in Prospects.Where(c => c.Player.LegacyFather != null))
                    {
                        var son = prospect.Player;
                        var father = son.LegacyFather;
                        // Prospect abilities remain in the draft scouting UI, not in a direct full-profile link.
                        session.Newsroom.Publish(date, NewsCategory.Market, "레전드의 아들 " + son.Name + ", 신인 드래프트 도전",
                            father.Name + "(" + father.PrimaryPosition + ", " + son.LegacyFatherAchievement + ")의 아들 " +
                            son.Name + "이 " + prospect.School + " 출신 " + son.PrimaryPosition + " 유망주로 " +
                            ClassYear + "년 신인 드래프트 대상에 포함됐다. 아버지의 뒤를 이을지 야구계의 관심이 모인다.",
                            own: session.Career.Retirement(father)?.LastClubId == 0 || Players(session.Roster).Contains(father) ||
                                CareerData.Totals(session.League, father, 0).Played);
                    }
            }
            if (date == EventDate(ClassYear - 1)) Start(date, session);
            return (expired > 0 ? "\n\n신인 미계약 " + expired + "명 교섭권 만료" : "") +
                (entrants > 0 || exited > 0 ? "\n\n선수 수급: 신인 시장 유입 " + entrants + "명 / 미계약 활동 종료 " + exited + "명" : "");
        }

        private float AskingBonus(DraftProspect c, int overall)
        {
            float[] rounds = { 3.2f, 1.8f, 1.15f, 0.82f, 0.60f, 0.48f, 0.40f, 0.33f, 0.27f, 0.24f, 0.20f };
            int index = (overall - 1) / ClubCount;
            float adjustment = 1.12f - ((overall - 1) % ClubCount) * 0.025f;
            return Round(rounds[index] * adjustment * (c.Player.IsCollegeGraduate ? 0.94f : 1f) * LeagueEconomy.SalaryIndex(ClassYear - 1));
        }

        private DraftPick Record(DraftProspect c, TradeClub club)
        {
            var pick = new DraftPick
            {
                ClassYear = ClassYear, Overall = PicksMade + 1, Club = club, Prospect = c,
                Status = c == null ? DraftPickStatus.Passed : DraftPickStatus.Pending,
                AskingBonusEok = c == null ? 0f : AskingBonus(c, PicksMade + 1)
            };
            if(c!=null&&c.Combine==null)c.Combine=DraftCombine.Generate(c,ClassYear-1);
            History.Add(pick);
            if (c != null) Prospects.Remove(c);
            PicksMade++;
            return pick;
        }

        private DraftProspect SelectAI(TradeClub club, int evaluation, bool useObserved)
        {
            var roster = Roster(club);
            float pitcherRatio = roster.SecondTeam.Count == 0 ? 0.5f :
                (float)roster.SecondTeam.Count(p => p.IsPitcher) / roster.SecondTeam.Count;
            string strategy = club == null ? "균형 운영" : club.Strategy;
            float currentWeight = strategy == "리빌딩" ? .50f : strategy == "우승 도전" ? .76f : .64f;
            return Prospects.OrderByDescending(c =>
            {
                int observed = useObserved ? c.ObservationLevel : 0;
                float current = Estimate(c, Ability(c.Player), evaluation, 0, observed);
                // Age, public rank and combine records are clues, never a hidden-ceiling estimate.
                float rankSignal=85f-(Math.Max(1,c.PublicRank)-1)*.16f;
                float evidence=rankSignal*.68f+DraftCombine.AthleticSignal(c.Combine)*.32f;
                float youth=strategy=="리빌딩"?Math.Max(0,23-c.Player.Age)*1.05f:0f;
                float need = (c.Player.IsPitcher ? 0.50f - pitcherRatio : pitcherRatio - 0.50f) * 14f;
                if (club != null && c.Player.PrimaryPosition == club.PriorityPosition) need += 4f;
                return current*currentWeight+evidence*(1f-currentWeight)+youth+need;
            }).FirstOrDefault();
        }

        private void AutoUntilOwnTurn()
        {
            while (InProgress && !IsOwnTurn)
            {
                var club = CurrentClub;
                var roster = club.Roster;
                int pending = History.Count(p => p.Club == club && p.ClassYear == ClassYear && p.Status == DraftPickStatus.Pending);
                var c = DomesticCount(roster) + pending >= DomesticRosterLimit || club.CashEok < 0.10f ?
                    null : SelectAI(club, club.Negotiation, false);
                var pick = Record(c, club);
                if (c != null)
                {
                    // 상대 구단은 계약금을 즉시 지급한다. 부족할 경우 지명권만 보유한다.
                    if (club.CashEok + 0.0001f >= pick.AskingBonusEok)
                        CompleteContract(pick, pick.AskingBonusEok);
                }
            }
        }

        public string SelectOwn(DraftProspect c)
        {
            if (!IsOwnTurn) return "우리 구단 지명 차례가 아닙니다.";
            if (!Prospects.Contains(c)) return "이미 지명된 선수입니다.";
            Record(c, null);
            AutoUntilOwnTurn();
            return null;
        }

        public void PassOwn()
        {
            if (!IsOwnTurn) return;
            Record(null, null);
            AutoUntilOwnTurn();
        }

        public void DelegateRemaining(int evaluation)
        {
            while (IsOwnTurn)
            {
                int pending = History.Count(p => p.IsOwn && p.Status == DraftPickStatus.Pending);
                if (DomesticCount(_own) + pending >= DomesticRosterLimit || Prospects.Count == 0)
                {
                    PassOwn();
                    continue;
                }
                var c = SelectAI(null, evaluation, true);
                Record(c, null);
                // 지명만 일임한다. 계약금 지출은 사용자가 개별 또는 일괄 승인한다.
                AutoUntilOwnTurn();
            }
        }

        public string ReviewContract(DraftPick pick, float bonus, int negotiation, DateTime date)
            => ReviewContractAt(pick, bonus, negotiation, date, DomesticCount(_own), _finance.CashEok);

        private string ReviewContractAt(DraftPick pick, float bonus, int negotiation, DateTime date, int domesticCount, float cash)
        {
            if (pick == null || pick.Prospect?.Player == null || !History.Contains(pick) || !pick.IsOwn || pick.Status != DraftPickStatus.Pending)
                return "교섭 가능한 지명 선수가 아닙니다.";
            if (date.Date > pick.RightsDeadline) return "계약교섭권이 만료되었습니다.";
            if (domesticCount >= DomesticRosterLimit) return "국내 선수단 68명 정원에 도달했습니다.";
            if (float.IsNaN(bonus) || float.IsInfinity(bonus) || bonus < 0f || bonus > 100f)
                return "계약금은 0~100억 사이로 입력해야 합니다.";
            if (cash + 0.0001f < bonus) return "계약금을 지불할 현금이 부족합니다.";
            float minimum = pick.AskingBonusEok * (0.92f - Math.Max(0, negotiation - 50) * 0.002f);
            if (bonus + 0.0001f < minimum) return "선수가 계약금을 거절했습니다. 조건을 개선하세요.";
            return null;
        }

        // Preflight is read-only. Use the same validation as individual contracts,
        // reserving the expected cash and domestic slots in draft order.
        public List<(DraftPick Pick, string Problem)> PlanOwnBatch(int negotiation, DateTime date)
        {
            var plan = new List<(DraftPick Pick, string Problem)>();
            int count = DomesticCount(_own);
            float cash = _finance.CashEok;
            foreach (var pick in History.Where(p => p.IsOwn && p.Status == DraftPickStatus.Pending)
                .OrderBy(p => p.ClassYear).ThenBy(p => p.Overall))
            {
                string issue = ReviewContractAt(pick, pick.AskingBonusEok, negotiation, date, count, cash);
                plan.Add((pick, issue));
                if (issue == null) { count++; cash -= pick.AskingBonusEok; }
            }
            return plan;
        }

        // Only execute the explicitly confirmed preview rows; revalidate current state
        // on each contract and keep unsuccessful players pending for individual negotiation.
        public List<(DraftPick Pick, string Problem)> SignOwnBatch(IEnumerable<DraftPick> confirmed, int negotiation, DateTime date)
        {
            var results = new List<(DraftPick Pick, string Problem)>();
            foreach(var pick in confirmed.Where(p=>p!=null).Distinct().OrderBy(p=>p.ClassYear).ThenBy(p=>p.Overall).ToList())
                results.Add((pick, SignOwn(pick,pick.AskingBonusEok,negotiation,date)));
            return results;
        }

        public string SignOwn(DraftPick pick, float bonus, int negotiation, DateTime date)
        {
            string problem = ReviewContract(pick, bonus, negotiation, date);
            if (problem != null) return problem;
            CompleteContract(pick, bonus);
            _finance.Budget.Record(date, BudgetCategory.Recruitment, bonus, "신인 계약금 · " + pick.Prospect.Player.Name);
            JoiningCeremony.Record(_finance.DifficultySession, pick.Prospect.Player, date, "신인 드래프트",
                pick.ClassYear + "년 입단 · " + pick.Round + "라운드 전체 " + pick.Overall + "순위\n" +
                "첫 계약 1년 · 연봉 " + JoiningCeremony.Money(LeagueEconomy.MinimumDomesticSalary(pick.ClassYear)) + "\n계약금 " + JoiningCeremony.Money(pick.PaidBonusEok),
                pick.Prospect.Player.LegacyFather == null ?
                    "꿈꾸던 프로 선수가 되었습니다. 이 유니폼이 자랑스러울 수 있도록 매일 성장하겠습니다." :
                    "아버지처럼 사랑받는 선수가 되고 싶습니다. 이제는 제 이름으로 이 팀의 역사를 쓰겠습니다.");
            return null;
        }

        public void DeclineOwn(DraftPick pick)
        {
            if (pick != null && History.Contains(pick) && pick.IsOwn && pick.Status == DraftPickStatus.Pending)
                pick.Status = DraftPickStatus.Declined;
        }

        private void CompleteContract(DraftPick pick, float bonus)
        {
            if (pick.Club == null) _finance.CashEok -= bonus;
            else pick.Club.CashEok -= bonus;
            var p = pick.Prospect.Player;
            p.DraftEntrySeason = pick.ClassYear;
            p.DraftRound = pick.Round;
            p.DraftOverall = pick.Overall;
            p.DraftSigningBonusEok = bonus;
            p.ServiceSeasons = 0;
            p.SalaryEok = LeagueEconomy.MinimumDomesticSalary(pick.ClassYear);
            p.ContractYears = 1;
            p.FAProtectionExemptSeason = pick.ClassYear;
            p.TradeBlockedUntil = new DateTime(pick.ClassYear, 1, 1);
            CareerPayHistory.CaptureContract(p, pick.ClassYear);
            Roster(pick.Club).AddToSecondTeam(p);
            pick.PaidBonusEok = bonus;
            pick.Status = DraftPickStatus.Signed;
        }
    }
}

