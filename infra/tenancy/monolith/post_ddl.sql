-- Compare the v1 source data under the same advisory lock and transaction as the grants.
-- Keep JSON serialization identical to fingerprint.sql, including physical column order.
SET LOCAL datestyle = 'ISO, YMD';
SET LOCAL intervalstyle = 'postgres';
SET LOCAL extra_float_digits = 3;
SET LOCAL bytea_output = 'hex';
SET LOCAL row_security = off;

DO $check$
DECLARE
    cfg jsonb := current_setting('sellevate.access')::jsonb;
    original jsonb := cfg->'original';
    relation record;
    module_name text;
    data jsonb;
    object_name text;
    expected jsonb;
    qualified text;
    columns text;
    added text[];
    predicate text;
    dirty boolean;
    query text;
    old_ids text[];
    actual jsonb;
    sequence_hash text;
BEGIN
    -- Lock the full set before reading the first table. No writer may invalidate a checked
    -- table while the others are being scanned. Reject additions as well as missing objects.
    FOR relation IN
        WITH wanted AS (
            SELECT s.key AS ns, t.key AS rel, 'r' AS kind
            FROM jsonb_each(original) s, LATERAL jsonb_each(s.value->'rows') t
            UNION ALL
            SELECT s.key, t.key, 'S'
            FROM jsonb_each(original) s, LATERAL jsonb_each(s.value->'sequences') t
            UNION ALL VALUES
                ('learning','__MonolithActivation','r'),
                ('learning','AssignmentReminderRequests','r'),
                ('gamification','CompletedActivities','r')
        ), found AS (
            SELECT n.nspname::text AS ns, c.relname::text AS rel, c.relkind::text AS kind
            FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
            WHERE left(n.nspname,3)<>'pg_' AND n.nspname<>'information_schema'
              AND c.relkind IN ('r','p','m','v','f','S')
        )
        SELECT ns,rel,kind,wanted.ns IS NULL OR found.ns IS NULL AS mismatch
        FROM wanted FULL JOIN found USING (ns,rel,kind) ORDER BY ns,rel
    LOOP
        IF relation.mismatch THEN
            RAISE EXCEPTION 'SV_ACCESS: TRANSFER_INVENTORY';
        END IF;
        IF relation.kind='r' THEN
            EXECUTE format('LOCK TABLE ONLY %I.%I IN SHARE MODE', relation.ns, relation.rel);
        END IF;
    END LOOP;

    IF EXISTS (SELECT FROM learning."AssignmentReminderRequests")
        OR EXISTS (SELECT FROM gamification."CompletedActivities")
        OR (SELECT count(*) FROM learning."__MonolithActivation")<>1
        OR NOT EXISTS (SELECT FROM learning."__MonolithActivation"
                       WHERE "Id"=1 AND isfinite("SinceUtc") AND "SeedState"='imported') THEN
        RAISE EXCEPTION 'SV_ACCESS: TRANSFER_NEW_DATA';
    END IF;

    FOR module_name,data IN SELECT * FROM jsonb_each(original) LOOP
        PERFORM set_config('search_path',format('pg_catalog, %I, pg_temp',module_name),true);
        old_ids := ARRAY(
            SELECT m.id FROM jsonb_array_elements_text(cfg->'modules'->module_name->'migrations')
                             WITH ORDINALITY AS m(id,idx)
            WHERE m.idx<(cfg->'modules'->module_name->>'minimum')::integer);
        FOR object_name,expected IN SELECT * FROM jsonb_each(data->'rows') LOOP
            qualified := format('%I.%I',module_name,object_name);
            added := CASE module_name || '.' || object_name
                WHEN 'company.Companies' THEN ARRAY['FollowUpClaimId','FollowUpClaimUntil']
                WHEN 'learning.AssignmentProgressRecords' THEN ARRAY['IssuedAt']
                WHEN 'gamification.UserXpRecords' THEN ARRAY['ActivityId','StreakDate','StreakDayCount']
                WHEN 'gamification.UserAchievements' THEN ARRAY['ActivityId']
                ELSE ARRAY[]::text[] END;

            columns := '*';
            IF cardinality(added)>0 THEN
                SELECT string_agg(format('%I IS NOT NULL',col),' OR ')
                INTO predicate FROM unnest(added) col;
                EXECUTE format('SELECT EXISTS (SELECT FROM %s WHERE %s)',qualified,predicate) INTO dirty;
                IF dirty THEN
                    RAISE EXCEPTION 'SV_ACCESS: TRANSFER_NEW_DATA';
                END IF;
                SELECT string_agg(format('%I',attname),',' ORDER BY attnum) INTO columns
                FROM pg_attribute WHERE attrelid=qualified::regclass
                    AND attnum>0 AND NOT attisdropped AND attname::text<>ALL(added);
            END IF;
            query := format('SELECT %s FROM %s', columns, qualified);
            IF object_name='__EFMigrationsHistory' AND cfg->'modules' ? module_name THEN
                -- Include ProductVersion and any other original columns, not just migration IDs.
                query := query || ' WHERE "MigrationId"=ANY($1)';
            END IF;
            EXECUTE format($digest$
{{ROW_DIGEST}}
$digest$, query, object_name) INTO actual USING old_ids;
            IF jsonb_build_array(actual->2,actual->3) IS DISTINCT FROM expected THEN
                RAISE EXCEPTION 'SV_ACCESS: TRANSFER_ROWS';
            END IF;
        END LOOP;
    END LOOP;

    PERFORM set_config('search_path','pg_catalog, pg_temp',true);
    -- PostgreSQL sequences cannot be SHARE-locked. Read them last while clients are stopped.
    -- v1 stores SHA-256 of Python json.dumps([last_value, is_called]), including the space.
    FOR module_name,data IN SELECT * FROM jsonb_each(original) LOOP
        FOR object_name,expected IN SELECT * FROM jsonb_each(data->'sequences') LOOP
            EXECUTE format($sequence$
                SELECT encode(sha256(convert_to(json_build_array(last_value,is_called)::text,'UTF8')),'hex')
                FROM %I.%I
            $sequence$,module_name,object_name) INTO sequence_hash;
            IF to_jsonb(sequence_hash) IS DISTINCT FROM expected THEN
                RAISE EXCEPTION 'SV_ACCESS: TRANSFER_SEQUENCE';
            END IF;
        END LOOP;
    END LOOP;
END
$check$;
