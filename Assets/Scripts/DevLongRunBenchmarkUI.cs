#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private int _devBenchmarkYears = 10;
        private bool _devBenchmarkAutoOwner = true;
        private bool _devBenchmarkGameSteps = true, _devBenchmarkRunning, _devBenchmarkCancel;

        private GameObject DevBenchmarkDialog(string title)
        {
            CloseModal();
            _modalLayer.GetComponent<Image>().raycastTarget = true;
            _modalLayer.GetComponent<Image>().color = new Color(0f, 0f, 0f, .8f);
            var dialog = RuntimeUI.Panel(_modalLayer.transform, "DevLongRun", _panel,
                new Vector2(.14f, .10f), new Vector2(.86f, .90f), Vector2.zero, Vector2.zero);
            TradeLabel(dialog.transform, title, 36, _white, .04f, .88f, .96f, .98f, true);
            return dialog;
        }

        private void ShowDevLongRunSetup()
        {
            if (_devBenchmarkRunning || _progressBusy) return;
            var root = DevBenchmarkDialog("DEV · 장기 진행 및 밸런스 검증").transform;
            TradeLabel(root, "독립된 새 구단(보통)으로 진행합니다. 실제 저장 슬롯과 현재 게임은 변경하지 않습니다.",
                22, _muted, .04f, .79f, .96f, .87f);
            TradeLabel(root, "검증 기간", 25, _white, .04f, .70f, .96f, .78f, true);
            int[] options = { 1, 10, 30, 50, 100 };
            for (int i = 0; i < options.Length; i++)
            {
                int years = options[i];
                float x = .04f + i * .185f;
                ProgressButton(root, years + "년", _devBenchmarkYears == years ? _accent : _panel2,
                    x, .59f, x + .174f, .69f, () => { _devBenchmarkYears = years; ShowDevLongRunSetup(); }, 24);
            }
            TradeLabel(root, "진행 방식", 25, _white, .04f, .50f, .96f, .58f, true);
            ProgressButton(root, "실제 빠른진행 · 경기 단위", _devBenchmarkGameSteps ? _accent : _panel2,
                .04f, .39f, .495f, .49f, () => { _devBenchmarkGameSteps = true; ShowDevLongRunSetup(); }, 23);
            ProgressButton(root, "월간·주요 일정 단위 (비교용)", !_devBenchmarkGameSteps ? _accent : _panel2,
                .505f, .39f, .96f, .49f, () => { _devBenchmarkGameSteps = false; ShowDevLongRunSetup(); }, 23);
            TradeLabel(root, "구단 운영 방식 · 속도/밸런스 공통", 23, _white, .04f, .29f, .96f, .38f, true);
            ProgressButton(root, "10구단 자동 운영", _devBenchmarkAutoOwner ? _accent : _panel2,
                .04f, .19f, .495f, .29f, () => { _devBenchmarkAutoOwner = true; ShowDevLongRunSetup(); }, 22);
            ProgressButton(root, "기존 무영입 비교", !_devBenchmarkAutoOwner ? _accent : _panel2,
                .505f, .19f, .96f, .29f, () => { _devBenchmarkAutoOwner = false; ShowDevLongRunSetup(); }, 22);
            TradeLabel(root, "속도 검증은 연말 저장/복원 · 밸런스 검증은 저장 생략", 18, _muted, .04f, .14f, .96f, .18f);
            ProgressButton(root, "닫기", _panel2, .04f, .04f, .22f, .14f, CloseModal);
            ProgressButton(root, "속도 검증", _panel2, .25f, .04f, .59f, .14f, () => StartDevLongBenchmark(false));
            ProgressButton(root, "밸런스 검증", _accent, .62f, .04f, .96f, .14f, () => StartDevLongBenchmark(true));
        }

        private void StartDevLongBenchmark(bool balanceOnly)
        {
            if (_devBenchmarkRunning) return;
            _devBenchmarkRunning = true;
            _devBenchmarkCancel = false;
            StartCoroutine(RunDevLongBenchmark(_devBenchmarkYears, _devBenchmarkGameSteps, balanceOnly, _devBenchmarkAutoOwner));
        }

        private IEnumerator RunDevLongBenchmark(int years, bool gameSteps, bool balanceOnly, bool autoManageOwner)
        {
            var dialog = DevBenchmarkDialog(balanceOnly ? "DEV · 밸런스 검증 중" : "DEV · 장기 진행 검증 중");
            var root = dialog.transform;
            var progress = RuntimeUI.Label(root, "독립 구단 준비 중…", 27, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(.04f, .72f), new Vector2(.96f, .87f), Vector2.zero, Vector2.zero);
            var track = RuntimeUI.Panel(root, "DevBenchmarkTrack", _panel2, new Vector2(.04f, .65f), new Vector2(.96f, .70f), Vector2.zero, Vector2.zero);
            var fill = RuntimeUI.Panel(track.transform, "DevBenchmarkFill", _green, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            var detail = RuntimeUI.Label(root, "", 23, _white, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(.04f, .19f), new Vector2(.96f, .62f), Vector2.zero, Vector2.zero);
            var stop = ProgressButton(root, "중단 · 기록 보존", _panel2, .57f, .04f, .96f, .14f, () =>
                { _devBenchmarkCancel = true; progress.text = "현재 처리 단계 완료 후 중단합니다…"; });
            TradeLabel(root, "단일 경기 또는 저장 처리 중에는 일시적으로 응답이 늦을 수 있습니다.", 19, _muted, .04f, .04f, .55f, .14f);
            DevLongRunBenchmark bench = null;
            string initializationError = null;
            // Give the progress modal a chance to render before session creation.
            try
            {
                yield return null;
                if (!_devBenchmarkCancel)
                {
                    try { bench = new DevLongRunBenchmark(years, gameSteps, balanceOnly, autoManageOwner); }
                    catch (Exception ex) { initializationError = ex.Message; Debug.LogException(ex); }
                }
                if (bench != null)
                {
                    var budget = System.Diagnostics.Stopwatch.StartNew();
                    while (!bench.Finished && !_devBenchmarkCancel && dialog != null && dialog.activeInHierarchy)
                    {
                        bool checkpoint = bench.CheckpointStage;
                        try { bench.Step(); }
                        catch (Exception ex)
                        {
                            Debug.LogException(ex);
                            try { bench.Finish("FAIL", ex); }
                            catch (Exception reportError) { initializationError = reportError.Message; Debug.LogException(reportError); }
                            break;
                        }
                        // Yield between expensive save/load stages even if they were fast.
                        if (checkpoint || bench.CheckpointStage || bench.Finished || budget.ElapsedMilliseconds >= 12)
                        {
                            if (dialog == null || !dialog.activeInHierarchy) break;
                            UpdateDevLongBenchmark(bench, progress, detail, fill);
                            yield return null;
                            budget.Restart();
                        }
                    }
                    if (!bench.Finished)
                    {
                        try { bench.Finish("CANCELLED"); }
                        catch (Exception ex) { initializationError = ex.Message; Debug.LogException(ex); }
                    }
                }

                if (dialog != null && dialog.activeInHierarchy)
                {
                    stop.interactable = false;
                    if (bench == null)
                    {
                        ShowModal(initializationError == null ? "검증 중단" : "검증 시작 실패",
                            initializationError ?? "시작 전에 취소했습니다.", "닫기");
                    }
                    else ShowDevLongBenchmarkResult(bench, initializationError);
                }
            }
            finally
            {
                if (bench != null)
                {
                    if (!bench.Finished)
                        try { bench.Finish("CANCELLED"); } catch (Exception ex) { Debug.LogException(ex); }
                    bench.Dispose();
                }
                _devBenchmarkRunning = false;
                _devBenchmarkCancel = false;
            }
        }

        private static void UpdateDevLongBenchmark(DevLongRunBenchmark bench, Text progress, Text detail, GameObject fill)
        {
            var start = new DateTime(DynastyEnding.StartYear, 1, 1);
            RuntimeUI.Rect(fill).anchorMax = new Vector2(Mathf.Clamp01((bench.Date - start).Days / (float)Math.Max(1, (bench.EndDate - start).Days)), 1f);
            progress.text = bench.Date.ToString("yyyy.MM.dd") + " → " + bench.EndDate.ToString("yyyy.MM.dd") +
                "  ·  " + bench.Completed.Count + "/" + bench.RequestedYears + "년 완료\n" +
                bench.StageLabel + "  /  총 경과 " + bench.WallSeconds.ToString("0.0") + "초  /  " + bench.TotalTurns + "턴";
            detail.text = "이번 연도 진행 누적 " + bench.CurrentYearSimulationSeconds.ToString("0.00") +
                "초 · 마지막 턴 " + bench.LastTurnMs.ToString("0.0") + "ms\n\n최근 완료 시즌\n" +
                string.Join("\n", bench.Completed.Skip(Math.Max(0, bench.Completed.Count - 5)).Select(y => y.Brief));
        }

        private void ShowDevLongBenchmarkResult(DevLongRunBenchmark bench, string reportError)
        {
            var root = DevBenchmarkDialog(bench.BalanceOnly ? "DEV · 밸런스 검증 결과" : "DEV · 장기 진행 검증 결과").transform;
            string result = bench.Status == "COMPLETE" ? "완료" : bench.Status == "CANCELLED" ? "중단" : "실패";
            TradeLabel(root, result + "  ·  " + bench.Completed.Count + "/" + bench.RequestedYears + "년  ·  " +
                bench.TotalTurns + "턴  ·  총 경과 " + bench.WallSeconds.ToString("0.0") + "초", 27,
                bench.Status == "COMPLETE" ? _green : _white, .04f, .78f, .96f, .87f, true);
            var rows = bench.Completed;
            string compare = "";
            if (!bench.BalanceOnly && rows.Count > 1 && rows[0].Timing.SimulationMs > 0)
                compare = "첫해 대비 마지막 완료 시즌 진행 시간: " +
                    (rows[rows.Count - 1].Timing.SimulationMs / rows[0].Timing.SimulationMs).ToString("0.00") + "배\n";
            if (rows.Count > 0)
            {
                var last = rows[rows.Count - 1];
                compare += "마지막 시즌 관리 힙 · GC 전 " + (last.ManagedBytes / 1048576d).ToString("0.0") +
                    " / GC 후 " + (last.ManagedRetainedBytes / 1048576d).ToString("0.0") + " MiB\n" +
                    "압축 시즌 " + last.ArchivedRecordSeasons + "개(1·2군) · 선수 기록 " + last.ArchivedSeasonRecords +
                    "행 / " + (last.ArchivedSeasonRecordBytes / 1048576d).ToString("0.0") + " MiB\n";
            }
            string summary = compare + string.Join("\n", rows.Where((y, i) => i == 0 || i == 9 || i == 29 || i == 49 || i == 99 ||
                i == rows.Count - 1).Select(y => y.Brief));
            if (rows.Count == 0) summary += "완료된 연도가 없습니다. 부분 기록은 CSV에서 확인할 수 있습니다.";
            if (!string.IsNullOrEmpty(bench.Error)) summary += "\n오류: " + bench.Error;
            if (!string.IsNullOrEmpty(reportError)) summary += "\n보고서 오류: " + reportError;
            var body = RuntimeUI.ScrollArea(root, "DevBenchmarkResults", new Vector2(.04f, .34f), new Vector2(.96f, .77f),
                Vector2.zero, Vector2.zero, Mathf.Max(220f, summary.Split('\n').Length * 65f));
            RuntimeUI.Label(body, summary, 23, _white, TextAnchor.UpperLeft, FontStyle.Normal, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(root, (bench.BalanceOnly ? "밸런스 보고서: balance_*.csv / summary.txt\n" : "보고서: years.csv / months.csv / turns.csv / forfeits.csv / rosters.csv / summary.txt\n") + bench.DirectoryName,
                19, _muted, .04f, .16f, .96f, .33f);
            ProgressButton(root, "경로 복사", _panel2, .04f, .04f, .29f, .14f, () => GUIUtility.systemCopyBuffer = bench.DirectoryName);
            ProgressButton(root, "다시 검증", _panel2, .36f, .04f, .62f, .14f, ShowDevLongRunSetup);
            ProgressButton(root, "닫기", _accent, .69f, .04f, .96f, .14f, CloseModal);
        }
    }
}
#endif

