using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LightSide.Showcase
{
    /// <summary>World text laid onto models as decals; each variant is a model of its own, and typed words carry over.</summary>
    public sealed class DecalShowcaseScene : ShowcaseScene
    {
        private const string TextToken = "{text}";

        /// <summary>A model of the scene and the text laid onto it.</summary>
        [Serializable]
        public struct Stage
        {
            public string variant;
            public GameObject view;
            public UniTextWorld text;

            [Tooltip("Words the stage opens with.")]
            public string words;

            [Tooltip("Markup the words are drawn in; {text} stands for the words.")]
            public string wrap;

            [Tooltip("What the page shows as the setup of the stage; {text} stands for the text.")]
            [TextArea(3, 12)] public string setup;
        }

        [SerializeField] private Stage[] stages;

        private Stage shown;
        private string typed;
        private UniTextFont loadedFont;
        private UniTextFont[] ownFonts;
        private string words;

        public override string Text => words;
        public override string Markup => shown.setup.Replace(TextToken, words);
        public override IEnumerable<string> Variants => stages.Select(stage => stage.variant);

        private void Awake() => ownFonts = stages.Select(stage => stage.text.Font).ToArray();

        public override void Enter()
        {
            typed = null;
            SetVariant(stages[0].variant);
        }

        public override void SetVariant(string id)
        {
            var index = Array.FindIndex(stages, candidate => candidate.variant == id);
            if (index < 0) throw new ArgumentException($"Showcase scene '{Id}' has no stage '{id}'.", nameof(id));
            foreach (var stage in stages) stage.view.SetActive(false);
            shown = stages[index];
            words = typed ?? shown.words;
            Apply();
            shown.text.Font = loadedFont != null ? loadedFont : ownFonts[index];
            shown.view.SetActive(true);
        }

        public override void SetText(string value)
        {
            typed = value;
            words = value;
            Apply();
        }

        public override void SetFont(UniTextFont font)
        {
            loadedFont = font;
            shown.text.Font = font != null ? font : ownFonts[Array.IndexOf(stages, shown)];
        }

        private void Apply() => shown.text.Text = shown.wrap.Replace(TextToken, words);
    }
}
