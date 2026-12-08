namespace Content.Shared._MC.AI;

public sealed partial class MCAIMemory
{
    [ViewVariables]
    private readonly Dictionary<string, bool> _state = new();

    [ViewVariables]
    public int Revision { get; private set; }

    #region States

    public void StateSet(string key, bool value)
    {
        if (_state.TryGetValue(key, out var oldValue) && oldValue == value)
            return;

        _state[key] = value;
        Revision++;
    }

    public void StateSet(Dictionary<string, bool> state)
    {
        _state.Clear();
        Revision++;

        foreach (var (key, value) in state)
        {
            _state[key] = value;
        }
    }

    public bool StateHas(string key, bool value = true)
    {
        return _state.TryGetValue(key, out var current) && current == value;
    }

    public void StateRemove(string key)
    {
        _state.Remove(key);
        Revision++;
    }

    public void StateClear()
    {
        _state.Clear();
        Revision++;
    }

    public Dictionary<string, bool> StateCopy()
    {
        return new Dictionary<string, bool>(_state);
    }

    #endregion

    public void StateWriteKeys(Dictionary<string, bool> preconditions)
    {
        foreach (var (key, _) in preconditions)
        {
            StateSet(key, false);
        }
    }

    public bool StateCheckPreconditions(Dictionary<string, bool> preconditions)
    {
        foreach (var (key, value) in preconditions)
        {
            if (!_state.TryGetValue(key, out var current) || current != value)
                return false;
        }

        return true;
    }

}
