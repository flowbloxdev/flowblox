using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Interfaces;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.PopUp.Implementations;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBlox.UICore.PopUp
{
    public class WpfComponentPopupServiceRegistration : IFlowBloxServiceRegistration
    {
        public void RegisterServices(IServiceCollection serviceCollection)
        {
            serviceCollection.AddSingleton<IComponentPopupService, ComponentPopupService>();
        }
    }
}
