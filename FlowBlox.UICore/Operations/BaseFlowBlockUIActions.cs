using FlowBlox.Core;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Registry;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Interfaces;
using SkiaSharp;
using Svg;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.UICore.Operations
{
    public class BaseFlowBlockUIActions : ComponentUIActions<BaseFlowBlock>
    {
        private FlowBloxRegistry _registry;
        private readonly IRuntimeStateService _runtimeStateService;

        public BaseFlowBlockUIActions(BaseFlowBlock component) : base(component)
        {
            _registry = FlowBloxRegistryProvider.GetRegistry();
            _runtimeStateService = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
        }

        public bool CanGenerate()
        {
            if (FlowBloxRegistryProvider.IsCurrentNestedTransactionForDifferentTarget(Component))
                return false;

            if (_runtimeStateService?.IsRuntimeActive == true ||
                _runtimeStateService?.IsExternalProjectEditActive == true)
                return false;

            var reloadedComponent = _registry.Reload(Component);
            if (!reloadedComponent.TestDefinitions.Any()) 
                return false;

            if (!reloadedComponent.GenerationStrategies.Any())
                return false;

            return true;
        }

        public SKImage GenerateIcon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.auto_fix, 16,SKColors.SeaGreen);

        [Display(Name = "BaseResultFlowBlockUIActions_Generate", ResourceType = typeof(FlowBloxTexts))]
        public async Task Generate()
        {
            if (!CanGenerate())
                return;

            var nativeDialogs = FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IProjectPanelDialogs>();
            if (nativeDialogs != null)
            {
                await nativeDialogs.ShowGenerationAsync(_registry.Reload(Component));
                return;
            }

        }
    }
}
