-- Vacancies collected from all sources. They are shared by all users (TZ §6).
-- Each source maps its own format to these common columns (TZ §5, "How to add a source").
CREATE TABLE vacancies (
    id           bigint      GENERATED ALWAYS AS IDENTITY,
    source       text        NOT NULL,
    external_id  text        NOT NULL,
    url          text        NOT NULL,
    title        text        NOT NULL,
    company      text,
    location     text,
    salary       text,
    description  text        NOT NULL,
    published_at timestamptz NOT NULL,
    collected_at timestamptz NOT NULL DEFAULT now(),

    CONSTRAINT pk_vacancies PRIMARY KEY (id),
    -- Deduplication key: the collector inserts with ON CONFLICT DO NOTHING on this constraint.
    CONSTRAINT uq_vacancies_source_external_id UNIQUE (source, external_id),
    -- A new source is added by a migration that extends this list.
    CONSTRAINT ck_vacancies_source CHECK (source IN ('djinni')),
    CONSTRAINT ck_vacancies_external_id_not_empty CHECK (external_id <> '')
);

COMMENT ON TABLE vacancies IS 'Vacancies collected from all sources, shared by all users.';
COMMENT ON COLUMN vacancies.external_id IS 'Stable id within the source, for example the number from the vacancy URL.';
COMMENT ON COLUMN vacancies.description IS 'Plain text: HTML from the feed is sanitized before saving.';
COMMENT ON COLUMN vacancies.salary IS 'Raw text as the source gives it; parsing happens in the scoring rules.';
COMMENT ON COLUMN vacancies.collected_at IS 'When the collector saved the vacancy.';
