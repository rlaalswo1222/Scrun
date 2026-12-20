using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // G-04 친구 0명 화면 출발대의 우주복 캐릭터(계획 0094, 상준 프로토 home.js padMini astro + startMotion, MOTION_PLAN.greet).
    // 3D 렌더 그림 묶음(Resources/Friends, unity/tools/friends_pad_assets.py)을 한 장씩 넘긴다: 바탕은 쉬기 반복(4초), 들어오면 0.45초 뒤
    // 손 흔들기 한 번(10분에 한 번만, 탭을 오갈 때마다 흔들지 않게), 그 뒤 8–12초마다 쉬기 한 바퀴가 끝나는 자리에서 손 흔들기.
    // 두 동작 다 쉬기 첫 장면에서 시작해 그 장면으로 끝나게 렌더돼 바꿔 끼워도 안 튐. 무대 뒤 빛(.stage-glow) 밝기 숨쉬기(.75–1, 3.2초)도 같이.
    // 그림은 처음 Play할 때 불러오고(친구가 있는 사람은 안 불러옴) Release로 내려놓음(친구가 생겼을 때·화면을 없앨 때). 보이는 동안만 Play
    public sealed class PadAstro
    {
        // Resources 안 폴더와 그림 묶음 이름(AppSceneBuilder가 가져오기 설정에 같이 씀)
        public const string ResourceDir = "Friends";
        public static readonly string[] SheetNames = { "AstroIdle", "AstroWave" };

        internal readonly struct Clip
        {
            public readonly string Name;
            public readonly float X, Y, W, H, Fps;
            public readonly int Frames, Cols;
            public readonly bool Loop;

            public Clip(string name, float x, float y, float w, float h, int frames, int cols, float fps, bool loop)
            {
                Name = name; X = x; Y = y; W = w; H = h; Frames = frames; Cols = cols; Fps = fps; Loop = loop;
            }
        }

        // 프로토 pad_motion_astro_meta.js(무대 1배 좌표). padMini는 빈 자리가 있으면 처음 자리를 오른쪽으로 38 옮기지만, 동작을 바꿔 끼울 때
        // (sheetStyle) 이 값으로 돌아가 들어온 지 0.45초 뒤부터는 늘 이 자리로 보임. 38 옮긴 자리는 캐릭터가 로켓에 겹쳐서 보이는 자리를 따름
        internal static readonly Clip Idle = new Clip(SheetNames[0], 129f, 65f, 113f, 229f, 48, 8, 12f, true);
        internal static readonly Clip Wave = new Clip(SheetNames[1], 111f, 65f, 138f, 229f, 58, 8, 24f, false);
        const double EnterDelayS = 0.45, EnterEveryS = 600, GlowPeriodS = 3.2;
        const long StepMs = 33, PreloadMs = 300; // 가장 빠른 동작 24fps보다 촘촘하게(UiMotion.Float와 같은 간격)

        static double lastEnterWave = double.NegativeInfinity; // 실제로 손을 흔들기 시작한 때(0.45초 안에 떠나면 기록 안 함)

        readonly VisualElement astro, glow;
        readonly Dictionary<string, Sprite[]> sprites = new Dictionary<string, Sprite[]>();
        AstroMotion motion;
        IVisualElementScheduledItem tick;
        string shownClip;
        int shownFrame = -1;
        double started;
        bool playing, enterPending;

        static double Now => Time.realtimeSinceStartupAsDouble;

        public PadAstro(VisualElement astro, VisualElement glow)
        {
            this.astro = astro;
            this.glow = glow;
        }

        public bool Playing => playing;

        public void Play()
        {
            if (playing) return;
            playing = true;
            double now = Now;
            started = now;
            motion = new AstroMotion(now, () => UnityEngine.Random.value);
            enterPending = now - lastEnterWave > EnterEveryS;
            if (enterPending) motion.WaveAt(now + EnterDelayS);
            Step();
            tick ??= astro.schedule.Execute(Step).Every(StepMs);
            tick.Resume();
            // 손 흔들기 묶음은 미리(프로토도 300ms에 받아 둠): 바꿔 끼우는 순간 불러오면 멈칫한 만큼 앞 장들이 건너뛰어짐
            astro.schedule.Execute(() => { if (playing) Sprites(Wave); }).ExecuteLater(PreloadMs);
        }

        public void Pause()
        {
            playing = false;
            tick?.Pause();
        }

        // 그림 묶음(ASTC 약 13 MB)과 잘라 만든 Sprite를 내려놓음. 다시 Play하면 다시 불러옴
        public void Release()
        {
            Pause();
            astro.style.backgroundImage = StyleKeyword.Null;
            shownClip = null;
            shownFrame = -1;
            foreach (var list in sprites.Values)
            {
                if (list == null || list.Length == 0) continue;
                var tex = list[0].texture;
                foreach (var s in list) DestroySprite(s);
                Resources.UnloadAsset(tex);
            }
            sprites.Clear();
        }

        static void DestroySprite(Sprite s)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(s);
            else UnityEngine.Object.DestroyImmediate(s);
        }

        void Step()
        {
            if (!playing || motion == null) return;
            double now = Now;
            int frame = motion.Frame(now);
            if (enterPending && motion.EnterWaveStarted) { enterPending = false; lastEnterWave = now; }
            Show(motion.Current, frame);
            float b = 0.5f - 0.5f * Mathf.Cos((float)((now - started) / GlowPeriodS * Math.PI * 2.0));
            glow.style.opacity = 0.75f + 0.25f * b;
        }

        void Show(Clip clip, int frame)
        {
            if (clip.Name == shownClip && frame == shownFrame) return;
            var frames = Sprites(clip);
            if (frames == null) return;
            if (clip.Name != shownClip)
            {
                astro.style.left = clip.X;
                astro.style.top = clip.Y;
                astro.style.width = clip.W;
                astro.style.height = clip.H;
            }
            shownClip = clip.Name;
            shownFrame = frame;
            astro.style.backgroundImage = new StyleBackground(frames[Mathf.Clamp(frame, 0, frames.Length - 1)]);
        }

        // 묶음 한 장 = (가로 / 열) × (세로 / 줄), 왼쪽 위부터 줄마다(프로토 background-position과 같은 순서)
        Sprite[] Sprites(Clip clip)
        {
            if (sprites.TryGetValue(clip.Name, out var got)) return got;
            var tex = Resources.Load<Texture2D>($"{ResourceDir}/{clip.Name}");
            if (tex == null)
            {
                Debug.LogError($"[친구] 캐릭터 그림이 없음: Resources/{ResourceDir}/{clip.Name}");
                sprites[clip.Name] = null;
                return null;
            }
            int rows = (clip.Frames + clip.Cols - 1) / clip.Cols;
            float fw = tex.width / (float)clip.Cols, fh = tex.height / (float)rows;
            var list = new Sprite[clip.Frames];
            for (int i = 0; i < clip.Frames; i++)
            {
                int col = i % clip.Cols, row = i / clip.Cols;
                var rect = new Rect(col * fw, tex.height - (row + 1) * fh, fw, fh);
                list[i] = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                list[i].name = $"{clip.Name}_{i}";
            }
            sprites[clip.Name] = list;
            return list;
        }
    }

    // 캐릭터 동작 순서(프로토 startMotion의 tick). 시각(초)을 받아 지금 동작과 장 번호를 돌려줌. 그림·화면과 떼어 테스트
    internal sealed class AstroMotion
    {
        readonly Func<double> random; // 0–1
        double t0, nextWave, waveAt = double.PositiveInfinity;

        public PadAstro.Clip Current { get; private set; } = PadAstro.Idle;
        public bool EnterWaveStarted { get; private set; } // WaveAt로 건 손 흔들기가 시작됐는지

        public AstroMotion(double now, Func<double> random)
        {
            this.random = random;
            t0 = now;
            Later(now);
        }

        // 가끔 할 손 흔들기: 8–12초 뒤 첫 쉬기 한 바퀴 끝
        void Later(double now) => nextWave = now + 8.0 + 4.0 * random();

        // 들어올 때 한 번: 그 시각이 되면 바로(쉬기 중간이어도) 바꿈
        public void WaveAt(double at) => waveAt = at;

        public int Frame(double now)
        {
            if (Current.Loop && now >= waveAt) { waveAt = double.PositiveInfinity; EnterWaveStarted = true; Start(PadAstro.Wave, now); return 0; }
            var c = Current;
            int i = (int)Math.Floor((now - t0) * c.Fps);
            if (i < 0) return 0;
            if (!c.Loop)
            {
                if (i < c.Frames) return i;
                Start(PadAstro.Idle, now);
                Later(now);
                return 0;
            }
            if (i < c.Frames) return i;
            t0 += (i / c.Frames) * c.Frames / (double)c.Fps;
            i %= c.Frames;
            if (now < nextWave) return i;
            Start(PadAstro.Wave, now);
            return 0;
        }

        void Start(PadAstro.Clip clip, double now)
        {
            Current = clip;
            t0 = now;
        }
    }
}
