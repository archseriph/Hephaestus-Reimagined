# Hephaestus Reimagined - Crafting Overhaul

Version 2.0.0

So you want to actually *earn* the right to forge Daedric armor, huh? Good. You should.

Hephaestus Reimagined is a Synthesis patcher that strips away your innate knowledge of crafting recipes and hands it back to you piece by piece — through schematics, loot, merchants, and the deeply satisfying act of dismantling things to figure out how they were made.

## What it does

- Removes default crafting and tempering knowledge from temperable gear
- Schematics are found in loot, or made by taking an item apart in the study satchel
- Tempering is learned by deliberately studying an item for a number of hours
- Studying something you don't know how to make takes twice as long
- Daedric gear and artifacts take longer to study
- Food and untemperable jewelry can be gated too (off by default)
- Hearthfire house building can be gated behind house plans (off by default)
- Wigs are left alone (you can turn that off)
- The vanilla blacksmithing tutorial still works
- Works across SkyrimLE, SkyrimSE, SkyrimVR, Enderal, and the GOG edition

The first time you stumble across a Dwarven Sword Schematic tucked in a chest you weren't even looking in — that's the moment. That's what this is for.

## Requirements

- [Synthesis](https://github.com/Mutagen-Modding/Synthesis)
- [SKSE64](https://skse.silverlock.org/) (or the equivalent for your Skyrim release — SKSEVR, etc.)
- [SkyUI](https://www.nexusmods.com/skyrimspecialedition/mods/12604) (or SkyUI VR) for the recipe tracker menu
- Optional: [Dylbills Papyrus Functions](https://www.nexusmods.com/skyrimspecialedition/mods/65410), which marks schematics for learned recipes as read

No base mod, no patches.

## Installation

1. Install the download from Nexus with your mod manager. It holds the scripts the patcher needs.
2. Open the included `.synth` file in Synthesis. It pulls the patcher straight from GitHub.
3. Adjust the settings if you like, run Synthesis, and enable the plugin it makes.

Keep the Nexus download and the patcher on the same version.

**Mod Organizer 2:** Synthesis cannot compile a patcher while it runs inside MO2. Open Synthesis on its own once and let the patcher build (don't run it), close it, then start Synthesis from MO2 and run.

## Study or take apart

You get a lesser power called **Study Item**. Cast it and put one item in the satchel; it closes by itself.

**Study it** teaches you to temper the item. Choose how many hours to sit with it; the screen fades, time passes, and the item is back in your pack.

- Progress is kept, so you can study an hour now and finish later. The **Tempering study** page of the mod menu lists what you've studied and how long is left.
- Hours needed: half the number of schematics the item takes (rounded up), plus 1 hour for tier 3-4 materials, 2 for tier 5-6, 3 for tier 7, and 2 more for Daedric gear and artifacts. An iron sword takes 2 hours, a Daedric sword 10.
- If the item has a schematic pattern you haven't learned yet, it takes twice as long.

**Take it apart** destroys the item and hands you one schematic for it. Read the schematic to count it. The button only shows while you still have the pattern to learn, and you're asked before anything is destroyed. It works anywhere unless you turn on the smelter requirement.

An enchanted version of an item works for both, and counts as the plain item.

**Learning recipes by study instead.** Set **How crafting recipes are learned** to **Study** if you would rather not destroy items or hunt for copies. The first study of an item teaches you its recipe, the next teaches you to temper it, and nothing is taken apart. Recipe study takes one hour for each schematic the item needs (adjustable; 1.5 is a slower game). Each schematic you find and read takes one hour off; turn off loot schematics if you want study to be the only way.

No smelter or cooking pot breakdown recipes are added. You can turn them on if you want them too; they take plain items only.

You can't use the satchel in combat or while trespassing.

If you'd rather learn to temper by carrying gear to a crafting bench, set **How tempering is studied** to bench visits. Each visit adds progress, craftable items need their recipe learned first, and there is no power or satchel: items are taken apart with smelter and cooking pot recipes.

## Settings

Everything here makes the patch touch more or less of your load order, or changes how hard the grind is.

| Setting | What it does |
| --- | --- |
| **What is gated** | Turn crafting (schematics) or tempering (study) off separately. Tempering only gives a much smaller patch with no loot changes. |
| **Studying (recipes and tempering)** | Recipes from schematics or by study (with its hours per schematic), timed study or bench visits for tempering, hours per schematic and per material tier, the Daedric and artifact extra, the unknown-pattern multiplier, whether tempering also needs the recipe, whether taking apart needs a smelter, and whether breakdown recipes are added as well. |
| **Item types** | Weapons, armor, jewelry, food. Wigs are skipped by default. |
| **Hearthfire house building** | Under *What is gated*, off by default. The small house, the main hall and each of the nine wing additions need their plan read once before the drafting table offers them. General goods merchants and caravans sell the plans. |
| **Crafting furniture** | Which benches are gated: forge, tanning rack, cooking pot and the Dawnguard crossbow bench. If you saved your settings with an earlier version, add `DLC1CraftingDawnguard` yourself. |
| **Schematics in loot** | Turn loot injection off (breakdowns only), set the drop chance, and include gear that SkyPatcher or SPID hand out in game. |
| **Schematics folio** | Off by default. Adds a power that opens a folio holding a drawing of every recipe you have learned. With Magelight UI (optional) it opens a portfolio page instead, a card for each learned drawing; its own drawings go in Magelight/Hephaestus/views/folio/drawings. Modular pieces on the extra slots get their own tabs, sorted by item name. Anything the name and slot do not identify goes under Unclassified, and you can move any schematic to another section from its page; drawings for them are named Shoulders, Arms, Legs, Skirts, Underwear, Belts, Torso, Capes, Masks, Neck, Earrings, Tails and Accessories. |
| **Balance** | How many schematics and how much study things take, and tiers for modded materials. |
| **Original requirements** | Remove everything (default), remove only smithing perks, or keep everything and add the schematic on top. |
| **Smithing level** | Off by default. *Require a smithing level* makes crafting and tempering also need the level the item's smithing perk asked for. |
| **Only patch these plugins / blacklists** | Narrow the patch to what you care about. |

A schematic drops *alongside* its item, so the item itself keeps its normal drop odds.

Each run also writes `Hephaestus_GearReport.csv`, which lists every weapon and armor piece and why it is or isn't gated.

## Updating your patch

You can run Synthesis again after changing your load order: the patch keeps the same FormIDs, so what your character has learned stays put. The recipe menu rescans by itself after you load a save.

If you are coming from version 1.0.x, start this on a new character. The FormIDs from that version were not stable.

## Notes

This is a Synthesis patcher, not a traditional ESP replacer. That means it reads your full load order and generates a patch on the fly — so it plays nicely with other mods that touch crafting recipes, as long as you run Synthesis after them.

Gear handed out at runtime by SkyPatcher leveled list configs and SPID `_DISTR.ini` files is picked up. Keywords added by KID are not, so a material tier or unique flag that only KID provides won't count.

On very large load orders the recipe menu tracks the first 3,840 schematics.

If something looks wrong, check your load order first. It's always the load order.

## Smithing perks

By default the schematic is the only thing standing between you and a crafting recipe: smithing perks no longer unlock what you can make. Tempering keeps its usual requirements and adds study on top.

So Hephaestus works best with a smithing tree whose perks give you something extra, such as stronger tempering, cheaper materials or bonus output, rather than one that mostly unlocks recipes. Full perk overhauls with that kind of smithing tree fit well. Run Synthesis after installing one.

If you'd rather your perks still decide what you can craft, set **Original requirements** to keep everything. You'll then need both the perk and the schematic.

## Smithing levels

With **Require a smithing level** on, you still need no perk, but you need the level that perk asked for. The patcher works the numbers out from your load order each time it runs:

- **Skill Tree Hold:** its Blacksmith tree level (Elven and Dwarven 5, Orcish and the plate armors 10, Glass 20, Ebony 30, Daedric 40, Dragon 85 at the time of writing).
- **Otherwise:** the Smithing skill level on each perk (in the base game Elven and Dwarven 30, Orcish and the plate armors 50, Glass 70, Ebony 80, Daedric 90, Dragon 100), so a perk overhaul's own numbers are used.

Iron, steel and leather need none. A unique with no crafting recipe takes the usual level of the ingot it is tempered with. A mod that keeps its levels somewhere else than on its perks is not read.

A learned recipe above your level does not appear at the bench until you reach it. The schematic says which level it needs, and the Magelight portfolio groups by type and level. Whatever the item, the game itself improves nothing below about Smithing skill 14.

## Credits

Built on [Hephaestus](https://github.com/CritLoren/Hephaestus) by CritLoren, used as the starting point and substantially changed and extended since. Licensed under GPL-3.0, like the original.
