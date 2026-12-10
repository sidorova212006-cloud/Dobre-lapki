import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';

import { SessionService } from '../services/session.service';

/** Пускает только авторизованных, иначе редирект на /login с возвратом назад. */
export const authGuard: CanActivateFn = (_route, state) => {
  const session = inject(SessionService);
  const router = inject(Router);

  return session.ensureLoaded().pipe(
    map((user) =>
      user
        ? true
        : router.createUrlTree(['/login'], { queryParams: { redirect: state.url } }),
    ),
  );
};
