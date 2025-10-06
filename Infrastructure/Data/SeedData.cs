using Domain.Entities;
using Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Data
{
    /// <summary>
    /// Development ortamı için sample data seeding
    /// Remote DHCP Server API yanıtlarını simüle eden test verileri
    /// </summary>
    public static class SeedData
    {
        public static async Task SeedAsync(ApplicationDbContext context, ILogger logger)
        {
            // Sample DHCP Server
            if (!await context.DhcpServers.AnyAsync())
            {
                logger.LogInformation("Seeding sample DHCP server data...");

                var server = new DhcpServer
                {
                    Name = "DC01-DHCP",
                    HostName = "dc01.company.local",
                    Description = "Primary DHCP Server - Development Sample",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                context.DhcpServers.Add(server);
                await context.SaveChangesAsync();

                logger.LogInformation("Sample DHCP server created: {ServerName}", server.Name);

                // Sample Scope
                var scope = new Scope
                {
                    ServerId = server.Id,
                    Name = "Office Network",
                    Subnet = "192.168.1.0/24",
                    RangeStart = IPAddress.Create("192.168.1.100"),
                    RangeEnd = IPAddress.Create("192.168.1.200"),
                    Description = "Main office network scope - Development Sample",
                    IsEnabled = true,
                    ScopeState = "Active",
                    LeaseDuration = 8, // 8 days
                    DefaultGateway = "192.168.1.1",
                    DnsServer1 = "8.8.8.8",
                    DnsServer2 = "8.8.4.4",
                    CreatedAt = DateTime.UtcNow,
                    LastSyncAt = DateTime.UtcNow
                };

                context.Scopes.Add(scope);
                await context.SaveChangesAsync();

                logger.LogInformation("Sample scope created: {ScopeName}", scope.Name);

                // Sample Reservations (using factory method)
                var sampleReservations = new List<Reservation>
                {
                    Reservation.Create(
                        scopeId: scope.Id,
                        ipAddress: "192.168.1.10",
                        macAddress: "00:11:22:33:44:55",
                        hostName: "PRINTER-01",
                        description: "Main office printer - HP LaserJet",
                        createdBy: "admin@dhcp.local",
                        reservationType: "Dhcp",
                        clientType: "DhcpClient"
                    ),
                    Reservation.Create(
                        scopeId: scope.Id,
                        ipAddress: "192.168.1.11",
                        macAddress: "00:11:22:33:44:66",
                        hostName: "CAMERA-01",
                        description: "Security camera - main entrance",
                        createdBy: "admin@dhcp.local",
                        reservationType: "Dhcp",
                        clientType: "UnspecifiedClient"
                    ),
                    Reservation.Create(
                        scopeId: scope.Id,
                        ipAddress: "192.168.1.15",
                        macAddress: "00:11:22:33:44:77",
                        hostName: "SERVER-BACKUP",
                        description: "Backup server - static assignment",
                        createdBy: "admin@dhcp.local",
                        reservationType: "Both",
                        clientType: "DhcpClient"
                    )
                };

                // Set additional properties for realistic test data
                sampleReservations[0].SetClassInformation("HP LaserJet", "Printer");
                sampleReservations[0].MarkAsSeen(DateTime.UtcNow.AddHours(-2));

                sampleReservations[1].SetClassInformation("Hikvision", "Security");
                sampleReservations[1].MarkAsSeen(DateTime.UtcNow.AddMinutes(-30));

                sampleReservations[2].MarkAsSeen(DateTime.UtcNow.AddDays(-1));

                context.Reservations.AddRange(sampleReservations);
                await context.SaveChangesAsync();

                logger.LogInformation("Sample reservation data seeded: {Count} reservations", sampleReservations.Count);
            }
            else
            {
                logger.LogInformation("Sample data already exists, skipping seed");
            }
        }
    }
}