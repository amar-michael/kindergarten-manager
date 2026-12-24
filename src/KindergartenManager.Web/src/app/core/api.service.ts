import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ChargePreview,
  ChildDetails,
  ChildSummary,
  CreateChildRequest,
  FamilySummary,
  KindergartenSummary,
  UpdateChildRequest,
} from './api.models';

/**
 * All calls to the server go through here. The paths start with /api, which
 * the development server forwards to the C# API (see proxy.conf.json).
 */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  getKindergartens(): Observable<KindergartenSummary[]> {
    return this.http.get<KindergartenSummary[]>('/api/kindergartens');
  }

  updateKindergartenColor(kindergartenId: number, themeColor: string | null): Observable<void> {
    return this.http.put<void>(`/api/kindergartens/${kindergartenId}/theme-color`, { themeColor });
  }

  getChildren(kindergartenId: number, includeLeft = false): Observable<ChildSummary[]> {
    const params = new HttpParams().set('includeLeft', includeLeft);
    return this.http.get<ChildSummary[]>(`/api/kindergartens/${kindergartenId}/children`, { params });
  }

  getFamilies(): Observable<FamilySummary[]> {
    return this.http.get<FamilySummary[]>('/api/families');
  }

  getChild(id: number): Observable<ChildDetails> {
    return this.http.get<ChildDetails>(`/api/children/${id}`);
  }

  createChild(request: CreateChildRequest): Observable<ChildDetails> {
    return this.http.post<ChildDetails>('/api/children', request);
  }

  updateChild(id: number, request: UpdateChildRequest): Observable<ChildDetails> {
    return this.http.put<ChildDetails>(`/api/children/${id}`, request);
  }

  /** @param fromMonth "yyyy-MM", as an <input type="month"> gives it. */
  startExtendedDay(childId: number, fromMonth: string): Observable<ChildDetails> {
    return this.http.post<ChildDetails>(`/api/children/${childId}/extended-day`, { fromMonth: `${fromMonth}-01` });
  }

  /** @param lastMonth "yyyy-MM": the last month that is still charged. */
  stopExtendedDay(childId: number, lastMonth: string): Observable<ChildDetails> {
    return this.http.post<ChildDetails>(`/api/children/${childId}/extended-day/stop`, { lastMonth: `${lastMonth}-01` });
  }

  /** @param month "yyyy-MM", as an <input type="month"> gives it. */
  getChargePreview(childId: number, month: string, campDays = 0): Observable<ChargePreview> {
    const params = new HttpParams().set('month', `${month}-01`).set('campDays', campDays);
    return this.http.get<ChargePreview>(`/api/children/${childId}/charge-preview`, { params });
  }
}
