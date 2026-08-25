-- 002: demo data — the three events plus a realistic spread of RSVPs.
--
-- Idempotent on purpose: the Docker container also runs backend/seed.sql on
-- first boot, so this migration must be a no-op on an already-seeded database
-- while still filling an empty one (a fresh volume, a CI database, a colleague
-- who only ran the API).

INSERT INTO events (event_id, name, description, event_date, max_capacity) VALUES
(
    1,
    'Summer Soundwave Festival',
    'An outdoor music festival across 3 stages featuring headline acts and emerging artists.',
    '2026-09-15 18:00:00',
    200
),
(
    2,
    'Acoustic Night at The Venue',
    'An intimate acoustic session followed by a fan Q&A with the artist.',
    '2026-09-28 20:00:00',
    50
),
(
    3,
    'Meet & Greet — VIP Experience',
    'Exclusive meet and greet with behind-the-scenes studio access. Very limited spots.',
    '2026-10-05 15:00:00',
    20
)
ON CONFLICT (event_id) DO NOTHING;

-- Inserting explicit ids leaves the SERIAL sequence at 1, so the next INSERT
-- that omits event_id would collide with row 1. Fast-forward it.
SELECT setval(
    pg_get_serial_sequence('events', 'event_id'),
    GREATEST((SELECT MAX(event_id) FROM events), 1)
);

-- Named fans, so the RSVP list reads like real signups rather than filler.
-- ON CONFLICT leans on the unique index from 001 (event_id, email).
INSERT INTO rsvps (event_id, fan_name, email, created_at) VALUES
-- Summer Soundwave Festival — plenty of room left (5 / 200)
(1, 'Ava Chen',        'ava.chen@example.com',      '2026-08-01 09:12:00'),
(1, 'Ben Okafor',      'ben.okafor@example.com',    '2026-08-02 14:30:00'),
(1, 'Chloe Martin',    'chloe.martin@example.com',  '2026-08-04 08:05:00'),
(1, 'Diego Alvarez',   'diego.alvarez@example.com', '2026-08-07 19:47:00'),
(1, 'Emma Novak',      'emma.novak@example.com',    '2026-08-11 11:20:00'),
-- Acoustic Night — nearly full once the filler below lands (47 / 50)
(2, 'Farah Haddad',    'farah.haddad@example.com',  '2026-08-03 10:00:00'),
(2, 'Grace Lin',       'grace.lin@example.com',     '2026-08-05 16:42:00'),
(2, 'Hugo Bernard',    'hugo.bernard@example.com',  '2026-08-09 21:15:00'),
-- Meet & Greet — sold out once the filler below lands (20 / 20)
(3, 'Isla Fitzgerald', 'isla.fitzgerald@example.com', '2026-08-02 07:55:00'),
(3, 'Jonas Weber',     'jonas.weber@example.com',     '2026-08-02 08:01:00')
ON CONFLICT (event_id, email) DO NOTHING;

-- Bulk filler that pushes each event to an interesting capacity: one nearly
-- full, one sold out. Generated rather than typed out so the intent stays
-- readable.
INSERT INTO rsvps (event_id, fan_name, email, created_at)
SELECT
    2,
    'Fan ' || i,
    'acoustic.fan' || i || '@example.com',
    TIMESTAMP '2026-08-10 09:00:00' + (i * INTERVAL '17 minutes')
FROM generate_series(1, 44) AS i
ON CONFLICT (event_id, email) DO NOTHING;

INSERT INTO rsvps (event_id, fan_name, email, created_at)
SELECT
    3,
    'Fan ' || i,
    'vip.fan' || i || '@example.com',
    TIMESTAMP '2026-08-06 12:00:00' + (i * INTERVAL '23 minutes')
FROM generate_series(1, 18) AS i
ON CONFLICT (event_id, email) DO NOTHING;
