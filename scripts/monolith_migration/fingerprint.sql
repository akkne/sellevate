-- Один снимок на схему. Возвращаем только метаданные, количества и контрольные суммы.
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;
SET LOCAL search_path = :"schema";
SET LOCAL TIME ZONE 'UTC';
SET LOCAL datestyle = 'ISO, YMD';
SET LOCAL intervalstyle = 'postgres';
SET LOCAL extra_float_digits = 3;
SET LOCAL bytea_output = 'hex';

SELECT json_build_array('namespace', 'grants', pg_get_userbyid(nspowner), nspacl)
FROM pg_namespace WHERE nspname = :'schema';

SELECT json_build_array('defaults', pg_get_userbyid(defaclrole) || '/' || defaclobjtype::text, defaclacl)
FROM pg_default_acl WHERE defaclnamespace=:'schema'::regnamespace;

SELECT json_build_array('table', t.relname, pg_get_userbyid(t.relowner), t.relacl,
    t.relrowsecurity, t.relforcerowsecurity, t.relpersistence,
    (SELECT json_agg(json_build_array(a.attname, format_type(a.atttypid, a.atttypmod),
        a.attnotnull, a.attidentity, a.attgenerated, a.attacl, a.attcollation,
        pg_get_expr(d.adbin, d.adrelid)) ORDER BY a.attnum)
     FROM pg_attribute a LEFT JOIN pg_attrdef d ON d.adrelid=a.attrelid AND d.adnum=a.attnum
     WHERE a.attrelid=t.oid AND a.attnum > 0 AND NOT a.attisdropped),
    -- После восстановления PostgreSQL может преобразовать varchar[] в text[]
    -- по элементам. Сопоставляем одно и то же CHECK с обеими формами приведения.
    (SELECT json_agg(json_build_array(c.conname, c.convalidated,
        CASE WHEN c.contype='c' AND pg_get_constraintdef(c.oid, true) LIKE '%ANY (ARRAY[%'
             THEN replace(replace(pg_get_constraintdef(c.oid, true),
                    '::character varying::text', '::character varying'), ']::text[]', ']')
             ELSE pg_get_constraintdef(c.oid, true) END)
        ORDER BY c.conname) FROM pg_constraint c WHERE c.conrelid=t.oid),
    (SELECT json_agg(json_build_array(p.polname, p.polcmd, p.polpermissive, p.polroles,
        pg_get_expr(p.polqual, p.polrelid), pg_get_expr(p.polwithcheck, p.polrelid))
        ORDER BY p.polname) FROM pg_policy p WHERE p.polrelid=t.oid),
    (SELECT json_agg(json_build_array(g.tgname, g.tgenabled, pg_get_triggerdef(g.oid, true))
        ORDER BY g.tgname) FROM pg_trigger g WHERE g.tgrelid=t.oid AND NOT g.tgisinternal),
    (SELECT json_agg(json_build_array(idx.relname, i.indisvalid, i.indisready,
        replace(replace(pg_get_indexdef(i.indexrelid, 0, true),
                    '::character varying::text', '::character varying'), ']::text[]', ']'))
        ORDER BY idx.relname)
     FROM pg_index i JOIN pg_class idx ON idx.oid=i.indexrelid WHERE i.indrelid=t.oid))
FROM pg_class t WHERE t.relnamespace=:'schema'::regnamespace AND t.relkind='r';

SELECT json_build_array('function', p.proname || '(' || pg_get_function_identity_arguments(p.oid) || ')',
    encode(sha256(convert_to(p.prosrc, 'UTF8')), 'hex'), pg_get_userbyid(p.proowner),
    p.prosecdef, p.proacl, p.proconfig)
FROM pg_proc p WHERE p.pronamespace=:'schema'::regnamespace;

SELECT json_build_array('parameters', c.relname, pg_get_userbyid(c.relowner), c.relacl,
    s.seqtypid::regtype, s.seqstart, s.seqincrement, s.seqmax, s.seqmin, s.seqcache, s.seqcycle,
    (SELECT json_build_array(t.relname, a.attname, d.deptype)
     FROM pg_depend d JOIN pg_class t ON t.oid=d.refobjid
     JOIN pg_attribute a ON a.attrelid=d.refobjid AND a.attnum=d.refobjsubid
     WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.refclassid='pg_class'::regclass
       AND d.deptype IN ('a','i')))
FROM pg_class c JOIN pg_sequence s ON s.seqrelid=c.oid WHERE c.relnamespace=:'schema'::regnamespace;

SELECT format('SELECT json_build_array(''sequence'', %L, last_value, is_called) FROM %I.%I',
              sequencename, schemaname, sequencename)
FROM pg_sequences WHERE schemaname=:'schema'
\gexec

-- Порядок вставки после COPY может измениться. Сортируем дайджесты с повторами,
-- затем объединяем их блоками, чтобы string_agg не собирал целую таблицу в памяти.
SELECT format($statement$
    WITH digests AS (
        SELECT sha256(convert_to(row_to_json(r)::text, 'UTF8')) AS h FROM %I.%I AS r
    ), numbered AS (
        SELECT h, (row_number() OVER (ORDER BY h) - 1) / 4096 AS block FROM digests
    ), blocks AS (
        SELECT block, count(*) AS n, sha256(string_agg(h, ''::bytea ORDER BY h)) AS hash
        FROM numbered GROUP BY block
    )
    SELECT json_build_array('rows', %L, coalesce(sum(n), 0),
        encode(sha256(coalesce(string_agg(hash, ''::bytea ORDER BY block), ''::bytea)), 'hex'))
    FROM blocks
$statement$, :'schema', relname, relname)
FROM pg_class WHERE relnamespace=:'schema'::regnamespace AND relkind='r' ORDER BY relname
\gexec
COMMIT;
