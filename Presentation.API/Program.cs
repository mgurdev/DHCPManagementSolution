using Application.Interfaces;
using Common.Models;
using Domain.Entities;
using Domain.Services;
using Infrastructure.Data;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Presentation.API.Middleware;
using Serilog;
using System.Text;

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
    // builder.Services.AddSwaggerGen();
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
        {
            Title = "Presentation.API",
            Version = "v1"
        });

        // JWT Bearer Auth
        c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
            Scheme = "Bearer",
            BearerFormat = "JWT",
            In = Microsoft.OpenApi.Models.ParameterLocation.Header,
            Description = "JWT Authorization header using the Bearer scheme. Example: 'Bearer {your token}'"
        });

        c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
    });


    // Configuration bindings
    builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));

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

    // Identity configuration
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

    // JWT Authentication
    var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>();
    builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings!.Key)),
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            RequireExpirationTime = true
        };

        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                Log.Warning("JWT Authentication failed: {Error}", context.Exception.Message);
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                Log.Debug("JWT Token validated for user: {User}", context.Principal?.Identity?.Name);
                return Task.CompletedTask;
            }
        };
    });

    // Authorization
    // Authorization policies (existing kýsmý geniþlet)
    builder.Services.AddAuthorization(options =>
    {
        // Basic role policies
        options.AddPolicy("AdminOnly", policy =>
            policy.RequireRole("Admin"));

        options.AddPolicy("AdminOrViewer", policy =>
            policy.RequireRole("Admin", "Viewer"));

        // Scope-based policies (future implementation)
        options.AddPolicy("ScopeManagement", policy =>
            policy.RequireRole("Admin").RequireClaim("assignedScopeIds"));

        // DHCP-specific policies
        options.AddPolicy("CreateReservation", policy =>
            policy.RequireRole("Admin"));

        options.AddPolicy("DeleteReservation", policy =>
            policy.RequireRole("Admin"));

        options.AddPolicy("ViewLogs", policy =>
            policy.RequireRole("Admin"));

        options.AddPolicy("UserManagement", policy =>
            policy.RequireRole("Admin"));

        // Read-only operations (Admin + Viewer)
        options.AddPolicy("ViewData", policy =>
            policy.RequireRole("Admin", "Viewer"));
    });

    // Application services
    builder.Services.AddScoped<IJwtService, JwtService>();
    builder.Services.AddScoped<IScopeValidationService, ScopeValidationService>();
    builder.Services.AddScoped<IScopeRepository, ScopeRepository>();
    builder.Services.AddScoped<IScopeService, ScopeService>();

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

    // Authentication & Authorization (sýra önemli!)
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