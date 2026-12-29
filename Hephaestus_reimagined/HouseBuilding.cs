// Optional: Hearthfire house plans must be learned before they can be drafted.
//
// A house cannot be taken apart, so each plan is a one-read schematic sold by general goods merchants. Only the
// drafting table is gated: everything built at the carpenter's workbench follows from a drafted plan. Unlike item
// recipes, the drafting recipes keep all their own conditions (they track what is already built).
using System;
using System.Collections.Generic;
using System.Linq;
using Mutagen.Bethesda;
using Mutagen.Bethesda.FormKeys.SkyrimSE;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Synthesis;

namespace Hephaestus_reimagined
{
    internal static class HouseBuilding
    {
        // chance that a merchant's stock holds any one plan
        private const int PlanChancePercent = 25;
        private const int PlanPrice = 100;

        private static readonly FormKey DraftingTable = FormKey.Factory("00305C:HearthFires.esm"); // BYOHBuildingDrafting

        public readonly record struct Plan(FormKey Item, FormKey Book, FormKey Progress, FormKey Threshold, FormKey Perk);

        // One schematic per plan; the first recipe names it. Variants and the entryway remodel share their plan.
        private static IEnumerable<string[]> PlanRecipes()
        {
            yield return new[] { "BYOHHouseRecipe001Room1Layout" }; // small house
            yield return new[]
            {
                "BYOHHouseRecipe010Room2LayoutA", "BYOHHouseRecipe011Room2LayoutB", "BYOHHouseRecipe012Room2LayoutC",
                "BYOHHouseRecipeRoom1RemodelA", "BYOHHouseRecipeRoom1RemodelB", "BYOHHouseRecipeRoom1RemodelC",
            };
            for (int i = 0; i < 9; i++) // the three additions of each of the three wings
                yield return new[]
                {
                    $"BYOHHouseRecipe{60 + i:000}Room{3 + i}ALayoutHouse1",
                    $"BYOHHouseRecipe{70 + i:000}Room{3 + i}BLayoutHouse1",
                };
        }

        public static List<Plan> Build(IPatcherState<ISkyrimMod, ISkyrimModGetter> state, IBookGetter? bookTemplate)
        {
            var recipes = new Dictionary<string, IConstructibleObjectGetter>(StringComparer.OrdinalIgnoreCase);
            foreach (var cobj in state.LoadOrder.PriorityOrder.ConstructibleObject().WinningOverrides())
                if (cobj.WorkbenchKeyword.FormKey == DraftingTable && cobj.EditorID != null)
                    recipes.TryAdd(cobj.EditorID, cobj);

            var plans = new List<Plan>();
            int gated = 0;
            foreach (var ids in PlanRecipes())
            {
                var found = ids.Where(recipes.ContainsKey).Select(id => recipes[id]).ToList();
                if (found.Count == 0 || !found[0].CreatedObject.TryResolve(state.LinkCache, out var made)) continue;
                var key = made.FormKey;
                var name = (made as Mutagen.Bethesda.Plugins.Aspects.INamedGetter)?.Name;
                if (string.IsNullOrEmpty(name)) continue;

                var perk = state.PatchMod.Perks.AddNew(Program.IdFor("HEP_HouseUnlocked", key));
                perk.Name = $"House plan: {name}";
                perk.NumRanks = 1; // Actor.AddPerk silently refuses a perk with 0 ranks that is not Playable
                perk.Playable = true;

                var progress = Program.NewGlobal(state, Program.IdFor("HEP_HouseProgress", key), 0.0f);
                var threshold = Program.NewGlobal(state, Program.IdFor("HEP_HouseThreshold", key), 1.0f);

                var book = Program.NewSchematicBook(
                    state, Program.IdFor("HEP_HousePlan", key), name,
                    $"Schematic: {name} [needs 1]",
                    $"Building plans: {name}.\n\nReading them adds the plan to your drafting table.",
                    bookTemplate, progress.FormKey, threshold.FormKey, perk.FormKey);
                book.Value = PlanPrice;
                book.Keywords = new() { Skyrim.Keyword.VendorItemBook };

                foreach (var recipe in found)
                {
                    var modified = state.PatchMod.ConstructibleObjects.GetOrAddAsOverride(recipe);
                    Program.CloseOrGroup(modified.Conditions);
                    modified.Conditions.Add(Program.PerkCondition(perk.FormKey));
                    gated++;
                }

                plans.Add(new Plan(key, book.FormKey, progress.FormKey, threshold.FormKey, perk.FormKey));
            }

            if (plans.Count == 0)
            {
                Console.WriteLine("House building: no Hearthfire drafting recipes found, nothing gated.");
                return plans;
            }

            int merchants = Stock(state, plans);
            Console.WriteLine($"House building: {plans.Count} plans gate {gated} drafting recipes; {merchants} merchant containers stock them.");
            return plans;
        }

        // A list that offers each plan by its own chance, added to every general goods merchant's container.
        private static int Stock(IPatcherState<ISkyrimMod, ISkyrimModGetter> state, List<Plan> plans)
        {
            static LeveledItemEntry Entry(FormKey reference) => new()
            {
                Data = new LeveledItemEntryData()
                {
                    Reference = new FormLink<IItemGetter>(reference),
                    Level = 1,
                    Count = 1,
                }
            };

            var stock = state.PatchMod.LeveledItems.AddNew("HEP_HousePlanStock");
            stock.Flags = LeveledItem.Flag.UseAll;
            stock.Entries = new();
            foreach (var plan in plans)
            {
                var chance = state.PatchMod.LeveledItems.AddNew(Program.IdFor("HEP_HousePlanChance", plan.Item));
                chance.ChanceNone = new Noggog.Percent((100 - PlanChancePercent) / 100.0);
                chance.Entries = new() { Entry(plan.Book) };
                stock.Entries.Add(Entry(chance.FormKey));
            }

            var miscStock = Skyrim.LeveledItem.LItemMiscVendorMiscItems75.FormKey;
            var chests = state.LoadOrder.PriorityOrder.Container().WinningOverrides()
                .Where(c => c.Items != null && c.Items.Any(i => i.Item.Item.FormKey == miscStock))
                .ToList();
            foreach (var chest in chests)
            {
                var modified = state.PatchMod.Containers.GetOrAddAsOverride(chest);
                modified.Items!.Add(new ContainerEntry()
                {
                    Item = new ContainerItem()
                    {
                        Item = new FormLink<IItemGetter>(stock.FormKey),
                        Count = 1,
                    }
                });
            }
            return chests.Count;
        }
    }
}
