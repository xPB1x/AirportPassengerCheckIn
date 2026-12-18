using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration.Results;
using Microsoft.EntityFrameworkCore;

namespace AirportPassengerCheckIn.Services.Registration;

internal static class RegistrationCancellation
{
    public static async Task<RegistrationResult> CancelActiveAsync(
        ApplicationDbContext context, int registrationId, DateTime now)
    {
        // Проверяем статус при записи на случай одновременного завершения регистрации.
        var changed = await context.Registrations
            .Where(r => r.Id == registrationId && r.Status == RegistrationStatus.Active)
            .ExecuteUpdateAsync(update => update
                .SetProperty(r => r.Status, RegistrationStatus.Canceled)
                .SetProperty(r => r.CancellationDateTime, now)
                .SetProperty(r => r.SeatId, (int?)null));

        return changed == 1
            ? RegistrationResult.Success()
            : RegistrationResult.Failure(RegistrationError.RegistrationNotActive);
    }
}
