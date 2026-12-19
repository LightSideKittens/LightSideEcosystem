using System;
using System.Collections.Generic;
using LightSide;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniGUIDefaults
{
    /// <summary>The date and time defaults: calendars, date fields, time pickers and wheels.</summary>
    public static partial class DefaultsBuilder
    {
        private const float WheelRow = 36f;
        private const float WheelHeight = 180f;

        private static void DateSlots(Action<string, string, Func<GameObject>> save)
        {
            save("calendar", "Calendar", () => Calendar(null, false).gameObject);
            save("datePicker", "Date Picker", () => DatePicker(false));
            save("dateRangePicker", "Date Range Picker", () => DatePicker(true));
            save("timePicker", "Time Picker", TimePicker);
            save("timeWheel", "Time Wheel", TimeWheel);
            save("wheelPicker", "Wheel Picker", WheelPicker);
        }

        /// <summary>A small square button with a chevron, for stepping a month, a year or a page of years, named for screen readers.</summary>
        private static UniButton StepButton(string name, Transform parent, float degrees, string spoken)
        {
            var button = Box(name, parent, null, 32f, 32f, 6f);
            var pressable = Pressable(button);
            button.gameObject.AddComponent<AccessibleElement>().Label = spoken;
            Respond(button);
            Fades(button);
            Chevron(button.transform, 12f, degrees).gameObject.AddComponent<RightToLeftMirror>();
            return pressable;
        }

        /// <summary>An inactive cell template of a calendar's grid of 21 columns, covering <paramref name="columns"/> of them.</summary>
        private static UniShape CalendarCell(string name, Transform parent, string caption, int columns, float width, float height,
            float radius)
        {
            var cell = Box(name, parent, null, width, height, radius);
            Grow(cell, 0f, new Vector4(2f, 2f, 2f, 2f), LayoutAlign.Center).Layout.GridColumn = GridPlacement.Spanning(columns);
            cell.RaycastTarget = true;
            Label(cell.transform, caption, 14f, align: HorizontalAlignment.Center, width: width - 4f, height: height - 4f);
            cell.gameObject.SetActive(false);
            return cell;
        }

        /// <summary>Styles the copies of a calendar's cell template: chosen in the accent, ringed on today, banded between the ends of a range.</summary>
        private static void CalendarLook(UniShape cell)
        {
            Lit(cell, Coat(cell, "AccentSoft", 0f), UniCalendar.InRangeState, Color.white);
            Lit(cell, Coat(cell, "Accent", 0f), InteractionStates.Selected.Name, Color.white);
            Lit(cell, Stroke(cell, "Accent", 1f, -1f, 0f), UniCalendar.TodayState, Color.white);
            Respond(cell);
            Fades(cell);
        }

        /// <summary>
        /// A calendar: the month, year or page of years under a title that zooms out, with the weekday names over the days,
        /// its day, month and year cells copies of three templates in one grid of 21 columns.
        /// </summary>
        private static UniCalendar Calendar(Transform parent, bool range)
        {
            const float cell = 36f;
            const float width = cell * 7f;
            var root = Box("Calendar", parent, "Surface", width + 24f, 300f, 10f);
            Stroke(root, "Line");
            root.RaycastTarget = true;
            Column(root, 6f, new Vector4(12f, 12f, 12f, 12f)).Layout.Width = LayoutSize.Hug.WithMin(width + 24f);
            root.gameObject.SetActive(false);
            var calendar = root.gameObject.AddComponent<UniCalendar>();
            calendar.Background = root;
            calendar.Selection = range ? DateSelection.Range : DateSelection.Single;

            var header = Rect("Header", root.transform, width, 32f);
            var headerRow = Row(header, 4f);
            headerRow.Layout.Width = LayoutSize.Fill();
            headerRow.Layout.Height = LayoutSize.Hug.WithMin(32f);
            calendar.Previous = StepButton("Previous", header, 180f, "Previous");
            var zoom = Box("Title", header, null, width - 72f, 32f, 6f);
            var zoomButton = Pressable(zoom);
            Respond(zoom);
            Fades(zoom);
            var titleRow = Row(zoom, 6f);
            titleRow.Layout.AlignX = LayoutAlign.Center;
            titleRow.Layout.Width = LayoutSize.Fill();
            titleRow.Layout.Height = LayoutSize.Hug.WithMin(32f);
            var title = Label(zoom.transform, "November 2026", 15f, Ink, HorizontalAlignment.Center, width - 100f, 32f);
            Chevron(zoom.transform, 10f, -90f);
            calendar.Title = title;
            calendar.Zoom = zoomButton;
            calendar.Next = StepButton("Next", header, 0f, "Next");

            var names = Rect("Weekdays", root.transform, width, 20f);
            EqualColumns(names, 7);
            foreach (var day in new[] { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" })
                calendar.Weekdays.Add(Label(names, day, 14f, InkDim, HorizontalAlignment.Center, cell, 20f));

            var grid = Rect("Cells", root.transform, width, cell * 6f);
            EqualColumns(grid, 21);
            var days = CalendarCell("Day", grid, "1", 3, cell, cell, cell * 0.5f);
            var month = CalendarCell("Month", grid, "Jan", 7, width / 3f, cell * 1.5f, 8f);
            var year = CalendarCell("Year", grid, "2026", 7, width / 3f, cell * 1.5f, 8f);
            var authored = new SerializedObject(calendar);
            authored.FindProperty("itemTemplate").objectReferenceValue = days.RectTransform;
            authored.FindProperty("monthTemplate").objectReferenceValue = month.RectTransform;
            authored.FindProperty("yearTemplate").objectReferenceValue = year.RectTransform;
            authored.ApplyModifiedPropertiesWithoutUndo();
            foreach (var template in new[] { days, month, year }) CalendarLook(template);
            ThemedTextRule(days.GetComponentInChildren<UniText>(true), UniCalendar.OutsideState, 0.15f, Ease.Linear, 0.4f);
            foreach (var template in new[] { days, month, year })
                ThemedTextRule(template.GetComponentInChildren<UniText>(true), InteractionStates.Selected.Name, HoverSeconds, Ease.Linear, 1f, "OnAccent");
            root.gameObject.SetActive(true);
            return calendar;
        }

        /// <summary>A field showing the date or the range picked, opening a calendar under itself.</summary>
        private static GameObject DatePicker(bool range)
        {
            var hint = range ? "Pick dates" : "Pick a date";
            var head = Box(range ? "Date Range Picker" : "Date Picker", null, "Raised", range ? 260f : 200f, 40f);
            Stroke(head, "Line");
            var field = Make<UniDateField>(head, FocusMode.Navigable, out _);
            Lit(head, Stroke(head, "Accent", 1f, -1f, 0f), InteractionStateNames.Expanded, Color.white);
            Respond(head);
            Fades(head);
            Grow(head, 8f, new Vector4(12f, 0f, 12f, 0f));
            var caption = Label(head.transform, hint, 15f, Ink, HorizontalAlignment.Start);
            Fills(caption);
            var icon = Rect("Calendar Icon", head.transform, 16f, 16f);
            var page = Box("Page", icon, null, 15f, 13f, 2f);
            page.RectTransform.anchoredPosition = new Vector2(0f, -1f);
            Stroke(page, "InkDim", 1.5f, -1f);
            Line(icon, new Vector2(-0.45f, 0.12f), new Vector2(0.45f, 0.12f), 16f, "InkDim");

            var host = Floats(Rect("Popup", head.transform, 276f, 300f));
            var calendar = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DefaultsSource.Staged("Calendar")), host))
                .GetComponent<UniCalendar>();
            calendar.Selection = range ? DateSelection.Range : DateSelection.Single;
            field.Calendar = calendar;
            field.Caption = caption;
            field.Placeholder = hint;
            field.Picker.Popup = PopupOn(host, calendar.GetComponent<RectTransform>(),
                new AnchoredPlacement { Side = PopupSide.Below, Align = PopupAlign.Start, Gap = 4f }, PopupKind.Auto);
            return head.gameObject;
        }

        /// <summary>One segment of a time picker: a focusable box stepping its number by arrows, keys and drags, showing it through its readout.</summary>
        private static UniRange TimeSegment(string name, Transform parent, float value, float min, float max, float step, string spoken,
            string[] captions = null)
        {
            var box = Box(name, parent, "Inset", 56f, 64f);
            Stroke(box, "Line");
            var held = Ranged(box, value, max, step);
            Grow(box, 0f, new Vector4(6f, 18f, 6f, 18f), LayoutAlign.Center);
            held.Track = box;
            box.gameObject.AddComponent<AccessibleElement>().Label = spoken;
            Respond(box);
            Fades(box);
            held.Min = min;
            held.SnapTo(value);
            held.KeyAxis = ValueKeys.Vertical;
            held.Wrap = true;
            var number = Label(box.transform, "00", 22f, align: HorizontalAlignment.Center);
            var readout = number.gameObject.AddComponent<UniValueLabel>();
            readout.Value = held;
            readout.OwnRange = true;
            readout.Format = "{0:00}";
            if (captions != null) readout.Captions.ReplaceAll(captions);
            UniButton Arrow(string arrowName, float degrees, bool far)
            {
                var arrow = Box(arrowName, box.transform, null, 56f, 18f, 6f);
                arrow.RectTransform.anchorMin = new Vector2(0f, far ? 1f : 0f);
                arrow.RectTransform.anchorMax = new Vector2(1f, far ? 1f : 0f);
                arrow.RectTransform.pivot = new Vector2(0.5f, far ? 1f : 0f);
                arrow.RectTransform.sizeDelta = new Vector2(0f, 18f);
                arrow.RectTransform.anchoredPosition = Vector2.zero;
                var button = Repeater(arrow);
                Floats(arrow.RectTransform);
                Respond(arrow);
                button.Icon = Chevron(arrow.transform, 9f, degrees).GetComponent<UniShape>();
                return button;
            }
            held.Increment = Arrow("Increase", 90f, true);
            held.Decrement = Arrow("Decrease", -90f, false);
            return held;
        }

        /// <summary>Hours and minutes in stepping boxes, with a morning and afternoon box the twelve-hour clock shows.</summary>
        private static GameObject TimePicker()
        {
            var root = Rect("Time Picker", null, 200f, 64f);
            Row(root, 6f);
            var picker = root.gameObject.AddComponent<UniTimePicker>();
            picker.Hours = TimeSegment("Hours", root, 12f, 0f, 23f, 1f, "Hour");
            Label(root, ":", 22f, Ink, HorizontalAlignment.Center, 8f, 64f);
            picker.Minutes = TimeSegment("Minutes", root, 0f, 0f, 59f, 1f, "Minute");
            picker.Meridiem = TimeSegment("Meridiem", root, 1f, 0f, 1f, 1f, "AM/PM", new[] { "AM", "PM" });
            picker.Hour = 12;
            picker.Minute = 0;
            return root.gameObject;
        }

        /// <summary>
        /// One wheel: a focusable part holding a value, whose masked scroll turns a column of cells under the middle, copies
        /// of one cell template showing <paramref name="min"/> in the editor.
        /// </summary>
        private static UniRange WheelPart(string name, Transform parent, string swatch, float width, float min, float max,
            bool wrap, string spoken, Func<int, string> caption = null)
        {
            var part = Box(name, parent, swatch, width, WheelHeight, 10f);
            var value = Ranged(part, min, max, 1f);
            value.Track = part;
            Names(part, spoken);
            Fades(part);
            value.Min = min;
            value.SnapTo(min);
            value.KeyAxis = ValueKeys.None;
            value.TravelSeconds = 0f;
            value.Wrap = wrap;

            var view = Rect("Wheel", part.transform, width, WheelHeight);
            Stretch(view);
            view.gameObject.AddComponent<LightSideRectMask>();
            var column = Column(view, 0f, new Vector4(0f, (WheelHeight - WheelRow) * 0.5f, 0f, (WheelHeight - WheelRow) * 0.5f));
            column.Layout.Width = LayoutSize.Fixed;
            column.Layout.Height = LayoutSize.Fixed;
            column.Layout.AlignX = LayoutAlign.Stretch;
            var scroll = view.gameObject.AddComponent<UniScrollView>();
            scroll.Snap = ScrollSnap.Center;
            var cell = Rect("Cell", view, width, WheelRow);
            cell.gameObject.AddComponent<UniLayout>().Layout.Width = LayoutSize.Fill();
            FillLabel(cell, caption != null ? caption(0) : min.ToString("00"), 20f);
            var effect = cell.gameObject.AddComponent<UniScrollEffect>();
            effect.Scale = 0.92f;
            effect.Opacity = 0.35f;
            effect.Tilt = 55f;
            effect.Reach = 2.5f;
            cell.gameObject.SetActive(false);

            var wheel = ItemsControl<UniWheelPicker>(scroll, cell);
            wheel.Value = value;
            return value;
        }

        /// <summary>The band across the middle of a wheel where its number comes to rest, behind the cells.</summary>
        private static void WheelBand(Transform parent)
        {
            var band = Box("Selection", parent, "AccentSoft", 0f, WheelRow, 8f);
            Floats(band.RectTransform);
            band.RectTransform.anchorMin = new Vector2(0f, 0.5f);
            band.RectTransform.anchorMax = new Vector2(1f, 0.5f);
            band.RectTransform.sizeDelta = new Vector2(-12f, WheelRow);
            band.RectTransform.anchoredPosition = Vector2.zero;
            band.transform.SetAsFirstSibling();
        }

        /// <summary>A number wheel from 0 to 20 that stops at its ends.</summary>
        private static GameObject WheelPicker()
        {
            var value = WheelPart("Wheel Picker", null, "Inset", 120f, 0f, 20f, false, "Value", i => i.ToString());
            var root = value.GetComponent<UniShape>();
            Stroke(root, "Line");
            value.GetComponentInChildren<UniWheelPicker>(true).Format = "{0}";
            WheelBand(root.transform);
            value.SnapTo(5f);
            return root.gameObject;
        }

        /// <summary>Hours, minutes and a morning and afternoon on wheels side by side over one band; hours and minutes turn without end.</summary>
        private static GameObject TimeWheel()
        {
            var root = Box("Time Wheel", null, "Inset", 240f, WheelHeight, 12f);
            Stroke(root, "Line");
            Grow(root, 0f, new Vector4(8f, 0f, 8f, 0f), LayoutAlign.Center);
            WheelBand(root.transform);
            var picker = root.gameObject.AddComponent<UniTimePicker>();
            picker.Hours = WheelPart("Hours", root.transform, null, 72f, 0f, 23f, true, "Hour");
            picker.Minutes = WheelPart("Minutes", root.transform, null, 72f, 0f, 59f, true, "Minute");
            picker.Meridiem = WheelPart("Meridiem", root.transform, null, 72f, 0f, 1f, false, "AM/PM", i => i == 0 ? "AM" : "PM");
            picker.Hour = 12;
            picker.Minute = 0;
            return root.gameObject;
        }
    }
}
