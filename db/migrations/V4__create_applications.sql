-- Applications of a user (TZ §6). Unlike matches, this is entered by the user and cannot be calculated again.
CREATE TABLE applications (
    tenant_id  bigint      NOT NULL,
    vacancy_id bigint      NOT NULL,
    status     text        NOT NULL,
    note       text,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),

    CONSTRAINT pk_applications PRIMARY KEY (tenant_id, vacancy_id),
    CONSTRAINT fk_applications_tenant FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE,
    -- No cascade: a vacancy the user applied to must not disappear together with the notes.
    CONSTRAINT fk_applications_vacancy FOREIGN KEY (vacancy_id) REFERENCES vacancies (id) ON DELETE RESTRICT,
    -- A new status is added by a migration that extends this list.
    CONSTRAINT ck_applications_status CHECK (status IN ('saved', 'applied', 'interview', 'offer', 'rejected'))
);

COMMENT ON COLUMN applications.updated_at IS 'When the status or the note last changed; set by the application.';
