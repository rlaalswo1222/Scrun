using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Scrun.ConsoleOcr
{
    // backend/app/console_ocr/field.py의 규칙(라벨 종류·숫자 모양·쪼개진 숫자 합치기·짝짓기·판정). 숫자·낱말 목록은 원본 그대로.
    internal static class FieldRules
    {
        const RegexOptions Opt = RegexOptions.CultureInvariant;

        static readonly Dictionary<char, char> SegConfusion = new Dictionary<char, char>
        {
            ['S'] = '5', ['s'] = '5', ['O'] = '0', ['o'] = '0', ['D'] = '0', ['I'] = '1', ['l'] = '1', ['|'] = '1',
            ['B'] = '8', ['Z'] = '2', ['z'] = '2', ['G'] = '6', ['q'] = '9', [','] = '.',
        };
        // NUM.match(^…$), PLAIN_TIME.fullmatch, NUM_IN_TEXT·UNIT.fullmatch → \A…\z
        static readonly Regex Num = new Regex(@"^(?:\d{1,3}(?:[.:]\d{1,2}){0,2}|\d{1,3}\.\d{3})$", Opt);
        static readonly Regex PlainTime = new Regex(@"\A\d{4}\z", Opt);
        public const double WordScore = 0.8;

        static readonly string[] RateWords = { "KM/H", "KMH", "KPH", "MPH", "/KM", "/MIN", "/분", "MILE" };
        static readonly string[] DistWords = { "거리", "DISTANCE", "DIST", "KM" };
        static readonly string[] TimeWords = { "운동시간", "시간", "TIME", "MIN", "분" };
        static readonly string[] NotWorkoutTime = { "남은", "REMAIN", "LAP", "SPLIT", "구간" };
        static readonly string[] StrongOther = { "속도", "SPEED", "페이스", "PACE", "칼로리", "KCAL", "CAL", "경사", "INCLINE", "심박", "PULSE", "BPM", "와트", "WATT" };
        static readonly string[] OtherWords = StrongOther.Concat(new[] { "ELEV", "%", "HR", "LEVEL", "레벨" }).ToArray();
        public const int DetSide = 960;
        const double AmbiguousGap = 0.35;

        static readonly Regex Unit = new Regex(@"\A(?:KM|MIN|KCAL|KM/H|KPH|%|BPM|M|분)\z", Opt);
        static readonly Regex NumInText = new Regex(@"\A([A-Z가-힣/%]*)(\d{1,3}\.\d{3}|\d{1,3}(?:[.:]\d{1,2}){0,2})([A-Z가-힣/%]*)\z", Opt);
        static readonly Regex HasLabelChar = new Regex(@"[A-Z가-힣%/]", Opt);
        static readonly Regex OnlyNumChars = new Regex(@"\A[\d.:]+\z", Opt);
        static readonly Regex Km = new Regex(@"\A\d{1,3}\.\d{1,3}\z", Opt);
        static readonly Regex RuleDist = new Regex(@"\A\d{1,3}\.\d\d\z", Opt);
        static readonly Regex Dots = new Regex(@"[.:]", Opt);
        static readonly Regex NonDigit = new Regex(@"\D", Opt);
        static readonly Regex Digit = new Regex(@"\d", Opt);

        static string Norm(string text) => PyText.Upper(PyText.RemoveSpaces(text));
        static bool AnyIn(string t, string[] words) => words.Any(w => t.Contains(w));

        // label_kind
        public static string LabelKind(string text)
        {
            string t = Norm(text);
            if (!HasLabelChar.IsMatch(t)) return null;
            if (AnyIn(t, RateWords) || AnyIn(t, StrongOther)) return "other";
            bool hasDist = AnyIn(t, DistWords), hasTime = AnyIn(t, TimeWords);
            if (hasTime && AnyIn(t.Replace("ELAPSED", ""), NotWorkoutTime)) return "other";
            if (hasDist && hasTime) return null;
            if (hasDist) return "distance";
            if (hasTime) return "time";
            if (AnyIn(t, OtherWords)) return "other";
            return null;
        }

        // parse_time
        public static int? ParseTime(string s, bool plainOk = false)
        {
            if (plainOk && PlainTime.IsMatch(s))
            {
                int m = PyText.Int(s.Substring(0, s.Length - 2)), sec = PyText.Int(s.Substring(s.Length - 2));
                return sec >= 60 ? (int?)null : m * 60 + sec;
            }
            var parts = Dots.Split(s);
            if (!parts.All(p => p.Length > 0 && p.All(PyText.IsDigit)) || parts.Length < 2 || parts.Length > 3
                || parts.Skip(1).Any(p => p.Length != 2))
                return null;
            var v = parts.Select(PyText.Int).ToArray();
            if (v.Skip(1).Any(x => x >= 60)) return null;
            return v.Length == 3 ? v[0] * 3600 + v[1] * 60 + v[2] : v[0] * 60 + v[1];
        }

        // parse_km
        public static int? ParseKm(string s)
        {
            if (!Km.IsMatch(s)) return null;
            var digits = s.Replace(".", "");
            if (digits.Length > 0 && digits.All(c => c == '8')) return null;   // 꺼진 칸 잔상 "8.88"
            return (int)Math.Round(PyText.Float(s) * 1000, MidpointRounding.ToEven);
        }

        // ConsoleReader._is_word
        public static bool IsWord(Region reg)
        {
            string t = PyText.RemoveSpaces(reg.Rec);
            return reg.RecScore >= WordScore && !PyText.AnyDigit(t) && PyText.CountAlpha(t) >= 3;
        }

        static string Translate(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(SegConfusion.TryGetValue(c, out var r) ? r : c);
            return sb.ToString();
        }

        // ConsoleReader._number
        public static string Number(string text)
        {
            string t = PyText.RemoveSpaces(text);
            var digits = new List<int>();
            for (int i = 0; i < t.Length; i++) if (PyText.IsDigit(t[i])) digits.Add(i);
            if (LabelKind(t) == null && digits.Count > 0)
            {
                string fixedT = Translate(t);
                if (OnlyNumChars.IsMatch(fixedT)) t = fixedT;
            }
            else if (digits.Count > 0)
            {
                int a = digits[0], b = digits[digits.Count - 1] + 1;
                string core = Translate(t.Substring(a, b - a));
                if (OnlyNumChars.IsMatch(core)) t = t.Substring(0, a) + core + t.Substring(b);
            }
            var m = NumInText.Match(PyText.Upper(t));
            if (!m.Success) return null;
            string affix = m.Groups[1].Value + m.Groups[3].Value;
            if (affix.Length > 0 && LabelKind(affix) == null && !Unit.IsMatch(affix)) return null;
            return m.Groups[2].Value;
        }

        public static bool NumMatch(string s) => Num.IsMatch(s);
        public static bool PlainTimeMatch(string s) => PlainTime.IsMatch(s);

        static bool Numeric(Region r) => r.Kind == null && Digit.IsMatch(r.Rec);

        static List<Region> SortByX(IEnumerable<Region> regs) => regs.OrderBy(r => (double)r.X0).ToList();   // 안정 정렬

        // merge_split
        public static List<Region> MergeSplit(List<Region> input)
        {
            var regs = SortByX(input);
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < regs.Count && !changed; i++)
                {
                    var a = regs[i];
                    if (!Numeric(a)) continue;
                    double ax0 = a.X0, ay0 = a.Y0, ax1 = a.X1, ay1 = a.Y1;
                    for (int j = i + 1; j < regs.Count; j++)
                    {
                        var b = regs[j];
                        if (!Numeric(b)) continue;
                        double bx0 = b.X0, by0 = b.Y0, bx1 = b.X1, by1 = b.Y1;
                        double h = Math.Min(ay1 - ay0, by1 - by0);
                        double yover = Math.Min(ay1, by1) - Math.Max(ay0, by0);
                        string aEnd = a.Rec.TrimEnd(), bStart = b.Rec.TrimStart();
                        string aLast = aEnd.Length > 0 ? aEnd.Substring(aEnd.Length - 1) : "";
                        string bFirst = bStart.Length > 0 ? bStart.Substring(0, 1) : "";
                        bool split = ".:".Contains(aLast) || ".:".Contains(bFirst)   // 파이썬 "" in ".:"도 참
                                     || NonDigit.Replace(a.Rec, "").Length == 1 || NonDigit.Replace(b.Rec, "").Length == 1;
                        double gapX = bx0 - ax1;
                        if (split && yover >= 0.6 * h && -0.2 * h <= gapX && gapX <= 0.6 * h)
                        {
                            float x0 = (float)Math.Min(ax0, bx0), y0 = (float)Math.Min(ay0, by0);
                            float x1 = (float)Math.Max(ax1, bx1), y1 = (float)Math.Max(ay1, by1);
                            var m = new Region(new[] { x0, y0, x1, y0, x1, y1, x0, y1 }, a.Rec + b.Rec, Math.Min(a.RecScore, b.RecScore));
                            var rest = regs.Where(r => !ReferenceEquals(r, a) && !ReferenceEquals(r, b)).ToList();
                            rest.Add(m);
                            regs = SortByX(rest);
                            changed = true;
                            break;
                        }
                    }
                }
            }
            return regs;
        }

        struct Cand : IComparable<Cand>
        {
            public double Gap;
            public int Li, Ni;
            public string Way;

            public int CompareTo(Cand o)   // 파이썬 튜플 비교(gap, li, ni, way)
            {
                int c = Gap.CompareTo(o.Gap);
                if (c != 0) return c;
                c = Li.CompareTo(o.Li);
                if (c != 0) return c;
                c = Ni.CompareTo(o.Ni);
                return c != 0 ? c : string.CompareOrdinal(Way, o.Way);
            }
        }

        // pair
        public static void Pair(List<Region> labels, List<Region> nums)
        {
            var cands = new List<Cand>();
            for (int li = 0; li < labels.Count; li++)
            {
                var L = labels[li];
                double lx0 = L.X0, ly0 = L.Y0, lx1 = L.X1, ly1 = L.Y1;
                double lcx = (lx0 + lx1) / 2, lcy = (ly0 + ly1) / 2;
                for (int ni = 0; ni < nums.Count; ni++)
                {
                    var N = nums[ni];
                    double nx0 = N.X0, ny0 = N.Y0, nx1 = N.X1, ny1 = N.Y1;
                    double h = Math.Max(1.0, ny1 - ny0);
                    bool xover = Math.Min(lx1, nx1 + h) - Math.Max(lx0, nx0 - h) > 0;
                    bool yover = Math.Min(ly1, ny1) - Math.Max(ly0, ny0) > 0;
                    double gap;
                    string way;
                    if (xover && ly1 <= ny0 + h * 0.3) { gap = (ny0 - ly1) / h; way = "above"; }
                    else if (xover && ly0 >= ny1 - h * 0.3) { gap = (ly0 - ny1) / h; way = "below"; }
                    else if (yover && lx1 <= nx0 + h * 0.3) { gap = (nx0 - lx1) / h; way = "left"; }
                    else if (yover && lx0 >= nx1 - h * 0.3 && (lx0 - nx1) / h <= 0.6 && Unit.IsMatch(Norm(L.Rec)))
                    { gap = (lx0 - nx1) / h + 0.5; way = "unit"; }
                    else continue;
                    gap += way == "above" || way == "below"
                        ? Math.Abs(lcx - (nx0 + nx1) / 2) / h * 0.15
                        : Math.Abs(lcy - (ny0 + ny1) / 2) / h * 0.15;
                    if (gap <= 2.5) cands.Add(new Cand { Gap = gap, Li = li, Ni = ni, Way = way });
                }
            }

            // 서로 가장 가까운 짝들의 방향으로 이 계기판의 라벨 방향을 정함(분명할 때만). min()은 같으면 먼저 나온 것
            var bestL = new Dictionary<int, int>();
            var bestN = new Dictionary<int, int>();
            for (int c = 0; c < cands.Count; c++)
            {
                if (!bestL.TryGetValue(cands[c].Li, out int bl) || cands[c].Gap < cands[bl].Gap) bestL[cands[c].Li] = c;
                if (!bestN.TryGetValue(cands[c].Ni, out int bn) || cands[c].Gap < cands[bn].Gap) bestN[cands[c].Ni] = c;
            }
            var ways = new Dictionary<string, int>();
            foreach (var kv in bestL)
            {
                var c = cands[kv.Value];
                if (bestN.TryGetValue(c.Ni, out int bn) && bn == kv.Value && c.Way != "unit")
                    ways[c.Way] = ways.TryGetValue(c.Way, out int k) ? k + 1 : 1;
            }
            if (ways.Count > 0)
            {
                // most_common(1): 같은 수면 고르는 순서가 결과를 바꾸지 않음(같으면 아래 0.6 조건을 못 넘음)
                var top = ways.OrderByDescending(kv => kv.Value).First();
                string way = top.Key;
                int n = top.Value;
                if (n >= 2 && n >= 0.6 * ways.Values.Sum())
                {
                    var majorL = new HashSet<int>(cands.Where(c => c.Way == way).Select(c => c.Li));
                    var majorN = new HashSet<int>(cands.Where(c => c.Way == way).Select(c => c.Ni));
                    cands = cands.Where(c => c.Way == way || c.Way == "unit" || (!majorL.Contains(c.Li) && !majorN.Contains(c.Ni))).ToList();
                }
            }

            var gaps = new Dictionary<(int, int), double>();
            foreach (var c in cands) gaps[(c.Li, c.Ni)] = c.Gap;

            bool Rivals(double g, double gap) => g - gap < AmbiguousGap && g <= gap * 2 + 0.1;
            bool ClaimedElsewhere(double g, IEnumerable<double> others) => others.Any(g2 => g2 < g - AmbiguousGap || (g2 < g && !Rivals(g, g2)));

            var usedL = new HashSet<int>();
            var usedN = new HashSet<int>();
            var sorted = new List<Cand>(cands);
            sorted.Sort();
            foreach (var c in sorted)
            {
                int li = c.Li, ni = c.Ni;
                double gap = c.Gap;
                if (usedL.Contains(li) || usedN.Contains(ni)) continue;
                usedL.Add(li);
                usedN.Add(ni);
                string kind = labels[li].Kind;
                bool rivalLabel = gaps.Any(kv => kv.Key.Item2 == ni && kv.Key.Item1 != li && labels[kv.Key.Item1].Kind != kind
                                                  && Rivals(kv.Value, gap)
                                                  && !ClaimedElsewhere(kv.Value, gaps.Where(o => o.Key.Item1 == kv.Key.Item1 && o.Key.Item2 != ni).Select(o => o.Value)));
                bool rivalNum = gaps.Any(kv => kv.Key.Item1 == li && kv.Key.Item2 != ni && Rivals(kv.Value, gap)
                                                && !ClaimedElsewhere(kv.Value, gaps.Where(o => o.Key.Item2 == kv.Key.Item2 && o.Key.Item1 != li).Select(o => o.Value)));
                if (rivalLabel || rivalNum) { nums[ni].Name = "ambiguous"; nums[ni].How = "label"; }
                else { nums[ni].Name = kind; nums[ni].How = "label"; }
            }
        }

        // decide
        public static PhotoRead Decide(List<Region> regs)
        {
            (int? v, string why) Pick(string name, bool time)
            {
                var cands = regs.Where(r => r.Name == name && !string.IsNullOrEmpty(r.Number)).ToList();
                var labeled = cands.Where(r => r.How == "label").ToList();
                var use = labeled.Count > 0 ? labeled : cands;   // 라벨로 정한 것이 있으면 규칙 후보는 버림
                var vals = new HashSet<int>();
                bool hasNone = false;
                foreach (var r in use)
                {
                    var parsed = new HashSet<int>();
                    foreach (var c in r.Cands)
                    {
                        int? p = time ? ParseTime(c, r.Agree) : ParseKm(c);
                        if (p.HasValue) parsed.Add(p.Value);
                    }
                    if (parsed.Count >= 2) hasNone = true;   // 한 칸을 두 읽기가 다르게 읽음 → 애매
                    else vals.UnionWith(parsed);
                }
                if (vals.Count == 1 && !hasNone) return (vals.First(), "");
                string why = $"{name} 후보 {use.Count}개" + (use.Count > 0 ? $"({string.Join(", ", use.Select(r => r.Number))})" : "");
                return (null, why);
            }
            var (d, whyD) = Pick("distance", false);
            var (t, whyT) = Pick("time", true);
            if (d == null || t == null)
                return new PhotoRead { Status = ReadStatus.UNREADABLE, DistanceM = d, DurationS = t, Why = string.Join(" · ", new[] { whyD, whyT }.Where(w => w.Length > 0)), Regions = regs };
            int dv = d.Value, tv = t.Value;
            if (!(0 < dv && dv <= 100_000 && 0 < tv && tv <= 6 * 3600 && 1 <= (double)dv / tv * 3.6 && (double)dv / tv * 3.6 <= 30))
                return new PhotoRead { Status = ReadStatus.UNREADABLE, DistanceM = d, DurationS = t, Why = $"거리·시간이 서로 안 맞음({dv} m, {tv} s)", Regions = regs };
            return new PhotoRead { Status = ReadStatus.READ, DistanceM = d, DurationS = t, Regions = regs };
        }
    }
}
