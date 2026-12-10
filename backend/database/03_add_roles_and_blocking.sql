-- 03_add_roles_and_blocking.sql — роли, блокировка пользователей и связь заявок.
-- Идемпотентный апгрейд существующей базы (порядок применения: 00 → 01 → 02 → 03).
-- Повторный запуск ничего не меняет.

SET client_encoding = 'UTF8';

BEGIN;

-- Роль пользователя: user | moderator | admin.
ALTER TABLE users
    ADD COLUMN IF NOT EXISTS role text NOT NULL DEFAULT 'user'
        CHECK (role IN ('user', 'moderator', 'admin'));

-- Блокировка аккаунта (живая cookie перестаёт действовать).
ALTER TABLE users
    ADD COLUMN IF NOT EXISTS is_blocked boolean NOT NULL DEFAULT false;

-- Дата регистрации (для сортировки в админ-списке).
ALTER TABLE users
    ADD COLUMN IF NOT EXISTS created_at timestamptz NOT NULL DEFAULT now();

-- Автор заявки. NULL — «историческая» заявка, созданная до появления авторизации.
ALTER TABLE adoption_applications
    ADD COLUMN IF NOT EXISTS user_id integer NULL REFERENCES users(id) ON DELETE SET NULL;

CREATE INDEX IF NOT EXISTS ix_applications_user ON adoption_applications (user_id);

COMMIT;
