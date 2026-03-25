import { Component, OnInit, ChangeDetectorRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../services/api';
import { Property, ReconciliationResponse, RoomRevenueDetailResponse, ExtraPostingDetailResponse, PosToRoomResponse, PosOrderInvestigation, ExtraVsFolioResponse, GlBreakdownResponse, GlDeepAnalysisResponse } from '../../models/reconciliation.model';

@Component({
  selector: 'app-reconciliation',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './reconciliation.html',
  styleUrl: './reconciliation.scss',
})
export class Reconciliation implements OnInit {
  properties: Property[] = [];
  selectedPropertyId: number | null = null;
  selectedDate = '';
  hotelDate: string | null = null;
  maxDate: string | null = null;

  loading = false;
  loadingProperties = true;
  loadingHotelDate = false;
  errorMessage = '';
  successMessage = '';

  result: ReconciliationResponse | null = null;
  roomRevenueDetail: RoomRevenueDetailResponse | null = null;
  extraPostingDetail: ExtraPostingDetailResponse | null = null;
  posToRoomDetail: PosToRoomResponse | null = null;
  posInvestigation: PosOrderInvestigation | null = null;
  extraVsFolioDetail: ExtraVsFolioResponse | null = null;
  glBreakdown: GlBreakdownResponse | null = null;
  glDeepAnalysis: GlDeepAnalysisResponse | null = null;
  loadingGlBreakdown = false;
  loadingGlDeep = false;
  selectedFolioIssueDoc: string | null = null;
  selectedRoomRevResId: number | null = null;
  loadingExtraVsFolio = false;
  investigatingOrder = '';
  loadingDetail = false;
  loadingExtraDetail = false;
  loadingPosDetail = false;
  loadingInvestigation = false;

  constructor(private api: ApiService, private cdr: ChangeDetectorRef) {}

  ngOnInit(): void {
    this.loadProperties();
  }

  private loadProperties(): void {
    this.loadingProperties = true;
    this.errorMessage = '';
    this.api.getProperties().subscribe({
      next: (props) => {
        this.properties = props;
        this.loadingProperties = false;
        if (props.length === 0) this.errorMessage = 'No properties found';
        this.cdr.detectChanges();
      },
      error: (err) => {
        this.errorMessage = 'Failed to load properties: ' + (err.error?.detail || err.message);
        this.loadingProperties = false;
        setTimeout(() => this.loadProperties(), 3000);
      },
    });
  }

  onPropertyChange(): void {
    this.hotelDate = null;
    this.maxDate = null;
    this.selectedDate = '';
    this.result = null;
    this.errorMessage = '';
    this.successMessage = '';
    if (!this.selectedPropertyId) return;

    this.loadingHotelDate = true;
    this.api.getHotelDate(this.selectedPropertyId).subscribe({
      next: (res) => {
        this.hotelDate = res.hotelDate;
        const hd = new Date(res.hotelDate);
        hd.setDate(hd.getDate() - 1);
        this.maxDate = this.fmtDate(hd);
        this.selectedDate = this.maxDate; // default to yesterday (hotel date - 1)
        this.loadingHotelDate = false;
        this.cdr.detectChanges();
      },
      error: () => { this.errorMessage = 'Failed to load hotel date'; this.loadingHotelDate = false; },
    });
  }

  get canRun(): boolean {
    return !!this.selectedPropertyId && !!this.selectedDate && !this.loading;
  }

  get dateError(): string {
    if (!this.selectedDate) return '';
    if (this.maxDate && this.selectedDate > this.maxDate)
      return `Date cannot be on or after hotel date (${this.hotelDate})`;
    return '';
  }

  runReconciliation(): void {
    if (!this.canRun || this.dateError) return;
    this.loading = true;
    this.errorMessage = '';
    this.successMessage = '';
    this.result = null;

    // Send same date as both dateFrom and dateTo (single day)
    this.api.runReconciliation({
      propertyId: this.selectedPropertyId!,
      dateFrom: this.selectedDate,
      dateTo: this.selectedDate,
    }).subscribe({
      next: (res) => {
        this.result = res;
        this.successMessage = `Reconciliation complete: ${res.totalDays} day(s), ${res.daysWithDifferences} with differences, ${res.balanceMismatches.length} balance mismatches`;
        this.loading = false;
        this.cdr.detectChanges();
      },
      error: (err) => {
        this.errorMessage = err.error?.detail || err.message || 'Reconciliation failed';
        this.loading = false;
      },
    });
  }

  getPropertyName(): string {
    const p = this.properties.find(x => x.propertyId === this.selectedPropertyId);
    return p ? (p.propertyCode ? `${p.propertyName} (${p.propertyCode})` : p.propertyName) : '—';
  }

  fmt(v: number | null): string {
    return v == null ? '—' : v.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  }

  diffCls(v: number): string {
    return Math.abs(v) > 0.5 ? 'diff-nonzero' : 'diff-zero';
  }

  loadExtraPostingDetail(): void {
    if (!this.selectedPropertyId || !this.selectedDate) return;
    this.loadingExtraDetail = true;
    this.extraPostingDetail = null;
    this.api.getExtraPostingDetail(this.selectedPropertyId, this.selectedDate).subscribe({
      next: (res) => {
        this.extraPostingDetail = res;
        this.loadingExtraDetail = false;
        this.cdr.detectChanges();
      },
      error: (err) => {
        this.errorMessage = 'Failed to load extra posting detail: ' + (err.error?.detail || err.message);
        this.loadingExtraDetail = false;
      },
    });
  }

  loadGlDeepAnalysis(): void {
    if (!this.selectedPropertyId || !this.selectedDate) return;
    this.loadingGlDeep = true;
    this.glDeepAnalysis = null;
    this.api.getGlDeepAnalysis(this.selectedPropertyId, this.selectedDate).subscribe({
      next: (res) => { this.glDeepAnalysis = res; this.loadingGlDeep = false; this.cdr.detectChanges(); },
      error: (err) => { this.errorMessage = 'GL deep analysis failed: ' + (err.error?.detail || err.message); this.loadingGlDeep = false; },
    });
  }

  loadGlBreakdown(): void {
    if (!this.selectedPropertyId || !this.selectedDate) return;
    this.loadingGlBreakdown = true;
    this.glBreakdown = null;
    this.api.getGlBreakdown(this.selectedPropertyId, this.selectedDate).subscribe({
      next: (res) => { this.glBreakdown = res; this.loadingGlBreakdown = false; this.cdr.detectChanges(); },
      error: (err) => { this.errorMessage = 'GL breakdown failed: ' + (err.error?.detail || err.message); this.loadingGlBreakdown = false; },
    });
  }

  toggleRoomRevDetail(resId: number): void {
    this.selectedRoomRevResId = this.selectedRoomRevResId === resId ? null : resId;
  }

  toggleFolioIssueDetail(docNo: string): void {
    this.selectedFolioIssueDoc = this.selectedFolioIssueDoc === docNo ? null : docNo;
  }

  loadExtraVsFolio(): void {
    if (!this.selectedPropertyId || !this.selectedDate) return;
    this.loadingExtraVsFolio = true;
    this.extraVsFolioDetail = null;
    this.api.getExtraVsFolioComparison(this.selectedPropertyId, this.selectedDate).subscribe({
      next: (res) => { this.extraVsFolioDetail = res; this.loadingExtraVsFolio = false; this.cdr.detectChanges(); },
      error: (err) => { this.errorMessage = 'Extra vs Folio check failed: ' + (err.error?.detail || err.message); this.loadingExtraVsFolio = false; },
    });
  }

  investigateOrder(orderNo: string): void {
    if (!this.selectedPropertyId || !this.selectedDate) return;
    this.loadingInvestigation = true;
    this.investigatingOrder = orderNo;
    this.posInvestigation = null;
    this.api.investigatePosOrder(this.selectedPropertyId, orderNo, this.selectedDate).subscribe({
      next: (res) => { this.posInvestigation = res; this.loadingInvestigation = false; this.cdr.detectChanges(); },
      error: (err) => { this.errorMessage = 'Investigation failed: ' + (err.error?.detail || err.message); this.loadingInvestigation = false; },
    });
  }

  loadPosToRoomDetail(): void {
    if (!this.selectedPropertyId || !this.selectedDate) return;
    this.loadingPosDetail = true;
    this.posToRoomDetail = null;
    this.api.getPosToRoomComparison(this.selectedPropertyId, this.selectedDate).subscribe({
      next: (res) => { this.posToRoomDetail = res; this.loadingPosDetail = false; this.cdr.detectChanges(); },
      error: (err) => { this.errorMessage = 'Failed to load POS comparison: ' + (err.error?.detail || err.message); this.loadingPosDetail = false; },
    });
  }

  loadRoomRevenueDetail(): void {
    if (!this.selectedPropertyId || !this.selectedDate) return;
    this.loadingDetail = true;
    this.roomRevenueDetail = null;
    this.api.getRoomRevenueDetail(this.selectedPropertyId, this.selectedDate).subscribe({
      next: (res) => {
        this.roomRevenueDetail = res;
        this.loadingDetail = false;
        this.cdr.detectChanges();
      },
      error: (err) => {
        this.errorMessage = 'Failed to load room revenue detail: ' + (err.error?.detail || err.message);
        this.loadingDetail = false;
      },
    });
  }

  getGlAmountForCategory(roomCategory: string, chargeCode: string): number {
    if (!this.glDeepAnalysis?.narrationComparisons) return 0;
    const match = this.glDeepAnalysis.narrationComparisons.find(
      n => n.roomCategory === roomCategory && n.chargeCode === chargeCode
    );
    return match ? match.glAmount : 0;
  }

  getGlDiffForCategory(roomCategory: string, chargeCode: string): number {
    if (!this.glDeepAnalysis?.narrationComparisons) return 0;
    const match = this.glDeepAnalysis.narrationComparisons.find(
      n => n.roomCategory === roomCategory && n.chargeCode === chargeCode
    );
    return match ? match.difference : 0;
  }

  getGlRevenueTotal(): number {
    if (!this.glDeepAnalysis?.narrationComparisons) return 0;
    return this.glDeepAnalysis.narrationComparisons.reduce((sum, n) => sum + n.glAmount, 0);
  }

  getUnmatchedGlRevenue(): any[] {
    if (!this.glDeepAnalysis?.narrationComparisons) return [];
    return this.glDeepAnalysis.narrationComparisons.filter(n => n.roomCategory === '— Manual GL Entry —');
  }

  getGlTaxAmount(taxType: string): number {
    if (!this.glDeepAnalysis?.glTaxes) return 0;
    const match = this.glDeepAnalysis.glTaxes.find(t => t.taxType === taxType);
    return match ? match.amount : 0;
  }

  getGlTaxDiff(taxType: string): number {
    if (!this.glDeepAnalysis?.glTaxes) return 0;
    const buTax = this.glDeepAnalysis.breakUpTaxes.find(t => t.taxType === taxType);
    const glTax = this.glDeepAnalysis.glTaxes.find(t => t.taxType === taxType);
    return (glTax?.amount ?? 0) - (buTax?.amount ?? 0);
  }

  getNarrationMismatches(): any[] {
    if (!this.glDeepAnalysis?.narrationComparisons) return [];
    return this.glDeepAnalysis.narrationComparisons.filter(n => n.hasMismatch);
  }

  getJournalTotal(entries: any[], side: 'dr' | 'cr'): number {
    return entries.reduce((sum: number, e: any) => sum + (side === 'dr' ? e.debitAmount : e.creditAmount), 0);
  }

  getIssueDiagnoses(): any[] {
    if (!this.glDeepAnalysis?.transactionDiagnoses) return [];
    return this.glDeepAnalysis.transactionDiagnoses.filter(d => d.severity !== 'info');
  }

  private fmtDate(d: Date): string {
    return d.toISOString().split('T')[0];
  }
}
