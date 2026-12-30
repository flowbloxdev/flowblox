using FlowBlox.Enums;
using FlowBlox.Core;
using FlowBlox.Core.Models.Deletion;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.Core.Util.Resources;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.UICore.ViewModels.DeletionConfirmation;

public sealed class ConfirmationEntry : ConfirmationCard
{
    public string PropertyLabel { get; init; }
    public string Property { get; init; }
    public string ImpactLabel { get; init; }
    public string Impact { get; init; }
    public string Status { get; init; }
}
