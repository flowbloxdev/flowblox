using FlowBlox.Core;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Attributes;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.PopUp.Provider;
using SkiaSharp;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.UICore.Operations
{
    public class FlowBloxComponentUIActions : ComponentUIActions<FlowBloxComponent>
    {
        private readonly IRuntimeStateService _runtimeStateService;

        public FlowBloxComponentUIActions(FlowBloxComponent component) : base(component)
        {
            _runtimeStateService = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
        }

        public SKImage ManageUserFieldsIcon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.account_cog, 16, SKColors.SteelBlue);
        public SKImage QuickStartIcon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.play_box_outline, 16, SKColors.SteelBlue);

        public bool IsQuickStartVisible() =>
            new ComponentPopupCatalog(FlowBloxServiceLocator.Instance.GetServices<IComponentPopupProvider>())
                .Find(Component, ComponentPopupEvent.Open) != null;

        [Display(Name = "FlowBloxComponentUIActions_QuickStart", ResourceType = typeof(FlowBloxTexts))]
        public async Task QuickStart()
        {
            var guidance = FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IComponentGuidanceService>();
            if (guidance != null)
                await guidance.ShowAsync(Component, force: true);
        }

        public bool CanManageUserFields()
        {
            return !FlowBloxRegistryProvider.IsCurrentNestedTransactionForDifferentTarget(Component);
        }

        [UIActionMetadata(OnlyShowInPropertyWindow = true)]
        [Display(Name = "FlowBloxComponentUIActions_ManageUserFields", ResourceType = typeof(FlowBloxTexts))]
        public async Task ManageUserFields()
        {
            if (!CanManageUserFields())
                return;

            var dialogs = FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IProjectPanelDialogs>();
            if (dialogs != null)
            {
                var readOnly = _runtimeStateService?.IsRuntimeActive == true ||
                    _runtimeStateService?.IsExternalProjectEditActive == true;
                await dialogs.EditUserFieldsAsync(readOnly, null);
            }
        }
    }
}
