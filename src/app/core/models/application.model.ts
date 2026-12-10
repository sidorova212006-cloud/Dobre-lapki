import { Animal } from './animal.model';

export type ApplicationStatus = 'pending' | 'approved' | 'rejected';

export interface Application {
  id: number;
  animal: Animal;
  status: ApplicationStatus;
  fullName: string;
  email: string;
  phone: string;
  about: string;
  /** ISO-дата создания заявки. */
  createdAt: string;
  /** Автор заявки; null — историческая заявка. */
  userId?: number | null;
}

export interface CreateApplicationDto {
  animalId: number;
  fullName: string;
  email: string;
  phone: string;
  about: string;
}

export interface UpdateApplicationStatusDto {
  status: ApplicationStatus;
}

export const APPLICATION_STATUS_LABEL: Record<ApplicationStatus, string> = {
  pending: 'На рассмотрении',
  approved: 'Одобрено',
  rejected: 'Отказано',
};
