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
    /// Uses the code "LifewaysCore.PreservePerishTime".
    /// </summary>
    /// <example>
    /// <code lang = "json">
    /// "behaviors": [
    ///     {
    ///         "name": "LifewaysCore.PreservePerishTime",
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
            api.Logger.Debug($"New Stack: {newStack}");

            if ( newStack != null) {
                handling = EnumHandling.PreventDefault;

                TransitionableProperties[] transProps = newStack.Collectible.GetTransitionableProperties(api.World, newStack, null);
                // For 1.22:
                // TransitionableProperties? perishProps = props?.FirstOrDefault(p => p.Type == EnumTransitionType.Perish);
                TransitionableProperties? perishProps = transProps != null && transProps.Length > 0 ? transProps[0] : null;


                CollectibleObject.CarryOverFreshness(api, slot, newStack, perishProps);
            }

            return newStack;
        }


    }
}
