using UnityEngine.UIElements;

namespace Scrun.App
{
    // 코스 목록·상세가 같이 쓰는 조각(모양은 우주 시안 HomeSpace.uss, 계획 0062)
    static class CourseParts
    {
        // ---- 우주 시안(계획 0062) ----

        // 코스 카드 그림(모든 코스 같은 시안 그림, 정할 것 2) + 왼쪽 위 LIVE · 지금 N명(아무도 없으면 안 보임)
        public static VisualElement SpaceThumb(int runners)
        {
            var thumb = Ignore(new VisualElement());
            thumb.AddToClassList("cl-thumb");
            if (runners > 0)
            {
                var live = Ignore(new VisualElement());
                live.AddToClassList("cl-live");
                var tag = Part("bc-live"); // 미리보기 .chip.live: 점 + LIVE
                tag.Add(Part("bc-live-dot"));
                tag.Add(UiExtensions.Text("LIVE", "bc-live-text"));
                live.Add(tag);
                live.Add(UiExtensions.Text(CourseText.LiveCount(runners), "cl-live-count"));
                thumb.Add(live);
            }
            return thumb;
        }

        // 달리는 사람 얼굴 둘 + "+N"(사람 얼굴이 아직 없어 기본 얼굴, 아무도 없으면 비움)
        public static VisualElement Runners(int runners)
        {
            var row = Ignore(new VisualElement());
            row.AddToClassList("cl-runners");
            int faces = System.Math.Min(2, System.Math.Max(0, runners));
            for (int i = 0; i < faces; i++)
            {
                var f = Ignore(new VisualElement());
                f.AddToClassList("bc-face");
                f.AddToClassList("cl-runner-face");
                row.Add(f);
            }
            if (runners > faces) row.Add(UiExtensions.Text("+" + (runners - faces), "cl-more"));
            return row;
        }

        // C-03 보정 필요 시트(프로토 12/03 calibSheet). 문구는 앱 보정의 실제 내용(프로토 "6·8·10 km/h 1분씩·약 3분"은 앱 사다리와 달라 안 씀, 계획 0091 표):
        // 제목 · 안내(A-11과 같은 문장) · 사다리 칩 · 거치 한 줄 · 보정 시작 / 닫기. 바깥을 누르면 닫힘
        public static FriendParts.Sheet CalibrationSheet(VisualElement screenRoot, System.Action start)
        {
            var sheet = new FriendParts.Sheet(screenRoot);
            sheet.Dim.name = "calib-sheet";
            sheet.Body.Add(UiExtensions.Text(CourseText.CalibTitle, "fr-sheet-title"));
            sheet.Body.Add(UiExtensions.Text(CalibrationCopy.IntroLead + "\n" + CourseText.CalibOnce, "fr-sheet-body"));
            sheet.Body.Add(LadderChips());
            sheet.Body.Add(UiExtensions.Text(CourseText.CalibMount, "fr-sheet-note"));
            sheet.Button(CalibrationCopy.IntroStart, "btn-primary", start, "calib-start");
            sheet.Button(CourseText.Close, "btn-ghost", sheet.Close, "calib-close");
            return sheet;
        }

        // "처음 보는 곳이에요" 시트(계획 0115): 제목 · 안내 · 보정 시간 칩 · 위치 한 줄 · 여기서 보정하기 / 전에 보정한 곳이에요. 바깥을 누르면 닫힘
        public static FriendParts.Sheet NewPlaceSheet(VisualElement screenRoot, System.Action calibrate, System.Action samePlace)
        {
            var sheet = new FriendParts.Sheet(screenRoot);
            sheet.Dim.name = "new-place-sheet";
            sheet.Body.Add(UiExtensions.Text(CourseText.NewPlaceTitle, "fr-sheet-title"));
            sheet.Body.Add(UiExtensions.Text(CourseText.NewPlaceBody, "fr-sheet-body"));
            sheet.Body.Add(LadderChips());
            sheet.Body.Add(UiExtensions.Text(CourseText.NewPlaceNote, "fr-sheet-note"));
            sheet.Button(CourseText.NewPlaceCalibrate, "btn-primary", calibrate, "new-place-calibrate");
            sheet.Button(CourseText.NewPlaceSame, "btn-ghost", samePlace, "new-place-same");
            return sheet;
        }

        // "속도를 다시 맞춰 볼까요?" 시트(계획 0116): 계기판과 계속 어긋날 때 한 번. 다시 보정하기 / 이대로 달리기. 바깥을 누르면 닫힘
        public static FriendParts.Sheet RecalibrateSheet(VisualElement screenRoot, System.Action calibrate, System.Action later)
        {
            var sheet = new FriendParts.Sheet(screenRoot);
            sheet.Dim.name = "recalibrate-sheet";
            sheet.Body.Add(UiExtensions.Text(CourseText.RecalibrateTitle, "fr-sheet-title"));
            sheet.Body.Add(UiExtensions.Text(CourseText.RecalibrateBody, "fr-sheet-body"));
            sheet.Body.Add(LadderChips());
            sheet.Body.Add(UiExtensions.Text(CourseText.CalibMount, "fr-sheet-note"));
            sheet.Button(CourseText.RecalibrateGo, "btn-primary", calibrate, "recalibrate-go");
            sheet.Button(CourseText.RecalibrateLater, "btn-ghost", later, "recalibrate-later");
            return sheet;
        }

        // 보정 시트 셋이 같이 쓰는 사다리 칩: 속도 범위 · 단계 수 · 걸리는 시간(앱 보정의 실제 내용)
        static VisualElement LadderChips()
        {
            var chips = Part("fr-sheet-chips");
            var ladder = CalibrationLadder.SpeedsKmh;
            chips.Add(UiExtensions.Text(CalibrationCopy.IntroRange(ladder[0], ladder[ladder.Length - 1]), "fr-sheet-chip"));
            chips.Add(UiExtensions.Text(CalibrationCopy.IntroStages(ladder.Length), "fr-sheet-chip"));
            chips.Add(UiExtensions.Text(CalibrationCopy.IntroTimes(CalibrationLadder.StageSec), "fr-sheet-chip"));
            return chips;
        }

        // 코스 카드 친구 줄: 얼굴 둘(28, 겹침) + "지민 · 하준 달리는 중"(계획 0091 PR 3)
        public static VisualElement FriendsRunning(System.Collections.Generic.IReadOnlyList<RunningFriend> list)
        {
            var row = Part("cl-friends");
            var faces = Part("cl-friend-faces");
            for (int i = 0; i < System.Math.Min(2, list.Count); i++)
            {
                var f = Part("bc-face");
                f.AddToClassList("cl-friend-face");
                faces.Add(f);
            }
            row.Add(faces);
            row.Add(UiExtensions.Text(CourseText.FriendsRunning(list), "cl-friends-text"));
            return row;
        }

        // 구간 행성 5개(시안 그대로): 상세는 아이콘 + 이름
        public static VisualElement Zones(string rowClass, string iconClass, bool labels = false)
        {
            var row = Ignore(new VisualElement());
            row.AddToClassList(rowClass);
            for (int i = 0; i < CourseText.Zones.Length; i++)
            {
                var icon = Ignore(new VisualElement());
                icon.AddToClassList(iconClass);
                icon.AddToClassList("zone-" + (i + 1));
                if (!labels)
                {
                    row.Add(icon);
                    continue;
                }
                var col = Ignore(new VisualElement());
                col.AddToClassList("cd-zone");
                col.Add(icon);
                col.Add(UiExtensions.Text(CourseText.Zones[i], "cd-zone-label"));
                row.Add(col);
            }
            return row;
        }

        // 누르지 않는 조각(카드 버튼이 눌림을 받게). UiExtensions.Text는 이미 Ignore
        internal static T Ignore<T>(T e) where T : VisualElement
        {
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        internal static VisualElement Part(string cls)
        {
            var e = Ignore(new VisualElement());
            e.AddToClassList(cls);
            return e;
        }
    }
}
