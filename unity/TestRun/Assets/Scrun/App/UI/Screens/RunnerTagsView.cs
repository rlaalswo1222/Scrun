using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 다른 러너 머리 위 이름표와 러너 정보 카드(BL-22, Figma D-12, 계획 0041 정할 것 5·6).
    // 이름표 위치는 섬이 매 프레임 RunLink.Heads에 넣고(화면 픽셀), 여기서 HUD 층에 붙여 누를 수 있게 한다.
    // 이름표 둘째 줄에 속도 "약 9 km/h ▲"(계획 0100, 사람만. 1 km/h 어림은 계획 0101).
    // 카드: 이름·나와의 간격·속도(사람만)·이번 러닝 거리·닫기(Figma "누적 거리"는 전체 누적으로 읽혀서 바꿈, 상준 확인). 봇은 간격만. 친구면 "친구" 배지(계획 0044, FriendDirectory).
    // 속도 줄은 흰색 한 가지(계획 0103: 빠름·느림 색 바꾸기는 뺌, ▲▼만 남김).
    // 레벨: 카드 머리와 이름표에 "Lv.N" 칩(계획 0059, 서버가 입장 때 보낸 값), 색은 그 레벨 러닝복 색(계획 0103, USS hud-lv--1–6). 인증 마크는 안 보임(Figma D-12 "레벨 배지·간격·누적 거리만")
    public sealed class RunnerTagsView
    {
        public const string BotSubtitle = "일정한 페이스로 함께 달리는 페이스메이커예요"; // 임시 문구(상준)

        readonly IRunTogether together;
        readonly VisualElement layer, card;
        readonly Label cardName, cardBadge, cardLevel, cardSub, cardGap, cardDist, cardSpeed;
        readonly VisualElement cardDistRow, cardSpeedRow;
        readonly Dictionary<string, VisualElement> tags = new Dictionary<string, VisualElement>();
        readonly Dictionary<string, TagParts> parts = new Dictionary<string, TagParts>(); // 사람만(봇은 Lv 칩·속도 줄 없음)
        readonly List<string> gone = new List<string>();
        readonly HashSet<string> present = new HashSet<string>();
        readonly List<Rect> placed = new List<Rect>();
        readonly List<VisualElement> cards = new List<VisualElement>(); // 이름표가 피할 HUD 카드(미니맵·거리·앞뒤 간격·개발 상자)
        readonly List<(VisualElement tag, Vector2 at)> pendingTags = new List<(VisualElement, Vector2)>();
        const float StackGap = 2f;
        const int MaxStack = 1; // 겹치면 이만큼만 위로 올리고, 그래도 겹치면 숨김(먼 사람 이름표가 기둥처럼 쌓이지 않게, 12/05)
        // 사람마다 보이는 어림 속도(계획 0101). 이름표가 화면 밖이어도 매 프레임 여기서만 갱신하고 이름표·카드는 읽기만(리뷰: 카드가 멈춘 값을 보였음)
        readonly Dictionary<string, ApproxSpeedTracker> speeds = new Dictionary<string, ApproxSpeedTracker>();

        // 사람 이름표 안의 Lv 칩·속도 줄과 지금 쓰여 있는 값(매 프레임 글자를 새로 만들지 않게)
        sealed class TagParts
        {
            public Label Level, Speed;
            public int? ShownLevel;
            public bool LevelSet;
            public bool SpeedDrawn;           // 속도 줄을 한 번이라도 그렸는지
            public int? DrawnKmh, DrawnMine;  // 그때 쓴 상대·내 어림 속도(둘 중 하나라도 바뀌면 다시 그림 → ▲▼가 내 카드 숫자와 같은 순간에 바뀜)
        }

        string openId;
        bool stale;
        int? myKmh;          // 내 HUD 카드에 보이는 어림 속도(▲▼ 비교 기준, RunHudView가 넘김)
        string cardSpeedText;
        Label ghostTag; // "어제의 나"(계획 0050): 누를 수 없음(카드 없음)

        public RunnerTagsView(VisualElement hudRoot, IRunTogether together)
        {
            this.together = together;
            layer = hudRoot.Q<VisualElement>("hud-tags");
            card = hudRoot.Q<VisualElement>("hud-runner-card");
            cardName = hudRoot.Q<Label>("hud-card-name");
            cardBadge = hudRoot.Q<Label>("hud-card-badge");
            cardLevel = hudRoot.Q<Label>("hud-card-level");
            cardSub = hudRoot.Q<Label>("hud-card-sub");
            cardGap = hudRoot.Q<Label>("hud-card-gap");
            cardDist = hudRoot.Q<Label>("hud-card-dist");
            cardSpeed = hudRoot.Q<Label>("hud-card-speed");
            cardSpeedRow = hudRoot.Q<VisualElement>("hud-card-speed-row");
            cardDistRow = hudRoot.Q<VisualElement>("hud-card-dist-row");
            if (layer == null || card == null || cardName == null || cardGap == null || cardDist == null || cardLevel == null || cardSpeed == null || cardSpeedRow == null)
                throw new InvalidOperationException("RunHud.uxml에 이름표 층·러너 카드가 없음");
            hudRoot.Query<VisualElement>(className: "hud-card").ForEach(cards.Add);
            if (hudRoot.Q<VisualElement>("hud-dev") is VisualElement dev) cards.Add(dev);
            hudRoot.Q<Button>("hud-card-close").clicked += Close;
            card.SetVisible(false);
        }

        public bool CardOpen => openId != null;

        // 매 프레임(HUD 스케줄). stale: 끊겨서 다른 러너 위치를 못 믿음 → 흐리게(D-16). myKmh: 내 카드에 보이는 어림 속도(멈춤 null)
        public void Tick(bool stale, int? myKmh)
        {
            this.stale = stale;
            this.myKmh = myKmh;
            layer.EnableInClassList("hud-dimmed", stale);
            var panel = layer.panel;
            RemoteRunner open = null;
            placed.Clear();
            if (panel != null) AddCardAreas();
            present.Clear();
            pendingTags.Clear();
            float now = Time.unscaledTime;
            foreach (var r in together?.Runners ?? (IReadOnlyList<RemoteRunner>)Array.Empty<RemoteRunner>())
            {
                present.Add(r.UserId);
                if (r.UserId == openId) open = r;
                if (!r.IsBot)
                {
                    if (!speeds.TryGetValue(r.UserId, out var sp)) speeds[r.UserId] = sp = new ApproxSpeedTracker();
                    sp.Update(r.SpeedKmh, r.Running, now);
                }
                if (panel == null || !RunLink.Heads.TryGetValue(r.UserId, out var screen))
                {
                    if (tags.TryGetValue(r.UserId, out var hidden)) Show(hidden, false);
                    continue;
                }
                pendingTags.Add((TagFor(r), ToLayer(screen, panel)));
            }
            AddGhost(panel);

            // 화면 아래(= 가까운 사람)부터 놓아, 겹치면 먼 사람 이름표가 밀리거나 숨음
            pendingTags.Sort((a, b) => b.at.y.CompareTo(a.at.y));
            foreach (var (tag, at) in pendingTags) Place(tag, at);

            // 나간 사람의 이름표는 지움, 카드가 그 사람이면 닫음
            gone.Clear();
            foreach (var id in tags.Keys)
                if (!present.Contains(id)) gone.Add(id);
            foreach (var id in gone)
            {
                tags[id].RemoveFromHierarchy();
                tags.Remove(id);
                parts.Remove(id);
            }
            gone.Clear();
            foreach (var id in speeds.Keys)
                if (!present.Contains(id)) gone.Add(id);
            foreach (var id in gone) speeds.Remove(id);
            if (openId != null)
            {
                if (open == null) Close();
                else FillCard(open);
            }
        }

        void AddGhost(IPanel panel)
        {
            if (panel == null || !RunLink.Heads.TryGetValue(RunLink.GhostKey, out var screen))
            {
                if (ghostTag != null) Show(ghostTag, false);
                return;
            }
            if (ghostTag == null)
            {
                ghostTag = new Label(GhostText.Name) { pickingMode = PickingMode.Ignore };
                ghostTag.AddToClassList("hud-tag");
                ghostTag.AddToClassList("hud-tag--ghost");
                layer.Add(ghostTag);
            }
            pendingTags.Add((ghostTag, ToLayer(screen, panel)));
        }

        // 화면 픽셀(아래에서 위) → 패널 좌표(위에서 아래) → 이름표 층 안 좌표. 층은 화면 위 안전 영역만큼 아래에서 시작해서
        // 패널 좌표를 그대로 left·top에 넣으면 그만큼(아이폰 약 93pt) 아래로 밀려 이름표가 발 높이에 붙었음(11/27)
        Vector2 ToLayer(Vector2 screen, IPanel panel) =>
            layer.WorldToLocal(RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y)));

        // 보이는 HUD 카드 자리를 먼저 차지해 둠: 이름표 층이 카드들 밑이라 그 자리 이름표는 카드에 깔려 반쯤 가려졌음(12/06 왼쪽 아래 앞뒤 간격 카드).
        // 이름표끼리처럼 한 칸 위로 피하고, 그래도 겹치면 숨김. 숨긴 카드(SetVisible)·아직 배치 전(크기 0·NaN)은 건너뜀
        void AddCardAreas()
        {
            foreach (var c in cards)
            {
                if (!c.IsVisible()) continue;
                var area = layer.WorldToLocal(c.worldBound);
                if (area.width > 0f && area.height > 0f) placed.Add(area);
            }
        }

        // 머리 위 자리(층 좌표)에 이름표를 놓음. 크기는 지난 프레임 배치 값
        void Place(VisualElement tag, Vector2 at)
        {
            float w = tag.resolvedStyle.width, h = tag.resolvedStyle.height;
            if (w > 0f && h > 0f)
            {
                if (TagSpot(new Rect(at.x - w / 2f, at.y - h, w, h), placed) is not Rect rect)
                {
                    Show(tag, false);
                    return;
                }
                placed.Add(rect);
                at.y = rect.yMax;
            }
            tag.style.left = at.x;
            tag.style.top = at.y;
            Show(tag, true);
        }

        // 이름표 자리: 이미 차지한 자리(HUD 카드·먼저 놓은 이름표)와 겹치면 MaxStack칸까지 위로, 그래도 겹치면 null(숨김)
        internal static Rect? TagSpot(Rect rect, IReadOnlyList<Rect> taken)
        {
            for (int k = 0; k < MaxStack && Overlaps(rect, taken); k++) rect.y -= rect.height + StackGap;
            return Overlaps(rect, taken) ? null : rect;
        }

        static bool Overlaps(Rect rect, IReadOnlyList<Rect> taken)
        {
            for (int i = 0; i < taken.Count; i++)
                if (taken[i].Overlaps(rect)) return true;
            return false;
        }

        // display가 아니라 visibility로 숨김: 숨긴 동안에도 크기가 남아 다시 보일 때 첫 프레임부터 쌓기가 맞음
        static void Show(VisualElement e, bool on) =>
            e.style.visibility = on ? Visibility.Visible : Visibility.Hidden;

        // 이름표: 첫 줄 이름 + (레벨을 알면) 작은 Lv 칩(Figma D-12 "하늘보리 · Lv.1"), 둘째 줄 속도 "약 9 km/h ▲"(계획 0100 B안·0101, 사람만).
        // 레벨은 joined가 겹쳐 늦게 올 수 있어 매번 맞춤. 친구는 밑줄 노랑(미니맵과 같은 색)
        VisualElement TagFor(RemoteRunner r)
        {
            if (!tags.TryGetValue(r.UserId, out var tag))
            {
                tag = new VisualElement { name = "tag-" + r.UserId };
                tag.AddToClassList("hud-tag");
                if (r.IsBot) tag.AddToClassList("hud-tag--bot");
                tag.pickingMode = PickingMode.Position;
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("hud-tag-row");
                tag.Add(row);
                var label = new Label(r.DisplayName) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("hud-tag-name");
                row.Add(label);
                string id = r.UserId;
                if (!r.IsBot)
                {
                    var p = new TagParts
                    {
                        Level = new Label { pickingMode = PickingMode.Ignore },
                        Speed = new Label { pickingMode = PickingMode.Ignore },
                    };
                    p.Level.AddToClassList("hud-tag-level");
                    p.Level.SetVisible(false);
                    row.Add(p.Level);
                    p.Speed.AddToClassList("hud-tag-speed");
                    tag.Add(p.Speed);
                    parts[id] = p;
                }
                tag.RegisterCallback<ClickEvent>(_ => Open(id));
                layer.Add(tag);
                tags[id] = tag;
            }
            if (parts.TryGetValue(r.UserId, out var tp))
            {
                tag.EnableInClassList("hud-tag--friend", FriendDirectory.Contains(r.UserId));
                if (!tp.LevelSet || tp.ShownLevel != r.Level)
                {
                    tp.LevelSet = true;
                    tp.ShownLevel = r.Level;
                    string text = LevelText(r);
                    tp.Level.text = text ?? "";
                    tp.Level.SetVisible(text != null);
                    SetLevelColor(tp.Level, r);
                }
                int? theirs = speeds.TryGetValue(r.UserId, out var sp) ? sp.Kmh : null;
                if (!tp.SpeedDrawn || theirs != tp.DrawnKmh || myKmh != tp.DrawnMine)
                {
                    tp.SpeedDrawn = true;
                    tp.DrawnKmh = theirs;
                    tp.DrawnMine = myKmh;
                    tp.Speed.text = SpeedText(theirs, myKmh);
                }
            }
            return tag;
        }

        // "Lv.2". 봇·레벨 모름(옛 서버)은 null(칩 숨김)
        public static string LevelText(RemoteRunner r) => r.IsBot || r.Level is not int lv ? null : MyText.Level(lv);

        // 레벨 칩 색(계획 0103): 그 레벨 러닝복 색. 러닝복은 6벌이라 Lv.7 이상은 엘리트(6) 색. 모르면 색 클래스 없음(칩도 숨김)
        public static int? LevelColor(int? level) => level is int lv ? Math.Max(1, Math.Min(MyText.LevelStartKm.Length, lv)) : (int?)null;

        // 이름표 칩·카드 칩 같이. 봇은 칩이 없으니(LevelText) 색도 없음
        static void SetLevelColor(VisualElement chip, RemoteRunner r)
        {
            int? c = LevelColor(r.IsBot ? null : r.Level);
            for (int i = 1; i <= MyText.LevelStartKm.Length; i++) chip.EnableInClassList("hud-lv--" + i, c == i);
        }

        // 이름표 둘째 줄(계획 0100·0101): "약 10 km/h ▲"(나보다 빠름), "약 8 km/h ▼"(느림), "약 9 km/h"(같음), "멈춤".
        // 둘 다 화면에 보이는 정수(ApproxSpeed)끼리 비교: 숫자가 같으면 화살표 없고, 다르면 늘 화살표. 내가 멈췄으면(null) 0으로 보고 달리는 사람은 ▲
        public static string SpeedText(int? theirKmh, int? myKmh)
        {
            if (theirKmh is not int theirs) return ApproxSpeed.StoppedText;
            int mine = myKmh ?? 0;
            string text = ApproxSpeed.Text(theirs);
            if (theirs > mine) return text + " ▲";
            if (theirs < mine) return text + " ▼";
            return text;
        }

        public void Open(string userId)
        {
            openId = userId;
            cardSpeedText = null;
            card.SetVisible(true);
            foreach (var r in together.Runners)
                if (r.UserId == userId) FillCard(r);
        }

        public void Close()
        {
            openId = null;
            card.SetVisible(false);
        }

        void FillCard(RemoteRunner r)
        {
            var (name, badge, sub, gap, dist) = CardText(r, RunLink.PlayerLapPositionM, RunLink.LapLengthM, RealtimeClock.Now(),
                                                          FriendDirectory.Contains(r.UserId));
            cardName.text = name;
            cardBadge.text = badge ?? "";
            cardBadge.SetVisible(badge != null);
            string level = LevelText(r);
            cardLevel.text = level ?? "";
            cardLevel.SetVisible(level != null);
            SetLevelColor(cardLevel, r);
            cardSub.text = sub ?? "";
            cardSub.SetVisible(sub != null);
            cardGap.text = gap;
            // 속도 "약 9 km/h"(계획 0101, 페이스는 뺌: 어림 속도에서 초 단위 페이스를 내면 다시 정확해 보임).
            // 봇은 이름이 곧 페이스라 뺌, 끊겨 흐린 동안엔 못 믿어 숨김. 숫자는 이름표와 같은 사람별 값(1초에 한 번 바뀜)
            cardSpeedRow.SetVisible(!r.IsBot && !stale);
            if (!r.IsBot)
            {
                string text = ApproxSpeed.Text(speeds.TryGetValue(r.UserId, out var sp) ? sp.Kmh : null);
                if (text != cardSpeedText) cardSpeed.text = cardSpeedText = text;
            }
            cardDistRow.SetVisible(dist != null);
            if (dist != null) cardDist.text = dist;
        }

        // 카드 글자: (이름, 배지, 설명, 나와의 간격, 누적 거리). 봇은 배지 "BOT"·설명, 거리 없음. 사람은 거리를 모르면 null,
        // 친구면 배지 "친구"(계획 0044 정할 것 3: 카드에서 친구 추가는 안 함)
        public static (string name, string badge, string sub, string gap, string dist) CardText(
            RemoteRunner r, float myLapM, float lapM, double now, bool isFriend = false)
        {
            float delta = LoopMath.Delta(myLapM, r.PositionAt(now), lapM);
            string gap = Math.Abs(delta) < 1f ? "나란히" : LoopMath.GapText(Math.Abs(delta), ahead: delta >= 0f);
            if (r.IsBot) return (r.Nickname, "BOT", BotSubtitle, gap, null);
            string dist = r.RunDistanceM is float m ? RunSession.DistanceText(m) + "km" : null;
            return (r.Nickname, isFriend ? "친구" : null, null, gap, dist);
        }
    }
}
