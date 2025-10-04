using Domain.Entities;
using Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data
{
    /// <summary>
    /// Development ortamı için sample data
    /// </summary>
    public static class SeedData
    {
        public static async Task SeedAsync(ApplicationDbContext context)
        {
            // Sample DHCP Server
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
                    RangeStart = IPAddress.Create("192.168.1.100"),
                    RangeEnd = IPAddress.Create("192.168.1.200"),
                    Description = "Main office network scope",
                    IsEnabled = true,
                    CreatedAt = DateTime.UtcNow
                };

                context.Scopes.Add(scope);
                await context.SaveChangesAsync();

                // Sample Reservation
                var reservation = new Reservation
                {
                    ScopeId = scope.Id,
                    IPAddress = IPAddress.Create("192.168.1.10"),
                    MACAddress = MACAddress.Create("00:11:22:33:44:55"),
                    HostName = "PRINTER-01",
                    Description = "Main office printer",
                    CreatedBy = "system",
                    CreatedAt = DateTime.UtcNow
                };

                context.Reservations.Add(reservation);
                await context.SaveChangesAsync();
            }
        }
    }
}