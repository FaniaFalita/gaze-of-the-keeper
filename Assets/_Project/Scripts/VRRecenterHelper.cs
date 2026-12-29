using UnityEngine;

/// <summary>
/// Provides a unified public RecenterView() entry point for both Unity Editor
/// emulation and Cardboard Android runtime.
/// </summary>
public class VRRecenterHelper : MonoBehaviour
{
    /// <summary>
    /// Recenters the VR camera orientation.
    /// Calls GvrEditorEmulator.Instance.Recenter() in Unity Editor and
    /// GvrCardboardHelpers.Recenter() on Android builds.
    /// </summary>
    public void RecenterView()
    {
#if UNITY_EDITOR
        if (GvrEditorEmulator.Instance != null)
        {
            GvrEditorEmulator.Instance.Recenter();
        }
        else
        {
            Debug.LogWarning("[VRRecenterHelper] GvrEditorEmulator.Instance not found in scene.");
        }
#elif UNITY_ANDROID
        GvrCardboardHelpers.Recenter();
#else
        GvrCardboardHelpers.Recenter();
#endif
    }
}
