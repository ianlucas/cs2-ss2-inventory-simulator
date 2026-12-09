/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using System.Runtime.InteropServices;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace InventorySimulator;

public partial class InventorySimulator
{
    public Natives.CServerSideClientBase_ActivatePlayerDelegate OnActivatePlayer(
        Func<Natives.CServerSideClientBase_ActivatePlayerDelegate> next
    )
    {
        return (thisPtr) =>
        {
            var userid = new CServerSideClientBase(thisPtr).UserID;
            var player = Core.PlayerManager.GetPlayer(userid);
            if (player != null && !player.IsFakeClient && player.Controller != null)
            {
                player.Controller.Revalidate();
                var controllerState = player.Controller.GetState();
                if (controllerState.Inventory == null)
                {
                    controllerState.PostFetchCallback = () =>
                        Core.Scheduler.NextWorldUpdate(() =>
                        {
                            if (player.Controller.IsValid)
                                Natives.CServerSideClientBase_ActivatePlayer.CallOriginal(thisPtr);
                        });
                    if (!controllerState.IsFetching)
                        player.RefreshInventory();
                    return;
                }
            }
            next()(thisPtr);
        };
    }

    public Natives.CCSPlayer_ItemServices_GiveNamedItemDelegate OnGiveNamedItem(
        Func<Natives.CCSPlayer_ItemServices_GiveNamedItemDelegate> next
    )
    {
        return (thisPtr, pchName, a3, pScriptItem, a5, a6) =>
        {
            var designerName = Marshal.PtrToStringUTF8(pchName);
            if (designerName != null && pScriptItem == nint.Zero)
            {
                var itemServices = Core.Memory.ToSchemaClass<CCSPlayer_ItemServices>(thisPtr);
                var controller = itemServices.GetController();
                if (controller?.SteamID != 0 && controller?.InventoryServices != null)
                {
                    var itemDef = SchemaHelper
                        .GetItemSchema()
                        ?.GetItemDefinitionByName(designerName);
                    if (itemDef != null)
                    {
                        var controllerState = controller.GetState();
                        var item = controllerState.Inventory?.GetItemForSlot(
                            controller.TeamNum,
                            itemDef.DefaultLoadoutSlot,
                            itemDef.DefIndex,
                            ConVars.IsFallbackTeam.Value
                        );
                        if (item != null)
                            pScriptItem = controllerState.GetEconItemView(
                                controller.TeamNum,
                                (int)itemDef.DefaultLoadoutSlot,
                                item
                            );
                    }
                }
            }
            return next()(thisPtr, pchName, a3, pScriptItem, a5, a6);
        };
    }

    public Natives.CCSPlayer_ItemServices_GiveDefaultWearablesDelegate OnGiveDefaultWearables(
        Func<Natives.CCSPlayer_ItemServices_GiveDefaultWearablesDelegate> next
    )
    {
        return (thisPtr) =>
        {
            next()(thisPtr);
            var pawn = Core
                .Memory.ToSchemaClass<CCSPlayer_ItemServices>(thisPtr)
                .Pawn?.As<CCSPlayerPawn>();
            if (pawn?.IsValid == true)
                pawn.SyncGlovesBodygroup();
        };
    }

    public Natives.CCSPlayerInventory_GetItemInLoadoutDelegate OnGetItemInLoadout(
        Func<Natives.CCSPlayerInventory_GetItemInLoadoutDelegate> next
    )
    {
        return (thisPtr, team, slot) =>
        {
            // Same as an unequipped slot, the game's base item for pets is empty.
            if (slot == (int)loadout_slot_t.LOADOUT_SLOT_PET && !ConVars.IsPetEnabled.Value)
                return SchemaHelper
                    .GetInventoryManager()
                    .GetBaseItemForTeam((byte)team, (loadout_slot_t)slot);
            var ret = next()(thisPtr, team, slot);
            var inventory = new CCSPlayerInventory(thisPtr);
            if (!inventory.IsValid)
                return ret;
            var itemView = Core.Memory.ToSchemaClass<CEconItemView>(ret);
            if (!itemView.IsValid)
                return ret;
            var player = Core.PlayerManager.GetPlayerFromSteamID(inventory.SOCache.Owner.SteamID);
            if (player == null)
                return ret;
            var controllerState = player.Controller.GetState();
            var def = itemView.ItemDefinitionIndex;
            var loadoutDef = ConVars.IsLoadoutEnabled.Value
                ? controllerState.Inventory?.GetLoadoutDef((byte)team, (loadout_slot_t)slot)
                : null;
            var item = controllerState.Inventory?.GetItemForSlot(
                (byte)team,
                (loadout_slot_t)slot,
                loadoutDef ?? def,
                ConVars.IsFallbackTeam.Value,
                ConVars.MinModels.Value
            );
            // Buying, the buy menu and the spawn weapons all read the weapon from here. The player
            // may have it equipped in another slot of their game loadout, otherwise the game
            // returns this same stock item when a default-equipped weapon has no skin.
            if (item == null && loadoutDef != null && loadoutDef != def)
            {
                var gameItem = inventory.FindWeaponInLoadout((byte)team, loadoutDef.Value);
                if (gameItem != nint.Zero)
                    return gameItem;
                var stockItem = SchemaHelper
                    .GetInventoryManager()
                    .GetReferenceEconItem(loadoutDef.Value);
                return stockItem != nint.Zero ? stockItem : ret;
            }
            if (item != null)
                return controllerState.GetEconItemView(team, slot, item, ret);
            return ret;
        };
    }

    public Natives.CCSChickenManager_ServerGamePostSimulateDelegate OnServerGamePostSimulate(
        Func<Natives.CCSChickenManager_ServerGamePostSimulateDelegate> next
    )
    {
        return (thisPtr, msg) =>
        {
            next()(thisPtr, msg);
            if (
                !ConVars.IsPetFreeRoam.Value
                && !(ConVars.IsPetRespawn.Value && Core.EntitySystem.IsWarmupPeriod())
            )
                return;
            foreach (var player in Core.PlayerManager.GetAllPlayers())
            {
                if (!player.IsValid)
                    continue;
                var chicken = player.Controller.GetPetChicken();
                if (chicken != null && !chicken.CanRoam)
                    chicken.CanRoam = true;
            }
        };
    }
}
