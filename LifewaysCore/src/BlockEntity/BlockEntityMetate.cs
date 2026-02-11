using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ConstrainedExecution;
using System.Text;
using System.Threading.Tasks;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

/*
namespace LifewaysCore
{
    public class BlockEntityMetate : BlockEntityContainer
    {
        static SimpleParticleProperties flourParticles;
        static SimpleParticleProperties flourDustParticles;

        static BlockEntityMetate() {
            // 1..20 per tick
            flourParticles = new SimpleParticleProperties(1, 3, ColorUtil.ToRgba(40, 220, 220, 220), new Vec3d(), new Vec3d(), new Vec3f(-0.25f, -0.25f, -0.25f), new Vec3f(-0.25f, -0.25f, -0.25f), 1, 1, 0.1f, 0.3f, EnumParticleModel.Quad);
            flourParticles.AddPos.Set(1 + 2 / 32f, 0, 1 + 2 / 32f);
            flourParticles.AddQuantity = 20;
            flourParticles.MinVelocity.Set(-0.25f, 0, -0.25f);
            flourParticles.AddVelocity.Set(0.5f, 1, 0.5f);
            flourParticles.WithTerrainCollision = true;
            flourParticles.ParticleModel = EnumParticleModel.Cube;
            flourParticles.LifeLength = 1.5f;
            flourParticles.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.QUADRATIC, -0.4f);

            // 1..5 per tick
            flourDustParticles = new SimpleParticleProperties(1, 3, ColorUtil.ToRgba(40, 220, 220, 220), new Vec3d(), new Vec3d(), new Vec3f(-0.25f, -0.25f, -0.25f), new Vec3f(0.25f, 0.25f, 0.25f), 1, 1, 0.1f, 0.3f, EnumParticleModel.Quad);
            flourDustParticles.AddPos.Set(1 + 2 / 32f, 0, 1 + 2 / 32f);
            flourDustParticles.AddQuantity = 5;
            flourDustParticles.MinVelocity.Set(-0.05f, 0, -0.05f);
            flourDustParticles.AddVelocity.Set(0.1f, 0.2f, 0.1f);
            flourDustParticles.WithTerrainCollision = false;
            flourDustParticles.ParticleModel = EnumParticleModel.Quad;
            flourDustParticles.LifeLength = 1.5f;
            flourDustParticles.SelfPropelled = true;
            flourDustParticles.GravityEffect = 0;
            flourDustParticles.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.QUADRATIC, 0.4f);
            flourDustParticles.OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.QUADRATIC, -16f);
        }

        protected ILoadedSound ambientSound;

        internal InventoryMetate inventory;

        // For how long the current input has been blending
        public float inputBlendTime;
        public float prevInputBlendTime;
        public int CapacityLitres { get; set; }
        public int StackCapacity { get; set; }

        GuiDialogBlockEntityMetate? clientDialog;
        MetateTopRenderer? renderer;

        // Server side only
        Dictionary<string, long> playersBlending = [];
        // Client and serverside
        int quantityPlayersMixing;

        int nowOutputFace;

        #region Getters

        public float BlendSpeed {
            get {
                if (quantityPlayersMixing > 0) return 1f;
                return 0;
            }
        }

        // TODO: Review this method's actual relevance and how it must be altered
        MeshData? metateBaseMesh {
            get {
                Api.ObjectCache.TryGetValue(Block.FirstCodePart() + "-basemesh-" + Block.Variant["color"] + "-" + Block.Variant["material"], out object? value);
                return value as MeshData;
            }
            set => Api.ObjectCache[Block.FirstCodePart() + "-basemesh-" + Block.Variant["color"] + "-" + Block.Variant["material"]] = value;
        }

        #endregion

        #region Config

        public virtual float MaxBlendingTime => 4;
        public override string InventoryClassName => Block.FirstCodePart();
        public virtual string DialogTitle => Lang.Get("lifewayscore:metate");
        public override InventoryBase Inventory => inventory;

        #endregion

        public BlockEntityMetate() {
            inventory = new InventoryMetate(null, null, this);
            inventory.SlotModified += OnSlotModified;
        }

        public override void Initialize(ICoreAPI api) {
            base.Initialize(api);
            CapacityLitres = Block.Attributes?["capacityLitres"]?.AsInt(CapacityLitres) ?? CapacityLitres;
            StackCapacity = Block.Attributes?["maxSlotStackSize"]?.AsInt(24) ?? StackCapacity;
            inventory.LateInitialize(Block.FirstCodePart() + "-" + Pos.X + "/" + Pos.Y + "/" + Pos.Z, api);

            RegisterGameTickListener(Every100ms, 100);
            RegisterGameTickListener(Every500ms, 500);

            if (api is ICoreClientAPI capi) {
                ambientSound ??= capi.World.LoadSound(new SoundParams() {
                    Location = new AssetLocation("lifewayscacao:sounds/block/blending.ogg"), // TODO: Make this actually exist
                    ShouldLoop = true,
                    Position = Pos.ToVec3f().Add(0.5f, 0.25f, 0.5f),
                    DisposeOnFinish = false,
                    Volume = 0.75f
                });

                renderer = new(capi, Pos, GenMesh("top") ?? new()) { };

                capi.Event.RegisterRenderer(renderer, EnumRenderStage.Opaque, Block.FirstCodePart());

                metateBaseMesh ??= GenMesh("base");
                metateTopMesh ??= GenMesh("top");
            }
        }

        public override void CreateBehaviors(Block block, IWorldAccessor worldForResolve) => base.CreateBehaviors(block, worldForResolve);

        private void Every100ms(float dt) {
            float blendSpeed = BlendSpeed;

            if (Api.Side == EnumAppSide.Client) {
                return; // Only tick on server
            }

            // Use up fuel; relevant?
            if (CanBlend && blendSpeed > 0) {
                inputBlendTime = dt * blendSpeed;

                if (inputBlendTime >= MaxBlendingTime) {
                    blendInput();
                    inputBlendTime = 0;
                }

                MarkDirty();
            }
        }

        private void blendInput() {
            BlendingRecipe? brecipe = GetMatchingBlendingRecipe(Api.World, IngredStacks);
            if (brecipe == null) return;

            ItemStack? blendedStack = null;
            int servings = 0;
            ItemStack[] stacks = IngredStacks;
            
        }
    }
}
*/