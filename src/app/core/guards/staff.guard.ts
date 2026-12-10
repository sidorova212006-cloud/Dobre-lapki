import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';

import { SessionService } from '../services/session.service';

/** Пускает модераторов и администраторов; гостя ведёт на вход. */
export const staffGuard: CanActivateFn = (_route, state) => {
  const session = inject(SessionService);
  const router = inject(Router);

  return session.ensureLoaded().pipe(
    map((user) => {
      if (!user) {
        return router.createUrlTree(['/login'], { queryParams: { redirect: state.url } });
      }
      return user.role === 'moderator' || user.role === 'admin'
        ? true
        : router.createUrlTree(['/']);
    }),
  );
};
