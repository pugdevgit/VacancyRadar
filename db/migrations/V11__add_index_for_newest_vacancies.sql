-- The list shows the newest vacancies first, and the next page starts after the last one shown (TZ §8).
-- Without this index every page reads and sorts the whole table. PostgreSQL reads the index backwards, so DESC is not needed.
-- There is no second index that starts with source: with a million vacancies PostgreSQL did not use it (docs/performance.md).
CREATE INDEX ix_vacancies_published_at_id ON vacancies (published_at, id);
