-- format arguments: a trusted, identifier-quoted SELECT and the table name as a literal.
-- Hash rows in physical column order, then sort the hashes including all duplicates.
-- Fixed blocks keep the intermediate string_agg bounded even for large tables.
WITH digests AS (
    SELECT sha256(convert_to(row_to_json(r)::text, 'UTF8')) AS h FROM (%s) AS r
), numbered AS (
    SELECT h, (row_number() OVER (ORDER BY h) - 1) / 4096 AS block FROM digests
), blocks AS (
    SELECT block, count(*) AS n, sha256(string_agg(h, ''::bytea ORDER BY h)) AS hash
    FROM numbered GROUP BY block
)
SELECT json_build_array('rows', %L, coalesce(sum(n), 0),
    encode(sha256(coalesce(string_agg(hash, ''::bytea ORDER BY block), ''::bytea)), 'hex'))
FROM blocks
