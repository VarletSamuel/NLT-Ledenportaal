-- The stages a member goes through: instap, vervolgtraject, selectie.

CREATE TABLE trajectory_steps (
    id            integer     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    member_id     integer     NOT NULL REFERENCES members ON DELETE CASCADE,
    stage_code    text        NOT NULL REFERENCES trajectory_stages,
    decision_code text        NOT NULL REFERENCES trajectory_decisions,
    decision_date date        NOT NULL,
    reason        text,       -- internal, never shown in a report
    decided_by    integer     NOT NULL REFERENCES users,
    created_at    timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX trajectory_steps_member ON trajectory_steps (member_id, decision_date);
