using System;
using System.Globalization;

namespace BaseballDynasty
{
    // A dated amateur combine snapshot. It is generated once, not recomputed
    // from the player's later professional abilities or hidden career ceiling.
    public sealed class DraftCombineReport
    {
        public int Year, AgeAtTest, HeightCm, WeightKg, GripKg, VerticalCm, ReactionMs;
        public int StandingThrowKmh, RunUpThrowKmh, PositionThrowKmh, LongThrowM, MaxPitchKmh, MaxExitKmh;
        public float HundredSeconds, ThirtySeconds, ShuttleSeconds, BenchKg, CatcherPopSeconds;
        public string Anecdote, PreviousSeason, PositionThrowLabel;
        internal static string F(float n,string format="0.00") => n.ToString(format,CultureInfo.InvariantCulture);
        public string Body => HeightCm+"cm / "+WeightKg+"kg · 측정 당시 "+AgeAtTest+"세";
        public string Running => "100m "+F(HundredSeconds)+"초  /  30m "+F(ThirtySeconds)+"초\n"+
            "5-10-5 셔틀(yd) "+F(ShuttleSeconds)+"초  /  단순 시각 반응 "+ReactionMs+"ms";
        public string Strength => "벤치프레스 1RM "+F(BenchKg,"0.#")+"kg  /  악력 "+GripKg+"kg\n제자리 높이뛰기 "+VerticalCm+"cm";
        public string Throwing => "제자리 송구 "+StandingThrowKmh+"km/h  /  도움닫기 송구 "+RunUpThrowKmh+"km/h\n"+
            "멀리 던지기 "+LongThrowM+"m"+
            (PositionThrowKmh>0?"\n"+PositionThrowLabel+" "+PositionThrowKmh+"km/h":"")+
            (CatcherPopSeconds>0?"  /  포수 2루 팝타임 "+F(CatcherPopSeconds)+"초":"")+
            (MaxPitchKmh>0?"\n마운드 최고 구속 "+MaxPitchKmh+"km/h":"")+
            (MaxExitKmh>0?"\n최고 타구 속도 "+MaxExitKmh+"km/h":"");
        public string ShortMetric => MaxPitchKmh>0?"최고 "+MaxPitchKmh+"km/h":"100m "+F(HundredSeconds)+"초";
    }

    public static class DraftCombine
    {
        private static float Clamp(float n,float min,float max) => Math.Max(min,Math.Min(max,n));
        private static float Noise(GameRandom rng,float spread) => (float)(rng.NextDouble()*2-1)*spread;
        private static float Round(float n,int digits=2) => (float)Math.Round(n,digits);
        private static int I(float n,float min,float max) => (int)Math.Round(Clamp(n,min,max));

        // Broad, intentionally overlapping distributions. The separate physical
        // factors are noisy observations, not a second set of hidden skill labels.
        // No PotentialOverall or Growth is read and no player ability is modified.
        public static DraftCombineReport Generate(DraftProspect c,int year)
        {
            var p=c.Player;
            var rng=new GameRandom(unchecked(c.ScoutSeed*397+year*1039+88371));
            bool pitcher=p.IsPitcher;
            bool catcher=p.PrimaryPosition=="C";
            bool light=p.PrimaryPosition=="SS"||p.PrimaryPosition=="2B"||p.PrimaryPosition=="CF";
            float height=179f+(pitcher?4f:catcher?0f:light?-2f:1f)+Noise(rng,10);
            float weight=75f+(height-179)*.62f+(pitcher?3f:catcher?6f:light?-3f:2f)+Noise(rng,9);
            if(p.IsCollegeGraduate)weight+=2f;
            // Physical qualities differ from in-game skills and from one another.
            // Only mild current-skill correlations; large independent variation.
            float speed=Clamp(50f+(pitcher?p.Stamina-55:p.Athleticism-55)*.50f+Noise(rng,26)-(weight-78)*.35f,12,94);
            float burst=Clamp(speed*.55f+50*.45f+Noise(rng,19),10,97);
            float strength=Clamp(50f+(pitcher?p.Velocity-55:p.Power-55)*.42f+(weight-78)*.8f+Noise(rng,22),10,97);
            float arm=Clamp(50f+(pitcher?p.Velocity-55:p.Athleticism-55)*.48f+Noise(rng,23),10,96);
            float reflex=Clamp(50f+(pitcher?p.Control-55:p.Contact-55)*.27f+Noise(rng,30),10,96);
            float endurance=Clamp(50f+(pitcher?p.Stamina-55:p.Athleticism-55)*.31f+Noise(rng,24),10,96);
            var r=new DraftCombineReport
            {
                Year=year,AgeAtTest=p.IsCollegeGraduate?Math.Max(21,p.Age):18,
                HeightCm=I(height,166,199),WeightKg=I(weight,56,112),
                HundredSeconds=Round(Clamp(14.55f-speed*.037f+Noise(rng,.23f),10.65f,14.5f)),
                ThirtySeconds=Round(Clamp(5.35f-burst*.014f+Noise(rng,.13f),3.85f,5.35f)),
                ShuttleSeconds=Round(Clamp(5.80f-(burst*.008f+endurance*.005f)+Noise(rng,.17f),4.0f,5.8f)),
                BenchKg=Round(I((40f+strength*.98f+Noise(rng,8))/2.5f,18,62)*2.5f,1),
                GripKg=I(31f+strength*.41f+Noise(rng,8),28,78),
                VerticalCm=I(34f+burst*.53f+Noise(rng,8),32,91),
                ReactionMs=I(330f-reflex*1.50f+Noise(rng,20),155,330),
                StandingThrowKmh=I(89f+arm*.53f+Noise(rng,6),89,145)
            };
            r.RunUpThrowKmh=I(r.StandingThrowKmh+Noise(rng,3)+5f+(burst-50)*.05f,r.StandingThrowKmh,155);
            r.LongThrowM=I(37f+r.RunUpThrowKmh*.45f+Noise(rng,10),58,116);
            if(catcher)
            {
                r.PositionThrowLabel="포구 후 2루 송구";
                r.PositionThrowKmh=I(r.StandingThrowKmh-3+Noise(rng,5),85,148);
                r.CatcherPopSeconds=Round(Clamp(2.60f-burst*.005f-arm*.004f+Noise(rng,.12f),1.77f,2.62f));
            }
            else if(!pitcher && p.PrimaryPosition!="LF"&&p.PrimaryPosition!="CF"&&p.PrimaryPosition!="RF")
            {
                r.PositionThrowLabel="내야 포구 후 스텝 송구";
                r.PositionThrowKmh=I(r.StandingThrowKmh+2+Noise(rng,5),85,152);
            }
            if(pitcher)r.MaxPitchKmh=I(p.AverageVelocityKmh+4.8f+Noise(rng,3.8f),122,164);
            else r.MaxExitKmh=I(112f+p.Power*.42f+strength*.15f+Noise(rng,7),110,185);

            // One older fictional amateur season, kept distinct from the already
            // generated latest-season stat line (never treated as pro stats).
            int games=rng.Next(11,31);
            float prior=pitcher?(p.Stuff+p.Control+p.Velocity+p.Stamina)/4f:(p.Contact+p.Power+p.Discipline+p.Athleticism)/4f;
            prior-=rng.Next(4,13);
            r.PreviousSeason=pitcher
                ?games+"G  ERA "+DraftCombineReport.F(Clamp(6.4f-prior*.073f+Noise(rng,.55f),.4f,7.5f))+
                 "  K/9 "+DraftCombineReport.F(Clamp((p.Stuff+p.Velocity)*.085f-1+Noise(rng,1.1f),2.5f,18f),"0.0")
                :games+"G  OPS "+DraftCombineReport.F(Clamp(.35f+prior*.009f+Noise(rng,.09f),.35f,1.40f),"0.000")+
                 "  AVG "+DraftCombineReport.F(Clamp(.08f+p.Contact*.0035f+Noise(rng,.035f),.12f,.49f),"0.000");
            r.Anecdote=Story(c,r,rng);
            return r;
        }

        private static string Story(DraftProspect c,DraftCombineReport r,GameRandom rng)
        {
            var p=c.Player;
            if(p.LegacyFather!=null)
                return "야구인 2세 · 어릴 때부터 "+p.LegacyFather.Name+"의 경기를 보며 프로의 꿈을 키웠다. 자신의 이름으로 평가받고 싶다고 밝혔다.";
            // These are fallible, in-world reports, not a disguised hidden-grade table.
            if(r.HundredSeconds<12.0f&&rng.NextDouble()<.30)
                return "종목 전향 · 중학교 시절 달리기 대회에 출전한 경험이 있다. 코치는 주루 타이밍을 배우는 것이 다음 과제라고 전했다.";
            if(p.Professionalism+Noise(rng,22)>80&&rng.NextDouble()<.46)
                return "훈련 일화 · 코치는 정규 훈련 뒤에도 개인 연습을 이어가는 모습을 자주 보았다고 전했다.";
            if(p.Teamwork+Noise(rng,25)>77&&rng.NextDouble()<.38)
                return "동료의 평가 · 후배의 훈련을 도와주거나 팀 장비를 함께 정리하는 모습을 보였다는 이야기가 있다.";
            if(p.Clutch+Noise(rng,25)>80&&rng.NextDouble()<.40)
                return "승부 일화 · 중요한 대회에서 주전으로 기용됐고, 긴장되는 상황에서도 자기 루틴을 지키려 했다는 평가를 받았다.";
            if(p.Adaptability+Noise(rng,20)<49&&rng.NextDouble()<.40)
                return "성장 일화 · 새로운 훈련 방식에 적응하는 데 시간이 걸렸으나 시즌 중 자신의 루틴을 만들어갔다고 한다.";
            switch(rng.Next(5))
            {
                case 0:return "대기만성형 일화 · 입학 초기에는 출전 기회가 적었지만 꾸준히 훈련하며 마지막 학년 주전 경쟁에 합류했다.";
                case 1:return "성장 일화 · 지도자가 바뀐 뒤 "+(p.IsPitcher?"투구 동작":"타격 자세")+"을 수정하며 적응해 왔다.";
                case 2:return "아마추어 일화 · 지역 대회와 전국 대회의 서로 다른 상대 수준을 경험했다. 더 긴 실전 표본이 필요하다는 평이다.";
                case 3:return "훈련 일화 · 팀 내 경쟁에서 여러 역할을 맡으며 주 포지션을 찾았다. 본인은 프로에서 꾸준히 출전하는 것이 목표라고 밝혔다.";
                default:return "선수의 목표 · 마지막 학년부터 프로 입단을 진지하게 준비했다. 스카우트는 실제 경기에서 얼마나 안정적인지 추가 확인할 필요가 있다고 전했다.";
            }
        }

        // A visible, coarse athleticism signal used by AI. Does not consume or
        // reproduce hidden potential; physical tools do not guarantee baseball skill.
        public static float AthleticSignal(DraftCombineReport r)
        {
            if(r==null)return 50;
            float speed=Clamp((14.55f-r.HundredSeconds)*27f,0,100);
            float strength=Clamp((r.BenchKg-40f),0,100);
            float arm=Clamp((r.StandingThrowKmh-89f)*1.75f,0,100);
            return (speed+strength+arm)/3f;
        }

        public static string ObservationNote(DraftProspect c,int depth)
        {
            var r=c.Combine;
            if(r==null)return "당시 신체 측정 기록 없음.";
            if(depth==0)return "신체 기록은 실제 경기 기술과 성장 가능성을 보장하지 않습니다.";
            string note=r.HundredSeconds<12.05f?
                "달리기에서 좋은 기록이 나왔으나 베이스 러닝·스타트 판단은 별개의 기술입니다.":
                r.BenchKg>=105f?"근력 측정이 돋보이나 실전 "+(c.Player.IsPitcher?"투구 효율":"배트 스피드와 타구 생산")+"은 추가 확인이 필요합니다.":
                r.RunUpThrowKmh>=133?"도움닫기 송구가 강점으로 보이나 정확도와 포구 후 동작을 함께 봐야 합니다.":
                "여러 측정 항목과 경기 기량을 함께 판단해야 합니다.";
            return depth<2?note:note+"\n두 차례 관찰로 현재 기량의 추정 오차가 줄었습니다. 성장 상한은 비공개입니다.";
        }
    }
}
