using ClassFlow;
using ClassFlow.Infrastructure.Data;
using ClassFlow.Components;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Serilog;

// Logs to the console until the host has read the Serilog settings, so a crash while starting up is never silent
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((ctx, lc) => lc
        .ReadFrom.Configuration(ctx.Configuration));

    // Add services to the container.
    builder.Services.AddRazorComponents()
        .AddInteractiveServerComponents();

    builder.Services.AddControllers();

    builder.Services.AddServerSideBlazor().AddHubOptions(o =>
    {
        o.MaximumReceiveMessageSize = UploadPolicy.MaxSignalRMessageBytes;
    });
    // Add DbContextFactory
    builder.Services.AddDbContextFactory<AppDbContext>(options =>
        options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

    // Saves uploads to wwwroot/uploads, for EntryModal and ImageUploadController
    builder.Services.AddSingleton<UploadStorage>();

    var app = builder.Build();

    // Configure the HTTP request pipeline.
    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Error", createScopeForErrors: true);
        // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
        app.UseHsts();
    }

    app.UseHttpsRedirection();

    // Plain-text note formats ASP.NET has no content type for (it would 404 them)
    var contentTypes = new FileExtensionContentTypeProvider();
    contentTypes.Mappings[".org"] = "text/plain";
    contentTypes.Mappings[".md"] = "text/plain";

    app.UseStaticFiles(new StaticFileOptions
    {
        ContentTypeProvider = contentTypes,
        OnPrepareResponse = ctx =>
        {
            if (!ctx.Context.Request.Path.StartsWithSegments("/uploads")) return;

            // Uploaded files never run scripts as part of ClassFlow, even ones uploaded before the allowlist
            var headers = ctx.Context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.ContentSecurityPolicy = "sandbox";
            if (!UploadPolicy.IsImage(ctx.File.Name))
            {
                headers.ContentDisposition = "attachment";
            }
        }
    });
    app.UseAntiforgery();


    app.MapRazorComponents<App>()
        .AddInteractiveServerRenderMode();

    app.MapControllers();

    app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

    using (var scope = app.Services.CreateScope())
    {
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        using var db = factory.CreateDbContext();
        db.Database.Migrate();
    }

    app.Run();
    return 0;
}
catch (Exception ex) when (ex is not HostAbortedException) // thrown on purpose by dotnet ef tooling
{
    Log.Fatal(ex, "Application terminated unexpectedly");
    return 1; // a non-zero exit so Docker and the shell see the failure
}
finally
{
    Log.CloseAndFlush();
}
