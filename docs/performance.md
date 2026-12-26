# Performance

How fast `GET /vacancies` is with a million vacancies, before and after each change (TZ §9).

## Result
20 requests per second, all scenarios in one run, 2026-12-26:

| Request | Before | After | What changed it |
|---|---|---|---|
| the 20 newest vacancies | 1% answered within 10 s | 100%, median 1 ms | [an index on the date](#after-an-index-for-the-newest-vacancies) |
| the 20 newest of one site | 1% answered | 100%, median 2 ms | the same index |
| a page in the middle | not possible | 100%, median 2 ms | [pages that start after a vacancy](#after-an-index-for-the-newest-vacancies), not with a number |
| search for a common word | 0% answered | 100%, median 2 ms | [prepared words, a query in two steps](#after-full-text-search) |
| search for a rare word | 0% answered | 100%, median 14 ms | the same words with a GIN index |
| one vacancy by its id | 100%, median 2 ms | 100%, median 2 ms | nothing, it was fast |

- The same computer that could not answer 20 requests per second now answers about 4000, or about 200 searches for rare words ([the limit](#the-limit)).
- The price: the database is twice as large, 4.6 GB instead of 2.1.
- No server was added and no cache. Every slow request had read a million rows to show 20; now it reads little more than it shows, for a rare word a few thousand rows.

## How it is measured
- **Data.** A million fictional vacancies, always the same ([D47](decisions.md#d47-a-million-fictional-vacancies-in-a-database-of-their-own)): 2.1 GB, with the column for the search 4.6 GB.
- **Limits.** PostgreSQL 18 with its default settings: 4 processors, 4 GB. Api: 2 processors, 512 MB. k6: 2 processors. All in Docker on one computer (Intel Core i5-10500, NVMe disk).
- **Load.** [vacancies.js](../load/vacancies.js) sends a fixed number of requests per second for 20 seconds, one scenario after another. An answer later than 10 seconds counts as none: nobody waits that long.
- **Repeat it.** `docker compose -f docker-compose.load.yml up -d --build api`, then `docker compose -f docker-compose.load.yml run --rm k6`, for one request per second `run --rm -e RATE=1 k6`.

| Scenario | Request |
|---|---|
| newest | the 20 newest vacancies |
| source | the 20 newest of one site |
| deep | the 20 vacancies after the first 500 000 (added with the pages) |
| one | one vacancy by its id |
| common | search for a word that is in many texts, for example `.NET` |
| rare | search for the name of a company, about 150 texts of a million |

## Before
2026-12-26. No indexes except the two keys, the search uses `ILIKE`.

One request per second:

| Scenario | Right answers | Median | 95% faster than |
|---|---|---|---|
| newest | 100% | 246 ms | 260 ms |
| source | 100% | 188 ms | 207 ms |
| one | 100% | 2 ms | 2 ms |
| common | 0% | more than 10 s | more than 10 s |
| rare | 0% | more than 10 s | more than 10 s |

20 requests per second:

| Scenario | Right answers | Median | 95% faster than |
|---|---|---|---|
| newest | 1% | more than 10 s | more than 10 s |
| source | 1% | more than 10 s | more than 10 s |
| one | 100% | 2 ms | 2 ms |
| common | 0% | more than 10 s | more than 10 s |
| rare | 0% | more than 10 s | more than 10 s |

One query alone in the database, `EXPLAIN (ANALYZE, BUFFERS)`:

| Query | Time | What PostgreSQL does |
|---|---|---|
| newest 20 | 0.16 s | reads all million rows with three processes, sorts, keeps 20 |
| 20 after the first 500 000 (`OFFSET`) | 0.32 s | the same, and sorts half a million rows on the disk |
| search for a rare word | 14.1 s | reads and unpacks every text, 333 284 rows of every process are thrown away |

What this shows:
- Reading by the key is fast, a million rows do not matter there. Everything else reads the whole table.
- 0.2 seconds look harmless, but one request keeps three processes busy. Four processors finish only a few such requests per second, the others wait in a line that only grows. So at 20 per second almost nobody gets an answer.
- The search is slow even alone: long texts are stored compressed apart from the row, and `ILIKE '%word%'` has to unpack each of them.

## After: an index for the newest vacancies
2026-12-26. The index `(published_at, id)` ([V11](../db/migrations/V11__add_index_for_newest_vacancies.sql)) and pages with `after` instead of numbers ([D49](decisions.md#d49-one-index-for-the-list-and-pages-without-numbers)).

| Scenario | 20 per second, before | 20 per second, after | 1000 per second, after |
|---|---|---|---|
| newest | 1% answered, median more than 10 s | 100%, median 2 ms, 95% within 2 ms | 100%, median 1 ms, 95% within 2 ms |
| source | 1% answered, median more than 10 s | 100%, median 2 ms, 95% within 2 ms | not measured |
| deep | not possible in the Api | 100%, median 3 ms, 95% within 3 ms | 100%, median 2 ms, 95% within 3 ms |

One query alone in the database:

| Query | Before | After | Parts of 8 KB read, before and after |
|---|---|---|---|
| newest 20 | 165 ms | 0.04 ms | 145 242 and 7 |
| 20 after the first 500 000, `OFFSET` | 315 ms | 507 ms | 145 242 and 81 146 |
| 20 after the first 500 000, `(published_at, id) < (..., ...)` | not measured | 0.07 ms | 7 after |

What this shows:
- The index keeps the vacancies in the order of the list. PostgreSQL takes 20 from its end and stops, so the size of the table no longer matters.
- An index does not save `OFFSET`: the skipped half a million rows are still read one by one, here even slower than before. Only a condition on the place where the last page ended goes there at once.
- An index `(source, published_at, id)` was tried too. With two sites PostgreSQL did not use it for the list of one site: it takes the common index and skips the vacancies of the other site, about 20 of them. So there is no such index: it would take 39 MB and slow down every `INSERT`.

## After: full-text search
2026-12-26. The words of every vacancy are prepared when it is saved and are kept in a column with a GIN index ([V12](../db/migrations/V12__add_full_text_search.sql)); the search has two steps ([D50](decisions.md#d50-full-text-search-in-two-steps)).

| Scenario | 20 per second, before | 20 per second, after | More requests, after |
|---|---|---|---|
| common | 0% answered | 100%, median 2 ms, 95% within 3 ms | 1000 per second: 100%, median 1 ms, 95% within 2 ms |
| rare | 0% answered | 100%, median 13 ms, 95% within 15 ms | 200 per second: 100%, median 13 ms, 95% within 16 ms |

The list without a search did not become slower with Dapper: 1000 per second, 100%, median 1 ms.

One query alone in the database. "One step" is the simple query with the same column and index:

| Search | `ILIKE` | One step | What PostgreSQL chose | Two steps |
|---|---|---|---|---|
| `.NET`, in about 94% of the texts | not measured | 0.2 ms | the index of dates | not measured |
| `Prolog`, 6% | not measured | 2 ms | the index of dates | 2 ms |
| `Arbelcor`, 149 texts | 14.1 s | 1.0 s | the index of dates, 144 786 rows thrown away | 11 ms and 0.2 ms |
| a word that is in no text | not measured | more than 15 s | the index of dates, all rows thrown away | 11 ms and 0.02 ms |
| `досвід experience`, both common, never together | not measured | more than 15 s | the index of dates, all rows thrown away | about 50 ms for the whole request |

What this shows:
- An index alone was not enough. PostgreSQL remembers how often only the most common words occur. For all others it takes 0.5% of the table, here 5000 texts instead of 149, and then it seems cheaper to go through the dates until 20 are found. More detailed statistics (`SET STATISTICS 1000`) did not change this.
- So the Api does not leave the choice to it. First it looks through the 2000 newest vacancies: a word that is in more than about 1% of the texts is found there. If that is not enough, it takes all vacancies with the words from the GIN index and sorts them.
- In the second step PostgreSQL still preferred to read the whole table for `досвід experience`: 8.2 s against 41 ms with the index. It counts a comparison with a list of words as almost free, although every list has to be unpacked. Reading the whole table is therefore forbidden for this one query (`SET LOCAL enable_seqscan = off`).

The price:
- The database grew from 2.1 GB to 4.6 GB: the column takes about 2 GB, the index 274 MB.
- Saving one vacancy takes about 0.6 ms more. For some dozens a day it does not matter; the migration of the million took 13 minutes, and the table is locked meanwhile. Filling an empty database takes 13 minutes too, instead of 1.5.

One of the eight words in the scenario "rare" was in no text, so it was replaced. In the measurement "before" this was not visible, because no search got an answer at all.

## The limit
2026-12-26. The load was raised until answers were late. Each number is one run of 12 seconds, the first one right after a restart of the Api.
The requests that are not answered were never sent: 200 earlier ones still waited, so k6 had to skip them. The Api itself returned no errors.

| Scenario | Per second | Answered | Median | 95% faster than | Api, of 200% | PostgreSQL, of 400% |
|---|---|---|---|---|---|---|
| newest | 4000, after a restart | 81% | 17 ms | 89 ms | 194% | 125% |
| newest | 5000 | 98% | 6 ms | 38 ms | 195% | 119% |
| one | 4000, after a restart | 88% | 14 ms | 78 ms | 195% | 137% |
| one | 5000 | 91% | 21 ms | 56 ms | 194% | 123% |
| common | 4000, after a restart | 84% | 4 ms | 86 ms | 189% | 277% |
| common | 5000 | 98% | 16 ms | 40 ms | 198% | 371% |
| rare | 200, after a restart | 100% | 349 ms | 716 ms | 29% | 382% |
| rare | 250 | 95% | 16 ms | 1059 ms | 32% | 393% |
| rare | 300, after a restart | 68% | 909 ms | 1366 ms | 33% | 378% |

What this shows:
- **Simple requests end at the processors of the Api.** Even one vacancy by its id reaches the same limit, so there is nothing more to win in these queries. A second copy of the Api should help. Only for common words PostgreSQL is close to its limit too.
- **The search for a rare word ends at the processors of PostgreSQL**, at about 200 per second. A second copy of the Api would not help here. Every such search looks through the 2000 newest vacancies first, 11 ms of work even when the database is idle.
- The first seconds after a restart are slower: .NET still compiles the code, and the connections to the database are being opened.
- For this project it is far more than enough: one user may send 10 requests per second.

**Found on the way: the Api can take all connections.** A program with Npgsql opens up to 100 connections by default, and PostgreSQL accepts 100 from everybody.
After a burst of requests nobody else could connect, not even `psql` or Flyway: `sorry, too many clients already`. So many connections do not make it faster either:

| Connections at most | Searches for rare words answered per second, at 300 asked |
|---|---|
| 100, the default | 205 |
| 20 | 218 |
| 10 | 229 |

Four processors cannot work on 100 queries at once, so the requests wait in any case: in PostgreSQL or in the Api.
