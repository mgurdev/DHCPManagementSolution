using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Presentation.API.Middleware;
using Serilog;
using Domain.Entities;

// Serilog configuration (en baþta, diðer her þeyden önce)
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "DHCP-Management")
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
    .WriteTo.File(
        path: "logs/dhcp-management-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} {Level:u3}] {SourceContext}: {Message:lj} | CorrelationId: {CorrelationId}{NewLine}{Exception}")
    .CreateLogger();

try
{
    Log.Information("DHCP Management API starting up...");

    var builder = WebApplication.CreateBuilder(args);

    // Serilog'u ASP.NET Core'a entegre et
    builder.Host.UseSerilog();

    // Add services to the container.
    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();

    // Database configuration
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
    {
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        options.UseSqlServer(connectionString);

        // Development modunda detailed logging
        if (builder.Environment.IsDevelopment())
        {
            options.EnableSensitiveDataLogging();
            options.EnableDetailedErrors();
        }
    });

    // Identity configuration (INT generic types ile)
    builder.Services.AddIdentity<AppUser, AppRole>(options =>
    {
        // Password settings
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredLength = 8;
        options.Password.RequiredUniqueChars = 0;

        // Lockout settings
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;

        // User settings
        options.User.AllowedUserNameCharacters =
            "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
        options.User.RequireUniqueEmail = true;

        // Sign in settings
        options.SignIn.RequireConfirmedEmail = false;
        options.SignIn.RequireConfirmedPhoneNumber = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

    var app = builder.Build();

    // Configure the HTTP request pipeline.

    // Global exception handling (en baþta olmalý)
    app.UseMiddleware<GlobalExceptionMiddleware>();

    // Request logging
    app.UseMiddleware<RequestLoggingMiddleware>();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();

    // Authentication & Authorization
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();

    // Database initialization
    await InitializeDatabaseAsync(app);

    Log.Information("DHCP Management API started successfully");
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "DHCP Management API startup failed");
}
finally
{
    Log.CloseAndFlush();
}

/// <summary>
/// Database initialization ve seed data
/// </summary>
static async Task InitializeDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;

    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var roleManager = services.GetRequiredService<RoleManager<AppRole>>();

        // Database migration
        await context.Database.MigrateAsync();

        // Seed initial data
        await SeedDataAsync(context, userManager, roleManager);

        Log.Information("Database initialized successfully");
    }
    catch (Exception ex)
    {
        Log.Error(ex, "An error occurred while initializing the database");
        throw;
    }
}

/// <summary>
/// Seed initial data - roles ve admin user
/// </summary>
static async Task SeedDataAsync(ApplicationDbContext context, UserManager<AppUser> userManager, RoleManager<AppRole> roleManager)
{
    // Create default roles
    var adminRole = new AppRole("Admin", "Full system access", true);
    var viewerRole = new AppRole("Viewer", "Read-only access", true);

    if (!await roleManager.RoleExistsAsync("Admin"))
    {
        await roleManager.CreateAsync(adminRole);
        Log.Information("Admin role created");
    }

    if (!await roleManager.RoleExistsAsync("Viewer"))
    {
        await roleManager.CreateAsync(viewerRole);
        Log.Information("Viewer role created");
    }

    // Create default admin user
    var adminEmail = "admin@dhcp.local";
    var adminUser = await userManager.FindByEmailAsync(adminEmail);

    if (adminUser == null)
    {
        adminUser = new AppUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            FirstName = "System",
            LastName = "Administrator",
            Department = "IT",
            IsActive = true,
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow,
            AssignedScopeIds = "[]" // Admin tüm scope'lara eriþebilir
        };

        var result = await userManager.CreateAsync(adminUser, "Admin123!");

        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(adminUser, "Admin");
            Log.Information("Default admin user created: {Email}", adminEmail);
        }
        else
        {
            Log.Error("Failed to create admin user: {Errors}", string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }

    // Seed sample DHCP data if none exists
    if (!await context.DhcpServers.AnyAsync())
    {
        var server = new DhcpServer
        {
            Name = "DC01-DHCP",
            HostName = "dc01.company.local",
            Description = "Primary DHCP Server",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        context.DhcpServers.Add(server);
        await context.SaveChangesAsync();

        // Sample Scope
        var scope = new Scope
        {
            ServerId = server.Id,
            Name = "Office Network",
            Subnet = "192.168.1.0/24",
            RangeStart = Domain.ValueObjects.IPAddress.Create("192.168.1.100"),
            RangeEnd = Domain.ValueObjects.IPAddress.Create("192.168.1.200"),
            Description = "Main office network scope",
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow
        };

        context.Scopes.Add(scope);
        await context.SaveChangesAsync();

        Log.Information("Sample DHCP data seeded");
    }
}