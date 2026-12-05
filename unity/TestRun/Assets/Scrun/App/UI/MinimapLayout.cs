using System;
using System.Collections.Generic;

namespace Scrun.App
{
    public enum MinimapKind { Person, Friend, Bot }

    // 미니맵에 찍을 러너 한 명(계획 0099). 위치는 한 바퀴 안 거리(m)
    public readonly struct MinimapRunner
    {
        public readonly string Name;
        public readonly float LapM;
        public readonly MinimapKind Kind;

        public MinimapRunner(string name, float lapM, MinimapKind kind)
        {
            Name = name;
            LapM = lapM;
            Kind = kind;
        }
    }

    // 지도 밖 가장자리에 보일 사람 한 명. 없으면 Index = −1
    public readonly struct MinimapEdge
    {
        public static readonly MinimapEdge None = new MinimapEdge(-1, 0f);
        public readonly int Index; // 입력 목록에서 몇 번째
        public readonly float Gap;  // 간격(m, 앞 +, 뒤 −)

        public MinimapEdge(int index, float gap)
        {
            Index = index;
            Gap = gap;
        }

        public bool Has => Index >= 0;
    }

    // 확대 미니맵(계획 0099)에 누구를 어디에 그리고 누구에게 이름표를 다는지. 그리기와 떼어 테스트한다.
    //   - 간격(Gap): 나에서 그 사람까지 코스를 따라 잰 거리, 앞 +, 뒤 −(반 바퀴까지)
    //   - 지도 범위(뒤 BehindM, 앞 AheadM, 끝에 Margin만큼 걸침) 안이면 지도에
    //   - 밖이면 앞·뒤 가장자리에 한 명씩: 가장 가까운 친구, 친구가 없으면 가장 가까운 사람(봇은 안 보임)
    //   - 내 화살표와 겹치는 가까운 사람은 길을 따라 앞뒤로 벌림(Shown). 앞뒤 순서는 그대로, 범위 끝은 넘기지 않음
    //   - 이름표: 친구, 바로 앞 한 명, 바로 뒤 한 명
    public sealed class MinimapLayout
    {
        public const float BehindRangeM = 70f, AheadRangeM = 230f;

        public struct Placed
        {
            public int Index;     // 입력 목록에서 몇 번째
            public float Gap;     // 진짜 간격(m)
            public float Shown;   // 그릴 자리 간격(m, 벌린 뒤)
            public bool HasLabel;
        }

        public float BehindM = BehindRangeM, AheadM = AheadRangeM;
        public float Margin = 10f;    // 범위 밖이어도 이만큼은 지도 끝에 걸쳐 그림
        public float MinM = 35f;      // 내 화살표에서 적어도 이만큼 떨어뜨려 그림
        public float SpreadM = 27f;   // 그린 점끼리 적어도 이만큼

        public readonly List<Placed> OnMap = new List<Placed>();
        public MinimapEdge EdgeAhead = MinimapEdge.None, EdgeBehind = MinimapEdge.None;

        readonly List<int> side = new List<int>();
        readonly List<float> gaps = new List<float>();
        readonly Comparison<int> nearerFirst;

        public MinimapLayout()
        {
            // 가까운 순, 같으면 입력 순서(프레임마다 순서가 바뀌어 겹친 점이 깜빡이지 않게). 매 프레임 새 델리게이트를 안 만들게 한 번만
            nearerFirst = (a, b) =>
            {
                int c = Math.Abs(gaps[a]).CompareTo(Math.Abs(gaps[b]));
                return c != 0 ? c : a.CompareTo(b);
            };
        }

        bool InView(float gap) => gap <= AheadM + Margin && gap >= -(BehindM + Margin);

        public void Place(float meLapM, float lapM, IReadOnlyList<MinimapRunner> runners)
        {
            OnMap.Clear();
            EdgeAhead = EdgeBehind = MinimapEdge.None;
            gaps.Clear();
            if (runners == null || lapM <= 0f) return;

            int ahead1 = -1, behind1 = -1;
            MinimapEdge friendAhead = MinimapEdge.None, friendBehind = MinimapEdge.None;
            MinimapEdge personAhead = MinimapEdge.None, personBehind = MinimapEdge.None;
            for (int i = 0; i < runners.Count; i++)
            {
                float g = LoopMath.Delta(meLapM, runners[i].LapM, lapM);
                gaps.Add(g);
                if (InView(g))
                {
                    if (g >= 0f && (ahead1 < 0 || g < gaps[ahead1])) ahead1 = i;
                    if (g < 0f && (behind1 < 0 || g > gaps[behind1])) behind1 = i;
                    continue;
                }
                var kind = runners[i].Kind;
                if (kind == MinimapKind.Bot) continue;
                if (g > 0f)
                {
                    Nearer(ref personAhead, i, g);
                    if (kind == MinimapKind.Friend) Nearer(ref friendAhead, i, g);
                }
                else
                {
                    Nearer(ref personBehind, i, g);
                    if (kind == MinimapKind.Friend) Nearer(ref friendBehind, i, g);
                }
            }
            EdgeAhead = friendAhead.Has ? friendAhead : personAhead;
            EdgeBehind = friendBehind.Has ? friendBehind : personBehind;

            Spread(runners, +1, ahead1, behind1);
            Spread(runners, -1, ahead1, behind1);
        }

        static void Nearer(ref MinimapEdge best, int index, float gap)
        {
            if (!best.Has || Math.Abs(gap) < Math.Abs(best.Gap)) best = new MinimapEdge(index, gap);
        }

        // 한쪽(앞 +1, 뒤 −1)의 지도 안 사람을 가까운 순으로 벌림. 범위 끝까지만 밀고(많이 몰리면 끝에서 겹침), 원래 끝 너머면 제자리
        void Spread(IReadOnlyList<MinimapRunner> runners, int sign, int ahead1, int behind1)
        {
            side.Clear();
            for (int i = 0; i < gaps.Count; i++)
            {
                float g = gaps[i];
                if (InView(g) && (sign > 0 ? g >= 0f : g < 0f)) side.Add(i);
            }
            side.Sort(nearerFirst);
            float limit = sign > 0 ? AheadM : BehindM;
            float prev = -1f;
            for (int k = 0; k < side.Count; k++)
            {
                int i = side[k];
                float gap = Math.Abs(gaps[i]);
                float want = Math.Max(gap, prev < 0f ? MinM : prev + SpreadM);
                want = Math.Min(want, Math.Max(gap, limit));
                prev = want;
                OnMap.Add(new Placed
                {
                    Index = i,
                    Gap = gaps[i],
                    Shown = sign * want,
                    HasLabel = runners[i].Kind == MinimapKind.Friend || i == ahead1 || i == behind1,
                });
            }
        }

        // 이름표 글자: "지환 33m 앞"
        public static string LabelText(string name, float gap) => $"{name} {LoopMath.GapText(Math.Abs(gap), gap >= 0f)}";

        // 이름표 글자가 바뀌었는지 볼 열쇠: 보이는 미터 + 앞뒤(0.3 m 뒤 → 0.3 m 앞도 "0m 뒤" → "0m 앞"으로 바뀌게)
        public static int TextKey(float gap) => (int)Math.Round(Math.Abs(gap)) * 2 + (gap >= 0f ? 0 : 1);
    }
}
