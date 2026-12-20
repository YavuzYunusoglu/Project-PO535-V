using TMPro;
using UnityEngine;

namespace UIFeedback
{
    // TMP can retain the previous SDF scale on fixed-size panels when the canvas
    // shrinks. Rebuild visible labels once on resize, including open modal canvases.
    internal static class ScreenTextScale
    {
        private static Vector2Int previousSize;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Initialize()
        {
            previousSize = default;
            Canvas.preWillRenderCanvases -= Refresh;
            Canvas.preWillRenderCanvases += Refresh;
        }

        private static void Refresh()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == previousSize) return;
            previousSize = size;

            foreach (var label in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None))
            {
                if (!label.isActiveAndEnabled) continue;
                label.havePropertiesChanged = true;
                label.SetVerticesDirty();
            }
        }
    }
}
