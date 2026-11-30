using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Scrun.ConsoleOcr
{
    // 파이썬 문자열 규칙을 C#에서 같게: str.isdigit(숫자 위첨자·동그라미 숫자도 참), str.isalpha(글자 단위 = 코드 포인트),
    // int()·float()(유니코드 십진 숫자도 받음), re의 \s 지우기·upper().
    internal static class PyText
    {
        static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.CultureInvariant);

        public static string RemoveSpaces(string s) => Spaces.Replace(s, "");

        // str.upper(). 인식 사전(한국어 PP-OCRv5) 글자는 길이가 바뀌는 대문자(ß 등)가 없음(11/30 확인)
        public static string Upper(string s) => s.ToUpperInvariant();

        // str.isdigit: 십진 숫자(Nd) + Numeric_Type=Digit(², ③, ➊ 등). 서로게이트 반쪽은 거짓
        public static bool IsDigit(char c)
        {
            if (char.IsDigit(c)) return true;
            int v = c;
            return v == 0x00B2 || v == 0x00B3 || v == 0x00B9 || v == 0x2070 || (v >= 0x2074 && v <= 0x2079)
                   || (v >= 0x2080 && v <= 0x2089) || (v >= 0x2460 && v <= 0x2468) || (v >= 0x2474 && v <= 0x247C)
                   || (v >= 0x2488 && v <= 0x2490) || v == 0x24EA || (v >= 0x24F5 && v <= 0x24FD) || v == 0x24FF
                   || (v >= 0x2776 && v <= 0x277E) || (v >= 0x2780 && v <= 0x2788) || (v >= 0x278A && v <= 0x2792);
        }

        public static bool AnyDigit(string s)
        {
            foreach (char c in s) if (IsDigit(c)) return true;
            return false;
        }

        // sum(ch.isalpha() for ch in s): 서로게이트 쌍은 한 글자
        public static int CountAlpha(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    if (char.IsLetter(s, i)) n++;
                    i++;
                    continue;
                }
                if (char.IsLetter(s[i])) n++;
            }
            return n;
        }

        // 유니코드 십진 숫자(\d가 맞춘 것) → ASCII. int('०') == 0처럼
        public static string AsciiDigits(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c >= '0' && c <= '9') sb.Append(c);
                else if (char.GetUnicodeCategory(c) == UnicodeCategory.DecimalDigitNumber)
                    sb.Append((char)('0' + (int)char.GetNumericValue(c)));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static int Int(string s) => int.Parse(AsciiDigits(s), NumberStyles.None, CultureInfo.InvariantCulture);

        public static double Float(string s) => double.Parse(AsciiDigits(s), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }
}
