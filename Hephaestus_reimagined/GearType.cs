// Names the folio tab (and drawing) for armor pieces that are not one of the usual body parts: modular outfits put
// pieces on the extra biped slots, and authors do not agree on what each slot is for. So the item's name decides
// first (the last word that names a garment: "Harness Arms" is an arm piece). A slot only decides when its use is fixed
// by the game itself; anything else is Unclassified, for the player to sort in the portfolio.
// No Mutagen types here, so it can be checked on its own.

namespace Hephaestus_reimagined
{
    public static class GearType
    {
        static uint Bit(int slot) => 1u << (slot - 30);

        // head, hair, body, hands, feet, shield
        public static readonly uint MainSlots = Bit(30) | Bit(31) | Bit(32) | Bit(33) | Bit(37) | Bit(39);

        static readonly Dictionary<string, string> Words = Build(
            ("Shoulders", "pauldron shoulder shoulderwrap spaulder epaulet epaulette shoulderplate"),
            ("Arms", "glove bracer vambrace armlet armband sleeve cuff gauntlet arm wristband wrist bracelet"),
            ("Legs", "stocking sock thighband thigh greave cuisse leg kneepad legwarmer garter legging anklet pantyhose suneate"),
            ("Skirts", "skirt pant pants short shorts tasset trouser trousers loincloth hotpants underskirt fauld faulds kusazuri"),
            ("Underwear", "panty panties brief briefs thong bra underwear bikini pasties undersuit lingerie hipster"),
            ("Belts", "belt strap toolbelt girdle sash waist waisttrim"),
            ("Torso", "harness corset chest torso top jacket shirt breastplate vest coreguard cuirass tunic robe robes coat chestplate dress"),
            ("Capes", "cape cloak mantle shawl backpack back backplate wing"),
            ("Masks", "mask blindfold glasses eyeglasses veil gag facemask"),
            ("Neck", "collar choker gorget neck scarf"),
            ("Necklace", "necklace amulet pendant"),
            ("Ring", "ring"),
            ("Earrings", "earring"),
            ("Accessories", "piercing ear ears quiver"),
            ("Helmet", "helmet helm hood hat crown tiara horn headpiece headdress"),
            ("Circlet", "circlet headband hairpin hairpiece"),
            ("Boots", "boot heel shoe sandal"),
            ("Tails", "tail"));

        // slots whose meaning the game defines; 44-61 (and 40, used for tails and cloaks alike) differ between mods
        static readonly Dictionary<int, string> Slots = new()
        {
            [34] = "Arms", [35] = "Necklace", [36] = "Ring", [38] = "Legs", [41] = "Helmet", [42] = "Circlet", [43] = "Earrings",
        };

        static Dictionary<string, string> Build(params (string Type, string Words)[] rows)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (type, words) in rows)
                foreach (var w in words.Split(' '))
                    map[w] = type;
            return map;
        }

        public static string ForExtraPiece(string name, uint slots)
        {
            var words = System.Text.RegularExpressions.Regex.Matches(name, "[A-Za-z]+");
            for (int i = words.Count - 1; i >= 0; i--)
            {
                var w = words[i].Value;
                if (Words.TryGetValue(w, out var type)) return type;
                if (w.Length > 3 && (w[^1] == 's' || w[^1] == 'S') && Words.TryGetValue(w[..^1], out type)) return type;
            }
            foreach (var (slot, bySlot) in Slots.OrderBy(s => s.Key))
                if ((slots & Bit(slot)) != 0) return bySlot;
            return "Unclassified";
        }

        // a body-part piece without the usual keyword
        public static string ForMainPiece(uint slots) =>
            (slots & Bit(39)) != 0 ? "Shield" : (slots & Bit(32)) != 0 ? "Cuirass" : (slots & Bit(33)) != 0 ? "Gauntlets"
            : (slots & Bit(37)) != 0 ? "Boots" : (slots & (Bit(30) | Bit(31))) != 0 ? "Helmet" : "Unclassified";
    }
}
