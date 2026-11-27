// #Misfits Add - one loadout pick per wear slot, and a pick replaces the job's item in that slot.

using System.Linq;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.Loadouts.Prototypes;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared._Misfits.Clothing.Loadouts;

public static class LoadoutWearSlots
{
    /// The slots you wear an outfit in. Back, belt, pockets, ID, wallet and suit storage stay out,
    /// so the job's backpack and pocket items are never replaced.
    public const SlotFlags Worn = SlotFlags.HEAD | SlotFlags.EYES | SlotFlags.EARS | SlotFlags.MASK
        | SlotFlags.NECK | SlotFlags.OUTERCLOTHING | SlotFlags.INNERCLOTHING | SlotFlags.GLOVES | SlotFlags.FEET;

    /// Tabs that hold one pick each: every slot tab, not Items or Weapons.
    /// A group is a root tab and its subtabs. Belt and Bags go by tab because a lantern, tank or rifle from another tab
    /// also fits those slots; a pick there takes its slot, and the job's item there is carried instead.
    public static readonly string[][] OnePickTabs =
    {
        new[] { "Belt" },
        new[] { "Bags", "Backpacks", "Duffel", "Satchel" },
        new[] { "Eyes" },
        new[] { "Hands" },
        new[] { "Head" },
        new[] { "Mask" },
        new[] { "Neck" },
        new[] { "Outer" },
        new[] { "Shoes" },
        new[] { "Uniform" },
    };

    /// The one slot the Belt and Bags groups take, so a rig that also fits suit storage never evicts what's there.
    /// The groups after these take none: their picks replace the job's item through <see cref="Worn"/>.
    public static readonly SlotFlags[] OnePickTabSlots = { SlotFlags.BELT, SlotFlags.BACK };

    /// The <see cref="OnePickTabs"/> group a loadout's tab is in, or -1.
    public static int TabGroup(LoadoutPrototype loadout) =>
        Array.FindIndex(OnePickTabs, g => Array.IndexOf(g, loadout.Category.Id) >= 0);

    /// Whether a tab holds one pick, so it shows the "select one" cue.
    public static bool IsOnePickTab(string category) =>
        Array.Exists(OnePickTabs, g => Array.IndexOf(g, category) >= 0);

    /// The slot a loadout's tab takes, or NONE.
    public static SlotFlags TabSlot(LoadoutPrototype loadout) =>
        TabGroup(loadout) is var g and >= 0 && g < OnePickTabSlots.Length ? OnePickTabSlots[g] : SlotFlags.NONE;

    /// Whether a species' clothing rule covers a loadout: the wear tabs, never Belt, Bags, Items or Weapons.
    private static bool ClothingLimited(SpeciesPrototype species, LoadoutPrototype loadout) =>
        species.LoadoutClothingTag != null && TabGroup(loadout) >= OnePickTabSlots.Length;

    /// Whether a loadout's row shows for a species. In its clothing tabs a species with a clothing tag sees only
    /// loadouts whose every item carries that tag.
    public static bool ShownFor(SpeciesPrototype species, LoadoutPrototype loadout, IPrototypeManager protoMan, IComponentFactory factory)
    {
        if (!ClothingLimited(species, loadout))
            return true;

        foreach (var item in loadout.Items)
        {
            if (!protoMan.TryIndex(item, out var proto)
                || !proto.TryGetComponent<TagComponent>(out var tags, factory)
                || !Enumerable.Contains(tags.Tags, species.LoadoutClothingTag!.Value))
                return false;
        }

        return true;
    }

    /// A row's name for a species: its clothing rows carry the prefix, once.
    public static string RowName(SpeciesPrototype species, LoadoutPrototype loadout, string name)
    {
        if (!ClothingLimited(species, loadout)
            || name.StartsWith("Supersize ", StringComparison.OrdinalIgnoreCase)
            || name.Replace(" ", "").Replace("-", "").StartsWith("supermutant", StringComparison.OrdinalIgnoreCase))
            return name;

        return $"{Loc.GetString("loadout-clothing-prefix")} {name}";
    }

    /// The wear slots a loadout's items go in.
    public static SlotFlags Of(LoadoutPrototype loadout, IPrototypeManager protoMan, IComponentFactory factory)
    {
        var slots = SlotFlags.NONE;
        foreach (var item in loadout.Items)
        {
            if (protoMan.TryIndex(item, out var proto)
                && proto.TryGetComponent<ClothingComponent>(out var clothing, factory))
                slots |= clothing.Slots;
        }

        return slots & Worn;
    }

    /// Deselects every other picked loadout that shares a wear slot with <paramref name="loadoutId"/>,
    /// so picking one swaps out the old pick like a radio button. <paramref name="refund"/> is the
    /// points the deselected picks cost.
    public static HumanoidCharacterProfile DeselectClashing(
        HumanoidCharacterProfile profile,
        string loadoutId,
        IPrototypeManager protoMan,
        IComponentFactory factory,
        out int refund)
    {
        refund = 0;
        if (!protoMan.TryIndex<LoadoutPrototype>(loadoutId, out var picked))
            return profile;

        var slots = Of(picked, protoMan, factory);
        var group = TabGroup(picked);
        if (slots == SlotFlags.NONE && group < 0)
            return profile;

        foreach (var pref in profile.LoadoutPreferences)
        {
            if (pref.Selected
                && pref.LoadoutName != loadoutId
                && protoMan.TryIndex<LoadoutPrototype>(pref.LoadoutName, out var other)
                && ((Of(other, protoMan, factory) & slots) != 0 || group >= 0 && TabGroup(other) == group))
            {
                profile = profile.WithLoadoutPreference(pref.LoadoutName, false);
                refund += other.Cost;
            }
        }

        return profile;
    }
}
