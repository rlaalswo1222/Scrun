using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 계획 0049(마이 탭 H-01·H-04·H-09·H-10·H-11): 글자, 화면 이름 칸, 프로필 저장 조건, 요청 모양
    public class MyTests
    {
        SynchronizationContext saved;
        FakeHttp http;
        UsersApi users;

        [SetUp]
        public void SetUp()
        {
            saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            http = new FakeHttp();
            var session = new Session(new MemorySecureStore());
            session.SetTokens("a", "r");
            users = new UsersApi(new ApiClient(http, session, () => "http://test"));
        }

        [TearDown]
        public void TearDown() => SynchronizationContext.SetSynchronizationContext(saved);

        static Progress Lv2 => new Progress { Level = 2, XpM = 4420, NextLevelAtM = 10000, NextLevelRemainingM = 5580, OutfitStage = 2, VerifiedCount = 3 };

        // ---- 글자 ----

        [Test]
        public void TotalsRoundDownAndRemainingRoundsUp()
        {
            Assert.AreEqual("4.4km", MyText.Km(4420));
            Assert.AreEqual("2.9km", MyText.Km(2999), "3.0km로 보이면 Lv.2가 된 것처럼 보임");
            Assert.AreEqual("0.0km", MyText.Km(-5));
            Assert.AreEqual("다음 레벨까지 5.6km", MyText.NextLevel(5580), "남은 거리는 올림");
            Assert.AreEqual("다음 레벨까지 0.1km", MyText.NextLevel(50), "50 m 남았는데 0.0km면 이미 된 것처럼 보임");
            Assert.AreEqual("러닝복을 모두 모았어요", MyText.NextLevel(null));
            Assert.AreEqual("누적 4.4km · 다음 레벨까지 5.6km", MyText.LevelLead(Lv2));
        }

        [Test]
        public void LevelRowsFollowTheBacklogThresholds()
        {
            Assert.AreEqual("Lv.1 · 기본 러닝복 (0km)", MyText.LevelRow(1));
            Assert.AreEqual("Lv.2 · 기능성 세트 (3km)", MyText.LevelRow(2));
            Assert.AreEqual("Lv.6 · 엘리트 세트 (100km)", MyText.LevelRow(6));
            Assert.AreEqual("엘리트 세트", MyText.Outfit(9), "Lv.6 뒤는 마지막 세트");
        }

        [Test]
        public void CalibrationDateInPhoneTimezone()
        {
            var seoul = TimeZoneInfo.CreateCustomTimeZone("KST", TimeSpan.FromHours(9), "KST", "KST");
            var at = new DateTime(2026, 10, 31, 16, 30, 0, DateTimeKind.Utc); // 서울 11/01(일) 01:30
            Assert.AreEqual("마지막 보정 11.01", MyText.LastCalibration(at, seoul));
            Assert.AreEqual("11.01 (일)", MyText.DateWithDay(at, seoul));
            Assert.AreEqual("아직 보정하지 않았어요", MyText.LastCalibration(null));
        }

        [Test]
        public void HeadphoneLine()
        {
            Assert.AreEqual("AirPods Pro 연결됨", MyText.Headphones(HeadphoneStatus.Connected, "AirPods Pro"));
            Assert.AreEqual("연결 안 됨", MyText.Headphones(HeadphoneStatus.NotConnected, null));
        }

        // ---- 화면 ----

        [Test]
        public void ScreensHaveEveryNamedElementAndCallNothingOnCreate()
        {
            var me = new Me { UserId = "u1", Nickname = "러너123", HeightCm = 170, WeightKg = 65 };
            AppScreen[] screens = { new MyScreen(), new ProfileEditScreen(me), new LevelScreen(Lv2), new RecalibrateScreen(), new SettingsScreen() };
            foreach (var s in screens) s.Create(null);
            Assert.That(http.Sent, Is.Empty, "서버는 보일 때(OnShow) 부름");
        }

        [Test]
        public void LevelScreenMarksTheCurrentSetAndLocksTheRest()
        {
            var s = new LevelScreen(Lv2);
            s.Create(null);
            Assert.IsTrue(s.Root.Q("level-2").ClassListContains("my-row--current"));
            Assert.IsFalse(s.Root.Q("level-1").ClassListContains("my-row--locked"));
            Assert.IsTrue(s.Root.Q("level-3").ClassListContains("my-row--locked"));
            Assert.IsNotNull(s.Root.Q("hero"));
            Assert.IsNull(s.Root.Q("complete"));
            Assert.IsFalse(s.Root.Q("foot").IsVisible(), "달리기 시작은 Lv.6 완성일 때만");
        }

        // 계획 0091 PR 5: H-05 Lv.6 완성(프로토 levels lv >= 6). 배지 프레임 문장·카드는 없음(서버 레벨이 6에서 끝남)
        [Test]
        public void LevelScreenShowsCompleteAtTheLastSet()
        {
            var lv6 = new Progress { Level = 6, XpM = 120000, NextLevelAtM = null, NextLevelRemainingM = null, OutfitStage = 6, VerifiedCount = 40 };
            var s = new LevelScreen(lv6);
            s.Create(null);
            Assert.IsNotNull(s.Root.Q("complete"));
            Assert.IsNull(s.Root.Q("hero"));
            Assert.AreEqual("엘리트 세트 완성!", s.Root.Q<Label>(className: "my-complete-title").text);
            Assert.AreEqual("러닝복 6세트를 모두 입었어요.", s.Root.Q<Label>(className: "my-complete-body").text);
            Assert.IsTrue(s.Root.Q("foot").IsVisible());
            Assert.AreEqual("달리기 시작", s.Root.Q<Button>("start").text);
            Assert.IsTrue(s.Root.Q("level-6").ClassListContains("my-row--current"));
        }

        // 계획 0091 PR 5: H-01 프로필 카드·칸·줄 글자(프로토 12/03 myMix)
        [Test]
        public void ProfileCardTilesAndRowsText()
        {
            Assert.AreEqual("누적 인증 4.4km", MyText.XpTotal(Lv2));
            Assert.AreEqual("Lv.3까지 <b>5.6km</b>", MyText.XpNext(Lv2));
            Assert.AreEqual("최고 레벨", MyText.XpNext(new Progress { Level = 6, XpM = 120000 }));
            Assert.AreEqual("Lv.2 기능성 세트 착용 중", MyText.Wearing(Lv2));
            // 막대: 이번 레벨(3 → 10 km) 안에서 4.42 km → (4420 − 3000) / 7000. 서버 경계가 있으면 그것으로
            Assert.AreEqual(1420f / 7000f, MyText.LevelProgress(Lv2), 1e-4f);
            var custom = new Progress { Level = 2, XpM = 4420, NextLevelAtM = 6000, LevelStartsM = new List<int> { 0, 4000, 6000 } };
            Assert.AreEqual(420f / 2000f, MyText.LevelProgress(custom), 1e-4f);
            Assert.AreEqual(1f, MyText.LevelProgress(new Progress { Level = 6, XpM = 120000 }), "마지막 레벨은 가득");
            Assert.AreEqual(0f, MyText.LevelProgress(null));

            var g = new WeeklyGoal { TargetCount = 3, DoneCount = 5, DaysLeft = 3 };
            Assert.AreEqual("3", MyText.WeeklyDone(g), "넘겨도 목표까지(프로토와 같음)");
            Assert.AreEqual("/3회", MyText.WeeklyOf(g));
            Assert.AreEqual("3일 남음", MyText.WeeklyFoot(g));
            Assert.AreEqual("다음 주부터 주 4회", MyText.WeeklyFoot(new WeeklyGoal { TargetCount = 3, NextTargetCount = 4 }));
            Assert.IsNull(MyText.WeeklyDone(new WeeklyGoal()), "목표 없음");
            Assert.IsNull(MyText.WeeklyDone(null));

            Assert.AreEqual(((float?)null, MyText.MarksNoImpacts), MyText.MarksProgress(Lv2), "서버 임팩트 목록이 비면 막대 없이");
            var withImpacts = new Progress { VerifiedCount = 3, Impacts = new List<Impact>
            {
                new Impact { ImpactId = "a", UnlockAtCount = 1, Unlocked = true },
                new Impact { ImpactId = "b", UnlockAtCount = 5 },
                new Impact { ImpactId = "c", UnlockAtCount = 10 },
            } };
            var (bar, foot) = MyText.MarksProgress(withImpacts);
            Assert.AreEqual(0.5f, bar.Value, 1e-4f, "1회 → 5회 사이 3회");
            Assert.AreEqual("다음 임팩트까지 2회", foot);
            withImpacts.VerifiedCount = 12;
            Assert.AreEqual(((float?)1f, "임팩트를 모두 해금했어요"), MyText.MarksProgress(withImpacts));

            var seoul = TimeZoneInfo.CreateCustomTimeZone("KST", TimeSpan.FromHours(9), "KST", "KST");
            var at = new DateTime(2026, 11, 13, 3, 0, 0, DateTimeKind.Utc); // 서울 11/13(금) 12:00
            Assert.AreEqual("마지막 보정 11.13 (금) · 21일 전", MyText.LastCalibrationAgo(at, new DateTime(2026, 12, 4, 3, 0, 0, DateTimeKind.Utc), seoul));
            Assert.AreEqual("마지막 보정 11.13 (금) · 오늘", MyText.LastCalibrationAgo(at, at.AddHours(5), seoul));
            Assert.AreEqual("아직 보정하지 않았어요", MyText.LastCalibrationAgo(null, at, seoul));
        }

        [Test]
        public void MyScreenShowsProfileTilesAndRows()
        {
            var s = new MyScreen();
            s.Create(null);
            var me = new Me { UserId = "u1", Nickname = "러너123" };
            s.Apply(me, Lv2, null, new WeeklyGoal { TargetCount = 3, DoneCount = 2, DaysLeft = 3 });
            Assert.AreEqual("러너123", s.Root.Q<Label>("name").text);
            Assert.AreEqual("Lv.2", s.Root.Q<Label>("level-pill").text);
            Assert.AreEqual("기능성 세트", s.Root.Q<Label>("set-name").text);
            Assert.IsTrue(s.Root.Q("set").ClassListContains("ui-outfit--2"));
            Assert.AreEqual("2", s.Root.Q<Label>("weekly-num").text);
            Assert.AreEqual(3, s.Root.Q("weekly-orbs").childCount);
            Assert.IsTrue(s.Root.Q("weekly-orbs")[1].ClassListContains("ui-orb--done"));
            Assert.IsTrue(s.Root.Q("weekly-orbs")[2].ClassListContains("ui-orb--next"));
            Assert.IsFalse(s.Root.Q("weekly-none").IsVisible());
            Assert.AreEqual("3", s.Root.Q<Label>("marks-num").text);
            Assert.IsFalse(s.Root.Q("marks-bar").IsVisible(), "임팩트 목록이 없으면 막대 없음");

            s.Apply(me, Lv2, null, new WeeklyGoal());
            Assert.IsTrue(s.Root.Q("weekly-none").IsVisible());
            Assert.AreEqual("목표 정하기", s.Root.Q<Label>("weekly-foot").text);
            Assert.IsTrue(s.Root.Q("weekly-foot").ClassListContains("my-tile-foot--brand"));

            s.Apply(me, Lv2, null, null);
            Assert.AreEqual("", s.Root.Q<Label>("weekly-none").text, "못 받은 것(null)은 목표 없음으로 보이지 않음");
            Assert.IsFalse(s.Root.Q("weekly-foot").ClassListContains("my-tile-foot--brand"));
            Assert.That(http.Sent, Is.Empty);
        }

        [Test]
        public void ProfileSaveTurnsOnOnlyWhenSomethingChanged()
        {
            var me = new Me { UserId = "u1", Nickname = "러너123", HeightCm = 170, WeightKg = 65 };
            var s = new ProfileEditScreen(me);
            s.Create(null);
            var submit = s.Root.Q<Button>("submit");
            Assert.IsFalse(submit.enabledSelf, "아무것도 안 바꿈");
            s.Root.Q<TextField>("height").value = "171";
            s.Refresh();
            Assert.IsTrue(submit.enabledSelf, "키만 바꿈(닉네임은 그대로라 확인 안 함)");
            s.Root.Q<TextField>("height").value = "90";
            s.Refresh();
            Assert.IsFalse(submit.enabledSelf, "범위 밖");
            s.Root.Q<TextField>("height").value = "170";
            s.Root.Q<TextField>("nickname").value = "새러너";
            s.Refresh();
            Assert.IsFalse(submit.enabledSelf, "새 닉네임은 서버 확인 전엔 저장 못 함");
        }

        [Test]
        public void EmptyBodyFieldSaysWhySaveIsOff()
        {
            Assert.IsNull(ProfileForm.BodyMessage("", "65", show: false), "칸을 벗어나기 전엔 조용히");
            Assert.AreEqual("키와 몸무게를 모두 적어 주세요", ProfileForm.BodyMessage("", "65", show: true));
            StringAssert.StartsWith("키는", ProfileForm.BodyMessage("90", "65", show: true));
            Assert.IsNull(ProfileForm.BodyMessage("170", "65", show: true));
            Assert.IsFalse(ProfileForm.BodyFilled("", "65"));
        }

        [Test]
        public void FeedSwitchIsLockedUntilSettingsLoad()
        {
            var s = new SettingsScreen();
            s.Create(null);
            var sw = s.Root.Q("feed-share").Q("switch");
            Assert.IsTrue(sw.ClassListContains("my-switch--locked"), "서버 값을 받기 전엔 켜짐·꺼짐을 보이지 않음");
            Assert.IsFalse(sw.ClassListContains("my-switch--on"));
        }

        // ---- 계정 삭제(계획 0058) ----

        [Test]
        public void DeleteAccountAsksOnceWithWhatGoesAway()
        {
            var s = new SettingsScreen();
            s.Create(null);
            s.AskDelete();
            var sheet = s.Root.Q("fr-sheet");
            Assert.IsNotNull(sheet, "확인 시트 한 번(정할 것 3 가)");
            var texts = sheet.Query<Label>().ToList().ConvertAll(l => l.text);
            CollectionAssert.Contains(texts, MyText.DeleteTitle);
            CollectionAssert.Contains(texts, MyText.DeleteBody);
            CollectionAssert.Contains(texts, MyText.DeleteKakao);
            Assert.AreEqual(MyText.DeleteConfirm, sheet.Q<Button>("delete-confirm").text);
            Assert.IsTrue(sheet.Q<Button>("delete-confirm").ClassListContains("btn-danger"));
            s.AskDelete();
            Assert.AreEqual(1, s.Root.Query("fr-sheet").ToList().Count, "두 번 눌러도 시트 하나");
        }

        [Test]
        public void DeleteMeSendsDelete()
        {
            http.Handler = _ => new HttpResponse { Status = 204, Body = "" };
            var t = users.DeleteMeAsync();
            Assert.IsTrue(t.IsCompleted);
            t.GetAwaiter().GetResult();
            Assert.AreEqual("DELETE", http.Sent[0].Method);
            StringAssert.EndsWith("/v1/users/me", http.Sent[0].Url);
        }

        [Test]
        public void CleanupForgetsOnlyThatAccount()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "scrun-cleanup-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                var pending = new PendingRunStore(System.IO.Path.Combine(dir, "pending.json"));
                pending.Add(new PendingRun { UserId = "u1", Start = new RunStartBody { ClientRunId = "c1" } });
                pending.Add(new PendingRun { UserId = "u2", Start = new RunStartBody { ClientRunId = "c2" } });
                pending.Add(new PendingRun { UserId = null, Start = new RunStartBody { ClientRunId = "c0" } }); // 옛 앱(주인 없음)
                var active = new ActiveRunStore(System.IO.Path.Combine(dir, "active.json"));
                active.Save(new ActiveRunRecord { UserId = "u2", Start = new RunStartBody { ClientRunId = "c3" } });

                AccountCleanup.Forget("u1", pending, active);
                var left = pending.Load();
                Assert.AreEqual(1, left.Count);
                Assert.AreEqual("u2", left[0].UserId, "같은 폰의 다른 계정 기록은 그대로");
                Assert.AreEqual("u2", active.Load()?.UserId, "다른 계정의 진행 기록도 그대로");

                AccountCleanup.Forget("u2", pending, active);
                Assert.AreEqual(0, pending.Load().Count);
                Assert.IsNull(active.Load());
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }

        // ---- 요청 모양 ----

        [Test]
        public void UpdateMeSendsOnlyChangedFields()
        {
            http.Handler = _ => new HttpResponse
            {
                Status = 200,
                Body = "{\"resultType\":\"SUCCESS\",\"success\":{\"data\":{\"userId\":\"u1\",\"nickname\":\"러너123\",\"heightCm\":171,\"weightKg\":65}},\"error\":null,\"meta\":{}}"
            };
            var t = users.UpdateMeAsync(new MeUpdate { HeightCm = 171 });
            Assert.IsTrue(t.IsCompleted);
            var me = t.GetAwaiter().GetResult();
            Assert.AreEqual("PATCH", http.Sent[0].Method);
            StringAssert.EndsWith("/v1/users/me", http.Sent[0].Url);
            Assert.That(http.Sent[0].Body, Does.Contain("\"heightCm\":171"));
            Assert.That(http.Sent[0].Body, Does.Not.Contain("nickname"));
            Assert.That(http.Sent[0].Body, Does.Not.Contain("weightKg"));
            Assert.AreEqual(171, me.HeightCm);
        }

        [Test]
        public void SettingsAndProgressRequests()
        {
            http.Handler = r => new HttpResponse
            {
                Status = 200,
                Body = r.Url.EndsWith("/progress")
                    ? "{\"resultType\":\"SUCCESS\",\"success\":{\"data\":{\"level\":2,\"xpM\":4420,\"nextLevelAtM\":10000,\"nextLevelRemainingM\":5580,\"outfitStage\":2,\"verifiedCount\":3,\"impacts\":[],\"selectedImpactId\":null}},\"error\":null,\"meta\":{}}"
                    : "{\"resultType\":\"SUCCESS\",\"success\":{\"data\":{\"feedShareDefault\":false}},\"error\":null,\"meta\":{}}"
            };
            var s = users.UpdateSettingsAsync(false).GetAwaiter().GetResult();
            Assert.AreEqual("PATCH", http.Sent[0].Method);
            Assert.That(http.Sent[0].Body, Does.Contain("\"feedShareDefault\":false"));
            Assert.IsFalse(s.FeedShareDefault);
            var p = users.ProgressAsync().GetAwaiter().GetResult();
            Assert.AreEqual((2, 4420, 5580, 3), (p.Level, p.XpM, p.NextLevelRemainingM.Value, p.VerifiedCount));
        }
    }
}
