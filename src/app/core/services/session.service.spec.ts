import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { User } from '../models/user.model';
import { SessionService } from './session.service';

const USER: User = {
  id: 1,
  name: 'Анна',
  email: 'user@example.com',
  phone: '+7 900 000-00-00',
  avatar: 'https://example.com/avatar.png',
  role: 'user',
};

describe('SessionService', () => {
  let service: SessionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    service = TestBed.inject(SessionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('восстанавливает сессию через /users/me и кэширует результат', () => {
    service.ensureLoaded().subscribe();
    service.ensureLoaded().subscribe();

    const request = http.expectOne('/api/v1/users/me');
    expect(request.request.method).toBe('GET');
    expect(request.request.withCredentials).toBeTrue();
    request.flush(USER);

    expect(service.user()).toEqual(USER);
    expect(service.isAuthenticated()).toBeTrue();
    http.expectNone('/api/v1/users/me');
  });

  it('считает гостём при 401 от /users/me', () => {
    let result: User | null | undefined;
    service.ensureLoaded().subscribe((user) => (result = user));

    http.expectOne('/api/v1/users/me').flush(
      { code: 'unauthorized', message: 'Не авторизован', traceId: 'trace-1' },
      { status: 401, statusText: 'Unauthorized' },
    );

    expect(result).toBeNull();
    expect(service.user()).toBeNull();
    expect(service.isAuthenticated()).toBeFalse();
  });

  it('входит через API с флагом remember', () => {
    service
      .login({ email: 'user@example.com', password: 'password123', remember: true })
      .subscribe();

    const request = http.expectOne('/api/v1/users/login');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      email: 'user@example.com',
      password: 'password123',
      remember: true,
    });
    request.flush(USER);

    expect(service.user()).toEqual(USER);
    expect(service.isAuthenticated()).toBeTrue();
  });

  it('регистрирует пользователя и запоминает его', () => {
    service
      .register({ name: 'Анна', email: 'anna@example.com', password: 'secret123' })
      .subscribe();

    const request = http.expectOne('/api/v1/users/register');
    expect(request.request.body).toEqual({
      name: 'Анна',
      email: 'anna@example.com',
      phone: null,
      password: 'secret123',
    });
    request.flush({ ...USER, email: 'anna@example.com' });

    expect(service.user()?.email).toBe('anna@example.com');
  });

  it('обновляет профиль через API', () => {
    service
      .login({ email: 'user@example.com', password: 'password123', remember: true })
      .subscribe();
    http.expectOne('/api/v1/users/login').flush(USER);

    service
      .updateProfile({
        name: 'Анна Смирнова',
        email: 'user@example.com',
        phone: '+7 900 111-22-33',
      })
      .subscribe();

    const request = http.expectOne('/api/v1/users/1');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      name: 'Анна Смирнова',
      email: 'user@example.com',
      phone: '+7 900 111-22-33',
    });
    request.flush({ ...USER, name: 'Анна Смирнова' });

    expect(service.user()?.name).toBe('Анна Смирнова');
  });

  it('выходит: очищает сессию и удаляет cookie на сервере', () => {
    service
      .login({ email: 'user@example.com', password: 'password123', remember: true })
      .subscribe();
    http.expectOne('/api/v1/users/login').flush(USER);

    service.logout();

    const request = http.expectOne('/api/v1/users/logout');
    expect(request.request.method).toBe('POST');
    request.flush(null);

    expect(service.user()).toBeNull();
    expect(service.isAuthenticated()).toBeFalse();
  });
});
