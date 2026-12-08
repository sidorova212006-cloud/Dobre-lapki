-- 00_create_database.sql
-- Создаёт базу данных приложения. Запускать, подключившись к служебной базе
-- postgres (не к самой создаваемой базе):
--
--   psql -h localhost -U postgres -d postgres -f database/00_create_database.sql
--
-- Повторный запуск безопасен: существующая база не пересоздаётся.
-- Используется psql-команда \gexec; в pgAdmin выполните CREATE DATABASE вручную
-- (правый клик по Databases → Create → Database: имя dobre_lapki, Owner postgres, Encoding UTF8).
SELECT 'CREATE DATABASE "dobre_lapki" WITH OWNER = postgres ENCODING = ''UTF8'' TEMPLATE = template0'
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'dobre_lapki')\gexec
