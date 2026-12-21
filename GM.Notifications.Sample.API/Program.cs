using GM.API.Startup;
using GM.Messaging.AspNetCore;
using GM.Notifications;
using GM.Notifications.Sample.API.Authorization;
using GM.Notifications.Sample.Application;
using Microsoft.AspNetCore.Authentication;
using GM.Notifications.Sample.Infrastructure;
using GM.Notifications.Sample.Persistence;
using GM.Notifications.Sample.Persistence.Context;
using Microsoft.EntityFrameworkCore;

var builder = ProgramExtension.CreateGMBuilder(args);

builder.Services.ConfigureGMServices(
    builder.Configuration,
    "policyName",
    "SwaggerDocOptions");

builder.Services.AddGMNotifications(builder.Configuration);

builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddNotificationDispatch(builder.Configuration);

// The user-facing endpoints (preferences, devices) take the user from the access token, which the Identity provider
// validates by introspection. Configure IdentityApi:BaseUrl, ClientId and ClientSecret; keep the secret out of
// appsettings (user secrets, or the IdentityApi__ClientSecret environment variable).
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<IIdentityProviderClient, IdentityProviderClient>(client =>
{
    if (Uri.TryCreate(builder.Configuration["IdentityApi:BaseUrl"], UriKind.Absolute, out var baseUrl))
        client.BaseAddress = baseUrl;
});
builder.Services.AddAuthentication(IntrospectionAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, IntrospectionAuthenticationHandler>(
        IntrospectionAuthenticationHandler.SchemeName, configureOptions: null);

var app = builder.Build();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Also maps /health/live, /health/ready and /health/startup (GM.API); readiness runs the database check
// AddInfrastructure registers.
app.UseGMServices();

// GM.Messaging's admin endpoints under /admin/messaging (this host's inbox: backlog, dead letters, requeue, purge;
// plus subject keys, from AddPersistence's AddGMInbox(configuration)). The sample leaves authorization to the
// service, so they're open; a real service passes its own policy: admin.AuthorizationPolicy = "your-policy".
app.MapGMMessagingAdmin(admin => admin.AllowAnonymous = true);

using (var scope = app.Services.CreateScope())
{
    try
    {
        var context = scope.ServiceProvider.GetService<ApplicationDbContext>();
        if (context != null)
        {
            if ((await context.Database.GetPendingMigrationsAsync()).Any())
            {
                await context.Database.MigrateAsync();
            }

            var logger = scope.ServiceProvider.GetService<ILogger<ApplicationDbContextSeed>>();
            if (logger != null)
                await ApplicationDbContextSeed.SeedAsync(context, logger);
        }
    }
    catch (Exception ex)
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while migrating or initializing the database.");
    }
}

await app.RunAsync();
