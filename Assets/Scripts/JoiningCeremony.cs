using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // A ceremony stores the original contract text and a copy of the entry-day uniform.
    public static class JoiningCeremony
    {
        public const string Prefix = "입단식 · ";
        public static bool IsCeremony(NewsArticle article) => article != null &&
            article.Category == NewsCategory.Event && article.OwnRelated &&
            (article.Headline ?? "").StartsWith(Prefix, StringComparison.Ordinal);

        public static string Money(float amount) => amount.ToString("0.00") + "억 원";
        public static string InheritedContract(PlayerData player) =>
            "기존 계약 승계\n" + (player.ContractYears > 0 ?
                "잔여 계약 " + player.ContractYears + "년 · 연봉 " + Money(player.SalaryEok) :
                "연봉 협상 대기 · 이전 연봉 " + Money(player.SalaryEok));

        public static NewsArticle Find(GameSession session, PlayerData player, DateTime date) =>
            session?.Newsroom?.Articles.LastOrDefault(a => IsCeremony(a) && a.Player == player && a.Date.Date == date.Date);

        public static List<NewsArticle> ForPlayers(GameSession session, IEnumerable<PlayerData> players, DateTime date) =>
            players.Select(p => Find(session, p, date)).Where(a => a != null).Distinct().ToList();

        public static NewsArticle Record(GameSession session, PlayerData player, DateTime date, string route, string terms, string greeting)
        {
            if (session == null || player == null || player.Retired ||
                (player.ContractYears <= 0 && player.RenewalPendingSeason <= 0) ||
                !RosterManagement.Players(session.Roster).Contains(player)) return null;
            var existing = Find(session, player, date);
            if (existing != null) return existing;
            string number = player.JerseyNumber > 0 ? "#" + player.JerseyNumber + " " : "";
            string body = session.ClubName + "  ·  " + date.ToString("yyyy.MM.dd") + "\n" +
                player.PrimaryPosition + "  ·  " + player.Age + "세" +
                (string.IsNullOrWhiteSpace(player.Nationality) ? "" : "  ·  " + player.Nationality) + "\n\n" +
                "영입 경로  |  " + route + "\n" + terms + "\n\n" +
                "선수의 첫인사\n“" + greeting + "”\n\n" +
                "당신의 모든 걸음에 우리가 함께하겠습니다. 함께 새로운 역사를 써 내려갑시다.";
            var article = session.Newsroom.Publish(date, NewsCategory.Event, Prefix + number + player.Name, body, 0, true, player: player);
            article.JoiningUniform = UniformCatalog.Capture(session, player);
            article.JoiningAppearance = AppearanceRules.Capture(player);
            return article;
        }
    }
}
