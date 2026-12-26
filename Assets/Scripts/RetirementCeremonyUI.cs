using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        // This is a read-only presentation of real records, not a new retirement or
        // jersey-number action. A group ceremony keeps the same song while paging.
        private void ShowRetirementCeremony(IReadOnlyList<RetirementRecord> records, Action onClose)
        {
            if (_session == null || records == null || records.Count == 0) return;
            var dialog = RosterDialog("RetirementCeremony", .13f, .09f);
            BeginRetirementMusic();
            int index = 0;
            var gold = new Color(.94f, .76f, .38f);
            void Label(string value, int size, Color color, float left, float bottom, float right, float top, bool bold = false)
            {
                RuntimeUI.Label(dialog.transform, value, size, color, TextAnchor.MiddleCenter,
                    bold ? FontStyle.Bold : FontStyle.Normal, new Vector2(left, bottom), new Vector2(right, top),
                    Vector2.zero, Vector2.zero);
            }
            void Render()
            {
                RemoveChildren(dialog.transform);
                var r = records[index];
                var p = r.Player;
                var league = _session.League;
                var totals = CareerData.Totals(league, p);
                var honors = _session.Career.JerseyHonors.Where(h => h.Player == p).ToList();
                var hall = _session.Career.Induction(p);
                var awards = league.Seasons.Where(s => s.Awards != null).SelectMany(s => s.Awards.Awards)
                    .Where(a => a.Winners.Any(w => w.Player == p)).ToList();
                int gloves = awards.Count(a => a.Category.StartsWith("골든글러브", StringComparison.Ordinal));
                int defense = awards.Count(a => a.Category.StartsWith("수비상", StringComparison.Ordinal));

                Label("은퇴식" + (records.Count > 1 ? "  ·  " + (index + 1) + " / " + records.Count : ""), 31, gold, .05f, .89f, .95f, .98f, true);
                var number = r.LastJerseyNumber > 0 ? "#" + r.LastJerseyNumber : "";
                var snapshot=r.LastAppearance;
                var finalUniform=r.LastUniform;
                bool hasUniform=finalUniform!=null&&finalUniform.IsValid();
                DrawPlayerPortrait(dialog.transform,snapshot!=null&&snapshot.IsValid()?snapshot.Face:AppearanceRules.Ensure(p),
                    r.Age,hasUniform?finalUniform.Design:null,hasUniform?finalUniform.JerseyNumber:0,.045f,.62f,.27f,.89f);
                Label(number, 54, gold, .28f, .73f, .43f, .89f, true);
                Label(p.Name, 59, _white, .43f, .72f, .95f, .89f, true);
                Label(CareerClub(r.LastClubId) + "  ·  " + p.PrimaryPosition + "  ·  " + r.Age + "세  ·  " + r.Date.ToString("yyyy.MM.dd"),
                    24, _muted, .28f, .63f, .95f, .72f);
                string seasons = totals.Played ? totals.FirstYear + "–" + totals.LastYear : "1군 기록 없음";
                AddMetricCard(dialog.transform, "통산 시즌", totals.Seasons + "시즌", seasons, .05f, .46f, .33f, .61f);
                AddMetricCard(dialog.transform, "통산 출장", totals.Games + "경기", p.IsPitcher ? totals.Pitching.IP + " IP" : totals.Batting.PA + " PA",
                    .36f, .46f, .64f, .61f);
                AddMetricCard(dialog.transform, p.IsPitcher ? "승리 / 세이브" : "안타 / 홈런",
                    p.IsPitcher ? totals.Pitching.W + " / " + totals.Pitching.Saves : totals.Batting.H + " / " + totals.Batting.HR,
                    p.IsPitcher ? "ERA " + (totals.Pitching.Outs > 0 ? totals.Pitching.ERA.ToString("0.00") : "-") :
                        "AVG " + (totals.Batting.AB > 0 ? totals.Batting.AVG.ToString("0.000") : "-"),
                    .67f, .46f, .95f, .61f);
                Label("MVP " + totals.MvpAwards + "회  ·  골든글러브 " + gloves + "회  ·  수비상 " + defense + "회",
                    23, gold, .05f, .36f, .95f, .45f, true);
                string achievements = string.Join(" / ", honors.Select(h => CareerClub(h.ClubId) + " #" + h.Number + " 영구결번"));
                if (hall != null) achievements += (achievements.Length > 0 ? " · " : "") + "명예의 전당 헌액";
                if (achievements.Length == 0) achievements = r.Reason ?? "선수 생활 종료";
                var succession=LegendSuccession.Data(_session.Career).Records.FirstOrDefault(x=>x.Legend==p);
                if(succession!=null) achievements += " · 후계자 " + succession.Successor.Name;
                Label(achievements, 22, _muted, .05f, .29f, .95f, .36f);
                Label("그라운드를 떠나도, 네가 남긴 기록은 사라지지 않아.", 30, _white, .05f, .19f, .95f, .28f, true);
                Label("Legends Never Fade", 20, gold, .05f, .13f, .95f, .19f);
                if (records.Count > 1)
                {
                    var prev = RuntimeUI.Button(dialog.transform, "이전 선수", _panel2, _white,
                        new Vector2(.05f, .035f), new Vector2(.22f, .12f), Vector2.zero, Vector2.zero, () => { index--; Render(); });
                    prev.interactable = index > 0;
                    var next = RuntimeUI.Button(dialog.transform, "다음 선수", _panel2, _white,
                        new Vector2(.235f, .035f), new Vector2(.405f, .12f), Vector2.zero, Vector2.zero, () => { index++; Render(); });
                    next.interactable = index + 1 < records.Count;
                }
                var replay = RuntimeUI.Button(dialog.transform, "음악 다시 듣기", _panel2, _white,
                    new Vector2(.43f, .035f), new Vector2(.68f, .12f), Vector2.zero, Vector2.zero, ReplayRetirementMusic);
                replay.interactable = _retirementMusicActive;
                RuntimeUI.Button(dialog.transform, "은퇴식 종료", _accent, _white,
                    new Vector2(.705f, .035f), new Vector2(.95f, .12f), Vector2.zero, Vector2.zero, onClose ?? (Action)CloseModal);
            }
            Render();
        }
    }
}
