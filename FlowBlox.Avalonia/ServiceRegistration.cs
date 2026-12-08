using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Interceptors;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Util.LocalAI;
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
            serviceCollection.AddSingleton<IOnnxHardwareProbe, OnnxHardwareProbe>();
            serviceCollection.AddSingleton<IOnnxProviderDetector, OnnxProviderDetector>();
            serviceCollection.AddSingleton<IOptionsRegistration, OnnxProviderOptionsRegistration>();
            serviceCollection.AddTransient<IRuntimeInterceptor, RuntimeBacktraceInterceptor>();
            var componentProvider = new FlowBloxProjectComponentProvider();
            serviceCollection.AddSingleton(componentProvider);
            serviceCollection.AddSingleton<IFlowBloxProjectComponentProvider>(componentProvider);
            serviceCollection.AddSingleton<IPropertyWindowViewFactory, TestDefinitionViewFactory>();
            serviceCollection.AddSingleton<FlowBloxMessageBoxService>();
            serviceCollection.AddSingleton<IFlowBloxMessageBoxService>(services => services.GetRequiredService<FlowBloxMessageBoxService>());
            serviceCollection.AddSingleton<IMessageBoxService>(services => services.GetRequiredService<FlowBloxMessageBoxService>());
            serviceCollection.AddSingleton<IFilePickerService, FilePickerService>();
            serviceCollection.AddSingleton<IDialogService, DialogService>();
            serviceCollection.AddSingleton<IOAuthUserAuthorizationService, OAuthUserAuthorizationService>();
            serviceCollection.AddSingleton<IOwnerService, OwnerService>();
            serviceCollection.AddSingleton<IExecutionEnvironmentPrerequisiteQuickStartHost, ExecutionEnvironmentPrerequisiteQuickStartHost>();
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
