-- DOU is the second source of vacancies (TZ §5).
ALTER TABLE vacancies
    DROP CONSTRAINT ck_vacancies_source,
    ADD CONSTRAINT ck_vacancies_source CHECK (source IN ('djinni', 'dou'));
