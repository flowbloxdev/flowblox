using FlowBlox.Enums;
using FlowBlox.Core;
using FlowBlox.Core.Models.Deletion;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.Core.Util.Resources;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.UICore.ViewModels.DeletionConfirmation;

public abstract class ConfirmationCard
{
    public required string ObjectType { get; init; }
    public required string ObjectName { get; init; }
    public string Icon { get; init; }
    public required CardPalette Palette { get; init; }
    public string CardBackground => Palette.CardBackground;
    public string CardBorder => Palette.CardBorder;
    public string IconBackground => Palette.IconBackground;
    public string StatusBackground => Palette.StatusBackground;
    public string Accent => Palette.Accent;
}
