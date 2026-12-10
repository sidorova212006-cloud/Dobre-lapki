import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

import { ErrorResponse } from '../models/api-error';
import { SessionService } from '../services/session.service';
import { ToastService } from '../services/toast.service';

const AUTH_ENDPOINTS = ['/users/login', '/users/register', '/users/logout', '/users/me'];

function serverMessage(error: HttpErrorResponse, fallback: string): string {
  const payload = error.error as ErrorResponse | string | null;
  if (typeof payload === 'string' && payload.trim()) {
    return payload;
  }
  if (typeof payload === 'object' && payload?.message) {
    return payload.message;
  }
  return fallback;
}

/** Реагирует на 401 (сброс сессии и вход) и 403 (сообщение сервера). */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(SessionService);
  const toast = inject(ToastService);
  const router = inject(Router);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse) {
        const isAuthEndpoint = AUTH_ENDPOINTS.some((path) => request.url.includes(path));

        if (error.status === 401 && !isAuthEndpoint) {
          session.reset();
          const redirect = router.url;
          void router.navigate(['/login'], {
            queryParams: redirect && redirect !== '/' ? { redirect } : {},
          });
        } else if (error.status === 403 && !request.url.includes('/users/login')) {
          toast.error(serverMessage(error, 'Доступ запрещён'));
        }
      }

      return throwError(() => error);
    }),
  );
};
