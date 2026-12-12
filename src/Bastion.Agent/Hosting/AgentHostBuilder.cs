using Bastion.Agent.Interfaces;
using Bastion.Core.Interfaces;
using Bastion.Windows.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bastion.Agent.Hosting;

/// <summary>
/// Composes the agent's services. Commands are registered here as
/// <see cref="IAgentCommand"/> singletons when they are added.
/// Tests call <see cref="Create"/> and replace services before building.
/// </summary>
public static class AgentHostBuilder
{
    #region Static Methods
    public static HostApplicationBuilder Create(string[] arguments)
    {
        HostApplicationBuilderSettings settings = new HostApplicationBuilderSettings
        {
            Args = arguments,
            ContentRootPath = AppContext.BaseDirectory
        };

        HostApplicationBuilder builder = Host.CreateApplicationBuilder(settings);
        builder.Services.AddSingleton<IElevationService, ElevationService>();
        builder.Services.AddSingleton<IAgentConsole, SystemAgentConsole>();
        builder.Services.AddSingleton<AgentApplication>();
        return builder;
    }
    #endregion
}
