using UnityEngine;
using UnityEngine.AddressableAssets;

namespace LightSide.Samples
{
    /// <summary>The Basic Usage sample as the CI slideshow captures it.</summary>
    public class BasicUsageExampleWebGL : BasicUsageExampleBase
    {
        [Header("Slideshow")]
        [Tooltip("Field the slideshow focuses to capture the editable screen with the soft keyboard up.")]
        [SerializeField] private UniTextEditable keyboardCaptureField;
        [SerializeField] private AssetReferenceGameObject addressablePrefab;

        internal AssetReferenceGameObject AddressablePrefab => addressablePrefab;
        internal UniText SlideshowText => demoText;
        internal UniTextEditable KeyboardCaptureField => keyboardCaptureField;

        /// <summary>Swaps the screen: the editable-text demo, or the slides.</summary>
        internal void ShowEditable(bool editable)
        {
            basicUsageContainer.SetActive(!editable);
            editableContainer.SetActive(editable);
        }
    }
}
