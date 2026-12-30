-- Feedback from coaches, with who may see it.

CREATE TABLE feedback (
    id            integer     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    member_id     integer     NOT NULL REFERENCES members ON DELETE CASCADE,
    author_id     integer     NOT NULL REFERENCES users,
    feedback_date date        NOT NULL,
    sport_code    text        REFERENCES sports,  -- empty: general feedback
    visibility    text        NOT NULL CHECK (visibility IN (
                      'head_coach',  -- the head coach, admins and the author
                      'coaches',     -- every coach of the member
                      'shared'       -- also in the report for the member and parents
                  )),
    body          text        NOT NULL,
    created_at    timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX feedback_member ON feedback (member_id, feedback_date);
