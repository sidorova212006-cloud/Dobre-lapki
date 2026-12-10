import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  CanActivateFn,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { Observable, firstValueFrom, of } from 'rxjs';

import { User } from '../models/user.model';
import { SessionService } from '../services/session.service';
import { adminGuard } from './admin.guard';
import { authGuard } from './auth.guard';
import { guestGuard } from './guest.guard';
import { staffGuard } from './staff.guard';

function userWithRole(role: User['role']): User {
  return {
    id: 1,
    name: 'Тест',
    email: 'test@example.com',
    phone: '',
    avatar: '',
    role,
  };
}

describe('guards', () => {
  let currentUser: User | null;

  beforeEach(() => {
    currentUser = null;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: SessionService,
          useValue: { ensureLoaded: (): Observable<User | null> => of(currentUser) },
        },
      ],
    });
  });

  const state = { url: '/admin/users' } as RouterStateSnapshot;
  const route = {} as ActivatedRouteSnapshot;

  async function run(guard: CanActivateFn): Promise<boolean | UrlTree> {
    return firstValueFrom(
      TestBed.runInInjectionContext(() => guard(route, state)) as Observable<boolean | UrlTree>,
    );
  }

  it('authGuard пускает авторизованного', async () => {
    currentUser = userWithRole('moderator');
    expect(await run(authGuard)).toBeTrue();
  });

  it('authGuard гостя отправляет на /login с redirect', async () => {
    const tree = (await run(authGuard)) as UrlTree;
    expect(tree).toBeInstanceOf(UrlTree);
    expect(tree.queryParams['redirect']).toBe('/admin/users');
  });

  it('guestGuard пускает гостя и уводит авторизованного на главную', async () => {
    expect(await run(guestGuard)).toBeTrue();

    currentUser = userWithRole('user');
    const tree = (await run(guestGuard)) as UrlTree;
    expect(tree.toString()).toBe('/');
  });

  it('staffGuard пускает moderator/admin, user ведёт на главную, гостя — на вход', async () => {
    const guestTree = (await run(staffGuard)) as UrlTree;
    expect(guestTree.queryParams['redirect']).toBe('/admin/users');

    currentUser = userWithRole('user');
    expect(((await run(staffGuard)) as UrlTree).toString()).toBe('/');

    currentUser = userWithRole('moderator');
    expect(await run(staffGuard)).toBeTrue();

    currentUser = userWithRole('admin');
    expect(await run(staffGuard)).toBeTrue();
  });

  it('adminGuard пускает только admin', async () => {
    const guestTree = (await run(adminGuard)) as UrlTree;
    expect(guestTree.queryParams['redirect']).toBe('/admin/users');

    currentUser = userWithRole('user');
    expect(((await run(adminGuard)) as UrlTree).toString()).toBe('/');

    currentUser = userWithRole('moderator');
    expect(((await run(adminGuard)) as UrlTree).toString()).toBe('/');

    currentUser = userWithRole('admin');
    expect(await run(adminGuard)).toBeTrue();
  });

  it('guards используют Router из окружения', () => {
    expect(TestBed.inject(Router)).toBeTruthy();
  });
});
