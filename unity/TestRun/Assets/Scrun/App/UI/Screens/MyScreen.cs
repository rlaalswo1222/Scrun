using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // H-01 마이 메인(계획 0049 → 0091 PR 5, 상준 프로토 12/03 my.js myMix). 아래 탭 "마이"의 첫 화면.
    //  - 위 "마이" + 설정 톱니(H-10)
    //  - 프로필 카드: 지금 러닝복 캐릭터·닉네임·Lv 알약·세트, 누적 인증 · 다음 레벨까지 + 막대. 누르면 H-04 레벨·러닝복
    //  - 목표와 인증: 이번 주 목표 칸(구슬·N일 남음, 없으면 "목표 정하기" → H-07), 인증 마크 칸(다음 임팩트까지)
    //  - 내 캐릭터: 러닝복(→ H-04), 임팩트(준비 중) / 설정: 프로필(H-11)·속도 재보정(H-09)·이어폰 상태·알림 · 공개 · 계정(H-10)
    // 보일 때마다 다시 받음(인증 직후 레벨이 바로 보이게): 처음만 스켈레톤, 그다음은 조용히(실패하면 지난 값 그대로).
    // 주간 목표는 못 받아도 나머지는 보여 줌(그 칸만 지난 값). 인증 마크 화면(H-06)·임팩트는 아직 없어 "준비 중"(계획 0049 정할 것 1 나)
    public sealed class MyScreen : AppScreen
    {
        Label name, levelPill, setName, xpTotal, xpNext, weeklyNum, weeklyOf, weeklyNone, weeklyFoot, marksNum, marksFoot;
        VisualElement set, xpFill, weeklyHas, weeklyOrbs, marksBar, marksFill, character, menu, outfitThumb;
        Label calibrationSub, methodValue, headphones, profileSub, outfitSub;
        Me me;
        Progress progress;
        WeeklyGoal weekly;
        CalibrationRecord calibration;
        bool loading, weeklyFailed;
        StateView state;
        FriendParts.Sheet sheet;

        protected override string Uxml => "UI/My";

        protected override void OnCreate()
        {
            name = Q<Label>("name");
            levelPill = Q<Label>("level-pill");
            setName = Q<Label>("set-name");
            xpTotal = Q<Label>("xp-total");
            xpNext = Q<Label>("xp-next");
            set = Q<VisualElement>("set");
            xpFill = Q<VisualElement>("xp-fill");
            weeklyHas = Q<VisualElement>("weekly-has");
            weeklyNum = Q<Label>("weekly-num");
            weeklyOf = Q<Label>("weekly-of");
            weeklyOrbs = Q<VisualElement>("weekly-orbs");
            weeklyNone = Q<Label>("weekly-none");
            weeklyFoot = Q<Label>("weekly-foot");
            marksNum = Q<Label>("marks-num");
            marksBar = Q<VisualElement>("marks-bar");
            marksFill = Q<VisualElement>("marks-fill");
            marksFoot = Q<Label>("marks-foot");
            character = Q<VisualElement>("character");
            menu = Q<VisualElement>("menu");

            Q<Button>("settings").clicked += OpenSettings;
            Q<Button>("profile").clicked += OpenLevels;
            Q<Button>("weekly").clicked += () => { if (CanPush) Nav.Push(new WeeklyGoalStatusScreen()); };
            Q<Button>("marks").clicked += OpenSoon; // H-06 인증 마크 화면은 아직 없음
            state = new StateView(Q<VisualElement>("state"), SkeletonKind.Profile, "내 정보를 불러오지 못했어요",
                                  Q<VisualElement>("profile"), Q<VisualElement>("tiles-block"));

            // 내 캐릭터
            var outfit = MyParts.IconRow(null, "러닝복", MyText.Wearing(null), null, OpenLevels);
            outfitThumb = new VisualElement { pickingMode = PickingMode.Ignore };
            outfitThumb.AddToClassList("my-ic-thumb");
            outfit.Q(className: "my-ic").Add(outfitThumb);
            outfitSub = outfit.Q<Label>(className: "my-row-sub");
            character.Add(outfit);
            character.Add(MyParts.IconRow("sparkles", "임팩트", MyText.ImpactSub, MyText.Soon, OpenSoon));
            MyParts.MarkLast(character);

            // 설정
            var profile = MyParts.IconRow("user", "프로필", "", null, () => { if (me != null && CanPush) Nav.Push(new ProfileEditScreen(me)); });
            profileSub = profile.Q<Label>(className: "my-row-sub");
            menu.Add(profile);
            var recal = MyParts.IconRow("gauge", "속도 재보정", MyText.LastCalibration(null), null,
                                        () => { if (CanPush) Nav.Push(new RecalibrateScreen()); });
            calibrationSub = recal.Q<Label>(className: "my-row-sub");
            menu.Add(recal);
            var ear = MyParts.IconRow("headphones", "이어폰", MyText.Headphones(HeadphoneStatus.NotConnected, null), null, null);
            headphones = ear.Q<Label>(className: "my-row-sub");
            menu.Add(ear);
            if (SpeedMethodPrefs.Available) // 계획 0060: 개발 빌드에서만, 달리기 속도 방식 비교 실험
            {
                var method = MyParts.IconRow("activity", MyText.SpeedMethodTitle, MyText.SpeedMethodSub,
                                             SpeedMethodPrefs.Name(SpeedMethodPrefs.Current), OpenSpeedMethod);
                methodValue = method.Q<Label>(className: "my-row-value");
                menu.Add(method);
            }
            menu.Add(MyParts.IconRow("bell", MyText.AppSettingsTitle, MyText.AppSettingsSub, null, OpenSettings));
            MyParts.MarkLast(menu);
            Render();
        }

        bool CanPush => Nav.Current == this && sheet?.Open != true;

        void OpenSettings()
        {
            if (CanPush) Nav.Push(new SettingsScreen());
        }

        void OpenLevels()
        {
            if (progress != null && CanPush) Nav.Push(new LevelScreen(progress));
        }

        void OpenSoon()
        {
            if (CanPush) sheet = MyParts.Soon(this);
        }

        // 세 방식 중 고르기. 지금 것엔 ✓, 고르면 저장하고 켜진 센서에도 바로(SpeedMethodPrefs.Set)
        void OpenSpeedMethod()
        {
            if (!CanPush) return;
            var cur = SpeedMethodPrefs.Current;
            sheet = new FriendParts.Sheet(Root);
            sheet.Body.Add(UiExtensions.Text(MyText.SpeedMethodTitle, "fr-sheet-title"));
            sheet.Info(MyText.SpeedMethodInfo);
            var methods = (SpeedMethod[])Enum.GetValues(typeof(SpeedMethod));
            sheet.Info(string.Join("\n", Array.ConvertAll(methods, m => $"{SpeedMethodPrefs.Name(m)}: {SpeedMethodPrefs.Describe(m)}")));
            foreach (var m in methods)
            {
                var pick = m;
                sheet.Button((m == cur ? "✓ " : "") + SpeedMethodPrefs.Name(m), m == cur ? "btn-primary" : "btn-ghost", () =>
                {
                    SpeedMethodPrefs.Set(pick);
                    if (methodValue != null) methodValue.text = SpeedMethodPrefs.Name(pick);
                    sheet.Close();
                }, "speed-method-" + (int)m);
            }
            sheet.Button("닫기", "btn-ghost", sheet.Close, "speed-method-close");
        }

        // 이어폰 상태는 구독하는 동안에만 정확(IHeadphones 주석) → 보이는 동안만 구독(설정 화면과 같음)
        protected internal override void OnShow()
        {
            try
            {
                Native.Headphones.Changed += OnHeadphones;
                OnHeadphones(Native.Headphones.Status);
            }
            catch (Exception e) { Debug.LogWarning("[마이] 이어폰 상태를 못 읽음: " + e.Message); }
            Load();
        }

        protected internal override void OnHide()
        {
            try { Native.Headphones.Changed -= OnHeadphones; }
            catch (Exception e) { Debug.LogWarning("[마이] 이어폰 구독을 못 뺌: " + e.Message); }
        }

        protected internal override bool OnBack()
        {
            if (sheet?.Open != true) return false;
            sheet.Close();
            return true;
        }

        void OnHeadphones(HeadphoneStatus s)
        {
            if (Root.panel == null) return;
            string device = null;
            try { device = Native.Headphones.DeviceName; } catch (Exception) { }
            headphones.text = MyText.Headphones(s, device);
        }

        async void Load()
        {
            if (loading) return;
            loading = true;
            Me gotMe = null;
            Progress gotProgress = null;
            CalibrationRecord gotCal = null;
            WeeklyGoal gotWeekly = null;
            Func<Task> work = async () =>
            {
                // 넷은 서로 기다릴 필요가 없어 같이 보냄. 주간 목표는 못 받아도 나머지는 그림(그 칸만 지난 값)
                var meTask = Api.Users.MeAsync();
                var progressTask = Api.Users.ProgressAsync();
                var calTask = Api.Users.GetCalibrationAsync();
                var weeklyTask = WeeklyOrNull();
                await Task.WhenAll(meTask, progressTask, calTask, weeklyTask);
                (gotMe, gotProgress, gotCal, gotWeekly) = (meTask.Result, progressTask.Result, calTask.Result, weeklyTask.Result);
            };
            // 앱을 다시 켰을 때: 지난 응답(캐시)으로 먼저 그림(계획 0074 A). 내 정보가 있어야 그림(나머지는 비어도 됨)
            if (me == null && Api.Users.CachedMe() is Me cachedMe)
                Apply(cachedMe, Api.Users.CachedProgress(), Api.Users.CachedCalibration(), Api.Users.CachedWeeklyGoal());
            // 처음만 스켈레톤(실패하면 그 자리에, 설정 줄은 그대로), 다시 보일 때는 조용히(실패하면 지난 값 그대로)
            bool ok = await Feedback.Load(state, me != null, work, Load);
            loading = false;
            if (!ok || Root.panel == null) return;
            weeklyFailed = gotWeekly == null && weekly == null;
            Apply(gotMe, gotProgress, gotCal, gotWeekly ?? weekly);
        }

        static async Task<WeeklyGoal> WeeklyOrNull()
        {
            try { return await Api.Users.GetWeeklyGoalAsync(); }
            catch (ApiException e) when (e.Failure != ApiFailure.NotLoggedIn)
            {
                Debug.LogWarning("[마이] 주간 목표를 못 받음(지난 값으로): " + e.Message);
                return null;
            }
        }

        internal void Apply(Me gotMe, Progress gotProgress, CalibrationRecord gotCal, WeeklyGoal gotWeekly)
        {
            me = gotMe;
            progress = gotProgress;
            calibration = gotCal;
            weekly = gotWeekly;
            Render();
        }

        void Render()
        {
            var p = progress;
            name.text = me?.Nickname ?? "";
            profileSub.text = me?.Nickname ?? "";
            levelPill.text = MyText.Level(p?.Level ?? 1);
            setName.text = MyText.Outfit(p?.OutfitStage ?? 1);
            xpTotal.text = MyText.XpTotal(p);
            xpNext.text = p == null ? "" : MyText.XpNext(p);
            xpFill.style.width = Length.Percent(Mathf.Max(3f, MyText.LevelProgress(p) * 100f));
            MyParts.SetOutfit(set, p?.OutfitStage ?? 1);
            MyParts.SetOutfit(outfitThumb, p?.OutfitStage ?? 1);
            outfitSub.text = MyText.Wearing(p);
            calibrationSub.text = MyText.LastCalibrationAgo(calibration?.CreatedAt, DateTime.UtcNow);

            // 이번 주 목표. weekly가 null이면 아직 모름(받는 중이거나 못 받음): "목표 없음"(TargetCount null)으로 보이지 않게 비움
            bool unknown = weekly == null;
            string done = MyText.WeeklyDone(weekly);
            weeklyHas.SetVisible(done != null);
            weeklyNone.SetVisible(done == null);
            weeklyNone.text = unknown ? "" : MyText.WeeklyNone;
            weeklyFoot.EnableInClassList("my-tile-foot--brand", done == null && !unknown);
            weeklyFoot.text = unknown ? (weeklyFailed ? MyText.WeeklyFailed : "") : done == null ? MyText.WeeklySet : MyText.WeeklyFoot(weekly);
            weeklyOrbs.Clear();
            if (done != null)
            {
                weeklyNum.text = done;
                weeklyOf.text = MyText.WeeklyOf(weekly);
                Orbs.Fill(weeklyOrbs, WeeklyGoalText.Dots(weekly), WeeklyGoalText.Filled(weekly), 14f);
            }

            // 인증 마크
            marksNum.text = Math.Max(0, p?.VerifiedCount ?? 0).ToString();
            var (bar, foot) = MyText.MarksProgress(p);
            marksBar.SetVisible(bar.HasValue);
            marksFill.style.width = Length.Percent(Mathf.Max(3f, (bar ?? 0f) * 100f));
            marksFoot.text = foot;
        }
    }

    // 마이 화면들이 같이 쓰는 줄·스위치·"준비 중" 시트. 모양은 My.uss(.my-…), 시트는 Friends.uss(FriendParts.Sheet)
    static class MyParts
    {
        // 제목 + 설명(없으면 null) + 오른쪽 값(없으면 꺾쇠). 누르면 onTap
        public static Button Row(string title, string sub, string value, Action onTap, bool chevron = true)
        {
            var row = new Button(() => onTap?.Invoke());
            row.AddToClassList("my-row");
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("my-row-text");
            text.Add(Label(title, "my-row-title"));
            if (sub != null) text.Add(Label(sub, "my-row-sub"));
            row.Add(text);
            if (value != null) row.Add(Label(value, "my-row-value"));
            if (chevron && onTap != null)
            {
                var chev = new VisualElement { pickingMode = PickingMode.Ignore };
                chev.AddToClassList("ui-chev"); // 흰 선 꺾쇠(Space.uss)
                chev.AddToClassList("my-row-chevron");
                row.Add(chev);
            }
            return row;
        }

        // 왼쪽 아이콘 칸 36(프로토 .my-ic) + Row. icon은 my-ic--{icon} 그림(null이면 빈 칸: 러닝복 썸네일 등을 넣음)
        public static Button IconRow(string icon, string title, string sub, string value, Action onTap)
        {
            var row = Row(title, sub, value, onTap);
            var ic = new VisualElement { pickingMode = PickingMode.Ignore };
            ic.AddToClassList("my-ic");
            if (icon != null)
            {
                ic.AddToClassList("my-ic--" + icon);
                var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
                glyph.AddToClassList("my-ic-glyph");
                ic.Add(glyph);
            }
            row.Insert(0, ic);
            return row;
        }

        // 러닝복 그림(우주 디자인, Space.uss .ui-outfit--N). 단계 1–6. 마이·레벨·D-08(RunReadyView)·E-13
        public static void SetOutfit(VisualElement art, int stage)
        {
            if (art == null) return;
            int s = Math.Max(1, Math.Min(MyText.LevelStartKm.Length, stage));
            for (int i = 1; i <= MyText.LevelStartKm.Length; i++) art.EnableInClassList("ui-outfit--" + i, i == s);
        }

        // 켜기·끄기 줄. locked면 스위치를 흐리게 하고 누르면 onLocked("준비 중")
        public static Button SwitchRow(string title, string sub, bool on, Action<bool> onChange, bool locked = false, Action onLocked = null)
        {
            var sw = Switch(on);
            if (locked) sw.AddToClassList("my-switch--locked");
            var row = Row(title, sub, locked ? MyText.Soon : null, () =>
            {
                if (locked) { onLocked?.Invoke(); return; }
                onChange?.Invoke(!sw.ClassListContains("my-switch--on"));
            }, chevron: false);
            row.Add(sw);
            return row;
        }

        public static VisualElement Switch(bool on)
        {
            var sw = new VisualElement { name = "switch", pickingMode = PickingMode.Ignore };
            sw.AddToClassList("my-switch");
            var knob = new VisualElement { pickingMode = PickingMode.Ignore };
            knob.AddToClassList("my-knob");
            sw.Add(knob);
            SetSwitch(sw, on);
            return sw;
        }

        public static void SetSwitch(VisualElement sw, bool on) => sw.EnableInClassList("my-switch--on", on);

        public static void MarkLast(VisualElement group)
        {
            for (int i = 0; i < group.childCount; i++) group[i].EnableInClassList("my-row--last", i == group.childCount - 1);
        }

        public static VisualElement Group(VisualElement parent, string section = null)
        {
            if (section != null) parent.Add(Label(section, "my-section"));
            var g = new VisualElement();
            g.AddToClassList("my-group");
            parent.Add(g);
            return g;
        }

        // 아직 없는 기능(계획 0049 정할 것 1 나)
        public static FriendParts.Sheet Soon(AppScreen screen)
        {
            var sheet = new FriendParts.Sheet(screen.Root);
            sheet.Body.Add(UiExtensions.Text(MyText.SoonTitle, "fr-sheet-title"));
            sheet.Info(MyText.SoonBody);
            sheet.Button("닫기", "btn-ghost", sheet.Close, "soon-close");
            return sheet;
        }

        static Label Label(string text, string cls)
        {
            var l = UiExtensions.Text(text, cls);
            l.pickingMode = PickingMode.Ignore;
            return l;
        }
    }
}
