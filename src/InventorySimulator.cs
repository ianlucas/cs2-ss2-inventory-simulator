/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using SwiftlyS2.Shared;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.Plugins;

namespace InventorySimulator;

[PluginMetadata(
    Id = "InventorySimulator",
    Version = "1.0.0",
    Name = "InventorySimulator",
    Author = "Ian Lucas",
    Description = "Inventory Simulator (inventory.cstrike.app) plugin."
)]
public partial class InventorySimulator(ISwiftlyCore core) : BasePlugin(core)
{
    public override void Load(bool hotReload)
    {
        Runtime.Initialize();
        ConVars.Initialize();
        Core.Event.OnEntityCreated += OnEntityCreated;
        Core.Event.OnEntitySpawned += OnEntitySpawned;
        Core.Event.OnEntityDeleted += OnEntityDeleted;
        Core.Event.OnConVarValueChanged += OnConVarValueChanged;
        Core.Event.OnMapLoad += OnMapLoad;
        Core.GameEvent.HookPost<EventPlayerConnect>(OnPlayerConnect);
        Core.GameEvent.HookPost<EventPlayerConnectFull>(OnPlayerConnectFull);
        Core.GameEvent.HookPost<EventPlayerSpawn>(OnPlayerSpawn);
        Core.GameEvent.HookPre<EventPlayerDeath>(OnPlayerDeathPre);
        Core.GameEvent.HookPre<EventRoundMvp>(OnRoundMvpPre);
        Core.GameEvent.HookPost<EventPlayerDisconnect>(OnPlayerDisconnect);
        _giveNamedItemHookGuid = Natives.CCSPlayer_ItemServices_GiveNamedItem.AddHook(
            OnGiveNamedItem
        );
        _getItemInLoadoutHookGuid = Natives.CCSPlayerInventory_GetItemInLoadout.AddHook(
            OnGetItemInLoadout
        );
        _giveDefaultWearablesHookGuid = Natives.CCSPlayer_ItemServices_GiveDefaultWearables.AddHook(
            OnGiveDefaultWearables
        );
        OnFileChanged();
        OnIsRequireInventoryChanged(ConVars.IsRequireInventory.Value);
        OnIsSprayOnUseChanged(ConVars.IsSprayOnUse.Value);
        OnIsPetImmortalChanged(ConVars.IsPetImmortal.Value);
        OnPetRoamChanged(ConVars.IsPetFreeRoam.Value || ConVars.IsPetRespawn.Value);
    }

    private Guid _giveNamedItemHookGuid;
    private Guid _getItemInLoadoutHookGuid;
    private Guid _giveDefaultWearablesHookGuid;
    private Guid? _activatePlayerHookGuid;
    private Guid? _chickenManagerPostSimulateHookGuid;
    private bool _isProcessUsercmdsHooked = false;
    private bool _isTakeDamageHooked = false;

    public void OnFileChanged()
    {
        if (Inventories.Load())
            foreach (var player in Core.PlayerManager.GetAllPlayers())
                if (Inventories.TryGet(player.SteamID, out var inventory))
                    player.Controller.GetState().Inventory = inventory;
    }

    public void OnUrlChanged(string oldValue, string newValue)
    {
        Api.ResetSuspension();
        if (oldValue == newValue)
            return;
        var isOfficialHost =
            Uri.TryCreate(newValue, UriKind.Absolute, out var uri)
            && uri.Host.Equals("inventory.cstrike.app", StringComparison.OrdinalIgnoreCase);
        if (!isOfficialHost)
        {
            ConVars.IsPublicApiStatTrakIncrement.SetInternal(false);
            ConVars.IsPublicApiSprayConsume.SetInternal(false);
        }
    }

    public void OnIsRequireInventoryChanged(bool value)
    {
        if (value == (_activatePlayerHookGuid != null))
            return;
        if (value)
            _activatePlayerHookGuid = Natives.CServerSideClientBase_ActivatePlayer.AddHook(
                OnActivatePlayer
            );
        else
        {
            Natives.CServerSideClientBase_ActivatePlayer.RemoveHook(
                _activatePlayerHookGuid
                    ?? throw new InvalidOperationException("ActivatePlayer hook not installed.")
            );
            _activatePlayerHookGuid = null;
        }
    }

    public void OnIsLoadoutEnabledChanged()
    {
        foreach (var player in Core.PlayerManager.GetAllPlayers())
            if (player.IsValid && !player.IsFakeClient)
                player.HandleInventoryLoad();
    }

    public void OnIsSprayOnUseChanged(bool value)
    {
        if (value == _isProcessUsercmdsHooked)
            return;
        if (value)
            Core.GameHooks.Controller.ProcessUsercmds.Pre += OnProcessUsercmdsPre;
        else
            Core.GameHooks.Controller.ProcessUsercmds.Pre -= OnProcessUsercmdsPre;
        _isProcessUsercmdsHooked = value;
    }

    public void OnIsPetImmortalChanged(bool value)
    {
        if (value == _isTakeDamageHooked)
            return;
        if (value)
            Core.GameHooks.Entities.TakeDamage.Pre += OnTakeDamagePre;
        else
            Core.GameHooks.Entities.TakeDamage.Pre -= OnTakeDamagePre;
        _isTakeDamageHooked = value;
    }

    public void OnPetRoamChanged(bool value)
    {
        if (value == (_chickenManagerPostSimulateHookGuid != null))
            return;
        if (value)
            _chickenManagerPostSimulateHookGuid =
                Natives.CCSChickenManager_ServerGamePostSimulate.AddHook(OnServerGamePostSimulate);
        else
        {
            Natives.CCSChickenManager_ServerGamePostSimulate.RemoveHook(
                _chickenManagerPostSimulateHookGuid
                    ?? throw new InvalidOperationException(
                        "ServerGamePostSimulate hook not installed."
                    )
            );
            _chickenManagerPostSimulateHookGuid = null;
        }
    }

    public override void Unload()
    {
        Natives.CCSPlayer_ItemServices_GiveNamedItem.RemoveHook(_giveNamedItemHookGuid);
        Natives.CCSPlayerInventory_GetItemInLoadout.RemoveHook(_getItemInLoadoutHookGuid);
        Natives.CCSPlayer_ItemServices_GiveDefaultWearables.RemoveHook(
            _giveDefaultWearablesHookGuid
        );
        OnIsRequireInventoryChanged(false);
        OnIsSprayOnUseChanged(false);
        OnIsPetImmortalChanged(false);
        OnPetRoamChanged(false);
        CCSPlayerControllerState.ClearAllEconItemView();
    }
}
