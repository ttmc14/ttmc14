using Robust.Shared.Serialization;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

[Serializable, NetSerializable]
public enum MCValiUi : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum MCValiSetting : byte
{
    SwitchTier,
    ToggleInjection,
    ExtractBlood,
}

[Serializable, NetSerializable]
public sealed class MCValiSettingMessage(MCValiSetting setting) : BoundUserInterfaceMessage
{
    public readonly MCValiSetting Setting = setting;
}

[Serializable, NetSerializable]
public sealed class MCValiUiState(int tier, int cost, bool syncInjectionWithBoost) : BoundUserInterfaceState
{
    public readonly int Tier = tier;
    public readonly int Cost = cost;
    public readonly bool SyncInjectionWithBoost = syncInjectionWithBoost;
}
