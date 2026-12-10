import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';

import { USER_ROLE_LABEL, AdminUser, UserRole } from '../../../core/models/user.model';
import { AdminService } from '../../../core/services/admin.service';
import { SessionService } from '../../../core/services/session.service';
import { ToastService } from '../../../core/services/toast.service';
import { errorMessage } from '../../../core/utils/async-state';
import { BadgeComponent, BadgeTone } from '../../../shared/ui/badge/badge';
import { ButtonComponent } from '../../../shared/ui/button/button';
import { EmptyStateComponent } from '../../../shared/ui/empty-state/empty-state';
import { ErrorStateComponent } from '../../../shared/ui/error-state/error-state';
import { IconComponent } from '../../../shared/ui/icon/icon';
import { InputComponent } from '../../../shared/ui/input/input';
import { SkeletonComponent } from '../../../shared/ui/skeleton/skeleton';

const PAGE_SIZE = 20;

@Component({
  selector: 'app-admin-users',
  imports: [
    ReactiveFormsModule,
    BadgeComponent,
    ButtonComponent,
    EmptyStateComponent,
    ErrorStateComponent,
    IconComponent,
    InputComponent,
    SkeletonComponent,
  ],
  templateUrl: './users.html',
  styleUrl: './users.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUsersPage {
  private readonly admin = inject(AdminService);
  private readonly session = inject(SessionService);
  private readonly toast = inject(ToastService);

  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly page = signal(1);
  protected readonly rows = signal<AdminUser[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly busyId = signal<number | null>(null);
  protected readonly me = this.session.user;
  protected readonly skeletons = Array.from({ length: 5 }, (_, index) => index);
  protected readonly pageSize = PAGE_SIZE;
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

    this.admin
      .getUsers({
        page: this.page(),
        pageSize: PAGE_SIZE,
        search: this.search.value,
      })
      .subscribe({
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

  protected submitSearch(): void {
    this.page.set(1);
    this.load();
  }

  protected resetSearch(): void {
    this.search.reset('');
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

  protected canManage(user: AdminUser): boolean {
    return user.role !== 'admin' && user.id !== this.me()?.id;
  }

  protected roleLabel(role: UserRole): string {
    return USER_ROLE_LABEL[role] ?? role;
  }

  protected roleTone(role: UserRole): BadgeTone {
    if (role === 'admin') return 'soft';
    if (role === 'moderator') return 'approved';
    return 'neutral';
  }

  protected statusText(user: AdminUser): string {
    return user.isBlocked ? 'Заблокирован' : 'Активен';
  }

  protected statusTone(user: AdminUser): BadgeTone {
    return user.isBlocked ? 'rejected' : 'approved';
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

  protected toggleBlock(user: AdminUser): void {
    if (!this.canManage(user) || this.busyId() !== null) return;

    this.busyId.set(user.id);
    const request = user.isBlocked
      ? this.admin.unblock(user.id)
      : this.admin.block(user.id);

    request.subscribe({
      next: (updated) => {
        this.rows.update((rows) =>
          rows.map((row) => (row.id === updated.id ? updated : row)),
        );
        this.busyId.set(null);
        this.toast.success(
          updated.isBlocked
            ? `Пользователь ${updated.email} заблокирован`
            : `Пользователь ${updated.email} разблокирован`,
        );
      },
      error: (error: unknown) => {
        this.busyId.set(null);
        this.toast.error(errorMessage(error));
      },
    });
  }
}
