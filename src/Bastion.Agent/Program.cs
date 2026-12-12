using Bastion.Agent.Enums;
using Bastion.Agent.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bastion.Agent;

internal static class Program
{
    #region Static Methods
    public static async Task<int> Main(string[] args)
    {
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (sender, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };

        HostApplicationBuilder builder = AgentHostBuilder.Create(args);
        using IHost host = builder.Build();

        AgentApplication application = host.Services.GetRequiredService<AgentApplication>();
        AgentExitCode exitCode = await application.RunAsync(args, cancellation.Token);
        return (int)exitCode;
    }
    #endregion
}
