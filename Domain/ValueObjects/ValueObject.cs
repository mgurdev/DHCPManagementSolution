using System.Collections.Generic;
using System.Linq;

namespace Domain.ValueObjects
{
    /// <summary>
    /// ValueObject tasarım deseninin temel sınıfı.
    /// Domain primitive'leri (IP, MAC gibi) için type safety ve validation sağlar.
    /// </summary>
    public abstract class ValueObject
    {
        /// <summary>
        /// Eşitlik karşılaştırması için kullanılacak bileşenleri döndürür
        /// </summary>
        protected abstract IEnumerable<object> GetEqualityComponents();

        public override bool Equals(object? obj)
        {
            if (obj == null || GetType() != obj.GetType())
                return false;

            var other = (ValueObject)obj;
            return GetEqualityComponents().SequenceEqual(other.GetEqualityComponents());
        }

        public override int GetHashCode()
        {
            return GetEqualityComponents()
                .Select(x => x?.GetHashCode() ?? 0)
                .Aggregate((x, y) => x ^ y);
        }

        public static bool operator ==(ValueObject a, ValueObject b)
        {
            if (ReferenceEquals(a, null) && ReferenceEquals(b, null))
                return true;
            if (ReferenceEquals(a, null) || ReferenceEquals(b, null))
                return false;
            return a.Equals(b);
        }

        public static bool operator !=(ValueObject a, ValueObject b) => !(a == b);
    }
}