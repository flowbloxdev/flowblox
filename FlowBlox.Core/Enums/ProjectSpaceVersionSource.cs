using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Enums;

public enum ProjectSpaceVersionSource
{
    [Display(Name = "ProjectSpaceVersionSource_LatestStableOrWorking", ResourceType = typeof(FlowBloxTexts))]
    LatestStableOrWorking,

    [Display(Name = "ProjectSpaceVersionSource_Working", ResourceType = typeof(FlowBloxTexts))]
    Working,

    [Display(Name = "ProjectSpaceVersionSource_Manual", ResourceType = typeof(FlowBloxTexts))]
    Manual
}
