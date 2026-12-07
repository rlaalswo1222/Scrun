using UnityEngine;

namespace Scrun.Experiments
{
    // 실험 영상용(12/06 v19 확인): 켜지면 게임 시간을 30fps로 고정하고, 정해 둔 속도 계획대로 FakeSpeedSource 속도를 바꾸며
    // 매 장면 Main Camera를 PNG로 저장한다(HUD는 안 찍힘). 장면마다 속도·맵 위치·배율을 log.csv에 적는다. 끝나면 스스로 꺼진다.
    // 재생 중에만 붙여 쓰고 장면에 저장하지 않는다.
    public class SpeedRampRecorder : MonoBehaviour
    {
        public string folder = "/tmp/speed_ramp";
        public int width = 1280, height = 590;
        // (초, km/h) 점들을 잇는 속도 계획
        public Vector2[] plan = { new Vector2(0, 7), new Vector2(3, 7), new Vector2(5, 11), new Vector2(8.5f, 11), new Vector2(10.5f, 17), new Vector2(17, 17) };
        // 카메라가 한 장면에 한 번만 그리게(RT에 직접). 모션 블러처럼 앞 장면을 기억하는 효과가 두 번 그리면 틀어짐(12/06)
        public bool singleRender = true;
        // 12/08 변주 영상: "초|명령|값" 순서대로 그 시각에 실행. var = AvatarGaitDriver.PlayVariation(값), track = 맵 위치로 순간이동(카메라도 붙임)
        public string[] cues;
        int cueAt;
        RunnerController runner; FakeSpeedSource fake; Camera cam; RenderTexture rt; Texture2D tex;
        int i; float t; System.Text.StringBuilder log; RenderTexture oldTarget;
        public bool Done { get; private set; }

        public float KmhAt(float s)
        {
            if (s <= plan[0].x) return plan[0].y;
            for (int k = 0; k < plan.Length - 1; k++)
                if (s <= plan[k + 1].x) return Mathf.Lerp(plan[k].y, plan[k + 1].y, Mathf.InverseLerp(plan[k].x, plan[k + 1].x, s));
            return plan[plan.Length - 1].y;
        }

        void OnEnable()
        {
            System.IO.Directory.CreateDirectory(folder);
            runner = GetComponent<RunnerController>(); fake = GetComponent<FakeSpeedSource>(); cam = Camera.main;
            rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            Time.captureFramerate = 30; i = 0; t = 0f; Done = false; cueAt = 0;
            log = new System.Text.StringBuilder("frame,sec,kmh,track_m,scale,gait,fov\n");
            if (singleRender) { oldTarget = cam.targetTexture; cam.targetTexture = rt; StartCoroutine(Grab()); }
        }

        System.Collections.IEnumerator Grab()
        {
            var eof = new WaitForEndOfFrame();
            while (enabled)
            {
                yield return eof;
                if (!enabled) yield break;
                Save();
            }
        }

        void Save()
        {
            if (t > plan[plan.Length - 1].x) { Done = true; enabled = false; return; }
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, width, height), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "f_" + i.ToString("0000") + ".png"), tex.EncodeToPNG());
            var d = GetComponentInChildren<AvatarGaitDriver>();
            log.Append(i).Append(',').Append(t.ToString("F3")).Append(',').Append(runner ? runner.SpeedKmh.ToString("F2") : "").Append(',')
               .Append(runner ? runner.TrackDistance.ToString("F1") : "").Append(',').Append(runner ? runner.WorldScale.ToString("F2") : "").Append(',')
               .Append(d ? d.gaitLabel : "").Append(',').Append(cam.fieldOfView.ToString("F1")).Append('\n');
            i++; t += 1f / 30f;
        }

        void OnDisable()
        {
            Time.captureFramerate = 0; Done = true;
            if (singleRender && cam) cam.targetTexture = oldTarget;
            if (log != null) System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "log.csv"), log.ToString());
            if (rt) { rt.Release(); Destroy(rt); }
            if (tex) Destroy(tex);
        }

        void Update()
        {
            if (fake) { fake.Add(-1000f); fake.Add(KmhAt(t)); }
            while (cues != null && cueAt < cues.Length)
            {
                var c = cues[cueAt].Split('|'); if (c.Length < 3 || float.Parse(c[0]) > t) break;
                if (c[1] == "var") { var d = GetComponentInChildren<AvatarGaitDriver>(); if (d) d.PlayVariation(c[2]); }
                else if (c[1] == "track" && runner) { runner.TeleportTrack(float.Parse(c[2])); var fc = cam ? cam.GetComponent<FollowCamera>() : null; if (fc) fc.Snap(); }
                cueAt++;
            }
        }

        void LateUpdate()
        {
            if (singleRender) return;
            if (t > plan[plan.Length - 1].x) { Done = true; enabled = false; return; }
            var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, width, height), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "f_" + i.ToString("0000") + ".png"), tex.EncodeToPNG());
            var d = GetComponentInChildren<AvatarGaitDriver>();
            log.Append(i).Append(',').Append(t.ToString("F3")).Append(',').Append(runner ? runner.SpeedKmh.ToString("F2") : "").Append(',')
               .Append(runner ? runner.TrackDistance.ToString("F1") : "").Append(',').Append(runner ? runner.WorldScale.ToString("F2") : "").Append(',')
               .Append(d ? d.gaitLabel : "").Append('\n');
            i++; t += 1f / 30f;
        }
    }
}
