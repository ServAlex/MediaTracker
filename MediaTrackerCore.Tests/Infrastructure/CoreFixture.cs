using System.Text.Json;
using System.Text.Json.Serialization;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Features.ExternalIdFeature.ArmServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace MediaTrackerCore.Tests.Infrastructure;

/// <summary>
/// Core running in-process against its own Postgres, for the whole run. The real provider and the
/// real startup, so migrations, partial indexes and transactions behave as they do in Compose.
/// </summary>
public sealed class CoreFixture : IAsyncLifetime
{
	private readonly PostgreSqlContainer container = new PostgreSqlBuilder()
		.WithImage("postgres:18.4-alpine")
		.Build();

	private WebApplicationFactory<Program>? factory;

	public HttpClient Client { get; private set; } = null!;

	public string ConnectionString => container.GetConnectionString();

	public FakeAniList AniList { get; } = new();

	public FakeArmServer ArmServer { get; } = new();

	/// <summary>What Core writes: web defaults, enums as names.</summary>
	public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
	{
		Converters = { new JsonStringEnumConverter() }
	};

	public IServiceProvider Services => factory!.Services;

	public async Task InitializeAsync()
	{
		await container.StartAsync();

		factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
			.UseSetting("ConnectionStrings:CoreContext", container.GetConnectionString())
			// Jobs stay queued: a test asserts what was enqueued, and nothing may call AniList.
			.UseSetting("BackgroundJobs:Enabled", "false")
			.ConfigureTestServices(services =>
			{
				services.AddSingleton<IAniListClient>(AniList);
				services.AddSingleton<IArmServerApi>(ArmServer);
			}));

		Client = factory.CreateClient();
	}

	/// <summary>A context of its own, so a test reads what was committed rather than a cache.</summary>
	public CoreContext NewContext() => Services.CreateScope().ServiceProvider.GetRequiredService<CoreContext>();

	public async Task DisposeAsync()
	{
		if (factory is not null) await factory.DisposeAsync();
		await container.DisposeAsync();
	}
}

[CollectionDefinition(nameof(CoreCollection))]
public sealed class CoreCollection : ICollectionFixture<CoreFixture>;
