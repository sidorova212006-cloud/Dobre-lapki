import { HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import {
  Application,
  ApplicationStatus,
  CreateApplicationDto,
  UpdateApplicationStatusDto,
} from '../models/application.model';
import { PagedResult } from '../models/paged-result';
import { ApiService } from './api.service';

/** Запросы заявок на усыновление. */
@Injectable({ providedIn: 'root' })
export class ApplicationsService {
  private readonly api = inject(ApiService);

  /** Заявки текущего пользователя, сначала новые. */
  getMy(page = 1, pageSize = 100): Observable<PagedResult<Application>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.api.get<PagedResult<Application>>('/applications/my', params);
  }

  /** Все заявки — только для сотрудников. */
  getAll(
    status?: ApplicationStatus | null,
    page = 1,
    pageSize = 20,
  ): Observable<PagedResult<Application>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (status) {
      params = params.set('status', status);
    }
    return this.api.get<PagedResult<Application>>('/applications', params);
  }

  getById(id: number): Observable<Application> {
    return this.api.get<Application>(`/applications/${id}`);
  }

  create(dto: CreateApplicationDto): Observable<Application> {
    return this.api.post<Application>('/applications', dto);
  }

  updateStatus(id: number, status: ApplicationStatus): Observable<Application> {
    const body: UpdateApplicationStatusDto = { status };
    return this.api.put<Application>(`/applications/${id}`, body);
  }
}
