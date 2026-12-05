using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 다른 러너 머리 위 이름표와 러너 정보 카드(BL-22, Figma D-12, 계획 0041 정할 것 5·6).
    // 이름표 위치는 섬이 매 프레임 RunLink.Heads에 넣고(화면 픽셀), 여기서 HUD 층에 붙여 누를 수 있게 한다.
    // 카드: 이름·나와의 간격·이번 러닝 거리·닫기(Figma "누적 거리"는 전체 누적으로 읽혀서 바꿈, 상준 확인). 봇은 간격만. 친구면 "친구" 배지(계획 0044, FriendDirectory).
    // 레벨: 카드 머리와 이름표에 "Lv.N" 칩(계획 0059, 서버가 입장 때 보낸 값). 인증 마크는 안 보임(Figma D-12 "레벨 배지·간격·누적 거리만")
    public sealed class RunnerTagsView
    {
        public const string BotSubtitle = "일정한 페이스로 함께 달리는 페이스메이커예요"; // 임시 문구(상준)

        readonly IRunTogether together;
        readonly VisualElement layer, card;
        readonly Label cardName, cardBadge, cardLevel, cardSub, cardGap, cardDist;
        readonly VisualElement cardDistRow;
        readonly Dictionary<string, VisualElement> tags = new Dictionary<string, VisualElement>();
        readonly Dictionary<string, Label> tagLevels = new Dictionary<string, Label>(); // 사람만(봇은 칩 없음)
        readonly Dictionary<string, int?> shownLevels = new Dictionary<string, int?>();  // 칩에 쓴 값(매 프레임 글자를 새로 만들지 않게)
        readonly List<string> gone = new List<string>();
        readonly HashSet<string> present = new HashSet<string>();
        readonly List<Rect> placed = new List<Rect>();
        readonly List<(VisualElement tag, Vector2 at)> pendingTags = new List<(VisualElement, Vector2)>();
        const float StackGap = 2f;
        const int MaxStack = 1; // 겹치면 이만큼만 위로 올리고, 그래도 겹치면 숨김(먼 사람 이름표가 기둥처럼 쌓이지 않게, 12/05)
        string openId;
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
            cardDistRow = hudRoot.Q<VisualElement>("hud-card-dist-row");
            if (layer == null || card == null || cardName == null || cardGap == null || cardDist == null || cardLevel == null)
                throw new InvalidOperationException("RunHud.uxml에 이름표 층·러너 카드가 없음");
            hudRoot.Q<Button>("hud-card-close").clicked += Close;
            card.SetVisible(false);
        }

        public bool CardOpen => openId != null;

        // 매 프레임(HUD 스케줄). stale: 끊겨서 다른 러너 위치를 못 믿음 → 흐리게(D-16)
        public void Tick(bool stale)
        {
            layer.EnableInClassList("hud-dimmed", stale);
            var panel = layer.panel;
            RemoteRunner open = null;
            placed.Clear();
            present.Clear();
            pendingTags.Clear();
            foreach (var r in together?.Runners ?? (IReadOnlyList<RemoteRunner>)Array.Empty<RemoteRunner>())
            {
                present.Add(r.UserId);
                if (r.UserId == openId) open = r;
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
                tagLevels.Remove(id);
                shownLevels.Remove(id);
            }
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

        // 머리 위 자리(층 좌표)에 이름표를 놓음. 다른 이름표와 겹치면 MaxStack칸까지 위로, 그래도 겹치면 숨김. 크기는 지난 프레임 배치 값
        void Place(VisualElement tag, Vector2 at)
        {
            float w = tag.resolvedStyle.width, h = tag.resolvedStyle.height;
            if (w > 0f && h > 0f)
            {
                var rect = new Rect(at.x - w / 2f, at.y - h, w, h);
                for (int k = 0; k < MaxStack && Overlaps(rect); k++) rect.y -= h + StackGap;
                if (Overlaps(rect))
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

        bool Overlaps(Rect rect)
        {
            for (int i = 0; i < placed.Count; i++)
                if (placed[i].Overlaps(rect)) return true;
            return false;
        }

        // display가 아니라 visibility로 숨김: 숨긴 동안에도 크기가 남아 다시 보일 때 첫 프레임부터 쌓기가 맞음
        static void Show(VisualElement e, bool on) =>
            e.style.visibility = on ? Visibility.Visible : Visibility.Hidden;

        // 이름표: 이름 + (레벨을 알면) 작은 Lv 칩(Figma D-12 "하늘보리 · Lv.1"). 레벨은 joined가 겹쳐 늦게 올 수 있어 매번 맞춤
        VisualElement TagFor(RemoteRunner r)
        {
            if (!tags.TryGetValue(r.UserId, out var tag))
            {
                tag = new VisualElement { name = "tag-" + r.UserId };
                tag.AddToClassList("hud-tag");
                if (r.IsBot) tag.AddToClassList("hud-tag--bot");
                tag.pickingMode = PickingMode.Position;
                var label = new Label(r.DisplayName) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("hud-tag-name");
                tag.Add(label);
                string id = r.UserId;
                if (!r.IsBot)
                {
                    var lv = new Label { pickingMode = PickingMode.Ignore };
                    lv.AddToClassList("hud-tag-level");
                    lv.SetVisible(false);
                    tag.Add(lv);
                    tagLevels[id] = lv;
                }
                tag.RegisterCallback<ClickEvent>(_ => Open(id));
                layer.Add(tag);
                tags[id] = tag;
            }
            if (tagLevels.TryGetValue(r.UserId, out var chip)
                && (!shownLevels.TryGetValue(r.UserId, out var shown) || shown != r.Level))
            {
                shownLevels[r.UserId] = r.Level;
                string text = LevelText(r);
                chip.text = text ?? "";
                chip.SetVisible(text != null);
            }
            return tag;
        }

        // "Lv.2". 봇·레벨 모름(옛 서버)은 null(칩 숨김)
        public static string LevelText(RemoteRunner r) => r.IsBot || r.Level is not int lv ? null : MyText.Level(lv);

        public void Open(string userId)
        {
            openId = userId;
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
            cardSub.text = sub ?? "";
            cardSub.SetVisible(sub != null);
            cardGap.text = gap;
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
