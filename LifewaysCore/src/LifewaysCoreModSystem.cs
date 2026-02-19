using HarmonyLib;
using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace LifewaysCore
{
    public class LifewaysCoreModSystem : ModSystem
    {
        private static Harmony? harmony;

        // Called on server and client
        // Useful for registering block/entity classes on both sides
        public override void Start(ICoreAPI api)
        {
            RegisterBlocks(api);
            RegisterBlockEntities(api);
            RegisterBlockBehaviors(api);
            RegisterCollectibleBehaviors(api);

            if (harmony is null) {
                harmony = new Harmony(Mod.Info.ModID);
                harmony.PatchAll(Assembly.GetExecutingAssembly());
            }
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            
        }

        public override void StartClientSide(ICoreClientAPI api)
        {
            
        }

        public override void Dispose() {
            harmony?.UnpatchAll(Mod.Info.ModID);

            base.Dispose();
        }

        public void RegisterBlocks(ICoreAPI api) {
            api.RegisterBlockClass("LifewaysCore.BlockWetMill", typeof(BlockWetMill));
        }

        public void RegisterBlockEntities(ICoreAPI api) {
            api.RegisterBlockEntityClass("LifewaysCore.WetMill", typeof (BlockEntityWetMill));
        }

        public void RegisterBlockBehaviors(ICoreAPI api) {
            api.RegisterBlockBehaviorClass("LifewaysCore.CeilingAttachable", typeof(BlockBehaviorCeilingAttachable));
        }

        public void RegisterCollectibleBehaviors(ICoreAPI api) {
            api.RegisterCollectibleBehaviorClass("LifewaysCore.HandProcessable", typeof(CollectibleBehaviorHandProcessable));
            api.RegisterCollectibleBehaviorClass("LifewaysCore.CarryOverFreshnessOnTransition", typeof(CollectibleBehaviorCarryOverFreshnessOnTransition));
        }
    }
}
