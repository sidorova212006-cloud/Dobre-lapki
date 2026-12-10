import { HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { AdminUser } from '../models/user.model';
import { PagedResult } from '../models/paged-result';
import { ApiService } from './api.service';

export interface AdminUsersQuery {
  page: number;
  pageSize: number;
  search?: string;
}

/** Административные запросы: список пользователей и блокировка. */
@Injectable({ providedIn: 'root' })
export class AdminService {
  private readonly api = inject(ApiService);

  getUsers(query: AdminUsersQuery): Observable<PagedResult<AdminUser>> {
    let params = new HttpParams()
      .set('page', query.page)
      .set('pageSize', query.pageSize);

    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }

    return this.api.get<PagedResult<AdminUser>>('/admin/users', params);
  }

  block(id: number): Observable<AdminUser> {
    return this.api.put<AdminUser>(`/admin/users/${id}/block`, {});
  }

  unblock(id: number): Observable<AdminUser> {
    return this.api.put<AdminUser>(`/admin/users/${id}/unblock`, {});
  }
}
