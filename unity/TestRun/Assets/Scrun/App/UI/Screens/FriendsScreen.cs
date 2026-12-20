using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 친구 탭 첫 화면(G-01·G-04, 계획 0044 → 0091 PR 5, 상준 프로토 12/03 friends.js). 보일 때마다 친구 목록·달리는 친구를 새로 받고,
    // 보이는 동안 달리는 친구는 15초마다 조용히 다시 받는다(누가 막 달리기 시작했을 때 탭을 다시 열지 않아도 되게).
    // 맨 위에서 아래로 끌어 놓아도 새로 받음.
    //  - G-01 "친구 N" 목록 하나: 지금 달리는 친구가 위("3.2km 달리는 중" + 같이 달리기), 나머지는 마지막 러닝이 최근인 순("20분 전 러닝" + ›).
    //    친구 피드는 탭에서 뺌(12/1 민재 댓글·상준 결정: 친구 프로필의 최근 러닝이 대신)
    //  - G-04 친구 0명: 출발대 무대(우주복 캐릭터 + 빈 자리 +)와 안내. 위 관리·+는 숨김(무대 + 하나로 추가, 12/3 상준)
    public sealed class FriendsScreen : AppScreen
    {
        const long RunningRefreshMs = 15000;

        VisualElement list, noFriends;
        StateView state;
        ScrollView scroll;
        VisualElement header, headerHome; // 위 줄("친구"·관리·+)과 원래 자리(화면 맨 위)
        Label count;
        Button manage, add;
        PullToRefresh pull;
        IVisualElementScheduledItem poll, floatAdd;
        PadAstro padAstro;
        List<Friend> friends;
        List<RunningFriend> running = new List<RunningFriend>();
        bool loading, polling;
        int loadSeq; // 끌어서 새로고침이 조용히 받는 중인 것을 이어받으면 늦게 온 옛 응답을 버림

        protected override string Uxml => "UI/Friends";

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            header = Q<VisualElement>("header");
            headerHome = header.parent;
            count = Q<Label>("count");
            list = Q<VisualElement>("list");
            noFriends = Q<VisualElement>("no-friends");
            padAstro = new PadAstro(Q<VisualElement>("pad-astro"), Q<VisualElement>("pad-glow"));
            state = new StateView(Q<VisualElement>("state"), SkeletonKind.List, "친구 목록을 불러오지 못했어요").Padded();
            manage = Q<Button>("manage");
            manage.clicked += () => { if (Nav.Current == this) Nav.Push(new FriendManageScreen()); };
            add = Q<Button>("add");
            add.clicked += OpenAdd;
            Q<Button>("add-first").clicked += OpenAdd;
            // 빈 자리 점선 타원(프로토 .ms-spot border-radius 50%, 2px dashed 흰 70%, 바닥 rgb(61 217 255 / .1))과 그 위 빛(아래로 갈수록 진해지는 사다리꼴)
            Q<VisualElement>("pad-spot").Add(new DashedBox
            {
                // 바닥은 위 빛과 같은 까닭(선형 색 공간에서 섞임)으로 프로토와 같은 색이 나오게 맞춘 값(12/04 캡처: 프로토 (55,83,134))
                Ellipse = true, Color = new Color(1f, 1f, 1f, 0.7f), Fill = new Color32(57, 146, 206, 26), Width = 2f, Dash = 4f, Gap = 3f,
            });
            Q<VisualElement>("pad-beam").generateVisualContent += DrawBeam;
            pull = new PullToRefresh(scroll, Q<Label>("pull"), () => Load(fromPull: true));
            ShowState(loaded: false);
        }

        protected internal override void OnShow()
        {
            Load();
            poll ??= Root.schedule.Execute(PollRunning).Every(RunningRefreshMs);
            poll.Resume();
            SetFloating(noFriends.IsVisible());
        }

        protected internal override void OnHide()
        {
            poll?.Pause();
            SetFloating(false);
        }

        protected internal override void OnDestroy()
        {
            poll?.Pause();
            SetFloating(false);
            padAstro.Release();
        }

        void OpenAdd()
        {
            if (Nav.Current == this) Nav.Push(new FriendAddScreen());
        }

        async void Load(bool fromPull = false)
        {
            if (loading && !fromPull) return; // 끌어서 새로고침은 조용히 받는 중이어도 새로 받음(손으로 당겼는데 아무 표시 없이 무시되지 않게)
            loading = true;
            int seq = ++loadSeq;
            if (fromPull) pull.Busy(true);
            List<Friend> gotFriends = null;
            List<RunningFriend> gotRunning = null;
            Func<Task> work = async () =>
            {
                var f = Api.Friends.ListAsync();
                var r = Api.Friends.RunningAsync();
                await Task.WhenAll(f, r);
                gotFriends = f.Result;
                gotRunning = r.Result;
            };
            // 앱을 다시 켰을 때: 지난 응답(캐시)으로 먼저 그림(계획 0074 A). 친구 목록이 있어야 그림(달리는 친구는 비어도 됨)
            if (friends == null && !fromPull && Api.Friends.CachedList() is List<Friend> cachedFriends)
            {
                Apply(cachedFriends, Api.Friends.CachedRunning());
                state.Clear(); // 공통 칸의 스켈레톤·빈 상태 표시를 지움(아래 Feedback.Load가 조용히 받음)
            }
            // 처음(아직 보여 줄 게 없음)만 스켈레톤(실패하면 그 자리에), 탭에 다시 들어오면 지금 목록을 둔 채 조용히.
            // 끌어서 새로고침은 위 표시만 두고 실패는 안내하되, 그새 다른 화면으로 갔으면 그 화면 위에 띄우지 않음
            bool ok = fromPull && friends != null
                ? await Feedback.Run(work, () => Load(fromPull: true), e => e.Failure != ApiFailure.NotLoggedIn && Nav.Current != this, overlay: false)
                : await Feedback.Load(state, friends != null, work, () => Load(), null, () => seq == loadSeq);
            if (seq != loadSeq) return; // 더 새로 받는 중
            loading = false;
            pull.Busy(false);
            if (Root.panel == null) return; // 기다리는 사이 화면을 떠남
            if (!ok) return; // 처음이면 공통 칸이 실패를 보임, 아니면 지난 목록 그대로
            Apply(gotFriends, gotRunning);
        }

        internal void Apply(List<Friend> gotFriends, List<RunningFriend> gotRunning)
        {
            friends = gotFriends ?? new List<Friend>();
            FriendDirectory.Set(friends);
            running = gotRunning ?? new List<RunningFriend>();
            ShowState(loaded: true);
            BuildList();
        }

        // 보이는 동안 달리는 친구만 조용히(실패해도 안내 없음, 다음 차례에 다시)
        async void PollRunning()
        {
            if (polling || loading || friends == null || friends.Count == 0 || Nav.Current != this) return;
            polling = true;
            try
            {
                var got = await Api.Friends.RunningAsync();
                if (Root.panel != null && got != null)
                {
                    running = got;
                    BuildList();
                }
            }
            catch (ApiException) { }
            finally { polling = false; }
        }

        // loaded: 받은 값이 있음(없으면 받는 중·실패 — 그때 보이는 건 공통 칸 state)
        void ShowState(bool loaded)
        {
            bool none = loaded && friends.Count == 0;
            scroll.SetVisible(loaded && !none);
            // 목록이 보이면 위 줄도 목록과 같이 스크롤(프로토, QA 0096 #14: 고정이면 카드가 제목 바로 밑에서 잘려 보임).
            // 받는 중·실패·G-04(스크롤 없음)엔 화면 맨 위 고정 자리로
            var home = loaded && !none ? scroll.contentContainer : headerHome;
            if (header.parent != home) home.Insert(0, header);
            noFriends.SetVisible(none);
            manage.SetVisible(loaded && !none); // G-04엔 관리·+ 없음(무대 위 + 하나로 추가)
            add.SetVisible(loaded && !none);
            SetFloating(none && Nav?.Current == this);
            if (loaded && !none) padAstro.Release(); // 친구가 생기면 캐릭터 그림 묶음을 내려놓음(다시 0명이 되면 다시 불러옴)
        }

        // 무대 캐릭터 동작·뒤 빛(PadAstro), + 는 살짝 위아래(프로토 msBob 3.2초 5px). 탭 화면은 숨겨도 패널에 남아 스스로 안 멈추므로
        // G-04가 보이는 동안만 돌림(친구가 생기거나 다른 탭·화면으로 가면 멈춤)
        void SetFloating(bool on)
        {
            if (on)
            {
                padAstro.Play();
                if (floatAdd == null) floatAdd = UiMotion.Float(Q<VisualElement>("add-first"), 5f, 3.2f);
                else floatAdd.Resume();
                return;
            }
            padAstro.Pause();
            floatAdd?.Pause();
        }

        void BuildList()
        {
            AppRoot.SetFriendsLive(running.Count); // 친구 탭 LIVE 숫자
            count.text = FriendText.CountTitle(friends.Count);
            list.Clear();
            foreach (var f in running)
            {
                if (f == null) continue;
                var friend = f;
                list.Add(FriendParts.Row(f.Nickname, FriendText.RunningShort(f), live: true,
                    onTap: () => OpenProfile(friend.UserId),
                    action: FriendParts.Action("같이 달리기", () => FriendParts.RunTogether(this, friend))));
            }
            var now = DateTime.UtcNow;
            foreach (var f in FriendText.NotRunningByLastRun(friends, running))
            {
                string userId = f.UserId;
                list.Add(FriendParts.Row(f.Nickname, FriendText.LastRunLine(f, now), live: false,
                    onTap: () => OpenProfile(userId), chevron: true));
            }
        }

        void OpenProfile(string userId)
        {
            if (Nav.Current == this) Nav.Push(new FriendProfileScreen(userId));
        }

        // 빈 자리 위 빛(프로토 .ms-beam 60×112: 위 30–70% → 아래 0–100% 사다리꼴, 투명 → 하늘색 16%)
        static void DrawBeam(MeshGenerationContext mgc)
        {
            var r = mgc.visualElement.contentRect;
            if (r.width < 1f || r.height < 1f) return;
            var mesh = mgc.Allocate(4, 6);
            // 프로토 rgb(61 217 255 / .16)를 브라우저는 sRGB로 섞고 앱(선형 색 공간)은 선형으로 섞어 같은 값이 훨씬 청록으로 보임(12/04 캡처 비교:
            // 프로토 (25,52,102), 앱 (28,92,126)) → 앱에서 섞었을 때 프로토와 같은 색이 나오는 값(무대 바탕 위에서 맞춤)
            var top = new Color32(57, 113, 202, 0);
            var bottom = new Color32(57, 113, 202, 41);
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width * 0.3f, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width * 0.7f, 0f, Vertex.nearZ), tint = top });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.width, r.height, Vertex.nearZ), tint = bottom });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, r.height, Vertex.nearZ), tint = bottom });
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(1);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(3);
        }
    }
}
