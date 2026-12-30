-- Test results. One table for all types; each type fills in its own columns.

CREATE TABLE tests (
    id                 integer       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    member_id          integer       NOT NULL REFERENCES members ON DELETE CASCADE,
    test_type_code     text          NOT NULL REFERENCES test_types,
    test_date          date          NOT NULL,
    location           text          NOT NULL,
    coach_id           integer       NOT NULL REFERENCES users,  -- who took the test
    weather            text          NOT NULL,
    notes              text,
    duration_s         numeric(7, 2) CHECK (duration_s > 0),
    distance_m         integer       CHECK (distance_m > 0),
    ftp_watts          integer       CHECK (ftp_watts BETWEEN 20 AND 700),
    ftp_protocol_code  text          REFERENCES ftp_protocols,
    ftp_protocol_note  text,
    weight_kg          numeric(4, 1) CHECK (weight_kg BETWEEN 10 AND 200),
    average_heart_rate integer       CHECK (average_heart_rate BETWEEN 30 AND 250),
    created_by         integer       NOT NULL REFERENCES users,
    created_at         timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT tests_one_per_day UNIQUE (member_id, test_type_code, test_date),
    CONSTRAINT tests_result_complete CHECK (
        CASE test_type_code
            WHEN 'swim_20min' THEN duration_s IS NOT NULL AND distance_m IS NOT NULL
            WHEN 'run_3km'    THEN duration_s IS NOT NULL
            WHEN 'bike_ftp'   THEN ftp_watts IS NOT NULL AND ftp_protocol_code IS NOT NULL
            ELSE true  -- a lactate test keeps its results in lactate_steps
        END
    )
);

CREATE INDEX tests_date ON tests (test_date);

CREATE TABLE lactate_steps (
    test_id       integer       NOT NULL REFERENCES tests ON DELETE CASCADE,
    step_no       integer       NOT NULL,
    pace_s_per_km integer       NOT NULL CHECK (pace_s_per_km BETWEEN 100 AND 1200),
    lactate_mmol  numeric(4, 1) NOT NULL CHECK (lactate_mmol BETWEEN 0 AND 40),
    heart_rate    integer       CHECK (heart_rate BETWEEN 30 AND 250),
    PRIMARY KEY (test_id, step_no)
);
