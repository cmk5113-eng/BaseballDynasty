using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    public enum PlayerPersonality { Professional, Competitive, TeamOriented, Ambitious, Sensitive, Calm, Loyal, Diligent, Sociable, Impulsive, Perfectionist }
    public enum RoleExpectation { Core, Contributor, Development, Depth }
    public enum ClubhouseTalk { Encourage, DiscussRole, DevelopmentPlan, Mediate }

    // Psychological values are simulation internals, not displayed ability ratings.
    public sealed class PlayerPsychology
    {
        public PlayerPersonality Personality;
        public RoleExpectation Role = RoleExpectation.Depth;
        public float Morale = 65f, ManagerTrust = 63f, Unrest;
        public int ClubId = -1, ExpectationSeason;
        public string ManagerKey = "", Concern = "";
        public bool TradeRequest, LastFirstTeam;
        public DateTime LastConversation;
        public int HealthyFirstGames, HealthyFarmGames, FirstAppearances, FarmAppearances, FirstStarts;
        public int Wins, Losses, PA, AB, H, TB, BB, HBP, SF, Outs, ER;
        public int LastFirstGames, LastFarmGames, LastFirstAppearances, LastFarmAppearances, LastFirstStarts;
        public string LastReport = "아직 정기 평가 전";

        public void ClearPeriod()
        {
            HealthyFirstGames = HealthyFarmGames = FirstAppearances = FarmAppearances = FirstStarts = 0;
            Wins = Losses = PA = AB = H = TB = BB = HBP = SF = Outs = ER = 0;
        }
    }

    public sealed class ClubhouseEvent
    {
        public DateTime Date;
        public int ClubId;
        public PlayerData Player;
        public string Kind, Detail;
    }

    // Identity follows the player, while relationships, captaincy and mentorship belong to a club.
    public sealed class PlayerClubIdentity
    {
        public int ClubId = -1;
        public DateTime Joined;
        public bool EstimatedTenure, LearnedMentorSkill;
    }

    public sealed class TeammateRelationship
    {
        public PlayerData A, B;
        public float Affinity;
        public DateTime Since, LastMediation;
        public PlayerData Other(PlayerData p) => A == p ? B : B == p ? A : null;
    }

    public sealed class MentorPair
    {
        public PlayerData Mentor, Pupil;
        public DateTime Assigned;
        public int Months;
        public float SkillProgress;
        public string LastReport = "멘토링 시작";
    }

    public sealed class RosterCulture
    {
        public readonly List<PlayerData> Members = new();
        public readonly List<TeammateRelationship> Relationships = new();
        public readonly List<MentorPair> Mentors = new();
        public PlayerData Captain;
        public DateTime CaptainSince, LastManualCaptainChange;
        public int LastMonth;
    }

    public static class TeamCulture
    {
        private static float Clip(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
        public static bool Member(PlayerData p, DateTime date) => p != null && !p.Retired &&
            (p.ContractYears > 0 || p.RenewalPendingSeason > 0) && p.DraftEntrySeason <= date.Year;
        private static bool Active(PlayerData p, DateTime date) => Member(p, date) && p.ContractYears > 0 && !MilitaryRules.IsServing(p);
        public static RosterCulture Ensure(RosterData roster) => roster.Culture ??= new RosterCulture();
        public static float Tenure(PlayerData p, DateTime date) => p.ClubIdentity == null || p.ClubIdentity.ClubId < 0 || p.ClubIdentity.Joined == default ?
            0f : Math.Max(0f, (float)(date.Date - p.ClubIdentity.Joined.Date).TotalDays / 365.2425f);
        public static int FranchiseLevel(PlayerData p, DateTime date)
        {
            if (p.ClubIdentity == null || p.ClubIdentity.ClubId < 0 || p.ClubIdentity.Joined == default) return 0;
            var joined = p.ClubIdentity.Joined;
            float fame = PlayerPopularity.Score(p);
            return date >= joined.AddYears(10) && fame >= 75f ? 2 :
                (date >= joined.AddYears(5) && fame >= 60f || date >= joined.AddYears(8) && fame >= 50f) ? 1 : 0;
        }
        public static string FranchiseLabel(PlayerData p, DateTime date) => FranchiseLevel(p, date) == 2 ? "구단 레전드" :
            FranchiseLevel(p, date) == 1 ? "프랜차이즈 스타" : Tenure(p, date) >= 5f ? "장기 소속" : "일반 선수";

        private static DateTime FirstKnownJoin(GameSession s, LeagueClub club, PlayerData p, DateTime date, out bool estimated)
        {
            estimated = false;
            // Existing records identify consecutive seasons spent in the current club.
            DateTime join = date.Date;
            bool found = false;
            foreach (var year in s.League.Seasons.AsEnumerable().Reverse())
            {
                var r = year.Record(p);
                if (r == null)
                {
                    if (year.Year == date.Year) continue;
                    break;
                }
                if (r.LastClubId != club.Id) break;
                found = true;
                join = new DateTime(year.Year, 1, 1);
                if (r.ClubSplits != null && r.ClubSplits.Keys.Any(id => id != club.Id)) break;
            }
            if (found)
            {
                // Only season-level tenure can be recovered from a legacy save.
                estimated = true;
                if (p.DraftEntrySeason > 0 && join.Year < p.DraftEntrySeason) join = new DateTime(p.DraftEntrySeason, 1, 1);
                return join < date ? join : date.Date;
            }
            // Fictional opening rosters have no pre-game transactional history.
            if (s.League.Seasons.Count == 1 && s.League.Current.GamesPlayed == 0 && p.DraftEntrySeason <= 0)
            {
                int years = Math.Max(0, Math.Min(6, Math.Min(p.ServiceSeasons, p.Age - 19)));
                estimated = years > 0;
                return date.Date.AddYears(-years);
            }
            return date.Date;
        }

        private static int PairHash(PlayerData a, PlayerData b, int salt = 0)
        {
            // Symmetric, deterministic and independent of the game's match RNG.
            string an = (a.Name ?? "") + "|" + a.Nationality, bn = (b.Name ?? "") + "|" + b.Nationality;
            if (StringComparer.Ordinal.Compare(an, bn) > 0) { string temp = an; an = bn; bn = temp; }
            return GameRandom.StableHash(an + "|" + bn + "|" + salt);
        }
        private static float NaturalAffinity(PlayerData a, PlayerData b)
        {
            float noise = (uint)PairHash(a, b) % 57 - 28f;
            float affinity = 50f + noise + (a.Teamwork + b.Teamwork - 140f) * .11f;
            if (Math.Abs(a.Age - b.Age) <= 3) affinity += 5f;
            if (a.IsPitcher == b.IsPitcher) affinity += 3f;
            if (a.PrimaryPosition == b.PrimaryPosition && Math.Abs(a.Age - b.Age) <= 5) affinity -= 9f;
            if (a.IsForeignPlayer && b.IsForeignPlayer && a.Nationality == b.Nationality) affinity += 5f;
            var pa=ClubhouseData.Profile(a).Personality; var pb=ClubhouseData.Profile(b).Personality;
            if (pa == PlayerPersonality.TeamOriented || pb == PlayerPersonality.TeamOriented || pa == PlayerPersonality.Sociable || pb == PlayerPersonality.Sociable) affinity += 4f;
            if (pa == PlayerPersonality.Loyal && pb == PlayerPersonality.Loyal) affinity += 3f;
            if (pa == PlayerPersonality.Ambitious && pb == PlayerPersonality.Ambitious && a.PrimaryPosition == b.PrimaryPosition) affinity -= 5f;
            return Clip(affinity, 12f, 88f);
        }
        public static string RelationLabel(float affinity) => affinity >= 80f ? "절친·강한 신뢰" : affinity >= 65f ? "친밀" :
            affinity >= 40f ? "보통" : affinity >= 25f ? "경쟁·긴장" : "갈등";
        public static TeammateRelationship Relation(RosterData roster, PlayerData a, PlayerData b) =>
            roster.Culture?.Relationships.FirstOrDefault(r => r.A == a && r.B == b || r.A == b && r.B == a);
        public static string MediationProblem(GameSession s, TeammateRelationship pair, DateTime date)
        {
            if (pair == null || s.Roster.Culture == null || !s.Roster.Culture.Relationships.Contains(pair) ||
                !Active(pair.A,date) || !Active(pair.B,date)) return "현재 활동 중인 우리 구단 선수의 관계만 중재할 수 있습니다.";
            if (pair.Affinity >= 65f) return "이미 관계가 양호합니다.";
            if (pair.LastMediation != default && (date - pair.LastMediation).Days < 45) return "동일 관계 중재는 45일마다 가능합니다.";
            return s.Clubhouse.TalkProblem(s,pair.A,date,ClubhouseTalk.Mediate);
        }
        public static string Mediate(GameSession s, TeammateRelationship pair, DateTime date)
        {
            if (date.Date != s.Calendar.CurrentDate.Date) return "현재 날짜에만 중재할 수 있습니다.";
            string error = MediationProblem(s,pair,date); if (error != null) return error;
            error = s.Clubhouse.Talk(s,pair.A,date,ClubhouseTalk.Mediate,out _);
            if (error != null) return error;
            pair.LastMediation = date.Date;
            pair.Affinity = Clip(pair.Affinity + 9f,0f,100f);
            var mood = ClubhouseData.Profile(pair.B);
            mood.Unrest = Clip(mood.Unrest - 3f,0f,100f);
            Record(s,date,0,pair.A,"선수 관계 중재",pair.A.Name + " · " + pair.B.Name + " / " + RelationLabel(pair.Affinity));
            return null;
        }
        private static TeammateRelationship Link(RosterData roster, PlayerData a, PlayerData b, DateTime date)
        {
            var existing = Relation(roster, a, b);
            if (existing != null) return existing;
            var r = new TeammateRelationship { A = a, B = b, Affinity = NaturalAffinity(a, b), Since = date.Date };
            Ensure(roster).Relationships.Add(r);
            return r;
        }
        private static void SeedRelations(RosterData roster, List<PlayerData> players, IEnumerable<PlayerData> newcomers, DateTime date)
        {
            // Sparse, meaningful pairs instead of every possible combination. Each player gets
            // a potential friend and a potential competitor, plus explicitly assigned mentors.
            foreach (var p in newcomers)
            {
                var peers = players.Where(q => q != p).Select(q => (Player: q, Affinity: NaturalAffinity(p,q))).ToList();
                if (peers.Count == 0) continue;
                Link(roster, p, peers.OrderByDescending(q => q.Affinity).First().Player, date);
                if (peers.Count > 1) Link(roster, p, peers.OrderBy(q => q.Affinity).First().Player, date);
            }
        }

        public static float Leadership(PlayerData p) => Clip(p.Teamwork * .40f + p.Professionalism * .35f +
            Math.Min(20f, Math.Max(0, p.ServiceSeasons) * 2.5f + Math.Max(0, p.Age - 25)) +
            PlayerPopularity.Score(p) * .05f, 0f, 100f);
        public static string LeadershipLabel(PlayerData p) => Leadership(p) >= 80f ? "탁월" : Leadership(p) >= 65f ? "우수" :
            Leadership(p) >= 50f ? "보통" : "성장 필요";
        public static bool CaptainEligible(RosterData roster, PlayerData p, DateTime date) =>
            p != null && roster.FirstTeam.Contains(p) && Active(p,date) && p.Age >= 24;
        public static string CaptainProblem(GameSession s, PlayerData p, DateTime date)
        {
            if (!CaptainEligible(s.Roster,p,date)) return "24세 이상 활동 중인 1군 선수만 주장에 선임할 수 있습니다.";
            var c = s.Roster.Culture;
            if (c?.Captain == p) return "이미 주장입니다.";
            if (c != null && c.LastManualCaptainChange != default && (date - c.LastManualCaptainChange).TotalDays < 30 &&
                CaptainEligible(s.Roster,c.Captain,date)) return "주장 교체는 30일 간격으로 가능합니다.";
            return null;
        }
        private static void Record(GameSession s, DateTime date, int id, PlayerData p, string kind, string detail)
        {
            s.Clubhouse.History.Add(new ClubhouseEvent { Date = date, ClubId = id, Player = p, Kind = kind, Detail = detail });
        }
        public static string AppointCaptain(GameSession s, PlayerData p, DateTime date)
        {
            if (date.Date != s.Calendar.CurrentDate.Date) return "현재 날짜에만 선임할 수 있습니다.";
            string error = CaptainProblem(s,p,date);
            if (error != null) return error;
            var c = Ensure(s.Roster);
            c.Captain = p; c.CaptainSince = c.LastManualCaptainChange = date.Date;
            Record(s,date,0,p,"주장 선임",p.Name + " · 새 주장으로 선임");
            return null;
        }
        public static bool MentorEligible(PlayerData p, DateTime date) => Active(p,date) && (p.Age >= 30 || p.Age >= 27 && p.ServiceSeasons >= 7);
        public static bool PupilEligible(PlayerData p, DateTime date) => Active(p,date) && p.Age <= 25;
        public static MentorPair Mentoring(RosterData roster, PlayerData p) => roster.Culture?.Mentors.FirstOrDefault(m => m.Pupil == p);
        private static bool PairValid(RosterData roster, MentorPair pair, DateTime date) =>
            pair.Mentor != pair.Pupil && RosterManagement.Players(roster).Contains(pair.Mentor) &&
            RosterManagement.Players(roster).Contains(pair.Pupil) && MentorEligible(pair.Mentor,date) && PupilEligible(pair.Pupil,date) &&
            pair.Mentor.IsPitcher == pair.Pupil.IsPitcher;
        public static string MentorProblem(RosterData roster, PlayerData mentor, PlayerData pupil, DateTime date)
        {
            if (!PairValid(roster,new MentorPair { Mentor = mentor, Pupil = pupil },date)) return "같은 구단·투타 유형, 활동 중인 베테랑과 25세 이하 선수가 필요합니다.";
            var c = roster.Culture;
            if (c != null && c.Mentors.Any(m => m.Pupil == pupil)) return "이미 멘토가 지정되어 있습니다.";
            if (c != null && c.Mentors.Count(m => m.Mentor == mentor) >= 2) return "멘토 한 명당 최대 2명까지 담당할 수 있습니다.";
            return null;
        }
        public static string AssignMentor(RosterData roster, PlayerData mentor, PlayerData pupil, DateTime date)
        {
            string error = MentorProblem(roster,mentor,pupil,date); if (error != null) return error;
            Ensure(roster).Mentors.Add(new MentorPair { Mentor = mentor, Pupil = pupil, Assigned = date.Date });
            Link(roster,mentor,pupil,date);
            return null;
        }
        public static bool RemoveMentor(RosterData roster, PlayerData pupil) =>
            roster.Culture != null && roster.Culture.Mentors.RemoveAll(m => m.Pupil == pupil) > 0;
        public static int AutoMentors(RosterData roster, DateTime date)
        {
            int count = 0;
            var players = RosterManagement.Players(roster).ToList();
            foreach (var pupil in players.Where(p => PupilEligible(p,date)).OrderBy(p=>p.Age))
            {
                var mentor = players.Where(p => MentorProblem(roster,p,pupil,date) == null)
                    .OrderByDescending(p => CanLearnSkill(new MentorPair { Mentor = p, Pupil = pupil }))
                    .ThenByDescending(p => Leadership(p) + (Relation(roster,p,pupil)?.Affinity ?? NaturalAffinity(p,pupil)) * .25f).FirstOrDefault();
                if (mentor != null && AssignMentor(roster,mentor,pupil,date) == null) count++;
            }
            return count;
        }

        // Capture at progression boundaries. Snapshot removals before additions so simultaneous
        // trades between clubs never lose the previous club's identity or fan reaction.
        public static void Capture(GameSession s, DateTime date)
        {
            // The roster itself is not mutated by capture. Keep the original
            // member order while indexing membership once for both passes.
            var snapshots = s.League.Clubs.Select(club =>
            {
                var members = RosterManagement.Players(club.Roster).Where(p => Member(p,date)).Distinct().ToList();
                return (Club: club, Members: members, Set: new HashSet<PlayerData>(members));
            }).ToList();
            var pendingFA = FAMarket.IsOpen(date) && s.FreeAgents != null
                ? new HashSet<PlayerData>(s.FreeAgents.Candidates.Select(c => c.Player)) : new HashSet<PlayerData>();
            foreach (var snapshot in snapshots)
            {
                var club = snapshot.Club;
                var roster = club.Roster;
                var c = Ensure(roster);
                var departed = c.Members.Where(p => !snapshot.Set.Contains(p)).ToList();
                foreach (var p in departed)
                {
                    // Free-agency declaration is not yet a departure. The FA
                    // contract/market deadline settles the actual fan reaction.
                    if (pendingFA.Contains(p)) continue;
                    int level = FranchiseLevel(p,date);
                    if (level > 0 && !p.Retired)
                    {
                        s.Business?.FranchiseDeparture(club.Id,date,level);
                        Record(s,date,club.Id,p,"프랜차이즈 스타 이탈",p.Name + " · 팬층 이탈 및 충성도 하락");
                    }
                    else if (level > 0)
                    {
                        s.Business?.RecordFranchiseHonor(club.Id,date,p.Name + " 프랜차이즈 은퇴",level == 2 ? 2f : 1f);
                        Record(s,date,club.Id,p,"프랜차이즈 은퇴",p.Name + " · 팬들의 감사");
                    }
                    if (p.ClubIdentity != null && p.ClubIdentity.ClubId == club.Id) p.ClubIdentity.ClubId = -1;
                }
            }
            foreach (var snapshot in snapshots)
            {
                var club = snapshot.Club;
                var roster = club.Roster; var c = Ensure(roster);
                var members = snapshot.Members;
                var prior = new HashSet<PlayerData>(c.Members);
                var added = members.Where(p => !prior.Contains(p)).ToList();
                foreach (var p in members)
                {
                    if (p.ClubIdentity == null)
                    {
                        var join = FirstKnownJoin(s,club,p,date,out bool estimated);
                        p.ClubIdentity = new PlayerClubIdentity { ClubId = club.Id, Joined = join, EstimatedTenure = estimated };
                    }
                    else if (p.ClubIdentity.ClubId != club.Id)
                    {
                        p.ClubIdentity.ClubId = club.Id; p.ClubIdentity.Joined = date.Date; p.ClubIdentity.EstimatedTenure = false;
                    }
                }
                FinanceData.CaptureFranchiseRegistration(roster, club.Id, date);
                c.Relationships.RemoveAll(r => !snapshot.Set.Contains(r.A) || !snapshot.Set.Contains(r.B));
                c.Mentors.RemoveAll(m => !snapshot.Set.Contains(m.Mentor) || !snapshot.Set.Contains(m.Pupil) ||
                    m.Mentor == m.Pupil || !MentorEligible(m.Mentor,date) || !PupilEligible(m.Pupil,date) ||
                    m.Mentor.IsPitcher != m.Pupil.IsPitcher);
                SeedRelations(roster,members,added,date);
                c.Members.Clear(); c.Members.AddRange(members);
                if (!CaptainEligible(roster,c.Captain,date))
                {
                    var old = c.Captain;
                    c.Captain = roster.FirstTeam.Where(p => CaptainEligible(roster,p,date)).OrderByDescending(Leadership).FirstOrDefault();
                    c.CaptainSince = c.Captain == null ? default : date.Date;
                    if (c.Captain != null && c.Captain != old && c.LastMonth != 0) Record(s,date,club.Id,c.Captain,"주장 선임",c.Captain.Name + " · 라커룸 리더 선임");
                }
                if (club.Id != 0 && added.Count > 0) AutoMentors(roster,date);
            }
        }

        public static float Chemistry(RosterData roster, bool farm)
        {
            var c = roster.Culture; if (c == null) return 0f;
            var group = farm ? roster.SecondTeam : roster.FirstTeam;
            var pairs = c.Relationships.Where(r => group.Contains(r.A) && group.Contains(r.B) &&
                r.A.ContractYears > 0 && r.B.ContractYears > 0 && !MilitaryRules.IsServing(r.A) && !MilitaryRules.IsServing(r.B)).ToList();
            float relation = pairs.Count == 0 ? 0f : pairs.Average(r => (r.Affinity - 50f) * .07f + (r.Affinity < 30f ? -2f : 0f));
            float captain = !farm && c.Captain != null && group.Contains(c.Captain) && c.Captain.ContractYears > 0 && !MilitaryRules.IsServing(c.Captain) ?
                (Leadership(c.Captain) - 45f) * .10f + (ClubhouseData.Profile(c.Captain).Morale - 60f) * .035f : 0f;
            return Clip(relation + captain,-5f,7f);
        }
        public static float TrainingFactor(RosterData roster, PlayerData pupil, DateTime from, DateTime to, InjuryData injuries)
        {
            // Passive mentor trait: best active same-position veteran, even without an assigned pair.
            float passive = 0f;
            if (PupilEligible(pupil, from))
                foreach (var veteran in RosterManagement.Players(roster))
                {
                    if (veteran == pupil || !MentorEligible(veteran,from)) continue;
                    float bonus = PlayerSkillRules.MentorBonus(veteran,pupil);
                    if (bonus <= 0f) continue;
                    float available = injuries == null ? 1f : Clip(injuries.HealthyDays(veteran,from,to) / (float)Math.Max(1,(to-from).Days),0f,1f);
                    passive = Math.Max(passive, bonus * available);
                }
            var pair = Mentoring(roster,pupil);
            if (pair == null || !PairValid(roster,pair,from) || pair.Assigned >= to) return 1f + passive;
            float healthy = injuries == null ? 1f : Clip(injuries.HealthyDays(pair.Mentor,from,to) / (float)Math.Max(1,(to-from).Days),0f,1f);
            float overlap = Clip((float)(to - (pair.Assigned > from ? pair.Assigned : from)).TotalDays / Math.Max(1,(to-from).Days),0f,1f);
            float affinity = Relation(roster,pair.Mentor,pupil)?.Affinity ?? 50f;
            return 1f + passive + Clip(.05f + Leadership(pair.Mentor) * .0012f + (affinity - 50f) * .0012f,.03f,.18f) * healthy * overlap;
        }

        private static PlayerSpecialSkill Teachable(MentorPair m)
        {
            var p = m.Pupil;
            var options = p.IsPitcher ? new[] { PlayerSpecialSkill.LeftBatterKiller, PlayerSpecialSkill.Closer, PlayerSpecialSkill.RightBatterKiller, PlayerSpecialSkill.CommandMaster, PlayerSpecialSkill.GroundBallInducer, PlayerSpecialSkill.CrisisManager, PlayerSpecialSkill.StrikeoutMachine, PlayerSpecialSkill.InningsEater, PlayerSpecialSkill.BullpenHeart } :
                new[] { PlayerSpecialSkill.LeftPitcherKiller, PlayerSpecialSkill.Slugger, PlayerSpecialSkill.SprayHitter, PlayerSpecialSkill.LaserThrow, PlayerSpecialSkill.AceKiller, PlayerSpecialSkill.ChanceMaker, PlayerSpecialSkill.WalkMachine, PlayerSpecialSkill.PinchHitSpecialist, PlayerSpecialSkill.BaseStealer, PlayerSpecialSkill.IronWall, PlayerSpecialSkill.RightPitcherKiller, PlayerSpecialSkill.ContactHitter, PlayerSpecialSkill.Utility };
            var common = new[] { PlayerSpecialSkill.BigGamePlayer, PlayerSpecialSkill.LoneAce, PlayerSpecialSkill.GiantKiller,
                PlayerSpecialSkill.RivalrySpirit, PlayerSpecialSkill.Mentor };
            return options.Concat(common).FirstOrDefault(skill => PlayerSkillRules.Has(m.Mentor,skill) && PlayerSkillRules.CanLearn(p,skill));
        }
        public static PlayerSpecialSkill NextMentorSkill(MentorPair pair) => pair == null || pair.Mentor == null || pair.Pupil == null ?
            PlayerSpecialSkill.None : Teachable(pair);
        public static bool CanLearnSkill(MentorPair pair) => NextMentorSkill(pair) != PlayerSpecialSkill.None;
        // Completed pairs from older saves retained progress=6. Treat that as a completed
        // previous lesson rather than allowing the next trait to be learned instantly.
        public static float MentorProgress(MentorPair pair) => pair == null || pair.SkillProgress >= 6f && pair.Pupil?.ClubIdentity?.LearnedMentorSkill == true ? 0f : pair.SkillProgress;
        public static void Advance(GameSession s, DateTime from, DateTime to)
        {
            for (var date = new DateTime(from.Year,from.Month,1).AddMonths(1); date <= to; date = date.AddMonths(1))
            {
                int month = date.Year * 12 + date.Month;
                foreach (var club in s.League.Clubs)
                {
                    var roster = club.Roster; var c = Ensure(roster);
                    var facilitySupport=s.Facilities.SupportAt(date.AddMonths(-1),club.Id);
                    if (c.LastMonth >= month) continue;
                    c.LastMonth = month;
                    foreach (var r in c.Relationships)
                    {
                        if (!Active(r.A,date) || !Active(r.B,date)) continue;
                        bool sameGroup = roster.FirstTeam.Contains(r.A) == roster.FirstTeam.Contains(r.B);
                        var a = ClubhouseData.Profile(r.A); var b = ClubhouseData.Profile(r.B);
                        float tension = sameGroup && r.A.PrimaryPosition == r.B.PrimaryPosition ? (a.Unrest + b.Unrest) * .020f : 0f;
                        float delta = (NaturalAffinity(r.A,r.B) - r.Affinity) * .045f + (uint)PairHash(r.A,r.B,month) % 7 - 3f +
                            (sameGroup ? .45f : -.25f) + (a.Morale + b.Morale - 120f) * .012f - tension;
                        float before = r.Affinity;
                        r.Affinity = Clip(r.Affinity + delta,0f,100f);
                        if (before >= 25f && r.Affinity < 25f) Record(s,date,club.Id,r.A,"선수 간 갈등",r.A.Name + " · " + r.B.Name + " 관계 악화");
                        if (before < 80f && r.Affinity >= 80f) Record(s,date,club.Id,r.A,"선수 간 신뢰",r.A.Name + " · " + r.B.Name + " 친밀도 상승");
                    }
                    foreach (var p in c.Members.Where(p => Active(p,date)))
                    {
                        var peers = c.Relationships.Where(r => r.Other(p) != null && Active(r.Other(p),date)).ToList();
                        float impact = peers.Count == 0 ? 0f : peers.Average(r => Clip((r.Affinity - 50f) * .045f,-2f,1.5f));
                        if (c.Captain != null && CaptainEligible(roster,c.Captain,date) && roster.FirstTeam.Contains(p))
                            impact += Clip((Leadership(c.Captain)-50f)*.035f,-.4f,1.4f);
                        var mood = ClubhouseData.Profile(p);
                        mood.Morale = Clip(mood.Morale + impact,0f,100f);
                        if (peers.Any(r=>r.Affinity < 25f))
                        {
                            mood.Unrest = Clip(mood.Unrest + 1.5f,0f,100f);
                            if (string.IsNullOrEmpty(mood.Concern)) mood.Concern = "동료 관계 갈등";
                        }
                    }
                    foreach (var pair in c.Mentors.Where(m => PairValid(roster,m,date)).ToList())
                    {
                        if ((date - pair.Assigned).Days < 28) continue;
                        var start = date.AddMonths(-1);
                        if (s.Injuries != null && (s.Injuries.HealthyDays(pair.Mentor,start,date) < 14 || s.Injuries.HealthyDays(pair.Pupil,start,date) < 14))
                        { pair.LastReport = "부상·재활로 교류 제한"; continue; }
                        pair.Months++;
                        var relation = Link(roster,pair.Mentor,pair.Pupil,date);
                        relation.Affinity = Clip(relation.Affinity + 2.5f*(1f+facilitySupport.MentorSpeed),0f,100f);
                        var mood = ClubhouseData.Profile(pair.Pupil);
                        mood.Morale = Clip(mood.Morale + 1.2f,0f,100f);
                        pair.LastReport = "훈련 조언 및 적응 지원";
                        var skill = NextMentorSkill(pair);
                        pair.SkillProgress = MentorProgress(pair);
                        if (skill != PlayerSpecialSkill.None)
                        {
                            pair.SkillProgress = Math.Min(6f,pair.SkillProgress + (.35f + Leadership(pair.Mentor) * .004f + relation.Affinity * .002f)*(1f+facilitySupport.MentorSpeed));
                            if (pair.Months >= 6 && pair.SkillProgress >= 6f && PlayerSkillRules.TryLearn(pair.Pupil,skill,SpecialSkillGrade.C))
                            {
                                // Keep the historical flag for old saves/UI history; it no longer blocks further lessons.
                                if (pair.Pupil.ClubIdentity != null) pair.Pupil.ClubIdentity.LearnedMentorSkill = true;
                                pair.SkillProgress = 0f;
                                pair.LastReport = "특수능력 전수 완료: " + PlayerSkillRules.Name(skill) + " [C]";
                                Record(s,date,club.Id,pair.Pupil,SkillLearningEvents.MentorKind,pair.Mentor.Name + " → " + pair.Pupil.Name + " · " + pair.LastReport +
                                    " (" + PlayerSkillRules.Count(pair.Pupil) + "/" + PlayerSkillRules.MaxSkills + ")");
                            }
                        }
                        else pair.SkillProgress = 0f;
                    }
                    if (club.Id != 0) AutoMentors(roster,date);
                }
            }
        }

        public static float FranchiseMerchandise(RosterData roster, DateTime date)
        {
            if (roster == null) return 1f;
            int level = roster.FirstTeam.Where(p => Active(p,date)).Select(p => FranchiseLevel(p,date)).DefaultIfEmpty(0).Max();
            return 1f + .05f * level;
        }
    }

    // Stable, temporary form periods. No random stream is consumed by UI previews,
    // and form cannot be rerolled by save/load. Permanent ratings never change.
    public static class PlayerForm
    {
        private static float Clip(float x,float lo,float hi) => Math.Max(lo,Math.Min(hi,x));
        private static uint Mix(uint x)
        {
            unchecked { x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; return x ^ (x >> 16); }
        }
        private static float Unit(uint x) => (Mix(x) >> 8) / 16777216f;

        public static float Modifier(PlayerData p, DateTime date)
        {
            if (p == null || p.Retired) return 0f;
            uint key = Mix(unchecked((uint)GameRandom.StableHash((p.Name??"")+"|"+p.Nationality+"|"+p.BatSide+"|"+p.ThrowHand+"|"+p.Type+"|"+p.DraftEntrySeason)));
            int length = 18 + (int)(key % 15);
            long shifted = date.Date.Ticks / TimeSpan.TicksPerDay + key % 31;
            int phase = (int)(shifted % length);
            uint block = Mix(unchecked(key + (uint)(shifted / length) * 7919U));
            float roll = Unit(block);
            float consistency = Clip(p.Consistency, 0f, 100f);
            float slump = Clip(.13f + (65f - consistency) * .0022f + (p.Age <= 22 ? .025f : 0f), .055f, .26f);
            float hot = Clip(.14f + (65f - consistency) * .0007f, .09f, .20f);
            // Gradual transitions instead of switching every plate appearance.
            float envelope = Clip(Math.Min(phase + 1, length - phase) / 4f, .25f, 1f);
            float intensity = Unit(unchecked(block + 937U));
            if (roll < slump)
            {
                float stress = p.Psychology?.Unrest ?? 0f;
                float drag = 2.8f + intensity * 4.6f + Math.Max(0f,p.TrainingFatigue - 55f) * .037f + stress * .012f;
                drag *= Clip(1f + (65f - p.Professionalism) * .003f, .83f, 1.18f);
                return -Clip(drag, 2.5f, 9.5f) * envelope;
            }
            if (roll < slump + hot) return (1.8f + intensity * 3f) * envelope;
            return 0f;
        }

        public static string Label(float value) => value <= -6f ? "심한 슬럼프" :
            value <= -2.5f ? "슬럼프" : value >= 2f ? "타격·투구 감각 좋음" : "보통";
    }

    public sealed class ClubhouseData
    {
        public readonly List<ClubhouseEvent> History = new();
        public DateTime Cursor, LastMeeting;
        public int TalkMonth, TalksThisMonth;
        private const int MaxMonthlyTalks = 4;
        private static float Clip(float v, float min, float max) => Math.Max(min, Math.Min(max, v));

        public static PlayerPsychology Profile(PlayerData p)
        {
            if (p.Psychology != null) return p.Psychology;
            return p.Psychology = InitialProfile(p);
        }

        // UI state inspection must not modify the simulation or the save graph.
        public static PlayerPsychology ReadProfile(PlayerData p) => p.Psychology ?? InitialProfile(p);

        // Deterministic initialization can be evaluated without writing to player state.
        private static PlayerPsychology InitialProfile(PlayerData p)
        {
            var rng = new GameRandom(unchecked(GameRandom.StableHash(p.Name ?? "") + p.Age * 73 + p.Teamwork * 191));
            float professional = p.Professionalism + (float)rng.NextDouble() * 12f;
            float team = p.Teamwork + (float)rng.NextDouble() * 12f;
            float competitive = p.Clutch + (float)rng.NextDouble() * 12f;
            var trait = professional >= 84f && professional >= team ? PlayerPersonality.Professional :
                team >= 84f ? PlayerPersonality.TeamOriented :
                competitive >= 84f ? PlayerPersonality.Competitive :
                p.Adaptability <= 52 ? PlayerPersonality.Sensitive :
                p.Growth >= 70 && p.Age <= 30 ? PlayerPersonality.Ambitious : PlayerPersonality.Calm;
            return new PlayerPsychology { Personality = PlayerLifeEvents.ExpandPersonality(p,trait), Morale = 63f + (float)rng.NextDouble() * 5f,
                ManagerTrust = 60f + (float)rng.NextDouble() * 6f };
        }

        public static string PersonalityLabel(PlayerData p) => Profile(p).Personality switch
        {
            PlayerPersonality.Professional => "프로페셔널", PlayerPersonality.Competitive => "승부욕 강함",
            PlayerPersonality.TeamOriented => "팀 중심", PlayerPersonality.Ambitious => "성취 지향",
            PlayerPersonality.Sensitive => "예민함", PlayerPersonality.Loyal => "충성심 강함",
            PlayerPersonality.Diligent => "성실함", PlayerPersonality.Sociable => "사교적",
            PlayerPersonality.Impulsive => "다혈질", PlayerPersonality.Perfectionist => "완벽주의", _ => "차분함"
        };

        public static string RoleLabel(RoleExpectation role) => role switch
        {
            RoleExpectation.Core => "주전·핵심 기대", RoleExpectation.Contributor => "1군 기여 기대",
            RoleExpectation.Development => "육성·성장 기대", _ => "백업·뎁스 수용"
        };

        public static string MoraleLabel(float value) => value >= 78f ? "매우 좋음" : value >= 62f ? "좋음" :
            value >= 47f ? "보통" : value >= 32f ? "침체" : "매우 침체";
        public static string TrustLabel(float value) => value >= 78f ? "매우 신뢰" : value >= 60f ? "신뢰" :
            value >= 43f ? "보통" : value >= 28f ? "불신" : "관계 악화";
        public static string ConcernLabel(PlayerPsychology state) => state.TradeRequest ? "이적 요청" :
            state.Unrest >= 62f ? "심각 · " + (string.IsNullOrEmpty(state.Concern) ? "누적 불만" : state.Concern) :
            state.Unrest >= 35f ? (string.IsNullOrEmpty(state.Concern) ? "불만" : state.Concern) : "특이사항 없음";

        // Modest bounded effects; even a seriously unhappy star remains a strong player.
        public static float PerformanceModifier(PlayerData p) => PerformanceModifier(p, false);
        public static float PerformanceModifier(PlayerData p, bool readOnly)
        {
            var m = readOnly ? (p.Psychology ?? InitialProfile(p)) : Profile(p);
            return Clip((m.Morale - 63f) * .035f + (m.ManagerTrust - 62f) * .012f - m.Unrest * .009f, -2.4f, 1.7f);
        }
        public static float TrainingFactor(PlayerData p)
        {
            var m = Profile(p);
            return Clip(1f + (m.Morale - 63f) * .0018f + (m.ManagerTrust - 62f) * .0009f - m.Unrest * .0005f, .88f, 1.10f);
        }

        private static IEnumerable<PlayerData> Group(RosterData roster, bool farm)
            => (farm ? roster.SecondTeam : roster.FirstTeam).Where(p => !p.Retired && p.ContractYears > 0);
        public static List<PlayerData> Leaders(RosterData roster)
            => Group(roster, false).Where(p => p.Age >= 28)
                .OrderByDescending(p => p.Teamwork * .55f + p.Professionalism * .35f + p.Age * .8f).Take(2).ToList();
        public static float Cohesion(RosterData roster, bool farm = false)
        {
            var players = Group(roster, farm).ToList();
            if (players.Count == 0) return 60f;
            float result = players.Average(p =>
            {
                var m = Profile(p);
                return m.Morale * .49f + m.ManagerTrust * .28f + p.Teamwork * .23f - m.Unrest * .14f;
            });
            if (!farm) result += Leaders(roster).Count(p => Profile(p).Morale >= 67f) * 1.15f;
            return Clip(result + TeamCulture.Chemistry(roster, farm), 0f, 100f);
        }
        public static float CohesionModifier(RosterData roster, bool farm) => Clip((Cohesion(roster, farm) - 63f) * .023f, -.75f, .75f);

        private static string ManagerKey(GameSession s, LeagueClub team)
            => team.Id == 0 ? (s.Staff.GetByRole(StaffRole.Manager)?.Name ?? "감독 공석") : team.Rival.Name + " 감독";
        private static float Management(GameSession s, LeagueClub team)
        {
            if (team.Id != 0) return Clip(team.Rival.Negotiation + 2f, 45f, 90f);
            var manager = s.Staff.GetByRole(StaffRole.Manager);
            return manager == null ? 35f : manager.PlayerManagement * .73f + manager.Leadership * .27f;
        }

        private static RoleExpectation ChooseRole(PlayerData p, RosterData roster, bool first)
        {
            if (!first) return p.Age <= 25 ? RoleExpectation.Development : RoleExpectation.Depth;
            var similar = roster.FirstTeam.Where(q => q.IsPitcher == p.IsPitcher).Select(q => q.SalaryEok).OrderBy(x => x).ToList();
            float median = similar.Count == 0 ? 1f : similar[similar.Count / 2];
            return p.Age >= 25 && (p.SalaryEok >= median || p.IsForeignPlayer) ? RoleExpectation.Core :
                p.Age <= 21 ? RoleExpectation.Development : RoleExpectation.Contributor;
        }
        private void Record(DateTime date, int clubId, PlayerData player, string kind, string detail)
            => History.Add(new ClubhouseEvent { Date = date, ClubId = clubId, Player = player, Kind = kind, Detail = detail });

        // Sync only at real game boundaries (and after ownership changes), never while calculating scores.
        public void CaptureRosters(GameSession session, DateTime date)
        {
            TeamCulture.Capture(session, date);
            foreach (var team in session.League.Clubs)
            {
                string manager = ManagerKey(session, team);
                foreach (var p in RosterManagement.Players(team.Roster).Where(p => !p.Retired))
                {
                    var m = Profile(p);
                    ContractRules.EnsureAmbition(p);
                    bool first = team.Roster.FirstTeam.Contains(p);
                    if (m.ClubId != team.Id)
                    {
                        bool transferred = m.ClubId >= 0;
                        if (transferred)
                        {
                            m.Morale = Clip((m.Morale + 66f) * .5f + 3f, 0f, 100f);
                            m.ManagerTrust = 61f; m.Unrest = 0f; m.TradeRequest = false; m.Concern = "";
                            m.ClearPeriod();
                            m.LastFirstGames = m.LastFarmGames = m.LastFirstAppearances = m.LastFarmAppearances = m.LastFirstStarts = 0;
                            m.LastReport = "새 구단 적응 중";
                        }
                        m.ClubId = team.Id; m.ExpectationSeason = date.Year; m.ManagerKey = manager;
                        m.Role = ChooseRole(p, team.Roster, first); m.LastFirstTeam = first;
                    }
                    else
                    {
                        // Keep expectations through midseason demotions; reevaluate in the new season.
                        if (m.ExpectationSeason != date.Year)
                        {
                            m.ExpectationSeason = date.Year;
                            m.Role = ChooseRole(p, team.Roster, first);
                            m.LastFirstTeam = first;
                        }
                        if (m.ManagerKey != manager)
                        {
                            m.ManagerTrust = Clip((m.ManagerTrust + 61f) * .5f, 0f, 100f);
                            m.ManagerKey = manager;
                        }
                    }
                }
            }
        }

        public void Initialize(GameSession session, DateTime date)
        {
            Cursor = date.Date;
            CaptureRosters(session, date);
        }

        // Called once per real simulated game, before new match injuries are generated.
        public static void RecordGame(BallGame game, InjuryData injuries)
        {
            if (game.Forfeit) return;
            void Side(LeagueClub club, int runs, int allowed, List<BattingLine> batting, List<PitchingLine> pitching)
            {
                foreach (var p in RosterManagement.Players(club.Roster))
                {
                    if (p.Retired || p.ContractYears <= 0 || p.DraftEntrySeason > game.Date.Year) continue;
                    var m = Profile(p);
                    if (game.IsFutures)
                    {
                        if (club.Roster.SecondTeam.Contains(p) && !PlayerLifeEvents.IsSuspended(p,game.Date) && (injuries == null || !injuries.IsUnavailable(p, game.Date))) m.HealthyFarmGames++;
                    }
                    else
                    {
                        if (runs > allowed) m.Wins++; else if (runs < allowed) m.Losses++;
                        if (!PlayerLifeEvents.IsSuspended(p,game.Date) && (injuries == null || !injuries.IsUnavailable(p, game.Date))) m.HealthyFirstGames++;
                    }
                }
                foreach (var line in batting)
                {
                    var m = Profile(line.Player);
                    if (game.IsFutures) m.FarmAppearances++; else m.FirstAppearances++;
                    m.PA += line.PA; m.AB += line.AB; m.H += line.H; m.TB += line.TB; m.BB += line.BB; m.HBP += line.HBP; m.SF += line.SF;
                }
                foreach (var line in pitching)
                {
                    var m = Profile(line.Player);
                    if (game.IsFutures) m.FarmAppearances++; else { m.FirstAppearances++; m.FirstStarts += line.Starts; }
                    m.Outs += line.Outs; m.ER += line.ER;
                }
            }
            Side(game.Away, game.AwayRuns, game.HomeRuns, game.AwayBatters, game.AwayPitchers);
            Side(game.Home, game.HomeRuns, game.AwayRuns, game.HomeBatters, game.HomePitchers);
        }

        private static float Utilization(PlayerData p, PlayerPsychology m, bool first, out bool sample) =>
            AssessUsage(p,m,first,false,out sample);

        // Same role expectation and minimum healthy sample for both simulation
        // and player-thought presentation. The UI may inspect the last period.
        public static float AssessUsage(PlayerData p, PlayerPsychology m, bool first, bool lastPeriod, out bool sample)
        {
            sample = false;
            bool farm = m.Role == RoleExpectation.Development && !first;
            if (m.Role == RoleExpectation.Depth) return 0f;
            int firstGames=lastPeriod?m.LastFirstGames:m.HealthyFirstGames;
            int farmGames=lastPeriod?m.LastFarmGames:m.HealthyFarmGames;
            int firstAppearances=lastPeriod?m.LastFirstAppearances:m.FirstAppearances;
            int farmAppearances=lastPeriod?m.LastFarmAppearances:m.FarmAppearances;
            int firstStarts=lastPeriod?m.LastFirstStarts:m.FirstStarts;
            int games = farm ? farmGames : firstGames;
            if (games < 5) return 0f;
            sample = true;
            int appearances = farm ? farmAppearances : p.PrimaryPosition == "SP" && p.IsPitcher ? firstStarts : firstAppearances;
            float target = p.IsPitcher ? (p.PrimaryPosition == "SP" ? .15f : .22f) : .62f;
            if (m.Role == RoleExpectation.Contributor) target *= .57f;
            if (m.Role == RoleExpectation.Development) target *= .55f;
            // A young reserve receiving genuine first-team chances should not object to fewer farm games.
            if (farm) appearances += firstAppearances;
            return Clip((appearances / (float)games - target) / Math.Max(.05f, target), -1f, 1f);
        }

        public string Advance(GameSession session, DateTime from, DateTime to)
        {
            if (Cursor == default) Initialize(session, from);
            if (to <= Cursor) return "";
            var start = from > Cursor ? from : Cursor;
            float scale = Clip((float)(to.Date - start.Date).TotalDays / 30.4375f, 0f, 1.5f);
            Cursor = to.Date;
            if (scale == 0f) return "";
            int newConcerns = 0, newRequests = 0;
            foreach (var team in session.League.Clubs)
            {
                float management = Management(session, team);
                var facilitySupport=session.Facilities.SupportAt(start,team.Id);
                foreach (var p in RosterManagement.Players(team.Roster).Where(p => !p.Retired && p.ContractYears > 0 && p.DraftEntrySeason <= to.Year))
                {
                    var m = Profile(p);
                    bool first = team.Roster.FirstTeam.Contains(p);
                    bool injured = PlayerLifeEvents.IsSuspended(p,to) || session.Injuries != null && session.Injuries.IsUnavailable(p, to);
                    bool previousRequest = m.TradeRequest;
                    float oldUnrest = m.Unrest;
                    float sensitivity = m.Personality == PlayerPersonality.Sensitive || m.Personality == PlayerPersonality.Impulsive ? 1.22f :
                        m.Personality == PlayerPersonality.Perfectionist ? 1.10f : m.Personality == PlayerPersonality.Calm ? .78f : 1f;
                    float ambition = m.Personality == PlayerPersonality.Ambitious || m.Personality == PlayerPersonality.Perfectionist ? 1.28f :
                        m.Personality == PlayerPersonality.Professional || m.Personality == PlayerPersonality.Loyal || m.Personality == PlayerPersonality.Diligent ? .83f : 1f;

                    float role = Utilization(p, m, first, out bool sample);
                    float teamForm = m.Wins + m.Losses >= 5 ? (m.Wins - m.Losses) / (float)(m.Wins + m.Losses) : 0f;
                    float result = p.IsPitcher ? (m.Outs >= 12 ? Clip((4.35f - 27f * m.ER / m.Outs) / 2.5f, -1f, 1f) : 0f) :
                        (m.PA >= 18 && m.AB > 0 ? Clip(((m.H + m.BB + m.HBP) / (float)Math.Max(1, m.AB + m.BB + m.HBP + m.SF) +
                            m.TB / (float)m.AB - .70f) / .28f, -1f, 1f) : 0f);

                    float moraleDelta = (64f - m.Morale) * .075f + teamForm * (m.Personality == PlayerPersonality.Competitive ? 5.4f : 3.8f)
                        + result * 3.1f + (management - 60f) * .045f;
                    float trustDelta = (62f - m.ManagerTrust) * .035f + (management - 60f) * .075f;
                    float unrestDelta = -3.5f;
                    string reason = "";
                    if (sample)
                    {
                        moraleDelta += role * 5f * ambition;
                        trustDelta += role * 3.8f * ambition;
                        if (role < -.25f) { unrestDelta = (-role * 15f + 3.5f) * ambition; reason = m.Role == RoleExpectation.Development ? "육성 기회 부족" : "출전 역할 불만"; }
                        else if (role >= -.05f) unrestDelta = -9f;
                    }
                    if (first != m.LastFirstTeam && !injured && m.HealthyFirstGames >= 5)
                    {
                        moraleDelta += first ? 3f : -3f * ambition;
                        if (!first && m.Role == RoleExpectation.Core) { unrestDelta += 4f; reason = "1군 제외·출전 불만"; }
                    }
                    m.LastFirstTeam = first;
                    if (to.Month >= 2 && to.Month <= 3 && p.RenewalPendingSeason > 0)
                    {
                        unrestDelta += 4f;
                        if (string.IsNullOrEmpty(reason)) reason = "재계약 협의 지연";
                    }
                    if (injured) moraleDelta -= m.Personality == PlayerPersonality.Sensitive ? 2.0f : .8f;

                    m.Morale = Clip(m.Morale + moraleDelta * scale * sensitivity, 0f, 100f);
                    m.ManagerTrust = Clip(m.ManagerTrust + trustDelta * scale, 0f, 100f);
                    m.Unrest = Clip(m.Unrest + unrestDelta * scale * sensitivity-facilitySupport.UnrestRelief*scale, 0f, 100f);
                    m.Morale = Clip(m.Morale+facilitySupport.Morale*scale,0f,100f);
                    if (!string.IsNullOrEmpty(reason) && unrestDelta > 0) m.Concern = reason;
                    else if (m.Unrest < 35f) m.Concern = "";
                    if (m.Unrest >= 77f && m.ManagerTrust < 48f && m.Role != RoleExpectation.Development) m.TradeRequest = true;
                    if (m.Unrest < 38f && m.ManagerTrust >= 48f) m.TradeRequest = false;

                    // AI managers mediate severe disputes periodically; no roster manipulation.
                    if (team.Id != 0 && m.Unrest >= 62f && (m.LastConversation == default || (to - m.LastConversation).Days >= 30))
                    {
                        m.LastConversation = to;
                        m.Unrest = Clip(m.Unrest - 4f - management * .035f, 0f, 100f);
                        m.ManagerTrust = Clip(m.ManagerTrust + 2f + management * .025f, 0f, 100f);
                    }

                    if (m.Unrest >= 35f && oldUnrest < 35f)
                    {
                        Record(to, team.Id, p, "불만 발생", p.Name + " · " + m.Concern);
                        if (team.Id == 0) newConcerns++;
                    }
                    if (m.TradeRequest && !previousRequest)
                    {
                        Record(to, team.Id, p, "이적 요청", p.Name + " · 출전·관계 개선 요구 (자동 이적 없음)");
                        if (team.Id == 0) newRequests++;
                    }
                    if (previousRequest && !m.TradeRequest) Record(to, team.Id, p, "이적 요청 철회", p.Name + " · 관계 개선");
                    m.LastFirstGames = m.HealthyFirstGames; m.LastFarmGames = m.HealthyFarmGames;
                    m.LastFirstAppearances = m.FirstAppearances; m.LastFarmAppearances = m.FarmAppearances; m.LastFirstStarts = m.FirstStarts;
                    m.LastReport = injured ? "재활 중 · 출전 불만 산정 시 부상 결장 제외" :
                        sample && role < -.25f ? "기대 역할 대비 출전 부족" : sample && role >= -.05f ? "기대 역할 충족" :
                        m.HealthyFirstGames + m.HealthyFarmGames == 0 ? "비시즌 또는 경기 표본 없음" : "출전 표본 제한";
                    m.ClearPeriod();
                }
            }
            var own = RosterManagement.Players(session.Roster).Where(p => !p.Retired).ToList();
            int upset = own.Count(p => Profile(p).Unrest >= 35f);
            return "\n\n선수단 분위기: " + Cohesion(session.Roster).ToString("0") +
                " / 불만 " + upset + "명" + (newConcerns + newRequests > 0 ? " (신규 불만 " + newConcerns + "명 / 이적 요청 " + newRequests + "명)" : "");
        }

        private static int MonthKey(DateTime date) => date.Year * 12 + date.Month;
        public int TalksRemaining(DateTime date) => TalkMonth == MonthKey(date) ? Math.Max(0, MaxMonthlyTalks - TalksThisMonth) : MaxMonthlyTalks;
        public string TalkProblem(GameSession s, PlayerData p, DateTime date, ClubhouseTalk talk)
        {
            if (!s.RosterManagement.Owns(p) || p.Retired || p.DraftEntrySeason > date.Year || p.ContractYears <= 0) return "현재 우리 구단 활동 선수가 아닙니다.";
            var m = Profile(p);
            if (TalksRemaining(date) <= 0) return "이번 달 개별 면담 4회를 모두 사용했습니다.";
            if (m.LastConversation != default && (date - m.LastConversation).TotalDays < 30) return "동일 선수 면담은 30일마다 가능합니다.";
            if (talk == ClubhouseTalk.Mediate && s.Staff.GetByRole(StaffRole.Manager) == null) return "감독이 공석입니다.";
            return null;
        }

        public string Talk(GameSession session, PlayerData p, DateTime date, ClubhouseTalk talk, out string result)
        {
            result = "";
            string error = TalkProblem(session, p, date, talk);
            if (error != null) return error;
            CaptureRosters(session, date);
            var m = Profile(p);
            if (TalkMonth != MonthKey(date)) { TalkMonth = MonthKey(date); TalksThisMonth = 0; }
            TalksThisMonth++; m.LastConversation = date;
            float management = Management(session, session.League.Clubs[0]);
            float leader = session.Staff.GetByRole(StaffRole.GeneralManager)?.Leadership ?? 45f;
            float morale = 3f, trust = 0f, relief = 2f;
            string title;
            switch (talk)
            {
                case ClubhouseTalk.Encourage:
                    title = "격려"; morale = 3f + leader * .045f + (m.Personality == PlayerPersonality.Sensitive ? 2f : 0f); relief = 3f; break;
                case ClubhouseTalk.DiscussRole:
                    title = "역할 면담"; morale = 2f; trust = 1.5f + management * .035f;
                    relief = m.Concern.Contains("출전") || m.Concern.Contains("육성") ? 7f : 3f; break;
                case ClubhouseTalk.DevelopmentPlan:
                    title = "육성 계획 공유"; morale = p.Age <= 25 ? 7f : 3f; trust = 2f;
                    relief = m.Role == RoleExpectation.Development ? 7f : 2f; break;
                default:
                    title = "감독 중재"; morale = 2f; trust = 2f + management * .07f; relief = 5f + management * .04f; break;
            }
            m.Morale = Clip(m.Morale + morale, 0f, 100f);
            m.ManagerTrust = Clip(m.ManagerTrust + trust, 0f, 100f);
            m.Unrest = Clip(m.Unrest - relief, 0f, 100f);
            bool withdrew = m.TradeRequest && m.Unrest < 38f && m.ManagerTrust >= 48f;
            if (withdrew) m.TradeRequest = false;
            if (m.Unrest < 35f) m.Concern = "";
            result = p.Name + " 면담 완료 · 사기 " + MoraleLabel(m.Morale) + " / 감독 관계 " + TrustLabel(m.ManagerTrust) +
                "\n" + ConcernLabel(m) + (withdrew ? " · 이적 요청을 철회했습니다." : "") + "\n출전 및 엔트리 결정권은 감독에게 있습니다.";
            Record(date, 0, p, title, p.Name + " · " + MoraleLabel(m.Morale) + " / " + ConcernLabel(m));
            return null;
        }

        public string MeetingProblem(DateTime date) => LastMeeting != default && (date - LastMeeting).TotalDays < 45 ? "선수단 간담회는 45일마다 가능합니다." : null;
        public string TeamMeeting(GameSession session, DateTime date)
        {
            string problem = MeetingProblem(date); if (problem != null) return problem;
            CaptureRosters(session, date);
            float leadership = session.Staff.GetByRole(StaffRole.GeneralManager)?.Leadership ?? 45f;
            LastMeeting = date;
            foreach (var p in RosterManagement.Players(session.Roster).Where(p => !p.Retired && p.DraftEntrySeason <= date.Year && p.ContractYears > 0))
            {
                var m = Profile(p);
                m.Morale = Clip(m.Morale + 2.5f + leadership * .035f + (m.Personality == PlayerPersonality.TeamOriented || m.Personality == PlayerPersonality.Sociable ? 1.5f : 0f), 0f, 100f);
                m.Unrest = Clip(m.Unrest - 1.5f, 0f, 100f);
                if (m.Unrest < 35f) m.Concern = "";
            }
            Record(date, 0, null, "선수단 간담회", "구단주·프런트가 팀 공통 목표와 어려움을 공유했습니다.");
            return null;
        }
    }
}
