import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { LocalizedText } from '../forms/form-model';
import { API_BASE } from './services.api';

export interface StaffMember {
  id: string;
  email: string;
  displayName: string;
  role: string | null;
  agencyId: string | null;
  isActive: boolean;
  mfaEnabled: boolean;
}

export interface AgencyItem {
  id: string;
  code: string;
  name: LocalizedText;
}

@Injectable({ providedIn: 'root' })
export class AdminApi {
  private readonly http = inject(HttpClient);

  staff(): Observable<StaffMember[]> {
    return this.http.get<StaffMember[]>(`${API_BASE}/admin/staff`);
  }

  agencies(): Observable<AgencyItem[]> {
    return this.http.get<AgencyItem[]>(`${API_BASE}/admin/agencies`);
  }

  lookup(email: string): Observable<StaffMember> {
    return this.http.get<StaffMember>(`${API_BASE}/admin/users/lookup`, { params: new HttpParams().set('email', email) });
  }

  assign(id: string, role: string | null, agencyId: string | null): Observable<StaffMember> {
    return this.http.put<StaffMember>(`${API_BASE}/admin/users/${encodeURIComponent(id)}/assignment`, { role, agencyId });
  }

  disable(id: string): Observable<StaffMember> {
    return this.http.post<StaffMember>(`${API_BASE}/admin/users/${encodeURIComponent(id)}/disable`, {});
  }

  enable(id: string): Observable<StaffMember> {
    return this.http.post<StaffMember>(`${API_BASE}/admin/users/${encodeURIComponent(id)}/enable`, {});
  }
}
