-- 02_seed_data.sql — демонстрационные данные каталога и заявок.
-- Скрипт идемпотентен: повторный запуск не создаёт дубликатов.
--
-- Демо-пользователь SQL-скриптом НЕ создаётся: PasswordHash/PasswordSalt
-- генерируются C#-классом PasswordHasher (PBKDF2), воспроизвести их в SQL нельзя.
-- Демо-аккаунт доступен только в InMemory-режиме; в Postgres-режиме
-- пользователь регистрируется через UI/API.

SET client_encoding = 'UTF8';

BEGIN;

-- Животные: вставляем только те, которых ещё нет (сравнение по имени без регистра).
WITH seed (name, type, gender, age_years, breed, description, health, sterilized, vaccinated, arrived_at) AS (
    VALUES
        ('Мурка'::varchar, 'cat', 'female', 1::double precision, 'Домашняя короткошёрстная'::varchar, 'Ласковая и спокойная кошка. Обожает сидеть на коленях и мурчать под любимую передачу. Отлично ладит с детьми и другими животными.'::text, 'в норме'::varchar, true, true, '2026-09-28'::date),
        ('Рекс', 'dog', 'male', 2, 'Лабрадор', 'Активный и очень дружелюбный пёс. Любит бегать, играть с мячом и учиться новым командам. Ищет семью, готовую к прогулкам.', 'в норме', true, true, '2026-09-20'),
        ('Луна', 'cat', 'female', 4, 'Британская короткошёрстная', 'Спокойная кошка с мягкой плюшевой шёрсткой. Ненавязчива, но всегда рядом. Хорошо переносит одиночество.', 'в норме', true, true, '2026-08-15'),
        ('Бим', 'dog', 'male', 5, 'Метис', 'Верный и умный пёс. Знает базовые команды, спокоен на поводке. Будет идеальным компаньоном для семьи с детьми.', 'в норме', true, true, '2026-07-30'),
        ('Персик', 'cat', 'male', 0.6, 'Домашняя короткошёрстная', 'Озорной котёнок-непоседа. Любит играть с бантиками и исследовать всё вокруг. Растёт ручным и общительным.', 'в норме', false, true, '2026-10-01'),
        ('Найда', 'dog', 'female', 3, 'Овчарка', 'Умная и преданная собака. Отличный охранник и нежная подруга. Нужны регулярные нагрузки и внимание.', 'в норме', true, true, '2026-06-11'),
        ('Симба', 'cat', 'male', 2, 'Мейн-кун', 'Крупный и величественный кот с добрым сердцем. Спокоен, ласков, любит наблюдать с высоты. Настоящий друг семьи.', 'в норме', true, true, '2026-09-05'),
        ('Белла', 'dog', 'female', 1, 'Джек-рассел', 'Энергичная и весёлая девочка. Обожает игры и активные прогулки. Подойдёт активным хозяевам.', 'в норме', false, true, '2026-09-30'),
        ('Багира', 'cat', 'female', 6, 'Домашняя короткошёрстная', 'Взрослая кошка с характером. Ценит личное пространство, но отвечает нежностью тем, кто заслужил доверие.', 'в норме', true, true, '2026-05-02'),
        ('Лео', 'dog', 'male', 0.8, 'Метис', 'Молодой пёс, полный энтузиазма. Быстро учится, обожает людей и других собак. Ищет терпеливого хозяина.', 'в норме', false, true, '2026-10-05'),
        ('Тимка', 'cat', 'male', 3, 'Домашняя короткошёрстная', 'Общительный кот-компаньон. Разговорчив, любит внимание и охотно спит рядом с хозяином.', 'в норме', true, true, '2026-08-01'),
        ('Арчи', 'dog', 'male', 7, 'Такса', 'Спокойный и ласковый пёс в зрелом возрасте. Идеален для размеренной жизни. Очень привязан к человеку.', 'в норме', true, true, '2026-04-18'),
        ('Джесси', 'dog', 'female', 2, 'Хаски', 'Красавица с голубыми глазами и добрым нравом. Нужны долгие прогулки и простор для активности.', 'в норме', true, true, '2026-09-12'),
        ('Пушок', 'other', 'male', 1, 'Декоративный кролик', 'Мягкий и пушистый кролик. Спокойный и аккуратный, отлично подойдёт для семьи, которая ищет необычного питомца.', 'в норме', false, false, '2026-07-07'),
        ('Муся', 'cat', 'female', 1, 'Домашняя короткошёрстная', 'Игривая и любопытная кошка. Быстро привыкает к дому и людям, любит активные игры и ласку.', 'в норме', true, true, '2026-09-25')
)
INSERT INTO animals (name, type, gender, age_years, breed, description, health, sterilized, vaccinated, arrived_at)
SELECT s.name, s.type, s.gender, s.age_years, s.breed, s.description, s.health, s.sterilized, s.vaccinated, s.arrived_at
FROM seed s
WHERE NOT EXISTS (SELECT 1 FROM animals a WHERE lower(a.name) = lower(s.name));

-- Фотографии: по 3 штуки каждому животному, только если их ещё нет.
WITH seed (name, slug) AS (
    VALUES
        ('Мурка'::varchar, 'cat-1'::text),
        ('Рекс', 'dog-1'),
        ('Луна', 'cat-2'),
        ('Бим', 'dog-2'),
        ('Персик', 'cat-3'),
        ('Найда', 'dog-3'),
        ('Симба', 'cat-4'),
        ('Белла', 'dog-4'),
        ('Багира', 'cat-5'),
        ('Лео', 'dog-5'),
        ('Тимка', 'cat-6'),
        ('Арчи', 'dog-6'),
        ('Джесси', 'dog-7'),
        ('Пушок', 'other-1'),
        ('Муся', 'cat-7')
)
INSERT INTO animal_photos (animal_id, url)
SELECT a.id, 'https://picsum.photos/seed/dp-' || s.slug || '-' || g.n || '/800/800'
FROM seed s
JOIN animals a ON lower(a.name) = lower(s.name)
CROSS JOIN generate_series(1, 3) AS g(n)
WHERE NOT EXISTS (SELECT 1 FROM animal_photos p WHERE p.animal_id = a.id);

-- Заявки: связка по имени животного, защита от повторной вставки по (animal_id, email).
INSERT INTO adoption_applications (animal_id, status, full_name, email, phone, about, created_at)
SELECT a.id, 'approved', 'Анна Смирнова', 'user@example.com', '+7 900 000-00-00',
       'Опыт содержания кошек более пяти лет, живу в квартире без других животных.',
       '2026-09-30 10:12:00+00'::timestamptz
FROM animals a
WHERE lower(a.name) = 'мурка'
  AND NOT EXISTS (SELECT 1 FROM adoption_applications x
                  WHERE x.animal_id = a.id AND lower(x.email) = 'user@example.com');

INSERT INTO adoption_applications (animal_id, status, full_name, email, phone, about, created_at)
SELECT a.id, 'pending', 'Анна Смирнова', 'user@example.com', '+7 900 000-00-00',
       'Готова забрать котёнка, есть всё необходимое для ухода и игр.',
       '2026-10-08 16:40:00+00'::timestamptz
FROM animals a
WHERE lower(a.name) = 'персик'
  AND NOT EXISTS (SELECT 1 FROM adoption_applications x
                  WHERE x.animal_id = a.id AND lower(x.email) = 'user@example.com');

COMMIT;
