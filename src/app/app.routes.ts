import { Routes } from '@angular/router';
import { adminGuard } from './core/guards/admin.guard';
import { authGuard } from './core/guards/auth.guard';
import { guestGuard } from './core/guards/guest.guard';
import { staffGuard } from './core/guards/staff.guard';

export const routes: Routes = [
  {
    path: '',
    title: 'Добрые лапки — приют для животных',
    loadComponent: () => import('./pages/home/home').then((m) => m.HomePage),
  },
  {
    path: 'animals',
    title: 'Все животные — Добрые лапки',
    loadComponent: () => import('./pages/catalog/catalog').then((m) => m.CatalogPage),
  },
  {
    path: 'animals/:id',
    title: 'Карточка животного — Добрые лапки',
    loadComponent: () => import('./pages/animal-detail/animal-detail').then((m) => m.AnimalDetailPage),
  },
  {
    path: 'login',
    title: 'Вход — Добрые лапки',
    canActivate: [guestGuard],
    loadComponent: () => import('./pages/login/login').then((m) => m.LoginPage),
  },
  {
    path: 'register',
    title: 'Регистрация — Добрые лапки',
    canActivate: [guestGuard],
    loadComponent: () => import('./pages/register/register').then((m) => m.RegisterPage),
  },
  {
    path: 'apply/:animalId',
    title: 'Заявка на усыновление — Добрые лапки',
    canActivate: [authGuard],
    loadComponent: () => import('./pages/apply/apply').then((m) => m.ApplyPage),
  },
  {
    path: 'profile',
    title: 'Профиль — Добрые лапки',
    canActivate: [authGuard],
    loadComponent: () => import('./pages/profile/profile').then((m) => m.ProfilePage),
  },
  {
    path: 'favorites',
    title: 'Избранное — Добрые лапки',
    loadComponent: () => import('./pages/favorites/favorites').then((m) => m.FavoritesPage),
  },
  {
    path: 'applications',
    title: 'Заявки — Добрые лапки',
    canActivate: [staffGuard],
    loadComponent: () =>
      import('./pages/applications/applications').then((m) => m.ApplicationsPage),
  },
  {
    path: 'admin/users',
    title: 'Пользователи — Добрые лапки',
    canActivate: [adminGuard],
    loadComponent: () =>
      import('./pages/admin/users/users').then((m) => m.AdminUsersPage),
  },
  {
    path: 'about',
    title: 'О нас — Добрые лапки',
    loadComponent: () => import('./pages/about/about').then((m) => m.AboutPage),
  },
  {
    path: 'contacts',
    title: 'Контакты — Добрые лапки',
    loadComponent: () => import('./pages/contacts/contacts').then((m) => m.ContactsPage),
  },
  {
    path: '**',
    title: 'Страница не найдена — Добрые лапки',
    loadComponent: () => import('./pages/not-found/not-found').then((m) => m.NotFoundPage),
  },
];
