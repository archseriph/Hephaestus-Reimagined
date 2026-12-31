using Mutagen.Bethesda.FormKeys.SkyrimSE;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Synthesis.Settings;

namespace Hephaestus_reimagined
{
    public class BaseSettings
    {
        [SynthesisSettingName("The keyword your crafting furniture uses")]
        public IFormLinkGetter<IKeywordGetter> BenchKeyword { get; set; } =
            FormLinkGetter<IKeywordGetter>.Null;

        [SynthesisSettingName("The name of the crafting furniture")]
        public string objBenchName { get; set; } = string.Empty;
    }

    public class DragonMaterialGateSettings
    {
        [SynthesisSettingName("Global")]
        public IFormLinkGetter<IGlobalGetter> Global { get; set; } =
            FormLinkGetter<IGlobalGetter>.Null;

        [SynthesisSettingName("Required value")]
        public float RequiredValue { get; set; } = 0f;
    }

    public enum RecipeConditionMode
    {
        ReplaceAll,
        RemoveSmithingPerksOnly,
        KeepAll,
    }

    public class GateSettings
    {
        [SynthesisSettingName("Schematics are needed to craft")]
        [SynthesisTooltip("Off: no schematics, breakdown recipes or loot changes, and crafting recipes are left alone.")]
        public bool Crafting { get; set; } = true;

        [SynthesisSettingName("Study is needed to temper")]
        [SynthesisTooltip("Off: tempering recipes are left alone and nothing is studied.")]
        public bool Tempering { get; set; } = true;

        [SynthesisSettingName("Plans are needed for Hearthfire house building")]
        [SynthesisTooltip("On: the small house, the main hall and each wing addition must be learned from a plan before it can be drafted. General goods merchants sell the plans.")]
        public bool HouseBuilding { get; set; } = false;
    }

    public enum TemperStudyStyle
    {
        TimedStudy,
        BenchVisits,
    }

    public enum RecipeLearningStyle
    {
        Schematics,
        Study,
    }

    public class StudySettings
    {
        [SynthesisSettingName("How crafting recipes are learned")]
        [SynthesisDescription("Schematics: collect enough schematics, from loot or by taking the item apart. Study: put the item in the satchel and study it, without destroying it, then study it again to learn tempering. Each schematic you find and read takes one hour off the study.")]
        public RecipeLearningStyle RecipeLearning { get; set; } = RecipeLearningStyle.Schematics;

        [SynthesisSettingName("Recipe study: hours per schematic the item needs")]
        [SynthesisTooltip("Only when recipes are learned by study. An item that needs 4 schematics takes 4 hours at 1.0 and 6 hours at 1.5.")]
        public float RecipeHoursPerSchematic { get; set; } = 1f;

        [SynthesisSettingName("How tempering is studied")]
        [SynthesisDescription("TimedStudy: use the Study Item power and put one item in the satchel, to study it for a number of hours or take it apart for a schematic. BenchVisits: each time you open a crafting bench, carried items gain progress (no power or satchel).")]
        public TemperStudyStyle Style { get; set; } = TemperStudyStyle.TimedStudy;

        [SynthesisSettingName("Timed study: hours per schematic the item needs")]
        [SynthesisTooltip("The result is rounded up to whole hours.")]
        public float HoursPerSchematic { get; set; } = 0.5f;

        [SynthesisSettingName("Timed study: extra hours per material tier step")]
        [SynthesisTooltip("Steps: material tiers 1-2 add nothing, 3-4 one step, 5-6 two steps, 7 three steps. Jewelry adds nothing.")]
        public float ExtraHoursPerTier { get; set; } = 1f;

        [SynthesisSettingName("Timed study: extra hours for Daedric gear and artifacts")]
        public float DaedricAndArtifactExtraHours { get; set; } = 2f;

        [SynthesisSettingName("Timed study: time multiplier while you do not know the pattern")]
        [SynthesisTooltip("Applies to items that have a schematic you have not learned yet.")]
        public float UnknownPatternMultiplier { get; set; } = 2f;

        [SynthesisSettingName("Timed study: tempering also needs the recipe learned")]
        [SynthesisTooltip("Off: studying is enough to temper. On: you also need the item's schematics. Bench visits always need both.")]
        public bool RecipeNeededToTemper { get; set; } = false;

        [SynthesisSettingName("Timed study: taking an item apart needs a smelter nearby")]
        [SynthesisTooltip("Off: the satchel can take items apart anywhere. Food never needs a smelter.")]
        public bool TakeApartNeedsSmelter { get; set; } = false;

        [SynthesisSettingName("Timed study: also add smelter and cooking pot breakdown recipes")]
        [SynthesisTooltip("Off: items are only taken apart in the satchel, and the patch has one record fewer per schematic. Bench visits always add these recipes, having no satchel.")]
        public bool BreakdownRecipes { get; set; } = false;
    }

    public class ItemTypeSettings
    {
        [SynthesisSettingName("Weapons")]
        public bool Weapons { get; set; } = true;

        [SynthesisSettingName("Armor, helmets and shields")]
        public bool Armor { get; set; } = true;

        [SynthesisSettingName("Skip wigs")]
        [SynthesisTooltip("On: wigs are ignored completely, even if a mod gives them recipes. A wig is armor on the hair slots only that has 'wig' in its name, editor ID or a keyword, or is named as hair without being a hood, hat, helmet or hair accessory.")]
        public bool SkipWigs { get; set; } = true;

        [SynthesisSettingName("Jewelry")]
        public bool Jewelry { get; set; } = true;

        [SynthesisSettingName("Also gate jewelry that cannot be tempered")]
        [SynthesisTooltip("Most rings, necklaces and circlets have no tempering recipe and are otherwise ignored.")]
        public bool JewelryWithoutTempering { get; set; } = false;

        [SynthesisSettingName("Also gate food and drink")]
        [SynthesisTooltip("Food cannot be tempered, so it is ignored unless this is on. Unlocks by breaking a dish down at a cooking pot.")]
        public bool FoodAndDrink { get; set; } = false;
    }

    public class LootSettings
    {
        [SynthesisSettingName("Put schematics in loot and merchant lists")]
        [SynthesisTooltip("Off: no leveled lists are edited. Schematics then come only from breaking items down.")]
        public bool AddSchematicsToLoot { get; set; } = true;

        [SynthesisSettingName("Chance a schematic drops alongside its item (percent)")]
        [SynthesisTooltip("1-100. The item itself keeps its normal drop odds.")]
        public int DropChancePercent { get; set; } = 50;

        [SynthesisSettingName("Also include gear that SkyPatcher and SPID hand out in game")]
        [SynthesisDescription("Reads SkyPatcher leveled list configs and SPID *_DISTR.ini files in your Data folder. Gear they add to leveled lists gets its schematic added there too, and gear they hand out counts as obtainable.")]
        public bool IncludeRuntimeDistribution { get; set; } = true;
    }

    public class MaterialTierSettings
    {
        [SynthesisSettingName("Material keyword")]
        public IFormLinkGetter<IKeywordGetter> Keyword { get; set; } =
            FormLinkGetter<IKeywordGetter>.Null;

        [SynthesisSettingName("Tier (1 simplest, 7 Daedric and Dragon)")]
        public int Tier { get; set; } = 3;
    }

    public class BalanceSettings
    {
        [SynthesisSettingName("Schematics needed: multiplier")]
        public float SchematicMultiplier { get; set; } = 1f;

        [SynthesisSettingName("Schematics needed: minimum")]
        public int MinSchematics { get; set; } = 2;

        [SynthesisSettingName("Schematics needed: maximum")]
        public int MaxSchematics { get; set; } = 11;

        [SynthesisSettingName("Study needed: multiplier")]
        public float StudyMultiplier { get; set; } = 1f;

        [SynthesisSettingName("Bench visits only: extra multiplier for unique items")]
        public float UniqueStudyMultiplier { get; set; } = 2f;

        [SynthesisSettingName("Tiers for modded materials")]
        [SynthesisDescription("Modded material keywords count as tier 3 unless you give them a tier here.")]
        public List<MaterialTierSettings> MaterialTiers { get; set; } = new();
    }

    public class Settings
    {
        [SynthesisSettingName("What is gated")]
        public GateSettings Gates { get; set; } = new();

        [SynthesisSettingName("Studying (recipes and tempering)")]
        public StudySettings Study { get; set; } = new();

        [SynthesisSettingName("Item types")]
        public ItemTypeSettings ItemTypes { get; set; } = new();

        [SynthesisSettingName("Schematics in loot")]
        public LootSettings Loot { get; set; } = new();

        [SynthesisSettingName("Balance")]
        public BalanceSettings Balance { get; set; } = new();

        [SynthesisSettingName("Original requirements on crafting recipes")]
        [SynthesisDescription("ReplaceAll: the schematic is the only requirement. RemoveSmithingPerksOnly: smithing perk requirements go, everything else (quest, DLC and mod toggle conditions) stays. KeepAll: the schematic is added on top of what the recipe already asks for.")]
        public RecipeConditionMode RecipeConditions { get; set; } = RecipeConditionMode.ReplaceAll;

        [SynthesisSettingName("Require a smithing level")]
        [SynthesisDescription("Crafting and tempering also need the level the item's smithing perk asked for, without needing the perk. With Skill Tree Hold that is its Blacksmith tree level; otherwise the Smithing skill level on the perk, read from your load order. The schematics portfolio groups by that level and shows it.")]
        public bool RequireSmithingLevel { get; set; } = false;

        [SynthesisSettingName("Extra perks to treat as smithing perks")]
        [SynthesisDescription("Used by RemoveSmithingPerksOnly. Perks in the Smithing tree are found automatically; add any a mod keeps outside it.")]
        public List<IFormLinkGetter<IPerkGetter>> ExtraSmithingPerks { get; set; } = new();

        [SynthesisSettingName("Dragon-material crafting gate (optional)")]
        [SynthesisDescription("If Global is set, crafting COBJs for Dragonplate/Dragonscale/Dragonbone items also require that Global to equal Required Value, in addition to the schematic-unlock perk. Meant for cross-mod integration — e.g. a perk overhaul's own 'Masterwork' toggle global. Leave Global unset to disable.")]
        public DragonMaterialGateSettings DragonMaterialGate { get; set; } = new();


        [SynthesisSettingName("Crafting furniture settings")]
        [SynthesisDescription("Determines which crafting stations have their recipes gated.")]
        public List<BaseSettings> BenchSettings { get; set; } =
            new()
            {
                new BaseSettings()
                {
                    BenchKeyword = Skyrim.Keyword.CraftingSmithingForge,
                    objBenchName = "Forge",
                },
                new BaseSettings()
                {
                    BenchKeyword = Skyrim.Keyword.CraftingTanningRack,
                    objBenchName = "Tanning Rack",
                },
                new BaseSettings()
                {
                    BenchKeyword = Skyrim.Keyword.CraftingCookpot,
                    objBenchName = "Cooking Pot",
                },
                new BaseSettings()
                {
                    BenchKeyword = Dawnguard.Keyword.DLC1CraftingDawnguard, // crossbows
                    objBenchName = "Dawnguard Crossbow Bench",
                }
            };

        [SynthesisSettingName("Only patch items from these plugins")]
        [SynthesisDescription("Leave empty to patch every plugin.")]
        public List<ModKey> OnlyPlugins { get; set; } = new();

        [SynthesisSettingName("Blacklist items")]
        [SynthesisDescription("Items listed here will be completely ignored by the patcher.")]
        public List<IFormLinkGetter<IItemGetter>> itemBlacklist { get; set; } = new();

        [SynthesisSettingName("Blacklist plugins")]
        [SynthesisDescription("Every item originating from any of these plugins will be completely ignored by the patcher, without needing to list items individually.")]
        public List<ModKey> PluginBlacklist { get; set; } = new();

        [SynthesisSettingName("Unique/artifact items (higher study requirement)")]
        [SynthesisDescription("Items listed here take longer to master tempering.")]
        [SynthesisTooltip("Items listed here take longer to master tempering.")]
        public List<IFormLinkGetter<IItemGetter>> UniqueItemList { get; set; } = new();

        [SynthesisSettingName("Keywords that mark an item as unique")]
        [SynthesisDescription("Any item carrying one of these keywords counts as unique. Defaults to MagicDisallowEnchanting, which covers most Daedric artifacts.")]
        [SynthesisTooltip("Any item carrying one of these keywords counts as unique. Defaults to MagicDisallowEnchanting, which covers most Daedric artifacts.")]
        public List<IFormLinkGetter<IKeywordGetter>> UniqueItemKeywords { get; set; } =
            new()
            {
                new FormLink<IKeywordGetter>(Skyrim.Keyword.MagicDisallowEnchanting.FormKey)
            };

        [SynthesisSettingName("Keep Paths of Empyrean's Dragonblood Masterwork condition")]
        [SynthesisDescription("Paths of Empyrean hides its normal recipes (about 2,300 of them) while the global IWP_GLO_SMITH_DragonbloodMasterworkActive is on, using the condition 'GetGlobalValue(that global) == 0'. ReplaceAll drops that gate. Turn this on to carry the condition over onto every recipe Hephaestus patches. Only matters with ReplaceAll; the other modes already keep it.")]
        public bool KeepPoEDragonbloodGate { get; set; } = false;

        [SynthesisSettingName("Other globals whose conditions are kept on patched recipes")]
        [SynthesisDescription("Any GetGlobalValue condition on one of these globals is copied from the original recipe onto the recipe Hephaestus patches (same comparison and value). Only matters with ReplaceAll.")]
        public List<IFormLinkGetter<IGlobalGetter>> KeepGlobalConditions { get; set; } = new();

        [SynthesisSettingName("Faction keywords (blocks crafting unless item is obtainable in the world)")]
        [SynthesisDescription("Items carrying any of these keywords will be hidden from the crafting table unless they appear in leveled lists or are handed out by SkyPatcher/SPID. Players must find or buy them from faction members to unlock the recipe via breakdown.")]
        public List<IFormLinkGetter<IKeywordGetter>> FactionKeywords { get; set; } = new();

        [SynthesisSettingName("Hide other mods' breakdown recipes when a schematic breakdown exists")]
        [SynthesisDescription("Only when smelter breakdown recipes are added (bench visits, or turned on under Studying (recipes and tempering)). Smelter recipes from other mods (e.g. Paths of Empyrean) that break down an item Hephaestus already turns into a schematic are hidden, so the smelter shows one entry per item. The MCM has a toggle to show them again.")]
        public bool HideOtherBreakdowns { get; set; } = true;

        [SynthesisSettingName("Schematics folio")]
        public FolioSettings Folio { get; set; } = new();

        [SynthesisSettingName("(Debug) Show patched item info")]
        public bool ShowDebugLogs { get; set; } = false;
    }
}
