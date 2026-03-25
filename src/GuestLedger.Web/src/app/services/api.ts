import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  Property,
  HotelDateResponse,
  ReconciliationRequest,
  ReconciliationResponse,
  RoomRevenueDetailResponse,
  ExtraPostingDetailResponse,
  PosToRoomResponse,
  PosOrderInvestigation,
  ExtraVsFolioResponse,
  GlBreakdownResponse,
  GlDeepAnalysisResponse,
} from '../models/reconciliation.model';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private baseUrl = '/api';

  constructor(private http: HttpClient) {}

  getProperties(): Observable<Property[]> {
    return this.http.get<Property[]>(`${this.baseUrl}/properties`);
  }

  getHotelDate(propertyId: number): Observable<HotelDateResponse> {
    return this.http.get<HotelDateResponse>(`${this.baseUrl}/properties/${propertyId}/hotel-date`);
  }

  runReconciliation(request: ReconciliationRequest): Observable<ReconciliationResponse> {
    return this.http.post<ReconciliationResponse>(`${this.baseUrl}/reconciliation/run`, request);
  }

  getRoomRevenueDetail(propertyId: number, date: string): Observable<RoomRevenueDetailResponse> {
    return this.http.get<RoomRevenueDetailResponse>(
      `${this.baseUrl}/reconciliation/room-revenue-detail?propertyId=${propertyId}&date=${date}`
    );
  }

  getExtraPostingDetail(propertyId: number, date: string): Observable<ExtraPostingDetailResponse> {
    return this.http.get<ExtraPostingDetailResponse>(
      `${this.baseUrl}/reconciliation/extra-posting-detail?propertyId=${propertyId}&date=${date}`
    );
  }

  getPosToRoomComparison(propertyId: number, date: string): Observable<PosToRoomResponse> {
    return this.http.get<PosToRoomResponse>(
      `${this.baseUrl}/reconciliation/pos-to-room?propertyId=${propertyId}&date=${date}`
    );
  }

  investigatePosOrder(propertyId: number, orderNo: string, date: string): Observable<PosOrderInvestigation> {
    return this.http.get<PosOrderInvestigation>(
      `${this.baseUrl}/reconciliation/pos-investigate?propertyId=${propertyId}&orderNo=${orderNo}&date=${date}`
    );
  }

  getExtraVsFolioComparison(propertyId: number, date: string): Observable<ExtraVsFolioResponse> {
    return this.http.get<ExtraVsFolioResponse>(
      `${this.baseUrl}/reconciliation/extra-vs-folio?propertyId=${propertyId}&date=${date}`
    );
  }

  getGlBreakdown(propertyId: number, date: string): Observable<GlBreakdownResponse> {
    return this.http.get<GlBreakdownResponse>(
      `${this.baseUrl}/reconciliation/gl-breakdown?propertyId=${propertyId}&date=${date}`
    );
  }

  getGlDeepAnalysis(propertyId: number, date: string): Observable<GlDeepAnalysisResponse> {
    return this.http.get<GlDeepAnalysisResponse>(
      `${this.baseUrl}/reconciliation/gl-deep-analysis?propertyId=${propertyId}&date=${date}`
    );
  }
}
