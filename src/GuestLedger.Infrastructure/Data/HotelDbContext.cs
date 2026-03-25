using GuestLedger.Domain.SourceEntities;
using Microsoft.EntityFrameworkCore;

namespace GuestLedger.Infrastructure.Data;

/// <summary>
/// EF Core DbContext for HotelResWeb database.
/// Source tables are READ-ONLY (no SaveChanges except for AI table).
/// </summary>
public class HotelDbContext : DbContext
{
    public HotelDbContext(DbContextOptions<HotelDbContext> options) : base(options) { }

    // Properties & Settings
    public DbSet<PropertyEntity> Properties => Set<PropertyEntity>();
    public DbSet<FOSettingsEntity> FOSettings => Set<FOSettingsEntity>();
    public DbSet<ChargeCodeEntity> ChargeCodes => Set<ChargeCodeEntity>();
    public DbSet<RoomDetailEntity> RoomDetails => Set<RoomDetailEntity>();

    // Reservations
    public DbSet<InhouseReservationHeader> InhouseReservationHeaders => Set<InhouseReservationHeader>();
    public DbSet<CheckedOutReservationHeader> CheckedOutReservationHeaders => Set<CheckedOutReservationHeader>();
    public DbSet<InHouseReservationDetail> InHouseReservationDetails => Set<InHouseReservationDetail>();
    public DbSet<CheckedOutReservationDetail> CheckedOutReservationDetails => Set<CheckedOutReservationDetail>();

    // Guest Profiles
    public DbSet<InHouseReservationProfile> InHouseReservationProfiles => Set<InHouseReservationProfile>();
    public DbSet<CheckedOutReservationProfile> CheckedOutReservationProfiles => Set<CheckedOutReservationProfile>();
    public DbSet<GuestProfile> GuestProfiles => Set<GuestProfile>();
    public DbSet<GuestProfileType> GuestProfileTypes => Set<GuestProfileType>();

    // Folios
    public DbSet<FolioHeaderEntity> FolioHeaders => Set<FolioHeaderEntity>();
    public DbSet<FolioDetailEntity> FolioDetails => Set<FolioDetailEntity>();
    public DbSet<FolioDetailHistoryEntity> FolioDetailsHistory => Set<FolioDetailHistoryEntity>();
    public DbSet<FoliowiseTaxDetailEntity> FoliowiseTaxDetails => Set<FoliowiseTaxDetailEntity>();
    public DbSet<FoliowiseTaxDetailHistoryEntity> FoliowiseTaxDetailsHistory => Set<FoliowiseTaxDetailHistoryEntity>();

    // Postings
    public DbSet<ExtraPostingDetailEntity> ExtraPostingDetails => Set<ExtraPostingDetailEntity>();
    public DbSet<DayEndGlExtraPostingDetailEntity> DayEndGlExtraPostingDetails => Set<DayEndGlExtraPostingDetailEntity>();
    public DbSet<FolioWisePostingBreakUpEntity> FolioWisePostingBreakUp => Set<FolioWisePostingBreakUpEntity>();
    public DbSet<FolioWisePostingBreakUpWiseTaxEntity> FolioWisePostingBreakUpWiseTax => Set<FolioWisePostingBreakUpWiseTaxEntity>();

    // Settlements & Transfers
    public DbSet<BillSettlementDetailEntity> BillSettlementDetails => Set<BillSettlementDetailEntity>();
    public DbSet<FolioTransferLogEntity> FolioTransferLog => Set<FolioTransferLogEntity>();

    // Reference tables
    public DbSet<RoomCategoryEntity> RoomCategories => Set<RoomCategoryEntity>();
    public DbSet<TaxTypeEntity> TaxTypes => Set<TaxTypeEntity>();

    // Extra Posting Tax
    public DbSet<ExtraPostingDetailWiseTaxEntity> ExtraPostingDetailWiseTaxes => Set<ExtraPostingDetailWiseTaxEntity>();

    // Void tracking
    public DbSet<VoidExtraPostingDetailEntity> VoidExtraPostingDetails => Set<VoidExtraPostingDetailEntity>();
    public DbSet<VoidRequestLogEntity> VoidRequestLogs => Set<VoidRequestLogEntity>();

    // Guest Ledger
    public DbSet<DayEndSummaryGuestLedgerEntity> DayEndSummaryGuestLedger => Set<DayEndSummaryGuestLedgerEntity>();
    public DbSet<AiGuestLedgerEntity> AiGuestLedger => Set<AiGuestLedgerEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // All source tables are read-only (no tracking by default)
        // Use .AsNoTracking() in queries

        // FOSettings has no identity — PropertyId is the key
        modelBuilder.Entity<FOSettingsEntity>().HasKey(e => e.PropertyId);
    }
}
