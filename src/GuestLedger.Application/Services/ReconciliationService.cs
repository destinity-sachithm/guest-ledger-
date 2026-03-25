using FluentValidation;
using GuestLedger.Application.DTOs;
using GuestLedger.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace GuestLedger.Application.Services;

public class ReconciliationService
{
    private readonly IHotelDateRepository _hotelDateRepository;
    private readonly IGuestLedgerRepository _guestLedgerRepository;
    private readonly IReconciliationRepository _reconciliationRepository;
    private readonly IValidator<ReconciliationRequest> _validator;
    private readonly ILogger<ReconciliationService> _logger;

    public ReconciliationService(
        IHotelDateRepository hotelDateRepository,
        IGuestLedgerRepository guestLedgerRepository,
        IReconciliationRepository reconciliationRepository,
        IValidator<ReconciliationRequest> validator,
        ILogger<ReconciliationService> logger)
    {
        _hotelDateRepository = hotelDateRepository;
        _guestLedgerRepository = guestLedgerRepository;
        _reconciliationRepository = reconciliationRepository;
        _validator = validator;
        _logger = logger;
    }

    public async Task<ReconciliationResponse> RunAsync(ReconciliationRequest request)
    {
        var validationResult = await _validator.ValidateAsync(request);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        var hotelDate = await _hotelDateRepository.GetHotelDateAsync(request.PropertyId);
        if (hotelDate is null)
            throw new InvalidOperationException($"Could not retrieve hotel date for PropertyId {request.PropertyId}.");

        if (request.DateTo >= hotelDate.Value)
            throw new ValidationException($"Date must be before the current hotel date ({hotelDate.Value:yyyy-MM-dd}).");

        var runId = Guid.NewGuid();
        var didRun = false;

        // STEP 1: Check if AI table already has data for this date
        var hasData = await _guestLedgerRepository.HasDataForDateAsync(request.PropertyId, request.DateFrom);

        if (!hasData)
        {
            // STEP 2: No data — run the SP to generate it
            _logger.LogInformation("No AI data for {Date}. Running SP. RunId={RunId}", request.DateFrom, runId);
            await _guestLedgerRepository.RunGuestLedgerAsync(request.PropertyId, request.DateFrom, userId: 1, runId);
            didRun = true;
        }
        else
        {
            _logger.LogInformation("AI data exists for {Date}. Loading comparison only.", request.DateFrom);
        }

        // STEP 3: Load comparison (AI table vs original)
        var (dailyComparisons, revenueMismatches, balanceMismatches) =
            await _reconciliationRepository.GetComparisonAsync(request.PropertyId, request.DateFrom, request.DateTo);

        var totalDays = dailyComparisons.Count;
        var daysWithDifferences = dailyComparisons.Count(d => d.HasDifferences);

        _logger.LogInformation("Reconciliation complete: {TotalDays} days, {DaysWithDiff} with differences, DataExisted={Existed}",
            totalDays, daysWithDifferences, hasData);

        return new ReconciliationResponse
        {
            PropertyId = request.PropertyId,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            HotelDate = hotelDate.Value,
            RunId = runId,
            TotalDays = totalDays,
            DaysWithDifferences = daysWithDifferences,
            DailyComparisons = dailyComparisons,
            RevenueMismatches = revenueMismatches,
            BalanceMismatches = balanceMismatches
        };
    }
}
