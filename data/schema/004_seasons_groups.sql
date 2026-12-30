-- Seasons, training groups, and who was in which group with which coach.

CREATE EXTENSION IF NOT EXISTS btree_gist;  -- needed for the "no overlap" rule on memberships

CREATE TABLE seasons (
    id         integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name       text    NOT NULL UNIQUE,
    start_date date    NOT NULL,
    end_date   date    NOT NULL,
    CONSTRAINT seasons_end_after_start CHECK (end_date > start_date),
    CONSTRAINT seasons_no_overlap EXCLUDE USING gist (daterange(start_date, end_date, '[]') WITH &&)
);

CREATE TABLE groups (
    id          integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name        text    COLLATE "nl-BE-x-icu" NOT NULL UNIQUE,
    description text,
    sort_order  integer NOT NULL DEFAULT 0,
    is_active   boolean NOT NULL DEFAULT true
);

CREATE TABLE group_coaches (
    group_id  integer NOT NULL REFERENCES groups,
    season_id integer NOT NULL REFERENCES seasons,
    user_id   integer NOT NULL REFERENCES users,
    PRIMARY KEY (group_id, season_id, user_id)
);

CREATE INDEX group_coaches_user ON group_coaches (user_id, season_id);

-- A change of group ends one row and starts another, so the history stays complete.
CREATE TABLE group_memberships (
    id         integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    member_id  integer NOT NULL REFERENCES members ON DELETE CASCADE,
    group_id   integer NOT NULL REFERENCES groups,
    season_id  integer NOT NULL REFERENCES seasons,
    start_date date    NOT NULL,
    end_date   date,   -- empty: until the end of the season
    CONSTRAINT group_memberships_end_after_start CHECK (end_date >= start_date),
    CONSTRAINT group_memberships_no_overlap EXCLUDE USING gist (
        member_id WITH =, group_id WITH =, season_id WITH =, daterange(start_date, end_date, '[]') WITH &&
    )
);

CREATE INDEX group_memberships_group ON group_memberships (group_id, season_id);
