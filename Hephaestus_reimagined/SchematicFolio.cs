// Schematics folio: a drawing for every learned schematic.
//   Picks a drawing per schematic at patch time, first match wins:
//     1. Textures\HEP\Schematics\Items\<Plugin.esp>\<ItemEditorID>.png
//     2. Textures\HEP\Schematics\Sets\<MaterialKeywordEditorID>\<Type>.png
//     3. Textures\HEP\Schematics\Generic\<Type>.png
//     4. Textures\HEP\Schematics\Generic\Default.png
//   .dds is accepted in place of .png at every step; loose files and BSAs are both checked.
//   Each schematic gets a plate book, and HEP_MCM puts the plate in the folio (a container opened with a lesser
//   power) when its recipe is learned. A folio, because a book's text can't change while the game runs.

using Mutagen.Bethesda;
using Mutagen.Bethesda.Archives;
using Mutagen.Bethesda.FormKeys.SkyrimSE;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
using Mutagen.Bethesda.Synthesis;
using Mutagen.Bethesda.Synthesis.Settings;

namespace Hephaestus_reimagined
{
    public class FolioSettings
    {
        [SynthesisSettingName("Schematics folio")]
        [SynthesisDescription("Collect a drawing of every learned schematic in a folio the player can open with a power.")]
        public bool Enabled { get; set; } = false;

        [SynthesisSettingName("Magelight portfolio page")]
        [SynthesisDescription("With the folio on: if Magelight UI is installed, the folio power opens a portfolio of every learned drawing. Without Magelight it opens the book folio.")]
        public bool MagelightPage { get; set; } = true;

        [SynthesisSettingName("Use installed community drawings")]
        [SynthesisDescription("Use drawings from Textures\\HEP\\Schematics\\Items and \\Sets when they are installed. Off uses only the generic set.")]
        public bool CommunityDrawings { get; set; } = true;

        [SynthesisSettingName("Write drawing report")]
        [SynthesisDescription("Write Hephaestus_Drawings.csv listing which drawing each schematic got, so pack makers can see the file names.")]
        public bool WriteReport { get; set; } = true;
    }

    public static class SchematicFolio
    {
        const string Root = @"HEP\Schematics";

        public sealed record Result(FormList Plates, Container FolioBase, Spell Power)
        {
            public IEnumerable<(string, FormKey)> McmProperties()
            {
                yield return ("HEP_SchematicPlates", Plates.FormKey);
                yield return ("HEP_SchematicFolioBase", FolioBase.FormKey);
                yield return ("HEP_FolioSpell", Power.FormKey);
            }
        }

        // keyword editor ID -> drawing name; first match wins, so the more specific ones come first
        static readonly (string Keyword, string Type)[] TypeKeywords =
        {
            ("ArmorShield", "Shield"), ("ArmorHelmet", "Helmet"), ("ArmorCuirass", "Cuirass"),
            ("ArmorGauntlets", "Gauntlets"), ("ArmorBoots", "Boots"),
            ("ClothingRing", "Ring"), ("ClothingNecklace", "Necklace"), ("ClothingCirclet", "Circlet"),
            ("WeapTypeDagger", "Dagger"), ("WeapTypeSword", "Sword"), ("WeapTypeWarAxe", "WarAxe"),
            ("WeapTypeMace", "Mace"), ("WeapTypeGreatsword", "Greatsword"), ("WeapTypeBattleaxe", "Battleaxe"),
            ("WeapTypeWarhammer", "Warhammer"), ("WeapTypeBow", "Bow"), ("WeapTypeStaff", "Staff"),
        };

        public static Result? Build(
            IPatcherState<ISkyrimMod, ISkyrimModGetter> state,
            FolioSettings settings,
            FormList schematicItems,
            FormList schematicBooks,
            IBookGetter? bookTemplate)
        {
            if (!settings.Enabled) return null;

            var files = new TextureIndex(state);
            var plates = state.PatchMod.FormLists.AddNew("HEP_SchematicPlates");
            var report = new List<string> { "Item,Plugin,EditorID,Type,Drawing,Source" };

            // One plate per registry entry, in the same order, so index i means the same recipe in every list.
            for (int i = 0; i < schematicItems.Items.Count && i < schematicBooks.Items.Count; i++)
            {
                var itemKey = schematicItems.Items[i].FormKey;
                state.LinkCache.TryResolve<IItemGetter>(itemKey, out var item);
                string name = (item as INamedGetter)?.Name ?? item?.EditorID ?? itemKey.ToString();
                string type = TypeOf(state, item);
                var (drawing, source) = PickDrawing(state, files, settings, item, itemKey, type);

                // named after the item's plugin and FormID, so two mods using one editor ID never share a plate
                var plate = state.PatchMod.Books.AddNew(Program.IdFor("HEP_Plate", itemKey));
                plate.Name = $"Plate: {name}";
                plate.BookText = new TranslatedString(Language.English,
                    $"<p align='center'><font size='30'>{name}</font></p>\n\n<p align='center'>Schematic learned.</p>" +
                    $"[pagebreak]<img src='img://Textures/{drawing.Replace('\\', '/')}' width='297' height='475'>");
                plate.Weight = 0;
                plate.Value = 0;
                if (bookTemplate != null)
                {
                    plate.Model = bookTemplate.Model?.DeepCopy();
                    plate.InventoryArt.SetTo(bookTemplate.InventoryArt);
                    plate.PickUpSound.SetTo(bookTemplate.PickUpSound);
                    plate.PutDownSound.SetTo(bookTemplate.PutDownSound);
                }
                plates.Items.Add(new FormLink<ISkyrimMajorRecordGetter>(plate.FormKey));
                report.Add($"\"{name.Replace("\"", "'")}\",{itemKey.ModKey.FileName},{item?.EditorID},{type},{drawing},{source}");
            }

            var folio = state.PatchMod.Containers.AddNew("HEP_SchematicFolio");
            folio.Name = "Schematics Folio";
            folio.ObjectBounds = new ObjectBounds()
            {
                First = new Noggog.P3Int16(-12, -12, 0),
                Second = new Noggog.P3Int16(12, 12, 20),
            };
            folio.Model = new Model() { File = @"Clutter\Containers\Satchel.nif" }; // never seen, it sits under the player
            // no Respawns flag: the folio must never reset its contents

            var effect = state.PatchMod.MagicEffects.AddNew("HEP_FolioEffect");
            effect.Name = "Schematics Folio";
            effect.Flags = MagicEffect.Flag.NoArea | MagicEffect.Flag.NoDuration | MagicEffect.Flag.NoMagnitude;
            effect.Archetype = new MagicEffectArchetype(MagicEffectArchetype.TypeEnum.Script);
            effect.CastType = CastType.FireAndForget;
            effect.TargetType = TargetType.Self;
            effect.Description = "Open your folio of learned schematics.";
            var effectAdapter = new VirtualMachineAdapter();
            effectAdapter.Scripts.Add(new ScriptEntry() { Name = "HEP_FolioPower" }); // finds HEP_MCM itself, no properties
            effect.VirtualMachineAdapter = effectAdapter;

            var power = state.PatchMod.Spells.AddNew("HEP_FolioSpell");
            power.Name = "Schematics Folio";
            power.Description = "Open your folio of learned schematics.";
            power.Type = SpellType.LesserPower;
            power.CastType = CastType.FireAndForget;
            power.TargetType = TargetType.Self;
            power.EquipmentType.SetTo(Skyrim.EquipType.Voice);
            var powerEffect = new Effect() { Data = new EffectData() };
            powerEffect.BaseEffect.SetTo(effect);
            power.Effects.Add(powerEffect);

            if (settings.WriteReport)
            {
                var path = Path.Combine(Environment.CurrentDirectory, "Hephaestus_Drawings.csv");
                File.WriteAllLines(path, report);
                Console.WriteLine($"Schematics folio: drawing report written to {path}");
            }
            Console.WriteLine($"Schematics folio: {plates.Items.Count} plates, {files.CommunityHits} with community drawings.");
            return new Result(plates, folio, power);
        }

        internal static string TypeOf(IPatcherState<ISkyrimMod, ISkyrimModGetter> state, IItemGetter? item)
        {
            if (item is IIngestibleGetter) return "Food";
            if (item is IAmmunitionGetter) return "Arrow";
            if (item is IMiscItemGetter) return "House"; // house plans
            // before the keywords: crossbows usually carry WeapTypeBow too
            if (item is IWeaponGetter w && w.Data?.AnimationType == WeaponAnimationType.Crossbow) return "Crossbow";
            var keywords = KeywordIds(state, item);
            // modular pieces on the extra slots often carry a body-part keyword for their armor rating; ignore it there
            if (item is IArmorGetter armor)
            {
                var slots = (uint)(armor.BodyTemplate?.FirstPersonFlags ?? 0);
                if (slots != 0 && (slots & GearType.MainSlots) == 0 && !keywords.Contains("ClothingRing")
                    && !keywords.Contains("ClothingNecklace") && !keywords.Contains("ArmorShield"))
                    return GearType.ForExtraPiece(armor.Name?.String ?? armor.EditorID ?? "", slots);
            }
            foreach (var (kw, type) in TypeKeywords)
                if (keywords.Contains(kw)) return type;
            if (item is IArmorGetter piece) return GearType.ForMainPiece((uint)(piece.BodyTemplate?.FirstPersonFlags ?? 0));
            return item is IWeaponGetter ? "Weapon" : "Unclassified";
        }

        internal static HashSet<string> KeywordIds(IPatcherState<ISkyrimMod, ISkyrimModGetter> state, IItemGetter? item)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (item is IKeywordedGetter<IKeywordGetter> k && k.Keywords != null)
                foreach (var link in k.Keywords)
                    if (link.TryResolve(state.LinkCache, out var kw) && kw.EditorID != null)
                        ids.Add(kw.EditorID);
            return ids;
        }

        static (string, string) PickDrawing(IPatcherState<ISkyrimMod, ISkyrimModGetter> state, TextureIndex files,
            FolioSettings settings, IItemGetter? item, FormKey itemKey, string type)
        {
            if (settings.CommunityDrawings && item?.EditorID != null)
            {
                var own = files.Find($@"{Root}\Items\{itemKey.ModKey.FileName}\{item.EditorID}");
                if (own != null) { files.CommunityHits++; return (own, "Item"); }
                foreach (var kw in KeywordIds(state, item).Where(id => id.Contains("Material", StringComparison.OrdinalIgnoreCase)))
                {
                    var set = files.Find($@"{Root}\Sets\{kw}\{type}");
                    if (set != null) { files.CommunityHits++; return (set, "Set"); }
                }
            }
            return (files.Find($@"{Root}\Generic\{type}") ?? $@"{Root}\Generic\Default.png", "Generic");
        }

        // Texture paths (relative to Textures, lower case) found as loose files or inside the load order's BSAs.
        sealed class TextureIndex
        {
            readonly HashSet<string> _inArchives = new(StringComparer.OrdinalIgnoreCase);
            readonly string _textures;
            public int CommunityHits;

            public TextureIndex(IPatcherState<ISkyrimMod, ISkyrimModGetter> state)
            {
                _textures = Path.Combine(state.DataFolderPath, "Textures");
                try
                {
                    // CHECK against your Mutagen version: archive helpers live in Mutagen.Bethesda.Archives.
                    foreach (var bsa in Archive.GetApplicableArchivePaths(state.GameRelease, state.DataFolderPath))
                    {
                        var reader = Archive.CreateReader(state.GameRelease, bsa);
                        foreach (var file in reader.Files)
                        {
                            var p = file.Path.Replace('/', '\\');
                            if (p.StartsWith(@"textures\hep\schematics\", StringComparison.OrdinalIgnoreCase))
                                _inArchives.Add(p.Substring(@"textures\".Length));
                        }
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine($"Schematics folio: could not read BSAs ({e.Message}); only loose drawings will be found.");
                }
            }

            // Returns the path with its extension, or null.
            public string? Find(string withoutExtension)
            {
                foreach (var ext in new[] { ".png", ".dds" })
                {
                    var rel = withoutExtension + ext;
                    if (File.Exists(Path.Combine(_textures, rel)) || _inArchives.Contains(rel)) return rel;
                }
                return null;
            }
        }
    }
}
