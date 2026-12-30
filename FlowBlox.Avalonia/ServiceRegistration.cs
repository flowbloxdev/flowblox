using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Interceptors;
using FlowBlox.Core.Interfaces;
using FlowBlox.UICore.Factory;
using Microsoft.Extensions.DependencyInjection;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Services;
using FlowBlox.AvaloniaDesktop.Services.Updates;
using FlowBlox.Core.TaskManagement;
using FlowBlox.UICore.Services;
using FlowBlox.AvaloniaDesktop.Providers;

namespace FlowBlox.AvaloniaDesktop
{
    internal class ServiceRegistration : IFlowBloxServiceRegistration
    {
        public void RegisterServices(IServiceCollection serviceCollection)
        {
            serviceCollection.AddTransient<IRuntimeInterceptor, RuntimeBacktraceInterceptor>();
            var componentProvider = new FlowBloxProjectComponentProvider();
            serviceCollection.AddSingleton(componentProvider);
            serviceCollection.AddSingleton<IFlowBloxProjectComponentProvider>(componentProvider);
            serviceCollection.AddSingleton<FlowBloxMessageBoxService>();
            serviceCollection.AddSingleton<IFlowBloxMessageBoxService>(services => services.GetRequiredService<FlowBloxMessageBoxService>());
            serviceCollection.AddSingleton<IMessageBoxService>(services => services.GetRequiredService<FlowBloxMessageBoxService>());
            serviceCollection.AddSingleton<IFilePickerService, FilePickerService>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IComponentFilePicker, ComponentFilePicker>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Avalonia.IComponentWindowService, NativeEditorDialogs>();
            serviceCollection.AddSingleton<IOAuthUserAuthorizationService, OAuthUserAuthorizationService>();
            serviceCollection.AddSingleton<IOwnerService, OwnerService>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IExecutionIndexDialogService, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IProjectGridSettingsDialogService, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IGenericSelectionDialogService, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IDemoPromptsDialogService, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IUnusedRequiredFieldsDialogService, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.INotificationSettingsDialogService, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.ITransactionMonitorWindowService, TransactionMonitorWindowService>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IProblemTraceDialogService, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IManagedObjectDialogs, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.ITestDefinitionDialogs, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IAssistantDesktopServices, AssistantDesktopServices>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IProjectPanelDialogs, NativeEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IAccountDialogs, NativeAccountDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IProjectSpaceDialogs, NativeProjectSpaceDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IExtensionDialogs, NativeExtensionDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IPropertyEditorDialogs, PropertyEditorDialogs>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IPropertyObjectDialogs, PropertyEditorDialogs>();
            serviceCollection.AddSingleton<IExecutionEnvironmentPrerequisiteQuickStartHost, ExecutionEnvironmentPrerequisiteQuickStartHost>();
            serviceCollection.AddSingleton<FlowBlox.UICore.Shared.Interfaces.IComponentGuidanceService, NativeComponentGuidanceService>();
            serviceCollection.AddSingleton<ExecutionEnvironmentPrerequisiteQuickStartService>();
            serviceCollection.AddSingleton<IAssemblyPreloader, AssemblyPreloader>();
            serviceCollection.AddSingleton<IFlowBloxUIEvaluationService, FlowBloxUIEvaluationService>();
            serviceCollection.AddSingleton<IAppNotificationService, AppNotificationService>();
            serviceCollection.AddSingleton<IFlowBloxInstallerService, FlowBloxInstallerService>();
            serviceCollection.AddSingleton<IFlowBloxActionHistoryService, FlowBloxActionHistoryService>();
            serviceCollection.AddSingleton<IRuntimeStateService>(RuntimeStateService.Shared);
            serviceCollection.AddSingleton<ITaskManagementService, WindowsTaskManagementService>();
        }
    }
}
