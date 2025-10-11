using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Domain.Entities;
using Domain.ValueObjects;

namespace Infrastructure.Data
{
    /// <summary>
    /// Ana database context. Remote DHCP server verilerinin local replica'sını yönetir.
    /// ASP.NET Identity entegrasyonu ile INT primary key user management.
    /// </summary>
    public class ApplicationDbContext : IdentityDbContext<AppUser, AppRole, int, IdentityUserClaim<int>, IdentityUserRole<int>, IdentityUserLogin<int>, IdentityRoleClaim<int>, IdentityUserToken<int>>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        // DbSets - Remote DHCP data tables
        public DbSet<DhcpServer> DhcpServers { get; set; }
        public DbSet<Scope> Scopes { get; set; }
        public DbSet<Reservation> Reservations { get; set; }
        public DbSet<Lease> Leases { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Identity tabloları için özel tablo adları
            modelBuilder.Entity<AppUser>().ToTable("Users");
            modelBuilder.Entity<AppRole>().ToTable("Roles");
            modelBuilder.Entity<IdentityUserRole<int>>().ToTable("UserRoles");
            modelBuilder.Entity<IdentityUserClaim<int>>().ToTable("UserClaims");
            modelBuilder.Entity<IdentityUserLogin<int>>().ToTable("UserLogins");
            modelBuilder.Entity<IdentityRoleClaim<int>>().ToTable("RoleClaims");
            modelBuilder.Entity<IdentityUserToken<int>>().ToTable("UserTokens");


            // AppUser configuration
            modelBuilder.Entity<AppUser>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.FirstName).HasMaxLength(100);
                entity.Property(e => e.LastName).HasMaxLength(100);
                entity.Property(e => e.Department).HasMaxLength(100);
                entity.Property(e => e.Notes).HasMaxLength(1000);
                entity.Property(e => e.AssignedScopeIds).HasMaxLength(2000);

                entity.HasIndex(e => e.Email).IsUnique();
                entity.HasIndex(e => e.IsActive);
            });

            // AppRole configuration
            modelBuilder.Entity<AppRole>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.HasIndex(e => e.IsSystemRole);
            });

            // AuditLog configuration
            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.UserId).IsRequired(false); // Nullable INT
                entity.Property(e => e.UserEmail).IsRequired().HasMaxLength(256);
                entity.Property(e => e.Action).IsRequired().HasMaxLength(100);
                entity.Property(e => e.EntityType).HasMaxLength(100);
                entity.Property(e => e.EntityId).HasMaxLength(100);
                entity.Property(e => e.Details).HasColumnType("nvarchar(max)");
                entity.Property(e => e.IPAddress).HasMaxLength(45);
                entity.Property(e => e.UserAgent).HasMaxLength(500);
                entity.Property(e => e.ErrorMessage).HasMaxLength(1000);

                // Foreign Key relationship (INT)
                entity.HasOne(e => e.User)
                    .WithMany(u => u.AuditLogs)
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.SetNull); // User silinirse log'lar kalır

                // Indexes for performance
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => e.Action);
                entity.HasIndex(e => e.Timestamp);
                entity.HasIndex(e => new { e.EntityType, e.EntityId });
            });

            // DhcpServer configuration
            modelBuilder.Entity<DhcpServer>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.HostName).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Description).HasMaxLength(500);

                entity.HasIndex(e => e.Name).IsUnique();
                entity.HasIndex(e => e.HostName).IsUnique();
            });

            // Scope configuration
            // Scope configuration (güncel version)
            modelBuilder.Entity<Scope>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Subnet).IsRequired().HasMaxLength(18);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.ScopeState).HasMaxLength(20);
                entity.Property(e => e.DnsServer1).HasMaxLength(45);
                entity.Property(e => e.DnsServer2).HasMaxLength(45);
                entity.Property(e => e.DefaultGateway).HasMaxLength(45);

                // ValueObject conversions - IPAddress
                entity.Property(e => e.RangeStart)
                    .HasConversion(
                        ip => ip.Value,
                        value => IPAddress.Create(value)
                    )
                    .HasMaxLength(45)
                    .IsRequired();

                entity.Property(e => e.RangeEnd)
                    .HasConversion(
                        ip => ip.Value,
                        value => IPAddress.Create(value)
                    )
                    .HasMaxLength(45)
                    .IsRequired();

                // Constraints and validation
                entity.Property(e => e.LeaseDuration)
                    .HasDefaultValue(8)
                    .HasComment("Lease duration in days");

                // Foreign Key relationship
                entity.HasOne(e => e.Server)
                    .WithMany(s => s.Scopes)
                    .HasForeignKey(e => e.ServerId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Unique constraints
                entity.HasIndex(e => new { e.ServerId, e.Name })
                    .IsUnique()
                    .HasDatabaseName("IX_Scopes_ServerId_Name");

                // Performance indexes
                entity.HasIndex(e => e.IsEnabled)
                    .HasDatabaseName("IX_Scopes_IsEnabled");

                entity.HasIndex(e => e.ScopeState)
                    .HasDatabaseName("IX_Scopes_ScopeState");

                entity.HasIndex(e => e.LastSyncAt)
                    .HasDatabaseName("IX_Scopes_LastSyncAt");

                // Check constraints (SQL Server)
                // ToTable ile check constraint tanımlama (GUNCEL)
                entity.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Scopes_LeaseDuration",
                        "LeaseDuration >= 1 AND LeaseDuration <= 999");
                });
            });

            // Reservation configuration
            // Reservation configuration (enhanced version)
            modelBuilder.Entity<Reservation>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.HostName).HasMaxLength(255);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.CreatedBy).IsRequired().HasMaxLength(255);
                entity.Property(e => e.LastModifiedBy).HasMaxLength(255);
                entity.Property(e => e.ReservationType).HasMaxLength(50).HasDefaultValue("Dhcp");
                entity.Property(e => e.ClientType).HasMaxLength(50).HasDefaultValue("UnspecifiedClient");
                entity.Property(e => e.VendorClass).HasMaxLength(255);
                entity.Property(e => e.UserClass).HasMaxLength(255);

                // ValueObject conversions
                entity.Property(e => e.IPAddress)
                    .HasConversion(
                        ip => ip.Value,
                        value => IPAddress.Create(value)
                    )
                    .HasMaxLength(45)
                    .IsRequired();

                entity.Property(e => e.MACAddress)
                    .HasConversion(
                        mac => mac.Value,
                        value => MACAddress.Create(value)
                    )
                    .HasMaxLength(17)
                    .IsRequired();

                // Foreign Key relationship
                entity.HasOne(e => e.Scope)
                    .WithMany(s => s.Reservations)
                    .HasForeignKey(e => e.ScopeId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Unique constraints (within scope)
                entity.HasIndex(e => new { e.ScopeId, e.IPAddress })
                    .IsUnique()
                    .HasDatabaseName("IX_Reservations_ScopeId_IPAddress");

                entity.HasIndex(e => new { e.ScopeId, e.MACAddress })
                    .IsUnique()
                    .HasDatabaseName("IX_Reservations_ScopeId_MACAddress");

                // Performance indexes
                entity.HasIndex(e => e.IPAddress)
                    .HasDatabaseName("IX_Reservations_IPAddress");

                entity.HasIndex(e => e.MACAddress)
                    .HasDatabaseName("IX_Reservations_MACAddress");

                entity.HasIndex(e => e.HostName)
                    .HasDatabaseName("IX_Reservations_HostName");

                entity.HasIndex(e => e.IsActive)
                    .HasDatabaseName("IX_Reservations_IsActive");

                entity.HasIndex(e => e.CreatedAt)
                    .HasDatabaseName("IX_Reservations_CreatedAt");

                entity.HasIndex(e => e.LastSeenAt)
                    .HasDatabaseName("IX_Reservations_LastSeenAt");

                // Check constraints
                entity.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Reservations_ReservationType",
                        "ReservationType IN ('Dhcp', 'Bootp', 'Both')");

                    t.HasCheckConstraint("CK_Reservations_ClientType",
                        "ClientType IN ('UnspecifiedClient', 'DhcpClient', 'BootpClient')");
                });
            });

            // Lease configuration
            modelBuilder.Entity<Lease>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.ClientName).HasMaxLength(255);
                entity.Property(e => e.Status).IsRequired().HasMaxLength(50);

                // ValueObject conversions
                entity.Property(e => e.IPAddress)
                    .HasConversion(
                        ip => ip.Value,
                        value => IPAddress.Create(value)
                    )
                    .HasMaxLength(45)
                    .IsRequired();

                entity.Property(e => e.MACAddress)
                    .HasConversion(
                        mac => mac.Value,
                        value => MACAddress.Create(value)
                    )
                    .HasMaxLength(17)
                    .IsRequired();

                // Foreign Key relationship
                entity.HasOne(e => e.Scope)
                    .WithMany(s => s.Leases)
                    .HasForeignKey(e => e.ScopeId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Indexes for performance
                entity.HasIndex(e => e.IPAddress);
                entity.HasIndex(e => e.MACAddress);
                entity.HasIndex(e => new { e.ScopeId, e.Status });
            });

            // AuditLog entity configuration 
            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();

                // Required fields
                entity.Property(e => e.Action).IsRequired().HasMaxLength(100);
                entity.Property(e => e.EntityType).IsRequired().HasMaxLength(100);
                entity.Property(e => e.UserEmail).HasMaxLength(255);
                entity.Property(e => e.Details).HasMaxLength(1000);
                entity.Property(e => e.ErrorMessage).HasMaxLength(1000);
                entity.Property(e => e.Severity).HasMaxLength(20).HasDefaultValue("Info");

                // Optional fields
                entity.Property(e => e.EntityId).HasMaxLength(100);
                entity.Property(e => e.IPAddress).HasMaxLength(45); // IPv6 support
                entity.Property(e => e.UserAgent).HasMaxLength(500);
                entity.Property(e => e.SessionId).HasMaxLength(100);
                entity.Property(e => e.CorrelationId).HasMaxLength(100);
                entity.Property(e => e.HttpMethod).HasMaxLength(10);
                entity.Property(e => e.RequestPath).HasMaxLength(500);

                // JSON fields for flexible data storage
                entity.Property(e => e.Metadata).HasColumnType("ntext");
                entity.Property(e => e.DataBefore).HasColumnType("ntext");
                entity.Property(e => e.DataAfter).HasColumnType("ntext");

                // Foreign key relationship (optional)
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.SetNull);

                // Performance indexes
                entity.HasIndex(e => e.Timestamp)
                    .HasDatabaseName("IX_AuditLogs_Timestamp");

                entity.HasIndex(e => e.UserId)
                    .HasDatabaseName("IX_AuditLogs_UserId");

                entity.HasIndex(e => e.Action)
                    .HasDatabaseName("IX_AuditLogs_Action");

                entity.HasIndex(e => e.EntityType)
                    .HasDatabaseName("IX_AuditLogs_EntityType");

                entity.HasIndex(e => e.EntityId)
                    .HasDatabaseName("IX_AuditLogs_EntityId");

                entity.HasIndex(e => new { e.EntityType, e.EntityId })
                    .HasDatabaseName("IX_AuditLogs_EntityType_EntityId");

                entity.HasIndex(e => e.IsSuccess)
                    .HasDatabaseName("IX_AuditLogs_IsSuccess");

                entity.HasIndex(e => e.Severity)
                    .HasDatabaseName("IX_AuditLogs_Severity");

                entity.HasIndex(e => e.CorrelationId)
                    .HasDatabaseName("IX_AuditLogs_CorrelationId");

                // Composite indexes for common queries
                entity.HasIndex(e => new { e.Timestamp, e.UserId })
                    .HasDatabaseName("IX_AuditLogs_Timestamp_UserId");

                entity.HasIndex(e => new { e.Action, e.Timestamp })
                    .HasDatabaseName("IX_AuditLogs_Action_Timestamp");

                entity.HasIndex(e => new { e.IsSuccess, e.Timestamp })
                    .HasDatabaseName("IX_AuditLogs_IsSuccess_Timestamp");

                // Check constraints for data integrity
                entity.ToTable("AuditLogs", t =>
                {
                    t.HasCheckConstraint("CK_AuditLogs_Severity",
                        "Severity IN ('Info', 'Warning', 'Error', 'Critical', 'Debug')");

                    t.HasCheckConstraint("CK_AuditLogs_HttpMethod",
                        "HttpMethod IS NULL OR HttpMethod IN ('GET', 'POST', 'PUT', 'DELETE', 'PATCH', 'HEAD', 'OPTIONS')");

                    t.HasCheckConstraint("CK_AuditLogs_StatusCode",
                        "StatusCode IS NULL OR (StatusCode >= 100 AND StatusCode <= 599)");
                });
            });

            // Apply any additional configurations from separate files
            modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        }
    }
}