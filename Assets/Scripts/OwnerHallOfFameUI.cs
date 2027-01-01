using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private bool _ownerHallFinalCheckpoint;
        private DynastyEnding.Legacy _ownerHallEndingSummary;
        private string _ownerHallArchiveNotice = "";
        private string OwnerHallArchiveStatus => string.IsNullOrEmpty(_ownerHallArchiveNotice) ?
            "최종 저장이 완료되면 구단주 명예의 전당에 등재됩니다." : _ownerHallArchiveNotice;

        private void RegisterCompletedOwnerCareer()
        {
            if (!DynastyEnding.IsComplete(_session)) return;
            _ownerHallFinalCheckpoint = true;
            bool registered = OwnerHallOfFame.TryRegister(_session,OwnerHallOfFame.DirectoryPath,out var error,out var summary);
            if (summary != null) _ownerHallEndingSummary = summary;
            if (registered)
                _ownerHallArchiveNotice = "구단주 명예의 전당 등재 완료 · 완주 기록 보관";
            else
            {
                _ownerHallArchiveNotice = "구단주 명예의 전당 등재 실패 · 명예의 전당 버튼으로 다시 시도";
                Debug.LogWarning("Owner Hall of Fame: "+error);
            }
        }

        private void ShowOwnerHallOfFame()
        {
            var records = OwnerHallOfFame.Read(OwnerHallOfFame.DirectoryPath,out int damaged,out string error);
            bool ironman = _session?.IsIronman ?? (records.Any(r=>r.Ironman) || records.Count==0);
            DrawOwnerHallOfFame(records,ironman,damaged,error);
        }

        private void DrawOwnerHallOfFame(List<OwnerHallRecord> records, bool ironman, int damaged, string error)
        {
            var dialog = RosterDialog("OwnerHallOfFame",.07f,.06f);
            var root = dialog.transform;
            var gold = new Color(.94f,.76f,.38f);
            TradeLabel(root,"구단주 명예의 전당",40,gold,.04f,.89f,.96f,.98f,true);
            TradeLabel(root,"완주 기록 · 이 기기에 보관 · 새 게임과 별개",22,_muted,.04f,.83f,.96f,.89f);
            ProgressButton(root,"철인 · 50년 ("+records.Count(r=>r.Ironman)+")",ironman?_accent:_panel2,.04f,.73f,.49f,.82f,
                ()=>DrawOwnerHallOfFame(records,true,damaged,error),25);
            ProgressButton(root,"일반 · 100년 ("+records.Count(r=>!r.Ironman)+")",!ironman?_accent:_panel2,.51f,.73f,.96f,.82f,
                ()=>DrawOwnerHallOfFame(records,false,damaged,error),25);
            var ranked = OwnerHallOfFame.Ranked(records,ironman);
            TradeLabel(root,"완주 "+ranked.Count+"회  /  우승 횟수 → WCC 우승 → 승률 순",21,_muted,.04f,.665f,.96f,.73f);
            string[] headers = {"순위","구단주 / 구단","난이도","KS 우승","WCC","승률",""};
            float[] edges = {.02f,.10f,.41f,.55f,.69f,.79f,.91f,.99f};
            for(int j=0;j<headers.Length;j++)
                TradeLabel(root,headers[j],20,_muted,.04f+.92f*edges[j],.60f,.04f+.92f*edges[j+1],.665f,true);
            const float height = 72f;
            var content = RuntimeUI.ScrollArea(root,"OwnerHallRows",new Vector2(.04f,.14f),new Vector2(.96f,.60f),
                Vector2.zero,Vector2.zero,Mathf.Max(360f,ranked.Count*height));
            for(int i=0;i<ranked.Count;i++)
            {
                var r=ranked[i]; int rank=i+1;
                var row=RuntimeUI.Button(content,"",i%2==0?_panel2:new Color(.07f,.09f,.13f),_white,
                    new Vector2(0,1),new Vector2(1,1),new Vector2(0,-(i+1)*height+3),new Vector2(0,-i*height),
                    ()=>DrawOwnerHallDetail(r,rank,()=>DrawOwnerHallOfFame(records,ironman,damaged,error)));
                string[] fields = {rank.ToString(),r.OwnerName+"\n"+r.ClubName,r.Difficulty??"—",
                    r.Championships+"회",r.WorldCupTitles+"회",r.WinPct.ToString("0.000"),"상세"};
                for(int j=0;j<fields.Length;j++)
                {
                    var label = TradeLabel(row.transform,fields[j],j==1?22:21,j==0&&rank<=3?gold:_white,
                        edges[j],.03f,edges[j+1],.97f,j==0||j==1);
                    label.supportRichText=false;
                    label.raycastTarget=false;
                }
            }
            if(ranked.Count==0) TradeLabel(content,"아직 완주한 구단주가 없습니다.\n"+(ironman?"50년":"100년")+" 운영을 완료하면 자동으로 등재됩니다.",
                26,_muted,.03f,.35f,.97f,.95f);
            string issue = string.IsNullOrEmpty(error)?(damaged==0?"":("손상된 기록 "+damaged+"개는 제외되었습니다.")):"기록 읽기 실패: "+error;
            if(!string.IsNullOrEmpty(issue))TradeLabel(root,issue,18,new Color(1f,.55f,.40f),.04f,.095f,.96f,.14f);
            ProgressButton(root,"닫기",_panel2,.69f,.02f,.96f,.095f,CloseModal,24);
        }

        private void DrawOwnerHallDetail(OwnerHallRecord r,int rank,Action back)
        {
            var dialog=RosterDialog("OwnerHallDetail",.10f,.06f);
            var root=dialog.transform;
            var gold=new Color(.94f,.76f,.38f);
            var heading=TradeLabel(root,rank+"위 · "+r.OwnerName+" 구단주",40,gold,.04f,.89f,.96f,.98f,true);
            heading.supportRichText=false;
            var identity=TradeLabel(root,r.ClubName+"   ·   "+(r.Ironman?"철인 다이너스티":"일반 모드")+"   ·   "+r.Difficulty+
                "   ·   "+r.FirstYear+"–"+r.LastYear+" ("+r.Seasons+"시즌)",24,_muted,.04f,.81f,.96f,.89f);
            identity.supportRichText=false;
            AddMetricCard(root,"한국시리즈 우승",r.Championships+"회","준우승 "+r.RunnersUp+"회",.04f,.63f,.33f,.80f);
            AddMetricCard(root,"월드 챔피언스 컵",r.WorldCupTitles+"회","정규시즌 1위 "+r.RegularFirsts+"회",.355f,.63f,.645f,.80f);
            AddMetricCard(root,"정규시즌 승률",r.WinPct.ToString("0.000"),r.Wins.ToString("N0")+"승 / "+r.Losses.ToString("N0")+"패 / "+r.Ties.ToString("N0")+"무",.67f,.63f,.96f,.80f);
            TradeLabel(root,"누적 홈 관중 "+r.Attendance.ToString("N0")+"명    ·    누적 손익 "+r.NetIncomeEok.ToString("+#,##0.0;-#,##0.0;0.0")+"억",
                24,_white,.04f,.54f,.96f,.62f,true);
            TradeLabel(root,"정규시즌 MVP "+r.MvpAwards+"회    ·    영구결번 "+r.JerseyHonors+"명    ·    구단 출신 명예의 전당 "+r.HallOfFamers+"명",
                23,_white,.04f,.46f,.96f,.54f);
            TradeLabel(root,"구단 통산 기록",24,gold,.04f,.385f,.96f,.46f,true);
            var left=TradeLabel(root,"안타왕  "+r.HitLeader+"\n홈런왕  "+r.HomeRunLeader,23,_white,.04f,.19f,.49f,.385f);
            var right=TradeLabel(root,"다승왕  "+r.WinLeader+"\n세이브왕  "+r.SaveLeader,23,_white,.51f,.19f,.96f,.385f);
            left.supportRichText=right.supportRichText=false;
            TradeLabel(root,"등재일 "+DateTime.Parse(r.RegisteredUtc,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind).ToLocalTime().ToString("yyyy.MM.dd"),20,_muted,.04f,.12f,.96f,.19f);
            ProgressButton(root,"목록으로",_panel2,.04f,.025f,.35f,.105f,back,24);
            ProgressButton(root,"닫기",_accent,.65f,.025f,.96f,.105f,CloseModal,24);
        }
    }
}
