using FlowBlox.Core.Models.QuickStarts;
using FlowBlox.Core;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.ObjectManager;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Attributes;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.Views;
using SkiaSharp;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.UICore.Operations
{
    public class FlowBloxComponentUIActions : ComponentUIActions<FlowBloxComponent>
    {
        private readonly IDialogService _dialogService;
        private readonly IRuntimeStateService _runtimeStateService;
        private readonly IQuickStartViewService _quickStartViewService;

        public FlowBloxComponentUIActions(FlowBloxComponent component) : base(component)
        {
            _dialogService = FlowBloxServiceLocator.Instance.GetService<IDialogService>();
            _runtimeStateService = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
            _quickStartViewService = FlowBloxServiceLocator.Instance.GetService<IQuickStartViewService>();
        }

        public SKImage ManageUserFieldsIcon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.account_cog, 16, SKColors.SteelBlue);
        public SKImage QuickStartIcon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.play_box_outline, 16, SKColors.SteelBlue);

        public bool IsQuickStartVisible() =>
            _quickStartViewService?.HasProviderFor(Component, QuickStartEvent.Open) == true;

        [Display(Name = "FlowBloxComponentUIActions_QuickStart", ResourceType = typeof(FlowBloxTexts))]
        public void QuickStart()
        {
            _quickStartViewService?.ShowForForced(Component, QuickStartEvent.Open);
        }

        public bool CanManageUserFields()
        {
            return !FlowBloxRegistryProvider.IsCurrentNestedTransactionForDifferentTarget(Component);
        }

        [UIActionMetadata(OnlyShowInPropertyWindow = true)]
        [Display(Name = "FlowBloxComponentUIActions_ManageUserFields", ResourceType = typeof(FlowBloxTexts))]
        public void ManageUserFields()
        {
            if (!CanManageUserFields())
                return;

            var registry = FlowBloxRegistryProvider.GetRegistry();
            var userFieldObjectManager = new UserFieldObjectManager(registry);

            var propertyWindow = new PropertyWindow(new PropertyWindowArgs(
                userFieldObjectManager,
                readOnly: _runtimeStateService?.IsRuntimeActive == true ||
                    _runtimeStateService?.IsExternalProjectEditActive == true,
                deepCopy: false,
                canSave: false))
            {
                Height = 800
            };

            _dialogService.ShowWPFDialog(propertyWindow);
        }
    }
}
