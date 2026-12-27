using System;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Parts;

internal static class EquipmentRoster
{
    internal static List<UnitEntityData> Collect(Player player, List<UnitEntityData> units, HashSet<UnitEntityData> seen, out int activeCount)
    {
        activeCount = 0;
        units.Clear();
        seen.Clear();
        if (player == null)
        {
            return units;
        }
        try
        {
            AddList(player.PartyAndPets);
        }
        catch (Exception)
        {
            try
            {
                AddList(player.Party);
            }
            catch (Exception)
            {
            }
        }
        // Active members are the prefix of the deduplicated roster. Keep their order for aura ties.
        activeCount = units.Count;
        try
        {
            AddList(player.AllCharacters);
        }
        catch (Exception)
        {
        }
        return units;
        void AddList(List<UnitEntityData> src)
        {
            if (src != null)
            {
                for (int i = 0; i < src.Count; i++)
                {
                    UnitEntityData unitEntityData = src[i];
                    if (!(unitEntityData == null) && unitEntityData.Descriptor != null)
                    {
                        UnitEntityData unitEntityData2 = unitEntityData.Master ?? unitEntityData;
                        UnitPartCompanion unitPartCompanion = unitEntityData2.Get<UnitPartCompanion>();
                        if ((unitPartCompanion == null || unitPartCompanion.State != CompanionState.ExCompanion) && (unitEntityData.IsPlayerFaction || unitEntityData2.IsPlayerFaction) && seen.Add(unitEntityData))
                        {
                            units.Add(unitEntityData);
                        }
                    }
                }
            }
        }
    }

    internal static ItemEntity GetBodySlotItem(UnitBody body, int index)
    {
        if (body == null)
        {
            return null;
        }
        switch (index)
        {
            case 0:
                return body.PrimaryHand?.MaybeItem;
            case 1:
                return body.SecondaryHand?.MaybeItem;
            case 2:
                return body.SecondaryHand?.MaybeShield;
            case 3:
                return body.Armor?.MaybeItem;
            case 4:
                return body.Shirt?.MaybeItem;
            case 5:
                return body.Belt?.MaybeItem;
            case 6:
                return body.Head?.MaybeItem;
            case 7:
                return body.Glasses?.MaybeItem;
            case 8:
                return body.Feet?.MaybeItem;
            case 9:
                return body.Gloves?.MaybeItem;
            case 10:
                return body.Neck?.MaybeItem;
            case 11:
                return body.Ring1?.MaybeItem;
            case 12:
                return body.Ring2?.MaybeItem;
            case 13:
                return body.Wrist?.MaybeItem;
            case 14:
                return body.Shoulders?.MaybeItem;
            case 15:
            case 16:
            case 17:
            case 18:
            case 19:
                {
                    UsableSlot[] quickSlots = body.QuickSlots;
                    int num = index - 15;
                    if (quickSlots == null || num >= quickSlots.Length)
                    {
                        return null;
                    }
                    return quickSlots[num]?.MaybeItem;
                }
            default:
                return null;
        }
    }

}

internal sealed class TrackedModifier
{
    public ModifiableValue Stat;

    public ModifiableValue.Modifier Mod;

    public DateTime? ExpireGameTime;

    public string Tag;
}

internal static class TemporaryHealth
{
    internal static TimeSpan Duration(string tag) =>
        tag == "Evernight" ? TimeSpan.FromSeconds(6) :
        tag == "Sanctum" ? TimeSpan.FromMinutes(1) :
        TimeSpan.FromHours(tag == "Lich4pcShield" ? 24 : 1);

    internal static bool Renew(List<TrackedModifier> modifiers, string tag, int amount, int remaining, TimeSpan now)
    {
        if (remaining < amount) return false;
        foreach (var entry in modifiers)
        {
            if (entry.Tag != tag || entry.Mod == null || entry.Mod.AppliedTo == null ||
                entry.Mod.ModValue < amount) continue;
            entry.ExpireGameTime = new DateTime((now + Duration(tag)).Ticks);
            return true;
        }
        return false;
    }
}
