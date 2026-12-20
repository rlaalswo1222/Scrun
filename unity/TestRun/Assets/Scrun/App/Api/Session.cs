using System;
using Newtonsoft.Json;

namespace Scrun.App
{
    // 이 기기의 로그인 상태. access·refresh 토큰은 ISecureStore(아이폰 키체인)에만 저장하고 로그에 찍지 않는다.
    // 가입용 토큰(30분)은 저장하지 않는다(앱을 껐다 켜면 카카오 로그인부터 다시).
    public sealed class Session
    {
        const string StoreKey = "session.v1";

        readonly ISecureStore store;

        public string AccessToken { get; private set; }
        public string RefreshToken { get; private set; }
        public string SignupToken { get; private set; }

        public bool IsLoggedIn => RefreshToken != null;
        public bool IsSigningUp => SignupToken != null && !IsLoggedIn;

        // 로그인이 바뀔 때마다(로그인·가입 시작·가입·로그아웃) 오른다. 재발급(같은 로그인의 토큰 교체)으로는 안 바뀐다.
        // 재발급·재시도가 도는 사이 로그인이 바뀌었으면 그 결과를 버리는 데 쓴다(남의 계정으로 섞이지 않게).
        internal int Epoch { get; private set; }

        // 로그아웃 중에는 재발급이 거절돼도 Expired를 보내지 않는다(사용자가 스스로 나가는 중)
        internal bool LoggingOut;

        // 재발급이 거절돼 다시 로그인해야 할 때(다른 기기에서 탈취 의심, refresh 만료 등). 화면은 로그인으로 보낸다.
        public event Action Expired;

        // 로그인이 바뀜(새 로그인·가입·로그아웃·재로그인 필요). 이 로그인의 캐시를 버리는 데 씀(ResponseCache, 계획 0074)
        internal event Action LoginChanged;

        // 지금 access 토큰을 이 실행에서 받은 때(UTC, 기기 시계). 만료를 기기 시계가 틀려도 맞게 어림하려고(ApiClient, 계획 0074).
        // 저장소에서 읽은 토큰은 null(언제 받았는지 모름 → 토큰의 exp를 기기 시계로 봄)
        internal DateTime? AccessReceivedUtc { get; private set; }

        public Session(ISecureStore store)
        {
            this.store = store;
            string json;
            try
            {
                json = store.Get(StoreKey);
            }
            catch (Exception e)
            {
                // 키체인을 못 읽어도 앱은 떠야 한다: 로그인 안 된 상태로 시작(저장된 값은 지우지 않음, 다음 실행에 다시 읽음)
                UnityEngine.Debug.LogException(e);
                return;
            }
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var saved = JsonConvert.DeserializeObject<Saved>(json);
                if (!string.IsNullOrEmpty(saved?.a) && !string.IsNullOrEmpty(saved.r))
                {
                    AccessToken = saved.a;
                    RefreshToken = saved.r;
                    return;
                }
            }
            catch (JsonException) { }
            Persist(() => store.Delete(StoreKey)); // 깨졌거나 반쪽인 값은 버리고 다시 로그인
        }

        // 로그인·가입으로 새 토큰을 받음(로그인이 바뀜)
        internal void SetTokens(string access, string refresh)
        {
            Save(access, refresh);
            SignupToken = null;
            Epoch++;
            NotifyLoginChanged();
        }

        // 재발급: 같은 로그인의 토큰만 바꿈
        internal void RotateTokens(string access, string refresh) => Save(access, refresh);

        void Save(string access, string refresh)
        {
            if (string.IsNullOrEmpty(access) || string.IsNullOrEmpty(refresh))
                throw new ApiException(ApiFailure.BadResponse, "서버가 토큰을 주지 않았습니다.");
            AccessToken = access;
            RefreshToken = refresh;
            AccessReceivedUtc = DateTime.UtcNow;
            Persist(() => store.Set(StoreKey, JsonConvert.SerializeObject(new Saved { a = access, r = refresh })));
        }

        // 처음 온 사람: 예전 로그인이 남아 있어도 지우고 가입용 토큰만 둔다(가입 중에 예전 계정으로 API가 나가지 않게)
        internal void BeginSignup(string token)
        {
            if (string.IsNullOrEmpty(token))
                throw new ApiException(ApiFailure.BadResponse, "서버가 가입용 토큰을 주지 않았습니다.");
            Clear();
            SignupToken = token;
        }

        // 로그인이 끝남(로그아웃·재로그인 필요·새 가입 시작). 이 계정의 것으로 폰에 남겨 둔 것을 지울 때 듣는다(예: 못 올린 보정)
        public static event Action Cleared;

        // 사람이 바뀔 수 있는 끝(로그아웃·새 가입 시작·계정 삭제). 토큰 만료로 같은 사람이 다시 로그인해야 할 때는 안 옴.
        // 그 사람의 기록이 아니라 기기에 남긴 생활 정보(예: 다닌 헬스장 위치, 계획 0115)를 지울 때 듣는다
        public static event Action SignedOut;

        // 로그아웃·재로그인 필요. 저장된 토큰도 지운다. expired = 토큰 만료(같은 사람이 다시 로그인할 수 있음)
        internal void Clear(bool expired = false)
        {
            AccessToken = RefreshToken = SignupToken = null;
            AccessReceivedUtc = null;
            Epoch++;
            Persist(() => store.Delete(StoreKey));
            NotifyLoginChanged();
            try { Cleared?.Invoke(); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); } // 정리 실패가 로그아웃을 막지 않게
            if (expired) return;
            try { SignedOut?.Invoke(); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
        }

        // 기준은 메모리의 로그인 상태이고, 기기 저장(키체인)은 최선만 다한다. 저장·삭제가 실패해도
        // 로그인 전환(Epoch·가입용 토큰·Expired)은 끝까지 해야 옛 로그인이 되살아나지 않는다.
        // 저장 실패면 이번 실행 동안만 로그인 유지, 삭제 실패면 다음 실행에 옛 토큰이 보일 수 있다(서버가 거절하면 다시 로그인).
        static void Persist(Action write)
        {
            try
            {
                write();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
            }
        }

        void NotifyLoginChanged()
        {
            try { LoginChanged?.Invoke(); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); } // 캐시 정리 실패가 로그인 전환을 막지 않게
        }

        internal void Expire()
        {
            Clear(expired: true);
            if (!LoggingOut) Expired?.Invoke();
        }

        class Saved
        {
            public string a;
            public string r;
        }
    }
}
