
using Content.Server.Maps;
using Content.Shared._MC.RoundInfo;
using Robust.Shared.Prototypes;

namespace Content.Server.GameTicking.Presets
{
    /// <summary>
    ///     A round-start setup preset, such as which antagonists to spawn.
    /// </summary>
    [Prototype]
    public sealed partial class GamePresetPrototype : IPrototype
    {
        [IdDataField]
        public string ID { get; private set; } = default!;

        [DataField("alias")]
        public string[] Alias = Array.Empty<string>();

        [DataField("name")]
        public string ModeTitle = "????";

        [DataField("description")]
        public string Description = string.Empty;

        /// <summary>
        /// Optional player-facing briefing layout for this mode.
        /// </summary>
        [DataField]
        public MCRoundInfoLayout? RoundInfoLayout;

        [DataField("showInVote")]
        public bool ShowInVote;

        /// <summary>
        /// Include this preset in the automatic pre-round lobby vote.
        /// </summary>
        [DataField]
        public bool LobbyVote;

        [DataField("minPlayers")]
        public int? MinPlayers;

        [DataField("maxPlayers")]
        public int? MaxPlayers;

        [DataField("rules")]
        public IReadOnlyList<EntProtoId> Rules { get; private set; } = [];

        /// <summary>
        /// If specified, the gamemode will only be run with these maps.
        /// If none are elligible, the global fallback will be used.
        /// </summary>
        [DataField("supportedMaps")]
        public ProtoId<GameMapPoolPrototype>? MapPool;
    }
}
