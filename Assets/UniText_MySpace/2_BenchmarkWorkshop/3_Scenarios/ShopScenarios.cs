using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using LightSide;
using LightSide.Benchmark;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
#if !LIGHTSIDE_NO_UITOOLKIT
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;
#endif
using Object = UnityEngine.Object;

/// <summary>Languages of the shop screen.</summary>
enum ShopLanguage
{
    English,
    German,
    Japanese,
    Arabic
}

/// <summary>
/// The shop screen of the one-shot cases: rows of an icon, an item name, a one-line description and a price, twenty rows
/// to a page, in four languages. Item <c>n</c> reads the same in every call; names combine ten materials with twenty
/// kinds, so the first two hundred items differ.
/// </summary>
static class ShopContent
{
    public const int ItemsPerPage = 20;
    public const int LabelsPerItem = 3;

    const int Kinds = 20;
    const int Materials = 10;

    static readonly Dictionary<(ShopLanguage, int), string[]> texts = new();

    static readonly string[][] MaterialNames =
    {
        new[] { "Fire", "Ice", "Storm", "Shadow", "Sun", "Moon", "Iron", "Crystal", "Dragon", "Star" },
        new[] { "Feuer", "Eis", "Sturm", "Schatten", "Sonnen", "Mond", "Eisen", "Kristall", "Drachen", "Sternen" },
        new[] { "炎", "氷", "嵐", "影", "太陽", "月", "鉄", "水晶", "竜", "星" },
        new[] { "النار", "الجليد", "العاصفة", "الظل", "الشمس", "القمر", "الحديد", "الكريستال", "التنين", "النجوم" }
    };

    static readonly string[][] KindNames =
    {
        new[]
        {
            "Sword", "Shield", "Helmet", "Bow", "Staff", "Ring", "Amulet", "Boots", "Gloves", "Cloak", "Potion", "Scroll",
            "Axe", "Spear", "Dagger", "Hammer", "Armor", "Belt", "Gem", "Elixir"
        },
        new[]
        {
            "schwert", "schild", "helm", "bogen", "stab", "ring", "amulett", "stiefel", "handschuhe", "umhang", "trank",
            "schriftrolle", "axt", "speer", "dolch", "hammer", "rüstung", "gürtel", "juwel", "elixier"
        },
        new[]
        {
            "剣", "盾", "兜", "弓", "杖", "指輪", "護符", "長靴", "手袋", "外套", "薬", "巻物", "斧", "槍", "短剣", "槌", "鎧", "帯",
            "宝石", "霊薬"
        },
        new[]
        {
            "سيف", "ترس", "خوذة", "قوس", "عصا", "خاتم", "تميمة", "حذاء", "قفازات", "عباءة", "جرعة", "لفافة", "فأس", "رمح",
            "خنجر", "مطرقة", "درع", "حزام", "جوهرة", "إكسير"
        }
    };

    static readonly string[][] Descriptions =
    {
        new[]
        {
            "A balanced blade for close combat.", "Blocks arrows and heavy blows.", "Protects the head in battle.",
            "Strikes enemies from afar.", "Channels the power of spells.", "Grants a little extra luck.",
            "Wards off curses and poison.", "Light steps on any ground.", "A firm grip on every weapon.",
            "Hides its wearer in the dark.", "Restores health over time.", "Casts a spell once, then fades.",
            "Cleaves through wood and armor.", "Keeps foes at a safe distance.", "Quick, quiet and deadly.",
            "Breaks shields and stone walls.", "Heavy plates for the front line.", "Carries two more potions.",
            "Fits into any weapon.", "Doubles experience for an hour."
        },
        new[]
        {
            "Eine ausgewogene Klinge für den Nahkampf.", "Hält Pfeile und schwere Schläge ab.", "Schützt den Kopf im Kampf.",
            "Trifft Gegner aus der Ferne.", "Bündelt die Kraft der Zauber.", "Verleiht ein wenig mehr Glück.",
            "Wehrt Flüche und Gift ab.", "Leichte Schritte auf jedem Boden.", "Fester Griff an jeder Waffe.",
            "Verbirgt den Träger im Dunkeln.", "Stellt mit der Zeit Leben her.", "Wirkt einen Zauber und verblasst.",
            "Spaltet Holz und Rüstung.", "Hält Feinde auf Abstand.", "Schnell, leise und tödlich.",
            "Zerschlägt Schilde und Mauern.", "Schwere Platten für die Front.", "Trägt zwei weitere Tränke.",
            "Passt in jede Waffe.", "Verdoppelt die Erfahrung für eine Stunde."
        },
        new[]
        {
            "接近戦に向いた均整の取れた刀身。", "矢や重い一撃を防ぐ。", "戦闘中に頭部を守る。", "遠くの敵を射抜く。", "呪文の力を集める。",
            "少しだけ運を高める。", "呪いと毒を退ける。", "どんな地面でも軽やかに歩ける。", "あらゆる武器をしっかり握れる。",
            "闇の中で着る者を隠す。", "時間をかけて体力を回復する。", "一度だけ魔法を唱えて消える。", "木も鎧も断ち割る。",
            "敵を安全な距離に保つ。", "素早く、静かで、致命的。", "盾も石壁も打ち砕く。", "最前線のための重い鎧板。",
            "薬をさらに二つ持てる。", "どの武器にもはめ込める。", "一時間、経験値が二倍になる。"
        },
        new[]
        {
            "نصل متوازن للقتال القريب.", "يصد السهام والضربات الثقيلة.", "يحمي الرأس في المعركة.", "يصيب الأعداء من بعيد.",
            "يوجه قوة التعاويذ.", "يمنح قليلاً من الحظ.", "يدفع اللعنات والسموم.", "خطوات خفيفة على أي أرض.",
            "قبضة ثابتة على كل سلاح.", "يخفي صاحبه في الظلام.", "يستعيد الصحة مع الوقت.", "يلقي تعويذة مرة ثم يتلاشى.",
            "يشق الخشب والدروع.", "يبقي الخصوم على مسافة آمنة.", "سريع وصامت وقاتل.", "يحطم الدروع والجدران الحجرية.",
            "صفائح ثقيلة للخط الأمامي.", "يحمل جرعتين إضافيتين.", "يناسب أي سلاح.", "يضاعف الخبرة لمدة ساعة."
        }
    };

    /// <summary>The labels of the first <paramref name="items"/> items in <paramref name="language"/>: name, description and price per item.</summary>
    public static string[] Texts(ShopLanguage language, int items)
    {
        if (texts.TryGetValue((language, items), out var cached)) return cached;
        var result = new string[items * LabelsPerItem];
        for (var i = 0; i < items; i++)
        {
            result[i * LabelsPerItem] = Name(language, i);
            result[i * LabelsPerItem + 1] = Descriptions[(int)language][i % Kinds];
            result[i * LabelsPerItem + 2] = Price(language, i);
        }
        texts[(language, items)] = result;
        return result;
    }

    /// <summary>Labels whose text differs between <paramref name="from"/> and <paramref name="to"/>.</summary>
    public static int ChangedLabels(string[] from, string[] to)
    {
        var changed = 0;
        for (var i = 0; i < from.Length; i++)
            if (from[i] != to[i])
                changed++;
        return changed;
    }

    /// <summary>Distinct characters of <paramref name="labels"/> other than white space.</summary>
    public static int DistinctCharacters(string[] labels) => CharacterSet(labels).Count;

    /// <summary>Distinct characters of <paramref name="labels"/>, white space aside, that <paramref name="before"/> never shows: the glyphs a switch must add.</summary>
    public static int NewCharacters(string[] labels, string[] before)
    {
        var added = CharacterSet(labels);
        added.ExceptWith(CharacterSet(before));
        return added.Count;
    }

    static HashSet<char> CharacterSet(string[] labels)
    {
        var set = new HashSet<char>();
        foreach (var label in labels)
        foreach (var character in label)
            if (!char.IsWhiteSpace(character))
                set.Add(character);
        return set;
    }

    static string Name(ShopLanguage language, int item)
    {
        var material = MaterialNames[(int)language][(item / ItemsPerPage * 7 + item) % Materials];
        var kind = KindNames[(int)language][item % Kinds];
        return language switch
        {
            ShopLanguage.English => material + " " + kind,
            ShopLanguage.German => material + kind,
            ShopLanguage.Japanese => material + "の" + kind,
            _ => kind + " " + material
        };
    }

    static string Price(ShopLanguage language, int item)
    {
        var grouped = (50 + item * 7919 % 99_950).ToString("N0", CultureInfo.InvariantCulture);
        switch (language)
        {
            case ShopLanguage.German:
                return grouped.Replace(',', '.');
            case ShopLanguage.Arabic:
                var digits = grouped.ToCharArray();
                for (var i = 0; i < digits.Length; i++)
                    digits[i] = digits[i] == ',' ? '\u066C' : (char)('\u0660' + (digits[i] - '0'));
                return new string(digits);
            default:
                return grouped;
        }
    }
}

/// <summary>
/// Where the shop screen's icons and labels sit: twenty rows to a page inside the rig's content area, pages side by side,
/// the first on screen. A row is a 72-unit icon, the name at the body type step above the description at the dense
/// step, and the price end-aligned at the body step.
/// </summary>
static class ShopLayout
{
    const float RowPitch = ScenarioRig.ContentHeight / ShopContent.ItemsPerPage;
    const float IconSize = 72f;
    const float TextLeft = IconSize + 12f;
    const float PriceWidth = 120f;
    const float TextWidth = ScenarioRig.ContentWidth - TextLeft - 10f - PriceWidth;

    /// <summary>Font size of label part <paramref name="part"/> of an item: 0 name, 1 description, 2 price.</summary>
    public static float FontSize(int part) => part == 1 ? TypeStep.Dense : TypeStep.Body;

    /// <summary>Whether label part <paramref name="part"/> is end-aligned.</summary>
    public static bool EndAligned(int part) => part == 2;

    /// <summary>Left, top, width and height of label part <paramref name="part"/> in row <paramref name="row"/>, from the content area's top-left corner.</summary>
    public static Rect LabelBox(int part, int row)
    {
        var top = row * RowPitch;
        var height = TypeStep.Line(FontSize(part));
        return part switch
        {
            0 => new Rect(TextLeft, top + 2f, TextWidth, height),
            1 => new Rect(TextLeft, top + 44f, TextWidth, height),
            _ => new Rect(ScenarioRig.ContentWidth - PriceWidth, top + (RowPitch - height) * 0.5f, PriceWidth, height)
        };
    }

    /// <summary>Left, top, width and height of the icon in row <paramref name="row"/>.</summary>
    public static Rect IconBox(int row) => new(0f, row * RowPitch + (RowPitch - IconSize) * 0.5f, IconSize, IconSize);

    /// <summary>Labels of the persistent bar, the same in each of its two engines.</summary>
    public static readonly string[] BarTexts = { "Gold 12,450", "Gems 320", "Energy 48/60" };

    /// <summary>
    /// Builds the persistent bar a warm shop opens over: <see cref="BarTexts"/> as UniText labels across the top margin
    /// and as TMP labels across the bottom margin, at the label type step, in one full-canvas container.
    /// </summary>
    /// <remarks>
    /// Both halves stay on screen in every arm's slot, so every arm opens the shop over the same labels, as a shop opens
    /// over a HUD or a currency bar in a game.
    /// </remarks>
    public static RectTransform BuildBar(ScenarioRig rig)
    {
        var root = rig.CreateRoot("Persistent bar");
        AddBar(rig, ScenarioEngine.UniText, root, true);
        AddBar(rig, ScenarioEngine.Tmp, root, false);
        return root;
    }

    static void AddBar(ScenarioRig rig, ScenarioEngine engine, RectTransform root, bool top)
    {
        var bar = new GameObject(top ? "Top bar" : "Bottom bar", typeof(RectTransform)) { layer = 5 }
            .GetComponent<RectTransform>();
        bar.SetParent(root, false);
        var height = top ? ScenarioRig.TopMargin : ScenarioRig.BottomMargin;
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, top ? 1f : 0f);
        bar.pivot = new Vector2(0.5f, top ? 1f : 0f);
        bar.sizeDelta = new Vector2(ScenarioRig.ContentWidth, height);
        bar.anchoredPosition = Vector2.zero;
        const float gutter = 24f;
        var width = (ScenarioRig.ContentWidth - gutter * (BarTexts.Length - 1)) / BarTexts.Length;
        var lineHeight = TypeStep.Line(TypeStep.Label);
        for (var i = 0; i < BarTexts.Length; i++)
        {
            var label = rig.CreateLabel(engine, bar, BarTexts[i], TypeStep.Label);
            label.Place(i * (width + gutter), (height - lineHeight) * 0.5f, width, lineHeight);
            label.Align(HorizontalAlignment.Center);
        }
    }

    /// <summary>Color of item <paramref name="item"/>'s icon, the same in every engine.</summary>
    public static Color IconColor(int item) => Color.HSVToRGB(item * 0.137f % 1f, 0.45f, 0.9f);

    /// <summary>Builds the shop screen of <paramref name="texts"/> into <paramref name="screen"/>, a full-canvas rect, with labels of <paramref name="engine"/>.</summary>
    public static List<ScenarioLabel> BuildCanvas(ScenarioRig rig, ScenarioEngine engine, RectTransform screen, string[] texts)
    {
        var labels = new List<ScenarioLabel>(texts.Length);
        var items = texts.Length / ShopContent.LabelsPerItem;
        for (var pageIndex = 0; pageIndex * ShopContent.ItemsPerPage < items; pageIndex++)
        {
            var page = new GameObject($"Page {pageIndex}", typeof(RectTransform)) { layer = 5 }.GetComponent<RectTransform>();
            page.SetParent(screen, false);
            page.anchorMin = new Vector2(pageIndex, 0f);
            page.anchorMax = new Vector2(pageIndex + 1f, 1f);
            page.offsetMin = Vector2.zero;
            page.offsetMax = Vector2.zero;
            var content = ScenarioRig.Content(page);
            for (var row = 0; row < ShopContent.ItemsPerPage; row++)
            {
                var item = pageIndex * ShopContent.ItemsPerPage + row;
                var icon = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image)) { layer = 5 };
                icon.transform.SetParent(content, false);
                var iconBox = IconBox(row);
                ScenarioRig.Place((RectTransform)icon.transform, iconBox.x, iconBox.y, iconBox.width, iconBox.height);
                icon.GetComponent<UnityEngine.UI.Image>().color = IconColor(item);
                for (var part = 0; part < ShopContent.LabelsPerItem; part++)
                {
                    var label = rig.CreateLabel(engine, content, texts[item * ShopContent.LabelsPerItem + part], FontSize(part));
                    var box = LabelBox(part, row);
                    label.Place(box.x, box.y, box.width, box.height);
                    if (EndAligned(part)) label.Align(HorizontalAlignment.End);
                    labels.Add(label);
                }
            }
        }
        return labels;
    }

#if !LIGHTSIDE_NO_UITOOLKIT
    /// <summary>Builds the shop screen of <paramref name="texts"/> into <paramref name="screen"/>, an element spanning <paramref name="panel"/>.</summary>
    public static List<Label> BuildPanel(ScenarioPanel panel, VisualElement screen, string[] texts)
    {
        var labels = new List<Label>(texts.Length);
        var items = texts.Length / ShopContent.LabelsPerItem;
        for (var pageIndex = 0; pageIndex * ShopContent.ItemsPerPage < items; pageIndex++)
        {
            var page = new VisualElement { name = $"Page {pageIndex}" };
            page.style.position = UnityEngine.UIElements.Position.Absolute;
            page.style.left = Length.Percent(100f * pageIndex);
            page.style.top = 0f;
            page.style.width = Length.Percent(100f);
            page.style.height = Length.Percent(100f);
            screen.Add(page);
            var content = new VisualElement { name = "Content" };
            content.style.position = UnityEngine.UIElements.Position.Absolute;
            content.style.left = Length.Percent(50f);
            content.style.marginLeft = -ScenarioRig.ContentWidth * 0.5f;
            content.style.width = ScenarioRig.ContentWidth;
            content.style.top = ScenarioRig.TopMargin;
            content.style.bottom = ScenarioRig.BottomMargin;
            page.Add(content);
            for (var row = 0; row < ShopContent.ItemsPerPage; row++)
            {
                var item = pageIndex * ShopContent.ItemsPerPage + row;
                var icon = new VisualElement { name = "Icon" };
                Place(icon, IconBox(row));
                icon.style.backgroundColor = IconColor(item);
                content.Add(icon);
                for (var part = 0; part < ShopContent.LabelsPerItem; part++)
                {
                    var label = panel.CreateLabel(texts[item * ShopContent.LabelsPerItem + part], FontSize(part));
                    Place(label, LabelBox(part, row));
                    label.style.unityTextAlign = EndAligned(part) ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                    content.Add(label);
                    labels.Add(label);
                }
            }
        }
        return labels;
    }

    static void Place(VisualElement element, Rect box)
    {
        element.style.position = UnityEngine.UIElements.Position.Absolute;
        element.style.left = box.x;
        element.style.top = box.y;
        element.style.width = box.width;
        element.style.height = box.height;
    }
#endif
}

/// <summary>Bytes of the glyph atlas textures an engine holds, from each texture's size and format.</summary>
static class AtlasMemory
{
    /// <summary>Bytes of <paramref name="texture"/>'s top mip level times its slices; 0 for none.</summary>
    public static long Bytes(Texture texture)
    {
        if (texture == null || texture.width == 0 || texture.height == 0) return 0;
        var slices = texture switch
        {
            Texture2DArray array => array.depth,
            RenderTexture { dimension: TextureDimension.Tex2DArray } target => target.volumeDepth,
            _ => 1
        };
        return (long)GraphicsFormatUtility.ComputeMipmapSize(texture.width, texture.height, texture.graphicsFormat) * slices;
    }

    /// <summary>Bytes of every atlas texture of <paramref name="chain"/>.</summary>
    public static long Tmp(List<TMP_FontAsset> chain)
    {
        long bytes = 0;
        foreach (var font in chain)
            if (font.atlasTextures != null)
                foreach (var texture in font.atlasTextures)
                    bytes += Bytes(texture);
        return bytes;
    }
}

/// <summary>A one-shot case of the shop screen: its id, whether round 0 is its result, and the arms it builds in a rig.</summary>
sealed class ShopCase
{
    readonly Func<ShopContext, List<ShopArm>> createArms;

    public ShopCase(string id, bool coldResult, bool usesPanel, bool persistentBar,
        Func<ShopContext, List<ShopArm>> createArms)
    {
        Id = id;
        ColdResult = coldResult;
        UsesPanel = usesPanel;
        PersistentBar = persistentBar;
        this.createArms = createArms;
    }

    public string Id { get; }

    /// <summary>Whether round 0, each arm's first operation in the process, is the result rather than a warm-up.</summary>
    public bool ColdResult { get; }

    /// <summary>Whether the case has a UI Toolkit arm and needs the suite's panel.</summary>
    public bool UsesPanel { get; }

    /// <summary>Whether every arm opens over <see cref="ShopLayout.BuildBar"/>, built before the rounds and kept on screen to the end.</summary>
    public bool PersistentBar { get; }

    public List<ShopArm> CreateArms(ShopContext context) => createArms(context);
}

/// <summary>What the shop arms build with: the scenario rig, the TMP primary font and, where UI Toolkit runs, the scenario panel.</summary>
sealed class ShopContext
{
    public ShopContext(ScenarioRig rig, TMP_FontAsset tmpFont)
    {
        Rig = rig;
        TmpFont = tmpFont;
    }

#if !LIGHTSIDE_NO_UITOOLKIT
    public ShopContext(ScenarioRig rig, TMP_FontAsset tmpFont, ScenarioPanel panel) : this(rig, tmpFont) => Panel = panel;

    /// <summary>The panel of a case that uses one; null otherwise.</summary>
    public ScenarioPanel Panel { get; }
#endif

    public ScenarioRig Rig { get; }
    public TMP_FontAsset TmpFont { get; }
}

/// <summary>
/// The one-shot cases of opening the shop screen and switching its language. Engines are UniText (parallel and single
/// threaded), TMP and, for the language switch where the player has it, UI Toolkit.
/// </summary>
/// <remarks>
/// <c>screenOpen.cold</c> is the first screen of a process and must run first in its launch. <c>screenOpen</c> and
/// <c>screenOpen.600</c> open the same screen warm over a persistent bar, as a shop opens over a HUD;
/// <c>screenOpen.alone</c> reopens it with no other text on screen. The language switches clear every engine's glyph
/// data before each round, so every round adds the target language's glyphs.
/// </remarks>
static class ShopScenarios
{
    const string ColdOpenId = "screenOpen.cold";

    const int RealisticItems = 20;
    const int StressItems = 200;

    static List<ShopCase> cases;

    /// <summary>
    /// Every shop case in the order a shared launch runs them: the cold first screen first, then the lone reopen right
    /// after the warm open, so the two start from the same process state, before the 600-label screen grows the heap
    /// and the atlas.
    /// </summary>
    public static IReadOnlyList<ShopCase> Cases() => cases ??= new List<ShopCase>
    {
        Open(ColdOpenId, true, false, RealisticItems),
        Open("screenOpen", false, true, RealisticItems),
        Open("screenOpen.alone", false, false, RealisticItems),
        Open("screenOpen.600", false, true, StressItems),
        Switch("langSwitch.de", ShopLanguage.German, RealisticItems),
        Switch("langSwitch.ja", ShopLanguage.Japanese, RealisticItems),
        Switch("langSwitch.ar", ShopLanguage.Arabic, RealisticItems),
        Switch("langSwitch.ja.600", ShopLanguage.Japanese, StressItems)
    };

    /// <summary>
    /// The cold case pairs UniText's default with TMP, since both UniText thread modes share one first use in a process;
    /// the warm cases add UniText single-threaded.
    /// </summary>
    static ShopCase Open(string id, bool cold, bool persistentBar, int items) => new(id, cold, false, persistentBar, context =>
    {
        var arms = new List<ShopArm> { new ShopOpenArm(id, context, ScenarioEngine.UniText, true, items) };
        if (!cold) arms.Add(new ShopOpenArm(id + ".st", context, ScenarioEngine.UniText, false, items));
        arms.Add(new ShopOpenArm(id + ".tmp", context, ScenarioEngine.Tmp, true, items));
        return arms;
    });

    /// <summary>UI Toolkit joins where the player has it: not without the UI Toolkit module, not in web players.</summary>
    static ShopCase Switch(string id, ShopLanguage target, int items) => new(id, false, PanelArms, false, context =>
    {
        var arms = new List<ShopArm>
        {
            new ShopSwitchArm(id, context, ShopEngine.UniText, true, target, items),
            new ShopSwitchArm(id + ".st", context, ShopEngine.UniText, false, target, items),
            new ShopSwitchArm(id + ".tmp", context, ShopEngine.Tmp, true, target, items)
        };
#if !LIGHTSIDE_NO_UITOOLKIT && !(UNITY_WEBGL && !UNITY_EDITOR)
        arms.Add(new ShopSwitchArm(id + ".uitk", context, ShopEngine.UIToolkit, true, target, items));
#endif
        return arms;
    });

    static bool PanelArms =>
#if !LIGHTSIDE_NO_UITOOLKIT && !(UNITY_WEBGL && !UNITY_EDITOR)
        true;
#else
        false;
#endif
}

enum ShopEngine
{
    UniText,
    Tmp,
    UIToolkit
}

/// <summary>
/// An arm of a shop case: one engine in one thread mode. UniText arms set <see cref="UniTextBase.UseParallel"/> and the
/// glyph atlas's thread mode in <see cref="Prepare"/>, so the rasterization of a single-threaded arm stays on the main
/// thread too.
/// </summary>
abstract class ShopArm : IBenchmarkOneShotArm, IDisposable
{
    readonly TMP_FontAsset tmpFont;

    protected ShopArm(string id, ShopContext context, ShopEngine engine, bool parallel, int labels)
    {
        Id = id;
        Engine = engine;
        Parallel = parallel;
        Labels = labels;
        tmpFont = context.TmpFont;
    }

    public string Id { get; }

    protected ShopEngine Engine { get; }

    protected bool Parallel { get; }

    /// <summary>Labels of the screen: the arm's load.</summary>
    protected int Labels { get; }

    /// <summary>What the arm drew and checked, written as rounds pass; the suite stores it under the case's workload.</summary>
    public JObject Workload { get; } = new();

    /// <summary>
    /// False where the engine draws something other than the case's first arm does; a TMP arm whose fonts run without
    /// runtime font features is never comparable.
    /// </summary>
    protected virtual bool Comparable => Engine != ShopEngine.Tmp || TmpFontChain.FeaturesOn(tmpFont);

    public abstract IEnumerator Prepare();
    public abstract void Operate();
    public abstract bool Committed { get; }
    public abstract IEnumerator Reset();
    public abstract void Dispose();

    public void Describe(JObject arm)
    {
        arm["engine"] = Engine switch
        {
            ShopEngine.UniText => "unitext",
            ShopEngine.Tmp => "tmp",
            _ => "uitk"
        };
        if (Engine == ShopEngine.UniText) arm["threads"] = Parallel ? "parallel" : "single";
        else arm["threads"] = JValue.CreateNull();
        arm["style"] = "styled";
        arm["load"] = Labels;
        arm["baseline"] = false;
        if (!Comparable) arm["comparable"] = false;
    }

    protected void ApplyThreads()
    {
        var parallel = Engine != ShopEngine.UniText || Parallel;
        UniTextBase.UseParallel = parallel;
        GlyphAtlas.forceSingleThreaded = !parallel;
    }
}

/// <summary>
/// Opens the shop screen: <see cref="Operate"/> instantiates a prefab of its icons and labels, built once before the first
/// round as a loaded prefab is, under an empty full-canvas container; committed once every label holds glyphs.
/// </summary>
sealed class ShopOpenArm : ShopArm
{
    readonly ScenarioRig rig;
    readonly ScenarioEngine engine;
    readonly string[] texts;
    RectTransform template;
    RectTransform screen;
    GameObject instance;
    UniTextBase[] uniTexts;
    TMP_Text[] tmpTexts;
    int glyphs = -1;
    bool captured;

    public ShopOpenArm(string id, ShopContext context, ScenarioEngine engine, bool parallel, int items)
        : base(id, context, engine == ScenarioEngine.Tmp ? ShopEngine.Tmp : ShopEngine.UniText, parallel,
            items * ShopContent.LabelsPerItem)
    {
        rig = context.Rig;
        this.engine = engine;
        texts = ShopContent.Texts(ShopLanguage.English, items);
    }

    public override IEnumerator Prepare()
    {
        ApplyThreads();
        if (template == null)
        {
            template = rig.CreateTemplate(Id);
            ShopLayout.BuildCanvas(rig, engine, template, texts);
        }
        screen = rig.CreateRoot(Id);
        yield break;
    }

    public override void Operate() => instance = Object.Instantiate(template.gameObject, screen, false);

    /// <remarks>The first read collects the copy's labels; reading glyph counts does no layout work.</remarks>
    public override bool Committed
    {
        get
        {
            if (Engine == ShopEngine.UniText)
            {
                uniTexts ??= instance.GetComponentsInChildren<UniTextBase>();
                foreach (var text in uniTexts)
                    if (text.GlyphCount == 0) return false;
                return true;
            }
            tmpTexts ??= instance.GetComponentsInChildren<TMP_Text>();
            foreach (var text in tmpTexts)
                if (text.textInfo.characterCount == 0) return false;
            return true;
        }
    }

    /// <exception cref="InvalidOperationException">The copy holds another label count, or draws other glyphs than the first round did.</exception>
    public override IEnumerator Reset()
    {
        var labels = Engine == ShopEngine.UniText ? uniTexts.Length : tmpTexts.Length;
        if (labels != Labels)
            throw new InvalidOperationException($"'{Id}' opened {labels} labels instead of {Labels}.");
        var drawn = UniTextScenarios.CountGlyphs(instance.transform);
        if (glyphs < 0)
        {
            glyphs = drawn;
            Workload["labels"] = Labels;
            Workload["images"] = Labels / ShopContent.LabelsPerItem;
            Workload["pages"] = (Labels / ShopContent.LabelsPerItem + ShopContent.ItemsPerPage - 1) / ShopContent.ItemsPerPage;
            Workload["glyphs"] = drawn;
            Workload["distinctCharacters"] = ShopContent.DistinctCharacters(texts);
            Workload["creation"] = "one instantiation of a prefab holding every icon and label";
            if (Engine == ShopEngine.Tmp) Workload["rival"] = TmpFontChain.Rival(new[] { tmpTexts[0] });
        }
        else if (drawn != glyphs)
            throw new InvalidOperationException($"'{Id}' drew {drawn} glyphs; its first open drew {glyphs}.");
        if (!captured)
        {
            captured = true;
            yield return BenchmarkScreenshot.Capture($"scenario-{Id}");
        }
        Object.Destroy(screen.gameObject);
        screen = null;
        instance = null;
        uniTexts = null;
        tmpTexts = null;
        for (var i = 0; i < 3; i++)
            yield return null;
    }

    public override void Dispose()
    {
        if (template != null) Object.Destroy(template.gameObject);
        template = null;
    }
}

/// <summary>
/// Switches the shop screen from English to one language: <see cref="Operate"/> sets every label's text, and UI Toolkit
/// labels also take the right-to-left direction for Arabic. Before each round the arm hides its screen, clears its
/// engine's glyph data, shows English again and waits until every label drew it; the operation commits once every label
/// whose text changes regenerated. A label that reads the same in both languages, such as a price Japanese writes as
/// English does, is left alone by every engine and is not waited for.
/// </summary>
/// <remarks>
/// Each round's <see cref="Reset"/> checks the work: every label shows its text and drew glyphs, the same count as in the
/// first round. The workload records the atlas bytes the engine held before and after each switch; only the first
/// switch of an engine in its process starts from atlases that hold the English screen alone, so <c>firstOfEngine</c>
/// marks the arm whose first operation that was.
/// </remarks>
sealed class ShopSwitchArm : ShopArm
{
    const int MaxDrawFrames = 120;

    static readonly HashSet<ShopEngine> enginesSwitched = new();

    readonly ShopContext context;
    readonly ShopLanguage target;
    readonly string[] english;
    readonly string[] blank;
    readonly string[] targetTexts;
    readonly int[] glyphs;
    readonly JArray atlasOperations = new();
    ShopView view;
    long atlasBefore;
    int glyphTotal = -1;
    bool captured;

    public ShopSwitchArm(string id, ShopContext context, ShopEngine engine, bool parallel, ShopLanguage target, int items)
        : base(id, context, engine, parallel, items * ShopContent.LabelsPerItem)
    {
        this.context = context;
        this.target = target;
        english = ShopContent.Texts(ShopLanguage.English, items);
        targetTexts = ShopContent.Texts(target, items);
        blank = new string[english.Length];
        for (var i = 0; i < blank.Length; i++)
            blank[i] = string.Empty;
        glyphs = new int[english.Length];
    }

    /// <summary>TMP lays Arabic out unshaped and left to right.</summary>
    protected override bool Comparable => base.Comparable && !(Engine == ShopEngine.Tmp && target == ShopLanguage.Arabic);

    public override IEnumerator Prepare()
    {
        ApplyThreads();
        view ??= CreateView();
        view.Show(false);
        yield return null;
        view.ClearGlyphs();
        view.SetTexts(blank, false);
        view.SetTexts(english, false);
        view.MarkCommits(blank, english);
        view.Show(true);
        for (var frame = 0; !view.AllCommitted; frame++)
        {
            if (frame == MaxDrawFrames)
                throw new InvalidOperationException($"'{Id}': the English screen did not draw within {MaxDrawFrames} frames.");
            yield return null;
        }
        yield return null;
        yield return null;
        atlasBefore = view.AtlasBytes;
        view.MarkCommits(english, targetTexts);
    }

    public override void Operate() => view.SetTexts(targetTexts, target == ShopLanguage.Arabic);

    public override bool Committed => view.AllCommitted;

    /// <exception cref="InvalidOperationException">A label shows another text, drew no glyphs, or the screen drew other glyphs than in the first round.</exception>
    public override IEnumerator Reset()
    {
        var atlasAfter = view.AtlasBytes;
        var firstOfEngine = enginesSwitched.Add(Engine);
        atlasOperations.Add(new JObject
        {
            ["beforeBytes"] = atlasBefore,
            ["afterBytes"] = atlasAfter,
            ["addedBytes"] = atlasAfter - atlasBefore,
            ["firstOfEngine"] = firstOfEngine
        });
        yield return view.Verify(targetTexts, glyphs);
        var total = 0;
        foreach (var count in glyphs)
            total += count;
        if (glyphTotal < 0)
        {
            glyphTotal = total;
            Workload["labels"] = Labels;
            Workload["changedLabels"] = ShopContent.ChangedLabels(english, targetTexts);
            Workload["language"] = target.ToString();
            Workload["glyphs"] = total;
            Workload["distinctCharacters"] = ShopContent.DistinctCharacters(targetTexts);
            Workload["newCharacters"] = ShopContent.NewCharacters(targetTexts, english);
            Workload["glyphCount"] = view.GlyphCountSource;
            Workload["atlas"] = atlasOperations;
            var rival = view.Rival;
            if (rival != null) Workload["rival"] = rival;
        }
        else if (total != glyphTotal)
            throw new InvalidOperationException($"'{Id}' drew {total} glyphs; its first switch drew {glyphTotal}.");
        if (!captured)
        {
            captured = true;
            yield return BenchmarkScreenshot.Capture($"scenario-{Id}");
        }
        view.Show(false);
        yield return null;
    }

    public override void Dispose()
    {
        view?.Dispose();
        view = null;
    }

    ShopView CreateView()
    {
#if !LIGHTSIDE_NO_UITOOLKIT
        if (Engine == ShopEngine.UIToolkit)
            return new PanelShopView(context.Panel, Id, english);
#endif
        return new CanvasShopView(context.Rig, Engine == ShopEngine.Tmp ? ScenarioEngine.Tmp : ScenarioEngine.UniText, Id,
            english, context.TmpFont);
    }
}

/// <summary>
/// A built shop screen of one engine that the language switch drives: it shows or hides, takes texts, clears its engine's
/// glyph data, and reports whether every label it marked regenerated.
/// </summary>
abstract class ShopView : IDisposable
{
    protected bool[] committed;

    /// <summary>Whether every label <see cref="MarkCommits"/> marked regenerated since.</summary>
    public bool AllCommitted
    {
        get
        {
            foreach (var flag in committed)
                if (!flag) return false;
            return true;
        }
    }

    /// <summary>Marks label <c>i</c> as awaited when <paramref name="from"/>[i] and <paramref name="to"/>[i] differ: only a changed text regenerates.</summary>
    public void MarkCommits(string[] from, string[] to)
    {
        for (var i = 0; i < committed.Length; i++)
            committed[i] = from[i] == to[i];
    }

    /// <summary>Bytes of the glyph atlas textures the engine holds.</summary>
    public abstract long AtlasBytes { get; }

    /// <summary>How <see cref="Verify"/> counts a label's glyphs.</summary>
    public abstract string GlyphCountSource { get; }

    /// <summary>The rival block of a TMP screen (<see cref="TmpFontChain.Rival"/>); null for other engines.</summary>
    public virtual JObject Rival => null;

    public abstract void Show(bool visible);

    /// <summary>Sets label <c>i</c> to <paramref name="texts"/>[i]; UI Toolkit labels also take the direction <paramref name="rightToLeft"/>.</summary>
    public abstract void SetTexts(string[] texts, bool rightToLeft);

    /// <summary>Empties the glyph data of every font the screen draws with, keeping the atlas storage the engine keeps.</summary>
    public abstract void ClearGlyphs();

    /// <summary>Fills <paramref name="glyphs"/> with each label's glyph count.</summary>
    /// <exception cref="InvalidOperationException">A label does not show its text or drew no glyphs.</exception>
    public abstract IEnumerator Verify(string[] texts, int[] glyphs);

    public abstract void Dispose();
}

/// <summary>The shop screen as UniText or TMP labels on the scenario canvas.</summary>
sealed class CanvasShopView : ShopView
{
    readonly RectTransform root;
    readonly List<ScenarioLabel> labels;
    readonly Action[] uniTextCommits;
    readonly Dictionary<Object, int> tmpIndex;
    readonly Action<Object> tmpChanged;
    readonly List<TMP_FontAsset> tmpFonts;

    public CanvasShopView(ScenarioRig rig, ScenarioEngine engine, string id, string[] texts, TMP_FontAsset tmpFont)
    {
        root = rig.CreateRoot(id);
        root.gameObject.SetActive(false);
        labels = ShopLayout.BuildCanvas(rig, engine, root, texts);
        committed = new bool[labels.Count];
        if (engine == ScenarioEngine.UniText)
        {
            uniTextCommits = new Action[labels.Count];
            for (var i = 0; i < labels.Count; i++)
            {
                var index = i;
                uniTextCommits[i] = () => committed[index] = true;
                labels[i].UniText.LayoutCommitted += uniTextCommits[i];
            }
            return;
        }
        tmpFonts = TmpFontChain.Of(tmpFont);
        tmpIndex = new Dictionary<Object, int>(labels.Count);
        for (var i = 0; i < labels.Count; i++)
            tmpIndex.Add(labels[i].Graphic, i);
        tmpChanged = changed =>
        {
            if (tmpIndex.TryGetValue(changed, out var index)) committed[index] = true;
        };
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(tmpChanged);
    }

    public override long AtlasBytes
    {
        get
        {
            if (tmpFonts != null) return AtlasMemory.Tmp(tmpFonts);
            var atlases = new List<GlyphAtlas>(2);
            foreach (var label in labels)
            {
                var atlas = GlyphAtlas.GetInstance(label.UniText.RenderMode);
                if (!atlases.Contains(atlas)) atlases.Add(atlas);
            }
            long bytes = 0;
            foreach (var atlas in atlases)
                bytes += AtlasMemory.Bytes(atlas.AtlasTexture);
            return bytes;
        }
    }

    public override string GlyphCountSource => tmpFonts != null ? "TMP textInfo.characterCount" : "UniText GlyphCount";

    public override JObject Rival => tmpFonts != null ? TmpFontChain.Rival(labels[0].TmpLayers) : null;

    public override void Show(bool visible) => root.gameObject.SetActive(visible);

    public override void SetTexts(string[] texts, bool rightToLeft)
    {
        for (var i = 0; i < labels.Count; i++)
            labels[i].SetText(texts[i]);
    }

    public override void ClearGlyphs()
    {
        if (tmpFonts == null)
        {
            UniTextFont.ClearRuntimeData();
            return;
        }
        foreach (var font in tmpFonts)
            if (font.atlasPopulationMode == AtlasPopulationMode.Dynamic)
                font.ClearFontAssetData(false);
    }

    public override IEnumerator Verify(string[] texts, int[] glyphs)
    {
        for (var i = 0; i < labels.Count; i++)
        {
            if (!labels[i].Shows(texts[i]))
                throw new InvalidOperationException($"'{labels[i].Rect.name}' does not show '{texts[i]}'.");
            glyphs[i] = labels[i].Glyphs;
            if (glyphs[i] == 0)
                throw new InvalidOperationException($"'{labels[i].Rect.name}' drew no glyphs for '{texts[i]}'.");
        }
        yield break;
    }

    public override void Dispose()
    {
        if (uniTextCommits != null)
            for (var i = 0; i < labels.Count; i++)
                if (labels[i].UniText != null)
                    labels[i].UniText.LayoutCommitted -= uniTextCommits[i];
        if (tmpChanged != null) TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(tmpChanged);
        if (root != null) Object.Destroy(root.gameObject);
    }
}

#if !LIGHTSIDE_NO_UITOOLKIT
/// <summary>The shop screen as UI Toolkit labels in the scenario panel.</summary>
sealed class PanelShopView : ShopView
{
    const int MaxVerifyFrames = 60;

    readonly VisualElement screen;
    readonly List<Label> labels;
    readonly Action<MeshGenerationContext>[] repaints;
    readonly List<FontAsset> fonts;

    public PanelShopView(ScenarioPanel panel, string id, string[] texts)
    {
        screen = new VisualElement { name = id };
        screen.style.position = UnityEngine.UIElements.Position.Absolute;
        screen.style.width = Length.Percent(100f);
        screen.style.height = Length.Percent(100f);
        screen.style.display = DisplayStyle.None;
        panel.Root.Add(screen);
        labels = ShopLayout.BuildPanel(panel, screen, texts);
        committed = new bool[labels.Count];
        repaints = new Action<MeshGenerationContext>[labels.Count];
        for (var i = 0; i < labels.Count; i++)
        {
            var index = i;
            repaints[i] = _ => committed[index] = true;
            labels[i].generateVisualContent += repaints[i];
        }
        fonts = new List<FontAsset> { panel.Font };
        if (panel.Font.fallbackFontAssetTable != null) fonts.AddRange(panel.Font.fallbackFontAssetTable);
    }

    public override long AtlasBytes
    {
        get
        {
            long bytes = 0;
            foreach (var font in fonts)
                if (font.atlasTextures != null)
                    foreach (var texture in font.atlasTextures)
                        bytes += AtlasMemory.Bytes(texture);
            return bytes;
        }
    }

    public override string GlyphCountSource =>
#if UNITY_6000_3_OR_NEWER
        "UI Toolkit PostProcessTextVertices glyphs of a regeneration after the switch";
#else
        "none: this Unity has no per-label glyph callback";
#endif

    public override void Show(bool visible) => screen.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

    public override void SetTexts(string[] texts, bool rightToLeft)
    {
        var direction = rightToLeft ? LanguageDirection.RTL : LanguageDirection.LTR;
        for (var i = 0; i < labels.Count; i++)
        {
            labels[i].text = texts[i];
            labels[i].languageDirection = direction;
        }
    }

    public override void ClearGlyphs()
    {
        foreach (var font in fonts)
            font.ClearFontAssetData(false);
    }

    /// <remarks>Counts glyphs in an untimed regeneration with the glyph callback attached, so the measured switch runs without it.</remarks>
    public override IEnumerator Verify(string[] texts, int[] glyphs)
    {
        for (var i = 0; i < labels.Count; i++)
            if (labels[i].text != texts[i])
                throw new InvalidOperationException($"UI Toolkit label {i} does not show '{texts[i]}'.");
#if UNITY_6000_3_OR_NEWER
        var counted = new bool[labels.Count];
        for (var i = 0; i < labels.Count; i++)
        {
            var index = i;
            labels[i].PostProcessTextVertices = drawn =>
            {
                glyphs[index] = drawn.Count;
                counted[index] = true;
            };
            labels[i].MarkDirtyText();
        }
        try
        {
            for (var frame = 0; Array.IndexOf(counted, false) >= 0; frame++)
            {
                if (frame == MaxVerifyFrames)
                    throw new InvalidOperationException($"UI Toolkit labels did not regenerate within {MaxVerifyFrames} frames for the glyph count.");
                yield return null;
            }
        }
        finally
        {
            foreach (var label in labels)
                label.PostProcessTextVertices = null;
        }
        for (var i = 0; i < labels.Count; i++)
            if (glyphs[i] == 0)
                throw new InvalidOperationException($"UI Toolkit label {i} drew no glyphs for '{texts[i]}'.");
#else
        Array.Clear(glyphs, 0, glyphs.Length);
        yield break;
#endif
    }

    public override void Dispose()
    {
        for (var i = 0; i < labels.Count; i++)
            labels[i].generateVisualContent -= repaints[i];
        screen.RemoveFromHierarchy();
    }
}

/// <summary>
/// The UI Toolkit panel the scenario suite's UI Toolkit arms draw in: a run-time copy of the bench's panel settings that
/// scales panel units like the scenario canvas, and the house-styled fonts its labels use, isolated from every fallback
/// the bench does not name.
/// </summary>
sealed class ScenarioPanel : IDisposable
{
    const int ReadyFrames = 30;

    readonly PanelSettings settings;
    readonly GameObject host;
    readonly UIDocument document;
    readonly VisualTreeAsset labelTemplate;

    /// <exception cref="InvalidOperationException">The panel settings, label template or font is unassigned.</exception>
    public ScenarioPanel(PanelSettings source, VisualTreeAsset labelTemplate, Font font, IReadOnlyList<Font> fallbacks)
    {
        if (source == null || labelTemplate == null || font == null)
            throw new InvalidOperationException("The scenario suite's UI Toolkit panel settings, label template and font must be assigned.");
        this.labelTemplate = labelTemplate;
        settings = Object.Instantiate(source);
        settings.name = source.name + " (scenarios)";
        settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        settings.referenceResolution = new Vector2Int((int)ScenarioRig.ReferenceWidth, (int)ScenarioRig.ReferenceHeight);
        settings.match = ScenarioRig.Match;
        Font = LookCalibrationProfile.CreateUIToolkitFont(font, fallbacks, LookCalibrationProfile.House);
        host = new GameObject("ScenarioPanel");
        document = host.AddComponent<UIDocument>();
        document.panelSettings = settings;
    }

    /// <summary>The labels' font with its fallbacks, styled for the house look.</summary>
    public FontAsset Font { get; }

    public VisualElement Root => document.rootVisualElement;

    /// <summary>Waits until the panel laid out its root, then isolates its fonts.</summary>
    /// <exception cref="InvalidOperationException">The panel never laid out, or a fallback the bench does not name stays reachable.</exception>
    public IEnumerator Ready()
    {
        for (var frame = 0; frame < ReadyFrames; frame++)
        {
            var root = document.rootVisualElement;
            if (root?.panel != null && root.panel.visualTree.layout.width > 0f)
            {
                if (!UIToolkitFontIsolation.Isolate(settings, null, out var error))
                    throw new InvalidOperationException($"UI Toolkit font isolation failed: {error}");
                yield break;
            }
            yield return null;
        }
        throw new InvalidOperationException($"The scenario panel did not lay out within {ReadyFrames} frames.");
    }

    /// <summary>A copy of the bench's label template showing <paramref name="text"/> at <paramref name="fontSize"/> panel units, with the house outline and shadow.</summary>
    public Label CreateLabel(string text, float fontSize)
    {
        var label = labelTemplate.CloneTree().Q<Label>()
                    ?? throw new InvalidOperationException($"The UXML template {labelTemplate.name} holds no Label.");
#if UNITY_2023_2_OR_NEWER
        label.emojiFallbackSupport = false;
#endif
#if UNITY_6000_0_OR_NEWER
        label.style.unityTextGenerator = TextGeneratorType.Advanced;
#endif
        label.style.unityFontDefinition = FontDefinition.FromSDFFont(Font);
        label.style.fontSize = new Length(fontSize, LengthUnit.Pixel);
        LookCalibrationProfile.ApplyUIToolkit(label, LookCalibrationProfile.House, fontSize);
        label.text = text;
        return label;
    }

    public void Dispose()
    {
        Object.Destroy(host);
        Object.Destroy(settings);
        if (Font.fallbackFontAssetTable != null)
            foreach (var fallback in Font.fallbackFontAssetTable)
                DestroyFont(fallback);
        DestroyFont(Font);
    }

    static void DestroyFont(FontAsset font)
    {
        if (font == null) return;
        if (font.atlasTextures != null)
            foreach (var texture in font.atlasTextures)
                if (texture != null) Object.Destroy(texture);
        if (font.material != null) Object.Destroy(font.material);
        Object.Destroy(font);
    }
}
#endif
