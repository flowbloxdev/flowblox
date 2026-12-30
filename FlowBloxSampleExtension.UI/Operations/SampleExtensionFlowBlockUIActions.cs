using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.Avalonia;
using FlowBlox.UICore.Interfaces;
using FlowBloxSampleExtension.Models.FlowBlocks.SampleCategory;
using FlowBloxSampleExtension.UI.Views;
using System.ComponentModel.DataAnnotations;

namespace FlowBloxSampleExtension.UI.Operations
{
    public class SampleExtensionFlowBlockUIActions : ComponentUIActions<SampleExtensionFlowBlock>
    {
        public SampleExtensionFlowBlockUIActions(SampleExtensionFlowBlock component) : base(component) { }

        public bool CanSampleAction()
        {
            var runtime = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
            return runtime?.IsRuntimeActive != true && runtime?.IsExternalProjectEditActive != true;
        }

        [Display(Name = "SampleExtensionFlowBlockUIActions_SampleAction", ResourceType = typeof(SampleExtensionResources))]
        public async Task SampleAction()
        {
            var dialogs = FlowBloxServiceLocator.Instance.GetService<IComponentWindowService>();
            if (dialogs != null && CanSampleAction())
                await dialogs.ShowAsync(new SampleWindow(Component));
        }
    }
}
