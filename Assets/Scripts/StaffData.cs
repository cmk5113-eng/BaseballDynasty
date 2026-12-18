using System;
using System.Collections.Generic;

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
        public int Age;
        public StaffRole Role;
        public float SalaryEok;
        public int ContractYears;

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

        public StaffMember GetByRole(StaffRole role)
        {
            foreach (var member in Members)
            {
                if (member.Role == role)
                    return member;
            }

            return null;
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
            "정훈", "기태", "재훈", "승범", "병호", "태준", "원석", "규민", "성호"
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

            return data;
        }

        private static StaffMember Create(Random rng, int index, StaffRole role, float salary, int contractYears, string style)
        {
            var s = new StaffMember
            {
                Name = Surnames[index % Surnames.Length] + GivenNames[(index * 5 + 2) % GivenNames.Length],
                Age = rng.Next(38, 61),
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
