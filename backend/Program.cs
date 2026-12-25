using System;
using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls("http://localhost:5000");
}

builder.Services.AddControllers();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader());
});

builder.Services.AddSingleton<DatabaseConnection>();
builder.Services.AddSingleton<EmailSender>();
builder.Services.AddSingleton<EmailVerification>();
builder.Services.AddSingleton<Authentication>();
builder.Services.AddSingleton<Reminder>();
builder.Services.AddSingleton<SubscriptionManager>();
builder.Services.AddSingleton<BillManager>();
builder.Services.AddSingleton<ExpenseManager>();
builder.Services.AddSingleton<ReportManager>();
builder.Services.AddHostedService<ReminderBackgroundService>();

var app = builder.Build();

app.UseCors();

// Best-effort non-blocking database check on startup (OTP still works via Gmail SMTP even if SQL Server is offline)
_ = Task.Run(async () =>
{
    try
    {
        var conn = app.Services.GetRequiredService<DatabaseConnection>();
        await conn.CheckConnectionOnStartupAsync();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[DATABASE] Startup check skipped/offline: {ex.Message}");
    }
});

// Serve Billevo frontend from ../frontend (relative to backend/ or repo root)
string? frontendPath = ResolveFrontendPath(app.Environment.ContentRootPath);
if (frontendPath != null)
{
    var fileProvider = new PhysicalFileProvider(frontendPath);
    app.UseDefaultFiles(new DefaultFilesOptions
    {
        FileProvider = fileProvider
    });
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = fileProvider
    });
    Console.WriteLine($"[FRONTEND] Serving static files from: {frontendPath}");
}

app.MapGet("/api/health", () => Results.Ok(new { ok = true, service = "Billevo.Backend" }));
app.MapControllers();

Console.WriteLine("[SERVER] Billevo running at http://localhost:5000");
app.Run();

static string? ResolveFrontendPath(string contentRoot)
{
    string[] candidates =
    {
        Path.GetFullPath(Path.Combine(contentRoot, "..", "frontend")),
        Path.GetFullPath(Path.Combine(contentRoot, "frontend")),
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "frontend"))
    };

    foreach (string candidate in candidates)
    {
        if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "index.html")))
        {
            return candidate;
        }
    }

    return null;
}
