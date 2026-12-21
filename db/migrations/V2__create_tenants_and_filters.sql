-- Users and what they look for (TZ §6, §7). One filter per user: the user id is the primary key of filters.
CREATE TABLE tenants (
    id         bigint      GENERATED ALWAYS AS IDENTITY,
    email      text        NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),

    CONSTRAINT pk_tenants PRIMARY KEY (id),
    CONSTRAINT ck_tenants_email_not_empty CHECK (email <> '')
);

-- User@example.com and user@example.com are the same mailbox for this application.
CREATE UNIQUE INDEX uq_tenants_email_lower ON tenants (lower(email));

CREATE TABLE filters (
    tenant_id        bigint      NOT NULL,
    -- jsonb, not a table of words: a filter is always read and saved as a whole.
    keywords         jsonb       NOT NULL DEFAULT '{}',
    stop_words       jsonb       NOT NULL DEFAULT '{}',
    work_format      text,
    city             text,
    english_level    text,
    experience_years integer,
    threshold        integer     NOT NULL,
    updated_at       timestamptz NOT NULL DEFAULT now(),

    CONSTRAINT pk_filters PRIMARY KEY (tenant_id),
    CONSTRAINT fk_filters_tenant FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE,
    -- An object whose values are all positive numbers, for example {"C#": 10, "PostgreSQL": 5}.
    -- "strict": the default lax mode unwraps arrays and would accept {"C#": [10]}.
    -- "true" (silent): a value that is not an object is rejected by this CHECK, not by a jsonpath error.
    CONSTRAINT ck_filters_keywords CHECK (
        jsonb_typeof(keywords) = 'object'
        AND NOT jsonb_path_exists(keywords, 'strict $.* ? (@.type() != "number" || @ <= 0)', '{}', true)),
    CONSTRAINT ck_filters_stop_words CHECK (
        jsonb_typeof(stop_words) = 'object'
        AND NOT jsonb_path_exists(stop_words, 'strict $.* ? (@.type() != "number" || @ <= 0)', '{}', true)),
    CONSTRAINT ck_filters_work_format CHECK (work_format IN ('remote', 'hybrid', 'office')),
    CONSTRAINT ck_filters_english_level CHECK (english_level IN ('A1', 'A2', 'B1', 'B2', 'C1', 'C2')),
    CONSTRAINT ck_filters_experience_years CHECK (experience_years >= 0)
);

COMMENT ON TABLE filters IS 'What a user looks for. NULL in an optional column means "any".';
COMMENT ON COLUMN filters.keywords IS 'Word -> points added to the score.';
COMMENT ON COLUMN filters.stop_words IS 'Word -> points subtracted from the score; stored as positive numbers.';
COMMENT ON COLUMN filters.english_level IS 'English level of the user.';
COMMENT ON COLUMN filters.experience_years IS 'Experience of the user in full years.';
COMMENT ON COLUMN filters.threshold IS 'Minimum score for a vacancy to be sent by email.';
