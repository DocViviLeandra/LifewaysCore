using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace LifewaysCore
{
    /*
    public class InventoryMetate : InventoryBase, ISlotProvider {
        public static readonly int LiquidContainerSlotIndex = 0;
        public static readonly int OutputSlotIndex = 1;

        public ItemSlotLiquidContainer LiquidContainerSlot => (ItemSlotLiquidContainer)slots[LiquidContainerSlotIndex];
        public ItemSlotOutput OutputSlot => (ItemSlotOutput)slots[OutputSlotIndex];

        public Span<ItemSlot> IngredientSlots {
            get => slots.AsSpan().Slice(2);
        }

        ItemSlot[] slots;
        public ItemSlot[] Slots => slots;

        BlockEntityMetate blockEntityMetate;

        public int InputSlotStackCapacity { get => blockEntityMetate.StackCapacity; }

        public override void LateInitialize(string inventoryID, ICoreAPI api) {
            base.LateInitialize(inventoryID, api);
            foreach (var slot in slots) {
                if (slot is ItemSlotMetate) {
                    slot.MaxSlotStackSize = InputSlotStackCapacity;
                }
            }
        }

        public InventoryMetate(string? inventoryID, ICoreAPI? api, BlockEntityMetate metate) : base(inventoryID, api) {
            // slot 0 = bowl
            // slot 1 = output
            // slots 2-5 = ingredients
            blockEntityMetate = metate;
            slots = GenEmptySlots(6);
        }

        public override int Count => 6;

        public override ItemSlot this[int slotIndex] {
            get => (slotIndex < 0) || (slotIndex >= Count) ? throw new ArgumentOutOfRangeException(nameof(slotIndex)) : slots[slotIndex];
            set {
                if ((slotIndex < 0) || (slotIndex >= Count)) throw new ArgumentOutOfRangeException(nameof(slotIndex));
                else if (value == null) throw new ArgumentNullException(nameof(value));
                else slots[slotIndex] = value;
            }
        }

        public override void FromTreeAttributes(ITreeAttribute tree) {
            slots = SlotsFromTreeAttributes(tree, slots);
            if (Api != null) {
                for ( int i = 2; i < Count; i++ ) {
                    this[i].MaxSlotStackSize = InputSlotStackCapacity;
                    (this[i] as ItemSlotMetate)?.Set(blockEntityMetate, i - 2);
                }
            }
        }

        public override void ToTreeAttributes(ITreeAttribute tree) {
            SlotsToTreeAttributes(slots, tree);
        }

        protected override ItemSlot NewSlot(int i) {
            if (i == LiquidContainerSlotIndex) return new ItemSlotLiquidContainer(this);
            else if (i == OutputSlotIndex) return new ItemSlotOutput(this);
            else return new ItemSlotMetate(this, blockEntityMetate, i - 2);
        }

        public override ItemSlot GetAutoPullFromSlot(BlockFacing atBlockFace) => null;

        public override ItemSlot GetAutoPushIntoSlot(BlockFacing atBlockFace, ItemSlot fromSlot) => null;
    }

    public class ItemSlotMetate : ItemSlot {
        BlockEntityMetate blockEntityMetate;
        int stackNum;

        public ItemSlotMetate(InventoryBase inventory, BlockEntityMetate metate, int itemNumber) : base(inventory) {
            blockEntityMetate = metate;
            stackNum = itemNumber;
        }

        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge) => base.CanTakeFrom(sourceSlot, priority);

        public override bool CanHold(ItemSlot sourceSlot) => base.CanHold(sourceSlot);

        public override bool CanTake() {
            if (!Empty && itemstack.Collectible.IsLiquid()) return false;
            else return base.CanTake();
        }

        protected override void ActivateSlotLeftClick(ItemSlot sourceSlot, ref ItemStackMoveOperation op) {
            if (sourceSlot.Empty) {
                base.ActivateSlotLeftClick(sourceSlot, ref op);
                return;
            }

            IWorldAccessor world = inventory.Api.World;

            // if the source slot item is a liquid source capable of transferring held liquids
            if (sourceSlot.Itemstack.Collectible is ILiquidSource source && source.AllowHeldLiquidTransfer) {
                ItemSlotMetate? metateSlot = inventory[InventoryMetate.OutputSlotIndex] as ItemSlotMetate;

                ItemStack? liquidcontainerbaseContents = source.GetContent(sourceSlot.Itemstack);
                bool stackable = !Empty && Itemstack.Equals(world, liquidcontainerbaseContents, GlobalConstants.IgnoredStackAttributes);

                if ( (Empty || stackable) && liquidcontainerbaseContents != null ) {
                    ItemStack liquidcontainerbaseStack = sourceSlot.Itemstack;

                    var lprops = BlockLiquidContainerBase.GetContainableProps(liquidcontainerbaseContents);
                    float itemsPerLitre = lprops?.ItemsPerLitre ?? 1;

                    float toMoveLitres = op.CtrlDown ? source.TransferSizeLitres : source.CapacityLitres;
                    float curSourceLitres = liquidcontainerbaseContents.StackSize / itemsPerLitre * liquidcontainerbaseStack.StackSize;
                    float curDestLitres = this.StackSize / itemsPerLitre;

                    // Cap by source amount
                    toMoveLitres = Math.Min(toMoveLitres, curSourceLitres);
                    // Cap by target capacity
                    toMoveLitres = Math.Min(toMoveLitres, blockEntityMetate.CapacityLitres - curDestLitres);

                    if (toMoveLitres > 0) {
                        int moveQuantity = (int)(toMoveLitres * itemsPerLitre);
                        ItemStack takenContentStack = source.TryTakeContent(liquidcontainerbaseStack, moveQuantity / liquidcontainerbaseStack.StackSize);

                        takenContentStack.StackSize *= liquidcontainerbaseStack.StackSize;
                        takenContentStack.StackSize += StackSize;

                        itemstack = takenContentStack;
                        MarkDirty();
                        op.MovedQuantity = moveQuantity;

                        // Play liquid move sound
                        var pos = op.ActingPlayer?.Entity?.Pos;
                        if (pos != null) op.World.PlaySoundAt(lprops?.FillSound, pos.X, pos.Y, pos.Z);
                    }

                    MarkDirty();
                    return;
                }

                return;
            }


            // If the source slot item stack is a container - not sure if this is actually used anywhere?
            string? contentItemCode = sourceSlot.Itemstack?.ItemAttributes?["contentItemCode"].AsString();
            if (contentItemCode != null) {
                ItemSlot metateSlot = inventory[InventoryMetate.OutputSlotIndex];
                ItemStack contentStack = new ItemStack(world.GetItem(AssetLocation.Create(contentItemCode, sourceSlot.Itemstack!.Collectible.Code.Domain)));
                bool stackable = !metateSlot.Empty && metateSlot.Itemstack.Equals(world, contentStack, GlobalConstants.IgnoredStackAttributes);

                if ((metateSlot.Empty || stackable) && contentStack != null) {
                    if (stackable) metateSlot.Itemstack.StackSize++;
                    else metateSlot.Itemstack = contentStack;

                    metateSlot.MarkDirty();
                    ItemStack bowlStack = new ItemStack(world.GetBlock(AssetLocation.Create(sourceSlot.Itemstack?.ItemAttributes["emptiedBlockCode"].AsString(), sourceSlot.Itemstack?.Collectible.Code.Domain)));
                    if (sourceSlot.StackSize == 1) {
                        sourceSlot.Itemstack = bowlStack;
                    } else {
                        sourceSlot.Itemstack!.StackSize--;
                        if (!op.ActingPlayer.InventoryManager.TryGiveItemstack(bowlStack)) {
                            world.SpawnItemEntity(bowlStack, op.ActingPlayer.Entity.Pos.XYZ);
                        }
                    }
                    sourceSlot.MarkDirty();
                }

                return;
            }

            if (sourceSlot.Itemstack?.ItemAttributes?["contentItem2BlockCodes"].Exists == true) return;

            base.ActivateSlotLeftClick(sourceSlot, ref op);
        }

        protected override void ActivateSlotRightClick(ItemSlot sourceSlot, ref ItemStackMoveOperation op) {
            ItemSlotMetate? metateSlot = inventory[InventoryMetate.OutputSlotIndex] as ItemSlotMetate;
            IWorldAccessor world = inventory.Api.World;

            BlockLiquidContainerBase? liquidContainerBaseBlock = sourceSlot.Itemstack?.Block as BlockLiquidContainerBase;
            if (sourceSlot.Itemstack?.Collectible is ILiquidSink sink && !Empty && sink.AllowHeldLiquidTransfer) {
                ItemStack metateSlotStack = Itemstack;
                var curTargetLiquidStack = sink.GetContent(sourceSlot.Itemstack);

                bool liquidstackable = curTargetLiquidStack == null || metateSlotStack.Equals(world, curTargetLiquidStack, GlobalConstants.IgnoredStackAttributes);

                if (liquidstackable) {
                    var lprops = BlockLiquidContainerBase.GetContainableProps(metateSlotStack);

                    float curSourceLitres = metateSlotStack.StackSize / (lprops?.ItemsPerLitre ?? 1);
                    float curTargetLitres = sink.GetCurrentLitres(sourceSlot.Itemstack);

                    float toMoveLitres = op.CtrlDown ? sink.TransferSizeLitres : (sink.CapacityLitres - curTargetLitres);

                    toMoveLitres *= sourceSlot.StackSize;
                    toMoveLitres = Math.Min(curSourceLitres, toMoveLitres);

                    if (toMoveLitres > 0) {
                        op.MovedQuantity = sink.TryPutLiquid(sourceSlot.Itemstack, metateSlotStack, toMoveLitres / sourceSlot.StackSize);

                        Itemstack.StackSize -= op.MovedQuantity * sourceSlot.StackSize;
                        if (Itemstack.StackSize <= 0) this.Itemstack = null;
                        MarkDirty();
                        sourceSlot.MarkDirty();

                        var pos = op.ActingPlayer?.Entity?.Pos;
                        if (pos != null) op.World.PlaySoundAt(lprops?.PourSound, pos.X, pos.Y, pos.Z);
                    }
                }

                return;
            }

            if (itemstack != null && sourceSlot.Itemstack?.ItemAttributes?["contentItem2BlockCodes"].Exists == true) {
                string outBlockCode = sourceSlot.Itemstack.ItemAttributes["contentItem2BlockCodes"][itemstack.Collectible.Code.ToShortString()].AsString();
                if (outBlockCode != null) {
                    ItemStack outBlockStack = new ItemStack(world.GetBlock(AssetLocation.Create(outBlockCode, sourceSlot.Itemstack.Collectible.Code.Domain)));

                    if (sourceSlot.StackSize == 1) {
                        sourceSlot.Itemstack = outBlockStack;
                    } else {
                        sourceSlot.Itemstack.StackSize--;
                        if (!op.ActingPlayer.InventoryManager.TryGiveItemstack(outBlockStack)) {
                            world.SpawnItemEntity(outBlockStack, op.ActingPlayer.Entity.Pos.XYZ);
                        }
                    }

                    sourceSlot.MarkDirty();
                    TakeOut(1);
                }

                return;
            }

            base.ActivateSlotRightClick(sourceSlot, ref op);
        }

        public void Set(BlockEntityMetate metate, int num) {
            blockEntityMetate = metate;
            stackNum = num;
        }
    }

    public class ItemSlotLiquidContainer : ItemSlot {

        private int maxContainerCapacityLitres = 0;
        public int MaxContainerCapacityLitres {
            get => maxContainerCapacityLitres;
            set => maxContainerCapacityLitres = value;
        }

        public ItemSlotLiquidContainer(InventoryBase inventory) : base(inventory) {

        }

        public override bool CanHold(ItemSlot slot)
            => slot.Itemstack?.Collectible is BlockLiquidContainerBase blockLiqCont
                && blockLiqCont.AllowHeldLiquidTransfer
                && blockLiqCont.IsTopOpened
                && (maxContainerCapacityLitres == 0 || blockLiqCont.CapacityLitres <= maxContainerCapacityLitres);

        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
            => sourceSlot.Itemstack.Collectible is BlockLiquidContainerBase blockLiqCont
                && blockLiqCont.AllowHeldLiquidTransfer
                && blockLiqCont.IsTopOpened
                && (maxContainerCapacityLitres == 0 || blockLiqCont.CapacityLitres <= maxContainerCapacityLitres)
                && base.CanTakeFrom(sourceSlot, priority);

    }
    */
}
