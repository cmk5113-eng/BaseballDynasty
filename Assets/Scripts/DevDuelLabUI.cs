#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private readonly DevDuelConfig _duelConfig = new();
        private bool _devDuelRunning, _devDuelCancel;

        private void ShowDevDuelSetup()
        {
            if (_devDuelRunning || _devBenchmarkRunning || _progressBusy) return;
            var root = DevBenchmarkDialog("DEV · 2구단 경기 실험실").transform;
            TradeLabel(root,"실제 경기 엔진 · 27세 고정 · 중립 구장 · 부상/성장/특수능력 없음 · 홈/원정 교대",
                20,_muted,.04f,.81f,.96f,.88f);
            string[] presets = { "70 vs 70", "80 vs 70", "타격 90 vs 투수 90", "혼합 vs 70", "99 vs 40", "수비 S vs C" };
            for (int i=0;i<presets.Length;i++)
            {
                int selected=i; float x=.04f+(i%3)*.31f, y=.737f-(i/3)*.075f;
                ProgressButton(root,presets[i],_panel2,x,y,x+.30f,y+.066f,
                    ()=> { _duelConfig.Preset(selected); ShowDevDuelSetup(); },21);
            }
            void Team(DevDuelRoster roster, bool a, float x)
            {
                var panel=RuntimeUI.Panel(root,"DuelTeam"+(a?"A":"B"),_panel2,
                    new Vector2(x,.435f),new Vector2(x+.45f,.65f),Vector2.zero,Vector2.zero).transform;
                var bat=roster.Players.Where(p=>!p.Pitcher).ToArray();
                var arm=roster.Players.Where(p=>p.Pitcher).ToArray();
                TradeLabel(panel,(a?"A":"B")+"구단 · 26명",27,_white,.04f,.71f,.96f,.97f,true);
                TradeLabel(panel,"타격 평균 "+bat.Average(p=>p.Average).ToString("0.0")+"   /   투구 평균 "+arm.Average(p=>p.Average).ToString("0.0"),
                    22,_white,.04f,.44f,.96f,.72f);
                TradeLabel(panel,"수비 평균 등급 "+FieldingAptitude.Label((int)Math.Round(bat.Where(p=>p.Position!="DH").Average(p=>p.FieldingGrade))),
                    20,_muted,.04f,.26f,.96f,.45f);
                ProgressButton(panel,"능력치 · 선수 배치",_accent,.04f,.04f,.96f,.26f,()=>ShowDevDuelRoster(a),21);
            }
            Team(_duelConfig.A,true,.04f); Team(_duelConfig.B,false,.51f);
            TradeLabel(root,"경기 수",22,_white,.04f,.356f,.18f,.425f,true);
            int[] counts={144,1000,10000};
            for(int i=0;i<counts.Length;i++)
            {
                int count=counts[i]; float x=.18f+i*.26f;
                ProgressButton(root,count.ToString("N0")+"경기",_duelConfig.Games==count?_accent:_panel2,
                    x,.356f,x+.25f,.425f,()=>{_duelConfig.Games=count; ShowDevDuelSetup();},22);
            }
            TradeLabel(root,"난수 시드",22,_white,.04f,.276f,.18f,.346f,true);
            var seed=RuntimeUI.Input(root,"정수",new Vector2(.18f,.276f),new Vector2(.48f,.346f),Vector2.zero,Vector2.zero);
            seed.contentType=InputField.ContentType.IntegerNumber; seed.characterLimit=11; seed.text=_duelConfig.Seed.ToString();
            seed.onValueChanged.AddListener(value=>{ if(int.TryParse(value,out int n)) _duelConfig.Seed=n; });
            ProgressButton(root,"새 시드",_panel2,.50f,.276f,.72f,.346f,()=>
            {
                _duelConfig.Seed=unchecked((int)DateTime.UtcNow.Ticks); seed.text=_duelConfig.Seed.ToString();
            },21);
            TradeLabel(root,"같은 시드 = 재현 가능",18,_muted,.73f,.276f,.96f,.346f);
            ProgressButton(root,"경기 간 피로 "+(_duelConfig.CarryFatigue?"ON":"OFF"),_duelConfig.CarryFatigue?_accent:_panel2,
                .04f,.195f,.495f,.265f,()=>{_duelConfig.CarryFatigue=!_duelConfig.CarryFatigue; ShowDevDuelSetup();},22);
            ProgressButton(root,"컨디션 변화 "+(_duelConfig.UseForm?"ON":"OFF"),_duelConfig.UseForm?_accent:_panel2,
                .505f,.195f,.96f,.265f,()=>{_duelConfig.UseForm=!_duelConfig.UseForm; ShowDevDuelSetup();},22);
            TradeLabel(root,"경기 중 투구수·스태미너 효과는 유지됩니다. 현재 플레이 및 세이브는 변경하지 않습니다.",
                19,_muted,.04f,.124f,.96f,.19f);
            ProgressButton(root,"닫기",_panel2,.04f,.04f,.26f,.124f,CloseModal);
            ProgressButton(root,"실험 시작",_accent,.29f,.04f,.96f,.124f,()=>
            {
                if(!int.TryParse(seed.text,out int n))
                {
                    seed.text=_duelConfig.Seed.ToString();
                    return;
                }
                _duelConfig.Seed=n;
                StartDevDuel();
            },26);
        }

        private DevDuelRoster DuelRoster(bool a) => a ? _duelConfig.A : _duelConfig.B;

        private void ShowDevDuelRoster(bool a)
        {
            var roster=DuelRoster(a);
            var root=DevBenchmarkDialog("DEV · "+(a?"A":"B")+"구단 선수 배치").transform;
            TradeLabel(root,"선수를 선택해 해당 선수만 수정하거나, 타자/투수 전체에 한꺼번에 적용할 수 있습니다.",
                21,_muted,.04f,.81f,.96f,.88f);
            ProgressButton(root,"타자 전체 수정",_accent,.04f,.73f,.495f,.80f,
                ()=>ShowDevDuelValues(a,false,-1),22);
            ProgressButton(root,"투수 전체 수정",_accent,.505f,.73f,.96f,.80f,
                ()=>ShowDevDuelValues(a,true,-1),22);
            TradeLabel(root,"타자   컨택 / 파워 / 선구 / 운동 / 수비",19,_muted,.04f,.665f,.495f,.73f,true);
            TradeLabel(root,"투수   구위 / 제구 / 구속 / 체력",19,_muted,.505f,.665f,.96f,.73f,true);
            for(int i=0;i<roster.Players.Count;i++)
            {
                int index=i; var p=roster.Players[i];
                float x=p.Pitcher ? .505f : .04f;
                int row=p.Pitcher?i-13:i;
                float y=.623f-row*.043f;
                string grade=p.Pitcher||p.Position=="DH"?"":" · "+FieldingAptitude.Label(p.FieldingGrade);
                ProgressButton(root,p.Slot+"     "+p.One+" / "+p.Two+" / "+p.Three+" / "+p.Four+grade,
                    row%2==0?_panel2:_panel,x,y,x+.455f,y+.04f,()=>ShowDevDuelValues(a,p.Pitcher,index),20);
            }
            ProgressButton(root,"실험 설정으로",_panel2,.04f,.025f,.96f,.095f,ShowDevDuelSetup,23);
        }

        private void ShowDevDuelValues(bool a,bool pitchers,int index)
        {
            var roster=DuelRoster(a);
            var p=index<0?roster.Players.First(x=>x.Pitcher==pitchers):roster.Players[index];
            string title=(a?"A":"B")+"구단 · "+(index<0?(pitchers?"투수 전체":"타자 전체"):p.Slot);
            var root=DevBenchmarkDialog(title).transform;
            TradeLabel(root,index<0?"아래 값으로 해당 그룹 전원의 능력치를 변경합니다.":"이 선수의 능력치만 변경합니다. 나이와 다른 실험 조건은 고정됩니다.",
                22,_muted,.04f,.80f,.96f,.88f);
            string[] labels=pitchers?new[]{"구위","제구","구속","체력"}:new[]{"컨택","파워","선구안","운동능력"};
            int[] values={p.One,p.Two,p.Three,p.Four};
            var fields=new InputField[4];
            for(int i=0;i<4;i++)
            {
                float x=.04f+(i%2)*.47f, y=.61f-(i/2)*.16f;
                TradeLabel(root,labels[i]+" (1~99)",24,_white,x,y+.085f,x+.45f,y+.15f,true);
                fields[i]=RuntimeUI.Input(root,labels[i],new Vector2(x,y),new Vector2(x+.45f,y+.08f),Vector2.zero,Vector2.zero);
                fields[i].contentType=InputField.ContentType.IntegerNumber;
                fields[i].characterLimit=2; fields[i].text=values[i].ToString();
            }
            int grade=p.FieldingGrade;
            if(!pitchers)
            {
                TradeLabel(root,"주 포지션 수비 적성 (지명타자는 적용하지 않음)",23,_white,.04f,.32f,.96f,.41f,true);
                var buttons=new Button[6];
                for(int i=0;i<6;i++)
                {
                    int g=i+1; float x=.04f+i*.154f;
                    buttons[i]=ProgressButton(root,FieldingAptitude.Label(g),grade==g?_accent:_panel2,
                        x,.23f,x+.145f,.32f,()=>
                        {
                            grade=g;
                            for(int j=0;j<buttons.Length;j++)
                                buttons[j].GetComponent<Image>().color=j+1==grade?_accent:_panel2;
                        },24);
                }
            }
            var error=RuntimeUI.Label(root,"",21,_muted,TextAnchor.MiddleLeft,FontStyle.Normal,
                new Vector2(.04f,.14f),new Vector2(.96f,.22f),Vector2.zero,Vector2.zero);
            ProgressButton(root,"취소",_panel2,.04f,.035f,.30f,.125f,()=>ShowDevDuelRoster(a),23);
            ProgressButton(root,"적용",_accent,.32f,.035f,.96f,.125f,()=>
            {
                var updated=new int[4];
                for(int i=0;i<4;i++)
                    if(!int.TryParse(fields[i].text,out updated[i])||updated[i]<1||updated[i]>99)
                    { error.text="능력치는 1~99 사이의 정수로 입력하세요."; return; }
                if(index<0) roster.SetGroup(pitchers,updated[0],updated[1],updated[2],updated[3],grade);
                else p.Set(updated[0],updated[1],updated[2],updated[3],grade);
                ShowDevDuelRoster(a);
            },25);
        }

        private void StartDevDuel()
        {
            if(_devDuelRunning||_devBenchmarkRunning||_progressBusy)return;
            _devDuelRunning=true; _devDuelCancel=false;
            StartCoroutine(RunDevDuel());
        }

        private IEnumerator RunDevDuel()
        {
            var dialog=DevBenchmarkDialog("DEV · 경기 실험 중");
            var root=dialog.transform;
            var progress=RuntimeUI.Label(root,"실험 준비 중…",28,_white,TextAnchor.MiddleLeft,FontStyle.Bold,
                new Vector2(.04f,.72f),new Vector2(.96f,.87f),Vector2.zero,Vector2.zero);
            var track=RuntimeUI.Panel(root,"DuelProgress",_panel2,new Vector2(.04f,.64f),new Vector2(.96f,.7f),Vector2.zero,Vector2.zero);
            var fill=RuntimeUI.Panel(track.transform,"Fill",_green,Vector2.zero,new Vector2(0,1),Vector2.zero,Vector2.zero);
            var detail=RuntimeUI.Label(root,"",26,_white,TextAnchor.UpperLeft,FontStyle.Normal,
                new Vector2(.04f,.20f),new Vector2(.96f,.60f),Vector2.zero,Vector2.zero);
            ProgressButton(root,"중단 · 완료 경기 보존",_panel2,.50f,.04f,.96f,.14f,()=>{_devDuelCancel=true;progress.text="현재 경기 후 중단합니다…";});
            TradeLabel(root,"실험 구단만 진행합니다.",19,_muted,.04f,.04f,.48f,.14f);
            DevDuelLab run=null; string failure=null;
            try
            {
                yield return null;
                if(!_devDuelCancel)
                    try
                    {
                        string directory=Path.Combine(Application.persistentDataPath,"BaseballDynasty","Diagnostics","DuelLab",
                            DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N"));
                        run=new DevDuelLab(_duelConfig,directory);
                    }
                    catch(Exception ex){failure=ex.Message; UnityEngine.Debug.LogException(ex);}
                if(run!=null)
                {
                    var slice=Stopwatch.StartNew();
                    while(!run.Finished&&!_devDuelCancel&&dialog!=null&&dialog.activeInHierarchy)
                    {
                        try {run.Step();}
                        catch(Exception ex)
                        {
                            failure=ex.Message; UnityEngine.Debug.LogException(ex);
                            try {run.Finish("FAIL",ex);} catch(Exception writeError){failure+="\n"+writeError.Message;}
                            break;
                        }
                        if(run.Finished||slice.ElapsedMilliseconds>=12)
                        {
                            if(dialog==null||!dialog.activeInHierarchy)break;
                            RuntimeUI.Rect(fill).anchorMax=new Vector2((float)run.Played/run.RequestedGames,1f);
                            progress.text=run.Played.ToString("N0")+" / "+run.RequestedGames.ToString("N0")+"경기 · "+run.Seconds.ToString("0.0")+"초";
                            detail.text="A구단  "+run.A.Wins+"승 "+run.A.Losses+"패 "+run.A.Ties+"무 · 승률 "+run.A.WinRate.ToString("P1")+
                                "\nB구단  "+run.B.Wins+"승 "+run.B.Losses+"패 "+run.B.Ties+"무 · 승률 "+run.B.WinRate.ToString("P1");
                            yield return null; slice.Restart();
                        }
                    }
                    if(!run.Finished)try {run.Finish("CANCELLED");}catch(Exception ex){failure=ex.Message;UnityEngine.Debug.LogException(ex);}
                }
                if(dialog!=null&&dialog.activeInHierarchy)
                {
                    if(run==null)ShowModal("실험 종료",failure??"실험 시작 전에 중단했습니다.","닫기");
                    else ShowDevDuelResult(run,failure);
                }
            }
            finally
            {
                if(run!=null)try{run.Dispose();}catch(Exception ex){UnityEngine.Debug.LogException(ex);}
                _devDuelRunning=false;_devDuelCancel=false;
            }
        }

        private void ShowDevDuelResult(DevDuelLab run,string failure=null)
        {
            var root=DevBenchmarkDialog("DEV · 2구단 실험 결과").transform;
            string status=run.Status=="COMPLETE"?"완료":run.Status=="CANCELLED"?"중단":"실패";
            TradeLabel(root,status+" · "+run.Played.ToString("N0")+"/"+run.RequestedGames.ToString("N0")+"경기 · 시드 "+run.Seed+" · "+run.Seconds.ToString("0.0")+"초",
                22,run.Status=="COMPLETE"&&failure==null?_green:_white,.04f,.815f,.96f,.88f,true);
            TradeLabel(root,"비교 지표",22,_muted,.04f,.759f,.36f,.81f,true);
            ProgressButton(root,"A구단 · 선수 기록",_panel2,.37f,.759f,.65f,.81f,()=>ShowDevDuelPlayers(run,true,failure),21);
            ProgressButton(root,"B구단 · 선수 기록",_panel2,.67f,.759f,.96f,.81f,()=>ShowDevDuelPlayers(run,false,failure),21);
            string N(double x)=>x.ToString("0.00"); string R(double x)=>x.ToString("P1"); string D(double x)=>x.ToString("0.000");
            var rows=new (string Label,Func<DevDuelTeamResult,string> Value)[] {
                ("승 / 패 / 무",t=>t.Wins+" / "+t.Losses+" / "+t.Ties),
                ("승률 (무승부 제외)",t=>R(t.WinRate)),
                ("경기당 득점 / 실점",t=>N(t.RunsPerGame)+" / "+N(t.AllowedPerGame)),
                ("타율 / 출루율 / 장타율",t=>D(t.Batting.AVG)+" / "+D(t.Batting.OBP)+" / "+D(t.Batting.SLG)),
                ("OPS",t=>D(t.Batting.OPS)),
                ("경기당 홈런",t=>N(DevDuelTeamResult.Ratio(t.Batting.HR,t.Games))),
                ("삼진율 / 볼넷율",t=>R(DevDuelTeamResult.Ratio(t.Batting.K,t.Batting.PA))+" / "+R(DevDuelTeamResult.Ratio(t.Batting.BB,t.Batting.PA))),
                ("ERA / WHIP",t=>N(t.Pitching.ERA)+" / "+N(t.Pitching.WHIP)),
                ("K/9 · BB/9 · HR/9",t=>N(t.KPer9)+" / "+N(t.BBPer9)+" / "+N(t.HRPer9)),
                ("1점 차 승 / 패",t=>t.OneRunWins+" / "+t.OneRunLosses),
                ("수비 타구 처리율",t=>R(t.FieldConversion)),
                ("홈 승 / 홈 경기",t=>t.HomeWins+" / "+t.HomeGames)
            };
            for(int i=0;i<rows.Length;i++)
            {
                float y=.711f-i*.046f;
                if(i%2==0)RuntimeUI.Panel(root,"DuelResultRow",_panel2,new Vector2(.04f,y),new Vector2(.96f,y+.045f),Vector2.zero,Vector2.zero);
                var row=rows[i];
                TradeLabel(root,row.Label,19,_muted,.05f,y,.36f,y+.045f);
                TradeLabel(root,row.Value(run.A),21,_white,.38f,y,.66f,y+.045f,true);
                TradeLabel(root,row.Value(run.B),21,_white,.68f,y,.95f,y+.045f,true);
            }
            TradeLabel(root,failure??run.Error??"경기별·팀별·선수별 CSV와 설정이 별도 Diagnostics/DuelLab 폴더에 저장됩니다.",
                18,_muted,.04f,.12f,.96f,.20f);
            ProgressButton(root,"CSV 경로 복사",_panel2,.04f,.035f,.33f,.115f,()=>GUIUtility.systemCopyBuffer=run.DirectoryName??"",21);
            ProgressButton(root,"실험 설정",_panel2,.35f,.035f,.66f,.115f,ShowDevDuelSetup,21);
            ProgressButton(root,"닫기",_accent,.68f,.035f,.96f,.115f,CloseModal,22);
        }

        private void ShowDevDuelPlayers(DevDuelLab run,bool a,string failure)
        {
            var root=DevBenchmarkDialog("DEV · "+(a?"A":"B")+"구단 선수별 기록").transform;
            var team=a?run.A:run.B;
            TradeLabel(root,"공통 조건 · "+run.Played+"경기 · 평점은 설정 능력치 4개의 평균",21,_muted,.04f,.813f,.96f,.88f);
            TradeLabel(root,"타자     평균 / PA / OPS / HR",20,_muted,.04f,.75f,.495f,.81f,true);
            TradeLabel(root,"투수     평균 / IP / ERA / K",20,_muted,.505f,.75f,.96f,.81f,true);
            int bat=0,arm=0;
            foreach(var p in team.Players)
            {
                bool pitcher=p.Spec.Pitcher; int i=pitcher?arm++:bat++;
                float y=.705f-i*.046f,x=pitcher ? .505f : .04f;
                if(i%2==0)RuntimeUI.Panel(root,"DuelPlayerRow",_panel2,new Vector2(x,y),new Vector2(x+.455f,y+.045f),Vector2.zero,Vector2.zero);
                string stats=pitcher?p.Spec.Average.ToString("0")+" / "+p.Pitching.IP+" / "+p.Pitching.ERA.ToString("0.00")+" / "+p.Pitching.K:
                    p.Spec.Average.ToString("0")+" / "+p.Batting.PA+" / "+p.Batting.OPS.ToString("0.000")+" / "+p.Batting.HR;
                TradeLabel(root,p.Slot+"    "+stats,20,_white,x+.005f,y,x+.45f,y+.045f);
            }
            ProgressButton(root,"다른 구단",_panel2,.04f,.035f,.36f,.115f,()=>ShowDevDuelPlayers(run,!a,failure),22);
            ProgressButton(root,"비교 결과로",_accent,.38f,.035f,.96f,.115f,()=>ShowDevDuelResult(run,failure),23);
        }
    }
}
#endif
