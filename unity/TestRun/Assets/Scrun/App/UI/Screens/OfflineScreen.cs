using System;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // I-07 인터넷 없음 전체 화면(계획 0091 PR 3, 프로토 12/03 errors.js offline). 코스 상세가 맵을 열기 직전 기기에 망이 없으면 띄운다
    // (혼자 달리는 맵이 없어 망 없이는 입장 못 함, 계획 0041). "다시 시도" → 망이 생겼으면 onRetry(이 화면을 내리고 맵 입장),
    // 아직 없으면 이 화면에 머물고 그 아래 "아직 연결되지 않았어요". 뒤로 → onBack(코스 상세로). 망이 있어도 서버가 안 닿는 경우는
    // 맵 화면의 입장 실패 안내가 맡는다(여기는 "기기에 망이 없음"만 믿음, StateView.HasNetwork)
    public sealed class OfflineScreen : AppScreen
    {
        readonly Action onRetry, onBack;
        Label still;
        bool done;

        public OfflineScreen(Action onRetry, Action onBack)
        {
            this.onRetry = onRetry;
            this.onBack = onBack;
        }

        protected override string Uxml => "UI/Offline";
        public override bool HidesTabBar => true;

        // 테스트
        internal bool StillShown => still != null && still.style.display != DisplayStyle.None;

        protected override void OnCreate()
        {
            Q<Label>("nav-title").text = CourseText.NoNetworkNav;
            Q<Label>("title").text = CourseText.NoNetworkTitle;
            Q<Label>("body").text = CourseText.NoNetworkBody;
            still = Q<Label>("still");
            still.text = CourseText.NoNetworkStill;
            still.SetVisible(false);
            var retry = Q<Button>("retry");
            retry.text = CourseText.Retry;
            retry.clicked += Retry;
            Q<Button>("back").clicked += () => Leave(onBack);
        }

        protected internal override bool OnBack()
        {
            Leave(onBack);
            return true;
        }

        internal void Retry()
        {
            if (done || Nav?.Current != this) return;
            if (StateView.HasNetwork()) Leave(onRetry);
            else still.SetVisible(true);
        }

        // 한 번만(두 번 눌러 이 화면 아래까지 빠지지 않게), 이 화면이 맨 위일 때만
        void Leave(Action next)
        {
            if (done || Nav?.Current != this) return;
            done = true;
            next?.Invoke();
        }
    }
}
