#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace LightSide
{
    /// <summary>
    /// Compiles the Unicode Character Database files of one folder into <c>UnicodeData.bytes</c>, the file
    /// <see cref="UnicodeDataProvider"/> reads. The same sources always give the same bytes.
    /// </summary>
    internal sealed unsafe class UnicodeDataBuilder
    {
        private const int ScalarCount = 0x110000;

        /// <summary>Reads one property value of a UCD line into the properties of a codepoint.</summary>
        private delegate void PropertyReader(ref UnicodeProperties properties, string value);

        /// <summary>UCD aliases of <see cref="BidiClass"/>, in its declaration order.</summary>
        private static readonly string[] bidiClassAliases =
        {
            "L", "R", "AL", "EN", "ES", "ET", "AN", "CS", "NSM", "BN", "B", "S", "WS", "ON",
            "LRE", "LRO", "RLE", "RLO", "PDF", "LRI", "RLI", "FSI", "PDI"
        };

        /// <summary>UCD aliases of <see cref="JoiningType"/>, in its declaration order.</summary>
        private static readonly string[] joiningTypeAliases = { "U", "T", "C", "L", "R", "D" };

        private readonly string folder;

        /// <summary>The properties of every codepoint, then those of the values outside the codepoint space.</summary>
        private readonly UnicodeProperties[] properties = new UnicodeProperties[ScalarCount + 1];

        private readonly int[] uppercase = Enumerable.Range(0, ScalarCount).ToArray();
        private readonly int[] lowercase = Enumerable.Range(0, ScalarCount).ToArray();
        private readonly int[] titlecase = Enumerable.Range(0, ScalarCount).ToArray();
        private readonly Dictionary<int, int[]> canonicalDecompositions = new();

        /// <summary>Compiles the UCD files of <paramref name="folder"/>, which keep their unicode.org names, into <paramref name="outputPath"/>.</summary>
        /// <exception cref="InvalidDataException">A file names a property value UniText does not know.</exception>
        public static void Build(string folder, string outputPath)
            => File.WriteAllBytes(outputPath, new UnicodeDataBuilder(folder).Compile());

        private UnicodeDataBuilder(string folder)
        {
            this.folder = folder;
            Array.Fill(properties, new UnicodeProperties
            {
                bidiClass = BidiClass.LeftToRight,
                joiningType = JoiningType.NonJoining,
                script = UnicodeScript.Unknown,
                lineBreak = LineBreakClass.XX,
                generalCategory = GeneralCategory.Cn,
                eastAsianWidth = EastAsianWidth.N,
                graphemeBreak = GraphemeClusterBreak.Other,
                wordBreak = WordBreakProperty.Other
            });

            Load("DerivedBidiClass.txt", (ref UnicodeProperties p, string v) => p.bidiClass = (BidiClass)ParseAlias(bidiClassAliases, v));
            Load("DerivedJoiningType.txt", (ref UnicodeProperties p, string v) => p.joiningType = (JoiningType)ParseAlias(joiningTypeAliases, v));
            Load("Scripts.txt", (ref UnicodeProperties p, string v) => p.script = ParseName<UnicodeScript>(v.Replace("_", "")));
            Load("LineBreak.txt", (ref UnicodeProperties p, string v) => p.lineBreak = ParseName<LineBreakClass>(v));
            Load("DerivedGeneralCategory.txt", (ref UnicodeProperties p, string v) => p.generalCategory = ParseName<GeneralCategory>(v));
            Load("EastAsianWidth.txt", (ref UnicodeProperties p, string v) => p.eastAsianWidth = ParseName<EastAsianWidth>(v));
            Load("GraphemeBreakProperty.txt", (ref UnicodeProperties p, string v) => p.graphemeBreak = ParseName<GraphemeClusterBreak>(v));
            Load("WordBreakProperty.txt", (ref UnicodeProperties p, string v) => p.wordBreak = ParseName<WordBreakProperty>(v));
            Load("DerivedCoreProperties.txt", (ref UnicodeProperties p, string v) => p.indicConjunctBreak = ParseName<IndicConjunctBreak>(v), "InCB");
            Load("emoji-data.txt", (ref UnicodeProperties p, string _) => p.extendedPictographic = true, "Extended_Pictographic");
            Load("DerivedCoreProperties.txt", (ref UnicodeProperties p, string _) => p.defaultIgnorable = true, "Default_Ignorable_Code_Point");
            Load("emoji-data.txt", (ref UnicodeProperties p, string _) => p.emojiPresentation = true, "Emoji_Presentation");
            Load("emoji-data.txt", (ref UnicodeProperties p, string _) => p.emojiModifierBase = true, "Emoji_Modifier_Base");
            Load("DerivedCoreProperties.txt", (ref UnicodeProperties p, string _) => p.casing |= CasingProperty.Cased, "Cased");
            Load("DerivedCoreProperties.txt", (ref UnicodeProperties p, string _) => p.casing |= CasingProperty.CaseIgnorable, "Case_Ignorable");
            Load("PropList.txt", (ref UnicodeProperties p, string _) => p.casing |= CasingProperty.SoftDotted, "Soft_Dotted");
            LoadCharacters();
        }

        private byte[] Compile()
        {
            var header = new UnicodeDataHeader { magic = UnicodeDataHeader.Magic, unicodeVersion = ReadVersion("DerivedBidiClass.txt") };
            var pages = BuildPages(out var cells, out var records);
            var brackets = ReadBrackets();
            var caseMappings = Enumerable.Range(0, ScalarCount)
                .Where(cp => uppercase[cp] != cp || lowercase[cp] != cp || titlecase[cp] != cp).ToList();
            var scriptExtensions = ReadScriptExtensions(out var scriptPool);
            var greekLetters = BuildGreekLetters();
            var specialCasing = ReadSpecialCasing(out var casingPool);
            header.cellCount = cells.Count;
            header.recordCount = records.Count;
            header.bracketCount = brackets.Count;
            header.caseMappingCount = caseMappings.Count;
            header.scriptExtensionCount = scriptExtensions.Count;
            header.greekLetterCount = greekLetters.Count;
            header.specialCasingCount = specialCasing.Count;
            header.specialCasingPoolCount = casingPool.Count;
            header.scriptExtensionPoolCount = scriptPool.Count;

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(new byte[sizeof(UnicodeDataHeader)]);
            foreach (var page in pages) writer.Write(page);
            foreach (var cell in cells) writer.Write(cell);
            foreach (var record in records) writer.Write(new ReadOnlySpan<byte>(&record, sizeof(UnicodeProperties)));
            foreach (var b in brackets) Write(writer, b.codePoint, b.pairedCodePoint, (int)b.bracketType);
            foreach (var cp in caseMappings) Write(writer, cp, uppercase[cp], lowercase[cp], titlecase[cp]);
            foreach (var s in scriptExtensions) Write(writer, s.startCodePoint, s.endCodePoint, s.scriptOffset, s.scriptCount);
            foreach (var g in greekLetters) Write(writer, g.codePoint, g.upper, (int)g.flags);
            foreach (var s in specialCasing)
                Write(writer, s.codePoint, s.poolOffset,
                    (int)s.context | (int)s.negatedContext << 8 | (int)s.tailoring << 16 | s.lowerCount << 24,
                    s.titleCount | s.upperCount << 8);
            Write(writer, casingPool.ToArray());
            writer.Write(scriptPool.ToArray());

            var file = stream.ToArray();
            fixed (byte* bytes = file)
            {
                *(UnicodeDataHeader*)bytes = header;
                ((UnicodeDataHeader*)bytes)->checksum = UnicodeDataHeader.Checksum(bytes, file.Length);
            }

            return file;
        }

        /// <summary>Writes one record as little-endian words: bytes that share a word are packed into it, padding is zero.</summary>
        private static void Write(BinaryWriter writer, params int[] words)
        {
            foreach (var word in words) writer.Write(word);
        }

        /// <summary>Builds the page entries, cells and records of <see cref="UnicodeTables"/>; equal pages and equal records are stored once, in the order they first occur.</summary>
        private ushort[] BuildPages(out List<ushort> cells, out List<UnicodeProperties> records)
        {
            cells = new List<ushort>();
            records = new List<UnicodeProperties>();
            var pages = new ushort[UnicodeTables.PageEntryCount];
            var knownPages = new Dictionary<string, ushort>(StringComparer.Ordinal);
            var knownRecords = new Dictionary<(ulong, ulong), char>();
            var page = new char[1 << UnicodeTables.PageShift];
            for (var i = 0; i <= UnicodeTables.PageCount; i++)
            {
                for (var cell = 0; cell < page.Length; cell++)
                {
                    var record = properties[Math.Min(i * page.Length + cell, ScalarCount)];
                    var words = (ulong*)&record;
                    if (!knownRecords.TryGetValue((words[0], words[1]), out page[cell]))
                    {
                        page[cell] = checked((char)records.Count);
                        knownRecords.Add((words[0], words[1]), page[cell]);
                        records.Add(record);
                    }
                }

                var key = new string(page);
                if (!knownPages.TryGetValue(key, out pages[i]))
                {
                    pages[i] = checked((ushort)knownPages.Count);
                    knownPages.Add(key, pages[i]);
                    cells.AddRange(page.Select(cell => (ushort)cell));
                }
            }

            return pages;
        }

        /// <summary>
        /// Reads the last field of every line into the properties of the codepoints the line names; <paramref name="name"/>
        /// keeps the lines whose second field it is.
        /// </summary>
        private void Load(string file, PropertyReader read, string name = null)
        {
            foreach (var fields in ReadLines(file))
            {
                if (name != null && fields[1] != name) continue;
                var (first, last) = ParseRange(fields[0]);
                for (var cp = first; cp <= last; cp++) read(ref properties[cp], fields[^1]);
            }
        }

        /// <summary>Reads combining classes, canonical decompositions and simple case mappings from UnicodeData.txt.</summary>
        private void LoadCharacters()
        {
            foreach (var fields in ReadLines("UnicodeData.txt"))
            {
                var codePoint = ParseHex(fields[0]);
                if (fields[3] != "0")
                    properties[codePoint].casing |= fields[3] == "230" ? CasingProperty.CombiningAbove : CasingProperty.CombiningOther;
                if (fields[5].Length > 0 && fields[5][0] != '<') canonicalDecompositions[codePoint] = ParseCodePoints(fields[5]);
                if (fields[12].Length > 0) uppercase[codePoint] = ParseHex(fields[12]);
                if (fields[13].Length > 0) lowercase[codePoint] = ParseHex(fields[13]);
                if (fields[14].Length > 0) titlecase[codePoint] = ParseHex(fields[14]);
            }
        }

        private List<BracketEntry> ReadBrackets()
            => ReadLines("BidiBrackets.txt").Select(fields => new BracketEntry(ParseHex(fields[0]), ParseHex(fields[1]), fields[2] switch
            {
                "o" => BidiPairedBracketType.Open,
                "c" => BidiPairedBracketType.Close,
                _ => throw new InvalidDataException($"Unknown Bidi_Paired_Bracket_Type '{fields[2]}'.")
            })).OrderBy(b => b.codePoint).ToList();

        /// <summary>Reads ScriptExtensions.txt; the pool ends on a whole word, as the file has to.</summary>
        private List<ScriptExtensionRecord> ReadScriptExtensions(out List<byte> pool)
        {
            pool = new List<byte>();
            var result = new List<ScriptExtensionRecord>();
            foreach (var fields in ReadLines("ScriptExtensions.txt"))
            {
                var (first, last) = ParseRange(fields[0]);
                var codes = SplitWords(fields[1]);
                result.Add(new ScriptExtensionRecord(first, last, pool.Count, codes.Length));
                pool.AddRange(codes.Select(ParseScriptCode));
            }

            while (pool.Count % sizeof(uint) != 0) pool.Add((byte)UnicodeScript.Unknown);
            return result.OrderBy(r => r.startCodePoint).ToList();
        }

        /// <summary>
        /// Reads SpecialCasing.txt, several records per codepoint where conditions differ. Turkish and Azeri share one
        /// tailoring, so their identical rules collapse into one record.
        /// </summary>
        /// <exception cref="InvalidDataException">A condition names a language or context this format does not encode.</exception>
        private List<SpecialCasingEntry> ReadSpecialCasing(out List<int> pool)
        {
            pool = new List<int>();
            var result = new List<SpecialCasingEntry>();
            var rules = new HashSet<string>();
            foreach (var fields in ReadLines("SpecialCasing.txt"))
            {
                var context = CasingContext.None;
                var negated = CasingContext.None;
                var tailoring = CaseTailoring.None;
                foreach (var token in SplitWords(fields[4]))
                {
                    var isNegated = token.StartsWith("Not_", StringComparison.Ordinal);
                    if (Enum.TryParse((isNegated ? token.Substring(4) : token).Replace("_", ""), out CasingContext flag))
                    {
                        if (isNegated) negated |= flag;
                        else context |= flag;
                        continue;
                    }

                    tailoring = token switch
                    {
                        "lt" => CaseTailoring.Lithuanian,
                        "tr" or "az" => CaseTailoring.Turkic,
                        _ => throw new InvalidDataException($"SpecialCasing.txt names an unknown condition '{token}'.")
                    };
                }

                if (!rules.Add($"{string.Join(";", fields, 0, 4)};{context};{negated};{tailoring}")) continue;
                int[] lower = ParseCodePoints(fields[1]), title = ParseCodePoints(fields[2]), upper = ParseCodePoints(fields[3]);
                result.Add(new SpecialCasingEntry(ParseHex(fields[0]), pool.Count, context, negated, tailoring,
                    (byte)lower.Length, (byte)title.Length, (byte)upper.Length));
                pool.AddRange(lower.Concat(title).Concat(upper));
            }

            return result.OrderBy(r => r.codePoint).ToList();
        }

        /// <summary>
        /// The Greek letters the Greek uppercasing reads: every letter of the Greek and Coptic, Greek Extended and Ohm
        /// codepoints with its fully decomposed base letter uppercased and the diacritics its decomposition carries.
        /// </summary>
        private List<GreekLetterEntry> BuildGreekLetters()
        {
            var result = new List<GreekLetterEntry>();
            foreach (var cp in Enumerable.Range(0x0370, 0x90).Concat(Enumerable.Range(0x1F00, 0x100)).Append(0x2126))
            {
                if (properties[cp].script != UnicodeScript.Greek) continue;
                if (properties[cp].generalCategory is not (GeneralCategory.Lu or GeneralCategory.Ll or GeneralCategory.Lt)) continue;

                var decomposed = new List<int>();
                Decompose(cp, decomposed);
                var upper = uppercase[decomposed[0]];
                var flags = upper is 0x0391 or 0x0395 or 0x0397 or 0x0399 or 0x039F or 0x03A5 or 0x03A9
                    ? GreekLetterFlags.Vowel
                    : GreekLetterFlags.None;
                for (var i = 1; i < decomposed.Count; i++)
                    flags |= GreekLetterEntry.DiacriticFlags(decomposed[i]) & ~GreekLetterFlags.Diacritic;
                result.Add(new GreekLetterEntry(cp, upper, flags));
            }

            return result;
        }

        private void Decompose(int codePoint, List<int> output)
        {
            if (!canonicalDecompositions.TryGetValue(codePoint, out var parts))
            {
                output.Add(codePoint);
                return;
            }

            foreach (var part in parts) Decompose(part, output);
        }

        /// <summary>The trimmed fields of every data line of a UCD file; comments and blank lines are skipped.</summary>
        private IEnumerable<string[]> ReadLines(string file)
            => File.ReadLines(Path.Combine(folder, file))
                .Select(line => line.Split('#')[0])
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => Array.ConvertAll(line.Split(';'), field => field.Trim()));

        /// <summary>The Unicode version a UCD file names in its first line (<c># LineBreak-17.0.0.txt</c>), packed as <see cref="UnicodeDataHeader.unicodeVersion"/>.</summary>
        /// <exception cref="InvalidDataException">The first line names no version.</exception>
        private uint ReadVersion(string file)
        {
            var match = Regex.Match(File.ReadLines(Path.Combine(folder, file)).First(), @"-(\d+)\.(\d+)\.(\d+)\.txt");
            if (!match.Success) throw new InvalidDataException($"{file} names no Unicode version in its first line.");
            return uint.Parse(match.Groups[1].Value) << 16 | uint.Parse(match.Groups[2].Value) << 8 | uint.Parse(match.Groups[3].Value);
        }

        private static string[] SplitWords(string field) => field.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        private static int[] ParseCodePoints(string field) => Array.ConvertAll(SplitWords(field), ParseHex);

        private static int ParseHex(string value) => int.Parse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        private static (int first, int last) ParseRange(string field)
        {
            var ends = field.Split(new[] { ".." }, StringSplitOptions.None);
            return (ParseHex(ends[0]), ParseHex(ends[^1]));
        }

        /// <summary>Parses a property value whose UCD name, case aside, is a member of <typeparamref name="T"/>.</summary>
        /// <exception cref="InvalidDataException">No member has that name: the UCD names a value the enum lacks.</exception>
        private static T ParseName<T>(string value) where T : struct, Enum
            => Enum.TryParse(value, true, out T result)
                ? result
                : throw new InvalidDataException($"Unknown {typeof(T).Name} value '{value}'.");

        private static int ParseAlias(string[] aliases, string value)
        {
            var index = Array.IndexOf(aliases, value);
            return index >= 0 ? index : throw new InvalidDataException($"Unknown property value alias '{value}'.");
        }

        /// <summary>Resolves an ISO 15924 code to the script whose <see cref="HB.Script.Of"/> tag it is; Unknown and Inherited are skipped because they shape under Common's tag.</summary>
        /// <exception cref="InvalidDataException">No script has that code.</exception>
        private static byte ParseScriptCode(string code)
        {
            var tag = (uint)code[0] << 24 | (uint)code[1] << 16 | (uint)code[2] << 8 | code[3];
            foreach (UnicodeScript script in Enum.GetValues(typeof(UnicodeScript)))
                if (script != UnicodeScript.Unknown && script != UnicodeScript.Inherited && HB.Script.Of(script) == tag)
                    return (byte)script;
            throw new InvalidDataException($"Unknown Script_Extensions value '{code}'.");
        }
    }
}
#endif
