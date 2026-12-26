using Appizza.Api;
using Appizza.BuildingBlocks;
using Appizza.Modules.Auditing;
using Appizza.Modules.Catalog;
using Appizza.Modules.Communications;
using Appizza.Modules.Devices;
using Appizza.Modules.Establishments;
using Appizza.Modules.Integration;
using Appizza.Modules.Kitchen;
using Appizza.Modules.Media;
using Appizza.Modules.Operations;
using Appizza.Modules.Ordering;
using Appizza.Modules.Payments;
using Appizza.Modules.Promotions;
using Appizza.Modules.Reporting;
using Appizza.Modules.Tables;
using Appizza.Persistence;
using Appizza.Payments.Application;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Appizza.Modules.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions.TryAdd("errorCode", "UNEXPECTED_ERROR");
        context.ProblemDetails.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddOpenApi();
var phase1Security = builder.Configuration.GetSection(Phase1SecurityOptions.SectionName).Get<Phase1SecurityOptions>()
    ?? throw new InvalidOperationException("Phase1Security configuration must be provided.");
phase1Security.Validate();
var tokenService = new Phase1TokenService(phase1Security);
builder.Services.AddSingleton(phase1Security);
builder.Services.AddSingleton(tokenService);
builder.Services.AddSingleton<CpfProtector>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = tokenService.ValidationParameters();
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/hubs")) context.Token = accessToken;
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy("AppizzaApi", policy =>
{
    if (corsOrigins.Length > 0) policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod();
}));
builder.Services.AddSignalR();
builder.Services.AddSingleton<IPhase4NotificationPublisher, Phase4SignalRNotificationPublisher>();
builder.Services.AddSingleton<IPhase4OrderingHook, Phase4OrderingHook>();
builder.Services.AddSingleton<IPhase5ChangeHook, Phase5ChangeHook>();
builder.Services.AddSingleton<Phase5DeliveryConcurrencyHook>();
builder.Services.AddSingleton<IPhase5DeliveryConcurrencyHook>(p => p.GetRequiredService<Phase5DeliveryConcurrencyHook>());
builder.Services.AddSingleton<IPhase5ReviewDiagnostics, Phase5ReviewDiagnostics>();
builder.Services.AddHostedService<CatalogSignalRDispatcher>();
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<Phase4OutboxDispatcher>();
builder.Services.AddRateLimiter(options => options.AddFixedWindowLimiter("authentication", limiter =>
{
    limiter.PermitLimit = builder.Configuration.GetValue("AuthenticationRateLimit:PermitLimit", 10);
    limiter.Window = TimeSpan.FromMinutes(1);
    limiter.QueueLimit = 0;
}));
builder.Services.AddHealthChecks()
    .AddCheck("self", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy(), ["live"])
    .AddCheck<PostgreSqlHealthCheck>("postgresql", tags: ["ready"]);
builder.Services.AddAppizzaTelemetry(builder.Configuration, "Appizza.Api");

var connectionString = builder.Configuration.GetConnectionString("Appizza")
    ?? throw new InvalidOperationException("ConnectionStrings:Appizza must be configured.");
builder.Services.AddScoped<PaymentAttemptReservationService>();
builder.Services.AddScoped<RefundLifecycleService>();
builder.Services.AddScoped<ReportingProjectionProcessor>();
builder.Services.AddSingleton<IPaymentProvider, FakePaymentProvider>();
if (builder.Configuration.GetValue<bool>("AppizzaE2E")) builder.Services.AddSingleton<IPaymentProvider>(new E2ERefundProvider(connectionString));
builder.Services.AddDbContext<AppizzaDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
        npgsql.MigrationsHistoryTable("__ef_migrations_history", "integration")));
builder.Services.AddPaymentsApplication();

var storageOptions = builder.Configuration
    .GetSection(ObjectStorageOptions.SectionName)
    .Get<ObjectStorageOptions>()
    ?? throw new InvalidOperationException("ObjectStorage configuration must be provided.");
builder.Services.AddSingleton(storageOptions);
builder.Services.AddSingleton<IObjectStorage, S3ObjectStorage>();

IAppizzaModule[] modules =
[
    new EstablishmentsModule(), new IdentityModule(), new CatalogModule(), new OrderingModule(),
    new KitchenModule(), new TablesModule(), new PaymentsModule(), new PromotionsModule(),
    new MediaModule(), new CommunicationsModule(), new DevicesModule(), new OperationsModule(),
    new ReportingModule(), new AuditingModule(), new IntegrationModule()
];
builder.Services.AddSingleton<IReadOnlyCollection<IAppizzaModule>>(modules);

var app = builder.Build();

if (builder.Configuration.GetValue<bool>("AppizzaE2E"))
{
    app.MapPost("/api/v1/e2e/provider-control/{provider}/release", async (string provider, CancellationToken ct) =>
    {
        await using var connection = new Npgsql.NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new Npgsql.NpgsqlCommand("update e2e_control.refund_provider_scenario set released = true where provider = $1", connection);
        command.Parameters.AddWithValue(provider);
        return Results.Ok(new { provider, released = (await command.ExecuteNonQueryAsync(ct)) == 1 });
    });
}

if (app.Environment.IsDevelopment())
{
    await Phase1DevelopmentSeeder.SeedAsync(app.Services, app.Configuration, app.Lifetime.ApplicationStopping);
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseRateLimiter();
app.UseCors("AppizzaApi");
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/api/v1/foundation/modules", (IReadOnlyCollection<IAppizzaModule> registeredModules) =>
    Results.Ok(new { modules = registeredModules.Select(module => module.Name).OrderBy(name => name) }));
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("live")
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready")
});
app.MapPhase1Endpoints();
app.MapPhase2Endpoints();
app.MapPhase3Endpoints();
app.MapPhase4Endpoints();
app.MapPhase5ProductionEndpoints();
app.MapPhase5DeliveryEndpoints();
app.MapPhase5OrderStatusEndpoints();
app.MapPhase5CancellationEndpoints();
app.MapPhase5ChangeEndpoints();
app.MapPhase6PromotionEndpoints();
app.MapPhase6CommunicationEndpoints();
app.MapPhase7ClosingEndpoints();
app.MapPhase7PaymentPlanEndpoints();
app.MapPhase7PaymentAttemptEndpoints();
app.MapPhase7PaymentLifecycleEndpoints();
app.MapPhase7RefundEndpoints();
app.MapPhase8AdminDevicesTablesEndpoints();
app.MapPhase8AdminDeviceBindingEndpoints();
app.MapPhase8AdminEstablishmentEndpoints();
app.MapPhase8ReportingEndpoints();
app.MapOperationsPaymentDetailsEndpoints();
app.MapOperationsClosingListEndpoints();
app.MapHub<Phase1Hub>("/hubs/v1/updates");

app.Run();

public partial class Program;
