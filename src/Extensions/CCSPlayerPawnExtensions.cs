/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using SwiftlyS2.Shared.SchemaDefinitions;

namespace InventorySimulator;

public static class CCSPlayerPawnExtensions
{
    extension(CCSPlayerPawn self)
    {
        public bool IsAbleToApplySpray(IntPtr ptr = 0)
        {
            return Natives.CCSPlayerPawn_IsAbleToApplySpray.Call(self.Address, ptr, 0, 0)
                == nint.Zero;
        }

        public void SetModelFromLoadout()
        {
            Natives.CCSPlayerPawn_SetModelFromLoadout.Call(self.Address);
        }

        public void SetModelFromClass()
        {
            Natives.CCSPlayerPawn_SetModelFromClass.Call(self.Address);
        }

        public void RefreshGloves()
        {
            self.ItemServices?.GiveDefaultWearables();
        }

        public void SyncGlovesBodygroup()
        {
            self.SetBodygroupByName("first_or_third_person", self.EconGloves.Initialized ? 1 : 0);
        }
    }
}
