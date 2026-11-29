using UnityEngine;

namespace Scrun
{
    // 우주 루프 구간 불러오기: 러너 근처 구간만 켠다(지금 구간 + 경계에서 pad m 안의 이웃).
    // 구간마다 따라붙는 연출(입자 등)도 같이 켜고 끈다. 아이폰에서 그리는 양을 한 구간 수준으로 유지하기 위함.
    public class SpaceLoopStreamer : MonoBehaviour
    {
        [SerializeField] RunnerController runner;
        [SerializeField] GameObject[] zoneRoots = new GameObject[5];
        [SerializeField] GameObject[] zoneFx = new GameObject[5];
        [SerializeField] float zoneLength = 600f;
        [SerializeField] float pad = 150f;
        [SerializeField] float fxPad = 40f;
        [SerializeField] float editorDistance = 900f;
        // 구간마다 "들어가기 전 몇 m부터 켤지"(음수 = pad). 11/28 경계 터널: 화성(1)은 터널 안(585m)에서 켜야 구름 하늘에 화성 절벽이 안 뜸
        [SerializeField] float[] enterPad = new float[0];
        // 구간 연출(입자)을 구간 끝 몇 m 뒤까지 둘지(설정 안 하면 fxPad). 경계 터널 안에서 끄려면 작은 값이나 음수(끝보다 앞에서 끔)
        [SerializeField] float[] fxExitPad = new float[0];
        [SerializeField] bool[] fxExitSet = new bool[0];
        // 구간 자체(지형·하늘 메쉬)를 구간 끝 몇 m 뒤까지 둘지(설정 안 하면 pad). 얼음 구간의 큰 오로라가 달 하늘에 남지 않게 터널 안에서 끔(11/28)
        [SerializeField] float[] rootExitPad = new float[0];
        [SerializeField] bool[] rootExitSet = new bool[0];

        public void SetRootExitPad(int zone, float m, bool on)
        {
            Grow(ref rootExitPad, 0f); Grow(ref rootExitSet);
            rootExitPad[zone] = m; rootExitSet[zone] = on;
        }
        public void SetFxExitPad(int zone, float m, bool on)
        {
            Grow(ref fxExitPad, 0f); Grow(ref fxExitSet);
            fxExitPad[zone] = m; fxExitSet[zone] = on;
        }
        public void SetEnterPad(int zone, float m)
        {
            Grow(ref enterPad, -1f);
            enterPad[zone] = m;
        }

        // 배열을 구간 수만큼 늘린다(편집기에서 설정할 때만 불림)
        void Grow(ref float[] a, float fill)
        {
            if (a != null && a.Length >= zoneRoots.Length) return;
            var n = new float[zoneRoots.Length];
            for (int i = 0; i < n.Length; i++) n[i] = a != null && i < a.Length ? a[i] : fill;
            a = n;
        }
        void Grow(ref bool[] a)
        {
            if (a != null && a.Length >= zoneRoots.Length) return;
            var n = new bool[zoneRoots.Length];
            for (int i = 0; i < n.Length; i++) n[i] = a != null && i < a.Length && a[i];
            a = n;
        }

        public void SetEditorDistance(float d) { editorDistance = d; Refresh(); }

        void LateUpdate() => Refresh();

        bool Near(int i, float s, float p, bool fx = false)
        {
            // 루프라 한 바퀴 앞·뒤도 본다(매 프레임 배열을 만들지 않게 세 번 직접 비교 → 아이폰 GC 끊김 방지)
            float lap = zoneRoots.Length * zoneLength;
            float before = enterPad != null && i < enterPad.Length && enterPad[i] >= 0 ? Mathf.Min(enterPad[i], p) : p;
            float after = fx
                ? (fxExitSet != null && i < fxExitSet.Length && fxExitSet[i] && i < fxExitPad.Length ? fxExitPad[i] : p)
                : (rootExitSet != null && i < rootExitSet.Length && rootExitSet[i] && i < rootExitPad.Length ? rootExitPad[i] : p);
            float a = i * zoneLength - before, b = (i + 1) * zoneLength + after;
            return In(s, a, b) || In(s - lap, a, b) || In(s + lap, a, b);
        }

        static bool In(float x, float a, float b) => x >= a && x <= b;

        public void Refresh()
        {
            float lap = zoneRoots.Length * zoneLength;
            float s = Mathf.Repeat(runner && Application.isPlaying ? runner.TrackDistance : editorDistance, lap);
            for (int i = 0; i < zoneRoots.Length; i++)
            {
                if (zoneRoots[i]) { bool on = Near(i, s, pad); if (zoneRoots[i].activeSelf != on) zoneRoots[i].SetActive(on); }
                if (i < zoneFx.Length && zoneFx[i]) { bool on = Near(i, s, fxPad, true);if (zoneFx[i].activeSelf != on) zoneFx[i].SetActive(on); }
            }
        }
    }
}
