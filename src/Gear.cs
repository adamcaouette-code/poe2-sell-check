using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace SellCheck {
// The gear you said you're wearing, kept in one small file on this computer.
class Gear {
    public static readonly string[] Slots = { "Weapon1", "Offhand1", "Helm1", "BodyArmour1", "Gloves1", "Boots1", "Amulet1", "Belt1",
        "Ring1", "Ring2", "Flask1", "Flask2", "Charm1", "Charm2", "Charm3", "Charm4", "Charm5", "Charm6", "Jewel1" };
    readonly string file;
    readonly Dictionary<string, string> text = new Dictionary<string, string>();
    readonly Dictionary<string, Item> items = new Dictionary<string, Item>();
    public Gear(string f) {
        file = f;
        foreach (var l in Files.Lines(f, 1 << 20)) {
            var p = l.Split('\t');
            if (p.Length != 2 || !Slots.Contains(p[0])) continue;
            try {
                Put(p[0], Encoding.UTF8.GetString(Convert.FromBase64String(p[1])));
            } catch (Exception) {} // a damaged line is skipped
        }
    }
    void Put(string slot, string t) {
        var it = t == null ? null : Item.Parse(t);
        if (it == null) {
            text.Remove(slot);
            items.Remove(slot);
            return;
        }
        text[slot] = Item.WithoutNote(t);
        items[slot] = it;
    }
    // null takes the piece out again. False if it couldn't be saved.
    public bool Set(string slot, string t) {
        Put(slot, t);
        return Files.Save(file,
            tmp => File.WriteAllLines(
                tmp, text.Select(x => x.Key + "\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(x.Value))).ToArray()));
    }
    public Item At(string slot) {
        Item it;
        return items.TryGetValue(slot, out it) ? it : null;
    }
    public string TextAt(string slot) {
        string t;
        return text.TryGetValue(slot, out t) ? t : null;
    }
    public int Count {
        get { return items.Count; }
    }
    public static string Name(string slot) {
        switch (slot) {
            case "Weapon1": return "weapon";
            case "Offhand1": return "off hand";
            case "Helm1": return "helmet";
            case "BodyArmour1": return "body armour";
            case "Gloves1": return "gloves";
            case "Boots1": return "boots";
            case "Amulet1": return "amulet";
            case "Belt1": return "belt";
            case "Ring1": return "ring 1";
            case "Ring2": return "ring 2";
            case "Flask1": return "life flask";
            case "Flask2": return "mana flask";
            case "Jewel1": return "jewel";
            default: return "charm";
        }
    }
    // A charm's kind, like "Silver Charm". Two of the same kind never go off together, so only like is compared with like.
    public static string Kind(Item it) {
        var m = Regex.Match(it.Rarity == "Magic" ? it.Name : it.Base, @"[A-Za-z']+ Charm\b");
        return m.Success ? m.Value : it.Base;
    }
    // The same item, even if a flask or charm has been used since.
    public static string Same(string t) {
        return t == null ? null : Regex.Replace(Item.WithoutNote(t), @"\r?\nCurrently has [^\r\n]*", "").Replace("\r", "");
    }
    static bool Pair(string cls) { return Regex.IsMatch(cls, "^(Daggers|Claws|One Hand (Swords|Axes|Maces))$"); }
    // Where an item can go. A one-handed weapon can go in either hand, unless the other one holds a shield or a focus.
    public string[] SlotsFor(Item it) {
        string c = it.Class;
        if (Pair(c)) {
            var off = At("Offhand1");
            var main = At("Weapon1");
            if ((off != null && !Pair(off.Class)) || (main != null && !Pair(main.Class))) return new[] { "Weapon1" };
            return new[] { "Weapon1", "Offhand1" };
        }
        switch (c) {
            case "Rings": return new[] { "Ring1", "Ring2" };
            case "Helmets": return new[] { "Helm1" };
            case "Body Armours": return new[] { "BodyArmour1" };
            case "Gloves": return new[] { "Gloves1" };
            case "Boots": return new[] { "Boots1" };
            case "Amulets": return new[] { "Amulet1" };
            case "Belts": return new[] { "Belt1" };
            case "Shields":
            case "Tower Shields":
            case "Crest Shields":
            case "Targes":
            case "Bucklers":
            case "Foci":
            case "Quivers": return new[] { "Offhand1" };
            case "Life Flasks": return new[] { "Flask1" };
            case "Mana Flasks": return new[] { "Flask2" };
            case "Jewels": return new[] { "Jewel1" };
            case "Charms":
                // the one of its kind if there is one, else the first empty place. How many you can wear depends on your belt.
                var charms = Slots.Where(s => s.StartsWith("Charm")).ToArray();
                string like = charms.FirstOrDefault(s => At(s) != null && Kind(At(s)) == Kind(it));
                if (like != null) return new[] { like };
                string free = charms.FirstOrDefault(s => At(s) == null);
                return free != null ? new[] { free } : charms;
        }
        return Regex.IsMatch(
                   c, "^(Bows|Crossbows|Quarterstaves|Staves|Talismans|Traps|Spears|Flails|Wands|Sceptres|Two Hand (Swords|Axes|Maces))$")
            ? new[] { "Weapon1" }
            : new string[0];
    }
    // The slot this very item is already saved in, or "". A piece that was crafted on since still counts as the same one.
    public string Wearing(Item it, string t) {
        foreach (var s in SlotsFor(it))
            if (Same(TextAt(s)) == Same(t)) return s;
        foreach (var s in SlotsFor(it)) {
            var w = At(s);
            if (w != null && it.Rarity == "Rare" && w.Rarity == "Rare" && w.Name == it.Name && w.Base == it.Base && w.ILvl == it.ILvl)
                return s;
        }
        return "";
    }
}
}
