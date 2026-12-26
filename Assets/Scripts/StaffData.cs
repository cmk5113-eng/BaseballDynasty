using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum StaffRole
    {
        GeneralManager,
        Manager,
        BenchCoach,
        PitchingCoach,
        HittingCoach,
        ScoutingDirector,
        AnalyticsDirector,
        DevelopmentDirector,
        MedicalDirector
    }

    [Serializable]
    public sealed class StaffMember
    {
        public string Name;
        public PlayerData FormerPlayer; // same identity as the retirement and career records
        public int Age;
        public StaffRole Role;
        public float SalaryEok;
        public int ContractYears;
        public int LastTrainingYear = -1;
        public int LastRewardYear;

        public int Leadership;
        public int Negotiation;
        public int PlayerEvaluation;
        public int DataAnalysis;
        public int Development;
        public int Tactics;
        public int PlayerManagement;
        public int Medical;

        public string Style;

        public string RoleLabel
        {
            get
            {
                return Role switch
                {
                    StaffRole.GeneralManager => "단장",
                    StaffRole.Manager => "감독",
                    StaffRole.BenchCoach => "수석코치",
                    StaffRole.PitchingCoach => "투수코치",
                    StaffRole.HittingCoach => "타격코치",
                    StaffRole.ScoutingDirector => "스카우트팀장",
                    StaffRole.AnalyticsDirector => "전력분석팀장",
                    StaffRole.DevelopmentDirector => "육성팀장",
                    StaffRole.MedicalDirector => "메디컬팀장",
                    _ => Role.ToString()
                };
            }
        }

        public string GetGrade(int value)
        {
            if (value >= 88) return "S";
            if (value >= 78) return "A";
            if (value >= 68) return "B";
            if (value >= 58) return "C";
            if (value >= 48) return "D";
            return "E";
        }

        public string GetRoleSummary()
        {
            return Role switch
            {
                StaffRole.GeneralManager =>
                    "협상 " + GetGrade(Negotiation) + "  평가 " + GetGrade(PlayerEvaluation) + "  리더십 " + GetGrade(Leadership),
                StaffRole.Manager =>
                    "전술 " + GetGrade(Tactics) + "  선수관리 " + GetGrade(PlayerManagement) + "  리더십 " + GetGrade(Leadership),
                StaffRole.BenchCoach =>
                    "전술 " + GetGrade(Tactics) + "  선수관리 " + GetGrade(PlayerManagement) + "  육성 " + GetGrade(Development),
                StaffRole.PitchingCoach =>
                    "육성 " + GetGrade(Development) + "  평가 " + GetGrade(PlayerEvaluation) + "  관리 " + GetGrade(PlayerManagement),
                StaffRole.HittingCoach =>
                    "육성 " + GetGrade(Development) + "  평가 " + GetGrade(PlayerEvaluation) + "  관리 " + GetGrade(PlayerManagement),
                StaffRole.ScoutingDirector =>
                    "선수평가 " + GetGrade(PlayerEvaluation) + "  협상 " + GetGrade(Negotiation) + "  데이터 " + GetGrade(DataAnalysis),
                StaffRole.AnalyticsDirector =>
                    "데이터 " + GetGrade(DataAnalysis) + "  평가 " + GetGrade(PlayerEvaluation) + "  전술 " + GetGrade(Tactics),
                StaffRole.DevelopmentDirector =>
                    "육성 " + GetGrade(Development) + "  선수관리 " + GetGrade(PlayerManagement) + "  평가 " + GetGrade(PlayerEvaluation),
                StaffRole.MedicalDirector =>
                    "메디컬 " + GetGrade(Medical) + "  선수관리 " + GetGrade(PlayerManagement) + "  리더십 " + GetGrade(Leadership),
                _ => "-"
            };
        }

        public string GetScoutingComment()
        {
            var notes = new List<string>();

            switch (Role)
            {
                case StaffRole.GeneralManager:
                    if (Negotiation >= 78) notes.Add("계약과 트레이드 협상에서 유리한 조건을 끌어내는 편입니다.");
                    if (PlayerEvaluation >= 78) notes.Add("선수 가치 판단이 정확한 편이라는 평가를 받습니다.");
                    if (Leadership <= 55) notes.Add("조직 장악력은 다소 불안하다는 평가가 있습니다.");
                    break;
                case StaffRole.Manager:
                    if (Tactics >= 78) notes.Add("경기 운영과 상황 판단이 강점으로 평가됩니다.");
                    if (PlayerManagement >= 78) notes.Add("선수단 분위기와 역할 분배를 잘 관리하는 편입니다.");
                    if (Leadership <= 55) notes.Add("라커룸 장악력에 물음표가 붙습니다.");
                    break;
                case StaffRole.PitchingCoach:
                case StaffRole.HittingCoach:
                case StaffRole.BenchCoach:
                    if (Development >= 78) notes.Add("선수의 기량 향상을 이끌어내는 능력이 뛰어납니다.");
                    if (PlayerManagement >= 78) notes.Add("선수와의 소통 및 컨디션 관리가 강점입니다.");
                    break;
                case StaffRole.ScoutingDirector:
                    if (PlayerEvaluation >= 78) notes.Add("숨은 자원과 선수의 실제 가치를 찾아내는 능력이 좋습니다.");
                    if (DataAnalysis >= 78) notes.Add("전통적 관찰과 데이터 평가를 균형 있게 활용합니다.");
                    break;
                case StaffRole.AnalyticsDirector:
                    if (DataAnalysis >= 78) notes.Add("트래킹·영상·통계 자료를 전력 판단에 잘 활용합니다.");
                    if (Tactics >= 72) notes.Add("분석 결과를 실제 경기 전략으로 연결하는 능력이 좋습니다.");
                    break;
                case StaffRole.DevelopmentDirector:
                    if (Development >= 78) notes.Add("유망주별 장기 육성 계획을 세우는 능력이 뛰어납니다.");
                    if (PlayerEvaluation >= 72) notes.Add("선수별 성장 포인트를 빠르게 파악하는 편입니다.");
                    break;
                case StaffRole.MedicalDirector:
                    if (Medical >= 78) notes.Add("부상 예방과 재활 프로그램 관리가 강점입니다.");
                    if (PlayerManagement >= 72) notes.Add("선수의 컨디션 변화를 세심하게 관리합니다.");
                    break;
            }

            if (notes.Count == 0)
                notes.Add("현재 보직에서 평균적인 수준의 평가를 받고 있습니다.");
            if (notes.Count == 1)
                notes.Add("뚜렷한 약점은 없지만 최상위권 전문성까지는 아니라는 평가입니다.");

            return string.Join("\n", notes);
        }
    }

    [Serializable]
    public sealed class StaffData
    {
        public readonly List<StaffMember> Members = new();
        public readonly List<StaffMember> Candidates = new();
        private int _candidateSearchIndex;

        public StaffMember GetByRole(StaffRole role)
        {
            foreach (var member in Members)
            {
                if (member.Role == role)
                    return member;
            }
            return null;
        }

        public string GetRoleName(StaffRole role)
        {
            var member = GetByRole(role);
            return member == null ? "공석" : member.Name;
        }

        public float GetAnnualPayrollEok()
        {
            float total = 0f;
            foreach (var member in Members)
                total += member.SalaryEok;
            return total;
        }

        public int GetExpiringCount()
        {
            int count = 0;
            foreach (var member in Members)
            {
                if (member.ContractYears <= 1)
                    count++;
            }
            return count;
        }

        public int GetVacancyCount()
        {
            int vacancy = 0;
            foreach (StaffRole role in Enum.GetValues(typeof(StaffRole)))
            {
                if (GetByRole(role) == null)
                    vacancy++;
            }
            return vacancy;
        }

        public float GetNegotiatedSalary(StaffMember candidate)
        {
            var gm = GetByRole(StaffRole.GeneralManager);
            if (gm == null)
                return candidate.SalaryEok;

            float discount = (gm.Negotiation - 50) * 0.002f;
            if (discount < 0f) discount = 0f;
            if (discount > 0.10f) discount = 0.10f;
            return (float)Math.Round(candidate.SalaryEok * (1f - discount), 2);
        }

        public float GetTerminationCost(StaffMember staff)
        {
            if (staff == null)
                return 0f;

            int remaining = staff.ContractYears < 0 ? 0 : staff.ContractYears;
            return (float)Math.Round(staff.SalaryEok * remaining * 0.35f, 2);
        }

        public float GetReplacementCost(StaffRole role)
        {
            return GetTerminationCost(GetByRole(role));
        }

        public void HireCandidate(StaffMember candidate, float negotiatedSalary)
        {
            if (candidate == null || !Candidates.Contains(candidate) ||
                (candidate.FormerPlayer != null && Members.Any(m => m.FormerPlayer == candidate.FormerPlayer))) return;
            var current = GetByRole(candidate.Role);
            if (current != null)
                Fire(current);

            Candidates.Remove(candidate);
            if (candidate.FormerPlayer != null)
                Candidates.RemoveAll(c => c.FormerPlayer == candidate.FormerPlayer);
            candidate.SalaryEok = negotiatedSalary;
            candidate.LastTrainingYear = -1;
            Members.Add(candidate);
            SortMembers();
        }

        public void Fire(StaffMember staff)
        {
            if (!Members.Remove(staff)) return;
            if (staff.FormerPlayer != null && !Candidates.Any(c => c.FormerPlayer == staff.FormerPlayer))
            {
                staff.ContractYears = 2;
                Candidates.Add(staff);
            }
        }

        // One retired player = one person in the staff market. Retain profiles across refreshes.
        public void SyncRetiredCandidates(CareerData career, DateTime date)
        {
            if (career == null) return;
            var employed = new HashSet<PlayerData>(Members.Where(m => m.FormerPlayer != null).Select(m => m.FormerPlayer));
            var existing = Candidates.Where(c => c.FormerPlayer != null).GroupBy(c => c.FormerPlayer)
                .ToDictionary(g => g.Key, g => g.First());
            var retired = career.Retirements.Where(r => r.Player != null && r.Player.Retired && r.Date <= date &&
                    date.Year - r.Date.Year <= 5 && r.Age + date.Year - r.Date.Year <= 65 && !employed.Contains(r.Player))
                .OrderByDescending(r => r.LastClubId == 0).ThenByDescending(r => r.Date)
                .GroupBy(r => r.Player).Select(g => g.First()).Take(36).ToList();
            Candidates.RemoveAll(c => c.FormerPlayer != null);
            var profiles = new List<StaffMember>();
            foreach (var entry in retired)
            {
                if (!existing.TryGetValue(entry.Player, out var profile))
                    profile = StaffGenerator.FromRetirement(entry);
                profile.Age = entry.Age + date.Year - entry.Date.Year;
                profiles.Add(profile);
            }
            Candidates.InsertRange(0, profiles);
        }

        public static string Department(StaffRole role) => role switch
        {
            StaffRole.GeneralManager => "경영·운영",
            StaffRole.Manager or StaffRole.BenchCoach or StaffRole.PitchingCoach or StaffRole.HittingCoach => "현장·코칭",
            StaffRole.ScoutingDirector or StaffRole.AnalyticsDirector => "스카우팅·분석",
            _ => "육성·의료"
        };

        public static float RewardCost(StaffMember staff) => Math.Max(0.05f, (float)Math.Round(staff.SalaryEok * 0.10f, 2));
        public static float RenewalSalary(StaffMember staff, int year) =>
            (float)Math.Round(staff.SalaryEok * (staff.LastRewardYear == year || staff.LastRewardYear == year - 1 ? 1.02f : 1.05f), 2);

        public string Reward(StaffMember staff, FinanceData finance, DateTime date)
        {
            if (staff == null || !Members.Contains(staff) || staff.ContractYears <= 0) return "재직 중인 계약 직원만 포상할 수 있습니다.";
            if (staff.LastRewardYear == date.Year) return "이번 시즌에 이미 포상했습니다.";
            if (!finance.TrySpend(RewardCost(staff), date, BudgetCategory.FrontOffice, "직원 포상: " + staff.Name + " (" + staff.RoleLabel + ")"))
                return "포상금을 지급할 현금이 부족합니다.";
            staff.LastRewardYear = date.Year;
            return null;
        }

        public void Renew(StaffMember staff, float newSalary, int years)
        {
            staff.SalaryEok = (float)Math.Round(newSalary, 2);
            staff.ContractYears = years;
        }

        public string Train(StaffMember staff, int year)
        {
            staff.LastTrainingYear = year;

            string statName;
            int before;

            switch (staff.Role)
            {
                case StaffRole.GeneralManager:
                    statName = "협상";
                    before = staff.Negotiation;
                    staff.Negotiation = Clamp(staff.Negotiation + 3);
                    return statName + " " + staff.GetGrade(before) + " → " + staff.GetGrade(staff.Negotiation);
                case StaffRole.Manager:
                    statName = "전술";
                    before = staff.Tactics;
                    staff.Tactics = Clamp(staff.Tactics + 3);
                    return statName + " " + staff.GetGrade(before) + " → " + staff.GetGrade(staff.Tactics);
                case StaffRole.ScoutingDirector:
                    statName = "선수평가";
                    before = staff.PlayerEvaluation;
                    staff.PlayerEvaluation = Clamp(staff.PlayerEvaluation + 3);
                    return statName + " " + staff.GetGrade(before) + " → " + staff.GetGrade(staff.PlayerEvaluation);
                case StaffRole.AnalyticsDirector:
                    statName = "데이터";
                    before = staff.DataAnalysis;
                    staff.DataAnalysis = Clamp(staff.DataAnalysis + 3);
                    return statName + " " + staff.GetGrade(before) + " → " + staff.GetGrade(staff.DataAnalysis);
                case StaffRole.DevelopmentDirector:
                case StaffRole.PitchingCoach:
                case StaffRole.HittingCoach:
                    statName = "육성";
                    before = staff.Development;
                    staff.Development = Clamp(staff.Development + 3);
                    return statName + " " + staff.GetGrade(before) + " → " + staff.GetGrade(staff.Development);
                case StaffRole.MedicalDirector:
                    statName = "메디컬";
                    before = staff.Medical;
                    staff.Medical = Clamp(staff.Medical + 3);
                    return statName + " " + staff.GetGrade(before) + " → " + staff.GetGrade(staff.Medical);
                default:
                    statName = "선수관리";
                    before = staff.PlayerManagement;
                    staff.PlayerManagement = Clamp(staff.PlayerManagement + 3);
                    return statName + " " + staff.GetGrade(before) + " → " + staff.GetGrade(staff.PlayerManagement);
            }
        }

        public void AdvanceContracts(DateTime fromDate, DateTime toDate)
        {
            for (int year = fromDate.Year + 1; year <= toDate.Year; year++)
            {
                foreach (var member in Members)
                {
                    if (member.ContractYears > 0)
                        member.ContractYears--;
                    if (member.FormerPlayer != null) member.Age++;
                }
            }
        }

        public void RefreshCandidates()
        {
            _candidateSearchIndex++;
            Candidates.RemoveAll(c => c.FormerPlayer == null);
            StaffGenerator.FillCandidates(this, 20270200 + _candidateSearchIndex * 31);
        }

        private void SortMembers()
        {
            Members.Sort((a, b) => ((int)a.Role).CompareTo((int)b.Role));
        }

        private static int Clamp(int value)
        {
            if (value < 35) return 35;
            if (value > 99) return 99;
            return value;
        }
    }

    public static class StaffGenerator
    {
        private static readonly string[] Surnames =
        {
            "김", "이", "박", "최", "정", "강", "조", "윤", "장", "임", "한", "오", "서", "신", "권", "황"
        };

        private static readonly string[] GivenNames =
        {
            "준호", "성진", "동욱", "재성", "상민", "태식", "영철", "현수", "민호",
            "정훈", "기태", "재훈", "승범", "병호", "태준", "원석", "규민", "성호",
            "승재", "도훈", "성욱", "진호", "재원", "민석", "태호", "정민", "윤호"
        };

        public static StaffData Generate()
        {
            var rng = new Random(20270102);
            var data = new StaffData();

            data.Members.Add(Create(rng, 0, StaffRole.GeneralManager, 2.8f, 3, "유망주와 재정 건전성을 중시하는 장기 운영형"));
            data.Members.Add(Create(rng, 1, StaffRole.Manager, 3.4f, 2, "선수 자율성을 존중하지만 승부처에서는 적극적으로 개입"));
            data.Members.Add(Create(rng, 2, StaffRole.BenchCoach, 1.1f, 2, "감독 보좌와 선수단 분위기 관리에 강점"));
            data.Members.Add(Create(rng, 3, StaffRole.PitchingCoach, 1.3f, 2, "제구와 변화구 완성도를 중시하는 안정형"));
            data.Members.Add(Create(rng, 4, StaffRole.HittingCoach, 1.2f, 1, "선구안과 강한 타구 생산을 중시하는 현대적 지도자"));
            data.Members.Add(Create(rng, 5, StaffRole.ScoutingDirector, 1.5f, 3, "현장 관찰을 우선하되 데이터도 적극 활용"));
            data.Members.Add(Create(rng, 6, StaffRole.AnalyticsDirector, 1.4f, 2, "트래킹 데이터와 상대 패턴 분석을 중시"));
            data.Members.Add(Create(rng, 7, StaffRole.DevelopmentDirector, 1.3f, 3, "장기 성장 계획과 반복 훈련을 중시"));
            data.Members.Add(Create(rng, 8, StaffRole.MedicalDirector, 1.2f, 1, "부상 예방과 단계적 복귀를 우선"));

            FillCandidates(data, 20270117);
            return data;
        }

        public static void FillCandidates(StaffData data, int seed)
        {
            var rng = new Random(seed);
            var nameRng=new GameRandom(unchecked(seed*313+19997));
            var reserved=new HashSet<string>(data.Members.Concat(data.Candidates).Select(p=>p.Name));
            int serial = seed % 97;

            foreach (StaffRole role in Enum.GetValues(typeof(StaffRole)))
            {
                for (int i = 0; i < (role == StaffRole.Manager ? 5 : 2); i++)
                {
                    float salary = GetCandidateSalary(role, rng);
                    int years = rng.Next(1, 4);
                    string style = GetStyle(role, i);
                    data.Candidates.Add(Create(rng, serial++, role, salary, years, style,KoreanNamePool.NextUnique(nameRng,reserved)));
                }
            }
        }

        public static StaffMember FromRetirement(RetirementRecord entry)
        {
            var p = entry.Player;
            var rng = new Random(unchecked(GameRandom.StableHash(p.Name ?? "") + entry.Date.Year * 313 +
                entry.LastClubId * 419 + entry.LastJerseyNumber * 37 + (p.Appearance?.Seed ?? 0)));
            bool mentor = PlayerSkillRules.Has(p, PlayerSpecialSkill.Mentor);
            int roll = rng.Next(100);
            StaffRole role = p.IsPitcher ? StaffRole.PitchingCoach : StaffRole.HittingCoach;
            if (p.Teamwork >= 75 && p.Professionalism >= 70 && roll < 12) role = StaffRole.Manager;
            else if (p.Teamwork >= 70 && roll < 28) role = StaffRole.BenchCoach;
            else if (mentor && roll < 52) role = StaffRole.DevelopmentDirector;
            else if (p.Adaptability >= 65 && roll >= 85) role = StaffRole.ScoutingDirector;

            int experience = Math.Min(15, Math.Max(p.ServiceSeasons, Math.Max(0, p.PostingServiceSeasons)));
            int Rating(int trait, int bonus = 0) =>
                Math.Max(40, Math.Min(94, 45 + trait * 3 / 10 + experience / 2 + bonus + rng.Next(-9, 10)));
            return new StaffMember
            {
                FormerPlayer = p, Name = p.Name, Age = entry.Age, Role = role,
                SalaryEok = (float)Math.Round(GetCandidateSalary(role, rng) * (0.78f + experience * 0.015f), 2),
                ContractYears = rng.Next(1, 4),
                Leadership = Rating(p.Teamwork), Negotiation = Rating(p.Adaptability, -9),
                PlayerEvaluation = Rating(p.Consistency, 3), DataAnalysis = Rating(p.Adaptability, -5),
                Development = Rating(p.Professionalism, mentor ? 12 : 4),
                Tactics = Rating(p.Clutch, 3), PlayerManagement = Rating(p.Teamwork, mentor ? 8 : 2),
                Medical = Rating(p.Recovery, -12),
                Style = GetStyle(role, rng.Next(2)) + " · 현역 선수 경험을 살리는 지도자"
            };
        }

        private static float GetCandidateSalary(StaffRole role, Random rng)
        {
            float baseSalary = role switch
            {
                StaffRole.Manager => 3.0f,
                StaffRole.GeneralManager => 2.5f,
                StaffRole.ScoutingDirector => 1.4f,
                StaffRole.AnalyticsDirector => 1.4f,
                StaffRole.DevelopmentDirector => 1.3f,
                _ => 1.1f
            };

            return (float)Math.Round(baseSalary * (0.85f + (float)rng.NextDouble() * 0.55f), 2);
        }

        private static string GetStyle(StaffRole role, int variant)
        {
            return role switch
            {
                StaffRole.GeneralManager => variant == 0 ? "유망주와 재정 효율을 중시하는 장기 운영형" : "즉시전력과 적극적인 시장 개입을 선호",
                StaffRole.Manager => variant switch
                {
                    0 => "데이터와 매치업을 중시하는 전략형",
                    1 => "선수 신뢰와 라커룸 장악을 중시",
                    2 => "기동력과 스몰볼을 중시하는 작전형",
                    3 => "장타와 빅이닝을 중시하는 공격형",
                    _ => "유망주 육성과 로테이션을 중시"
                },
                StaffRole.BenchCoach => variant == 0 ? "세밀한 경기 준비와 감독 보좌에 강점" : "선수단 소통과 분위기 관리에 강점",
                StaffRole.PitchingCoach => variant == 0 ? "제구와 변화구 완성도를 중시" : "구속과 구위 향상을 중시",
                StaffRole.HittingCoach => variant == 0 ? "출루와 선구안을 중시" : "장타와 강한 타구 생산을 중시",
                StaffRole.ScoutingDirector => variant == 0 ? "현장 관찰과 툴 평가를 중시" : "데이터와 성장 가능성을 중시",
                StaffRole.AnalyticsDirector => variant == 0 ? "트래킹 데이터와 패턴 분석을 중시" : "영상 분석과 전략 적용을 중시",
                StaffRole.DevelopmentDirector => variant == 0 ? "장기 성장 계획과 기본기 반복을 중시" : "개인별 맞춤 훈련과 빠른 승격을 선호",
                StaffRole.MedicalDirector => variant == 0 ? "부상 예방과 보수적 복귀를 중시" : "컨디셔닝과 빠른 회복 프로토콜을 중시",
                _ => "균형형"
            };
        }

        private static StaffMember Create(Random rng, int index, StaffRole role, float salary, int contractYears, string style,string name=null)
        {
            var s = new StaffMember
            {
                Name = name ?? (Surnames[Math.Abs(index) % Surnames.Length] + GivenNames[Math.Abs(index * 5 + 2) % GivenNames.Length]),
                Age = rng.Next(36, 62),
                Role = role,
                SalaryEok = salary,
                ContractYears = contractYears,
                Leadership = rng.Next(55, 91),
                Negotiation = rng.Next(50, 91),
                PlayerEvaluation = rng.Next(52, 93),
                DataAnalysis = rng.Next(45, 94),
                Development = rng.Next(50, 93),
                Tactics = rng.Next(48, 92),
                PlayerManagement = rng.Next(52, 93),
                Medical = rng.Next(45, 91),
                Style = style
            };

            ApplyRoleBias(s, rng);
            return s;
        }

        private static void ApplyRoleBias(StaffMember s, Random rng)
        {
            switch (s.Role)
            {
                case StaffRole.GeneralManager:
                    s.Negotiation = rng.Next(72, 93);
                    s.PlayerEvaluation = rng.Next(68, 92);
                    s.Leadership = rng.Next(66, 90);
                    break;
                case StaffRole.Manager:
                    s.Tactics = rng.Next(70, 93);
                    s.PlayerManagement = rng.Next(68, 92);
                    s.Leadership = rng.Next(70, 93);
                    break;
                case StaffRole.BenchCoach:
                    s.Tactics = rng.Next(64, 88);
                    s.PlayerManagement = rng.Next(70, 92);
                    s.Development = rng.Next(62, 88);
                    break;
                case StaffRole.PitchingCoach:
                case StaffRole.HittingCoach:
                    s.Development = rng.Next(70, 94);
                    s.PlayerEvaluation = rng.Next(66, 90);
                    s.PlayerManagement = rng.Next(62, 88);
                    break;
                case StaffRole.ScoutingDirector:
                    s.PlayerEvaluation = rng.Next(76, 95);
                    s.Negotiation = rng.Next(62, 88);
                    s.DataAnalysis = rng.Next(58, 90);
                    break;
                case StaffRole.AnalyticsDirector:
                    s.DataAnalysis = rng.Next(80, 96);
                    s.PlayerEvaluation = rng.Next(64, 88);
                    s.Tactics = rng.Next(60, 88);
                    break;
                case StaffRole.DevelopmentDirector:
                    s.Development = rng.Next(78, 95);
                    s.PlayerManagement = rng.Next(66, 90);
                    s.PlayerEvaluation = rng.Next(62, 88);
                    break;
                case StaffRole.MedicalDirector:
                    s.Medical = rng.Next(80, 96);
                    s.PlayerManagement = rng.Next(66, 90);
                    s.Leadership = rng.Next(58, 84);
                    break;
            }
        }
    }
}
