// Optional Magelight UI page for the schematics folio (a portfolio of every learned drawing).
//   Writes Data\Magelight\Hephaestus\views\folio\plates.js: one entry per schematic, in the same order as
//   HEP_SchematicItems, with the item's name, gear type and drawing. The page loads it with a <script> tag, because
//   Magelight pages may not fetch() their own files. Papyrus then only sends which recipes are learned.
//   Drawings must be under the page's folder (a Magelight page reads only under Data\Magelight), loose PNG or JPG:
//     1. drawings\Items\<Plugin.esp>\<ItemEditorID>.png
//     2. drawings\Sets\<MaterialKeywordEditorID>\<Type>.png
//     3. drawings\Generic\<Type>.png
//     4. drawings\Generic\Default.png

using System.Text;
using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Synthesis;

namespace Hephaestus_reimagined
{
    public static class MagelightFolio
    {
        const string PageFolder = @"Magelight\Hephaestus\views\folio";
        const string DrawingFolder = "drawings"; // relative to the page folder

        // levels: null when Smithing levels are not required, and the page then neither shows nor groups by them.
        internal static void Write(IPatcherState<ISkyrimMod, ISkyrimModGetter> state, FormList schematicItems, bool community,
            SmithingLevels? levels, FormList temperItems)
        {
            string page = Path.Combine(state.DataFolderPath, PageFolder);
            if (!File.Exists(Path.Combine(page, "index.html")))
            {
                Console.WriteLine("Magelight portfolio: Data\\Magelight\\Hephaestus is not installed, so its list was not written.");
                return;
            }

            var entries = new List<object[]>();
            int own = 0;
            foreach (var link in schematicItems.Items)
            {
                var key = link.FormKey;
                state.LinkCache.TryResolve<IItemGetter>(key, out var item);
                string name = (item as INamedGetter)?.Name ?? item?.EditorID ?? key.ToString();
                string type = SchematicFolio.TypeOf(state, item);
                var (drawing, source) = PickDrawing(state, page, item, key, type, community);
                if (source != "Generic") own++;
                // the last field identifies the item across patcher runs: the page keeps the player's own sorting by it
                entries.Add(new object[] { name, type, drawing, source, key.ModKey.FileName.String, key.ToString(), levels?.Items.GetValueOrDefault(key) ?? 0 });
            }

            var text = "// Written by the Hephaestus Reimagined patcher. Run it again after changing gear mods or drawings.\n"
                + "window.HEP_PLATES = " + JsonSerializer.Serialize(entries) + ";\n";
            if (levels != null)
            {
                // by name, because the Study tab is sent names; it also covers items that have no schematic
                var temper = new SortedDictionary<string, int>(StringComparer.Ordinal);
                foreach (var link in temperItems.Items)
                    if (state.LinkCache.TryResolve<IItemGetter>(link.FormKey, out var item) && (item as INamedGetter)?.Name is { } name)
                        temper[name] = levels.Items.GetValueOrDefault(link.FormKey);
                text += "window.HEP_TEMPER = " + JsonSerializer.Serialize(temper) + ";\n";
                text += "window.HEP_LADDER = " + JsonSerializer.Serialize(levels.Name) + ";\n";
            }
            var path = Path.Combine(page, "plates.js");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            Console.WriteLine($"Magelight portfolio: {entries.Count} schematics written to {path} ({own} with community drawings).");
        }

        static (string, string) PickDrawing(IPatcherState<ISkyrimMod, ISkyrimModGetter> state, string page,
            IItemGetter? item, FormKey key, string type, bool community)
        {
            if (community && item?.EditorID != null)
            {
                var own = Find(page, $"{DrawingFolder}/Items/{key.ModKey.FileName}/{item.EditorID}");
                if (own != null) return (own, "Item");
                foreach (var kw in SchematicFolio.KeywordIds(state, item).Where(id => id.Contains("Material", StringComparison.OrdinalIgnoreCase)))
                {
                    var set = Find(page, $"{DrawingFolder}/Sets/{kw}/{type}");
                    if (set != null) return (set, "Set");
                }
            }
            return (Find(page, $"{DrawingFolder}/Generic/{type}") ?? $"{DrawingFolder}/Generic/Default.png", "Generic");
        }

        // Loose files only. Returns the page-relative path with its extension, or null.
        static string? Find(string page, string withoutExtension)
        {
            foreach (var ext in new[] { ".png", ".jpg" })
            {
                var rel = withoutExtension + ext;
                if (File.Exists(Path.Combine(page, rel.Replace('/', Path.DirectorySeparatorChar)))) return rel;
            }
            return null;
        }
    }
}
