// The level each item asked for before Hephaestus replaced the perk requirement, worked out from this load order:
//   - Skill Tree Hold installed: the Blacksmith tree level it unlocks the perk at (its perks.json; the tree level is a
//     global, so a recipe can check it without the perk);
//   - otherwise: the Smithing skill level on the perk itself (or on the recipe), so a perk overhaul's numbers are used.
// An item with no crafting recipe (most uniques) takes the usual level of what it is tempered with. Its material
// keyword would not do: dragon priest masks are keyworded Daedric but tempered with iron, steel, glass and so on.
using System.Text.Json;
using Mutagen.Bethesda.FormKeys.SkyrimSE;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace Hephaestus_reimagined
{
    internal sealed class SmithingLevels
    {
        private readonly ILinkCache cache;
        private readonly Dictionary<FormKey, int> perkLevels = new();
        private FormKey? treeLevel;          // null = the Smithing skill itself

        // item -> level (0 = none)
        public Dictionary<FormKey, int> Items { get; } = new();
        // what the number is called, in book texts and in the portfolio
        public string Name { get; private set; } = "Smithing";

        private SmithingLevels(ILinkCache cache) => this.cache = cache;

        // Call before any recipe is patched: it reads the original conditions.
        public static SmithingLevels Read(ILinkCache cache, string dataFolder, IReadOnlyDictionary<FormKey, List<FormKey>> itemRecipes,
            IReadOnlyDictionary<FormKey, List<IConstructibleObjectGetter>> temperRecipes)
        {
            IEnumerable<FormKey> IngredientsOf(FormKey item) => temperRecipes.TryGetValue(item, out var recipes)
                ? recipes.SelectMany(r => r.Items ?? Enumerable.Empty<IContainerEntryGetter>()).Select(e => e.Item.Item.FormKey).Distinct()
                : Enumerable.Empty<FormKey>();

            var reader = new SmithingLevels(cache);
            reader.UseSkillTreeHold(dataFolder);
            var levels = reader.Items;
            var byIngredient = new Dictionary<FormKey, List<int>>();
            foreach (var (item, recipes) in itemRecipes)
            {
                if (recipes.Count == 0) continue;
                int level = reader.OfRecipes(recipes);
                levels[item] = level;
                foreach (var ingredient in IngredientsOf(item))
                {
                    if (!byIngredient.TryGetValue(ingredient, out var list)) byIngredient[ingredient] = list = new();
                    list.Add(level);
                }
            }

            var usual = byIngredient.ToDictionary(
                i => i.Key,
                i => i.Value.GroupBy(l => l).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key);

            foreach (var (item, recipes) in itemRecipes)
                if (recipes.Count == 0)
                    levels[item] = IngredientsOf(item).Select(i => usual.GetValueOrDefault(i)).DefaultIfEmpty(0).Max();
            return reader;
        }

        // the condition a recipe gets for this level
        public ConditionFloat AtLeast(int level)
        {
            ConditionData data;
            if (treeLevel is { } global)
            {
                var check = new GetGlobalValueConditionData() { RunOnType = Condition.RunOnType.Subject, RunOnTypeIndex = -1 };
                check.Global = new FormLinkOrIndex<IGlobalGetter>(check, global);
                check.Global.Link.SetTo(global);
                data = check;
            }
            else
            {
                data = new GetBaseActorValueConditionData()
                {
                    RunOnType = Condition.RunOnType.Subject,
                    RunOnTypeIndex = -1,
                    ActorValue = ActorValue.Smithing,
                };
            }
            return new ConditionFloat()
            {
                ComparisonValue = level,
                CompareOperator = CompareOperator.GreaterThanOrEqualTo,
                Data = data,
            };
        }

        // Skill Tree Hold hands out the smithing perks at levels of its own tree, which the perk records do not carry.
        private void UseSkillTreeHold(string dataFolder)
        {
            var plugin = ModKey.FromNameAndExtension("Skill Tree Hold.esp");
            var path = Path.Combine(dataFolder, "SKSE", "Plugins", "Skill Tree Hold", "perks.json");
            if (!File.Exists(path)) return;
            try
            {
                using var json = JsonDocument.Parse(File.ReadAllText(path));
                var tree = json.RootElement.GetProperty("trees").EnumerateArray()
                    .First(t => t.GetProperty("id").GetString() == "blacksmith");
                var global = new FormKey(plugin, tree.GetProperty("lv").GetUInt32());
                if (!cache.TryResolve<IGlobalGetter>(global, out _)) return;   // its plugin is not active

                var found = new Dictionary<FormKey, int>();
                foreach (var branch in tree.GetProperty("branches").EnumerateArray())
                    foreach (var perk in branch.GetProperty("perks").EnumerateArray())
                    {
                        // only the game's own perks, which recipes ask for: "Skyrim.esm|0xCB40D"
                        if (!perk.TryGetProperty("vanilla", out var vanilla) || vanilla.ValueKind != JsonValueKind.String) continue;
                        int level = perk.GetProperty("level").GetInt32();
                        foreach (var form in perk.GetProperty("forms").EnumerateArray())
                        {
                            if (form.ValueKind != JsonValueKind.String) continue;
                            var parts = form.GetString()!.Split('|');
                            found[new FormKey(ModKey.FromNameAndExtension(parts[0]), Convert.ToUInt32(parts[1], 16))] = level;
                        }
                    }
                if (found.Count == 0) return;

                foreach (var (key, level) in found) perkLevels[key] = level;
                treeLevel = global;
                Name = "Blacksmith";
                Console.WriteLine("Skill Tree Hold found: levels are those of its Blacksmith tree.");
            }
            catch (Exception e)
            {
                Console.WriteLine($"WARNING: could not read Skill Tree Hold's perks.json ({e.Message}). Using Smithing skill levels.");
            }
        }

        // the easiest of the recipes is the one that counts
        private int OfRecipes(IEnumerable<FormKey> recipes)
        {
            int? lowest = null;
            foreach (var key in recipes)
            {
                if (!cache.TryResolve<IConstructibleObjectGetter>(key, out var cobj)) continue;
                int level = OfConditions(cobj.Conditions);
                lowest = lowest is int low ? Math.Min(low, level) : level;
            }
            return lowest ?? 0;
        }

        // Every OR group has to pass, so the highest group wins; inside a group the easiest alternative does.
        private int OfConditions(IReadOnlyList<IConditionGetter> conditions)
        {
            int needed = 0;
            int? group = null;
            for (int i = 0; i < conditions.Count; i++)
            {
                int level = OfCondition(conditions[i]);
                group = group is int g ? Math.Min(g, level) : level;
                if (conditions[i].Flags.HasFlag(Condition.Flag.OR) && i < conditions.Count - 1) continue;
                needed = Math.Max(needed, group.Value);
                group = null;
            }
            return needed;
        }

        private int OfCondition(IConditionGetter condition)
        {
            if (condition is not IConditionFloatGetter value) return 0;
            if (value.Data is IHasPerkConditionDataGetter hasPerk)
            {
                bool wantsIt = value.CompareOperator switch
                {
                    CompareOperator.EqualTo or CompareOperator.GreaterThanOrEqualTo => value.ComparisonValue >= 1,
                    CompareOperator.NotEqualTo or CompareOperator.GreaterThan => value.ComparisonValue == 0,
                    _ => false,
                };
                return wantsIt ? OfPerk(hasPerk.Perk.Link.FormKey) : 0;
            }
            return treeLevel == null ? OfSkillCheck(value) : 0;
        }

        // "Smithing at least N", as used by perks and by some mods' recipes
        private static int OfSkillCheck(IConditionFloatGetter value)
        {
            bool smithing = value.Data is IGetBaseActorValueConditionDataGetter { ActorValue: ActorValue.Smithing }
                || value.Data is IGetActorValueConditionDataGetter { ActorValue: ActorValue.Smithing };
            bool atLeast = value.CompareOperator is CompareOperator.GreaterThanOrEqualTo or CompareOperator.GreaterThan;
            return smithing && atLeast ? (int)value.ComparisonValue : 0;
        }

        private int OfPerk(FormKey key)
        {
            if (perkLevels.TryGetValue(key, out var known)) return known;
            if (treeLevel != null) return 0;      // not a perk of the tree in use
            int level = 0;
            if (cache.TryResolve<IPerkGetter>(key, out var perk))
                level = perk.Conditions.OfType<IConditionFloatGetter>().Select(OfSkillCheck).DefaultIfEmpty(0).Max();
            return perkLevels[key] = level;
        }
    }
}
