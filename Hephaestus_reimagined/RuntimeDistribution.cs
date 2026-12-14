using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace Hephaestus_reimagined
{
    // Gear that SkyPatcher and SPID hand out while the game runs never shows up in a plugin's leveled lists.
    // The records themselves are still in plugins, so their config files say which items reach the world and,
    // for SkyPatcher, which leveled lists they are added to.
    public class RuntimeDistribution
    {
        // leveled list -> items SkyPatcher adds to it
        public Dictionary<FormKey, HashSet<FormKey>> ListAdditions { get; } = new();

        // every item either tool hands out, leveled lists and outfits expanded
        public HashSet<FormKey> Obtainable { get; } = new();

        public int FilesRead { get; private set; }
        public int Unresolved { get; private set; }

        private readonly ILinkCache<ISkyrimMod, ISkyrimModGetter> _cache;
        private Dictionary<string, List<FormKey>>? _listsByEditorId;
        private readonly IEnumerable<ILeveledItemGetter> _allLists;

        public RuntimeDistribution(
            ILinkCache<ISkyrimMod, ISkyrimModGetter> cache,
            IEnumerable<ILeveledItemGetter> allLists)
        {
            _cache = cache;
            _allLists = allLists;
        }

        public void Read(string dataFolder)
        {
            var skyPatcher = Path.Combine(dataFolder, "SKSE", "Plugins", "SkyPatcher", "leveledList");
            if (Directory.Exists(skyPatcher))
                foreach (var file in Directory.EnumerateFiles(skyPatcher, "*.ini", SearchOption.AllDirectories))
                    ReadFile(file, ReadSkyPatcherLine);

            if (Directory.Exists(dataFolder))
                foreach (var file in Directory.EnumerateFiles(dataFolder, "*_DISTR.ini", SearchOption.TopDirectoryOnly))
                    ReadFile(file, ReadSpidLine);
        }

        private void ReadFile(string path, Action<string> readLine)
        {
            string[] lines;
            try
            {
                lines = File.ReadAllLines(path);
            }
            catch (IOException e)
            {
                Console.WriteLine($"  Could not read {path}: {e.Message}");
                return;
            }
            FilesRead++;
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[')
                    continue;
                readLine(line);
            }
        }

        // filterByLLs=Skyrim.esm|9AF0A:addToLLs=Mod.esp|D72~level~count~chanceNone, ...
        private void ReadSkyPatcherLine(string line)
        {
            // the same folder also edits lists of NPCs, which hold no gear
            if (line.StartsWith("filterByLLNPCs", StringComparison.OrdinalIgnoreCase)) return;

            var targets = new HashSet<FormKey>();
            var additions = new List<FormKey>();
            foreach (var segment in line.Split(':'))
            {
                var split = segment.IndexOf('=');
                if (split < 0) continue;
                var key = segment[..split].Trim();
                var values = segment[(split + 1)..].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

                if (key.Equals("filterByLLs", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var value in values)
                        if (TryList(value, out var list))
                            targets.Add(list);
                }
                else if (key.StartsWith("filterByEditorIdContains", StringComparison.OrdinalIgnoreCase))
                {
                    bool any = key.EndsWith("Or", StringComparison.OrdinalIgnoreCase);
                    foreach (var (editorId, formKeys) in ListsByEditorId())
                        if (any
                                ? values.Any(v => editorId.Contains(v, StringComparison.OrdinalIgnoreCase))
                                : values.All(v => editorId.Contains(v, StringComparison.OrdinalIgnoreCase)))
                            targets.UnionWith(formKeys);
                }
                else if (key.Equals("addToLLs", StringComparison.OrdinalIgnoreCase)
                    || key.Equals("addOnceToLLs", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var value in values)
                    {
                        var reference = value.Split('~')[0].Trim();
                        if (TryItem(reference, '|', pluginFirst: true, out var item))
                            additions.Add(item);
                        else
                            Unresolved++;
                    }
                }
            }

            foreach (var item in additions)
            {
                Expand(item, new HashSet<FormKey>());
                foreach (var target in targets)
                {
                    if (!ListAdditions.TryGetValue(target, out var set))
                        ListAdditions[target] = set = new HashSet<FormKey>();
                    set.Add(item);
                }
            }
        }

        // Item = 0x38C9~Mod.esp|strings|forms|levels|traits|count|chance   (also DeathItem and Outfit)
        private void ReadSpidLine(string line)
        {
            var split = line.IndexOf('=');
            if (split < 0) return;
            var key = line[..split].Trim();
            bool outfit = key.Equals("Outfit", StringComparison.OrdinalIgnoreCase);
            if (!outfit
                && !key.Equals("Item", StringComparison.OrdinalIgnoreCase)
                && !key.Equals("DeathItem", StringComparison.OrdinalIgnoreCase))
                return;

            var value = line[(split + 1)..];
            var comment = value.IndexOf(';');
            if (comment >= 0) value = value[..comment];
            var fields = value.Split('|');
            if (fields.Length > 6 && fields[6].Trim() == "0") return;

            var reference = fields[0].Trim();
            var separator = reference.Contains('~') ? '~' : '-';
            if (outfit)
            {
                if (TryOutfit(reference, separator, out var record) && record.Items != null)
                    foreach (var entry in record.Items)
                        Expand(entry.FormKey, new HashSet<FormKey>());
                else
                    Unresolved++;
            }
            else if (TryItem(reference, separator, pluginFirst: false, out var item))
                Expand(item, new HashSet<FormKey>());
            else
                Unresolved++;
        }

        private void Expand(FormKey key, HashSet<FormKey> seen)
        {
            if (!seen.Add(key)) return;
            if (_cache.TryResolve<ILeveledItemGetter>(key, out var list))
            {
                foreach (var entry in list.Entries ?? Enumerable.Empty<ILeveledItemEntryGetter>())
                {
                    var child = entry.Data?.Reference.FormKey ?? FormKey.Null;
                    if (!child.IsNull) Expand(child, seen);
                }
            }
            else
                Obtainable.Add(key);
        }

        private bool TryItem(string reference, char separator, bool pluginFirst, out FormKey key)
        {
            if (TryFormKey(reference, separator, pluginFirst, out key))
                return _cache.TryResolve<IItemGetter>(key, out _);
            if (reference.Length > 0 && _cache.TryResolve<IItemGetter>(reference, out var record))
            {
                key = record.FormKey;
                return true;
            }
            return false;
        }

        private bool TryOutfit(string reference, char separator, out IOutfitGetter outfit)
        {
            if (TryFormKey(reference, separator, false, out var key))
                return _cache.TryResolve(key, out outfit!);
            return _cache.TryResolve(reference, out outfit!);
        }

        private bool TryList(string reference, out FormKey key)
        {
            if (TryFormKey(reference, '|', true, out key))
                return _cache.TryResolve<ILeveledItemGetter>(key, out _);
            if (_cache.TryResolve<ILeveledItemGetter>(reference, out var list))
            {
                key = list.FormKey;
                return true;
            }
            return false;
        }

        // SkyPatcher writes "Plugin.esp|1A2B", SPID writes "0x1A2B~Plugin.esp" (or "0x1A2B" for Skyrim.esm).
        private static bool TryFormKey(string reference, char separator, bool pluginFirst, out FormKey key)
        {
            key = FormKey.Null;
            string plugin, id;
            var split = reference.IndexOf(separator);
            if (split >= 0)
            {
                var left = reference[..split].Trim();
                var right = reference[(split + 1)..].Trim();
                (plugin, id) = pluginFirst ? (left, right) : (right, left);
            }
            else if (!pluginFirst && reference.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                (plugin, id) = ("Skyrim.esm", reference);
            else
                return false;

            if (id.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) id = id[2..];
            if (!uint.TryParse(id, System.Globalization.NumberStyles.HexNumber, null, out var value)) return false;
            if (!ModKey.TryFromNameAndExtension(plugin, out var modKey)) return false;
            // drop a load order prefix: FExxx for light plugins, one byte for the rest
            value = (value >> 24) == 0xFE ? value & 0xFFF : value & 0xFFFFFF;
            key = new FormKey(modKey, value);
            return true;
        }

        private Dictionary<string, List<FormKey>> ListsByEditorId()
        {
            if (_listsByEditorId != null) return _listsByEditorId;
            _listsByEditorId = new Dictionary<string, List<FormKey>>(StringComparer.OrdinalIgnoreCase);
            foreach (var list in _allLists)
            {
                if (list.EditorID == null) continue;
                if (!_listsByEditorId.TryGetValue(list.EditorID, out var keys))
                    _listsByEditorId[list.EditorID] = keys = new List<FormKey>();
                keys.Add(list.FormKey);
            }
            return _listsByEditorId;
        }
    }
}
