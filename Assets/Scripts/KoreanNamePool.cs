using System;
using System.Collections.Generic;
using System.Linq;

namespace BaseballDynasty
{
    // Shared Korean name pool. Independent name RNG never changes the talent
    // stream, and saved players retain their original identities.
    public static class KoreanNamePool
    {
        private static readonly string[] Surnames =
        {
            "김", "이", "박", "최", "정", "강", "조", "윤", "장", "임",
            "한", "오", "서", "신", "권", "황", "안", "송", "류", "홍",
            "유", "전", "고", "문", "양", "손", "배", "백", "허", "남",
            "심", "노", "하", "곽", "성", "차", "주", "우", "구", "민",
            "진", "나", "지", "엄", "채", "원", "천", "방", "공", "현"
        };
        // Softened in-game distribution: common surnames are more frequent,
        // while still making the full pool accessible in long campaigns.
        private static readonly int[] Weights =
        {
            120, 90, 65, 45, 43, 32, 29, 27, 25, 24,
            21, 19, 18, 17, 16, 16, 15, 15, 12, 12,
            15, 13, 12, 11, 11, 10, 10, 10, 9, 9,
            8, 8, 8, 7, 7, 7, 6, 6, 6, 5,
            5, 5, 5, 4, 4, 4, 4, 3, 3, 3
        };
        private static readonly string[] GivenNames =
        {
            "도현", "민재", "준혁", "성민", "태윤", "지훈", "현우", "승현", "재영", "우진",
            "건우", "시윤", "정우", "민성", "재현", "태성", "준서", "성훈", "동현", "영민",
            "현준", "민규", "상현", "지환", "재민", "수현", "은성", "태훈", "승우", "도윤",
            "재윤", "민호", "건형", "태준", "시현", "유준", "승호", "진혁", "현성", "시원",
            "성준", "은우", "도겸", "현태", "준하", "지완", "재혁", "윤호", "규현", "하준",
            "강민", "유찬", "태민", "승찬", "동준", "현민", "연우", "시환", "재하", "건민",
            "민준", "준영", "태현", "우석", "진우", "현석", "성재", "재원", "승민", "정현",
            "상우", "건호", "시우", "동하", "현진", "재호", "준호", "성진", "동욱", "재성",
            "상민", "태식", "영철", "현수", "정훈", "기태", "재훈", "승범", "병호", "원석",
            "규민", "성호", "승재", "도훈", "성욱", "진호", "민석", "태호", "정민", "서준",
            "지호", "서진", "도원", "민혁", "준우", "성현", "태우", "지민", "현빈", "승준",
            "재준", "우빈", "건영", "시훈", "정호", "동민", "영준", "상도", "수민", "은준",
            "유성", "진영", "윤준", "규호", "하율", "강현", "연준", "서우", "원준", "찬우",
            "혁준", "기현", "호준", "도영", "민우", "준형", "성빈", "태영", "지현", "현호",
            "승혁", "재욱", "우현", "건희", "시온", "정원", "동훈", "영호", "상준", "수호",
            "은호", "유진", "진수", "윤재", "규성", "하민", "강준", "연호", "서현", "원우",
            "찬혁", "혁진", "기훈", "호진", "도빈", "민수", "준성", "성우", "태경", "지원",
            "현욱", "승원", "재석", "우찬", "건준", "시후", "정석", "동우", "영훈", "상혁",
            "수빈", "은찬", "유현", "진욱", "윤성", "규혁", "하람", "강우", "연혁", "서윤",
            "원진", "찬영", "혁우", "기석", "호민", "도형", "민영", "준석", "성원", "태원",
            "지혁", "현철", "승윤", "재형", "우영", "건율", "시준", "정혁", "동혁", "영환",
            "상훈", "수혁", "은혁", "유빈", "진원", "윤우", "규빈", "하진", "강혁", "연수",
            "서후", "원혁", "찬민", "혁민", "기호", "호영", "도준", "민기", "준수", "성규",
            "태환", "지후", "현승", "승규", "재빈", "우재", "건욱", "시형", "정수", "동규",
            "영현", "상호", "수한", "은결", "유민", "진성", "윤현", "규태", "하현", "강호",
            "연재", "서원", "원호", "찬호", "혁성", "기성", "호성", "도경", "민찬", "준희",
            "성환", "태욱", "지성", "현규", "승진", "재환", "우성", "건재", "시율", "정찬",
            "동건", "영진", "상욱", "수환", "은수", "유건", "진규", "윤석", "규원", "하온",
            "강윤", "연성", "서율", "원빈", "찬빈", "혁빈", "기영", "호찬", "도하", "민건",
            "준범", "성혁", "태혁", "지우", "현기", "승용", "재건", "우혁", "건혁", "시헌",
            "정빈", "동원", "영재", "상진", "수찬", "은재", "유승", "진현", "윤혁", "규진",
            "하윤", "강인", "연석", "서호", "원찬", "찬희", "혁찬", "기범", "호연", "도진",
            "민서", "준규", "성태", "태건", "지헌", "현웅", "승환", "재우", "우민", "건성",
            "시혁", "정욱", "동진", "영수", "상윤", "수완", "은율", "유혁", "진환", "윤빈",
            "규준", "하건", "강훈", "연진", "서한", "원영", "찬규", "혁재", "기윤", "호균",
            "도성", "민철", "준기", "성찬", "태양", "지율", "현영", "승철", "재권", "우준",
            "건하", "시웅", "정환", "동호", "영주", "상원", "수훈", "은현", "유환", "진민",
            "윤서", "규석", "하혁", "강진", "연규", "서찬", "원민", "찬용", "혁규", "기찬",
            "호석", "도찬", "민환", "준민", "성윤", "태진", "지한", "현혁", "승기", "재희",
            "우열", "건빈", "시영", "정규", "동수", "영욱", "상찬", "수범", "은서", "유한",
            "진태", "윤찬", "규완", "하원", "강재", "연민", "서혁", "원재", "찬현", "기민",
            "호빈", "도건", "민욱", "준태", "성철", "태한", "지오", "현건", "승태", "재규",
            "우형", "건태", "시찬", "정기", "동은", "영관", "상빈", "수인", "은빈", "유원",
            "진범", "윤규", "규환", "하빈", "강빈", "연훈", "서온", "원규", "찬준", "기용",
            "호재", "도혁", "민형", "준현", "성수", "태섭", "지수", "현담", "승연", "재찬",
            "우림", "건찬", "시완", "정용", "동영", "영규", "상규", "수진", "은규", "유호",
            "진후", "윤기", "규홍", "하성", "강찬", "연찬", "서빈", "원훈", "찬성", "기환",
            "호현", "도민", "민태", "준원", "성일", "태규", "지용", "현중", "승훈", "재홍",
            "우주", "건석", "정태", "동빈", "영우", "상철", "수원", "은석", "유석", "진한",
            "윤형", "규찬", "하훈", "강성", "연건", "서겸", "원현", "찬훈", "기웅", "호건"
        };

        private static readonly int TotalWeight=Weights.Sum();
        public static int SurnameCount=>Surnames.Length;
        public static int GivenNameCount=>GivenNames.Length;
        public static int CombinationCount=>SurnameCount*GivenNameCount;

        public static string NameAt(int index)
        {
            if(index<0||index>=CombinationCount)throw new ArgumentOutOfRangeException(nameof(index));
            return Surnames[index/GivenNameCount]+GivenNames[index%GivenNameCount];
        }

        private static string DrawSurname(GameRandom rng)
        {
            int draw=rng.Next(TotalWeight);
            for(int i=0;i<Surnames.Length;i++)
            {
                draw-=Weights[i];
                if(draw<0)return Surnames[i];
            }
            return Surnames[Surnames.Length-1];
        }

        // Reserves the chosen name in the caller's set atomically. Typical
        // draws need one attempt; bounded fallback avoids pathological retries.
        // A fixed surname preserves a legendary father's surname.
        public static string NextUnique(GameRandom rng,ISet<string> reserved,string family=null)
        {
            if(rng==null)throw new ArgumentNullException(nameof(rng));
            if(reserved==null)throw new ArgumentNullException(nameof(reserved));
            for(int attempt=0;attempt<64;attempt++)
            {
                string name=(family??DrawSurname(rng))+GivenNames[rng.Next(GivenNameCount)];
                if(reserved.Add(name))return name;
            }
            int count=family==null?CombinationCount:GivenNameCount;
            int start=rng.Next(count);
            for(int i=0;i<count;i++)
            {
                int index=(start+i)%count;
                string name=family==null?NameAt(index):family+GivenNames[index];
                if(reserved.Add(name))return name;
            }
            throw new InvalidOperationException("사용 가능한 한국어 이름 조합이 없습니다.");
        }
    }
}
