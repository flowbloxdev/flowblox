using FlowBlox.Enums;
using FlowBlox.Core;
using FlowBlox.Core.Models.Deletion;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.Core.Util.Resources;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.UICore.ViewModels.DeletionConfirmation;

public sealed class RootCard : ConfirmationCard
{
    public required IReadOnlyList<string> Summary { get; init; }
    public required IReadOnlyList<ConfirmationEntry> Entries { get; init; }
}
