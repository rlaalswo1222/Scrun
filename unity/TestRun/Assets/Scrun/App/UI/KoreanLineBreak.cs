using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 한글 줄바꿈을 띄어쓰기에서만(계획 0093 5번, CSS word-break: keep-all과 같은 뜻).
    // Unity 6.6 UI Toolkit 기본 글자 생성기(Advanced, ICU)는 한글을 글자 단위로 끊어 "반영되지 않 / 아요"처럼 단어 중간에서 줄이 바뀜(아이폰 12/04).
    // Standard 생성기의 한글 규칙(useModernHangulLineBreakingRules)은 Advanced가 안 읽고, 앱 전체를 Standard로 바꾸면 우리 폰트로는 글자가
    // 다 안 그려짐(DrawText NullReferenceException, 에디터 12/04) → 단어 안 글자 사이에 WORD JOINER(U+2060, 폭 0, 그 자리에선 안 끊음)를 넣는다.
    // 그리는 글자만 바꾸는 TextElement.experimental.SetRenderedText는 줄바꿈 계산에 안 쓰여서(에디터 12/04 나란히 비교) .text 자체에 넣음
    // (앱 코드는 라벨 글자를 비었는지만 봄, WJ는 안 보임). 글자가 바뀌는 순간(ChangeEvent, 같은 프레임)과 새로 붙은 요소(매 프레임 훑기, 278개에 0.03ms)에 건다.
    // 이 뿌리 밖(EditMode 테스트 화면)은 안 건드려서 테스트가 읽는 글자는 그대로. 입력 칸·긴 덩어리는 건드리지 않음
    public static class KoreanLineBreak
    {
        const char WordJoiner = '⁠';
        const int MaxKeptWord = 12; // 이보다 긴 붙은 말(긴 닉네임 등)은 그대로 둬서 칸이 좁으면 글자 단위로라도 줄이 바뀌게(넘침 방지)
        static readonly ConditionalWeakTable<TextElement, string> done = new ConditionalWeakTable<TextElement, string>();

        static bool IsHangul(char c) =>
            (c >= '가' && c <= '힣') || (c >= 'ᄀ' && c <= 'ᇿ') || (c >= '㄰' && c <= '㆏');

        // 띄어쓰기 없이 붙은 두 글자 중 하나가 한글이면 그 사이에 WJ("3회"·"6.8km를"도 안 끊음). 넣을 게 없으면 같은 문자열을 그대로 돌려줌.
        // 한 덩어리(띄어쓰기 사이)가 MaxKeptWord 글자보다 길면 그 덩어리는 건드리지 않음
        public static string Keep(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            StringBuilder sb = null;
            int wordEnd = -1; bool keepWord = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (i > wordEnd && !char.IsWhiteSpace(c))
                {
                    wordEnd = i; int letters = 0;
                    while (wordEnd + 1 < s.Length && !char.IsWhiteSpace(s[wordEnd + 1])) wordEnd++;
                    for (int k = i; k <= wordEnd; k++) if (s[k] != WordJoiner) letters++;
                    keepWord = letters <= MaxKeptWord;
                }
                if (keepWord && i < wordEnd)
                {
                    char n = s[i + 1];
                    bool join = c != WordJoiner && n != WordJoiner && !char.IsHighSurrogate(c) && (IsHangul(c) || IsHangul(n));
                    if (join)
                    {
                        if (sb == null) sb = new StringBuilder(s, 0, i, s.Length * 2);
                        sb.Append(c).Append(WordJoiner);
                        continue;
                    }
                }
                sb?.Append(c);
            }
            return sb == null ? s : sb.ToString();
        }

        static VisualElement installed;

        // 앱 패널 뿌리에 한 번(AppRoot, 다시 켜져 같은 뿌리면 그대로)
        public static void Install(VisualElement root)
        {
            if (ReferenceEquals(installed, root)) return;
            installed = root;
            root.RegisterCallback<ChangeEvent<string>>(e => { if (e.target is TextElement t) Apply(t); }, TrickleDown.TrickleDown);
            root.schedule.Execute(() => Scan(root)).Every(0);
        }

        internal static void Apply(TextElement t)
        {
            string text = t.text;
            if (done.TryGetValue(t, out var last) && ReferenceEquals(last, text)) return;
            done.AddOrUpdate(t, text);
            if (IsInput(t)) return;
            string kept = Keep(text);
            if (ReferenceEquals(kept, text)) return;
            ((INotifyValueChanged<string>)t).SetValueWithoutNotify(kept); // 알림 없이(다시 ChangeEvent가 돌지 않게)
            done.AddOrUpdate(t, t.text);
        }

        // 글자 입력 칸(TextField·IntegerField 등 TextInputBaseField 모두) 안의 글자는 사용자가 친 값이라 안 건드림
        static bool IsInput(VisualElement e)
        {
            for (var p = e.hierarchy.parent; p != null; p = p.hierarchy.parent)
                if (p.ClassListContains(TextInputBaseField<string>.ussClassName)) return true;
            return false;
        }

        static void Scan(VisualElement e)
        {
            if (e is TextElement t) Apply(t);
            int n = e.hierarchy.childCount;
            for (int i = 0; i < n; i++) Scan(e.hierarchy[i]);
        }
    }
}
