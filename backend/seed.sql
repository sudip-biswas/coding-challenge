-- Seeded automatically by Docker on first run.
-- Do NOT modify this file — create new tables in your own migrations or inline SQL.

CREATE TABLE IF NOT EXISTS events (
    event_id     SERIAL PRIMARY KEY,
    name         VARCHAR(200) NOT NULL,
    description  TEXT,
    event_date   TIMESTAMP    NOT NULL,
    max_capacity INT          NOT NULL CHECK (max_capacity > 0),
    created_at   TIMESTAMP    NOT NULL DEFAULT NOW()
);

INSERT INTO events (name, description, event_date, max_capacity) VALUES
(
    'Summer Soundwave Festival',
    'An outdoor music festival across 3 stages featuring headline acts and emerging artists.',
    '2026-09-15 18:00:00',
    200
),
(
    'Acoustic Night at The Venue',
    'An intimate acoustic session followed by a fan Q&A with the artist.',
    '2026-09-28 20:00:00',
    50
),
(
    'Meet & Greet — VIP Experience',
    'Exclusive meet and greet with behind-the-scenes studio access. Very limited spots.',
    '2026-10-05 15:00:00',
    20
);
