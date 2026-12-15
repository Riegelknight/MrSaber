// PICO port of QuestSaber's MetaHaptics: the native PICO impulse (the most reliable path on the
// PICO 4, MrSaber v1.1). Returns false off-device, then the caller uses the Unity XR impulse.
using UnityEngine;

namespace QuestSaber
{
    internal static class MetaHaptics
    {
        internal static bool TryPlayEnvelope(SaberSide side, float amplitude, float duration)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var vibrate = side == SaberSide.Left
                    ? Unity.XR.PXR.PXR_Input.VibrateType.LeftController
                    : Unity.XR.PXR.PXR_Input.VibrateType.RightController;
                int ms = Mathf.Clamp(Mathf.RoundToInt(duration * 1000f), 1, 65535);
                Unity.XR.PXR.PXR_Input.SendHapticImpulse(vibrate, Mathf.Clamp01(amplitude), ms);
                return true;
            }
            catch { return false; }
#else
            return false;
#endif
        }
    }
}
