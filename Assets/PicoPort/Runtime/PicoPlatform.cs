// PICO-only hooks the synced QuestSaber code calls (patched in by Tools/sync_from_quest.py).
using System;
using UnityEngine;

namespace QuestSaber
{
    internal static class PicoPlatform
    {
        /// <summary>Floor tracking origin through the PICO API (in addition to the OpenXR call of the
        /// shared code). mustSucceed = game start: always set, which forces a fresh floor.</summary>
        internal static void SetFloorOrigin(bool mustSucceed)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                Unity.XR.PXR.PXR_System.GetTrackingOrigin(out Unity.XR.PXR.PxrTrackingOrigin mode);
                if (mustSucceed || mode != Unity.XR.PXR.PxrTrackingOrigin.Floor)
                    Unity.XR.PXR.PXR_System.SetTrackingOrigin(Unity.XR.PXR.PxrTrackingOrigin.Floor);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MrSaber] Tracking origin (PICO): " + ex.Message);
            }
#endif
        }
    }
}
