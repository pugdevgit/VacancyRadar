-- Full-text search for GET /vacancies (TZ §8): the words of every vacancy are prepared once, when it is saved.

-- Both the texts and the search go through this function, so they are always split into words in the same way.
-- PostgreSQL alone would lose the signs of C#, C++ and .NET and take "Docker/Kubernetes" for one word (a path).
CREATE FUNCTION search_words(source_text text) RETURNS text
    LANGUAGE sql IMMUTABLE PARALLEL SAFE
    RETURN regexp_replace(
        regexp_replace(
            regexp_replace(
                regexp_replace(source_text, '\mc#', ' csharp ', 'gi'),
                '\mc\+\+', ' cplusplus ', 'gi'),
            '\.net(?![[:alpha:]])', ' dotnet ', 'gi'),
        '[^[:alnum:]]+', ' ', 'g');

COMMENT ON FUNCTION search_words IS 'Changing it does not change the saved search_vector: the column must be made again.';

-- "simple" does not know word forms, but it treats Ukrainian, Russian and English alike; PostgreSQL has no Ukrainian dictionary.
-- strip() removes the places of the words: the list is sorted by date, so nothing needs them.
ALTER TABLE vacancies
    ADD COLUMN search_vector tsvector NOT NULL
    GENERATED ALWAYS AS (strip(to_tsvector('simple', search_words(title || ' ' || description)))) STORED;

COMMENT ON COLUMN vacancies.search_vector IS 'All words of the title and the description. PostgreSQL fills it itself.';

CREATE INDEX ix_vacancies_search_vector ON vacancies USING gin (search_vector);
