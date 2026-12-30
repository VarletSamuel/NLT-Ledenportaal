-- Members and their parents or guardians.

CREATE TABLE members (
    id               integer     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    first_name       text        COLLATE "nl-BE-x-icu" NOT NULL,
    last_name        text        COLLATE "nl-BE-x-icu" NOT NULL,
    birth_date       date        NOT NULL,
    gender           text        CHECK (gender IN ('m', 'v', 'x')),
    email            text,
    phone            text,
    joined_on        date        NOT NULL,
    left_on          date,
    consent_date     date,       -- when the member or a parent agreed to the club keeping health data
    consent_given_by text,
    created_at       timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT members_left_after_joining CHECK (left_on >= joined_on),
    CONSTRAINT members_consent_complete CHECK ((consent_date IS NULL) = (consent_given_by IS NULL))
);

-- Stops the same person from being entered or imported twice.
CREATE UNIQUE INDEX members_unique_person ON members (lower(first_name), lower(last_name), birth_date);

CREATE TABLE guardians (
    id         integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    first_name text    COLLATE "nl-BE-x-icu" NOT NULL,
    last_name  text    COLLATE "nl-BE-x-icu" NOT NULL,
    email      text,
    phone      text
);

-- Brothers and sisters share the same parent.
CREATE TABLE member_guardians (
    member_id        integer NOT NULL REFERENCES members ON DELETE CASCADE,
    guardian_id      integer NOT NULL REFERENCES guardians ON DELETE CASCADE,
    relation_code    text    NOT NULL REFERENCES guardian_relations,
    receives_reports boolean NOT NULL DEFAULT true,
    PRIMARY KEY (member_id, guardian_id)
);

CREATE INDEX member_guardians_guardian ON member_guardians (guardian_id);
