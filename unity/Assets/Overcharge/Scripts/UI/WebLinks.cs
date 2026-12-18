using System.Runtime.InteropServices;
using UnityEngine;

namespace Overcharge
{
    /// <summary>Opens the feedback form. In the browser it navigates the same tab (no pop-up blocker problems).</summary>
    public static class WebLinks
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OC_GoTo(string url);
#endif

        public static void OpenFeedback(int bestPosition)
        {
            string url = AiClient.Site() + "/feedback?sid=" + GameSession.SessionId + (bestPosition > 0 ? "&pos=" + bestPosition : "");
#if UNITY_WEBGL && !UNITY_EDITOR
            OC_GoTo(url);
#else
            Application.OpenURL(url);
#endif
        }
    }
}
