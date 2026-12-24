using MediCareLocal.Application.Notifications;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace MediCareLocal.UnitTests.Notifications;

public sealed class MessagingSetupTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    public void Provider_OutsideProduction_IsFakeByDefault(string environment)
    {
        using var services = Services(environment, provider: null);

        Assert.Equal("fake", services.GetRequiredService<IOptions<MessagingOptions>>().Value.Provider);
        var senders = services.GetServices<INotificationSender>().ToList();
        Assert.All(senders, sender => Assert.IsType<FakeNotificationSender>(sender));
        Assert.Equal(Enum.GetValues<NotificationChannel>(), senders.Select(sender => sender.Channel));
    }

    [Theory]
    [InlineData("Production", null)]
    [InlineData("Production", "")]
    [InlineData("Production", "unknown")]
    [InlineData("Development", "unknown")]
    public void Provider_WhenItIsMissingInProductionOrUnknown_IsRefused(string environment, string? provider)
    {
        using var services = Services(environment, provider);

        Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IOptions<MessagingOptions>>().Value);
    }

    private static ServiceProvider Services(string environment, string? provider)
    {
        var builder = new HostApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mongo:ConnectionString"] = "mongodb://localhost",
            ["Mongo:Database"] = "test",
            ["Messaging:Provider"] = provider,
        });
        return builder.Services.AddInfrastructure(builder.Configuration).BuildServiceProvider();
    }
}
