using System.Linq;
using UnityEngine;

namespace BaseballDynasty
{
    public partial class BaseballDynastyApp
    {
        private void DrawRivalries(Transform parent)
        {
            var date=_session.Calendar.CurrentDate.AddDays(1);
            TradeLabel(parent,"최근 3시즌 접전·균형·가을야구로 라이벌 강도 형성 / 홈경기 관중 수요 증가",22,_muted,.035f,.70f,.965f,.755f);
            var rivals=_session.League.Clubs.Where(c=>c.Id!=0).Select(c=>RivalryData.Summary(_session.League,0,c.Id,date)).OrderByDescending(r=>r.Intensity).ThenBy(r=>r.ClubId).ToList();
            string[] headers={"상대","관계","강도","최근 3년 승패무","통산 승패무","PS 경기"};
            float[] bounds={0,.23f,.40f,.50f,.70f,.90f,1};
            var rows=CareerTable(parent,headers,bounds,rivals.Count);
            for(int i=0;i<rivals.Count;i++)
            {
                var r=rivals[i];var all=RivalryData.Summary(_session.League,0,r.ClubId,date,true);
                var row=LeagueRow(rows,i,r.Intensity>=70);
                LeagueColumns(row.transform,new[]{LeagueName(_session.League.Clubs[r.ClubId]),r.Label,r.Intensity.ToString(),r.Wins+"-"+r.Losses+"-"+r.Ties,all.Wins+"-"+all.Losses+"-"+all.Ties,r.PostseasonGames.ToString()},bounds);
            }
        }
    }
}
