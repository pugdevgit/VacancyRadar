# Performance

How fast `GET /vacancies` is with a million vacancies, before and after each change (TZ §9).

## How it is measured
- **Data.** A million fictional vacancies, always the same ([D47](decisions.md#d47-a-million-fictional-vacancies-in-a-database-of-their-own)), 2.1 GB.
- **Limits.** PostgreSQL 18 with its default settings: 4 processors, 4 GB. Api: 2 processors, 512 MB. k6: 2 processors. All in Docker on one computer (Intel Core i5-10500, NVMe disk).
- **Load.** [vacancies.js](../load/vacancies.js) sends a fixed number of requests per second for 20 seconds, one scenario after another. An answer later than 10 seconds counts as none: nobody waits that long.
- **Repeat it.** `docker compose -f docker-compose.load.yml up -d --build api`, then `docker compose -f docker-compose.load.yml run --rm k6`, for one request per second `run --rm -e RATE=1 k6`.

| Scenario | Request |
|---|---|
| newest | the 20 newest vacancies |
| source | the 20 newest of one site |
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
