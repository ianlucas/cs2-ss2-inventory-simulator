/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using SwiftlyS2.Shared.SchemaDefinitions;

namespace InventorySimulator;

public static class CCSPlayer_ItemServicesExtensions
{
    extension(CCSPlayer_ItemServices self)
    {
        public CCSPlayerController? GetController()
        {
            var pawn = self.Pawn;
            return
                pawn != null
                && pawn.IsValid
                && pawn.Controller.IsValid
                && pawn.Controller.Value != null
                ? pawn.Controller.Value.As<CCSPlayerController>()
                : null;
        }

        public void GiveDefaultWearables()
        {
            Natives.CCSPlayer_ItemServices_GiveDefaultWearables.Call(self.Address);
        }
    }
}
