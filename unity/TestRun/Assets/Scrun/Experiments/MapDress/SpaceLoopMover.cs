using System.Collections.Generic;
using UnityEngine;

namespace Scrun
{
    // 맵 위 움직이는 연출(11/30 상준 "움직이는 연출부터", 계획 0088). 입자 효과 대신 물체의 움직임으로 생동감(상준 취향 11/27).
    //  - Loop: 시간에 따라 경로를 계속 오감(비행선·탐사차). pingPong이면 왕복
    //  - Trigger: 러너가 맵 위 triggerAt을 지나면 한 번(로켓 이륙·착륙선·드론 앞지르기). 러너가 그 앞으로 다시 오면(다음 바퀴) 처음으로
    //  - bob·spin·pulse: 위아래 흔들림, 제자리 돌기, 발광 숨쉬기(재질은 안 바꾸고 MaterialPropertyBlock)
    // 실행 중엔 Update가, 편집기 배치 촬영에선 Tick을 직접 부름. 장면엔 설정만 저장
    public class SpaceLoopMover : MonoBehaviour
    {
        public enum Kind { Loop, Trigger }
        public enum Ease { Linear, In, Out, InOut }

        public Kind kind = Kind.Loop;
        public List<Vector3> path = new List<Vector3>();   // 월드 위치
        public float speed = 4f;                            // Loop: m/s
        public bool pingPong = true;
        public float triggerAt;                             // Trigger: 맵 위 거리(m)
        public float duration = 10f, startDelay = 0f;
        public Ease ease = Ease.Linear;
        public bool faceAlong = true;                       // 진행 방향을 봄
        public float yawOffset;                             // 모델 앞이 +Z가 아니면
        public bool upright;                                // 로켓처럼 세운 채로(방향은 안 바꿈)
        public float tilt;                                  // upright일 때 진행에 따라 기울 각도(이륙 로켓)
        public bool hideBefore, hideAfter;                  // Trigger 전엔 안 보이게(내려앉는 것) / 끝나면 안 보이게(날아가 버린 로켓)
        public Vector3 tumbleAxis = Vector3.forward;         // 넘어지는 축(물체 기준)
        public float tumbleDeg;                             // 진행에 따라 넘어지는 각도(무너지는 얼음 조각)
        public float bob, bobPeriod = 6f, spin, phase;
        public float pulse, pulsePeriod = 3f;               // 발광 세기 0..1 흔들림
        public Transform flame;                             // 로켓 불꽃(Trigger 동안만 켬, 길이 = 진행 정도)
        public RunnerController runner;

        float t; bool started; Vector3 basePos; Quaternion baseRot; bool baseSaved; Vector3 flameScale; Renderer[] all;
        MaterialPropertyBlock mpb; Renderer[] rs; Color[] baseEmit;
        static readonly int Emis = Shader.PropertyToID("_EmissionColor");

        void Awake() { if (!runner) runner = FindAnyObjectByType<RunnerController>(); Save(); }
        void Update() { if (Application.isPlaying) Tick(Time.deltaTime, runner ? runner.TrackDistance : 0f); }

        void Save()
        {
            if (baseSaved) return;
            basePos = transform.position; baseRot = transform.rotation; baseSaved = true;
            if (flame) flameScale = flame.localScale;
            all = GetComponentsInChildren<Renderer>(true);
            if (pulse > 0f)
            {
                rs = GetComponentsInChildren<Renderer>(); baseEmit = new Color[rs.Length];
                for (int i = 0; i < rs.Length; i++) baseEmit[i] = rs[i].sharedMaterial && rs[i].sharedMaterial.HasProperty(Emis) ? rs[i].sharedMaterial.GetColor(Emis) : Color.black;
            }
        }

        public void ResetMover() { t = 0f; started = false; if (baseSaved) transform.SetPositionAndRotation(basePos, baseRot); if (flame) flame.gameObject.SetActive(false); }
        public bool Started => started;

        public void Tick(float dt, float runnerDist)
        {
            Save();
            float p = -1f;
            if (kind == Kind.Loop)
            {
                t += dt;
                float len = PathLength(); if (len > 0.01f && path.Count > 1)
                {
                    float u = t * speed / len;
                    p = pingPong ? Mathf.PingPong(u, 1f) : Mathf.Repeat(u, 1f);
                }
            }
            else
            {
                float lap = runner && runner.Track ? runner.Track.LapLength : 3000f;
                float rel = Mathf.Repeat(runnerDist - triggerAt + lap * 0.5f, lap) - lap * 0.5f;   // 트리거 기준 앞(−)/뒤(+)
                if (rel < -40f) { if (started || t > 0f) ResetMover(); }
                else if (rel >= 0f && !started) { started = true; t = 0f; }
                if (started) t += dt;
                p = Mathf.Clamp01((t - startDelay) / Mathf.Max(0.01f, duration));
                p = Apply(ease, p);
                bool show = !(hideBefore && !started) && !(hideAfter && p >= 1f);
                foreach (var rr in all) if (rr && (!flame || rr.transform != flame)) rr.enabled = show;
                if (flame)
                {
                    bool on = show && started && t > startDelay && p < 1f; flame.gameObject.SetActive(on);
                    // 타오르듯 떨림(길이 ±9%, 굵기 ±5%, 빠르게) + 처음엔 짧게 시작해 길어짐
                    float fl = 1f + 0.09f * Mathf.Sin(t * 31f) * Mathf.Sin(t * 17.3f + 1.1f), fw = 1f + 0.05f * Mathf.Sin(t * 23f + 0.4f);
                    if (on) flame.localScale = Vector3.Scale(flameScale, new Vector3(fw, Mathf.Lerp(0.6f, 1.6f, Mathf.Min(1f, p * 4f)) * fl, fw));
                }
            }
            var pos = basePos; var rot = baseRot;
            if (p >= 0f && path.Count > 1)
            {
                pos = Eval(p, out var tan);
                if (faceAlong && !upright && tan.sqrMagnitude > 1e-4f) rot = Quaternion.LookRotation(new Vector3(tan.x, 0f, tan.z).normalized, Vector3.up) * Quaternion.Euler(0f, yawOffset, 0f);
                if (upright && tilt > 0f) rot = baseRot * Quaternion.Euler(Mathf.Clamp(p * tilt * 2f, 0f, tilt), 0f, 0f);   // 이륙 로켓: 올라가며 조금 기울기
                if (tumbleDeg != 0f) rot = baseRot * Quaternion.AngleAxis(tumbleDeg * p, tumbleAxis);
            }
            float time = (Application.isPlaying ? Time.time : t) + phase;
            if (bob > 0f) pos += Vector3.up * Mathf.Sin(time / bobPeriod * Mathf.PI * 2f) * bob;
            if (spin != 0f) rot = rot * Quaternion.Euler(0f, time * spin, 0f);
            transform.SetPositionAndRotation(pos, rot);
            if (pulse > 0f && rs != null)
            {
                mpb ??= new MaterialPropertyBlock();
                float k = 1f + pulse * Mathf.Sin(time / pulsePeriod * Mathf.PI * 2f);
                for (int i = 0; i < rs.Length; i++) { if (!rs[i]) continue; rs[i].GetPropertyBlock(mpb); mpb.SetColor(Emis, baseEmit[i] * k); rs[i].SetPropertyBlock(mpb); }
            }
        }

        static float Apply(Ease e, float x)
        {
            switch (e)
            {
                case Ease.In: return x * x * x;
                case Ease.Out: return 1f - Mathf.Pow(1f - x, 3f);
                case Ease.InOut: return x * x * (3f - 2f * x);
                default: return x;
            }
        }

        float PathLength() { float l = 0f; for (int i = 1; i < path.Count; i++) l += Vector3.Distance(path[i - 1], path[i]); return l; }

        // 꺾인 선 위를 거리 비율로(모서리는 그대로, 경로 점을 촘촘히 주면 부드러움)
        Vector3 Eval(float p, out Vector3 tangent)
        {
            float len = PathLength(), want = p * len, acc = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                float seg = Vector3.Distance(path[i - 1], path[i]);
                if (acc + seg >= want || i == path.Count - 1)
                {
                    float f = seg > 0f ? Mathf.Clamp01((want - acc) / seg) : 0f;
                    tangent = path[i] - path[i - 1];
                    return Vector3.Lerp(path[i - 1], path[i], f);
                }
                acc += seg;
            }
            tangent = Vector3.forward; return path[0];
        }
    }
}
