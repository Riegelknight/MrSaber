// PICO port of QuestSaber's MetaPerformance: only what the shared code reads (debug log numbers).
// The frame rate follows the display (the PICO runtime paces the frames); hitches are counted here.
using UnityEngine;

namespace QuestSaber
{
    public static class MetaPerformance
    {
        public static int FrameRateRepairs => 0;
        public static int TotalHitches { get; private set; }
        public static float PeakFrameMs { get; private set; }
        public static int UnityTargetFrameRate => Application.targetFrameRate;

        public static float SafeDisplayRefreshHz()
        {
            float hz = 0f;
            try { hz = UnityEngine.XR.XRDevice.refreshRate; } catch { }
            return hz > 1f ? hz : 72f;
        }

        internal static void ReportFrame(float dt)
        {
            float ms = dt * 1000f;
            if (ms > PeakFrameMs) PeakFrameMs = ms;
            if (dt > 1.5f / SafeDisplayRefreshHz()) TotalHitches++;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            var go = new GameObject("[PICO] Performance");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<PicoPerformanceBehaviour>();
        }
    }

    internal sealed class PicoPerformanceBehaviour : MonoBehaviour
    {
        private int _skip = 120;   // the first frames after loading are always long

        private void Start()
        {
            // never the 30 fps Android default: render at the display rate
            Application.targetFrameRate = Mathf.RoundToInt(MetaPerformance.SafeDisplayRefreshHz());
        }

        private void Update()
        {
            if (_skip > 0) { _skip--; return; }
            MetaPerformance.ReportFrame(Time.unscaledDeltaTime);
        }
    }
}
