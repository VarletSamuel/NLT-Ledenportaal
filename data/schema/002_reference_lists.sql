-- Fixed lists. The rows themselves are in ../reference.

CREATE TABLE sports (
    code          text    PRIMARY KEY,
    name          text    NOT NULL,
    is_discipline boolean NOT NULL,  -- true for swimming, cycling and running
    sort_order    integer NOT NULL
);

CREATE TABLE test_types (
    code       text    PRIMARY KEY,
    name       text    NOT NULL,
    sport_code text    NOT NULL REFERENCES sports,
    sort_order integer NOT NULL
);

CREATE TABLE ftp_protocols (
    code       text    PRIMARY KEY,
    name       text    NOT NULL,
    sort_order integer NOT NULL
);

CREATE TABLE trajectory_stages (
    code       text    PRIMARY KEY,
    name       text    NOT NULL,
    sort_order integer NOT NULL
);

CREATE TABLE trajectory_decisions (
    code       text    PRIMARY KEY,
    name       text    NOT NULL,
    sort_order integer NOT NULL
);

CREATE TABLE guardian_relations (
    code       text    PRIMARY KEY,
    name       text    NOT NULL,
    sort_order integer NOT NULL
);
