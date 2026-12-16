using LightSide;
using UnityEngine;

namespace UniGUIDefaults
{
    public static partial class DefaultsBuilder
    {
        /// <summary>
        /// The Combo Box default: the Dropdown with an editable field for its caption, a list that leaves focus in the
        /// field and keeps it there while a row is pressed, and rows whose focus ring the Active state lights too.
        /// </summary>
        private static GameObject ComboBox()
        {
            var head = Dropdown();
            head.name = "Combo Box";
            var dropdown = head.GetComponent<UniDropdown>();
            dropdown.FocusMode = FocusMode.None;
            dropdown.Sources.Add(new FocusWithinStateSource());

            var old = dropdown.Caption;
            var field = FieldText(head.transform, "Choose or type");
            field.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
            Object.DestroyImmediate(old.gameObject);
            Fills(field);
            field.GetBehavior<SingleLineBehavior>().KeepFocusOnSubmit = true;
            field.Behaviors.Add(new SelectAllOnFocusBehavior());
            dropdown.Caption = field.GetComponent<UniText>();

            dropdown.List.Popup.TakesFocus = false;
            head.transform.Find("List/Content").gameObject.AddComponent<FocusGuard>();
            var item = head.transform.Find("List/Content/Item").GetComponent<UniShape>();
            StrokeLayer ring = null;
            foreach (var layer in item.Layers)
                if (layer is StrokeLayer stroke) ring = stroke;
            Lit(item, ring, UniDropdown.ActiveState, Color.white);
            dropdown.Selection.Clear();
            return head;
        }
    }
}
