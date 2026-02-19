using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Vintagestory.GameContent.Mechanics;

namespace LifewaysCore {
    public class BlockEntityWetMill : BlockEntityOpenableContainer {
        static SimpleParticleProperties FlourParticles;
        static SimpleParticleProperties FlourDustParticles;

        static SimpleParticleProperties FlowParticles;

        static BlockEntityWetMill() {
            // 1..20 per tick
            FlourParticles = new SimpleParticleProperties(1, 3, ColorUtil.ToRgba(40, 220, 220, 220), new Vec3d(), new Vec3d(), new Vec3f(-0.25f, -0.25f, -0.25f), new Vec3f(0.25f, 0.25f, 0.25f), 1, 1, 0.1f, 0.3f, EnumParticleModel.Quad);
            FlourParticles.AddPos.Set(24 / 32f, 0, 24 / 32f);
            FlourParticles.AddQuantity = 20;
            FlourParticles.MinVelocity.Set(-0.25f, 0, -0.25f);
            FlourParticles.AddVelocity.Set(0.5f, 1, 0.5f);
            FlourParticles.WithTerrainCollision = true;
            FlourParticles.ParticleModel = EnumParticleModel.Cube;
            FlourParticles.LifeLength = 1.5f;
            FlourParticles.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.QUADRATIC, -0.4f);

            // 1..5 per tick
            FlourDustParticles = new SimpleParticleProperties(1, 3, ColorUtil.ToRgba(40, 220, 220, 220), new Vec3d(), new Vec3d(), new Vec3f(-0.25f, -0.25f, -0.25f), new Vec3f(0.25f, 0.25f, 0.25f), 1, 1, 0.1f, 0.3f, EnumParticleModel.Quad);
            FlourDustParticles.AddPos.Set(1 + 2 / 32f, 0, 1 + 2 / 32f);
            FlourDustParticles.AddQuantity = 5;
            FlourDustParticles.MinVelocity.Set(-0.05f, 0, -0.05f);
            FlourDustParticles.AddVelocity.Set(0.1f, 0.2f, 0.1f);
            FlourDustParticles.WithTerrainCollision = false;
            FlourDustParticles.ParticleModel = EnumParticleModel.Quad;
            FlourDustParticles.LifeLength = 1.5f;
            FlourDustParticles.SelfPropelled = true;
            FlourDustParticles.GravityEffect = 0;
            FlourDustParticles.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.QUADRATIC, 0.4f);
            FlourDustParticles.OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.QUADRATIC, -16f);

            FlowParticles = new SimpleParticleProperties(1, 3, ColorUtil.ToRgba(40, 220, 220, 220), new Vec3d(), new Vec3d(), new Vec3f(-0.25f, -0.25f, -0.25f), new Vec3f(0.25f, 0.25f, 0.25f), 1, 1, 0.1f, 0.3f, EnumParticleModel.Quad);
            FlowParticles.AddPos.Set(8 / 32f, 2 / 32f, 8 / 32f);
            FlowParticles.AddQuantity = 5;
            FlowParticles.MinVelocity.Set(-0.1f, 0, -0.1f);
            FlowParticles.AddVelocity.Set(0.2f, -0.25f, 0.1f);
            FlowParticles.WithTerrainCollision = false;
            FlowParticles.ParticleModel = EnumParticleModel.Cube;
            FlowParticles.LifeLength = 0.25f;
            FlowParticles.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.QUADRATIC, -0.4f);
        }

        protected ILoadedSound ambientSound;
        protected InventoryQuern inventory;
        // For how long the current ore has been grinding
        public float inputGrindTime;
        public float prevInputGrindTime;
        protected GuiDialogBlockEntityQuern clientDialog;
        protected WetMillTopRenderer renderer;
        protected bool automated;
        protected BEBehaviorMPConsumer mpc;
        protected float prevSpeed = float.NaN;
        // Server side only
        protected Dictionary<string, long> playersGrinding = new Dictionary<string, long>();
        // Client and serverside
        protected int quantityPlayersGrinding;

        protected BlockFacing facing;
        protected float yrot;

        #region Getters

        public string MaterialStone {
            get => Block.FirstCodePart(1);
        }

        public BlockFacing SpoutFacing {
            get => facing.Opposite;
        }

        public float GrindSpeed {
            get {
                if (quantityPlayersGrinding > 0) return 1f;
                if (automated && mpc.Network != null) return mpc.TrueSpeed;
                return 0;
            }
        }

        protected MeshData wetMillBaseMesh {
            get {
                Api.ObjectCache.TryGetValue("wetmillbasemesh-" + MaterialStone, out object value);
                return (MeshData)value;
            }
            set => Api.ObjectCache[$"wetmillbasemesh-{MaterialStone}"] = value;
        }

        protected MeshData wetMillTopMesh {
            get {
                Api.ObjectCache.TryGetValue($"wetmilltopmesh-{MaterialStone}", out object value);
                return (MeshData)value;
            }
            set => Api.ObjectCache[$"wetmilltopmesh-{MaterialStone}"] = value;
        }

        #endregion

        #region Config

        public virtual float maxGrindingTime() => 4;

        public override string InventoryClassName {
            get => "wetmill";
        }

        public virtual string DialogTitle {
            get => Lang.Get("WetMill");
        }

        public override InventoryBase Inventory {
            get => inventory;
        }

        #endregion

        public BlockEntityWetMill() {
            inventory = new InventoryQuern(null, null);
            inventory.SlotModified += OnSlotModified;
        }

        public override void Initialize(ICoreAPI api) {
            base.Initialize(api);

            facing = BlockFacing.FromCode(Block.Variant["side"]);
            if (facing == null) { Api.World.BlockAccessor.SetBlock(0, Pos); return; } // deletes itself if it can't figure out what direction it's facing.
            else {
                yrot = Api.World.BlockAccessor.GetBlock(Pos).Shape.rotateY * GameMath.DEG2RAD;
            }

            inventory.LateInitialize($"wetmill-{Pos.X}/{Pos.Y}/{Pos.Z}", api);

            RegisterGameTickListener(Every100ms, 100);
            RegisterGameTickListener(Every500ms, 500);

            if (api.Side == EnumAppSide.Client) {
                renderer = new WetMillTopRenderer(api as ICoreClientAPI, Pos, GenMesh("top"));
                renderer.mechPowerPart = this.mpc;
                if (automated) {
                    renderer.ShouldRender = true;
                    renderer.ShouldRotateAutomated = true;
                }

                (api as ICoreClientAPI).Event.RegisterRenderer(renderer, EnumRenderStage.Opaque, "wetmill");

                if (wetMillBaseMesh == null) {
                    wetMillBaseMesh = GenMesh("base");
                }
                if (wetMillTopMesh == null) {
                    wetMillTopMesh = GenMesh("top");
                }
            }
        }

        public void updateSoundState(bool nowGrinding) {
            if (nowGrinding) startSound();
            else stopSound();
        }

        public void startSound() {
            if (ambientSound == null && Api?.Side == EnumAppSide.Client) {
                ambientSound = (Api as ICoreClientAPI).World.LoadSound(new SoundParams() {
                    Location = new AssetLocation("sounds/block/quern.ogg"),
                    ShouldLoop = true,
                    Position = Pos.ToVec3f().Add(0.5f, 0.25f, 0.5f),
                    DisposeOnFinish = false,
                    Volume = 0.75f
                });

                ambientSound.Start();
            }
        }

        public void stopSound() {
            if (ambientSound != null) {
                ambientSound.Stop();
                ambientSound.Dispose();
                ambientSound = null;
            }
        }

        public override void CreateBehaviors(Block block, IWorldAccessor worldForResolve) {
            base.CreateBehaviors(block, worldForResolve);

            mpc = GetBehavior<BEBehaviorMPConsumer>();
            if (mpc != null) {
                mpc.OnConnected = () => {
                    automated = true;
                    quantityPlayersGrinding = 0;
                    if (renderer != null) {
                        renderer.ShouldRender = true;
                        renderer.ShouldRotateAutomated = true;
                    }
                };

                mpc.OnDisconnected = () => {
                    automated = false;
                    if (renderer != null) {
                        renderer.ShouldRender = false;
                        renderer.ShouldRotateAutomated = false;
                    }
                };
            }
        }

        public void IsGrinding(IPlayer byPlayer) {
            SetPlayerGrinding(byPlayer, true);
        }

        protected void Every100ms(float dt) {
            float grindSpeed = GrindSpeed;

            if (Api.Side == EnumAppSide.Client) {
                if (InputStack != null) {
                    float dustMinQ = 1 * grindSpeed;
                    float dustAddQ = 5 * grindSpeed;
                    float flourPartMinQ = 1 * grindSpeed;
                    float flourPartAddQ = 20 * grindSpeed;
                    float flowMinQ = 1 * grindSpeed;
                    float flowAddQ = 5 * grindSpeed;

                    FlourDustParticles.Color = FlourParticles.Color = FlowParticles.Color = InputStack.Collectible.GetRandomColor(Api as ICoreClientAPI, InputStack);
                    FlourDustParticles.Color &= 0xffffff;
                    FlourDustParticles.Color |= (200 << 24);
                    FlourDustParticles.MinQuantity = dustMinQ;
                    FlourDustParticles.AddQuantity = dustAddQ;
                    FlourDustParticles.MinPos.Set(Pos.X - 2 / 32f, Pos.Y + 1f, Pos.Z - 2 / 32f);
                    FlourDustParticles.MinVelocity.Set(-0.1f, 0, -0.1f);
                    FlourDustParticles.AddVelocity.Set(0.2f, 0.2f, 0.2f);

                    FlourParticles.MinPos.Set(Pos.X + 4 / 32f, Pos.Y + 11 / 16f, Pos.Z + 4 / 32f);
                    FlourParticles.AddQuantity = flourPartAddQ;
                    FlourParticles.MinQuantity = flourPartMinQ;

                    FlowParticles.MinQuantity = flowMinQ;
                    FlowParticles.AddQuantity = flowAddQ;
                    FlowParticles.MinPos.Set(Pos.X + 12 / 32f + (SpoutFacing.Normali.X * 16 / 32f), Pos.Y + 22 / 32f, Pos.Z + 12 / 32f + (SpoutFacing.Normali.Z * 16 / 32f));
                    FlowParticles.MinVelocity.Set(SpoutFacing.Normali.X * 32 / 32f, 1, SpoutFacing.Normali.Z * 32 / 32f);

                    Api.World.SpawnParticles(FlourParticles);
                    Api.World.SpawnParticles(FlourDustParticles);
                    Api.World.SpawnParticles(FlowParticles);
                }

                if (ambientSound != null && automated && mpc.TrueSpeed != prevSpeed) {
                    prevSpeed = mpc.TrueSpeed;
                    ambientSound.SetPitch((0.5f + prevSpeed) * 0.9f);
                    ambientSound.SetVolume(Math.Min(1f, prevSpeed * 3f));
                } else prevSpeed = float.NaN;

                return;
            }

            // Only tick on the server and merely sync to client
            if (CanGrind() && grindSpeed > 0) {
                inputGrindTime += dt * grindSpeed;
                if (inputGrindTime >= maxGrindingTime()) {
                    grindInput();
                    inputGrindTime = 0;
                }

                MarkDirty();
            }
        }

        protected void grindInput() {
            ItemStack grindedStack = InputGrindProps.GroundStack.ResolvedItemstack.Clone();

            // If the stack is a liquid, try to put it in a liquid container!
            if (grindedStack.Collectible.IsLiquid()) {
                var ba = Api.World.BlockAccessor;

                var firstLiquidOutputPos = Pos.AddCopy(SpoutFacing);

                var lprops = BlockLiquidContainerBase.GetContainableProps(grindedStack);
                float itemsPerLitre = lprops?.ItemsPerLitre ?? 1;

                
                if (FindLiquidOutputPos() is BlockPos liquidOutputPos) {

                    int toSpill = grindedStack.StackSize;
                    if (ba.GetBlock(liquidOutputPos) is ILiquidSink blockLS && !(ba.GetBlockEntity(liquidOutputPos) is BlockEntityBarrel beb && beb.Sealed)) {
                        // If the block at the liquid output position is itself an ILiquidSink, and is NOT a barrel that is sealed (unsealed barrels are fine)
                        toSpill = grindedStack.StackSize - blockLS.TryPutLiquid(liquidOutputPos, grindedStack, grindedStack.StackSize / itemsPerLitre);

                    } else if (ba.GetBlockEntity(liquidOutputPos) is BlockEntityGroundStorage begs) {
                        // If the block at the liquid output position is ground storage
                        foreach(ItemStack storedStack in begs.GetNonEmptyContentStacks(false)) {
                            // Iterate over the things in ground storage to find the first suitable one
                            if (storedStack.Collectible is ILiquidSink storedLS) {
                                // If the stack it's inspecting is an ILiquidSink
                                int putStacks = storedLS.TryPutLiquid(storedStack, grindedStack, grindedStack.StackSize / itemsPerLitre);
                                toSpill = grindedStack.StackSize - putStacks;
                                if (putStacks != 0) {
                                    begs.MarkDirty();
                                    break;
                                }
                            }
                        }
                    }

                    // Api.World.SpawnCubeParticles(Pos.AddCopy(SpoutFacing).ToVec3d().Add(0.5f, 0.6f, 0.5f), grindedStack, 0.1f, grindedStack.StackSize, velocity: new Vec3f(0, -0.5f, 0));
                    Api.World.PlaySoundAt(lprops?.PourSound ?? "game:sounds/effect/water-pour.ogg", liquidOutputPos.Add(0.5f, 0.5f, 0.5f), 0);
                    Spill(grindedStack, toSpill, liquidOutputPos);
                }
            } else {
                if (OutputSlot.Itemstack == null) {
                    OutputSlot.Itemstack = grindedStack;
                } else {
                    int mergableQuantity = OutputSlot.Itemstack.Collectible.GetMergableQuantity(OutputSlot.Itemstack, grindedStack, EnumMergePriority.AutoMerge);

                    if (mergableQuantity > 0) {
                        OutputSlot.Itemstack.StackSize += grindedStack.StackSize;
                    } else {
                        BlockFacing face = SpoutFacing;
                        Block block = Api.World.BlockAccessor.GetBlock(Pos.AddCopy(face));
                        if (block.Replaceable < 6000) return;
                        var position = Pos.ToVec3d().Add(0.5 + face.Normalf.X * 0.7, 0.75, 0.5 + face.Normalf.Z * 0.7);
                        Api.World.SpawnItemEntity(grindedStack, position, new Vec3d(face.Normalf.X * 0.02f, 0, face.Normalf.Z * 0.02f));
                    }
                }
            }

            InputSlot.TakeOut(1);
            InputSlot.MarkDirty();
            OutputSlot.MarkDirty();
        }

        /// <summary>
        /// Finds a location to output liquids, either into a container or on the ground.
        /// </summary>
        /// <returns>The BlockPos to output to; null if the position it would check is not loaded.</returns>
        protected BlockPos? FindLiquidOutputPos() {
            var ba = Api.World.BlockAccessor;
            var firstPos = Pos.AddCopy(SpoutFacing);

            if (ba.GetChunkAtBlockPos(firstPos) == null) {
                return null;
            }

            BlockPos pos = null;
            for (int y = 0; y >= -1 * Pos.Y; y--) {
                pos = firstPos.AddCopy(0, y, 0);
                if (ba.GetBlock(pos).Id != 0) {
                    return pos;
                }
            }

            return pos;
        }

        private bool Spill(ItemStack spilledStack, int toSpill, BlockPos spillPos) {
            if (toSpill == 0) {
                return false;
            }

            var lprops = BlockLiquidContainerBase.GetContainableProps(spilledStack);

            lprops.WhenSpilled.Stack.Resolve(Api.World, "liquidcontainerbasespill");
            ItemStack stack = lprops.WhenSpilled.Stack.ResolvedItemstack.Clone();
            stack.StackSize = toSpill;

            Api.Logger.Debug($"Stack to be spilled: {stack}");

            Entity spawned = Api.World.SpawnItemEntity(stack, spillPos.ToVec3d().Add(0.5f, 1f, 0.5f));
            Api.Logger.Debug($"Entity Spawned: {spawned}");

            //Api.World.PlaySoundAt(lprops?.PourSound ?? "sounds/effect/water-pour.ogg", spawned.Pos.X, spawned.Pos.Y, spawned.Pos.Z);
            Api.World.SpawnCubeParticles(spawned.Pos.XYZ, spilledStack, 0.75f, toSpill);

            return true;
        }

        // Sync to client every 500ms
        protected void Every500ms(float dt) {
            // TODO: This should be changed when 1.22 comes around
            if (Api.Side == EnumAppSide.Server && (GrindSpeed > 0 || prevInputGrindTime != inputGrindTime) && inventory[0].Itemstack?.Collectible.GrindingProps != null)  //don't spam update packets when empty, as inputGrindTime is irrelevant when empty
            {
                MarkDirty();
            }

            prevInputGrindTime = inputGrindTime;

            foreach (var val in playersGrinding) {
                long ellapsedMs = Api.World.ElapsedMilliseconds;
                if (ellapsedMs - val.Value > 1000) {
                    playersGrinding.Remove(val.Key);
                    break;
                }
            }
        }

        public void SetPlayerGrinding(IPlayer player, bool playerGrinding) {
            if (!automated) {
                if (playerGrinding) {
                    playersGrinding[player.PlayerUID] = Api.World.ElapsedMilliseconds;
                } else {
                    playersGrinding.Remove(player.PlayerUID);
                }

                quantityPlayersGrinding = playersGrinding.Count;
            }

            updateGrindingState();
        }

        bool beforeGrinding;
        void updateGrindingState() {
            if (Api?.World == null) return;

            bool nowGrinding = quantityPlayersGrinding > 0 || (automated && mpc.TrueSpeed > 0f);

            if (nowGrinding != beforeGrinding) {
                if (renderer != null) {
                    renderer.ShouldRotateManual = quantityPlayersGrinding > 0;
                }

                Api.World.BlockAccessor.MarkBlockDirty(Pos, OnRetesselated);

                updateSoundState(nowGrinding);

                if (Api.Side == EnumAppSide.Server) {
                    MarkDirty();
                }
            }

            beforeGrinding = nowGrinding;
        }

        private void OnSlotModified(int slotid) {
            if (Api is ICoreClientAPI) {
                clientDialog.Update(inputGrindTime, maxGrindingTime());
            }

            if (slotid == 0) {
                if (InputSlot.Empty) {
                    inputGrindTime = 0.0f; // reset the progress to 0 if the item is removed.
                }
                MarkDirty();

                if (clientDialog != null && clientDialog.IsOpened()) {
                    clientDialog.SingleComposer.ReCompose();
                }
            }
        }

        private void OnRetesselated() {
            if (renderer == null) return; // Maybe already disposed

            renderer.ShouldRender = quantityPlayersGrinding > 0 || automated;
        }

        internal MeshData GenMesh(string type = "base") {
            Block block = Api.World.BlockAccessor.GetBlock(Pos);
            if (block.BlockId == 0) return null;

            MeshData mesh;
            ITesselatorAPI mesher = ((ICoreClientAPI)Api).Tesselator;

            //Vec3f meshRotation = new Vec3f(0, block.Shape.rotateY, 0);
            mesher.TesselateShape(block, Shape.TryGet(Api, $"lifewayscore:shapes/block/stone/wetmill/{type}.json"), out mesh);

            return mesh;
        }

        public bool CanGrind() {
            GrindingProperties grindProps = InputGrindProps;
            if (grindProps == null) return false;
            return true;
        }

        #region Events

        public override bool OnPlayerRightClick(IPlayer byPlayer, BlockSelection blockSel) {
            if (blockSel.SelectionBoxIndex == 1) return false;

            if (Api.Side == EnumAppSide.Client) {
                toggleInventoryDialogClient(byPlayer, () => {
                    clientDialog = new GuiDialogBlockEntityQuern(DialogTitle, Inventory, Pos, Api as ICoreClientAPI);
                    clientDialog.Update(inputGrindTime, maxGrindingTime());
                    return clientDialog;
                });
            }

            return true;
        }

        public override void OnReceivedClientPacket(IPlayer player, int packetid, byte[] data) {
            base.OnReceivedClientPacket(player, packetid, data);
        }

        public override void OnReceivedServerPacket(int packetid, byte[] data) {
            base.OnReceivedServerPacket(packetid, data);

            if (packetid == (int)EnumBlockEntityPacketId.Close) {
                (Api.World as IClientWorldAccessor).Player.InventoryManager.CloseInventory(Inventory);
                invDialog?.TryClose();
                invDialog?.Dispose();
                invDialog = null;
            }
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving) {
            base.FromTreeAttributes(tree, worldForResolving);
            Inventory.FromTreeAttributes(tree.GetTreeAttribute("inventory"));

            if (Api != null) {
                Inventory.AfterBlocksLoaded(Api.World);
            }

            inputGrindTime = tree.GetFloat("inputGrindTime");

            if (worldForResolving.Side == EnumAppSide.Client) {
                List<int> clientIds = new List<int>((tree["clientIdsGrinding"] as IntArrayAttribute).value);

                quantityPlayersGrinding = clientIds.Count;

                string[] playeruids = playersGrinding.Keys.ToArray();

                foreach (var uid in playeruids) {
                    IPlayer plr = Api.World.PlayerByUid(uid);

                    if (!clientIds.Contains(plr.ClientId)) {
                        playersGrinding.Remove(uid);
                    } else {
                        clientIds.Remove(plr.ClientId);
                    }
                }

                for (int i = 0; i < clientIds.Count; i++) {
                    IPlayer plr = worldForResolving.AllPlayers.FirstOrDefault(p => p.ClientId == clientIds[i]);
                    if (plr != null) playersGrinding.Add(plr.PlayerUID, worldForResolving.ElapsedMilliseconds);
                }

                updateGrindingState();
            }


            if (Api?.Side == EnumAppSide.Client && clientDialog != null) {
                clientDialog.Update(inputGrindTime, maxGrindingTime());
            }
        }

        public override void ToTreeAttributes(ITreeAttribute tree) {
            base.ToTreeAttributes(tree);
            ITreeAttribute invtree = new TreeAttribute();
            Inventory.ToTreeAttributes(invtree);
            tree["inventory"] = invtree;

            tree.SetFloat("inputGrindTime", inputGrindTime);
            List<int> vals = new List<int>();
            foreach (var val in playersGrinding) {
                IPlayer plr = Api.World.PlayerByUid(val.Key);
                if (plr == null) continue;
                vals.Add(plr.ClientId);
            }

            tree["clientIdsGrinding"] = new IntArrayAttribute(vals.ToArray());
        }

        public override void OnBlockRemoved() {
            base.OnBlockRemoved();

            if (ambientSound != null) {
                ambientSound.Stop();
                ambientSound.Dispose();
            }

            clientDialog?.TryClose();

            renderer?.Dispose();
            renderer = null;
        }

        ~BlockEntityWetMill() {
            if (ambientSound != null) ambientSound.Dispose();
        }

        #endregion

        #region Helper getters

        public ItemSlot InputSlot { get => inventory[0]; }

        public ItemSlot OutputSlot { get => inventory[1]; }

        public ItemStack InputStack {
            get => inventory[0].Itemstack;
            set { inventory[0].Itemstack = value; inventory[1].MarkDirty(); }
        }

        public ItemStack OutputStack {
            get => inventory[1].Itemstack;
            set { inventory[1].Itemstack = value; inventory[1].MarkDirty(); }
        }

        public GrindingProperties InputGrindProps {
            get {
                ItemSlot slot = inventory[0];
                if (slot.Itemstack == null) return null;
                return slot.Itemstack.Collectible.GrindingProps;
            }
        }

        #endregion

        public override void OnStoreCollectibleMappings(Dictionary<int, AssetLocation> blockIdMapping, Dictionary<int, AssetLocation> itemIdMapping) {
            foreach (var slot in Inventory) {
                if (slot.Itemstack == null) continue;
                if (slot.Itemstack.Class == EnumItemClass.Item) {
                    itemIdMapping[slot.Itemstack.Item.Id] = slot.Itemstack.Item.Code;
                } else {
                    blockIdMapping[slot.Itemstack.Block.BlockId] = slot.Itemstack.Block.Code;
                }
                slot.Itemstack?.Collectible.OnStoreCollectibleMappings(Api.World, slot, blockIdMapping, itemIdMapping);
            }
        }

        public override void OnLoadCollectibleMappings(IWorldAccessor worldForResolve, Dictionary<int, AssetLocation> oldBlockIdMapping, Dictionary<int, AssetLocation> oldItemIdMapping, int schematicSeed, bool resolveImports) {
            foreach (var slot in Inventory) {
                if (slot.Itemstack == null) continue;
                if (!slot.Itemstack.FixMapping(oldBlockIdMapping, oldItemIdMapping, worldForResolve)) {
                    slot.Itemstack = null;
                }
                slot.Itemstack?.Collectible.OnLoadCollectibleMappings(worldForResolve, slot, oldBlockIdMapping, oldItemIdMapping, resolveImports);
            }
        }

        public override bool OnTesselation(ITerrainMeshPool mesher, ITesselatorAPI tesselator) {
            if (Block == null) return false;

            mesher.AddMeshData(this.wetMillBaseMesh.Clone()
                .Rotate(new Vec3f(0.5f, 0.5f, 0.5f), 0, yrot, 0));
            if (quantityPlayersGrinding == 0 && !automated) {
                mesher.AddMeshData(
                    this.wetMillTopMesh.Clone()
                    .Rotate(new Vec3f(0.5f, 0.5f, 0.5f), 0, renderer.AngleRad, 0)
                    .Translate(0 / 16f, 11 / 16f, 0 / 16f)
                );
            }


            return true;
        }

        public override void OnBlockUnloaded() {
            base.OnBlockUnloaded();

            renderer?.Dispose();

            if (ambientSound != null) {
                ambientSound.Stop();
                ambientSound.Dispose();
                ambientSound = null;
            }
        }
    }
}
