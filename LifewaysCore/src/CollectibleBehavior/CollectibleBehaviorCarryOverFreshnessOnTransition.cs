using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vintagestory.API;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace LifewaysCore {

    /// <summary>
    /// When this item transitions using some mode other than "Perish", it will preserve the time it has spent perishing up to now as a proportion of its perish time (thus, if half the item's perish time had passed, the new item will have half its perish time missing)
    /// Uses the code "LifewaysCore.CarryOverFreshnessOnTransition".
    /// </summary>
    /// <example>
    /// <code lang = "json">
    /// "behaviors": [
    ///     {
    ///         "name": "LifewaysCore.CarryOverFreshnessOnTransition",
    ///     }
    /// ]
    /// </code>
    /// </example>
    [DocumentAsJson]
    public class CollectibleBehaviorCarryOverFreshnessOnTransition : CollectibleBehavior {
        ICoreAPI api;

        public CollectibleBehaviorCarryOverFreshnessOnTransition(CollectibleObject collObj) : base(collObj) { }

        public override void OnLoaded(ICoreAPI api) {
            base.OnLoaded(api);

            this.api = api;
        }

        public override ItemStack OnTransitionNow(ItemSlot slot, TransitionableProperties props, ref EnumHandling handling) {

            if (props.Type == EnumTransitionType.Perish) {
                handling = EnumHandling.PassThrough;
                return base.OnTransitionNow(slot, props, ref handling);
            }

            JsonItemStack jstack = props.TransitionedStack.Clone();
            ItemStack? newStack = jstack.Resolve(api.World, "transitionable properties itemstack") ? jstack.ResolvedItemstack : null;
            newStack.StackSize = (int)Math.Round(slot.Itemstack.StackSize * props.TransitionRatio);

            if (newStack != null) {
                handling = EnumHandling.PreventDefault;

                TransitionableProperties[] transProps = newStack.Collectible.GetTransitionableProperties(api.World, newStack, null);
                TransitionableProperties[] oldTransProps = slot.Itemstack.Collectible.GetTransitionableProperties(api.World, slot.Itemstack, null);
                // For 1.22:
                // TransitionableProperties? perishProps = props?.FirstOrDefault(p => p.Type == EnumTransitionType.Perish);
                TransitionableProperties? perishProps = transProps != null && transProps.Length > 0 ? transProps[0] : null;
                TransitionableProperties? oldPerishProps = oldTransProps != null && oldTransProps.Length > 0 ? oldTransProps[0] : null;

                if (slot.Itemstack.Attributes == null) {
                    slot.Itemstack.Attributes = new TreeAttribute();
                }

                ITreeAttribute? oldTransState = (ITreeAttribute?)slot.Itemstack.Attributes["transitionstate"];
                

                float? freshHours = oldPerishProps?.FreshHours.nextFloat();
                float? transitionHours = oldPerishProps?.TransitionHours.nextFloat();
                float transitionedHours = (oldTransState?["transitionedHours"] as FloatArrayAttribute)?.value[0] ?? 0;

                if (freshHours.HasValue && transitionHours.HasValue) {
                    float portionComplete = transitionedHours / ((float)transitionHours + (float)freshHours);

                    float totalNewHours = (perishProps?.FreshHours.nextFloat() ?? (float)freshHours) + (perishProps?.TransitionHours.nextFloat() ?? (float)transitionHours);

                    newStack.Collectible.SetTransitionState(newStack, EnumTransitionType.Perish, portionComplete * totalNewHours);
                }

                // CollectibleObject.CarryOverFreshness(api, slot, newStack, perishProps);
            }

            return newStack;
        }


    }
}
