using Robust.Shared.IoC;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.TypeSerializers.Interfaces;

namespace Content.Shared._MC.AI;

/// <summary>
/// Merge named modules and their state dictionaries. A different YAML type replaces the entire module.
/// </summary>
[TypeSerializer]
public sealed class MCAIPresetInheritance : ITypeInheritanceHandler<MCAIPresetModules, MappingDataNode>
{
    /// <inheritdoc/>
    public MappingDataNode PushInheritance(ISerializationManager serializationManager, MappingDataNode child,
        MappingDataNode parent, IDependencyCollection dependencies, ISerializationContext? context)
    {
        return Merge(parent, child);
    }

    private static MappingDataNode Merge(MappingDataNode parent, MappingDataNode child)
    {
        var result = child.Copy();
        if (child.Tag is not null && child.Tag != parent.Tag)
            return result;

        result.Tag ??= parent.Tag;
        foreach (var (key, inherited) in parent)
        {
            if (!result.TryGet(key, out var value))
            {
                result.Add(key, inherited.Copy());
            }
            else if (value is MappingDataNode local && inherited is MappingDataNode original)
            {
                result[key] = Merge(original, local);
            }
        }

        return result;
    }
}
