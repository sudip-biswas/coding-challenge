-- 001: rsvps table — one row per fan signed up for an event.

CREATE TABLE IF NOT EXISTS rsvps (
    rsvp_id    SERIAL PRIMARY KEY,
    event_id   INT          NOT NULL REFERENCES events(event_id) ON DELETE CASCADE,
    fan_name   VARCHAR(200) NOT NULL,
    email      VARCHAR(320) NOT NULL,
    created_at TIMESTAMP    NOT NULL DEFAULT NOW()
);

-- A fan can only RSVP once per event.
CREATE UNIQUE INDEX IF NOT EXISTS ux_rsvps_event_email
    ON rsvps (event_id, email);
