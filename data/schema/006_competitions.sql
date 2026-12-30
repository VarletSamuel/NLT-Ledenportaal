-- Competitions and the results of our members.

CREATE TABLE competitions (
    id               integer     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name             text        NOT NULL,
    competition_date date        NOT NULL,
    location         text        NOT NULL,
    sport_code       text        NOT NULL REFERENCES sports,
    created_by       integer     NOT NULL REFERENCES users,
    created_at       timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT competitions_unique UNIQUE (name, competition_date)
);

CREATE INDEX competitions_date ON competitions (competition_date);

CREATE TABLE competition_results (
    id             integer       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    competition_id integer       NOT NULL REFERENCES competitions,
    member_id      integer       NOT NULL REFERENCES members ON DELETE CASCADE,
    event          text          NOT NULL DEFAULT '',  -- distance or event, such as "1/8 triatlon" or "400 m vrije slag"
    category       text,
    status         text          NOT NULL CHECK (status IN ('finished', 'dnf', 'dns', 'dsq')),
    total_s        numeric(8, 2) CHECK (total_s > 0),
    swim_s         numeric(8, 2) CHECK (swim_s > 0),
    t1_s           numeric(8, 2) CHECK (t1_s > 0),
    bike_s         numeric(8, 2) CHECK (bike_s > 0),
    t2_s           numeric(8, 2) CHECK (t2_s > 0),
    run_s          numeric(8, 2) CHECK (run_s > 0),
    overall_rank   integer       CHECK (overall_rank > 0),
    category_rank  integer       CHECK (category_rank > 0),
    notes          text,
    created_by     integer       NOT NULL REFERENCES users,
    created_at     timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT competition_results_unique UNIQUE (competition_id, member_id, event)
);

CREATE INDEX competition_results_member ON competition_results (member_id);
