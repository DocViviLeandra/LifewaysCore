using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace LifewaysCore {

    [HarmonyPatch(typeof(CollectibleBehaviorHandbookTextAndExtraInfo), "addProcessesIntoInfo")]
    public static class GetHandbookProcessesIntoPatch {
        public static bool Prefix(ref bool __result, ICoreClientAPI capi, ActionConsumable<string> openDetailPageFor, ItemStack stack, List<RichTextComponentBase> components, float marginTop, float marginBottom, List<ItemStack> containers, List<ItemStack> fuels, bool haveText) {
            components.AddRange(HandbookInfoExtensions.LifewaysCoreHandProcessesIntoComponents(capi, openDetailPageFor, stack, marginBottom, haveText));
            return true;
        }

    }
}
