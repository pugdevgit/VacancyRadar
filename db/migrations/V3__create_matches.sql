-- The score of a vacancy for a user (TZ §7). It is calculated, so it can be deleted and calculated again.
CREATE TABLE matches (
    tenant_id   bigint      NOT NULL,
    vacancy_id  bigint      NOT NULL,
    score       integer     NOT NULL,
    reasons     jsonb       NOT NULL,
    scored_at   timestamptz NOT NULL DEFAULT now(),
    notified_at timestamptz,

    -- One score per user and vacancy; together with notified_at this prevents repeated emails.
    CONSTRAINT pk_matches PRIMARY KEY (tenant_id, vacancy_id),
    CONSTRAINT fk_matches_tenant FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE,
    CONSTRAINT fk_matches_vacancy FOREIGN KEY (vacancy_id) REFERENCES vacancies (id) ON DELETE CASCADE,
    CONSTRAINT ck_matches_reasons_array CHECK (jsonb_typeof(reasons) = 'array')
);

COMMENT ON COLUMN matches.reasons IS 'Why the vacancy got this score, as a JSON array.';
COMMENT ON COLUMN matches.notified_at IS 'When the vacancy was sent by email; NULL means not sent.';
