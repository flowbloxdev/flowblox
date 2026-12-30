using FlowBlox.Core;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Views;
using SkiaSharp;
using System.ComponentModel.DataAnnotations;
using System.IO;
using Texts = FlowBlox.UICore.Resources.ExampleProjectsWindow;

namespace FlowBlox.UICore.Operations;

public sealed class ExecuteProjectFlowBlockUIActions(ExecuteProjectFlowBlock component)
    : ComponentUIActions<ExecuteProjectFlowBlock>(component)
{
    public bool CanSelectSkillProject() => string.IsNullOrWhiteSpace(Component.ProjectSpaceGuid);

    public SKImage SelectSkillProjectIcon16 =>
        FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.folder_open, 16, SKColors.SteelBlue);

    [Display(Name = nameof(Texts.Skill_Title), ResourceType = typeof(Texts))]
    public void SelectSkillProject()
    {
        if (!CanSelectSkillProject())
            return;

        var dialog = new ExampleProjectsWindow(selectSkill: true);
        var dialogService = FlowBloxServiceLocator.Instance.GetService<IDialogService>();
        if (dialogService.ShowWPFDialog(dialog) == true && dialog.Tag is string projectFile)
        {
            Component.ProjectFile = "$Options::" + OptionsConstants.PathsSkillProjectDirectory + "/" + Path.GetFileName(projectFile);
            FlowBloxComponentHelper.RaisePropertyChanged(Component, nameof(Component.ProjectFile));
        }
    }
}
