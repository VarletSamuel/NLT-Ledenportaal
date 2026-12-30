-- Roles, and the people who can log in.

CREATE TABLE roles (
    code                text    PRIMARY KEY,
    name                text    NOT NULL,
    can_log_in          boolean NOT NULL,
    requires_two_factor boolean NOT NULL,
    sort_order          integer NOT NULL
);

CREATE TABLE users (
    id                   integer     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    email                text        NOT NULL,
    normalized_email     text        NOT NULL UNIQUE,
    first_name           text        COLLATE "nl-BE-x-icu" NOT NULL,
    last_name            text        COLLATE "nl-BE-x-icu" NOT NULL,
    password_hash        text,
    security_stamp       text        NOT NULL,  -- replaced on every security change, which ends open sessions
    must_change_password boolean     NOT NULL DEFAULT true,
    two_factor_enabled   boolean     NOT NULL DEFAULT false,
    authenticator_key    text,
    failed_login_count   integer     NOT NULL DEFAULT 0,
    locked_until         timestamptz,
    is_active            boolean     NOT NULL DEFAULT true,
    last_login_at        timestamptz,
    created_at           timestamptz NOT NULL DEFAULT now()
);

-- Someone can have several roles: a coach is often a parent too.
CREATE TABLE user_roles (
    user_id   integer NOT NULL REFERENCES users ON DELETE CASCADE,
    role_code text    NOT NULL REFERENCES roles,
    PRIMARY KEY (user_id, role_code)
);

-- One-time codes for someone who lost their phone. Only a hash is stored.
CREATE TABLE user_recovery_codes (
    user_id   integer NOT NULL REFERENCES users ON DELETE CASCADE,
    code_hash text    NOT NULL,
    PRIMARY KEY (user_id, code_hash)
);
