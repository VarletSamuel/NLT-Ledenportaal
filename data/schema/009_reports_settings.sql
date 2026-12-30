-- Reports as they were prepared for mailing, and settings the club can change.

CREATE TABLE reports (
    id           integer     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    member_id    integer     NOT NULL REFERENCES members ON DELETE CASCADE,
    period_start date        NOT NULL,
    period_end   date        NOT NULL,
    file_name    text        NOT NULL,
    pdf          bytea       NOT NULL,
    recipients   text[]      NOT NULL,  -- filled in in the mail app; the portal can't know if the mail was sent
    created_by   integer     NOT NULL REFERENCES users,
    created_at   timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT reports_end_after_start CHECK (period_end >= period_start)
);

CREATE INDEX reports_member ON reports (member_id, created_at);

CREATE TABLE settings (
    key   text PRIMARY KEY,
    value text NOT NULL
);
