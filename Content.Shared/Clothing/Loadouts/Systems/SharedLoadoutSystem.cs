using System.Linq;
using Content.Shared._Misfits.Clothing.Loadouts; // #Misfits Add - one pick per wear slot
using Content.Shared._Misfits.Special;
using Content.Shared._Misfits.Supporter; // #Cythisiax Add - Patreon supporter loadouts
using Content.Shared._NC.Sponsor; // Forge-Change
using Content.Shared.Body.Systems;
using Content.Shared.CCVar;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.Loadouts.Prototypes;
using Content.Shared.Customization.Systems;
using Content.Shared.Inventory;
using Content.Shared.Paint;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Station;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization;

namespace Content.Shared.Clothing.Loadouts.Systems;

public sealed class SharedLoadoutSystem : EntitySystem
{
    [Dependency] private readonly SharedStationSpawningSystem _station = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly IConfigurationManager _configuration = default!;
    [Dependency] private readonly CharacterRequirementsSystem _characterRequirements = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedTransformSystem _sharedTransformSystem = default!;
    [Dependency] private readonly ILogManager _log = default!;
    [Dependency] private readonly ISharedSponsorManager _sponsorManager = default!; // Forge-Change
    [Dependency] private readonly ISharedSupporterManager _supporterManager = default!; // #Cythisiax Add - Patreon supporter loadouts
    [Dependency] private readonly IComponentFactory _componentFactory = default!; // #Misfits Add - one pick per wear slot

    private ISawmill _sawmill = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Wait until the character has all their organs before we give them their loadout to activate internals
        SubscribeLocalEvent<LoadoutComponent, MapInitEvent>(OnMapInit, after: [typeof(SharedBodySystem)]);

        _sawmill = _log.GetSawmill("loadouts");
    }

    private void OnMapInit(EntityUid uid, LoadoutComponent component, MapInitEvent args)
    {
        if (component.StartingGear is null
            || component.StartingGear.Count <= 0)
            return;

        var proto = _prototype.Index(_random.Pick(component.StartingGear));
        _station.EquipStartingGear(uid, proto);
    }

    public (List<EntityUid>, List<(EntityUid, LoadoutPreference, int)>) ApplyCharacterLoadout(
        EntityUid uid,
        ProtoId<JobPrototype> job,
        HumanoidCharacterProfile profile,
        Dictionary<string, TimeSpan> playTimes,
        bool whitelisted,
        out List<(EntityUid, LoadoutPreference)> heirlooms,
        NetUserId? player = null) // #Cythisiax Edited - player for Patreon tier enforcement
    {
        var jobPrototype = _prototype.Index(job);
        return ApplyCharacterLoadout(uid, jobPrototype, profile, playTimes, whitelisted, out heirlooms, player);
    }

    /// <summary>
    ///     Equips entities from a <see cref="HumanoidCharacterProfile"/>'s loadout preferences to a given entity
    /// </summary>
    /// <param name="uid">The entity to give the loadout items to</param>
    /// <param name="job">The job to use for loadout whitelist/blacklist (should be the job of the entity)</param>
    /// <param name="profile">The profile to get loadout items from (should be the entity's, or at least have the same species as the entity)</param>
    /// <param name="playTimes">Playtime for the player for use with playtime requirements</param>
    /// <param name="whitelisted">If the player is whitelisted</param>
    /// <param name="heirlooms">Every entity the player selected as a potential heirloom</param>
    /// <param name="player">The owning player, used to enforce Patreon supporter loadout tiers server-side</param>
    /// <returns>A list of loadout items that couldn't be equipped but passed checks</returns>
    public (List<EntityUid>, List<(EntityUid, LoadoutPreference, int)>) ApplyCharacterLoadout(
        EntityUid uid,
        JobPrototype job,
        HumanoidCharacterProfile profile,
        Dictionary<string, TimeSpan> playTimes,
        bool whitelisted,
        out List<(EntityUid, LoadoutPreference)> heirlooms,
        NetUserId? player = null) // #Cythisiax Edited - player for Patreon tier enforcement
    {
        var failedLoadouts = new List<EntityUid>();
        var allLoadouts = new List<(EntityUid, LoadoutPreference, int)>();
        heirlooms = new();
        if (!job.SpawnLoadout)
            return (failedLoadouts, allLoadouts);

        var remainingPoints = Math.Max(0, _configuration.GetCVar(CCVars.GameLoadoutsPoints)
            + SharedSpecialSystem.GetCharismaLoadoutPointModifier(SpecialProfile.EnsureValid(profile.Special).Charisma));

        var takenWearSlots = SlotFlags.NONE; // #Misfits Add - one pick per wear slot
        var takenTabGroups = new HashSet<int>(); // one pick per Belt and Bags tab

        foreach (var loadout in profile.LoadoutPreferences)
        {
            if (!loadout.Selected)
                continue;

            var slot = "";

            // Ignore loadouts that don't exist
            if (!_prototype.TryIndex<LoadoutPrototype>(loadout.LoadoutName, out var loadoutProto))
                continue;

            // #Cythisiax Added - server-side Patreon supporter enforcement (defense against edited profiles)
            if (loadoutProto.SupporterTier != SupporterTier.None)
            {
                if (player is not { } userId
                    || !_supporterManager.TryGetSupporterTier(userId, out var supporterTier)
                    || loadoutProto.SupporterTier > supporterTier)
                {
                    _sawmill.Verbose($"Skipping supporter loadout {loadoutProto.ID} for {player}; requires tier {loadoutProto.SupporterTier}.");
                    continue;
                }
            }

            // #Misfits Change - checked as if this pick had swapped out its rivals: two saved picks in a one-item
            // group each saw the other as over the limit, so neither was worn.
            if (!_characterRequirements.CheckRequirementsValid(
                loadoutProto.Requirements, job, LoadoutWearSlots.DeselectClashing(profile, loadoutProto.ID, _prototype, _componentFactory, out _), playTimes, whitelisted, loadoutProto,
                EntityManager, _prototype, _configuration, _sponsorManager, // Forge-Change
                out _))
                continue;

            // #Misfits Add - one pick per wear slot: a pick for a slot another pick already took is
            // skipped and not charged (an edited profile, or one saved before the lobby enforced it).
            var wearSlots = LoadoutWearSlots.Of(loadoutProto, _prototype, _componentFactory);
            var tabGroup = LoadoutWearSlots.TabGroup(loadoutProto);
            if ((wearSlots & takenWearSlots) != 0 || tabGroup >= 0 && takenTabGroups.Contains(tabGroup))
                continue;

            if (loadoutProto.Cost > remainingPoints)
                continue;

            remainingPoints -= loadoutProto.Cost;
            takenWearSlots |= wearSlots; // #Misfits Add
            if (tabGroup >= 0) // #Misfits Add
                takenTabGroups.Add(tabGroup);

            // Spawn the loadout items
            var spawned = EntityManager.SpawnEntities(
                _sharedTransformSystem.GetMapCoordinates(uid),
                loadoutProto.Items.Select(p => (string?) p.ToString()).ToList()); // Dumb cast

            var i = 0; // If someone wants to add multi-item support to the editor
            foreach (var item in spawned)
            {
                if (item == EntityUid.Invalid || !Exists(item))
                {
                    _sawmill.Warning($"Item {ToPrettyString(item)} failed to spawn or did not exist.");
                    continue;
                }

                allLoadouts.Add((item, loadout, i));
                if (i == 0 && loadout.CustomHeirloom == true) // Only the first item can be an heirloom
                    heirlooms.Add((item, loadout));

                // Equip it
                if (EntityManager.TryGetComponent<ClothingComponent>(item, out var clothingComp)
                    && _characterRequirements.CanEntityWearItem(uid, item, true)
                    && _inventory.TryGetSlots(uid, out var slotDefinitions))
                {
                    var deleted = false;
                    var tabSlot = LoadoutWearSlots.TabSlot(loadoutProto); // #Misfits Add
                    foreach (var curSlot in slotDefinitions)
                    {
                        // If the loadout can't equip here or we've already deleted an item from this slot, skip it
                        if (!clothingComp.Slots.HasFlag(curSlot.SlotFlags) || deleted)
                            continue;

                        // #Misfits Add - a Belt or Bags tab pick takes its tab's slot and no other. The job's item
                        // there is carried instead (the server stashes it in worn storage or a hand), never deleted,
                        // so a job belt or bag keeps its contents.
                        if (tabSlot != SlotFlags.NONE)
                        {
                            if ((curSlot.SlotFlags & tabSlot) == 0)
                                continue;

                            slot = curSlot.Name;
                            if (_inventory.TryGetSlotEntity(uid, curSlot.Name, out var jobItem)
                                && !spawned.Contains(jobItem.Value)
                                && _inventory.TryUnequip(uid, curSlot.Name, out var removed, silent: true, force: true))
                                failedLoadouts.Add(removed.Value);
                            break;
                        }

                        slot = curSlot.Name;

                        // If the loadout is exclusive delete the equipped item
                        // #Misfits Change - a wear-slot pick always replaces the job's item there
                        if (loadoutProto.Exclusive || (curSlot.SlotFlags & LoadoutWearSlots.Worn) != 0)
                        {
                            // Get the item in the slot
                            // #Misfits Change - never delete an item this same loadout just equipped
                            if (!_inventory.TryGetSlotEntity(uid, curSlot.Name, out var slotItem)
                                || spawned.Contains(slotItem.Value))
                                continue;

                            EntityManager.DeleteEntity(slotItem.Value);
                            deleted = true;
                        }
                    }
                }

                // Color it
                if (loadout.CustomColorTint != null)
                {
                    EnsureComp<AppearanceComponent>(item);
                    EnsureComp<PaintedComponent>(item, out var paint);
                    paint.Color = Color.FromHex(loadout.CustomColorTint);
                    paint.Enabled = true;
                    _appearance.TryGetData(item, PaintVisuals.Painted, out bool data);
                    _appearance.SetData(item, PaintVisuals.Painted, !data);
                }

                // Equip the loadout
                if (!_inventory.TryEquip(uid, item, slot, true, !string.IsNullOrEmpty(slot), true))
                    failedLoadouts.Add(item);

                i++;
            }
        }

        // Return a list of items that couldn't be equipped so the server can handle it if it wants
        // The server has more information about the inventory system than the client does and the client doesn't need to put loadouts in backpacks
        return (failedLoadouts, allLoadouts);
    }
}

[Serializable, NetSerializable, ImplicitDataDefinitionForInheritors]
public abstract partial class Loadout
{
    [DataField] public string LoadoutName { get; set; }
    [DataField] public string? CustomName { get; set; }
    [DataField] public string? CustomDescription { get; set; }
    [DataField] public string? CustomColorTint { get; set; }
    [DataField] public bool? CustomHeirloom { get; set; }

    protected Loadout(
        string loadoutName,
        string? customName = null,
        string? customDescription = null,
        string? customColorTint = null,
        bool? customHeirloom = null
    )
    {
        LoadoutName = loadoutName;
        CustomName = customName;
        CustomDescription = customDescription;
        CustomColorTint = customColorTint;
        CustomHeirloom = customHeirloom;
    }
}

[Serializable, NetSerializable]
public sealed partial class LoadoutPreference : Loadout
{
    [DataField] public bool Selected;

    public LoadoutPreference(
        string loadoutName,
        string? customName = null,
        string? customDescription = null,
        string? customColorTint = null,
        bool? customHeirloom = null
    ) : base(loadoutName, customName, customDescription, customColorTint, customHeirloom) { }
}
