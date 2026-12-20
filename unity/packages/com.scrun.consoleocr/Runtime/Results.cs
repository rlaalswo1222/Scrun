using System.Collections.Generic;

namespace Scrun.ConsoleOcr
{
    // backend app/core/ocr.py ReadStatus와 같은 이름(서버 값과 그대로 비교·전송)
    public enum ReadStatus
    {
        READ,         // 거리·시간을 읽음
        UNREADABLE,   // 이번 사진으로는 못 읽음 → 다시 찍기
        UNSUPPORTED,  // 읽을 수 없는 계기판. 서버 진짜 엔진도 이 값을 내지 않음(가짜 엔진만) — 자리만 맞춤
    }

    // 글자 영역 하나(field.Region). 좌표는 원본 사진 픽셀
    public sealed class Region
    {
        public float[] Box;              // 네 점 x0, y0, … (왼쪽 위부터 시계 방향)
        public string Rec;               // PP-OCRv5 인식 글자
        public double RecScore;
        public string Seg = "";          // YOLOX 7세그먼트 읽기(숫자 영역만)
        public string Kind;              // 라벨이면 distance·time·other, 아니면 null
        public string Number;            // 대표 숫자
        public List<string> Cands = new List<string>();
        public string Name;              // 짝지은 뒤 distance·time·other·ambiguous
        public string How = "";          // label·rule
        public bool Agree;               // 7세그먼트와 인식 글자가 같은 숫자열

        internal float X0, Y0, X1, Y1;   // rect(상자 최소·최대)

        internal Region(float[] box, string rec, double score)
        {
            Box = box;
            Rec = rec;
            RecScore = score;
            X0 = Y0 = float.MaxValue;
            X1 = Y1 = float.MinValue;
            for (int k = 0; k < box.Length / 2; k++)
            {
                if (box[k * 2] < X0) X0 = box[k * 2];
                if (box[k * 2] > X1) X1 = box[k * 2];
                if (box[k * 2 + 1] < Y0) Y0 = box[k * 2 + 1];
                if (box[k * 2 + 1] > Y1) Y1 = box[k * 2 + 1];
            }
        }
    }

    // 사진 한 장 결과(field.PhotoRead)
    public sealed class PhotoRead
    {
        public ReadStatus Status;
        public int? DistanceM;
        public int? DurationS;
        public string Why = "";
        public List<Region> Regions = new List<Region>();
        public ReadStats Stats;
    }

    // 단계별 시간(ConsoleReader.stats와 같은 뜻, 로그·성능 확인용)
    public sealed class ReadStats
    {
        public double TotalSeconds, DetSeconds, RecSeconds, SegSeconds;
        public int Boxes, Segs;
        // 메인 스레드를 막은 시간(ReadAsync: 모델 Schedule·결과 복사, Read: 모델 호출 전부). 화면이 끊기는 정도
        public double MainSeconds, MainMaxSeconds;
    }

    // 묶음(브래킷) 결과: pool.read_job → core.ocr.combine
    public sealed class ConsoleReadResult
    {
        public ReadStatus Status;
        public int? DistanceM;
        public int? DurationS;
        public bool NoPhotoOpened;           // 모든 사진을 못 엶(서버 BadPhoto) — 상태는 UNREADABLE(다시 찍기, 횟수 셈)
        public List<PhotoRead> Photos = new List<PhotoRead>();   // 읽은 사진만(같은 값 두 장이면 멈춤), 못 연 사진은 null
    }
}
