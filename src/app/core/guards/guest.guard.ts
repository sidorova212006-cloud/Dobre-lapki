import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';

import { SessionService } from '../services/session.service';

/** Не пускает авторизованных на страницы входа и регистрации. */
export const guestGuard: CanActivateFn = () => {
  const session = inject(SessionService);
  const router = inject(Router);

  return session.ensureLoaded().pipe(map((user) => (user ? router.createUrlTree(['/']) : true)));
};
