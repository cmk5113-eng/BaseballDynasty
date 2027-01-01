using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum PlayerType
    {
        Pitcher,
        Batter
    }

    public enum RosterLevel
    {
        FirstTeam,
        SecondTeam
    }

    [Flags]
    public enum PlayerSpecialSkill
    {
        None = 0,
        LeftBatterKiller = 1 << 0,
        LeftPitcherKiller = 1 << 1,
        LoneAce = 1 << 2,
        GiantKiller = 1 << 3,
        AceKiller = 1 << 4,
        RivalrySpirit = 1 << 5,
        Slugger = 1 << 6,
        Superstar = 1 << 7,
        LaserThrow = 1 << 8,
        SprayHitter = 1 << 9,
        Closer = 1 << 10,
        ChanceMaker = 1 << 11,
        WalkMachine = 1 << 12,
        PinchHitSpecialist = 1 << 13,
        BaseStealer = 1 << 14,
        IronWall = 1 << 15,
        RightPitcherKiller = 1 << 16,
        ContactHitter = 1 << 17,
        CrisisManager = 1 << 18,
        InningsEater = 1 << 19,
        RightBatterKiller = 1 << 20,
        CommandMaster = 1 << 21,
        StrikeoutMachine = 1 << 22,
        GroundBallInducer = 1 << 23,
        BullpenHeart = 1 << 24,
        BigGamePlayer = 1 << 25,
        FranchiseStar = 1 << 26,
        Mentor = 1 << 27,
        BoxOfficeStar = 1 << 28,
        Utility = 1 << 29,
        IronMan = 1 << 30
    }

    // Zero is B so existing save traits retain exactly their previous strength.
    public enum SpecialSkillGrade { B = 0, C = 1, A = 2, S = 3 }

    public static class PlayerSkillRules
    {
        private static readonly PlayerSpecialSkill[] All =
        {
            PlayerSpecialSkill.LeftBatterKiller, PlayerSpecialSkill.LeftPitcherKiller, PlayerSpecialSkill.LoneAce,
            PlayerSpecialSkill.GiantKiller, PlayerSpecialSkill.AceKiller, PlayerSpecialSkill.RivalrySpirit,
            PlayerSpecialSkill.Slugger, PlayerSpecialSkill.Superstar, PlayerSpecialSkill.LaserThrow,
            PlayerSpecialSkill.SprayHitter, PlayerSpecialSkill.Closer, PlayerSpecialSkill.ChanceMaker,
            PlayerSpecialSkill.WalkMachine, PlayerSpecialSkill.PinchHitSpecialist, PlayerSpecialSkill.BaseStealer,
            PlayerSpecialSkill.IronWall, PlayerSpecialSkill.RightPitcherKiller, PlayerSpecialSkill.ContactHitter,
            PlayerSpecialSkill.CrisisManager, PlayerSpecialSkill.InningsEater, PlayerSpecialSkill.RightBatterKiller,
            PlayerSpecialSkill.CommandMaster, PlayerSpecialSkill.StrikeoutMachine, PlayerSpecialSkill.GroundBallInducer,
            PlayerSpecialSkill.BullpenHeart, PlayerSpecialSkill.BigGamePlayer, PlayerSpecialSkill.FranchiseStar,
            PlayerSpecialSkill.Mentor, PlayerSpecialSkill.BoxOfficeStar, PlayerSpecialSkill.Utility,
            PlayerSpecialSkill.IronMan
        };
        private static readonly string[] Names =
        {
            "좌타킬러", "좌투킬러", "론에이스", "자이언트킬러", "에이스킬러",
            "승부의식", "거포본능", "슈퍼스타", "레이저송구", "스프레이히터",
            "끝판왕", "찬스메이커", "출루머신", "대타전문가", "발야구",
            "철벽수비", "우투킬러", "교타자", "위기관리", "이닝이터",
            "우타킬러", "제구장인", "탈삼진머신", "땅볼유도", "불펜의 심장",
            "큰경기 체질", "프랜차이즈 스타", "멘토", "흥행보증수표", "유틸리티",
            "금강불괴"
        };
        private static readonly string[] Descriptions =
        {
            "좌타자 상대 구위·제구 +5", "좌투수 상대 컨택·파워·선구안 +5",
            "팀이 뒤질 때 주요 능력 +4", "경기 전 순위가 더 높은 팀 상대 주요 능력 +4",
            "상대 1·2선발이 실제 투구할 때 컨택·파워·선구안 +5", "라이벌 강도 45 이상인 상대 팀과 경기 시 주요 능력 +4",
            "타격 시 파워 +7", "7회 이후 2점차 이내 주요 능력 +5 / 인기도 상승량 +30%",
            "외야 추가 진루 억제 / 내야 병살 / 포수 도루 저지 강화", "타격 시 컨택 +5·선구안 +2",
            "9회 이후 1~3점 리드에서 마무리 투입 시 구위·제구 +7", "2·3루 주자가 있을 때 컨택·파워·선구안 +5",
            "볼넷 확률 +2%p", "대타 첫 타석 컨택·파워·선구안 +6",
            "도루 성공 확률 +6%p", "실제 수비 위치의 수비 적성 보정 +20 (인플레이 아웃 및 병살 강화)",
            "우투수 상대 컨택·파워·선구안 +5", "삼진 확률 -2.5%p",
            "2·3루 주자가 있을 때 구위·제구 +5", "투구 피로와 누적 투구 부담 20% 감소",
            "우타자 상대 구위·제구 +5", "볼넷 허용 확률 -2%p",
            "탈삼진 확률 +2.5%p", "내야 타구 가중치 +25% / 내야 병살 확률 +3%p",
            "마무리를 제외한 구원 등판 시 구위·제구 +5", "포스트시즌 주요 능력 +5",
            "1군 활동 시 구단 팬 충성도 매일 +0.012", "같은 주 포지션의 25세 이하 후배 성장 +10% (활동 베테랑 중 최고 효과)",
            "경기 관중 수요 +2%p / 구단 상품 매출 +8%", "주 포지션 외 수비 페널티 35% 완화 (야수)",
            "부상 발생 위험 20% 감소"
        };

        public const int MaxSkills = 5;
        public const int MaxInnateSkills = 3;
        public static bool Has(PlayerData p, PlayerSpecialSkill skill) => p != null && (p.SpecialSkills & skill) != 0;
        public static int Count(PlayerData p)
        {
            uint bits = p == null ? 0u : (uint)p.SpecialSkills;
            int count = 0;
            while (bits != 0) { bits &= bits - 1; count++; }
            return count;
        }
        public static string Name(PlayerSpecialSkill skill) => Names[Index(skill)];
        public static bool CanLearn(PlayerData p, PlayerSpecialSkill skill)
        {
            uint bit = (uint)skill;
            if (p == null || p.Retired || bit == 0 || (bit & (bit - 1)) != 0 || bit > (1u << 30) ||
                Count(p) >= MaxSkills || Has(p,skill)) return false;
            switch (skill)
            {
                case PlayerSpecialSkill.Closer:
                case PlayerSpecialSkill.BullpenHeart:
                    return p.IsPitcher && (p.PrimaryPosition == "RP" || p.PrimaryPosition == "CP");
                case PlayerSpecialSkill.LeftBatterKiller:
                case PlayerSpecialSkill.RightBatterKiller:
                case PlayerSpecialSkill.CrisisManager:
                case PlayerSpecialSkill.InningsEater:
                case PlayerSpecialSkill.CommandMaster:
                case PlayerSpecialSkill.StrikeoutMachine:
                case PlayerSpecialSkill.GroundBallInducer:
                    return p.IsPitcher;
                case PlayerSpecialSkill.LaserThrow:
                case PlayerSpecialSkill.IronWall:
                case PlayerSpecialSkill.Utility:
                    return !p.IsPitcher && p.PrimaryPosition != "DH";
                case PlayerSpecialSkill.LeftPitcherKiller:
                case PlayerSpecialSkill.RightPitcherKiller:
                case PlayerSpecialSkill.AceKiller:
                case PlayerSpecialSkill.Slugger:
                case PlayerSpecialSkill.SprayHitter:
                case PlayerSpecialSkill.ChanceMaker:
                case PlayerSpecialSkill.WalkMachine:
                case PlayerSpecialSkill.PinchHitSpecialist:
                case PlayerSpecialSkill.BaseStealer:
                case PlayerSpecialSkill.ContactHitter:
                    return !p.IsPitcher;
                default:
                    return true;
            }
        }
        public static bool TryLearn(PlayerData p, PlayerSpecialSkill skill, SpecialSkillGrade grade)
        {
            if (!CanLearn(p,skill) || (int)grade < 0 || (int)grade > 3) return false;
            SetGrade(p,skill,grade);
            p.SpecialSkills |= skill;
            return true;
        }
        private static int Index(PlayerSpecialSkill skill)
        {
            uint bits = (uint)skill;
            if (bits == 0 || (bits & (bits - 1)) != 0 || bits > (1u << 30)) throw new ArgumentOutOfRangeException(nameof(skill));
            int index = 0;
            while ((bits >>= 1) != 0) index++;
            return index;
        }
        public static SpecialSkillGrade Grade(PlayerData p, PlayerSpecialSkill skill) =>
            (SpecialSkillGrade)((p.SpecialSkillGrades >> (Index(skill) * 2)) & 3UL);
        public static void SetGrade(PlayerData p, PlayerSpecialSkill skill, SpecialSkillGrade grade)
        {
            int shift = Index(skill) * 2;
            if ((int)grade < 0 || (int)grade > 3) throw new ArgumentOutOfRangeException(nameof(grade));
            p.SpecialSkillGrades = (p.SpecialSkillGrades & ~(3UL << shift)) | ((ulong)grade << shift);
        }
        public static float Scale(PlayerData p, PlayerSpecialSkill skill)
        {
            if (!Has(p, skill)) return 0f;
            return Grade(p, skill) switch
            {
                SpecialSkillGrade.C => .70f, SpecialSkillGrade.A => 1.30f, SpecialSkillGrade.S => 1.60f, _ => 1f
            };
        }
        private static int Rating(PlayerData p, PlayerSpecialSkill skill, int baseValue) =>
            (int)Math.Round(baseValue * Scale(p, skill), MidpointRounding.AwayFromZero);
        public static string Text(PlayerData p, bool detailed = false)
        {
            var items = new List<string>();
            for (int i = 0; i < All.Length; i++)
                if (Has(p, All[i])) items.Add(Names[i] + " [" + Grade(p, All[i]) + "]" +
                    (detailed ? " · " + Descriptions[i] + (Grade(p, All[i]) == SpecialSkillGrade.B ? "" : " (B 기준 ×" + Scale(p, All[i]).ToString("0.00") + ")") : ""));
            return items.Count == 0 ? "없음" : string.Join(detailed ? "\n" : " / ", items);
        }

        // Deterministic, independent of match/market RNG. At most three innate traits.
        public static void Assign(PlayerData p)
        {
            unchecked
            {
                int seed = 173;
                foreach (char c in (p.Name ?? "") + "|" + (p.Nationality ?? "") + "|" + (p.PrimaryPosition ?? "")) seed = seed * 31 + c;
                seed = (((seed * 31 + p.Age) * 31 + p.Clutch) * 31 + p.Growth) * 31 + p.Durability;
                var rng = new GameRandom(seed);
                var grades = new GameRandom(seed ^ 0x4b1d5c23);
                int roll = rng.Next(100);
                int count = roll < 28 ? 0 : roll < 75 ? 1 : roll < 95 ? 2 : MaxInnateSkills;
                p.SpecialSkills = PlayerSpecialSkill.None;
                p.SpecialSkillGrades = 0;
                var pool = new List<(PlayerSpecialSkill Skill, int Weight)>();
                pool.Add((PlayerSpecialSkill.LoneAce, 5));
                pool.Add((PlayerSpecialSkill.GiantKiller, 5));
                pool.Add((PlayerSpecialSkill.RivalrySpirit, 5));
                pool.Add((PlayerSpecialSkill.Superstar, p.Clutch >= 75 ? 5 : 2));
                pool.Add((PlayerSpecialSkill.BigGamePlayer, 4));
                pool.Add((PlayerSpecialSkill.FranchiseStar, 3));
                pool.Add((PlayerSpecialSkill.Mentor, 3));
                pool.Add((PlayerSpecialSkill.BoxOfficeStar, 3));
                pool.Add((PlayerSpecialSkill.IronMan, p.Durability >= 75 ? 7 : 3));
                if (p.IsPitcher)
                {
                    pool.Add((PlayerSpecialSkill.LeftBatterKiller, 9));
                    pool.Add((PlayerSpecialSkill.RightBatterKiller, 8));
                    pool.Add((PlayerSpecialSkill.CrisisManager, p.Clutch >= 75 ? 8 : 4));
                    pool.Add((PlayerSpecialSkill.InningsEater, p.Stamina >= 75 ? 8 : 4));
                    pool.Add((PlayerSpecialSkill.CommandMaster, p.Control >= 75 ? 8 : 4));
                    pool.Add((PlayerSpecialSkill.StrikeoutMachine, p.Stuff >= 75 ? 8 : 4));
                    pool.Add((PlayerSpecialSkill.GroundBallInducer, 6));
                    if (p.PrimaryPosition == "RP" || p.PrimaryPosition == "CP")
                    {
                        pool.Add((PlayerSpecialSkill.Closer, p.PrimaryPosition == "CP" ? 10 : 4));
                        pool.Add((PlayerSpecialSkill.BullpenHeart, p.PrimaryPosition == "RP" ? 10 : 4));
                    }
                }
                else
                {
                    pool.Add((PlayerSpecialSkill.LeftPitcherKiller, 8));
                    pool.Add((PlayerSpecialSkill.RightPitcherKiller, 8));
                    pool.Add((PlayerSpecialSkill.AceKiller, 5));
                    pool.Add((PlayerSpecialSkill.ChanceMaker, p.Clutch >= 75 ? 8 : 4));
                    pool.Add((PlayerSpecialSkill.WalkMachine, p.Discipline >= 75 ? 8 : 4));
                    pool.Add((PlayerSpecialSkill.PinchHitSpecialist, 5));
                    pool.Add((PlayerSpecialSkill.ContactHitter, p.Contact >= 75 ? 8 : 4));
                    if (p.Athleticism >= 60) pool.Add((PlayerSpecialSkill.BaseStealer, p.Athleticism >= 75 ? 8 : 4));
                    if (p.PrimaryPosition != "DH")
                    {
                        pool.Add((PlayerSpecialSkill.Utility, 6));
                        if (p.Athleticism >= 60)
                        {
                            pool.Add((PlayerSpecialSkill.LaserThrow, 5));
                            pool.Add((PlayerSpecialSkill.IronWall, p.Athleticism >= 75 ? 8 : 4));
                        }
                    }
                    if (p.Power >= 65) pool.Add((PlayerSpecialSkill.Slugger, p.Power >= 78 ? 9 : 4));
                    if (p.Contact >= 60) pool.Add((PlayerSpecialSkill.SprayHitter, p.Contact >= 75 ? 9 : 4));
                }
                while (count-- > 0 && pool.Count > 0)
                {
                    int total = 0;
                    foreach (var entry in pool) total += entry.Weight;
                    int pick = rng.Next(total);
                    for (int i = 0; i < pool.Count; i++)
                    {
                        pick -= pool[i].Weight;
                        if (pick >= 0) continue;
                        var skill = pool[i].Skill;
                        p.SpecialSkills |= skill;
                        int grade = grades.Next(100);
                        SetGrade(p, skill, grade < 35 ? SpecialSkillGrade.C : grade < 80 ? SpecialSkillGrade.B :
                            grade < 96 ? SpecialSkillGrade.A : SpecialSkillGrade.S);
                        pool.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        public struct Boost { public int Contact, Power, Discipline, Stuff, Command; }
        private static int Common(PlayerData p, int inning, int lead, bool stronger, bool rival, bool postseason)
        {
            int bonus = 0;
            if (lead < 0) bonus += Rating(p, PlayerSpecialSkill.LoneAce, 4);
            if (stronger) bonus += Rating(p, PlayerSpecialSkill.GiantKiller, 4);
            if (rival) bonus += Rating(p, PlayerSpecialSkill.RivalrySpirit, 4);
            if (inning >= 7 && Math.Abs(lead) <= 2) bonus += Rating(p, PlayerSpecialSkill.Superstar, 5);
            if (postseason) bonus += Rating(p, PlayerSpecialSkill.BigGamePlayer, 5);
            return bonus;
        }
        private static int Cap(int value) => Math.Min(12, value);
        public static int PinchHitRating(PlayerData batter) => batter != null && !batter.IsPitcher ? Rating(batter, PlayerSpecialSkill.PinchHitSpecialist, 6) : 0;
        public static Boost Batting(PlayerData batter, PlayerData pitcher, int inning, int lead, bool stronger, bool rival, bool opposingAce,
            bool scoringPosition = false, bool pinchHit = false, bool postseason = false)
        {
            if (batter == null || batter.IsPitcher) return default;
            int common = Common(batter, inning, lead, stronger, rival, postseason);
            if (pitcher?.ThrowHand == "좌") common += Rating(batter, PlayerSpecialSkill.LeftPitcherKiller, 5);
            if (pitcher?.ThrowHand == "우") common += Rating(batter, PlayerSpecialSkill.RightPitcherKiller, 5);
            if (opposingAce) common += Rating(batter, PlayerSpecialSkill.AceKiller, 5);
            if (scoringPosition) common += Rating(batter, PlayerSpecialSkill.ChanceMaker, 5);
            if (pinchHit) common += PinchHitRating(batter);
            return new Boost { Contact = Cap(common + Rating(batter, PlayerSpecialSkill.SprayHitter, 5)),
                Power = Cap(common + Rating(batter, PlayerSpecialSkill.Slugger, 7)),
                Discipline = Cap(common + Rating(batter, PlayerSpecialSkill.SprayHitter, 2)) };
        }
        public static Boost Pitching(PlayerData pitcher, PlayerData batter, int inning, int lead, bool stronger, bool rival, bool closingAssignment,
            bool scoringPosition = false, bool middleRelief = false, bool postseason = false)
        {
            if (pitcher == null || !pitcher.IsPitcher) return default;
            int bonus = Common(pitcher, inning, lead, stronger, rival, postseason);
            bool left = batter != null && (batter.BatSide == "좌" || (batter.BatSide == "양" && pitcher.ThrowHand == "우"));
            bool right = batter != null && (batter.BatSide == "우" || (batter.BatSide == "양" && pitcher.ThrowHand == "좌"));
            if (left) bonus += Rating(pitcher, PlayerSpecialSkill.LeftBatterKiller, 5);
            if (right) bonus += Rating(pitcher, PlayerSpecialSkill.RightBatterKiller, 5);
            if (closingAssignment) bonus += Rating(pitcher, PlayerSpecialSkill.Closer, 7);
            if (scoringPosition) bonus += Rating(pitcher, PlayerSpecialSkill.CrisisManager, 5);
            if (middleRelief && !closingAssignment) bonus += Rating(pitcher, PlayerSpecialSkill.BullpenHeart, 5);
            return new Boost { Stuff = Cap(bonus), Command = Cap(bonus) };
        }

        private static float HitScale(PlayerData p, PlayerSpecialSkill skill) => p != null && !p.IsPitcher ? Scale(p, skill) : 0f;
        private static float PitchScale(PlayerData p, PlayerSpecialSkill skill) => p != null && p.IsPitcher ? Scale(p, skill) : 0f;
        public static float WalkBonus(PlayerData hitter, PlayerData pitcher) => .02f * (HitScale(hitter, PlayerSpecialSkill.WalkMachine) - PitchScale(pitcher, PlayerSpecialSkill.CommandMaster));
        public static float StrikeoutBonus(PlayerData hitter, PlayerData pitcher) => .025f * (PitchScale(pitcher, PlayerSpecialSkill.StrikeoutMachine) - HitScale(hitter, PlayerSpecialSkill.ContactHitter));
        public static float StealBonus(PlayerData p) => .06f * HitScale(p, PlayerSpecialSkill.BaseStealer);
        public static float PitchFatigueMultiplier(PlayerData p) => 1f - .20f * PitchScale(p, PlayerSpecialSkill.InningsEater);
        public static float GroundBallWeight(PlayerData p, string position) => PlateAppearanceModel.IsInfield(position) ?
            1f + .25f * PitchScale(p, PlayerSpecialSkill.GroundBallInducer) : 1f;
        public static float GroundBallDoublePlay(PlayerData p) => .03f * PitchScale(p, PlayerSpecialSkill.GroundBallInducer);
        public static float FieldingBonus(PlayerData p, string position) => position == "C" || PlateAppearanceModel.IsInfield(position) || PlateAppearanceModel.IsOutfield(position) ?
            20f * HitScale(p, PlayerSpecialSkill.IronWall) : 0f;
        public static float UtilityFit(PlayerData p, string position, float normalFit) => position == "DH" || normalFit >= 20f ? normalFit :
            normalFit + (20f - normalFit) * .35f * HitScale(p, PlayerSpecialSkill.Utility);
        public static float InjuryMultiplier(PlayerData p) => 1f - .20f * Scale(p, PlayerSpecialSkill.IronMan);
        public static float MentorBonus(PlayerData mentor, PlayerData pupil) => mentor != null && pupil != null && mentor.PrimaryPosition == pupil.PrimaryPosition ?
            .10f * Scale(mentor, PlayerSpecialSkill.Mentor) : 0f;
        // Only eligible first-team players affect business; cap aggregate star effects.
        private static float ClubStrength(RosterData roster, DateTime date, PlayerSpecialSkill skill, float cap)
        {
            float sum = 0f;
            if (roster == null) return sum;
            foreach (var player in roster.FirstTeam)
                if (player != null && !player.Retired && player.ContractYears > 0 && player.DraftEntrySeason <= date.Year && !MilitaryRules.IsServing(player, date) && !MilitaryRules.IsServing(player))
                    sum += Scale(player, skill);
            return Math.Min(cap, sum);
        }
        public static float FranchiseLoyalty(RosterData roster, DateTime date) => .012f * ClubStrength(roster, date, PlayerSpecialSkill.FranchiseStar, 5f);
        public static float BoxOfficeAttendance(RosterData roster, DateTime date) => .02f * ClubStrength(roster, date, PlayerSpecialSkill.BoxOfficeStar, 5f);
        public static float BoxOfficeMerchandise(RosterData roster, DateTime date) => 1f + .08f * ClubStrength(roster, date, PlayerSpecialSkill.BoxOfficeStar, 3f);
        public static float LaserAdvance(PlayerData p, string position) =>
            PlateAppearanceModel.IsOutfield(position) ? .05f * Scale(p, PlayerSpecialSkill.LaserThrow) : 0f;
        public static float LaserDoublePlay(PlayerData p, string position) =>
            PlateAppearanceModel.IsInfield(position) ? .025f * Scale(p, PlayerSpecialSkill.LaserThrow) : 0f;
        public static float LaserSteal(PlayerData p, string position) =>
            position == "C" ? .06f * Scale(p, PlayerSpecialSkill.LaserThrow) : 0f;
    }

    // Fielding grades are independent of batting tools. Derived outfield coverage is
    // computed from learned positions, not recursively from another derived position.
    public static class FieldingAptitude
    {
        public static readonly string[] Positions = { "C","1B","2B","3B","SS","LF","CF","RF" };
        private static readonly string[] Outfield = { "LF","CF","RF" };
        private static readonly string[] Grades = { "미숙련","E","D","C","B","A","S" };
        public const int TrainingCap = 5;
        public static bool IsPosition(string pos) => Array.IndexOf(Positions,pos)>=0;
        public static bool IsOutfield(string pos) => pos=="LF" || pos=="CF" || pos=="RF";
        private static bool IsInfield(string pos) => pos=="1B" || pos=="2B" || pos=="3B" || pos=="SS";
        public static string Label(int grade) => Grades[Math.Max(0,Math.Min(6,grade))];
        private static int Decode(char c) => c=='S'?6:c=='A'?5:c=='B'?4:c=='C'?3:c=='D'?2:c=='E'?1:0;
        private static bool Matches(string skill,string pos) => skill!=null && !string.IsNullOrEmpty(pos) &&
            skill.Length>pos.Length+1 && skill.StartsWith(pos,StringComparison.Ordinal) && skill[pos.Length]==' ';
        public static int ExplicitGrade(PlayerData p,string pos)
        {
            if(p==null||string.IsNullOrEmpty(pos))return 0;
            int best=0;
            if(p.PositionSkills!=null)
                foreach(var skill in p.PositionSkills)
                    if(Matches(skill,pos))best=Math.Max(best,Decode(skill[pos.Length+1]));
            // Restore a natural position for old or minimally generated players.
            return best==0&&p.PrimaryPosition==pos?5:best;
        }
        public static int Grade(PlayerData p,string pos)
        {
            int best=ExplicitGrade(p,pos);
            if(p==null||p.IsPitcher||!IsOutfield(pos)||best>=5)return best;
            foreach(string source in Outfield)
            {
                if(source==pos)continue;
                int grade=ExplicitGrade(p,source);
                if(grade<3)continue;
                // Corner to center costs two grades; CF to either corner and
                // LF/RF interchange cost one. A natural center fielder can cover both.
                best=Math.Max(best,Math.Max(1,grade-(pos=="CF"?2:1)));
            }
            return best;
        }
        public static bool Derived(PlayerData p,string pos) => Grade(p,pos)>ExplicitGrade(p,pos);
        public static float Fit(PlayerData p,string pos)
        {
            if(pos=="DH")return 0f;
            float fit=Grade(p,pos) switch { 6=>24f,5=>20f,4=>16f,3=>12f,2=>5f,1=>-4f,_=>-18f };
            return PlayerSkillRules.UtilityFit(p,pos,fit);
        }
        public static bool CanCover(PlayerData p,string pos) => p!=null&&!p.IsPitcher&&
            (pos=="DH" || (IsPosition(pos)&&(Fit(p,pos)>=12f || (IsOutfield(pos)&&Grade(p,pos)>=2))));
        public static string Description(PlayerData p)
        {
            if(p==null)return "-";
            if(p.IsPitcher)return p.PositionSkills==null||p.PositionSkills.Count==0?"-":string.Join("  /  ",p.PositionSkills);
            var labels=new List<string>();
            if(p.PrimaryPosition=="DH")labels.Add("DH");
            foreach(string pos in Positions.OrderBy(pos=>pos==p.PrimaryPosition?0:1))
            {
                int grade=Grade(p,pos);
                if(grade>0)labels.Add(pos+" "+Label(grade)+(Derived(p,pos)?"(호환)":""));
            }
            return labels.Count==0?"-":string.Join("  /  ",labels);
        }
        public static bool CanTrain(PlayerData p,string pos) => p!=null&&!p.IsPitcher&&!p.Retired&&IsPosition(pos)&&Grade(p,pos)<TrainingCap;
        public static bool HasTraining(PlayerData p) => p!=null&&!string.IsNullOrEmpty(p.FieldingTrainingPosition)&&CanTrain(p,p.FieldingTrainingPosition);
        public static bool TrainingAvailable(PlayerData p,float healthyMonths) => healthyMonths>0f&&HasTraining(p)&&p.TrainingFatigue<75f;
        private static float Clamp(float v,float lo,float hi)=>Math.Max(lo,Math.Min(hi,v));
        // Training is measured in healthy, weighted days. Later grades take longer;
        // learning catching or switching between infield/outfield takes extra time.
        private static float RequiredDays(PlayerData p,string pos,int grade)
        {
            float days=grade switch { 0=>25f,1=>35f,2=>55f,3=>75f,_=>110f };
            bool familiar=(IsOutfield(p.PrimaryPosition)&&IsOutfield(pos))||(IsInfield(p.PrimaryPosition)&&IsInfield(pos));
            if(pos=="C"&&p.PrimaryPosition!="C")return days*1.65f;
            return familiar||p.PrimaryPosition==pos?days:days*1.35f;
        }
        private static float ProgressDays(PlayerData p,string pos)
        {
            if(p?.FieldingTrainingProgress==null||!p.FieldingTrainingProgress.TryGetValue(pos,out float days)||float.IsNaN(days)||float.IsInfinity(days))return 0f;
            return Math.Max(0f,days);
        }
        public static int ProgressPercent(PlayerData p,string pos)
        {
            if(!CanTrain(p,pos))return Grade(p,pos)>=TrainingCap?100:0;
            return Math.Max(0,Math.Min(99,(int)(100f*ProgressDays(p,pos)/RequiredDays(p,pos,Grade(p,pos)))));
        }
        public static string NextGrade(PlayerData p,string pos) => CanTrain(p,pos)?Label(Grade(p,pos)+1):"완료";
        private static void SetGrade(PlayerData p,string pos,int grade)
        {
            p.PositionSkills.RemoveAll(s=>Matches(s,pos));
            p.PositionSkills.Add(pos+" "+Label(grade));
        }
        // Only training intervals are allowed to mutate grade/progress. Lineup previews
        // and profile reads leave PlayerData and save graphs untouched.
        public static string Advance(PlayerData p,float healthyMonths,int coach,float trainingMultiplier=1f)
        {
            if(!TrainingAvailable(p,healthyMonths))return null;
            string pos=p.FieldingTrainingPosition;
            int before=Grade(p,pos),grade=before;
            float age=p.Age<=24 ? 1.2f : p.Age<=29 ? 1f : p.Age<=34 ? .8f : .55f;
            float factor=age*Clamp(.65f+coach*.006f,.65f,1.25f)*
                Clamp(.75f+(p.Adaptability+p.Growth)*.002f,.75f,1.2f)*
                Clamp(1f-p.TrainingFatigue*.004f,.65f,1f)*Clamp(trainingMultiplier,.5f,1.6f);
            float progress=ProgressDays(p,pos)+healthyMonths*30.4375f*factor;
            while(grade<TrainingCap&&progress>=RequiredDays(p,pos,grade))
            {
                progress-=RequiredDays(p,pos,grade);
                SetGrade(p,pos,++grade);
            }
            if(grade>=TrainingCap)
            {
                p.FieldingTrainingProgress?.Remove(pos);
                p.FieldingTrainingPosition=null;
            }
            else
                (p.FieldingTrainingProgress??=new Dictionary<string,float>())[pos]=progress;
            return grade>before?pos+" 수비 적성 "+Label(before)+" → "+Label(grade):null;
        }
    }

    public enum MilitaryDuty { Unassigned, Waiting, Notice, Deferred, Serving, Completed, Exempt, NotApplicable }
    public enum MilitaryDecision { Defer, SangmuExam, Enlist }

    // Game-specific military model. No extra league or per-game military simulation is required.
    public static class MilitaryRules
    {
        public const int MaxDeferrals = 3;
        public const int ServiceMonths = 18;
        public static bool IsServing(PlayerData p, DateTime date) => p != null &&
            p.MilitaryStart != default && date.Date >= p.MilitaryStart.Date && date.Date < p.MilitaryReturn.Date;
        public static bool IsServing(PlayerData p) => p != null && p.MilitaryState == MilitaryDuty.Serving;
        public static int ServiceDays(PlayerData p, DateTime from, DateTime to)
        {
            if (p.MilitaryStart == default) return 0;
            var start = from > p.MilitaryStart ? from : p.MilitaryStart;
            var end = to < p.MilitaryReturn ? to : p.MilitaryReturn;
            return Math.Max(0, (end.Date - start.Date).Days);
        }
        public static int TrainingDays(PlayerData p, DateTime from, DateTime to, int healthy)
        {
            int service = ServiceDays(p, from, to);
            return Math.Min(healthy, Math.Max(0, healthy - service) + (p.MilitarySangmu ? (int)Math.Round(service * .65f) : 0));
        }
        private static int Seed(PlayerData p, DateTime date, int salt) => unchecked(GameRandom.StableHash(p.Name ?? "") * 31 + p.Growth * 17 + p.Clutch * 101 + date.Year * 997 + date.DayOfYear * 53 + salt);
        public static void Initialize(PlayerData p)
        {
            if (p.MilitaryState != MilitaryDuty.Unassigned) return;
            if (p.IsForeignPlayer) { p.MilitaryState = MilitaryDuty.NotApplicable; return; }
            // Existing veteran rosters start with plausible past service rather than a mass call-up.
            int historical = new GameRandom(Seed(p, new DateTime(2027, 1, 1), 883)).Next(100);
            p.MilitaryState = p.DraftEntrySeason == 0 && (p.Age >= 28 || (p.Age >= 24 && historical < 65) || (p.Age >= 21 && historical < 25))
                ? MilitaryDuty.Completed : MilitaryDuty.Waiting;
        }
        public static int DeferChance(PlayerData p) => p.MilitaryDeferrals == 0 ? 80 : p.MilitaryDeferrals == 1 ? 50 : p.MilitaryDeferrals == 2 ? 25 : 0;
        public static int ExamChance(PlayerData p)
        {
            float ability = p.IsPitcher ? (p.Stuff + p.Control + p.Velocity + p.Stamina) / 4f :
                (p.Contact + p.Power + p.Discipline + p.Athleticism) / 4f;
            return Math.Max(20, Math.Min(90, (int)Math.Round(45f + (ability - 65f) * 1.8f + (p.Professionalism - 65f) * .35f)));
        }
        public static bool CanDecide(PlayerData p) => p != null && !p.IsForeignPlayer && !p.Retired && p.MilitaryState == MilitaryDuty.Notice && !p.FACompensationReserved;
        public static string Label(PlayerData p)
        {
            if (p.IsForeignPlayer || p.MilitaryState == MilitaryDuty.NotApplicable) return "병역 대상 아님";
            switch (p.MilitaryState)
            {
                case MilitaryDuty.Completed: return "군필";
                case MilitaryDuty.Exempt: return "국제대회 병역 혜택";
                case MilitaryDuty.Notice: return "입영통지 · 연기 " + p.MilitaryDeferrals + "/3";
                case MilitaryDuty.Deferred: return "입영 연기 · " + p.MilitaryNoticeDate.ToString("yyyy.MM.dd") + "까지 (" + p.MilitaryDeferrals + "/3)";
                case MilitaryDuty.Serving: return (p.MilitarySangmu ? "상무 복무" : "일반 복무") + " · 전역 " + p.MilitaryReturn.ToString("yyyy.MM.dd");
                default: return p.Age <= 20 ? "미필 · 21세부터 입영 대상" : "미필 · 입영 대기" + (p.MilitaryNoticeDate != default ? " · " + p.MilitaryNoticeDate.ToString("yyyy.MM.dd") : "");
            }
        }
        public static bool GrantMedalExemption(PlayerData p, int rank, DateTime date)
        {
            if (rank < 1 || rank > 3 || p.IsForeignPlayer || p.Retired || (IsServing(p, date) && !p.MilitarySangmu)) return false;
            bool earlyRelease = IsServing(p, date) && p.MilitarySangmu;
            Initialize(p);
            if (p.MilitaryState == MilitaryDuty.Completed || p.MilitaryState == MilitaryDuty.Exempt) return false;
            p.MilitaryState = MilitaryDuty.Exempt; p.MilitaryNoticeDate = default;
            if (earlyRelease) { p.MilitaryReturn = date.Date; p.TrainingFatigue = Math.Min(p.TrainingFatigue, 30f); }
            p.LastRosterMovement = date.ToString("M/d") + (earlyRelease ? " 국가대표 병역 혜택 · 조기 전역" : " 국가대표 병역 혜택");
            return true;
        }
        public static bool IssueNotice(PlayerData p, DateTime date)
        {
            Initialize(p);
            if (p.IsForeignPlayer || p.Retired || p.Age <= 20 || p.DraftEntrySeason > date.Year || p.ContractYears <= 0 || p.FACompensationReserved) return false;
            if (p.MilitaryState != MilitaryDuty.Waiting && !(p.MilitaryState == MilitaryDuty.Deferred && date >= p.MilitaryNoticeDate)) return false;
            // Spread first notices over the year to avoid an entire age cohort leaving on one day.
            if (p.MilitaryState == MilitaryDuty.Waiting && p.MilitaryNoticeDate == default)
                p.MilitaryNoticeDate = date.Date.AddMonths(new GameRandom(Seed(p, date, 209)).Next(0, 12));
            if (date.Date < p.MilitaryNoticeDate.Date) return false;
            p.MilitaryState = MilitaryDuty.Notice; p.MilitaryNoticeDate = date.Date;
            return true;
        }
        public static string Decide(PlayerData p, RosterData roster, DateTime date, MilitaryDecision decision)
        {
            if (!CanDecide(p) || (!roster.FirstTeam.Contains(p) && !roster.SecondTeam.Contains(p))) return "입영 결정 대상 선수가 아닙니다.";
            if (decision == MilitaryDecision.Defer && DeferChance(p) == 0) return "이미 최대 3회 연기했습니다.";
            var rng = new GameRandom(Seed(p, date.Date, 4001 + p.MilitaryDeferrals * 31 + (int)decision * 109));
            if (decision == MilitaryDecision.Defer)
            {
                p.MilitaryDeferrals++;
                if (rng.Next(100) < (p.MilitaryDeferrals == 1 ? 80 : p.MilitaryDeferrals == 2 ? 50 : 25))
                {
                    p.MilitaryState = MilitaryDuty.Deferred; p.MilitaryNoticeDate = date.Date.AddYears(1);
                    return p.Name + " 입영 1년 연기 성공 (" + p.MilitaryDeferrals + "/3)";
                }
            }
            bool sangmu = decision == MilitaryDecision.SangmuExam && rng.Next(100) < ExamChance(p);
            p.MilitaryState = MilitaryDuty.Serving; p.MilitarySangmu = sangmu; p.MilitaryStart = date.Date;
            p.MilitaryReturn = date.Date.AddMonths(ServiceMonths);
            if (roster.FirstTeam.Remove(p) && !roster.SecondTeam.Contains(p)) roster.SecondTeam.Add(p);
            p.LastRosterMovement = date.ToString("M/d") + (sangmu ? " 상무 입대" : " 일반 입대");
            p.LatestTrainingReport = sangmu ? "상무 복무 중 · 별도 육성" : "일반 복무 중";
            return p.Name + (decision == MilitaryDecision.Defer ? " 연기 실패 · " : decision == MilitaryDecision.SangmuExam && !sangmu ? " 상무 시험 불합격 · " : " ") +
                (sangmu ? "상무 입대" : "일반 입대") + " / 전역 예정 " + p.MilitaryReturn.ToString("yyyy.MM.dd");
        }
        public static bool Finish(PlayerData p, DateTime date)
        {
            if (p.MilitaryState != MilitaryDuty.Serving || date.Date < p.MilitaryReturn.Date) return false;
            p.MilitaryState = MilitaryDuty.Completed; p.MilitaryNoticeDate = default;
            p.TrainingFatigue = Math.Min(p.TrainingFatigue, 30f);
            p.LastRosterMovement = date.ToString("M/d") + " 전역 · 원소속 복귀";
            return true;
        }
        public static string Advance(GameSession s, DateTime date, bool resolveOwnNotices)
        {
            var ownEvents = new List<string>();
            foreach (var club in s.League.Clubs)
            {
                var players = RosterManagement.Players(club.Roster).ToList();
                foreach (var p in players)
                {
                    if (Finish(p, date) && club.Id == 0) ownEvents.Add(p.Name + " 전역 · 복귀");
                    if (resolveOwnNotices)
                    {
                        if (club.Id == 0 && CanDecide(p)) ownEvents.Add(Decide(p, club.Roster, date, MilitaryDecision.SangmuExam));
                        continue;
                    }
                    bool issued = IssueNotice(p, date);
                    if (club.Id == 0 && issued) ownEvents.Add(p.Name + " 입영통지 · 병역 관리에서 결정");
                    else if (club.Id != 0 && CanDecide(p))
                        Decide(p, club.Roster, date, p.MilitaryDeferrals < MaxDeferrals && p.Age <= 24 && ExamChance(p) < 65 ? MilitaryDecision.Defer : MilitaryDecision.SangmuExam);
                }
            }
            if (ownEvents.Count > 0)
            {
                foreach (string message in ownEvents) s.RosterManagement.History.Add(new RosterActionRecord { Date = date, Title = "병역", Detail = message });
                return "\n\n병역: " + string.Join(" / ", ownEvents);
            }
            return "";
        }
    }

    [Serializable]
    public sealed class PlayerData
    {
        public int JerseyNumber;
        public PlayerAppearance Appearance;
        public bool Retired;
        // Permanent first-team career milestone; the display never recalculates WAR.
        public bool OverTenWar;
        // Recorded domestic contract rates and actual monthly base payroll; null in legacy saves.
        public List<CareerPayYear> CareerPayYears;
        public List<CareerFADeal> CareerFADeals;
        public PlayerPsychology Psychology;
        public PlayerLifeData Life; // persistent reputation, conduct and life-event history
        public PlayerPopularityData Popularity;
        public PlayerClubIdentity ClubIdentity;
        // Cumulative club-specific registered seasons; retained across transfers and FA.
        public Dictionary<int, List<int>> CapRegistrationSeasons;
        public PlayerAmbitionState Ambition;
        public PlayerContractDetails ContractDetails;
        public List<PlayerTitleRecord> Titles = new();
        // Persistent family links, including undrafted sons. Historical identities are shared, never cloned.
        public PlayerData LegacyFather, LegacySon;
        public int LegacyDraftClassYear;
        public string LegacyFatherAchievement;
        public string FamilySummary =>
            (LegacyFather == null ? "" : "부친: " + LegacyFather.Name + " (" + LegacyFather.PrimaryPosition + ")" +
                (string.IsNullOrEmpty(LegacyFatherAchievement) ? "" : " · " + LegacyFatherAchievement)) +
            (LegacySon == null ? "" : (LegacyFather == null ? "" : "\n") + "아들: " + LegacySon.Name +
                " · " + LegacySon.LegacyDraftClassYear + "년 신인 드래프트");
        public string Name;
        public int Age;
        public PlayerType Type;
        public PlayerSpecialSkill SpecialSkills;
        public ulong SpecialSkillGrades; // 2 bits per skill; 0 = B (legacy baseline)
        public MilitaryDuty MilitaryState;
        public int MilitaryDeferrals;
        public bool MilitarySangmu;
        public DateTime MilitaryNoticeDate, MilitaryStart, MilitaryReturn;
        public bool FACompensationReserved;
        public string SpecialSkillText => PlayerSkillRules.Text(this);
        public string SpecialSkillDescription => PlayerSkillRules.Text(this, true);
        public string PrimaryPosition;
        public string ThrowHand;
        public string BatSide;
        public float SalaryEok;
        public int ContractYears;
        public string Nationality = "";
        public bool IsForeignPlayer;
        public bool IsAsianQuota;
        public int ForeignContractTotalUsd;
        public int ForeignRenewals;
        public int ForeignAsianRenewalLimitUsd;

        // 신인 지명·계약 및 히든 성장 상한 (0은 기존 선수의 미설정 값)
        public int PotentialOverall;
        public int DraftEntrySeason;
        public int DraftRound;
        public int DraftOverall;
        public float DraftSigningBonusEok;

        // FA 인정연수 및 계약 이력 (정규시즌 등록일수 시스템 전까지 연 단위로 관리)
        public int ServiceSeasons;
        public int PostingServiceSeasons = -1; // lifetime credited KBO seasons, not reset by FA
        public bool PostingNegotiation;
        public bool IsCollegeGraduate;
        public int FAContractsSigned;
        public string FirstFAGrade = "";
        public float FAAnnualOptionEok;
        public float AnnualSigningBonusEok;
        public int FAProtectionExemptSeason;
        public DateTime TradeBlockedUntil = DateTime.MinValue;
        public readonly List<float> FARankingSalaryHistory = new();
        public int RegistrationSeason;
        public int RegistrationDays;
        public int LastSeasonRegistrationDays;
        public int ServiceCarryDays;
        public int NationalFAPoints; // 미사용 국가대표 FA 포상일수
        public int RenewalPendingSeason;
        public int SalaryEffectiveSeason;
        public float PriorSeasonSalaryEok;

        // 훈련과 컨디션 상태
        public int TrainingFocus;
        // Optional, persistent position-learning plan and per-position partial progress.
        public string FieldingTrainingPosition;
        public Dictionary<string,float> FieldingTrainingProgress;
        public float TrainingFatigue = 12f;
        public string LatestTrainingReport = "관찰 전";
        public string LastRosterMovement = "변동 없음";
        public readonly float[] SkillTrainingProgress = new float[4];

        // 타자 기본 능력 4
        public int Contact;
        public int Power;
        public int Discipline;
        public int Athleticism;

        // 투수 기본 능력 4
        public int Stuff;
        public int Control;
        public int Velocity;
        public int Stamina;

        // 경기 중 HP 역할을 하는 동적 수치
        public int Mental;

        // 히든 8
        public int Durability;
        public int Recovery;
        public int Professionalism;
        public int Growth;
        public int Consistency;
        public int Clutch;
        public int Teamwork;
        public int Adaptability;

        public readonly List<string> PitchSkills = new();
        public readonly List<string> PositionSkills = new();

        public bool IsPitcher => Type == PlayerType.Pitcher;

        public string HandednessLabel
        {
            get
            {
                if (IsPitcher)
                    return ThrowHand + "투";
                return ThrowHand + "투" + BatSide + "타";
            }
        }

        public string SalaryLabel => SalaryEok.ToString("0.0#") + "억";

        public float AverageVelocityKmh
        {
            get
            {
                if (!IsPitcher)
                    return 0f;
                return 136f + (Velocity - 45) * 0.32f;
            }
        }

        public string PitchSkillText => PitchSkills.Count == 0 ? "-" : string.Join("  /  ", PitchSkills);
        public string PositionSkillText => FieldingAptitude.Description(this);

        public string GetGrade(int value)
        {
            if (value >= 88) return "S";
            if (value >= 78) return "A";
            if (value >= 68) return "B";
            if (value >= 58) return "C";
            if (value >= 48) return "D";
            return "E";
        }

        public string GetVisibleSummary()
        {
            if (IsPitcher)
            {
                return "구위 " + GetGrade(Stuff) +
                       "  제구 " + GetGrade(Control) +
                       "  구속 " + GetGrade(Velocity) +
                       "  체력 " + GetGrade(Stamina);
            }

            return "컨택 " + GetGrade(Contact) +
                   "  파워 " + GetGrade(Power) +
                   "  선구 " + GetGrade(Discipline) +
                   "  운동 " + GetGrade(Athleticism);
        }

        public string GetScoutingComment()
        {
            var notes = new List<string>();

            if (Growth >= 78)
                notes.Add("아직 성장 여지가 상당한 선수로 평가됩니다.");
            else if (Growth <= 52)
                notes.Add("추가적인 기량 상승 폭은 크지 않을 가능성이 있습니다.");

            if (Professionalism >= 78)
                notes.Add("훈련 태도와 자기관리가 좋은 편입니다.");
            else if (Professionalism <= 52)
                notes.Add("훈련 태도와 자기관리를 지속적으로 확인할 필요가 있습니다.");

            if (Durability >= 76)
                notes.Add("현재까지는 부상 위험이 비교적 낮게 평가됩니다.");
            else if (Durability <= 52)
                notes.Add("부상 이력과 몸 상태를 주의 깊게 관리할 필요가 있습니다.");

            if (Clutch >= 78)
                notes.Add("압박이 큰 상황에서도 흔들림이 적다는 평가가 있습니다.");
            else if (Consistency <= 52)
                notes.Add("경기별 퍼포먼스 편차가 큰 편이라는 평가가 있습니다.");

            if (notes.Count == 0)
                notes.Add("전반적으로 특별한 약점 없이 무난한 평가를 받고 있습니다.");

            if (notes.Count > 3)
                notes.RemoveRange(3, notes.Count - 3);

            return string.Join("\n", notes);
        }
    }

    // Public fan recognition: independent of scouting grades and actual ability.
    [Serializable]
    public sealed class PlayerPopularityData
    {
        public float Score, Peak, LastChange;
        public DateTime LastChangeDate, LastMajorAppearance;
        public string LastReason;
    }

    public static class PlayerPopularity
    {
        private static float Clamp(float v, float min, float max) => Math.Max(min, Math.Min(max, v));
        private static float Initial(PlayerData p)
        {
            int hash = GameRandom.StableHash((p.Name ?? "") + "|" + (p.Nationality ?? ""));
            float variation = (uint)hash % 9 - 4f;
            float experience = Math.Min(25f, Math.Max(0, p.ServiceSeasons) * 2.5f);
            float salary = Math.Min(27f, (float)Math.Sqrt(Math.Max(0f, p.SalaryEok)) * 7f);
            float draft = p.DraftOverall > 0 && p.DraftOverall <= 10 ? 6f : 0f;
            return Clamp(12f + variation + experience + salary + draft +
                (p.IsForeignPlayer ? 4f : 0f) + 8f * PlayerSkillRules.Scale(p, PlayerSpecialSkill.Superstar), 5f, 78f);
        }
        public static float Score(PlayerData p) => p.Popularity?.Score ?? Initial(p);
        public static float Peak(PlayerData p) => p.Popularity?.Peak ?? Initial(p);
        public static string Label(float score) => score >= 90 ? "전국구 슈퍼스타" : score >= 75 ? "리그 스타" :
            score >= 60 ? "구단 간판" : score >= 45 ? "인기 선수" : score >= 25 ? "인지도 상승" : "신인·낮은 인지도";
        public static string Display(PlayerData p) => Score(p).ToString("0.0") + " / 100 · " + Label(Score(p));
        public static PlayerPopularityData Ensure(PlayerData p)
        {
            if (p.Popularity == null)
            {
                float initial = Initial(p);
                p.Popularity = new PlayerPopularityData { Score = initial, Peak = initial, LastReason = "초기 인지도" };
            }
            return p.Popularity;
        }

        public static void Change(PlayerData p, float delta, DateTime date, string reason)
        {
            if (p == null || p.Retired || delta == 0f) return;
            var data = Ensure(p);
            if (delta > 0)
            {
                delta *= 1f - .004f * data.Score;
                delta *= 1f + .30f * PlayerSkillRules.Scale(p, PlayerSpecialSkill.Superstar);
            }
            float next = Clamp(data.Score + delta, 0f, 100f);
            if (Math.Abs(next - data.Score) < .0001f) return;
            data.LastChange = next - data.Score;
            data.Score = next;
            data.Peak = Math.Max(data.Peak, next);
            data.LastChangeDate = date;
            data.LastReason = reason;
        }

        // Called once after the game's box score and business settlement, before standings
        // aggregation. The flag prevents duplicate rewards when the same game is revisited.
        public static void ApplyGame(BallGame game)
        {
            if (game == null || game.PopularitySettled) return;
            game.PopularitySettled = true;
            if (game.Forfeit) return;
            var deltas = new Dictionary<PlayerData, float>();
            void Add(PlayerData p, float delta)
            {
                if (p == null || p.Retired) return;
                var data = Ensure(p);
                if (!game.IsFutures) data.LastMajorAppearance = game.Date;
                deltas.TryGetValue(p, out float prior);
                deltas[p] = prior + delta;
            }
            foreach (var b in game.AwayBatters.Concat(game.HomeBatters))
            {
                if (b.PA == 0 && b.FieldingOuts == 0 && b.R == 0 && b.SB == 0) continue;
                float defense = (b.Defense?.RangeRuns ?? 0f) + (b.Defense?.SecondaryRuns ?? 0f);
                float value = (b.WeightedOnBase - .32f) * b.PA * .13f + b.HR * .08f + b.RBI * .014f +
                    b.SB * .025f - b.CS * .025f + defense * .035f;
                Add(b.Player, Clamp(value, -.18f, .40f));
            }
            foreach (var p in game.AwayPitchers.Concat(game.HomePitchers))
            {
                if (p.Pitches == 0 && p.Outs == 0 && p.R == 0) continue;
                float value = (.155f * p.Outs - p.R) * .10f + p.K * .009f + p.W * .08f +
                    p.Saves * .09f + p.Holds * .04f - p.L * .035f;
                Add(p.Player, Clamp(value, -.25f, .40f));
            }
            var honor = game.IsFutures ? null : PlayerHonors.MatchResolved(game);
            float exposure = game.IsFutures ? .15f : game.PostseasonStage != -1 ? 1.6f : 1f;
            foreach (var pair in deltas)
            {
                bool standout = honor?.Player == pair.Key;
                Change(pair.Key, (Clamp(pair.Value, -.30f, .50f) + (standout ? .16f : 0f)) * exposure,
                    game.Date, standout ? "수훈선수" : game.IsFutures ? "퓨처스 경기" :
                    game.PostseasonStage != -1 ? "포스트시즌 경기" : "정규시즌 경기");
            }
        }

        public static bool Active(PlayerData p) => p != null && !p.Retired && p.ContractYears > 0;
        public static void InitializeRosters(LeagueSimulation league)
        {
            foreach (var club in league.Clubs)
                foreach (var p in club.Roster.FirstTeam.Concat(club.Roster.SecondTeam))
                    if (Active(p)) Ensure(p);
        }

        // Dates are processed before any games on that day. This avoids different results
        // between advancing by one game and advancing across multiple days.
        public static void AdvanceCalendar(LeagueSimulation league, DateTime from, DateTime to)
        {
            if (from >= to) return;
            var dates = new SortedSet<DateTime>();
            for (var d = new DateTime(from.Year, from.Month, 1).AddMonths(1); d <= to; d = d.AddMonths(1)) dates.Add(d);
            for (int year = from.Year; year <= to.Year; year++)
            {
                var allstar = PlayerHonors.AllStarDate(year);
                if (from < allstar && allstar <= to) dates.Add(allstar);
            }
            foreach (var date in dates)
            {
                league.Business?.AdvanceTo(date);
                if (date.Day == 1)
                {
                    var previous = date.AddMonths(-1);
                    var players = league.Clubs.SelectMany(c => c.Roster.FirstTeam.Concat(c.Roster.SecondTeam)).Where(Active).Distinct();
                    foreach (var p in players)
                    {
                        var data = Ensure(p);
                        bool inSeason = previous.Month >= 3 && previous.Month <= 10;
                        float fade = MilitaryRules.IsServing(p) ? 1.1f :
                            !inSeason ? .30f : data.LastMajorAppearance >= previous ? .20f : .85f;
                        Change(p, -fade, date, "월간 인지도 유지·감소");
                    }
                    var season = league.Seasons.FirstOrDefault(s => s.Year == previous.Year);
                    var mvp = PlayerHonors.Monthly(season, previous.Month, date);
                    if (mvp != null) Change(mvp.Player, 3.5f, date, "월간 MVP");
                }
                else
                {
                    var season = league.Seasons.FirstOrDefault(s => s.Year == date.Year);
                    foreach (var star in PlayerHonors.AllStars(season, date)) Change(star.Player, 2.5f, date, "올스타 선정");
                }
            }
        }

        public static void AwardSeason(LeagueSeason season, DateTime date)
        {
            if (season.Awards == null) return;
            // Don't stack every statistical title: the most prestigious award plus
            // a small multiple-title bonus is enough.
            foreach (var group in season.Awards.Awards.SelectMany(a => a.Winners.Select(w => (Player: w.Player, Category: a.Category)))
                .Where(a => a.Player != null).GroupBy(a => a.Player))
            {
                float Weight(string category) => category == "정규시즌 MVP" ? 8f : category == "신인상" ? 5f :
                    category.StartsWith("골든글러브", StringComparison.Ordinal) ? 3.5f : 2f;
                var best = group.OrderByDescending(a => Weight(a.Category)).First();
                Change(group.Key, Weight(best.Category) + Math.Min(2f, (group.Count() - 1) * .5f), date, best.Category);
            }
        }

        public static float StarStrength(RosterData roster)
        {
            // Top three eligible first-team players: a single marketable star matters,
            // but adding a full roster of stars can't multiply finances without limit.
            if (roster == null) return 0f;
            float a = 0, b = 0, c = 0;
            foreach (var p in roster.FirstTeam)
            {
                if (!Active(p) || MilitaryRules.IsServing(p)) continue;
                float score = Score(p);
                if (score > a) { c = b; b = a; a = score; }
                else if (score > b) { c = b; b = score; }
                else if (score > c) c = score;
            }
            return Clamp((.5f * a + .3f * b + .2f * c - 40f) / 60f, 0f, 1f);
        }
        public static float MerchandiseMultiplier(RosterData roster) => 1f + .40f * StarStrength(roster);
        public static float AttendanceBonus(RosterData roster) => .05f * StarStrength(roster);
    }

    public sealed class RosterData
    {
        public readonly List<PlayerData> FirstTeam = new();
        public readonly List<PlayerData> SecondTeam = new();
        public RosterCulture Culture;
        public List<int> RetiredNumbers = new();
        public int ForeignReleasedSeason, ForeignReleasedRegularUsd, ForeignReleasedRegularAllowanceUsd, ForeignReleasedAsianUsd;
        public int ForeignCapViolationStreak;
        public int DomesticCapSettledSeason;
        public float DomesticCapSettledEok;
        public int DomesticCapPenaltySeason, DomesticCapUpperStreak, DomesticCapLowerStreak;
        public float DomesticCapPenaltyEok;
        public int FranchiseCapClubId = -1, FranchiseCapChoiceSeason;
        public PlayerData FranchiseCapChoice;
        public string FranchiseCapSettledName;
        public float FranchiseCapSettledExemptionEok;

        public IReadOnlyList<PlayerData> GetPlayers(RosterLevel level)
        {
            return (level == RosterLevel.FirstTeam ? FirstTeam : SecondTeam).Where(p => p.ContractYears > 0).ToList();
        }

        // Registration and ownership are separate: unsigned players remain visible to the owner.
        public IReadOnlyList<PlayerData> UnsignedRenewals()
        {
            return FirstTeam.Concat(SecondTeam).Where(p => !p.Retired && p.ContractYears <= 0 && p.RenewalPendingSeason > 0).Distinct().ToList();
        }

        public IReadOnlyList<PlayerData> GetRosterDisplayPlayers(RosterLevel level)
        {
            if (level == RosterLevel.FirstTeam) return GetPlayers(level);
            // Only the management list includes unsigned players, never the registered squads.
            return GetPlayers(level).Concat(UnsignedRenewals()).Distinct().ToList();
        }

        public void AddToSecondTeam(PlayerData player)
        {
            if (player.Retired) throw new InvalidOperationException("은퇴 선수는 등록할 수 없습니다.");
            player.JerseyNumber = GetNextJerseyNumber();
            SecondTeam.Add(player);
        }

        public void AddToFirstTeam(PlayerData player)
        {
            if (player.Retired) throw new InvalidOperationException("은퇴 선수는 등록할 수 없습니다.");
            player.JerseyNumber = GetNextJerseyNumber();
            FirstTeam.Add(player);
        }

        public int GetRegularForeignCount()
        {
            int count = 0;
            CountForeign(FirstTeam, false, false, ref count);
            CountForeign(SecondTeam, false, false, ref count);
            return count;
        }

        public int GetRegularForeignPitcherCount()
        {
            int count = 0;
            CountForeign(FirstTeam, false, true, ref count);
            CountForeign(SecondTeam, false, true, ref count);
            return count;
        }

        public int GetAsianQuotaCount()
        {
            int count = 0;
            foreach (var p in FirstTeam)
                if (p.IsForeignPlayer && p.IsAsianQuota) count++;
            foreach (var p in SecondTeam)
                if (p.IsForeignPlayer && p.IsAsianQuota) count++;
            return count;
        }

        // A jersey succession still requires a free number; retirement may relocate its current wearer.
        public bool CanReserveRetiredNumber(int number) =>
            number >= 1 && number <= 99 && !RetiredNumbers.Contains(number);

        public bool CanRetireNumber(int number)
        {
            if (!CanReserveRetiredNumber(number)) return false;
            return !FirstTeam.Exists(p => p.JerseyNumber == number) && !SecondTeam.Exists(p => p.JerseyNumber == number);
        }

        // Preview without mutating either squad. Include unsigned owned players as well.
        public List<(PlayerData Player, int NewNumber)> PlanRetiredNumberChanges(int number)
        {
            var changes = new List<(PlayerData Player, int NewNumber)>();
            if (!CanReserveRetiredNumber(number)) return changes;
            var players = FirstTeam.Concat(SecondTeam).Distinct().ToList();
            var used = new HashSet<int>(RetiredNumbers) { number };
            foreach (var p in players) used.Add(p.JerseyNumber);
            int next = 1;
            foreach (var p in players.Where(p => p.JerseyNumber == number))
            {
                // Normal numbers first; like registration, allow 100+ only if no two-digit number is free.
                while (used.Contains(next)) next++;
                changes.Add((p, next));
                used.Add(next);
            }
            return changes;
        }

        public bool ReserveRetiredNumber(int number)
        {
            if (!CanReserveRetiredNumber(number)) return false;
            foreach (var change in PlanRetiredNumberChanges(number))
                change.Player.JerseyNumber = change.NewNumber;
            RetiredNumbers.Add(number);
            RetiredNumbers.Sort();
            return true;
        }

        private int GetNextJerseyNumber()
        {
            var used = new HashSet<int>(RetiredNumbers);
            int maxNumber = 0;
            foreach (var p in FirstTeam) { used.Add(p.JerseyNumber); maxNumber = Math.Max(maxNumber, p.JerseyNumber); }
            foreach (var p in SecondTeam) { used.Add(p.JerseyNumber); maxNumber = Math.Max(maxNumber, p.JerseyNumber); }
            for (int n = maxNumber + 1; n <= 99; n++) if (!used.Contains(n)) return n;
            for (int n = 1; n <= 99; n++) if (!used.Contains(n)) return n;
            int extra = Math.Max(100, maxNumber + 1);
            while (used.Contains(extra)) extra++;
            return extra;
        }

        private static void CountForeign(List<PlayerData> players, bool asian, bool pitchersOnly, ref int count)
        {
            foreach (var p in players)
            {
                if (!p.IsForeignPlayer || p.IsAsianQuota != asian)
                    continue;
                if (pitchersOnly && !p.IsPitcher)
                    continue;
                count++;
            }
        }
    }

    public static class PlayerGenerator
    {
        private static readonly string[] Surnames =
        {
            "김", "이", "박", "최", "정", "강", "조", "윤", "장", "임",
            "한", "오", "서", "신", "권", "황", "안", "송", "류", "홍"
        };

        private static readonly string[] GivenNames =
        {
            "도현", "민재", "준혁", "성민", "태윤", "지훈", "현우", "승현", "재영", "우진",
            "건우", "시윤", "정우", "민성", "재현", "태성", "준서", "성훈", "동현", "영민",
            "현준", "민규", "상현", "지환", "재민", "수현", "은성", "태훈", "승우", "도윤"
        };

        private static readonly string[] BatterPositions =
        {
            "C", "1B", "2B", "3B", "SS", "LF", "CF", "RF", "DH"
        };

        private static readonly string[] SecondaryPositions =
        {
            "1B", "3B", "SS", "2B", "3B", "RF", "LF", "CF", "1B"
        };

        private static readonly string[] BreakingPitches =
        {
            "슬라이더", "커브", "체인지업", "포크", "투심", "커터", "스플리터"
        };

        public static RosterData Generate(int seed = 20270101, int nameOffset = 0)
        {
            var rng = new Random(seed);
            var roster = new RosterData();
            int serial = nameOffset;
            int jersey = 1;

            for (int i = 0; i < 12; i++)
                roster.FirstTeam.Add(CreatePitcher(rng, serial++, jersey++, true, i));

            for (int i = 0; i < 13; i++)
                roster.FirstTeam.Add(CreateBatter(rng, serial++, jersey++, true, i));

            for (int i = 0; i < 11; i++)
                roster.SecondTeam.Add(CreatePitcher(rng, serial++, jersey++, false, i));

            for (int i = 0; i < 14; i++)
                roster.SecondTeam.Add(CreateBatter(rng, serial++, jersey++, false, i));

            // 퓨처스리그가 실제 경기를 치를 수 있도록 기존 50명은 유지하고 6명을 추가한다.
            // 기존 구단 ID별 50개 이름 블록은 그대로, 추가 선수는 500~559 블록을 사용.
            int reserveSerial = 500 + (nameOffset / 50) * 6;
            for (int i = 11; i < 14; i++)
                roster.SecondTeam.Add(CreatePitcher(rng, reserveSerial++, jersey++, false, i));
            for (int i = 14; i < 17; i++)
                roster.SecondTeam.Add(CreateBatter(rng, reserveSerial++, jersey++, false, i));
            return roster;
        }

        private static PlayerData CreatePitcher(Random rng, int serial, int jersey, bool firstTeam, int index)
        {
            int floor = firstTeam ? 56 : 46;
            int ceiling = firstTeam ? 89 : 79;

            var player = CreateCommon(rng, serial, jersey, firstTeam);
            player.Type = PlayerType.Pitcher;
            player.PrimaryPosition = index < (firstTeam ? 5 : 4) ? "SP" : index == (firstTeam ? 11 : 13) ? "CP" : "RP";
            player.Stuff = Next(rng, floor, ceiling);
            player.Control = Next(rng, floor - 4, ceiling - 2);
            player.Velocity = Next(rng, floor - 2, ceiling);
            player.Stamina = player.PrimaryPosition == "SP" ? Next(rng, floor + 2, ceiling) : Next(rng, floor - 5, ceiling - 4);

            player.PitchSkills.Add("포심 " + player.GetGrade(Clamp(player.Stuff + rng.Next(-4, 8))));
            int pitchCount = player.PrimaryPosition == "SP" ? 3 : 2;
            for (int i = 0; i < pitchCount; i++)
            {
                string pitch = BreakingPitches[(serial + i * 2) % BreakingPitches.Length];
                int pitchValue = Clamp(player.Stuff + rng.Next(-12, 9));
                player.PitchSkills.Add(pitch + " " + player.GetGrade(pitchValue));
            }

            player.PositionSkills.Add(player.PrimaryPosition + " A");
            PlayerSkillRules.Assign(player);
            AppearanceRules.Ensure(player, serial + 1);
            return player;
        }

        private static PlayerData CreateBatter(Random rng, int serial, int jersey, bool firstTeam, int index)
        {
            int floor = firstTeam ? 55 : 45;
            int ceiling = firstTeam ? 89 : 80;

            var player = CreateCommon(rng, serial, jersey, firstTeam);
            player.Type = PlayerType.Batter;

            int posIndex = index % BatterPositions.Length;
            player.PrimaryPosition = BatterPositions[posIndex];
            player.Contact = Next(rng, floor, ceiling);
            player.Power = Next(rng, floor - 3, ceiling);
            player.Discipline = Next(rng, floor - 5, ceiling - 1);
            player.Athleticism = Next(rng, floor - 4, ceiling);

            player.PositionSkills.Add(player.PrimaryPosition + " A");
            if (SecondaryPositions[posIndex] != player.PrimaryPosition)
                player.PositionSkills.Add(SecondaryPositions[posIndex] + " " + player.GetGrade(Next(rng, 58, 79)));

            PlayerSkillRules.Assign(player);
            AppearanceRules.Ensure(player, serial + 1);
            return player;
        }

        private static PlayerData CreateCommon(Random rng, int serial, int jersey, bool firstTeam)
        {
            var player = new PlayerData
            {
                JerseyNumber = jersey,
                Name = MakeName(serial),
                Age = firstTeam ? rng.Next(22, 37) : rng.Next(19, 30),
                ThrowHand = rng.NextDouble() < 0.72 ? "우" : "좌",
                BatSide = rng.NextDouble() < 0.48 ? "우" : (rng.NextDouble() < 0.90 ? "좌" : "양"),
                SalaryEok = firstTeam
                    ? (float)Math.Round(0.6 + rng.NextDouble() * 7.8, 1)
                    : (float)Math.Round(0.3 + rng.NextDouble() * 1.7, 1),
                ContractYears = firstTeam ? rng.Next(1, 4) : 1,
                Mental = rng.Next(62, 96),
                Durability = rng.Next(42, 94),
                Recovery = rng.Next(45, 94),
                Professionalism = rng.Next(42, 94),
                Growth = firstTeam ? rng.Next(45, 91) : rng.Next(58, 96),
                Consistency = rng.Next(45, 93),
                Clutch = rng.Next(43, 94),
                Teamwork = rng.Next(46, 94),
                Adaptability = rng.Next(44, 94)
            };

            return player;
        }

        private static string MakeName(int serial)
        {
            string surname = Surnames[serial % Surnames.Length];
            int block = serial / Surnames.Length;
            // 600개의 서로 다른 조합. 기존 구단의 초기 이름은 유지한다.
            string given = GivenNames[(serial * 7 + block + block / 10) % GivenNames.Length];
            return surname + given;
        }

        private static int Next(Random rng, int min, int max)
        {
            return rng.Next(min, max + 1);
        }

        private static int Clamp(int value)
        {
            if (value < 35) return 35;
            if (value > 95) return 95;
            return value;
        }
    }
}
