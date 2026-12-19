using System;
using UnityEngine;

namespace LightSide.Showcase
{
    /// <summary>Extruded text a visitor turns by dragging; variants are 3D looks.</summary>
    public sealed class SolidShowcaseScene : TextShowcaseScene
    {
        /// <summary>The look a variant gives the solid.</summary>
        [Serializable]
        public struct Look
        {
            public string variant;
            public Text3DLook look;
        }

        [SerializeField] private UniText3D solid;
        [SerializeField] private Look[] looks;

        public override void SetVariant(string id)
        {
            var index = Array.FindIndex(looks, candidate => candidate.variant == id);
            if (index < 0) throw new ArgumentException($"Showcase scene '{Id}' has no look '{id}'.", nameof(id));
            looks[index].look.ApplyTo(solid);
            base.SetVariant(id);
        }
    }
}
