using FluentValidation;
using GuestLedger.Application.DTOs;
using GuestLedger.Application.Services;
using GuestLedger.Domain.Interfaces;
using GuestLedger.Infrastructure.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace GuestLedger.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReconciliationController : ControllerBase
{
    private readonly ReconciliationService _reconciliationService;
    private readonly IRoomRevenueRepository _roomRevenueRepository;
    private readonly IExtraPostingRepository _extraPostingRepository;
    private readonly IPosComparisonRepository _posComparisonRepository;
    private readonly IExtraVsFolioRepository _extraVsFolioRepository;
    private readonly IGlBreakdownRepository _glBreakdownRepository;
    private readonly IGlDeepAnalysisRepository _glDeepAnalysisRepository;
    private readonly ILogger<ReconciliationController> _logger;

    public ReconciliationController(
        ReconciliationService reconciliationService,
        IRoomRevenueRepository roomRevenueRepository,
        IExtraPostingRepository extraPostingRepository,
        IPosComparisonRepository posComparisonRepository,
        IExtraVsFolioRepository extraVsFolioRepository,
        IGlBreakdownRepository glBreakdownRepository,
        IGlDeepAnalysisRepository glDeepAnalysisRepository,
        ILogger<ReconciliationController> logger)
    {
        _reconciliationService = reconciliationService;
        _roomRevenueRepository = roomRevenueRepository;
        _extraPostingRepository = extraPostingRepository;
        _posComparisonRepository = posComparisonRepository;
        _extraVsFolioRepository = extraVsFolioRepository;
        _glBreakdownRepository = glBreakdownRepository;
        _glDeepAnalysisRepository = glDeepAnalysisRepository;
        _logger = logger;
    }

    /// <summary>
    /// Run reconciliation: check AI table, run SP if no data, compare with original
    /// </summary>
    [HttpPost("run")]
    public async Task<IActionResult> Run([FromBody] ReconciliationRequest request)
    {
        try
        {
            var response = await _reconciliationService.RunAsync(request);
            return Ok(response);
        }
        catch (ValidationException ex)
        {
            _logger.LogWarning("Validation failed: {Errors}", ex.Message);
            return BadRequest(new { errors = ex.Errors.Select(e => e.ErrorMessage).ToList() });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reconciliation failed for PropertyId={PropertyId}", request.PropertyId);
            return StatusCode(500, new { message = "An unexpected error occurred.", detail = ex.Message });
        }
    }

    /// <summary>
    /// Get per-reservation room revenue comparison: BreakUp (GL) vs FolioDetails (FO)
    /// </summary>
    [HttpGet("room-revenue-detail")]
    public async Task<IActionResult> GetRoomRevenueDetail(
        [FromQuery] int propertyId,
        [FromQuery] string date,
        CancellationToken ct)
    {
        try
        {
            if (!DateOnly.TryParse(date, out var parsedDate))
                return BadRequest(new { message = "Invalid date format. Use yyyy-MM-dd." });

            var results = await _roomRevenueRepository.CompareRoomRevenueAsync(propertyId, parsedDate, ct);
            return Ok(new
            {
                propertyId,
                date = parsedDate.ToString("yyyy-MM-dd"),
                totalReservations = results.Count,
                mismatchCount = results.Count(r => r.HasMismatch),
                reservations = results
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Room revenue detail failed for PropertyId={PropertyId}, Date={Date}", propertyId, date);
            return StatusCode(500, new { message = "An unexpected error occurred.", detail = ex.Message });
        }
    }

    /// <summary>
    /// Get per-reservation extra posting comparison: FO (ExtraPostingDetails) vs GL (DayEnd_Gl_ExtraPostingDetails)
    /// </summary>
    [HttpGet("extra-posting-detail")]
    public async Task<IActionResult> GetExtraPostingDetail(
        [FromQuery] int propertyId,
        [FromQuery] string date,
        CancellationToken ct)
    {
        try
        {
            if (!DateOnly.TryParse(date, out var parsedDate))
                return BadRequest(new { message = "Invalid date format. Use yyyy-MM-dd." });

            var results = await _extraPostingRepository.CompareExtraPostingsAsync(propertyId, parsedDate, ct);
            return Ok(new
            {
                propertyId,
                date = parsedDate.ToString("yyyy-MM-dd"),
                totalReservations = results.Count,
                mismatchCount = results.Count(r => r.HasMismatch),
                reservations = results
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Extra posting detail failed for PropertyId={PropertyId}, Date={Date}", propertyId, date);
            return StatusCode(500, new { message = "An unexpected error occurred.", detail = ex.Message });
        }
    }

    /// <summary>
    /// Compare POS Bill To Room (Categlog_vrV2.Paytrans) vs FO ExtraPostingDetails
    /// </summary>
    [HttpGet("pos-to-room")]
    public async Task<IActionResult> GetPosToRoomComparison(
        [FromQuery] int propertyId,
        [FromQuery] string date,
        CancellationToken ct)
    {
        try
        {
            if (!DateOnly.TryParse(date, out var parsedDate))
                return BadRequest(new { message = "Invalid date format. Use yyyy-MM-dd." });

            var results = await _posComparisonRepository.ComparePosToRoomAsync(propertyId, parsedDate, ct);
            return Ok(new
            {
                propertyId,
                date = parsedDate.ToString("yyyy-MM-dd"),
                totalOrders = results.Count,
                mismatchCount = results.Count(r => r.HasMismatch),
                missingInFo = results.Count(r => r.FoAmount == 0 && r.PosAmount != 0),
                missingInPos = results.Count(r => r.PosAmount == 0 && r.FoAmount != 0),
                orders = results
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "POS to room comparison failed for PropertyId={PropertyId}, Date={Date}", propertyId, date);
            return StatusCode(500, new { message = "An unexpected error occurred.", detail = ex.Message });
        }
    }

    /// <summary>
    /// Investigate a specific POS order mismatch — check void status in FO, POS, and void request log
    /// </summary>
    [HttpGet("pos-investigate")]
    public async Task<IActionResult> InvestigatePosOrder(
        [FromQuery] int propertyId,
        [FromQuery] string orderNo,
        [FromQuery] string date,
        CancellationToken ct)
    {
        try
        {
            if (!DateOnly.TryParse(date, out var parsedDate))
                return BadRequest(new { message = "Invalid date format." });

            var result = await _posComparisonRepository.InvestigateOrderAsync(propertyId, orderNo, parsedDate, ct);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "POS investigation failed for OrderNo={OrderNo}", orderNo);
            return StatusCode(500, new { message = "An unexpected error occurred.", detail = ex.Message });
        }
    }

    /// <summary>
    /// Compare Extra Postings vs Folio entries — find duplicates, missing, amount/tax mismatches
    /// </summary>
    [HttpGet("extra-vs-folio")]
    public async Task<IActionResult> GetExtraVsFolioComparison(
        [FromQuery] int propertyId,
        [FromQuery] string date,
        CancellationToken ct)
    {
        try
        {
            if (!DateOnly.TryParse(date, out var parsedDate))
                return BadRequest(new { message = "Invalid date format." });

            var results = await _extraVsFolioRepository.CompareExtraVsFolioAsync(propertyId, parsedDate, ct);
            return Ok(new
            {
                propertyId,
                date = parsedDate.ToString("yyyy-MM-dd"),
                totalIssues = results.Count,
                duplicateCount = results.Count(r => r.IsDuplicateInFolio),
                missingInFolioCount = results.Count(r => r.IsMissingInFolio),
                orphanInFolioCount = results.Count(r => r.IsOrphanInFolio),
                amountMismatchCount = results.Count(r => r.HasNetAmountMismatch),
                taxMismatchCount = results.Count(r => r.HasTaxMismatch),
                issues = results
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Extra vs Folio comparison failed for PropertyId={PropertyId}, Date={Date}", propertyId, date);
            return StatusCode(500, new { message = "An unexpected error occurred.", detail = ex.Message });
        }
    }

    /// <summary>
    /// GL Category Breakdown: eFinancials vs AI per revenue category
    /// </summary>
    [HttpGet("gl-breakdown")]
    public async Task<IActionResult> GetGlBreakdown(
        [FromQuery] int propertyId,
        [FromQuery] string date,
        CancellationToken ct)
    {
        try
        {
            if (!DateOnly.TryParse(date, out var parsedDate))
                return BadRequest(new { message = "Invalid date format." });

            var result = await _glBreakdownRepository.GetGlBreakdownAsync(propertyId, parsedDate, ct);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GL breakdown failed for PropertyId={PropertyId}, Date={Date}", propertyId, date);
            return StatusCode(500, new { message = "An unexpected error occurred.", detail = ex.Message });
        }
    }

    /// <summary>
    /// GL Deep Analysis: BreakUp by Room Category + Charge Code, Tax by Type, GL entries, Missing nights
    /// </summary>
    [HttpGet("gl-deep-analysis")]
    public async Task<IActionResult> GetGlDeepAnalysis(
        [FromQuery] int propertyId,
        [FromQuery] string date,
        CancellationToken ct)
    {
        try
        {
            if (!DateOnly.TryParse(date, out var parsedDate))
                return BadRequest(new { message = "Invalid date format." });

            var result = await _glDeepAnalysisRepository.GetDeepAnalysisAsync(propertyId, parsedDate, ct);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GL deep analysis failed for PropertyId={PropertyId}, Date={Date}", propertyId, date);
            return StatusCode(500, new { message = "An unexpected error occurred.", detail = ex.Message });
        }
    }
}
