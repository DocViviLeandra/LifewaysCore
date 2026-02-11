using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;
using Vintagestory.GameContent.Mechanics;

namespace LifewaysCore {
    internal class BlockWetMill : BlockMPBase {

        // TODO: Demand the spout side be clear?
        public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode) {
            bool ok = base.TryPlaceBlock(world, byPlayer, itemstack, blockSel, ref failureCode);

            if (ok) {
                if (!tryConnect(world, byPlayer, blockSel.Position, BlockFacing.UP)) {
                    tryConnect(world, byPlayer, blockSel.Position, BlockFacing.DOWN);
                }
            }

            return ok;
        }

        // TODO: The typo here is corrected in 1.22
        public override bool DoParticalSelection(IWorldAccessor world, BlockPos pos) {
            return true;
        }

        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel) {
            if (blockSel != null && !world.Claims.TryAccess(byPlayer, blockSel.Position, EnumBlockAccessFlags.Use)) {
                return false;
            }

            BlockEntityWetMill beWetMill = world.BlockAccessor.GetBlockEntity(blockSel.Position) as BlockEntityWetMill;

            if (beWetMill != null && beWetMill.CanGrind() && (blockSel.SelectionBoxIndex == 1 || beWetMill.Inventory.openedByPlayerGUIds.Contains(byPlayer.PlayerUID))) {
                beWetMill.SetPlayerGrinding(byPlayer, true);
                return true;
            }

            return base.OnBlockInteractStart(world, byPlayer, blockSel);
        }

        public override bool OnBlockInteractStep(float secondsUsed, IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel) {
            BlockEntityWetMill beWetMill = world.BlockAccessor.GetBlockEntity(blockSel.Position) as BlockEntityWetMill;

            if (beWetMill != null && (blockSel.SelectionBoxIndex == 1 || beWetMill.Inventory.openedByPlayerGUIds.Contains(byPlayer.PlayerUID))) {
                beWetMill.IsGrinding(byPlayer);
                return beWetMill.CanGrind();
            }

            return false;
        }

        public override void OnBlockInteractStop(float secondsUsed, IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel) {
            BlockEntityWetMill beWetMill = world.BlockAccessor.GetBlockEntity(blockSel.Position) as BlockEntityWetMill;
            if (beWetMill != null) {
                beWetMill.SetPlayerGrinding(byPlayer, false);
            }
        }

        public override bool OnBlockInteractCancel(float secondsUsed, IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel, EnumItemUseCancelReason cancelReason) {
            BlockEntityWetMill beWetMill = world.BlockAccessor.GetBlockEntity(blockSel.Position) as BlockEntityWetMill;
            if (beWetMill != null) {
                beWetMill.SetPlayerGrinding(byPlayer, false);
            }

            return true;
        }

        public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer) {
            if (selection.SelectionBoxIndex == 0) {
                return new WorldInteraction[] {
                    new WorldInteraction()
                    {
                        ActionLangCode = "lifewayscore:blockhelp-wetmill-addremoveitems",
                        MouseButton = EnumMouseButton.Right
                    }
                }.Append(base.GetPlacedBlockInteractionHelp(world, selection, forPlayer));
            } else {
                return new WorldInteraction[] {
                    new WorldInteraction()
                    {
                        ActionLangCode = "lifewayscore:blockhelp-wetmill-grind",
                        MouseButton = EnumMouseButton.Right,
                        ShouldApply = (wi, bs, es) => {
                            BlockEntityWetMill beWetMill = world.BlockAccessor.GetBlockEntity(bs.Position) as BlockEntityWetMill;
                            return beWetMill != null && beWetMill.CanGrind();
                        }
                    }
                }.Append(base.GetPlacedBlockInteractionHelp(world, selection, forPlayer));
            }
        }

        public override void DidConnectAt(IWorldAccessor world, BlockPos pos, BlockFacing face) {

        }

        // TODO: This gains a `BlockMPBase forBlock` argument in 1.22
        public override bool HasMechPowerConnectorAt(IWorldAccessor world, BlockPos pos, BlockFacing face) {
            return face == BlockFacing.UP || face == BlockFacing.DOWN;
        }


        // TODO: isRotationReversed -> IsRotationReversed in 1.22
        public override void OnEntityCollide(IWorldAccessor world, Entity entity, BlockPos pos, BlockFacing facing, Vec3d collideSpeed, bool isImpact) {
            base.OnEntityCollide(world, entity, pos, facing, collideSpeed, isImpact);

            if (facing == BlockFacing.UP) {

                if (entity.World.Side == EnumAppSide.Server) {
                    float frameTime = GlobalConstants.PhysicsFrameTime;
                    var mpc = GetBEBehavior<BEBehaviorMPConsumer>(pos);
                    if (mpc != null) {
                        entity.Pos.Yaw += frameTime * mpc.TrueSpeed * 2.5f * (mpc.isRotationReversed() ? -1 : 1);
                    }
                } else {
                    float frameTime = GlobalConstants.PhysicsFrameTime;
                    var mpc = GetBEBehavior<BEBehaviorMPConsumer>(pos);
                    var capi = api as ICoreClientAPI;
                    if (capi.World.Player.Entity.EntityId == entity.EntityId) {
                        var sign = mpc.isRotationReversed() ? -1 : 1;
                        if (capi.World.Player.CameraMode != EnumCameraMode.Overhead) {
                            capi.Input.MouseYaw += frameTime * mpc.TrueSpeed * 2.5f * sign;
                        }
                        capi.World.Player.Entity.BodyYaw += frameTime * mpc.TrueSpeed * 2.5f * sign;
                        capi.World.Player.Entity.WalkYaw += frameTime * mpc.TrueSpeed * 2.5f * sign;
                        capi.World.Player.Entity.Pos.Yaw += frameTime * mpc.TrueSpeed * 2.5f * sign;
                    }
                }
            }
        }


    }
}
