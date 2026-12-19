#if LIGHTSIDE_HAS_UNIGUI
using System;
using System.Collections.Generic;
using System.Diagnostics;
using LightSide;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// UniGUI control workloads of <see cref="UniTextScenarioSuite"/>: a grid of copies of one control prefab, instantiated
/// under an inactive root and then enabled, measured at rest and while every copy changes each frame.
/// </summary>
/// <remarks>
/// <para>
/// Ids read <c>controls.&lt;control&gt;.&lt;model&gt;.&lt;work&gt;</c>: the model is <c>today</c> for the shipped default and
/// <c>proto</c> for the prototype of the next control model, so <c>controls.button</c> selects every model of a control.
/// Every family of the suite's family list also gets <c>controls.family.&lt;name&gt;.rest</c> and <c>.pointer</c>: the
/// family's budget row (objects, components, renderers, create, enable and re-enable time, first display, bytes held,
/// a still frame) — <c>perCopyShown</c> counts a copy again once the first frames realized its items. When the family list
/// holds List, <c>controls.list.keyed.&lt;rest|scroll&gt;</c> shows one list over 1,000 keyed items supplied from code,
/// at rest and scrolled every frame. <c>values.calendar.&lt;rules|bare&gt;.&lt;rest|hover|theme&gt;</c> prices the state rules of a
/// list-heavy screen: three calendars cloned from one template, every rule list of which the bare arm clears first.
/// <c>values.list.&lt;bare|copies|held&gt;.&lt;rest|hover|theme&gt;</c> prices the looks of realized items: the
/// family's List with 200 authored items, all shown, whose item theme bindings and seven item state rules sit nowhere
/// (<c>bare</c>), on a state host and a UniStyles on the template copied into every item (<c>copies</c>, the per-view
/// pattern), or once in the list's own states and bindings parts under <c>ItemTemplate</c> paths (<c>held</c>).
/// Work is <c>rest</c>, <c>pointer</c> (at rest with a scripted mouse standing over the first copy, the event system
/// the scenario brings running), <c>held</c> (every copy's state host previews Pressed from the first frame on),
/// <c>press</c> (every copy's state host previews Pressed on even frames and nothing on odd ones), <c>dim</c> (the same
/// with Disabled), <c>month</c> (every calendar shows the next month each frame), <c>hover</c> (every frame the
/// hovered cell of each calendar, or the hovered item of each list, moves to the next one) or <c>theme</c> (every other
/// frame the scope over the grid switches the theme collection its cells bind to the other mode).
/// </para>
/// <para>
/// The workload records the instantiate and enable times apart — copying the objects, then their Awake and OnEnable —
/// the time to enable them again once disabled, and the objects and components one copy carries. While copies change,
/// it counts the times a shape's vertices are dirtied and a text starts a rebuild per measured frame. The suite records the
/// memory the copies hold and the Canvas profiler markers of every measured frame.
/// </para>
/// </remarks>
static class UniGUIControlScenarios
{
    const int Buttons = 400;
    const int Calendars = 12;
    const int FamilyCopies = 40;
    const int ValuesCalendars = 3;
    const int ValuesLists = 1;
    const int ListItems = 200;

    static readonly string[] CanvasMarkers =
    {
        "PostLateUpdate.PlayerUpdateCanvases", "UIEvents.WillRenderCanvases", "CanvasUpdate.Layout", "CanvasUpdate.PreRender",
        "ClipperRegistry.Cull", "UGUI.Rendering.UpdateBatches", "Canvas.BuildBatch", "Canvas.PrepareBatches", "Canvas.Sort",
        "Canvas.GeometryJob", "Canvas.PrepareBatchesJob", "Canvas.SortJob", "Canvas.SplitInstructionsJob",
        "Canvas.CombineInstructionsJob", "CanvasRenderer.SyncTransform", "UGUI.Rendering.EmitWorldScreenspaceCameraGeometry",
        "UGUI.Rendering.EmitGeometryForCamera", "Canvas.RenderOverlays", "Canvas.RenderSubBatch",
    };

    public static List<UniTextScenario> Create(GameObject button, GameObject buttonPrototype, GameObject calendar,
        GameObject[] families)
    {
        var scenarios = new List<UniTextScenario>();
        Add(scenarios, "controls.button.today", button, Buttons, Work.Pointer, Work.Held, Work.Press, Work.Dim);
        Add(scenarios, "controls.button.proto", buttonPrototype, Buttons, Work.Pointer, Work.Held, Work.Press, Work.Dim);
        Add(scenarios, "controls.calendar.today", calendar, Calendars, Work.Pointer, Work.Month);
        if (families != null)
            foreach (var family in families)
                if (family != null)
                    Add(scenarios, "controls.family." + FamilyId(family.name), family, FamilyCopies, Work.Pointer);
        var list = families != null ? Array.Find(families, family => family != null && family.name == "List") : null;
        if (list != null)
        {
            foreach (ListWork work in Enum.GetValues(typeof(ListWork)))
                scenarios.Add(new KeyedList("controls.list.keyed." + work.ToString().ToLowerInvariant(), list, work));
        }
        if (calendar != null)
            foreach (var bare in new[] { false, true })
            foreach (var work in new[] { Work.Rest, Work.Hover, Work.Theme })
                scenarios.Add(new Grid("values.calendar." + (bare ? "bare." : "rules.") + work.ToString().ToLowerInvariant(),
                    calendar, ValuesCalendars, work, bare));
        if (list != null)
            foreach (var arm in new[] { ItemValues.Bare, ItemValues.Copies, ItemValues.Held })
            foreach (var work in new[] { Work.Rest, Work.Hover, Work.Theme })
                scenarios.Add(new Grid("values.list." + arm.ToString().ToLowerInvariant() + "." + work.ToString().ToLowerInvariant(),
                    list, ValuesLists, work, itemValues: arm));
        return scenarios;
    }

    /// <summary>The lowercase, dash-joined id word of a family prefab's name: "Date Range Picker" reads date-range-picker.</summary>
    static string FamilyId(string name) => name.Trim().ToLowerInvariant().Replace(' ', '-');

    static void Add(List<UniTextScenario> scenarios, string id, GameObject prefab, int count, params Work[] changes)
    {
        if (prefab == null) return;
        scenarios.Add(new Grid(id + ".rest", prefab, count, Work.Rest));
        foreach (var change in changes)
            scenarios.Add(new Grid(id + "." + change.ToString().ToLowerInvariant(), prefab, count, change));
    }

    enum Work
    {
        Rest,
        Pointer,
        Held,
        Press,
        Dim,
        Month,
        Hover,
        Theme,
    }

    enum ItemValues
    {
        None,
        Bare,
        Copies,
        Held,
    }

    const int ScriptedPointer = 1;

    sealed class Grid : UniTextScenario
    {
        readonly GameObject prefab;
        readonly int count;
        readonly Work work;
        readonly List<GameObject> copies = new();
        readonly List<InteractionStateHost> hosts = new();
        readonly List<UniCalendar> calendars = new();
        readonly List<Collection> cells = new();
        readonly bool? bareRules;
        readonly ItemValues itemValues;
        readonly List<UniList> lists = new();
        readonly List<List<InteractionStateHost>> itemHosts = new();
        readonly HashSet<Color> probeColors = new();
        UniText probe;
        int itemBindingsMoved;
        int itemRules;
        UniScope scope;
        VariableCollection theme;
        int rulesPerCopy;
        int styledPerCopy;
        LightSideEventSystem events;
        Vector2 pointerAt;
        int changes;
        int steps;
        int measuredFrom;
        long shapeDirties;
        long textRebuilds;
        double shapeDirtiesPerFrame;
        double textRebuildsPerFrame;
        double instantiateMs;
        double enableMs;
        double reenableMs;
        JObject anatomy;
        JObject shownAnatomy;

        public Grid(string id, GameObject prefab, int count, Work work, bool? bareRules = null,
            ItemValues itemValues = ItemValues.None) : base(id, true)
        {
            this.prefab = prefab;
            this.count = count;
            this.work = work;
            this.bareRules = bareRules;
            this.itemValues = itemValues;
        }

        public override bool MeasuresFootprint => true;

        protected override int Load => count;

        protected override string EngineFamily => "unigui";

        public override string[] Markers => CanvasMarkers;

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            root.gameObject.SetActive(false);
            if (work == Work.Pointer)
                events = LightSideEventSystem.Current ?? root.gameObject.AddComponent<LightSideEventSystem>();
            var columns = Mathf.CeilToInt(Mathf.Sqrt(count * ScenarioRig.ReferenceWidth / ScenarioRig.ReferenceHeight));
            var rows = Mathf.CeilToInt(count / (float)columns);

            var source = prefab;
            GameObject holder = null;
            if (bareRules != null || itemValues != ItemValues.None)
            {
                holder = new GameObject("values template");
                holder.SetActive(false);
                source = Object.Instantiate(prefab, holder.transform, false);
                if (bareRules == true)
                    foreach (var styled in source.GetComponentsInChildren<IStyled>(true))
                        styled.Styles.Rules.Set();
                if (itemValues != ItemValues.None) PrepareList(source);
            }
            if (work == Work.Theme) scope = root.gameObject.AddComponent<UniScope>();

            var started = Stopwatch.GetTimestamp();
            for (var i = 0; i < count; i++)
            {
                var copy = Object.Instantiate(source, root, false);
                copies.Add(copy);
            }
            instantiateMs = Elapsed(started);
            if (holder != null) Object.Destroy(holder);

            for (var i = 0; i < count; i++)
            {
                var rect = (RectTransform)copies[i].transform;
                rect.anchorMin = rect.anchorMax = new Vector2((i % columns + 0.5f) / columns, 1f - (i / columns + 0.5f) / rows);
                rect.anchoredPosition = Vector2.zero;
            }

            started = Stopwatch.GetTimestamp();
            root.gameObject.SetActive(true);
            enableMs = Elapsed(started);

            root.gameObject.SetActive(false);
            started = Stopwatch.GetTimestamp();
            root.gameObject.SetActive(true);
            reenableMs = Elapsed(started);

            anatomy = Anatomy(copies[0]);
            Action dirtied = () => shapeDirties++;
            Action rebuilding = () => textRebuilds++;
            foreach (var copy in copies)
            {
                foreach (var shape in copy.GetComponentsInChildren<UniShape>(true)) shape.Host.VerticesDirtied += dirtied;
                foreach (var text in copy.GetComponentsInChildren<UniText>(true)) text.Rebuilding += rebuilding;
                if (work is Work.Held or Work.Press or Work.Dim)
                {
                    var host = copy.GetComponent<InteractionStateHost>()
                               ?? throw new InvalidOperationException($"'{prefab.name}' has no state host on its root.");
                    host.StatesChanged += _ => changes++;
                    hosts.Add(host);
                }
                else if (work == Work.Month)
                    calendars.Add(copy.GetComponent<UniCalendar>() ?? throw new InvalidOperationException($"'{prefab.name}' has no calendar on its root."));
                else if (itemValues != ItemValues.None)
                {
                    var list = copy.GetComponentInChildren<UniList>(true);
                    if (list.Items.Views.Count != ListItems)
                        throw new InvalidOperationException($"'{prefab.name}' shows {list.Items.Views.Count} of its {ListItems} items.");
                    lists.Add(list);
                    if (itemValues != ItemValues.Bare) probe ??= list.Items.Views[0].Get<UniText>(ControlRoles.Label);
                    if (itemValues == ItemValues.Copies)
                    {
                        var viewHosts = new List<InteractionStateHost>(ListItems);
                        foreach (var view in list.Items.Views) viewHosts.Add(view.Root.GetComponent<InteractionStateHost>());
                        itemHosts.Add(viewHosts);
                    }
                }
                else if (work == Work.Hover)
                {
                    var calendar = copy.GetComponentInChildren<UniCalendar>(true)
                                   ?? throw new InvalidOperationException($"'{prefab.name}' has no calendar to hover the cells of.");
                    if (calendar.Items.Count == 0) throw new InvalidOperationException($"'{prefab.name}' shows no calendar cells.");
                    cells.Add(calendar.Items);
                }
            }
            if (work == Work.Theme && itemValues is ItemValues.Copies or ItemValues.Held && probe == null)
                throw new InvalidOperationException($"The items of '{prefab.name}' have no label to watch the theme on.");
            foreach (var styles in copies[0].GetComponentsInChildren<IStyled>(true))
            {
                styledPerCopy++;
                rulesPerCopy += styles.Styles.Rules.Count;
                if (theme == null && styles.Bindings.Entries.Count > 0 && styles.Bindings.Entries[0] is VariableBinding first)
                    theme = first.Variable.Collection;
            }
            if (work == Work.Theme && (theme == null || theme.Modes.Count < 2))
                throw new InvalidOperationException($"'{prefab.name}' binds no collection with two modes.");
        }

        public override void Step(int frame)
        {
            steps++;
            if (work == Work.Pointer && steps == 1)
            {
                var canvas = copies[0].GetComponentInParent<Canvas>().rootCanvas;
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                pointerAt = RectTransformUtility.WorldToScreenPoint(camera, copies[0].transform.position);
                events.DriveScriptedPointer(ScriptedPointer, pointerAt, false);
            }
            else if (work == Work.Held && steps == 1)
            {
                var shown = InteractionStateSet.Empty;
                shown.Set(InteractionStates.Pressed, true);
                foreach (var host in hosts) host.PreviewStates = shown;
            }
            else if (work is Work.Press or Work.Dim)
            {
                InteractionStateSet? preview = null;
                if ((frame & 1) == 0)
                {
                    var shown = InteractionStateSet.Empty;
                    shown.Set(work == Work.Press ? InteractionStates.Pressed : InteractionStates.Disabled, true);
                    preview = shown;
                }
                foreach (var host in hosts) host.PreviewStates = preview;
            }
            else if (work == Work.Month)
            {
                foreach (var calendar in calendars)
                {
                    calendar.Month = calendar.Month.AddMonths(1);
                    changes++;
                }
            }
            else if (work == Work.Hover && itemValues == ItemValues.Copies)
            {
                var shown = InteractionStateSet.Empty;
                shown.Set(InteractionStates.Hovered, true);
                foreach (var viewHosts in itemHosts)
                {
                    viewHosts[(steps - 1) % ListItems].PreviewStates = null;
                    viewHosts[steps % ListItems].PreviewStates = shown;
                    changes++;
                }
            }
            else if (work == Work.Hover && itemValues != ItemValues.None)
            {
                foreach (var list in lists)
                {
                    list.Items.Hold(list.Items.KeyAt((steps - 1) % ListItems), InteractionStates.Hovered, false);
                    list.Items.Hold(list.Items.KeyAt(steps % ListItems), InteractionStates.Hovered, true);
                    changes++;
                }
            }
            else if (work == Work.Hover)
            {
                foreach (var items in cells)
                {
                    items.Hold(items.KeyAt((steps - 1) % items.Count), InteractionStates.Hovered, false);
                    items.Hold(items.KeyAt(steps % items.Count), InteractionStates.Hovered, true);
                    changes++;
                }
            }
            else if (work == Work.Theme && (frame & 1) == 0)
            {
                scope.SetMode(theme, theme.Modes[(changes + 1) & 1]);
                if (probe != null) probeColors.Add(probe.color);
                changes++;
            }
        }

        public override void Validate()
        {
            foreach (var copy in copies)
                if (copy == null || !copy.activeInHierarchy)
                    throw new InvalidOperationException($"A copy of '{prefab.name}' is gone or inactive.");
            if (work == Work.Rest || steps == 0) return;
            if (work == Work.Pointer)
            {
                if (events.HitAt(pointerAt).Target == null)
                    throw new InvalidOperationException("The scripted pointer stands over nothing.");
                return;
            }
            if (work == Work.Held)
            {
                if (changes < hosts.Count)
                    throw new InvalidOperationException($"{changes} of {hosts.Count} copies showed the held press.");
                return;
            }
            if (work == Work.Theme)
            {
                if (changes * 2L < steps - 2) throw new InvalidOperationException($"{changes} theme switches over {steps} frames.");
                if (itemValues is ItemValues.Copies or ItemValues.Held && probeColors.Count < 2)
                    throw new InvalidOperationException($"The first item's label kept one color over {changes} theme switches.");
                return;
            }
            var expected = (long)steps * (work == Work.Month ? calendars.Count : itemValues != ItemValues.None ? lists.Count :
                work == Work.Hover ? cells.Count : hosts.Count);
            if (changes * 10L < expected * 9)
                throw new InvalidOperationException($"{changes} changes of {expected} expected over {steps} frames.");
        }

        public override void MeasuringStarts()
        {
            measuredFrom = steps;
            shapeDirties = 0;
            textRebuilds = 0;
            shownAnatomy ??= Anatomy(copies[0]);
        }

        public override void MeasuringEnds()
        {
            var measured = Math.Max(1, steps - measuredFrom);
            shapeDirtiesPerFrame = (double)shapeDirties / measured;
            textRebuildsPerFrame = (double)textRebuilds / measured;
        }

        public override void Describe(JObject workload)
        {
            workload["prefab"] = prefab.name;
            workload["copies"] = count;
            workload["work"] = work.ToString().ToLowerInvariant();
            workload["instantiateMs"] = Math.Round(instantiateMs, 3);
            workload["enableMs"] = Math.Round(enableMs, 3);
            workload["reenableMs"] = Math.Round(reenableMs, 3);
            workload["shapeDirtiesPerFrame"] = Math.Round(shapeDirtiesPerFrame, 2);
            workload["textRebuildsPerFrame"] = Math.Round(textRebuildsPerFrame, 2);
            workload["perCopy"] = anatomy;
            workload["perCopyShown"] = shownAnatomy;
            if (bareRules != null)
            {
                workload["styledCellsPerCopy"] = styledPerCopy;
                workload["rulesPerCopy"] = rulesPerCopy;
            }
            if (itemValues != ItemValues.None)
            {
                workload["itemValues"] = itemValues.ToString().ToLowerInvariant();
                workload["itemsPerCopy"] = ListItems;
                workload["bindingsPerItem"] = itemValues == ItemValues.Bare ? 0 : itemBindingsMoved;
                workload["rulesPerItem"] = itemRules;
                workload["listRulesPerCopy"] = lists.Count > 0 ? lists[0].Styles.Rules.Count : 0;
            }
        }

        public override void Teardown()
        {
            if (events != null) events.EndScriptedPointer(ScriptedPointer);
            events = null;
            foreach (var host in hosts)
                if (host != null) host.PreviewStates = null;
            foreach (var viewHosts in itemHosts)
            foreach (var host in viewHosts)
                if (host != null) host.PreviewStates = null;
            itemHosts.Clear();
            itemRules = 0;
            copies.Clear();
            hosts.Clear();
            calendars.Clear();
            cells.Clear();
            lists.Clear();
            probeColors.Clear();
            probe = null;
            itemBindingsMoved = 0;
            scope = null;
            theme = null;
            shownAnatomy = null;
            rulesPerCopy = styledPerCopy = 0;
        }

        /// <summary>
        /// Shows every item of the list in <paramref name="source"/> — its scroll view off, <see cref="ListItems"/> authored
        /// items — and puts the item theme bindings and seven item state rules where the arm keeps them.
        /// </summary>
        void PrepareList(GameObject source)
        {
            var list = source.GetComponentInChildren<UniList>(true)
                       ?? throw new InvalidOperationException($"'{prefab.name}' holds no list.");
            if (list.TryGetComponent<UniScrollView>(out var scroll)) scroll.enabled = false;
            list.Items.Clear();
            for (var i = 0; i < ListItems; i++) list.Items.Add("Item " + (i + 1));
            Transform template = null;
            foreach (Transform child in list.transform)
                if (!child.gameObject.activeSelf)
                    template = template == null ? child : throw new InvalidOperationException($"'{prefab.name}' has more than one inactive child under its list.");
            if (template == null) throw new InvalidOperationException($"'{prefab.name}' has no item template.");
            var shape = template.GetComponent<UniShape>() ?? throw new InvalidOperationException($"The item template of '{prefab.name}' has no shape.");
            var label = template.GetComponentInChildren<UniText>(true) ?? throw new InvalidOperationException($"The item template of '{prefab.name}' has no label.");
            UniStyles copied = null;
            if (itemValues == ItemValues.Copies)
            {
                template.gameObject.AddComponent<Interactable>();
                copied = template.gameObject.AddComponent<UniStyles>();
                copied.States.Rules.Set();
            }
            StateNodeId fill = default;
            foreach (var entry in new List<VariableBinding>(System.Linq.Enumerable.OfType<VariableBinding>(list.Bindings.Entries)))
            {
                var role = ItemRole(template, entry.Target.Role);
                if (role == null) continue;
                var variable = entry.Variable.Find() ?? throw new InvalidOperationException($"A binding of '{prefab.name}' names a missing variable.");
                if (role == shape) fill = entry.Target.Node;
                if (itemValues != ItemValues.Held) list.Bindings.Unbind(entry.Target);
                if (itemValues == ItemValues.Copies)
                    copied.Bindings.Bind(new RoleMember(copied.RoleFor(role), entry.Target.Node, entry.Target.Member), variable);
                theme ??= variable.Collection;
                itemBindingsMoved++;
            }
            if (itemBindingsMoved == 0) throw new InvalidOperationException($"'{prefab.name}' binds nothing inside its item template.");
            if (!fill.IsValid) throw new InvalidOperationException($"'{prefab.name}' binds no paint of its item's shape.");
            if (itemValues == ItemValues.Held)
                itemRules = AddItemRules(list.Styles.Rules, new RoleMember(ControlRoles.ItemTemplate, fill, "paint.tint"),
                    new RoleMember(ItemPath(template, label.transform), "color"), ControlRoles.ItemTemplate + "/" + RolePath.Self);
            else if (itemValues == ItemValues.Copies)
                itemRules = AddItemRules(copied.States.Rules, new RoleMember(copied.RoleFor(shape), fill, "paint.tint"),
                    new RoleMember(copied.RoleFor(label), "color"), RolePath.Self);
        }

        /// <summary>Adds the seven rules a list item takes per state: press, selection, hover and focus tints, a disabled fade, a press scale and a selected label.</summary>
        static int AddItemRules(StateRuleList rules, RoleMember tint, RoleMember labelColor, string self)
        {
            var before = rules.Count;
            rules.Add(StateRules.When("Pressed").Write(tint, new Color(0.86f, 0.86f, 0.9f, 1f)));
            rules.Add(StateRules.When("Selected").Write(tint, new Color(0.8f, 0.88f, 1f, 1f)));
            rules.Add(StateRules.When("Hovered").Write(tint, new Color(0.93f, 0.93f, 0.96f, 1f)));
            rules.Add(StateRules.When("Focus Visible").Write(tint, new Color(0.9f, 0.95f, 1f, 1f)));
            rules.Add(StateRules.When("Disabled").Write(new RoleMember(self, "opacity"), 0.4f));
            rules.Add(StateRules.When("Pressed").Write(new RoleMember(self, "localScale"), new Vector3(0.97f, 0.97f, 1f)));
            rules.Add(StateRules.When("Selected").Write(labelColor, Color.white));
            return rules.Count - before;
        }

        /// <summary>The visual inside <paramref name="template"/> that the item role path <paramref name="path"/> names, or null for a path outside the items.</summary>
        static Component ItemRole(Transform template, string path)
        {
            if (path == ControlRoles.ItemTemplate) return template.GetComponent<UniShapeBase>();
            if (!path.StartsWith(ControlRoles.ItemTemplate + "/", StringComparison.Ordinal)) return null;
            var element = template.Find(path.Substring(ControlRoles.ItemTemplate.Length + 1));
            if (element == null) return null;
            return element.TryGetComponent<UniText>(out var text) ? text : element.GetComponent<UniShapeBase>();
        }

        static string ItemPath(Transform template, Transform element)
        {
            var path = string.Empty;
            for (var at = element; at != template; at = at.parent) path = path.Length == 0 ? at.name : at.name + "/" + path;
            return path.Length == 0 ? ControlRoles.ItemTemplate : ControlRoles.ItemTemplate + "/" + path;
        }
    }

    enum ListWork { Rest, Scroll, Insert, Resize }

    /// <summary>
    /// One List over 1,000 keyed items supplied from code: the copy made and enabled, its window realized in the first
    /// frames, then at rest, scrolled 37 units every frame, resized every frame, or, from its middle, gaining and losing
    /// an item above the window in turn, which must keep the window on the same items.
    /// </summary>
    sealed class KeyedList : UniTextScenario, ICollectionSource
    {
        const int Items = 1000;
        const float ScrollStep = 37f;
        const float WidthStep = 4f;

        readonly GameObject prefab;
        readonly ListWork work;
        readonly string[] texts = new string[Items];
        GameObject copy;
        UniList list;
        UniScrollView scroll;
        RectTransform frame;
        float width;
        bool extra;
        int steps;
        long firstShown;
        double instantiateMs;
        double enableMs;
        JObject anatomy;

        public KeyedList(string id, GameObject prefab, ListWork work) : base(id, true)
        {
            this.prefab = prefab;
            this.work = work;
            for (var i = 0; i < Items; i++) texts[i] = "Item " + (i + 1);
        }

        public override bool MeasuresFootprint => true;

        protected override int Load => 1;

        protected override string EngineFamily => "unigui";

        public override string[] Markers => CanvasMarkers;

        int ICollectionSource.Count => extra ? Items + 1 : Items;

        long ICollectionSource.KeyAt(int index) => extra ? index : index + 1;

        string ICollectionSource.TextAt(int index) => TextAt(index);

        void ICollectionSource.Bind(int index, CollectionView view)
        {
            if (view.Get<UniText>(ControlRoles.Label) is { } label) label.Text = TextAt(index);
        }

        string TextAt(int index) => !extra ? texts[index] : index == 0 ? "New item" : texts[index - 1];

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            root.gameObject.SetActive(false);
            var started = Stopwatch.GetTimestamp();
            copy = Object.Instantiate(prefab, root, false);
            list = copy.GetComponentInChildren<UniList>(true)
                   ?? throw new InvalidOperationException($"'{prefab.name}' holds no UniList.");
            list.Items.Source = this;
            instantiateMs = Elapsed(started);
            frame = (RectTransform)copy.transform;
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = Vector2.zero;
            frame.sizeDelta = new Vector2(frame.sizeDelta.x, ScenarioRig.ReferenceHeight * 0.8f);
            width = frame.sizeDelta.x;
            scroll = copy.GetComponentInChildren<UniScrollView>(true)
                     ?? throw new InvalidOperationException($"'{prefab.name}' holds no UniScrollView.");
            started = Stopwatch.GetTimestamp();
            root.gameObject.SetActive(true);
            enableMs = Elapsed(started);
        }

        public override void Step(int frame)
        {
            steps++;
            switch (work)
            {
                case ListWork.Scroll:
                    scroll.ScrollTo(new Vector2(0f, steps * ScrollStep % Mathf.Max(1f, scroll.MaxOffset.y)), false);
                    break;
                case ListWork.Insert or ListWork.Resize when steps == 1:
                    list.Items.ScrollTo(Items / 2, ScrollAlign.Start, false);
                    break;
                case ListWork.Insert when steps > 2:
                    extra = !extra;
                    list.Items.Refresh();
                    break;
                case ListWork.Resize:
                    this.frame.sizeDelta = new Vector2(width - Mathf.PingPong(steps * WidthStep, width * 0.3f), this.frame.sizeDelta.y);
                    break;
            }
        }

        public override void MeasuringStarts()
        {
            anatomy ??= Anatomy(copy);
            firstShown = list.Items.Views.Count > 0 ? list.Items.Views[0].Key : 0;
        }

        public override void Validate()
        {
            if (copy == null || !copy.activeInHierarchy) throw new InvalidOperationException("The list is gone or inactive.");
            if (list.Items.Count != (extra ? Items + 1 : Items)) throw new InvalidOperationException($"The list holds {list.Items.Count} of {Items} items.");
            var shown = list.Items.Views.Count;
            if (shown == 0 || shown >= Items)
                throw new InvalidOperationException($"The list shows {shown} of {Items} items; a scrolling list shows those in reach of its view.");
            if (work is ListWork.Insert or ListWork.Resize && steps > 2 && !Shows(Items / 2))
                throw new InvalidOperationException("The list lost its place when an item came in above the window or its width changed.");
            if (work == ListWork.Scroll && steps > 1 && list.Items.Views[0].Key == firstShown)
                throw new InvalidOperationException("The list kept its window while it scrolled.");
        }

        bool Shows(long key)
        {
            foreach (var view in list.Items.Views)
                if (view.Key == key) return true;
            return false;
        }

        public override void Describe(JObject workload)
        {
            workload["prefab"] = prefab.name;
            workload["items"] = Items;
            workload["shown"] = list.Items.Views.Count;
            workload["work"] = work.ToString().ToLowerInvariant();
            workload["scrollPerFrame"] = work == ListWork.Scroll ? ScrollStep : 0f;
            workload["instantiateMs"] = Math.Round(instantiateMs, 3);
            workload["enableMs"] = Math.Round(enableMs, 3);
            workload["perCopyShown"] = anatomy;
        }

        public override void Teardown()
        {
            if (list != null) list.Items.Source = null;
            copy = null;
            list = null;
            scroll = null;
            frame = null;
            extra = false;
            anatomy = null;
            steps = 0;
        }
    }

    static double Elapsed(long started) => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;

    static JObject Anatomy(GameObject copy)
    {
        var objects = copy.GetComponentsInChildren<Transform>(true).Length;
        var components = copy.GetComponentsInChildren<Component>(true);
        var behaviours = 0;
        var renderers = 0;
        var groups = 0;
        var shapes = 0;
        var texts = 0;
        foreach (var component in components)
        {
            if (component is MonoBehaviour) behaviours++;
            else if (component is CanvasRenderer) renderers++;
            else if (component is CanvasGroup) groups++;
            if (component is UniShape) shapes++;
            else if (component is UniText) texts++;
        }
        return new JObject
        {
            ["gameObjects"] = objects,
            ["components"] = components.Length,
            ["monoBehaviours"] = behaviours,
            ["canvasRenderers"] = renderers,
            ["canvasGroups"] = groups,
            ["shapes"] = shapes,
            ["texts"] = texts,
        };
    }
}
#endif
