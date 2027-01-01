-- Read-only before the first DDL. Later this runs in the same transaction as the grants.
DO $preflight$
DECLARE
    cfg jsonb := current_setting('sellevate.access')::jsonb;
    db oid := (cfg->>'oid')::oid;
    migrating boolean := cfg->>'mode'='migrate';
    roles name[] := ARRAY[cfg->>'app', cfg->>'jobs'];
    schema_name text;
    model jsonb;
    migration_ids jsonb;
    seed text;
    changed jsonb;
BEGIN
    IF NOT pg_try_advisory_xact_lock(hashtext('sellevate.api'), hashtext(current_database())) THEN
        RAISE EXCEPTION 'SV_ACCESS: LOCK';
    END IF;
    IF current_setting('server_version_num')::integer / 10000 <> 17 OR pg_is_in_recovery()
       OR (pg_control_system()).system_identifier::text <> cfg->>'system'
       OR NOT EXISTS (
           SELECT FROM pg_database d JOIN pg_roles r ON r.oid=d.datdba
           WHERE d.oid=db AND d.datname=current_database() AND d.datname=cfg->>'database'
             AND r.rolname=session_user AND current_user=session_user AND r.rolsuper
             AND d.datallowconn AND NOT d.datistemplate)
       OR EXISTS (SELECT FROM pg_event_trigger WHERE evtenabled <> 'D') THEN
        RAISE EXCEPTION 'SV_ACCESS: TARGET';
    END IF;
    IF (migrating OR (cfg->>'write')::boolean) AND (
        EXISTS (SELECT FROM pg_stat_activity WHERE datid=db AND pid<>pg_backend_pid()
                AND backend_type='client backend')
        OR EXISTS (SELECT FROM pg_prepared_xacts WHERE database=current_database())) THEN
        RAISE EXCEPTION 'SV_ACCESS: CLIENTS';
    END IF;
    -- The transfer verifier ran before EF. Detect renewed writes to an old database since then.
    IF cfg->'source_writes' <> '{}'::jsonb THEN
        SELECT jsonb_object_agg(datname,jsonb_build_array(tup_inserted,tup_updated,tup_deleted,stats_reset))
        INTO changed FROM pg_stat_database
        WHERE cfg->'source_writes' ? datname::text;
        IF current_setting('track_counts') <> 'on' OR changed IS DISTINCT FROM cfg->'source_writes'
            OR EXISTS (SELECT FROM pg_stat_activity WHERE cfg->'source_writes' ? datname::text
                       AND backend_type='client backend')
            OR EXISTS (SELECT FROM pg_prepared_xacts WHERE cfg->'source_writes' ? database::text) THEN
            RAISE EXCEPTION 'SV_ACCESS: SOURCES';
        END IF;
    END IF;
    IF (SELECT count(*) FROM pg_roles WHERE rolname=ANY(roles))
        <> (CASE WHEN migrating OR (cfg->>'create')::boolean THEN 0 ELSE 2 END) THEN
        RAISE EXCEPTION 'SV_ACCESS: ROLE_COUNT';
    END IF;
    IF EXISTS (SELECT FROM pg_database d,
                    LATERAL aclexplode(coalesce(d.datacl,acldefault('d',d.datdba))) a
               WHERE d.oid=db AND a.grantee<>d.datdba AND a.privilege_type='CONNECT'
                 AND NOT (a.grantee=0 AND (cfg->>'fresh')::boolean AND (cfg->>'create')::boolean)
                 AND (migrating OR NOT EXISTS (SELECT FROM pg_roles WHERE oid=a.grantee AND rolname=ANY(roles)))) THEN
        RAISE EXCEPTION 'SV_ACCESS: CONNECT';
    END IF;
    IF migrating THEN
        -- The host accepts a verified transfer or a partially applied migration on the same closed DB.
        -- It will take this advisory lock and check the cluster and OID again before applying DDL.
        RETURN;
    END IF;
    IF to_regclass('learning."__MonolithActivation"') IS NULL OR
       EXISTS (SELECT FROM pg_class WHERE relname='OutboxMessages') THEN
        RAISE EXCEPTION 'SV_ACCESS: MIGRATIONS';
    END IF;
    SELECT "SeedState" INTO seed FROM learning."__MonolithActivation" WHERE "Id"=1 AND "SinceUtc" IS NOT NULL;
    IF seed IS NULL OR seed NOT IN ('imported','complete')
       OR (cfg->>'mode'='apply' AND (seed='complete')<>(cfg->>'fresh')::boolean) THEN
        RAISE EXCEPTION 'SV_ACCESS: SEED';
    END IF;
    FOR schema_name,model IN SELECT * FROM jsonb_each(cfg->'modules') LOOP
        IF to_regclass(format('%I."__EFMigrationsHistory"',schema_name)) IS NULL THEN
            RAISE EXCEPTION 'SV_ACCESS: MIGRATIONS';
        END IF;
        EXECUTE format('SELECT jsonb_agg("MigrationId" ORDER BY "MigrationId" COLLATE "C")
                        FROM %I."__EFMigrationsHistory"',schema_name) INTO migration_ids;
        IF migration_ids IS NULL OR jsonb_array_length(migration_ids)<(model->>'minimum')::integer
            OR (cfg->>'mode'<>'check' AND migration_ids <> model->'migrations')
            OR EXISTS (
                SELECT FROM jsonb_array_elements_text(migration_ids) WITH ORDINALITY AS m(id,idx)
                WHERE m.id IS DISTINCT FROM model->'migrations'->>(m.idx::integer-1)) THEN
            RAISE EXCEPTION 'SV_ACCESS: MIGRATIONS';
        END IF;
        IF migration_ids=model->'migrations' AND EXISTS (
            SELECT FROM jsonb_array_elements_text(model->'tables') AS tables(t)
            WHERE NOT EXISTS (SELECT FROM pg_class WHERE relnamespace=schema_name::regnamespace
                              AND relname=t AND relkind='r')) THEN
            RAISE EXCEPTION 'SV_ACCESS: TABLES';
        END IF;
    END LOOP;
END
$preflight$;
