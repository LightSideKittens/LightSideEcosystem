using UnityEngine;

namespace LightSide.Promo
{
    /// <summary>How far the popups of a film stand shown, for the veils the films lay behind them.</summary>
    internal static class Popups
    {
        /// <summary>How shown <paramref name="popup"/>'s content stands: its group's alpha while it shows, zero once it went.</summary>
        public static float Shown(UniPopup popup)
        {
            if (!popup.IsShown || popup.Content == null) return 0f;
            return popup.Content.TryGetComponent<CanvasGroup>(out var group) ? group.alpha : 1f;
        }
    }
}
