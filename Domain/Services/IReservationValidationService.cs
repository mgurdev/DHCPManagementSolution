using Domain.Entities;

namespace Domain.Services
{
    /// <summary>
    /// Reservation validation business logic service
    /// </summary>
    public interface IReservationValidationService
    {
        /// <summary>
        /// Validate reservation against scope and existing reservations
        /// </summary>
        Task<(bool IsValid, List<string> Errors, List<string> Warnings)> ValidateReservationAsync(
            Reservation reservation,
            Scope scope,
            IEnumerable<Reservation> existingReservations,
            IEnumerable<Lease> activeLeases);

        /// <summary>
        /// Check for IP/MAC conflicts across all scopes in server
        /// </summary>
        Task<IEnumerable<Reservation>> FindConflictsAcrossServerAsync(
            Reservation reservation,
            int serverId,
            IEnumerable<Reservation> allReservations);

        /// <summary>
        /// Validate bulk reservation import
        /// </summary>
        Task<(int ValidCount, int InvalidCount, List<string> Errors)> ValidateBulkReservationsAsync(
            IEnumerable<Reservation> reservations,
            Scope scope,
            IEnumerable<Reservation> existingReservations);

        /// <summary>
        /// Suggest alternative IP address if current is conflicted
        /// </summary>
        Task<string?> SuggestAlternativeIPAsync(
            Reservation reservation,
            Scope scope,
            IEnumerable<Reservation> existingReservations,
            IEnumerable<Lease> activeLeases);
    }
}