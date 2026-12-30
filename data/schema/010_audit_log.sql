-- Who changed what, and when.

CREATE TABLE audit_log (
    id          bigint      GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    occurred_at timestamptz NOT NULL DEFAULT now(),
    user_id     integer     REFERENCES users,
    action      text        NOT NULL,
    entity      text        NOT NULL,
    entity_id   integer,
    member_id   integer,    -- no foreign key: the line about a removal has to outlive the member
    details     jsonb
);

CREATE INDEX audit_log_member ON audit_log (member_id);
CREATE INDEX audit_log_entity ON audit_log (entity, entity_id);
