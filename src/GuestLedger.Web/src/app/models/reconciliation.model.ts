export interface Property {
  propertyId: number;
  propertyName: string;
  propertyCode: string | null;
}

export interface HotelDateResponse {
  propertyId: number;
  hotelDate: string;
}

export interface ReconciliationRequest {
  propertyId: number;
  dateFrom: string;
  dateTo: string;
}

export interface DailyComparison {
  businessDate: string;
  openingBalance: number;
  closingBalance: number;
  // GL (eFinancials)
  gl_Room_Rev: number;
  gl_ExtraANDRest: number;
  gL_Discount: number;
  gL_Rebates: number;
  gL_Advance: number;
  gl_Refund: number;
  gl_Settlements: number;
  directEntries: number;
  taxRemoval: number;
  // AI Guest Ledger
  roomRev: number;
  restAndExtra: number;
  discount: number;
  rebates: number;
  advance: number;
  refund: number;
  settlements: number;
  // Differences
  diff_RoomRev: number;
  diff_RestAndExtra: number;
  diff_Discount: number;
  diff_Rebates: number;
  diff_Advance: number;
  diff_Refund: number;
  diff_Settlements: number;
  hasDifferences: boolean;
}

export interface RevenueMismatch {
  revType: string;
  glRevenue: number;
  foRevenu: number;
  diffTotal: number;
}

export interface BalanceMismatch {
  reservationHeaderID: number;
  reservationNo: string;
  prevDate: string;
  prevClosing: number;
  currDate: string;
  currOpening: number;
  difference: number;
}

export interface ReconciliationResponse {
  propertyId: number;
  dateFrom: string;
  dateTo: string;
  hotelDate: string;
  runId: string;
  totalDays: number;
  daysWithDifferences: number;
  dailyComparisons: DailyComparison[];
  revenueMismatches: RevenueMismatch[];
  balanceMismatches: BalanceMismatch[];
}

export interface ReservationRoomRevenue {
  reservationHeaderId: number;
  reservationNo: string;
  roomNo: string;
  guestName: string;
  gL_RoomCharge: number;
  gL_RoomTax: number;
  gL_Total: number;
  fO_RoomCharge: number;
  fO_RoomTax: number;
  fO_Total: number;
  gL_BreakUpCount: number;
  fO_FolioCount: number;
  diff_RoomCharge: number;
  diff_RoomTax: number;
  diff_Total: number;
  hasRoomTransfer: boolean;
  hasMismatch: boolean;
  hasChargeMismatch: boolean;
  hasTaxMismatch: boolean;
  hasDuplicateBreakUp: boolean;
  hasDuplicateFolio: boolean;
  isMissingInBreakUp: boolean;
  isMissingInFolio: boolean;
  issueType: string;
  detailBreakdown: string;
  correctionSuggestion: string;
  taxBreakdown: TaxTypeDetailItem[];
  taxBreakdownDetail: string;
}

export interface TaxTypeDetailItem {
  taxType: string;
  glAmount: number;
  foAmount: number;
  difference: number;
  hasMismatch: boolean;
  isMissingInFolio: boolean;
  isMissingInBreakUp: boolean;
}

export interface RoomRevenueDetailResponse {
  propertyId: number;
  date: string;
  totalReservations: number;
  mismatchCount: number;
  reservations: ReservationRoomRevenue[];
}

export interface ReservationExtraPosting {
  reservationHeaderId: number;
  reservationNo: string;
  roomNo: string;
  guestName: string;
  fO_FnB: number;
  fO_ExtraRev: number;
  fO_Discount: number;
  fO_Rebates: number;
  fO_Advance: number;
  fO_AdvanceRefund: number;
  fO_Total: number;
  gL_FnB: number;
  gL_ExtraRev: number;
  gL_Discount: number;
  gL_Rebates: number;
  gL_Advance: number;
  gL_AdvanceRefund: number;
  gL_Total: number;
  diff_FnB: number;
  diff_ExtraRev: number;
  diff_Discount: number;
  diff_Rebates: number;
  diff_Advance: number;
  diff_AdvanceRefund: number;
  diff_Total: number;
  hasMismatch: boolean;
}

export interface ExtraPostingDetailResponse {
  propertyId: number;
  date: string;
  totalReservations: number;
  mismatchCount: number;
  reservations: ReservationExtraPosting[];
}

export interface PosToRoomOrder {
  orderNo: string;
  posAmount: number;
  foAmount: number;
  difference: number;
  hasMismatch: boolean;
  status: string;
}

export interface PosToRoomResponse {
  propertyId: number;
  date: string;
  totalOrders: number;
  mismatchCount: number;
  missingInFo: number;
  missingInPos: number;
  orders: PosToRoomOrder[];
}

export interface PosOrderInvestigation {
  orderNo: string;
  posAmount: number;
  foAmount: number;
  isVoidedInFo: boolean;
  foVoidDate: string | null;
  hasVoidRequest: boolean;
  voidRequestDocumentNo: string | null;
  voidRequestDate: string | null;
  isVoidedInPos: boolean;
  isActiveInPos: boolean;
  posBillTotal: number;
  posBillToRoomAmount: number;
  posOtherPayments: number;
  hasSplitPayment: boolean;
  hasBillAmountMismatch: boolean;
  hasFoOvercharge: boolean;
  diagnosis: string;
  correctionType: string;
  correctionAction: string;
}

export interface ExtraVsFolioIssue {
  documentNo: string;
  refDocNo: string | null;
  reservationHeaderId: number;
  reservationNo: string | null;
  roomNo: string | null;
  drcr: string | null;
  isBillToRoom: boolean;
  eP_ChargeAmount: number;
  eP_OrginalAmount: number;
  eP_TaxAmount: number;
  folio_ChargeAmount: number;
  folio_TaxAmount: number;
  folio_EntryCount: number;
  folio_DRCR: string | null;
  diff_NetAmount: number;
  diff_TaxAmount: number;
  diff_TotalAmount: number;
  isMissingInFolio: boolean;
  isOrphanInFolio: boolean;
  isDuplicateInFolio: boolean;
  hasNetAmountMismatch: boolean;
  hasTaxMismatch: boolean;
  hasDRCRMismatch: boolean;
  hasBillToRoomIssue: boolean;
  hasEPAmountIssue: boolean;
  hasAnyIssue: boolean;
  issueType: string;
  detailBreakdown: string;
  correctionSuggestion: string;
}

export interface ExtraVsFolioResponse {
  propertyId: number;
  date: string;
  totalIssues: number;
  duplicateCount: number;
  missingInFolioCount: number;
  orphanInFolioCount: number;
  amountMismatchCount: number;
  taxMismatchCount: number;
  issues: ExtraVsFolioIssue[];
}

export interface GlCategoryComparison {
  category: string;
  glNarration: string;
  glAmount: number;
  aiAmount: number;
  difference: number;
  hasMismatch: boolean;
}

export interface GlBreakdownResponse {
  propertyId: number;
  date: string;
  categories: GlCategoryComparison[];
  mismatchCount: number;
  totalGlAmount: number;
  totalAiAmount: number;
  totalDifference: number;
}

export interface BreakUpCategoryRow { roomCategory: string; chargeCode: string; revenue: number; tax: number; total: number; }
export interface BreakUpTaxRow { taxType: string; amount: number; }
export interface RoomCategoryComparison {
  roomCategory: string;
  breakUp_Revenue: number; breakUp_Tax: number; breakUp_Total: number;
  folio_Revenue: number; folio_Tax: number; folio_Total: number;
  diff_Revenue: number; diff_Tax: number; diff_Total: number;
  hasMismatch: boolean;
}
export interface MissingFolioNight { reservationHeaderId: number; reservationNo: string; roomNo: string; issue: string; }

export interface TaxBreakdownItem { taxType: string; amount: number; percentage: number; }
export interface CategoryTaxComparison {
  chargeCode: string;
  chargeTotal: number;
  taxTotal: number;
  grandTotal: number;
  expectedTaxRate: number;
  taxBreakdown: TaxBreakdownItem[];
}

export interface CategoryComparisonRow {
  category: string;
  glNarration: string;
  glAmount: number;
  breakUpRevenue: number;
  breakUpTax: number;
  breakUpTotal: number;
  difference: number;
  hasMismatch: boolean;
}

export interface GlNarrationComparison {
  roomCategory: string;
  chargeCode: string;
  glChargeType: string;
  txnNo: string;
  glAmount: number;
  breakUpAmount: number;
  difference: number;
  hasMismatch: boolean;
  narration: string;
}

export interface GlUnmatchedEntry {
  txnNo: string;
  narration: string;
  accCode: string;
  drCr: string;
  amount: number;
}

export interface GlCorrectionEntry {
  accountName: string;
  accCode: string;
  debitAmount: number;
  creditAmount: number;
  narration: string;
}

export interface CorrectionSuggestion {
  rootCause: string;
  description: string;
  severity: string;
  steps: string[];
  journalEntries: GlCorrectionEntry[];
}

export interface GlTransactionDiagnosis {
  txnNo: string;
  txnType: string;
  txnPrefix: string;
  businessDate: string;
  postedDate: string;
  daysAfterBusinessDate: number;
  roomSaleAmount: number;
  revenueTotal: number;
  taxTotal: number;
  entryCount: number;
  narrationSummary: string[];
  diagnosis: string;
  impact: string;
  correctionAction: string;
  severity: string;
  correctionEntries: GlCorrectionEntry[];
}

export interface GlDeepAnalysisResponse {
  propertyId: number;
  date: string;
  breakUpCategories: BreakUpCategoryRow[];
  breakUpTotal: number;
  breakUpTaxes: BreakUpTaxRow[];
  breakUpTaxTotal: number;
  glTaxes: BreakUpTaxRow[];
  glTaxTotal: number;
  categoryComparisons: CategoryComparisonRow[];
  categoryTaxComparisons: CategoryTaxComparison[];
  roomCategoryComparisons: RoomCategoryComparison[];
  narrationComparisons: GlNarrationComparison[];
  glUnmatchedEntries: GlUnmatchedEntry[];
  transactionDiagnoses: GlTransactionDiagnosis[];
  correctionSuggestions: CorrectionSuggestion[];
  missingNights: MissingFolioNight[];
}
