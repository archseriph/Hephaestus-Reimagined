// Writes Hephaestus_GearReport.csv: every playable armor and weapon and whether Hephaestus gated it, tracks it for
// study only, or skipped it (with the reason). Changes nothing in the patch.

using System.Text;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Synthesis;
using Mutagen.Bethesda.FormKeys.SkyrimSE;

namespace Hephaestus_reimagined
{
    public static class SkippedGearReport
    {
        public static void Write(
            IPatcherState<ISkyrimMod, ISkyrimModGetter> state,
            IReadOnlyDictionary<FormKey, List<FormKey>> itemCOBJs,
            IReadOnlyDictionary<FormKey, List<IConstructibleObjectGetter>> temperCOBJs,
            Func<IItemGetter, bool> isBlacklisted,
            Func<IItemGetter, bool> isTypeEnabled,
            ISet<FormKey> benchKeywords)
        {
            // every crafted item -> does it have a recipe at a listed bench, or only at other benches
            var craftedAtListedBench = new HashSet<FormKey>();
            var craftedElsewhere = new HashSet<FormKey>();
            foreach (var cobj in state.LoadOrder.PriorityOrder.ConstructibleObject().WinningOverrides())
            {
                var made = cobj.CreatedObject.FormKey;
                if (made.IsNull) continue;
                var bench = cobj.WorkbenchKeyword.FormKey;
                if (bench == Skyrim.Keyword.CraftingSmithingArmorTable.FormKey
                    || bench == Skyrim.Keyword.CraftingSmithingSharpeningWheel.FormKey) continue; // tempering, same test as Program.cs
                if (benchKeywords.Contains(cobj.WorkbenchKeyword.FormKey)) craftedAtListedBench.Add(made);
                else craftedElsewhere.Add(made);
            }

            var gear = state.LoadOrder.PriorityOrder.Armor().WinningOverrides()
                    .Where(a => a.TemplateArmor.IsNull && !a.MajorFlags.HasFlag(Armor.MajorFlag.NonPlayable))
                    .Cast<IItemGetter>()
                .Concat(state.LoadOrder.PriorityOrder.Weapon().WinningOverrides()
                    .Where(w => w.Template.IsNull && (w.Data == null || !w.Data.Flags.HasFlag(WeaponData.Flag.NonPlayable)))
                    .Cast<IItemGetter>());

            var csv = new StringBuilder("Plugin,FormID,EditorID,Name,Status,Reason\n");
            int gated = 0, studyOnly = 0, skipped = 0;
            foreach (var item in gear)
            {
                var key = item.FormKey;
                string status, reason;
                if (itemCOBJs.TryGetValue(key, out var recipes))
                {
                    if (recipes.Count > 0) { status = "Gated"; reason = $"{recipes.Count} crafting recipe(s) gated"; gated++; }
                    else
                    {
                        status = "StudyOnly"; studyOnly++;
                        reason = craftedElsewhere.Contains(key)
                            ? "Crafting recipe only at a bench not in BenchSettings: tracked for study, still craftable there without a schematic"
                            : "Tempering recipe but no crafting recipe: tracked for study, cannot be crafted";
                    }
                }
                else
                {
                    skipped++;
                    status = "Skipped";
                    if (isBlacklisted(item)) reason = "Blacklisted (item or plugin)";
                    else if (!isTypeEnabled(item)) reason = "Item type turned off, or a wig";
                    else if (!craftedAtListedBench.Contains(key) && !temperCOBJs.ContainsKey(key))
                        reason = craftedElsewhere.Contains(key)
                            ? "Crafting recipe only at a bench not in BenchSettings, and no tempering recipe"
                            : "No crafting recipe and no tempering recipe";
                    else if (craftedAtListedBench.Contains(key) && !temperCOBJs.ContainsKey(key))
                        reason = "Crafting recipe but no tempering recipe";
                    else reason = "Other filter (gate setting off, OnlyPlugins, faction rules)";
                }

                csv.Append(Field(key.ModKey.FileName)).Append(',')
                   .Append(key.ID.ToString("X6")).Append(',')
                   .Append(Field(item.EditorID)).Append(',')
                   .Append(Field((item as INamedGetter)?.Name)).Append(',')
                   .Append(status).Append(',')
                   .Append(Field(reason)).Append('\n');
            }

            // the patcher's working folder; change if Synthesis puts it somewhere awkward
            var path = Path.Combine(Environment.CurrentDirectory, "Hephaestus_GearReport.csv");
            File.WriteAllText(path, csv.ToString());
            Console.WriteLine($"Gear report: {gated} gated, {studyOnly} study only, {skipped} skipped. Written to {path}");
        }

        private static string Field(string? value)
        {
            value ??= string.Empty;
            return value.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }
    }
}
