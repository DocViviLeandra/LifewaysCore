using LifewaysCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace LifewaysCore {
    public static class HandbookInfoExtensions {
        
        public static List<RichTextComponentBase> LifewaysCoreHandProcessesIntoComponents(ICoreClientAPI capi, ActionConsumable<string> openDetailPageFor, ItemStack stack, float marginBottom, bool haveText) {
            List<RichTextComponentBase> components = [];
            var collObj = stack.Collectible;
            

            if (collObj.GetBehavior<CollectibleBehaviorHandProcessable>() is CollectibleBehaviorHandProcessable cbhp) {
                CollectibleBehaviorHandbookTextAndExtraInfo.AddHeading(components, capi, "lifewayscore:handbook-handprocess-title", ref haveText);

                foreach (ItemStack resultStack in cbhp.processingResultStacksResolved) {
                    var cmp = new ItemstackTextComponent(capi, resultStack, 40, 10, EnumFloat.Inline, (cs) => openDetailPageFor(GuiHandbookItemStackPage.PageCodeForStack(cs)));
                    cmp.ShowStacksize = true;
                    cmp.PaddingLeft = 2;
                    components.Add(cmp);
                    components.Add(new ClearFloatTextComponent(capi, marginBottom));
                }
            }

            return components;
        }
    }
}
