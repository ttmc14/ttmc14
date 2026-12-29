using System.Linq;
using Content.Client.Interactable.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Interaction;

public sealed class InteractionOutlineTest
{
    private static readonly ProtoId<ShaderPrototype> RewindShader = "MCRewindBlur";

    /// <summary>
    /// Checks that changing or removing the hover outline keeps the rewind shader attached.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task HoverOutlineDetachesItsShaderWhileRewindIsActive(bool removeComponent)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var entities = client.EntMan;
        var sprites = client.System<SpriteSystem>();
        var prototypes = client.ResolveDependency<IPrototypeManager>();

        await client.WaitAssertion(() =>
        {
            var uid = entities.Spawn();
            var sprite = entities.AddComponent<SpriteComponent>(uid);
            var outline = entities.AddComponent<InteractionOutlineComponent>(uid);

            outline.OnMouseEnter(uid, true, 1);
            var original = sprites.GetPostShaders(sprite).Single().Shader;
            var rewind = prototypes.Index(RewindShader).Instance();
            sprites.SetPostShader(sprite, new SpriteComponent.PostShaderArgs("mc-rewind", rewind));

            outline.UpdateInRange(uid, false, 2);
            var entries = sprites.GetPostShaders(sprite);
            Assert.That(entries, Has.Count.EqualTo(2));
            var updated = entries.Single(entry => entry.Shader != rewind).Shader;
            Assert.That(updated, Is.Not.SameAs(original));

            if (removeComponent)
            {
                entities.RemoveComponent<InteractionOutlineComponent>(uid);
            }
            else
            {
                outline.OnMouseLeave(uid);
            }

            entries = sprites.GetPostShaders(sprite);
            Assert.That(entries, Has.Count.EqualTo(1));
            Assert.That(entries[0].Shader, Is.SameAs(rewind));

            entities.DeleteEntity(uid);
        });

        await pair.CleanReturnAsync();
    }
}
