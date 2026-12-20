using System;
using System.Collections.Generic;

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
        None = 0, LeftBatterKiller = 1 << 0, LeftPitcherKiller = 1 << 1,
        LoneAce = 1 << 2, GiantKiller = 1 << 3, AceKiller = 1 << 4,
        RivalrySpirit = 1 << 5, Slugger = 1 << 6, Superstar = 1 << 7,
        LaserThrow = 1 << 8, SprayHitter = 1 << 9, Closer = 1 << 10
    }

    // Fixed player traits: apply only to the current play, never mutate base ratings.
    public static class PlayerSkillRules
    {
        private static readonly PlayerSpecialSkill[] All =
        {
            PlayerSpecialSkill.LeftBatterKiller, PlayerSpecialSkill.LeftPitcherKiller,
            PlayerSpecialSkill.LoneAce, PlayerSpecialSkill.GiantKiller, PlayerSpecialSkill.AceKiller,
            PlayerSpecialSkill.RivalrySpirit, PlayerSpecialSkill.Slugger, PlayerSpecialSkill.Superstar,
            PlayerSpecialSkill.LaserThrow, PlayerSpecialSkill.SprayHitter, PlayerSpecialSkill.Closer
        };
        private static readonly string[] Names =
        {
            "좌타킬러", "좌투킬러", "론에이스", "자이언트킬러", "에이스킬러", "승부의식",
            "거포본능", "슈퍼스타", "레이저송구", "스프레이히터", "끝판왕"
        };
        private static readonly string[] Descriptions =
        {
            "좌타자 상대 구위·제구 +5", "좌투수 상대 컨택·파워·선구안 +5",
            "팀이 뒤질 때 주요 능력 +4", "경기 전 순위가 더 높은 팀 상대 주요 능력 +4",
            "상대 1·2선발이 실제 투구할 때 컨택·파워·선구안 +5",
            "라이벌 강도 45 이상인 상대 팀과 경기 시 주요 능력 +4",
            "타격 시 파워 +7", "7회 이후 2점차 이내 주요 능력 +5",
            "실제 수비 위치에 따라 외야 추가 진루 억제, 내야 병살, 포수 도루 저지 강화",
            "타격 시 컨택 +5·선구안 +2", "9회 이후 1~3점 리드에서 구원 등판 시 구위·제구 +7"
        };

        public static bool Has(PlayerData p, PlayerSpecialSkill skill) => p != null && (p.SpecialSkills & skill) != 0;
        public static string Text(PlayerData p, bool detailed = false)
        {
            var items = new List<string>();
            for (int i = 0; i < All.Length; i++)
                if (Has(p, All[i])) items.Add(Names[i] + (detailed ? " · " + Descriptions[i] : ""));
            return items.Count == 0 ? "없음" : string.Join(detailed ? "\n" : " / ", items);
        }

        // Separate deterministic random stream: generating a trait does not advance match,
        // market, draft or roster RNG. Old saves receive the same result on repeated loads.
        public static void Assign(PlayerData p)
        {
            unchecked
            {
                int seed = 173;
                foreach (char c in (p.Name ?? "") + "|" + (p.Nationality ?? "") + "|" + (p.PrimaryPosition ?? "")) seed = seed * 31 + c;
                seed = (((seed * 31 + p.Age) * 31 + p.Clutch) * 31 + p.Growth) * 31 + p.Durability;
                var rng = new GameRandom(seed);
                int roll = rng.Next(100);
                int count = roll < 28 ? 0 : roll < 75 ? 1 : roll < 95 ? 2 : 3;
                p.SpecialSkills = PlayerSpecialSkill.None;
                var pool = new List<(PlayerSpecialSkill Skill, int Weight)>();
                pool.Add((PlayerSpecialSkill.LoneAce, 5));
                pool.Add((PlayerSpecialSkill.GiantKiller, 5));
                pool.Add((PlayerSpecialSkill.RivalrySpirit, 5));
                pool.Add((PlayerSpecialSkill.Superstar, p.Clutch >= 75 ? 5 : 2));
                if (p.IsPitcher)
                {
                    pool.Add((PlayerSpecialSkill.LeftBatterKiller, 9));
                    if (p.PrimaryPosition == "RP" || p.PrimaryPosition == "CP")
                        pool.Add((PlayerSpecialSkill.Closer, p.PrimaryPosition == "CP" ? 10 : 4));
                }
                else
                {
                    pool.Add((PlayerSpecialSkill.LeftPitcherKiller, 8));
                    pool.Add((PlayerSpecialSkill.AceKiller, 5));
                    if (p.Power >= 65) pool.Add((PlayerSpecialSkill.Slugger, p.Power >= 78 ? 9 : 4));
                    if (p.Contact >= 60) pool.Add((PlayerSpecialSkill.SprayHitter, p.Contact >= 75 ? 9 : 4));
                    if (p.PrimaryPosition != "DH" && p.Athleticism >= 60) pool.Add((PlayerSpecialSkill.LaserThrow, 5));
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
                        p.SpecialSkills |= pool[i].Skill;
                        pool.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        public struct Boost
        {
            public int Contact, Power, Discipline, Stuff, Command;
        }
        private static int Common(PlayerData p, int inning, int lead, bool stronger, bool rival)
        {
            int bonus = 0;
            if (lead < 0 && Has(p, PlayerSpecialSkill.LoneAce)) bonus += 4;
            if (stronger && Has(p, PlayerSpecialSkill.GiantKiller)) bonus += 4;
            if (rival && Has(p, PlayerSpecialSkill.RivalrySpirit)) bonus += 4;
            if (inning >= 7 && Math.Abs(lead) <= 2 && Has(p, PlayerSpecialSkill.Superstar)) bonus += 5;
            return bonus;
        }
        private static int Cap(int value) => Math.Min(12, value);
        public static Boost Batting(PlayerData batter, PlayerData pitcher, int inning, int lead, bool stronger, bool rival, bool opposingAce)
        {
            if (batter == null || batter.IsPitcher) return default;
            int common = Common(batter, inning, lead, stronger, rival);
            if (pitcher != null && pitcher.ThrowHand == "좌" && Has(batter, PlayerSpecialSkill.LeftPitcherKiller)) common += 5;
            if (opposingAce && Has(batter, PlayerSpecialSkill.AceKiller)) common += 5;
            bool spray = Has(batter, PlayerSpecialSkill.SprayHitter);
            return new Boost { Contact = Cap(common + (spray ? 5 : 0)), Power = Cap(common + (Has(batter, PlayerSpecialSkill.Slugger) ? 7 : 0)), Discipline = Cap(common + (spray ? 2 : 0)) };
        }
        public static Boost Pitching(PlayerData pitcher, PlayerData batter, int inning, int lead, bool stronger, bool rival, bool closingAssignment)
        {
            if (pitcher == null || !pitcher.IsPitcher) return default;
            int bonus = Common(pitcher, inning, lead, stronger, rival);
            bool left = batter != null && (batter.BatSide == "좌" || (batter.BatSide == "양" && pitcher.ThrowHand == "우"));
            if (left && Has(pitcher, PlayerSpecialSkill.LeftBatterKiller)) bonus += 5;
            if (closingAssignment && Has(pitcher, PlayerSpecialSkill.Closer)) bonus += 7;
            return new Boost { Stuff = Cap(bonus), Command = Cap(bonus) };
        }
        public static float LaserAdvance(PlayerData p, string position) =>
            Has(p, PlayerSpecialSkill.LaserThrow) && (position == "LF" || position == "CF" || position == "RF") ? .05f : 0f;
        public static float LaserDoublePlay(PlayerData p, string position) =>
            Has(p, PlayerSpecialSkill.LaserThrow) && (position == "1B" || position == "2B" || position == "3B" || position == "SS") ? .025f : 0f;
        public static float LaserSteal(PlayerData p, string position) =>
            Has(p, PlayerSpecialSkill.LaserThrow) && position == "C" ? .06f : 0f;
    }

    [Serializable]
    public sealed class PlayerData
    {
        public int JerseyNumber;
        public bool Retired;
        public PlayerPsychology Psychology;
        public string Name;
        public int Age;
        public PlayerType Type;
        public PlayerSpecialSkill SpecialSkills;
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
        public int RenewalPendingSeason;
        public int SalaryEffectiveSeason;
        public float PriorSeasonSalaryEok;

        // 훈련과 컨디션 상태
        public int TrainingFocus;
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
        public string PositionSkillText => PositionSkills.Count == 0 ? "-" : string.Join("  /  ", PositionSkills);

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

    public sealed class RosterData
    {
        public readonly List<PlayerData> FirstTeam = new();
        public readonly List<PlayerData> SecondTeam = new();
        public List<int> RetiredNumbers = new();
        public int ForeignReleasedSeason, ForeignReleasedRegularUsd, ForeignReleasedRegularAllowanceUsd, ForeignReleasedAsianUsd;
        public int ForeignCapViolationStreak;
        public int DomesticCapSettledSeason;
        public float DomesticCapSettledEok;

        public IReadOnlyList<PlayerData> GetPlayers(RosterLevel level)
        {
            return level == RosterLevel.FirstTeam ? FirstTeam : SecondTeam;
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

        public bool CanRetireNumber(int number)
        {
            if (number < 1 || number > 99 || RetiredNumbers.Contains(number)) return false;
            return !FirstTeam.Exists(p => p.JerseyNumber == number) && !SecondTeam.Exists(p => p.JerseyNumber == number);
        }

        public bool ReserveRetiredNumber(int number)
        {
            if (!CanRetireNumber(number)) return false;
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
            player.PrimaryPosition = index < (firstTeam ? 5 : 4) ? "SP" : (firstTeam && index == 11 ? "CP" : "RP");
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
