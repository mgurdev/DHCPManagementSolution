using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Domain.Entities;
using Domain.ValueObjects;

namespace Infrastructure.Data
{
    /// <summary>
    /// Ana database context. Remote DHCP server verilerinin local replica'sını yönetir.
    /// </summary>
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        // DbSets - Remote DHCP data tables
        public DbSet<DhcpServer> DhcpServers { get; set; }
        public DbSet<Scope> Scopes { get; set; }
        public DbSet<Reservation> Reservations { get; set; }
        public DbSet<Lease> Leases { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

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
            modelBuilder.Entity<Scope>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Subnet).IsRequired().HasMaxLength(18);
                entity.Property(e => e.Description).HasMaxLength(500);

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

                // Foreign Key relationship
                entity.HasOne(e => e.Server)
                    .WithMany(s => s.Scopes)
                    .HasForeignKey(e => e.ServerId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ServerId, e.Name }).IsUnique();
            });

            // Reservation configuration
            modelBuilder.Entity<Reservation>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.HostName).HasMaxLength(255);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.CreatedBy).IsRequired().HasMaxLength(255);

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

                // Unique constraints
                entity.HasIndex(e => new { e.ScopeId, e.IPAddress }).IsUnique();
                entity.HasIndex(e => new { e.ScopeId, e.MACAddress }).IsUnique();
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

            // Apply any additional configurations from separate files
            modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        }
    }
}