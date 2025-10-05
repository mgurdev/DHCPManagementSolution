using System;

namespace Common.Exceptions
{
    /// <summary>
    /// Varlık bulunamadığında kullanılır (HTTP 404 döndürmek için)
    /// Örnek kullanım: Scope bulunamadı, Rezervasyon bulunamadı
    /// </summary>
    public class NotFoundException : Exception
    {
        public string EntityName { get; set; }
        public object EntityId { get; set; }

        public NotFoundException(string entityName, object entityId)
            : base($"{entityName} bulunamadı (ID: {entityId})")
        {
            EntityName = entityName;
            EntityId = entityId;
        }

        public NotFoundException(string message) : base(message)
        {
            EntityName = "Entity";
            EntityId = "Unknown";
        }
    }
}