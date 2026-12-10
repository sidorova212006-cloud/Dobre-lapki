import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, map, of, shareReplay, tap, throwError } from 'rxjs';

import { LoginDto, RegisterDto, UpdateUserDto, User } from '../models/user.model';
import { ToastService } from './toast.service';
import { UsersService } from './users.service';

/**
 * Сессия пользователя на серверной cookie.
 * Профиль хранится только в памяти и восстанавливается через GET /users/me.
 */
@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly users = inject(UsersService);
  private readonly toast = inject(ToastService);

  private readonly state = signal<User | null>(null);
  private loaded = false;
  private loading$: Observable<User | null> | null = null;

  readonly user = this.state.asReadonly();
  readonly isAuthenticated = computed(() => this.state() !== null);
  readonly isStaff = computed(() => {
    const role = this.state()?.role;
    return role === 'moderator' || role === 'admin';
  });
  readonly isAdmin = computed(() => this.state()?.role === 'admin');

  /** Загружает текущего пользователя один раз; 401 и прочие ошибки означают гостя. */
  ensureLoaded(): Observable<User | null> {
    if (this.loaded) {
      return of(this.state());
    }
    if (this.loading$) {
      return this.loading$;
    }

    const request$ = this.users.me().pipe(
      map((user) => {
        this.setUser(user);
        return user as User | null;
      }),
      catchError(() => {
        this.loaded = true;
        this.loading$ = null;
        this.state.set(null);
        return of<User | null>(null);
      }),
      shareReplay(1),
    );

    this.loading$ = request$;
    return request$;
  }

  login(dto: LoginDto): Observable<User> {
    return this.users.login(dto).pipe(tap((user) => this.setUser(user)));
  }

  register(dto: RegisterDto): Observable<User> {
    return this.users.register(dto).pipe(tap((user) => this.setUser(user)));
  }

  logout(): void {
    this.reset();
    this.users.logout().subscribe({ error: () => undefined });
    this.toast.info('Вы вышли из аккаунта');
  }

  updateProfile(dto: UpdateUserDto): Observable<User> {
    const current = this.state();
    if (!current) {
      return throwError(() => new Error('Пользователь не авторизован'));
    }

    return this.users
      .update(current.id, dto)
      .pipe(tap((user) => this.setUser(user)));
  }

  /** Сбрасывает локальную сессию (например, при 401 от API). */
  reset(): void {
    this.state.set(null);
    this.loaded = true;
    this.loading$ = null;
  }

  private setUser(user: User): void {
    this.state.set(user);
    this.loaded = true;
    this.loading$ = null;
  }
}
