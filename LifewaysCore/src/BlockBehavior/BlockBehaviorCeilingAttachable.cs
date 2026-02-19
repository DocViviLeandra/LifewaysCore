using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vintagestory.API;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace LifewaysCore {

    /// <summary>
    /// Allows a block to be attached to the bottom of another block, and only the bottom, to represent things meant to hang from the ceiling.
    /// Uses the code "LifewaysCore.CeilingAttachable".
    /// </summary>
    /// <example>
    /// <code lang = "json">
    /// "behaviors": [
    ///     {
    ///         "name": "LifewaysCore.CeilingAttachable",
    ///     }
    /// ]
    /// </code>
    /// </example>
    [DocumentAsJson]
    public class BlockBehaviorCeilingAttachable : BlockBehavior {
        public BlockBehaviorCeilingAttachable(Block block) : base(block) { }

        public override void Initialize(JsonObject properties) => base.Initialize(properties);

        public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref EnumHandling handling, ref string failureCode) {
            handling = EnumHandling.PreventDefault;

            // Prefer selected block face
            if (TryAttachTo(world, byPlayer, blockSel.Position, blockSel.HitPosition, blockSel.Face, itemstack)) return true;

            // Otherwise attach to whatever happens to be above
            if (TryAttachTo(world, byPlayer, blockSel.Position, blockSel.HitPosition, BlockFacing.DOWN, itemstack)) return true;

            failureCode = "requireattachable";

            return false;
        }

        public override void OnNeighbourBlockChange(IWorldAccessor world, BlockPos pos, BlockPos neibpos, ref EnumHandling handling) {
            handling = EnumHandling.PreventDefault;

            if (!CanStay(world, pos)) world.BlockAccessor.BreakBlock(pos, null);
        }

        bool TryAttachTo(IWorldAccessor world, IPlayer byPlayer, BlockPos blockpos, Vec3d hitPosition, BlockFacing onBlockFace, ItemStack itemStack) {
            if (onBlockFace != BlockFacing.DOWN) return false;

            BlockPos attachingBlockPos = blockpos.AddCopy(onBlockFace.Opposite);
            Block attachingBlock = world.BlockAccessor.GetBlock(world.BlockAccessor.GetBlockId(attachingBlockPos));

            Block hereBlock = world.BlockAccessor.GetBlock(blockpos);

            if (hereBlock.Replaceable >= 6000 && attachingBlock.CanAttachBlockAt(world.BlockAccessor, block, attachingBlockPos, onBlockFace)) {
                block.DoPlaceBlock(world, byPlayer, new BlockSelection() { Position = blockpos, HitPosition = hitPosition, Face = onBlockFace }, itemStack);
                return true;
            }

            return false;
        }

        bool CanStay(IWorldAccessor world, BlockPos pos) {
            BlockFacing facing = BlockFacing.DOWN;
            BlockPos attachingBlockPos = pos.AddCopy(facing.Opposite);
            Block attachedblock = world.BlockAccessor.GetBlock(world.BlockAccessor.GetBlockId(attachingBlockPos));

            return attachedblock.CanAttachBlockAt(world.BlockAccessor, block, attachingBlockPos, facing);
        }
    }
}
