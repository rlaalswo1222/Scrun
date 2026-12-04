using NUnit.Framework;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 한글 줄바꿈을 띄어쓰기에서만(계획 0093 5번): 단어 안 글자 사이에 WORD JOINER(앱 뿌리에서만, 테스트 화면은 그대로)
    public class KoreanLineBreakTests
    {
        const string J = "\u2060";

        [Test]
        public void KeepJoinsInsideWordsOnly()
        {
            Assert.AreEqual("반" + J + "영" + J + "되" + J + "지 않" + J + "아" + J + "요" + J + ".",KoreanLineBreak.Keep("반영되지 않아요."),
                "글자 사이·한글 뒤 마침표엔 WJ, 띄어쓰기는 그대로");
            Assert.AreEqual("3" + J + "회", KoreanLineBreak.Keep("3회"), "숫자와 한글도 한 단어");
            Assert.AreEqual("6.8km" + J + "를", KoreanLineBreak.Keep("6.8km를"), "영문·숫자끼리는 그대로(원래도 안 끊김)");
            Assert.AreEqual("km/h", KoreanLineBreak.Keep("km/h"));
            string ascii = "Lv.2 9:30";
            Assert.AreSame(ascii, KoreanLineBreak.Keep(ascii), "넣을 게 없으면 같은 문자열(할당 없음)");
            Assert.AreEqual("가" + J + "나", KoreanLineBreak.Keep("가" + J + "나"), "두 번 걸어도 같음");
            string longName = "아주긴닉네임을쓰는러너친구야";
            Assert.AreSame(longName, KoreanLineBreak.Keep(longName), "12글자보다 긴 덩어리는 그대로(칸이 좁으면 넘치지 않고 줄이 바뀜)");
            Assert.AreEqual("긴" + J + "말 " + longName, KoreanLineBreak.Keep("긴말 " + longName), "덩어리마다 따로 판단");
            Assert.IsNull(KoreanLineBreak.Keep(null));
            Assert.AreEqual("", KoreanLineBreak.Keep(""));
        }

        [Test]
        public void ApplyJoinsLabelsAndSkipsInputs()
        {
            var label = new Label("인증하지 않은 기록");
            KoreanLineBreak.Apply(label);
            Assert.AreEqual(KoreanLineBreak.Keep("인증하지 않은 기록"), label.text);
            KoreanLineBreak.Apply(label);
            Assert.AreEqual(KoreanLineBreak.Keep("인증하지 않은 기록"), label.text, "두 번 걸어도 같음");

            var field = new TextField { value = "닉네임입력" };
            var inner = field.Q<TextElement>();
            KoreanLineBreak.Apply(inner);
            Assert.AreEqual("닉네임입력", field.value, "입력 칸은 안 건드림");
        }
    }
}
