export type UserRole = 'user' | 'moderator' | 'admin';

export interface User {
  id: number;
  name: string;
  email: string;
  phone: string;
  avatar: string;
  role: UserRole;
}

/** Пользователь в административном списке. */
export interface AdminUser {
  id: number;
  name: string;
  email: string;
  phone: string;
  role: UserRole;
  isBlocked: boolean;
  /** ISO-дата создания аккаунта. */
  createdAt: string;
}

export interface LoginDto {
  email: string;
  password: string;
  remember?: boolean;
}

export interface RegisterDto {
  name: string;
  email: string;
  phone?: string;
  password: string;
}

export interface UpdateUserDto {
  name: string;
  email: string;
  phone?: string;
}

export const USER_ROLE_LABEL: Record<UserRole, string> = {
  user: 'Пользователь',
  moderator: 'Модератор',
  admin: 'Администратор',
};
