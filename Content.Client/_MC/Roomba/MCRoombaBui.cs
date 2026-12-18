using Content.Shared._MC.Roomba;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._MC.Roomba;

/// <summary>
/// Connects the console window to its vacuum and recovery bin.
/// </summary>
[UsedImplicitly]
public sealed class MCRoombaBui(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private MCRoombaWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<MCRoombaWindow>();
        _window.AreaToggled += (id, enabled) => SendMessage(new MCRoombaAreaMessage(id, enabled));
        _window.RetrievePressed += item => SendMessage(new MCRoombaRetrieveMessage(item));
        if (State is MCRoombaState state)
        {
            _window.UpdateState(state);
        }
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is MCRoombaState data)
        {
            _window?.UpdateState(data);
        }
    }
}
