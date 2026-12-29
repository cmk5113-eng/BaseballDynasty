using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private bool TryShowJoiningCeremony(IEnumerable<PlayerData> players, string saveReport)
        {
            var records = JoiningCeremony.ForPlayers(_session, players, _session.Calendar.CurrentDate);
            if (records.Count == 0) return false;
            ShowJoiningCeremony(records, CloseModal, saveReport);
            return true;
        }

        private void ShowJoiningCeremonyArchive(int page = 0)
        {
            const int pageSize = 20;
            var history = _session.Newsroom.Articles.Where(JoiningCeremony.IsCeremony)
                .OrderByDescending(a => a.Date).ThenByDescending(a => a.Id).ToList();
            int pages = Math.Max(1, (history.Count + pageSize - 1) / pageSize);
            page = Mathf.Clamp(page, 0, pages - 1);
            var rows = history.Skip(page * pageSize).Take(pageSize).ToList();
            var dialog = RosterDialog("JoiningCeremonyArchive", .12f, .075f);
            TradeLabel(dialog.transform, "입단식 기록", 34, _white, .035f, .90f, .965f, .98f, true);
            TradeLabel(dialog.transform, history.Count + "건 · 입단 당시 기록", 21, _muted, .035f, .83f, .965f, .90f);
            float[] bounds = { 0f, .23f, .84f, 1f };
            var content = CareerTable(dialog.transform, new[] { "입단식 날짜", "선수", "다시보기" }, bounds, rows.Count, .81f);
            var names = NewsNames(rows);
            for (int i = 0; i < rows.Count; i++)
            {
                var article = rows[i];
                var row = LeagueRow(content, i, false, () => ShowJoiningCeremony(new[] { article }, () => ShowJoiningCeremonyArchive(page)));
                LeagueColumns(row.transform, new[] { article.Date.ToString("yyyy.MM.dd"),
                    names.Format(article.Headline.Substring(JoiningCeremony.Prefix.Length),article), "보기" }, bounds);
            }
            if (rows.Count == 0)
                TradeLabel(content, "아직 기록된 입단식이 없습니다.", 23, _muted, .02f, .82f, .98f, .97f);
            var prev = RuntimeUI.Button(dialog.transform, "이전", _panel2, _white, new Vector2(.035f, .025f), new Vector2(.18f, .09f),
                Vector2.zero, Vector2.zero, () => ShowJoiningCeremonyArchive(page - 1));
            prev.interactable = page > 0;
            var next = RuntimeUI.Button(dialog.transform, "다음", _panel2, _white, new Vector2(.20f, .025f), new Vector2(.345f, .09f),
                Vector2.zero, Vector2.zero, () => ShowJoiningCeremonyArchive(page + 1));
            next.interactable = page + 1 < pages;
            TradeLabel(dialog.transform, (page + 1) + " / " + pages, 20, _muted, .37f, .025f, .65f, .09f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white, new Vector2(.75f, .025f), new Vector2(.965f, .09f),
                Vector2.zero, Vector2.zero, CloseModal);
        }

        // Replay uses the original news snapshot, not the player's current jersey or contract.
        private void ShowJoiningCeremony(IReadOnlyList<NewsArticle> records, Action onClose, string saveReport = "", int index = 0)
        {
            if (_session == null || records == null || records.Count == 0) return;
            index = Mathf.Clamp(index, 0, records.Count - 1);
            var article = records[index];
            article.Read = true;
            var dialog = RosterDialog("JoiningCeremony", .13f, .09f);
            var gold = new Color(.94f, .76f, .38f);
            RuntimeUI.Panel(dialog.transform, "WelcomeBanner", _session.ClubColor,
                new Vector2(.035f, .72f), new Vector2(.965f, .965f), Vector2.zero, Vector2.zero);
            void Label(string value, int size, Color color, float x0, float y0, float x1, float y1, bool bold = false)
            {
                RuntimeUI.Label(dialog.transform, value, size, color, TextAnchor.MiddleCenter,
                    bold ? FontStyle.Bold : FontStyle.Normal, new Vector2(x0, y0), new Vector2(x1, y1),
                    Vector2.zero, Vector2.zero);
            }
            Label("입단식" + (records.Count > 1 ? "  ·  " + (index + 1) + " / " + records.Count : ""),
                29, gold, .06f, .88f, .94f, .96f, true);
            var names = NewsNames(new[] { article });
            Label(names.Format(article.Headline.Substring(JoiningCeremony.Prefix.Length),article), 58, _white,
                .06f, .75f, .94f, .88f, true);

            var uniform = article.JoiningUniform;
            var appearance = article.JoiningAppearance;
            bool hasUniform = uniform != null && uniform.IsValid();
            bool hasFace = appearance != null && appearance.IsValid();
            if (hasFace)
                DrawPlayerPortrait(dialog.transform,appearance.Face,appearance.Age,hasUniform?uniform.Design:null,
                    hasUniform?uniform.JerseyNumber:0,.035f,hasUniform ? .42f:.235f,.41f,.705f);
            if (hasUniform)
            {
                DrawUniformJersey(dialog.transform, uniform.Design, true, uniform.PlayerName, uniform.JerseyNumber,
                    .035f,hasFace ? .205f:.245f,.41f,hasFace ? .42f:.705f);
                Label("입단 당시 홈 유니폼", 21, gold, .045f,.16f,.40f,hasFace ? .205f:.24f);
            }
            bool hasArt=hasUniform||hasFace;
            string body = (article.Body ?? "") + (saveReport ?? "");
            var content = RuntimeUI.ScrollArea(dialog.transform, "JoiningCeremonyDetails",
                new Vector2(hasArt ? .43f : .055f, .16f), new Vector2(.945f, .70f), Vector2.zero, Vector2.zero,
                Mathf.Max(420f, (body.Length / (hasArt ? 24f : 39f) + body.Count(c => c == '\n') + 2) * 33f));
            RuntimeUI.Label(content, names.Format(body,article), 25, _white, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(.025f, 0), new Vector2(.975f, 1), new Vector2(0, 10), new Vector2(0, -12));

            if (records.Count > 1)
            {
                var prev = RuntimeUI.Button(dialog.transform, "이전 선수", _panel2, _white,
                    new Vector2(.045f, .035f), new Vector2(.22f, .125f), Vector2.zero, Vector2.zero,
                    () => ShowJoiningCeremony(records, onClose, saveReport, index - 1));
                prev.interactable = index > 0;
                var next = RuntimeUI.Button(dialog.transform, "다음 선수", _panel2, _white,
                    new Vector2(.235f, .035f), new Vector2(.41f, .125f), Vector2.zero, Vector2.zero,
                    () => ShowJoiningCeremony(records, onClose, saveReport, index + 1));
                next.interactable = index + 1 < records.Count;
            }
            if (article.Player != null)
                RuntimeUI.Button(dialog.transform, "현재 선수 정보", _panel2, _white,
                    new Vector2(.43f, .035f), new Vector2(.70f, .125f), Vector2.zero, Vector2.zero,
                    () => ShowPlayerDetail(article.Player, () => ShowJoiningCeremony(records, onClose, saveReport, index)));
            RuntimeUI.Button(dialog.transform, "확인", _session.ClubColor, _white,
                new Vector2(.735f, .035f), new Vector2(.955f, .125f), Vector2.zero, Vector2.zero, onClose);
        }
    }
}
