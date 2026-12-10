import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import {
  APPLICATION_STATUS_LABEL,
  Application,
  ApplicationStatus,
} from '../../core/models/application.model';
import { ApplicationsService } from '../../core/services/applications.service';
import { ToastService } from '../../core/services/toast.service';
import { errorMessage } from '../../core/utils/async-state';
import { BadgeComponent } from '../../shared/ui/badge/badge';
import { ButtonComponent } from '../../shared/ui/button/button';
import { EmptyStateComponent } from '../../shared/ui/empty-state/empty-state';
import { ErrorStateComponent } from '../../shared/ui/error-state/error-state';
import { IconComponent } from '../../shared/ui/icon/icon';
import { ImgFallbackDirective } from '../../shared/ui/img-fallback/img-fallback.directive';
import { SkeletonComponent } from '../../shared/ui/skeleton/skeleton';

type StatusFilter = ApplicationStatus | 'all';

const PAGE_SIZE = 10;
const STATUSES: readonly ApplicationStatus[] = ['pending', 'approved', 'rejected'];

@Component({
  selector: 'app-applications',
  imports: [
    RouterLink,
    BadgeComponent,
    ButtonComponent,
    EmptyStateComponent,
    ErrorStateComponent,
    IconComponent,
    ImgFallbackDirective,
    SkeletonComponent,
  ],
  templateUrl: './applications.html',
  styleUrl: './applications.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ApplicationsPage {
  private readonly applicationsApi = inject(ApplicationsService);
  private readonly toast = inject(ToastService);

  protected readonly filter = signal<StatusFilter>('all');
  protected readonly page = signal(1);
  protected readonly rows = signal<Application[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly busyId = signal<number | null>(null);
  protected readonly skeletons = Array.from({ length: 4 }, (_, index) => index);
  protected readonly pageSize = PAGE_SIZE;
  protected readonly statusOptions = STATUSES;
  protected readonly statusLabel = APPLICATION_STATUS_LABEL;
  protected readonly filters: readonly { value: StatusFilter; label: string }[] = [
    { value: 'all', label: 'Все' },
    { value: 'pending', label: 'На рассмотрении' },
    { value: 'approved', label: 'Одобрено' },
    { value: 'rejected', label: 'Отказано' },
  ];
  protected readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZE)),
  );

  private requestId = 0;

  constructor() {
    this.load();
  }

  protected load(): void {
    const requestId = ++this.requestId;
    this.loading.set(true);
    this.error.set('');

    const current = this.filter();
    const status: ApplicationStatus | null = current === 'all' ? null : current;
    this.applicationsApi.getAll(status, this.page(), PAGE_SIZE).subscribe({
      next: (result) => {
        if (requestId !== this.requestId) return;
        this.rows.set(result.items);
        this.totalCount.set(result.totalCount);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        if (requestId !== this.requestId) return;
        this.error.set(errorMessage(error));
        this.loading.set(false);
      },
    });
  }

  protected selectFilter(value: StatusFilter): void {
    this.filter.set(value);
    this.page.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.page() <= 1) return;
    this.page.update((page) => page - 1);
    this.load();
  }

  protected nextPage(): void {
    if (this.page() >= this.totalPages()) return;
    this.page.update((page) => page + 1);
    this.load();
  }

  protected changeStatus(application: Application, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const status = select.value as ApplicationStatus;
    if (status === application.status || this.busyId() !== null) return;

    this.busyId.set(application.id);
    this.applicationsApi.updateStatus(application.id, status).subscribe({
      next: (updated) => {
        this.rows.update((rows) =>
          rows.map((row) => (row.id === updated.id ? updated : row)),
        );
        this.busyId.set(null);
        this.toast.success(`Статус заявки изменён: ${APPLICATION_STATUS_LABEL[updated.status]}`);
      },
      error: (error: unknown) => {
        select.value = application.status;
        this.busyId.set(null);
        this.toast.error(errorMessage(error));
      },
    });
  }

  protected formatDate(iso: string): string {
    const date = new Date(iso);
    if (Number.isNaN(date.getTime())) return '—';
    return new Intl.DateTimeFormat('ru-RU', {
      day: '2-digit',
      month: '2-digit',
      year: 'numeric',
    }).format(date);
  }
}
