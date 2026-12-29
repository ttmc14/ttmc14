using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client.Interactable.Components
{
    /// <summary>
    /// Tracks the outline shader used while the pointer hovers over the entity.
    /// </summary>
    [RegisterComponent]
    public sealed partial class InteractionOutlineComponent : Component
    {
        private const string PostShaderId = "interaction-outline";
        private const float DefaultWidth = 1;
        private static readonly ProtoId<ShaderPrototype> ShaderInRange = "SelectionOutlineInrange";
        private static readonly ProtoId<ShaderPrototype> ShaderOutOfRange = "SelectionOutline";

        [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
        [Dependency] private readonly IEntityManager _entMan = default!;

        [ViewVariables(VVAccess.ReadWrite)]
        private bool _inRange;

        [ViewVariables(VVAccess.ReadWrite)]
        private ShaderInstance? _shader;

        [ViewVariables(VVAccess.ReadWrite)]
        private int _lastRenderScale;

        /// <summary>
        /// Attaches an outline to a hovered sprite if it has no active post-shaders.
        /// </summary>
        public void OnMouseEnter(EntityUid uid, bool inInteractionRange, int renderScale)
        {
            if (!_entMan.TryGetComponent(uid, out SpriteComponent? sprite))
                return;

            var sprites = _entMan.System<SpriteSystem>();
            if (sprites.GetPostShaders(sprite).Count != 0)
                return;

            SetOutline(sprites, sprite, inInteractionRange, renderScale);
        }

        /// <summary>
        /// Detaches and releases the hover outline.
        /// </summary>
        public void OnMouseLeave(EntityUid uid)
        {
            var shader = _shader;
            if (shader is null)
                return;

            if (_entMan.TryGetComponent(uid, out SpriteComponent? sprite))
            {
                _entMan.System<SpriteSystem>().RemovePostShader(sprite, PostShaderId);
                sprite.RenderOrder = 0;
            }

            shader.Dispose();
            _shader = null;
        }

        /// <summary>
        /// Updates the active outline for a new interaction range or render scale.
        /// </summary>
        public void UpdateInRange(EntityUid uid, bool inInteractionRange, int renderScale)
        {
            if (_shader is null || (inInteractionRange == _inRange && renderScale == _lastRenderScale) ||
                !_entMan.TryGetComponent(uid, out SpriteComponent? sprite))
                return;

            var sprites = _entMan.System<SpriteSystem>();
            if (sprites.HasPostShader(sprite, PostShaderId))
            {
                SetOutline(sprites, sprite, inInteractionRange, renderScale);
            }
        }

        private void SetOutline(SpriteSystem sprites, SpriteComponent sprite, bool inRange, int renderScale)
        {
            var shaderName = inRange ? ShaderInRange : ShaderOutOfRange;
            var instance = _prototypeManager.Index(shaderName).InstanceUnique();
            instance.SetParameter("outline_width", DefaultWidth * renderScale);
            sprites.SetPostShader(sprite, new SpriteComponent.PostShaderArgs(PostShaderId, instance));

            _shader?.Dispose();
            _shader = instance;
            _inRange = inRange;
            _lastRenderScale = renderScale;
        }
    }
}
