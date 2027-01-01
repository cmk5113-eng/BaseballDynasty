using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    // Read-only presentation of an already simulated box score. No RNG, no
    // changes to the game, league, calendar, standings or player statistics.
    public sealed class MatchReplay
    {
        public BallGame Game { get; }
        public int TotalInnings { get; }
        public int ShownInnings { get; private set; }
        public bool Finished => ShownInnings >= TotalInnings;
        public MatchReplay(BallGame game)
        {
            if (game == null || !game.Played) throw new ArgumentException("완료된 경기만 중계할 수 있습니다.", nameof(game));
            Game = game;
            TotalInnings = game.Forfeit ? 0 : Math.Max(game.AwayInnings.Count, game.HomeInnings.Count);
            ShownInnings = Math.Min(3, TotalInnings);
        }
        public void Next() => ShownInnings = Math.Min(TotalInnings, ShownInnings + 3);
        public void Finish() => ShownInnings = TotalInnings;
        public int Score(bool home)
        {
            if (Finished) return home ? Game.HomeRuns : Game.AwayRuns;
            return (home ? Game.HomeInnings : Game.AwayInnings).Take(ShownInnings).Where(r => r >= 0).Sum();
        }
        public string Cell(bool home, int inning)
        {
            if (inning <= 0 || inning > ShownInnings) return "·";
            var line = home ? Game.HomeInnings : Game.AwayInnings;
            return inning > line.Count || line[inning - 1] < 0 ? "–" : line[inning - 1].ToString();
        }
    }

    public sealed partial class BaseballDynastyApp
    {
        private bool _progressBusy, _cancelQuick, _replayAuto, _normalReplayInProgress;
        private bool _autoRunning, _autoAtCheckpoint;
        private float _nextRevealAt;
        private const float ReplayInterval = .8f;

        private Button ProgressButton(Transform parent, string label, Color color, float x1, float y1, float x2, float y2, Action action, int size = 23)
        {
            var button = RuntimeUI.Button(parent, label, color, _white,
                new Vector2(x1, y1), new Vector2(x2, y2), Vector2.zero, Vector2.zero, action);
            button.GetComponentInChildren<Text>().fontSize = size;
            return button;
        }

        private void DrawAdvanceButtons(Transform parent)
        {
            if (DynastyEnding.IsComplete(_session))
            {
                ProgressButton(parent, "엔딩 다시보기", _session.ClubColor, .805f, .16f, .990f, .84f, () => ShowDynastyEnding(), 21);
                return;
            }
            void Mode(string label, Color color, float left, float right, Action action)
            {
                var button=ProgressButton(parent,label,color,left,.16f,right,.84f,action,19);
                var text=button.GetComponentInChildren<Text>();
                text.resizeTextForBestFit=true; text.resizeTextMinSize=12; text.resizeTextMaxSize=19;
            }
            Mode("일반진행",_session.ClubColor,.805f,.864f,AdvanceSchedule);
            Mode("빠른진행",_panel2,.869f,.928f,OpenQuickCalendar);
            Mode("자동진행",_panel2,.933f,.990f,OpenAutoProgress);
        }

        private void DrawAdvanceDate(Transform parent, float left, float right)
        {
            bool ended = DynastyEnding.IsComplete(_session);
            var b = ProgressButton(parent, FormatDate(_session.Calendar.CurrentDate) + (ended ? " · 종료" : " ▾"),
                _panel2, left + .006f, .16f, right - .006f, .84f, OpenQuickCalendar, 21);
            b.gameObject.name = "AdvanceCalendar";
            BindRecruitmentDateLabel(b.GetComponentInChildren<Text>(), true);
            b.interactable = !ended;
        }

        private bool CanAdvance()
        {
            if (_session == null || _progressBusy || IronmanBlocked || DynastyEnding.IsComplete(_session)) return false;
            if (!_session.Draft.InProgress) return true;
            ShowDraftMarket();
            ShowModal("드래프트 진행 중", "남은 지명을 마친 뒤 다음 일정으로 진행할 수 있습니다.", "확인");
            return false;
        }

        private List<BallGame> CompletedOwnGames(int firstSeasonIndex = 0) => _session.League.Seasons.Skip(firstSeasonIndex).SelectMany(DashboardGames)
            .Where(g => g.Played && !g.IsFutures).Distinct().OrderBy(g => g.Date).ToList();

        private void AdvanceSchedule()
        {
            if (!CanAdvance() || !FlushPendingRecruitmentSave()) return;
            _progressBusy = true;
            _normalReplayInProgress = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var timer = System.Diagnostics.Stopwatch.StartNew();
#endif
            // Only the active season (and any newly created season) can change in
            // this turn. Do not enumerate and sort decades of completed matches.
            int firstSeasonIndex = Math.Max(0, _session.League.Seasons.Count - 1);
            var before = new HashSet<BallGame>(CompletedOwnGames(firstSeasonIndex));
            SeasonTurnResult turn;
            try { turn = SeasonTurnRunner.Advance(_session, SeasonTurnRunner.NextGameTurnDate(_session)); }
            catch (Exception ex)
            {
                // The failed turn may have partially mutated the live graph.
                _normalProgressSave.Reset();
                _progressBusy = false;
                IronmanTurnFailed(ex);
                Debug.LogException(ex);
                ShowModal("진행 오류", "일정 처리 중 오류가 발생했습니다. 자동 저장하지 않았습니다. 기존 저장을 다시 불러오세요.\n" + ex.Message, "확인");
                return;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            long simulationMs = timer.ElapsedMilliseconds;
#endif
            bool important = turn.Milestone.Phase != SeasonPhase.GameTurn || turn.SettledMonths > 0 ||
                turn.CompletedFacilities.Count > 0 || turn.LeagueReport.AwardsPublished || turn.LeagueReport.Champion != null ||
                _session.Draft.InProgress || DynastyEnding.IsComplete(_session);
            var played = CompletedOwnGames(firstSeasonIndex).Where(g => !before.Contains(g)).ToList();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            long beforeSaveMs = timer.ElapsedMilliseconds;
#endif
            var saveClock = System.Diagnostics.Stopwatch.StartNew();
            string saveMessage = QueueNormalProgressAutoSave(important);
            saveClock.Stop();
            if(IronmanBlocked){_progressBusy=false;EnforceIronmanCheckpoint();return;}
            saveMessage += "\n\n" + turn.Timing.Describe(saveClock.ElapsedMilliseconds);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[NormalProgress] turn " + simulationMs + " ms; new matches " +
                (beforeSaveMs - simulationMs) + " ms; checkpoint " + (timer.ElapsedMilliseconds - beforeSaveMs) +
                " ms; pending=" + HasPendingNormalProgressSave + "; replay matches=" + played.Count);
#endif
            if (played.Count == 0)
            {
                _progressBusy = false;
                PresentTurn(turn, saveMessage);
                return;
            }
            // The result is settled before the read-only replay. Normal checkpoints
            // may be deferred, but an application pause/exit can safely save here.
            _normalReplayInProgress = true;
            ShowMatchReplayQueue(played, 0, () =>
            {
                _normalReplayInProgress = false;
                _progressBusy = false;
                PresentTurn(turn, saveMessage, important);
            });
        }

        private void ShowMatchReplayQueue(List<BallGame> games, int index, Action finish)
        {
            if (index >= games.Count) { finish(); return; }
            var replay = new MatchReplay(games[index]);
            _replayAuto = true;
            _nextRevealAt = Time.realtimeSinceStartup + ReplayInterval;
            Action next = () => ShowMatchReplayQueue(games, index + 1, finish);
            DrawMatchReplay(replay, next);
            if (!replay.Finished) StartCoroutine(RevealMatch(replay, next));
        }

        private IEnumerator RevealMatch(MatchReplay replay, Action next)
        {
            while (!replay.Finished)
            {
                yield return null;
                if (!_progressBusy || replay.Finished) yield break;
                if (_replayAuto && Time.realtimeSinceStartup >= _nextRevealAt)
                {
                    replay.Next();
                    _nextRevealAt = Time.realtimeSinceStartup + ReplayInterval;
                    DrawMatchReplay(replay, next);
                }
            }
        }

        private void DrawMatchReplay(MatchReplay replay, Action next)
        {
            var game = replay.Game;
            CloseModal();
            var overlay = _modalLayer.GetComponent<Image>();
            overlay.raycastTarget = true;
            overlay.color = _bg; // the underlying completed result is not visible
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "MatchReplay", _panel,
                new Vector2(.12f, .10f), new Vector2(.88f, .90f), Vector2.zero, Vector2.zero);
            var root = dialog.transform;
            TradeLabel(root, FormatDate(game.Date) + "  ·  " + (game.PostseasonStage == -1 ? "정규시즌" : "포스트시즌") +
                (game.Environment==null?"":"  ·  "+game.Environment.WeatherShort+"  /  PF "+(game.Environment.EffectiveRuns*100f).ToString("0")),
                25, _muted, .045f, .91f, .95f, .98f);
            string status = game.Forfeit ? "몰수경기 종료" : replay.Finished ? "경기 종료" : "LIVE  ·  " + replay.ShownInnings + "이닝 종료";
            TradeLabel(root, status, 32, replay.Finished ? _white : _green, .045f, .83f, .95f, .91f, true);

            var board = RuntimeUI.Panel(root, "ReplayScore", _panel2, new Vector2(.045f, .56f), new Vector2(.955f, .81f), Vector2.zero, Vector2.zero);
            var awayCrest = ClubEmblems.ForClub(game.Away, _session.ClubName);
            var homeCrest = ClubEmblems.ForClub(game.Home, _session.ClubName);
            if (awayCrest != null) ClubEmblems.Add(board.transform, awayCrest, .025f, .39f, .125f, .94f);
            if (homeCrest != null) ClubEmblems.Add(board.transform, homeCrest, .875f, .39f, .975f, .94f);
            var awayLabel = RuntimeUI.Label(board.transform, LeagueName(game.Away) + "\n원정", 31, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(awayCrest == null ? .02f : .125f, .38f), new Vector2(.31f, .95f), Vector2.zero, Vector2.zero);
            awayLabel.resizeTextForBestFit = true; awayLabel.resizeTextMinSize = 17; awayLabel.resizeTextMaxSize = 31;
            RuntimeUI.Label(board.transform,"선발  "+MatchStarterLabel(game,false),23,_green,TextAnchor.MiddleCenter,FontStyle.Bold,
                new Vector2(.02f,.05f),new Vector2(.31f,.36f),Vector2.zero,Vector2.zero);
            RuntimeUI.Label(board.transform, replay.Score(false) + "  :  " + replay.Score(true), 60, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(.31f, .05f), new Vector2(.69f, .95f), Vector2.zero, Vector2.zero);
            var homeLabel = RuntimeUI.Label(board.transform, LeagueName(game.Home) + "\n홈", 31, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(.69f, .38f), new Vector2(homeCrest == null ? .98f : .875f, .95f), Vector2.zero, Vector2.zero);
            homeLabel.resizeTextForBestFit = true; homeLabel.resizeTextMinSize = 17; homeLabel.resizeTextMaxSize = 31;
            RuntimeUI.Label(board.transform,"선발  "+MatchStarterLabel(game,true),23,_green,TextAnchor.MiddleCenter,FontStyle.Bold,
                new Vector2(.69f,.05f),new Vector2(.98f,.36f),Vector2.zero,Vector2.zero);

            if (!game.Forfeit && replay.TotalInnings > 0)
            {
                // Show a fixed nine-column board, moving to the next page for
                // extra innings. A dot is unrevealed; "–" means no half-inning.
                var line = RuntimeUI.Panel(root, "ReplayInnings", _bg, new Vector2(.045f, .35f), new Vector2(.955f, .53f), Vector2.zero, Vector2.zero);
                int start = Math.Max(0, (Math.Max(1, replay.ShownInnings) - 1) / 9 * 9);
                void Cell(string value, int row, float x1, float x2, Color color, bool bold = false) =>
                    RuntimeUI.Label(line.transform, value, 24, color, TextAnchor.MiddleCenter, bold ? FontStyle.Bold : FontStyle.Normal,
                        new Vector2(x1, (2 - row) / 3f), new Vector2(x2, (3 - row) / 3f), Vector2.zero, Vector2.zero);
                Cell("팀", 0, .01f, .18f, _muted);
                Cell("원정", 1, .01f, .18f, _white, true);
                Cell("홈", 2, .01f, .18f, _white, true);
                for (int n = 0; n < 9; n++)
                {
                    int inning = start + n + 1;
                    float x = .18f + n * .09f;
                    Color color = inning <= replay.ShownInnings ? _white : _muted;
                    Cell(inning.ToString(), 0, x, x + .09f, _muted);
                    Cell(replay.Cell(false, inning), 1, x, x + .09f, color);
                    Cell(replay.Cell(true, inning), 2, x, x + .09f, color);
                }
            }

            if (replay.Finished)
            {
                string result = game.ResultFor(0) > 0 ? "승리" : game.ResultFor(0) < 0 ? "패배" : "무승부";
                var honor = PlayerHonors.Match(game);
                if (honor != null && honor.ClubId != 0) honor = null;
                TradeLabel(root, _session.ClubName + "  " + result + (honor == null ? "" : "   ·   ★ 수훈선수 " + honor.Player.Name),
                    29, game.ResultFor(0) > 0 ? _green : _white, .045f, .24f, .955f, .32f, true);
                string summary = honor?.Record ?? "";
                if (game.Injuries.Count > 0)
                    summary += (summary.Length == 0 ? "" : "  ·  ") + "부상 " + game.Injuries.Count + "건";
                if (summary.Length > 0) TradeLabel(root, summary, 23, _muted, .045f, .17f, .955f, .24f);
                TradeLabel(root, "상세 기록과 인터뷰는 홈의 최근 경기에서 확인할 수 있습니다.", 20, _muted, .045f, .045f, .65f, .135f);
                ProgressButton(root, "계속", _session.ClubColor, .69f, .045f, .955f, .135f, next);
                return;
            }

            string moment = replay.Score(false) == replay.Score(true) ? "동점" :
                LeagueName(replay.Score(false) > replay.Score(true) ? game.Away : game.Home) + " 리드";
            TradeLabel(root, replay.ShownInnings + "회까지  ·  " + moment, 29, _white, .045f, .235f, .955f, .325f, true);
            int first = Math.Max(0, replay.ShownInnings - 3);
            int awayBlock = game.AwayInnings.Skip(first).Take(3).Where(v => v >= 0).Sum();
            int homeBlock = game.HomeInnings.Skip(first).Take(3).Where(v => v >= 0).Sum();
            TradeLabel(root, (first + 1) + "–" + replay.ShownInnings + "회 득점  ·  원정 " + awayBlock + " / 홈 " + homeBlock,
                22, _muted, .045f, .165f, .955f, .235f);
            ProgressButton(root, _replayAuto ? "일시정지" : "자동 재생", _panel2, .045f, .045f, .30f, .135f, () =>
            {
                _replayAuto = !_replayAuto;
                _nextRevealAt = Time.realtimeSinceStartup + ReplayInterval;
                DrawMatchReplay(replay, next);
            });
            ProgressButton(root, "다음 3이닝", _session.ClubColor, .335f, .045f, .655f, .135f, () =>
            {
                replay.Next();
                _nextRevealAt = Time.realtimeSinceStartup + ReplayInterval;
                DrawMatchReplay(replay, next);
            });
            ProgressButton(root, "결과 바로 보기", _panel2, .69f, .045f, .955f, .135f, () =>
            {
                replay.Finish();
                DrawMatchReplay(replay, next);
            });
        }

        private void OpenAutoProgress()
        {
            if (_session==null || _progressBusy || IronmanBlocked || DynastyEnding.IsComplete(_session)) return;
            ShowConfirmModal("완전 자동 진행",
                "AI가 지명·계약·재계약·영입·트레이드·일반 구단 운영을 결정합니다. 직접 중단하거나 "+DynastyEnding.SeasonCount(_session)+"년 엔딩까지 진행하며, "+(_session.IsIronman?"완료 턴마다":"월마다")+" 자동 저장합니다.",
                "시작", () =>
                {
                    if (_session==null || _progressBusy || IronmanBlocked || DynastyEnding.IsComplete(_session)) return;
                    // Save the current state before delegating irreversible in-game decisions.
                    if (!TrySaveCurrent(0,out string error))
                    {
                        ShowModal("자동 저장 실패",error+"\n자동 진행은 시작하지 않았습니다.","확인");
                        return;
                    }
                    _progressBusy=true; _autoRunning=true; _autoAtCheckpoint=false; _cancelQuick=false;
                    StartCoroutine(AutoAdvance());
                });
        }

        private IEnumerator AutoAdvance()
        {
            var session=_session;
            var start=session.Calendar.CurrentDate;
            var target=DynastyEnding.EndDateFor(_session);
            var owner=new OwnerAutoManagement();
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget=true;
            _modalLayer.GetComponent<Image>().color=_bg;
            var dialog=RuntimeUI.Panel(_modalLayer.transform,"AutoProgress",_panel,
                new Vector2(.25f,.22f),new Vector2(.75f,.78f),Vector2.zero,Vector2.zero);
            var root=dialog.transform;
            TradeLabel(root,"완전 자동 진행 중",35,_white,.06f,.80f,.94f,.96f,true);
            var progress=RuntimeUI.Label(root,"",26,_white,TextAnchor.MiddleCenter,FontStyle.Normal,
                new Vector2(.06f,.35f),new Vector2(.94f,.79f),Vector2.zero,Vector2.zero);
            TradeLabel(root,"드래프트·계약·뉴스 대응 자동 처리 / "+(session.IsIronman?"턴별":"월간")+" 자동 저장",19,_muted,.06f,.25f,.94f,.34f);
            var stop=ProgressButton(root,"자동진행 중지",_session.ClubColor,.38f,.06f,.94f,.22f,()=>_cancelQuick=true);
            int wins=0,losses=0,ties=0,months=0,turns=0;
            DateTime saved=start;
            Exception error=null;
            string saveError=null;
            void UpdateProgress()
            {
                progress.text=FormatDate(session.Calendar.CurrentDate)+"  /  "+FormatDate(target)+
                    "\n"+(session.Calendar.CurrentDate-start).Days+"일 진행 · "+turns+"턴"+
                    "\n1군 "+(wins+losses+ties)+"경기  "+wins+"승 "+losses+"패 "+ties+"무"+
                    "\n보유 현금 "+FormatMoney(session.Finance.CashEok)+" · 최근 저장 "+saved.ToString("yyyy.MM.dd");
            }
            UpdateProgress();
            // Nothing is in flight at a yielded boundary. A pause/quit can
            // checkpoint safely and requests cancellation before the next turn.
            _autoAtCheckpoint=true;
            yield return null;
            if (!_cancelQuick)
            {
                _autoAtCheckpoint=false;
                try
                {
                    owner.Tick(session);
                    _normalProgressSave.Queue(session,session.Calendar.CurrentDate,false);
                    if(session.IsIronman&&!TrySaveCurrent(0,out saveError))saveError=saveError??"철인 자동 저장 실패";
                }
                catch(Exception ex) { error=ex; IronmanTurnFailed(ex); Debug.LogException(ex); }
            }
            var frameBudget=System.Diagnostics.Stopwatch.StartNew();
            while(error==null && saveError==null && !_cancelQuick && ReferenceEquals(session,_session) &&
                !DynastyEnding.IsComplete(session))
            {
                _autoAtCheckpoint=false;
                var previous=session.Calendar.CurrentDate;
                try
                {
                    var turn=owner.AdvanceOne(session);
                    if(session.Calendar.CurrentDate<=previous)
                        throw new InvalidOperationException("자동 진행 중 날짜가 이동하지 않았습니다.");
                    turns++;
                    var report=turn.LeagueReport;
                    wins+=report.Wins+report.PostseasonWins;
                    losses+=report.Losses+report.PostseasonLosses;
                    ties+=report.Ties+report.PostseasonTies;
                    months+=turn.SettledMonths;
                    _normalProgressSave.Queue(session,session.Calendar.CurrentDate,false);
                    var date=session.Calendar.CurrentDate;
                    if(session.IsIronman||date.Year!=saved.Year || date.Month!=saved.Month)
                    {
                        if(TrySaveCurrent(0,out string issue)) saved=date;
                        else saveError=issue??"자동 저장 실패";
                    }
                }
                catch(Exception ex) { error=ex; IronmanTurnFailed(ex); Debug.LogException(ex); break; }
                if(frameBudget.ElapsedMilliseconds>=12 && saveError==null)
                {
                    UpdateProgress();
                    _autoAtCheckpoint=true;
                    yield return null;
                    frameBudget.Restart();
                }
            }
            _autoAtCheckpoint=false; _autoRunning=false; _progressBusy=false;
            stop.interactable=false;
            if(IronmanBlocked){EnforceIronmanCheckpoint();yield break;}
            if(error!=null)
            {
                // Do not checkpoint a possibly partially mutated turn.
                _normalProgressSave.Reset();
                ShowModal("자동진행 오류","처리 중 오류가 발생했습니다. 마지막 정상 저장을 다시 불러오세요.\n"+error.Message,"확인");
                yield break;
            }
            string saveMessage="";
            if(saveError!=null) saveMessage="\n\n자동 저장 실패: "+saveError+"\n수동 저장을 다시 시도하세요.";
            else if(HasPendingAutoSave) saveMessage=AutoSaveReport();
            else saveMessage="\n\n자동 저장 완료";
            if(DynastyEnding.IsComplete(session)) { ShowDynastyEnding(saveMessage); yield break; }
            ShowHome();
            ShowModal("완전 자동 진행 결과",(saveError==null?"자동 진행을 중지했습니다.":"저장 오류로 자동 진행을 중지했습니다.")+
                "\n\n"+FormatDate(start)+" → "+FormatDate(session.Calendar.CurrentDate)+
                "\n1군 "+(wins+losses+ties)+"경기  "+wins+"승 "+losses+"패 "+ties+"무"+
                "\n월간 정산 "+months+"개월 / 진행 "+turns+"턴"+saveMessage,"확인");
        }

        private void OpenQuickCalendar()
        {
            if (!CanAdvance()) return;
            var selected = _session.Calendar.CurrentDate.AddDays(1);
            DrawQuickCalendar(new DateTime(selected.Year, selected.Month, 1), selected);
        }

        private void DrawQuickCalendar(DateTime month, DateTime selected)
        {
            var today = _session.Calendar.CurrentDate;
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0, 0, 0, .78f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "QuickCalendar", _panel,
                new Vector2(.23f, .06f), new Vector2(.77f, .94f), Vector2.zero, Vector2.zero);
            var root = dialog.transform;
            TradeLabel(root, "빠른진행 · 도착 날짜 선택", 32, _white, .05f, .90f, .95f, .98f, true);
            ProgressButton(root, "◀", _panel2, .05f, .80f, .18f, .89f,
                () => DrawQuickCalendar(month.AddMonths(-1), selected)).interactable = month > new DateTime(today.Year, today.Month, 1);
            RuntimeUI.Label(root, month.ToString("yyyy년 M월"), 32, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(.19f, .80f), new Vector2(.81f, .89f), Vector2.zero, Vector2.zero);
            ProgressButton(root, "▶", _panel2, .82f, .80f, .95f, .89f,
                () => DrawQuickCalendar(month.AddMonths(1), selected)).interactable = month < new DateTime(DynastyEnding.EndDateFor(_session).Year, DynastyEnding.EndDateFor(_session).Month, 1);
            string[] weekdays = { "일", "월", "화", "수", "목", "금", "토" };
            const float width = .90f / 7f;
            for (int col = 0; col < 7; col++)
                RuntimeUI.Label(root, weekdays[col], 21, _muted, TextAnchor.MiddleCenter, FontStyle.Bold,
                    new Vector2(.05f + col * width, .747f), new Vector2(.05f + (col + 1) * width, .794f), Vector2.zero, Vector2.zero);
            var own = new HashSet<DateTime>(_session.League.Seasons.Where(s => s.Year == month.Year).SelectMany(DashboardGames)
                .Where(g => !g.Played && g.Date.Month == month.Month).Select(g => g.Date.Date));
            var events = _session.Calendar.GetSchedule(month.Year).Where(m => m.Date.Month == month.Month).ToDictionary(m => m.Date.Date);
            int offset = (int)month.DayOfWeek;
            for (int day = 1; day <= DateTime.DaysInMonth(month.Year, month.Month); day++)
            {
                DateTime date = month.AddDays(day - 1);
                int slot = offset + day - 1, col = slot % 7, row = slot / 7;
                float x = .05f + col * width, top = .74f - row * .082f;
                string mark = date == today ? "오늘" : date == DynastyEnding.EndDateFor(_session) ? "엔딩" : events.ContainsKey(date) ? "일정" : own.Contains(date) ? "경기" : "";
                bool enabled = date > today && date <= DynastyEnding.EndDateFor(_session);
                var b = ProgressButton(root, day + (mark == "" ? "" : "\n" + mark),
                    date == selected ? _session.ClubColor : _panel2, x + .003f, top - .076f, x + width - .003f, top,
                    () => DrawQuickCalendar(month, date), 21);
                b.interactable = enabled;
            }
            TradeLabel(root, "현재 " + today.ToString("yyyy.MM.dd") + "  →  도착 " + selected.ToString("yyyy.MM.dd"),
                25, _white, .05f, .185f, .95f, .235f, true);
            TradeLabel(root, "선택한 날의 경기 시작 전까지 진행합니다. 드래프트에서는 자동 중단됩니다.",
                21, _muted, .05f, .11f, .95f, .185f);
            ProgressButton(root, "취소", _panel2, .05f, .025f, .35f, .10f, CloseModal);
            ProgressButton(root, "선택 날짜까지 진행", _session.ClubColor, .51f, .025f, .95f, .10f, () =>
            {
                if (!CanAdvance() || selected <= _session.Calendar.CurrentDate || !FlushPendingRecruitmentSave()) return;
                _progressBusy = true; _cancelQuick = false;
                StartCoroutine(QuickAdvance(selected));
            }).interactable = selected > today;
        }

        private IEnumerator QuickAdvance(DateTime target)
        {
            target = DynastyEnding.ClampTarget(_session,target);
            var start = _session.Calendar.CurrentDate;
            int firstSeasonIndex = Math.Max(0, _session.League.Seasons.Count - 1);
            var before = new HashSet<BallGame>(CompletedOwnGames(firstSeasonIndex));
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = _bg;
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "QuickProgress", _panel,
                new Vector2(.27f, .26f), new Vector2(.73f, .74f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, "빠른진행 중", 35, _white, .07f, .74f, .93f, .94f, true);
            var progress = RuntimeUI.Label(dialog.transform, "", 27, _white, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(.07f, .44f), new Vector2(.93f, .73f), Vector2.zero, Vector2.zero);
            var track = RuntimeUI.Panel(dialog.transform, "QuickTrack", _panel2,
                new Vector2(.07f, .33f), new Vector2(.93f, .41f), Vector2.zero, Vector2.zero);
            var fill = RuntimeUI.Panel(track.transform, "QuickFill", _green, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            var stop = ProgressButton(dialog.transform, "여기서 중단", _panel2, .56f, .08f, .93f, .24f, () => _cancelQuick = true);
            int months = 0;
            var timing = new ProgressTiming();
            Exception error = null;
            string ironmanSaveError=null;
            void UpdateProgress()
            {
                var date = _session.Calendar.CurrentDate;
                progress.text = date.ToString("yyyy.MM.dd") + "  →  " + target.ToString("yyyy.MM.dd") +
                    "\n" + (date - start).Days + " / " + (target - start).Days + "일";
                RuntimeUI.Rect(fill).anchorMax = new Vector2(Mathf.Clamp01((date - start).Days / (float)Math.Max(1, (target - start).Days)), 1);
            }
            UpdateProgress();
            // A quick turn still uses the exact normal game/event boundary.
            // Batch cheap turns within a small frame budget instead of always
            // waiting one rendered frame per simulated date.
            yield return null;
            var frameBudget = System.Diagnostics.Stopwatch.StartNew();
            while (!_cancelQuick && !_session.Draft.InProgress && !DynastyEnding.IsComplete(_session) && _session.Calendar.CurrentDate < target)
            {
                try
                {
                    var turn = SeasonTurnRunner.Advance(_session, SeasonTurnRunner.NextQuickStep(_session, target));
                    months += turn.SettledMonths;
                    timing.Add(turn.Timing);
                    if(_session.IsIronman&&!TrySaveCurrent(0,out ironmanSaveError))break;
                }
                catch (Exception ex) { error = ex; IronmanTurnFailed(ex); Debug.LogException(ex); break; }
                if (frameBudget.ElapsedMilliseconds >= 12)
                {
                    UpdateProgress();
                    yield return null;
                    frameBudget.Restart();
                }
            }
            UpdateProgress();
            _progressBusy = false;
            stop.interactable = false;
            if(IronmanBlocked){EnforceIronmanCheckpoint();yield break;}
            if (error != null)
            {
                _normalProgressSave.Reset(); // do not checkpoint a partially failed quick turn on exit
                ShowModal("진행 오류", "일정 처리 중 오류가 발생했습니다. 자동 저장하지 않았습니다. 기존 저장을 다시 불러오세요.\n" + error.Message, "확인");
                yield break;
            }
            var end = _session.Calendar.CurrentDate;
            var saveClock = System.Diagnostics.Stopwatch.StartNew();
            string saveMessage = end > start ? (_session.IsIronman?"\n\n철인 자동 저장 완료":AutoSaveReport()) : "";
            saveClock.Stop();
            saveMessage += "\n\n" + timing.Describe(saveClock.ElapsedMilliseconds);
            if (DynastyEnding.IsComplete(_session)) { ShowDynastyEnding(saveMessage); yield break; }
            var played = CompletedOwnGames(firstSeasonIndex).Where(g => !before.Contains(g)).ToList();
            int wins = played.Count(g => g.ResultFor(0) > 0), losses = played.Count(g => g.ResultFor(0) < 0);
            string reason = _session.Draft.InProgress ? "드래프트 지명이 필요해 여기서 중단했습니다." :
                _cancelQuick && end < target ? "사용자 요청으로 중단했습니다." : "선택한 날짜에 도착했습니다.";
            if (_session.Draft.InProgress) OpenDraftMarket(); else ShowHome();
            ShowModal("빠른진행 결과", reason + "\n\n" + start.ToString("yyyy.MM.dd") + " → " + end.ToString("yyyy.MM.dd") +
                "\n1군 " + played.Count + "경기  " + wins + "승 " + losses + "패 " + (played.Count - wins - losses) + "무" +
                "\n월간 재무 정산 " + months + "개월" + (_session.Newsroom.Pending == null ? "" :
                    "\n뉴스 탭에 대응할 이슈가 있습니다. (" + _session.Newsroom.Pending.Deadline.ToString("M/d") + "까지)") + saveMessage, "확인");
        }
    }
}
