-- Grant only the actual model, never all tables in a schema copied from an older installation.
DO $objects$
DECLARE
    cfg jsonb := current_setting('sellevate.access')::jsonb;
    app name := cfg->>'app';
    jobs name := cfg->>'jobs';
    schema_name text;
    model jsonb;
    obj record;
    role_name name;
    writable boolean;
    metadata boolean;
    qualified text;
BEGIN
    FOR schema_name,model IN SELECT * FROM jsonb_each(cfg->'modules') LOOP
        IF (cfg->>'write')::boolean THEN
            EXECUTE format('GRANT USAGE ON SCHEMA %I TO %I,%I', schema_name,app,jobs);
        END IF;
        FOREACH role_name IN ARRAY ARRAY[app,jobs] LOOP
            IF NOT has_schema_privilege(role_name,schema_name,'USAGE')
                OR has_schema_privilege(role_name,schema_name,'CREATE,USAGE WITH GRANT OPTION')
                OR EXISTS (SELECT FROM pg_proc WHERE pronamespace=schema_name::regnamespace
                           AND prosecdef AND has_function_privilege(role_name,oid,'EXECUTE')) THEN
                RAISE EXCEPTION 'SV_ACCESS: SCHEMA';
            END IF;
        END LOOP;
        FOR obj IN SELECT oid,relname,relkind,relowner,relrowsecurity,relforcerowsecurity FROM pg_class
                   WHERE relnamespace=schema_name::regnamespace AND relkind IN ('r','p','m','v','f','S') LOOP
            qualified := format('%I.%I',schema_name,obj.relname);
            IF obj.relkind='S' THEN
                -- Only sequences owned by a column of an allowed EF table.
                writable := EXISTS (
                    SELECT FROM pg_depend d JOIN pg_class t ON t.oid=d.refobjid
                    WHERE d.classid='pg_class'::regclass AND d.refclassid='pg_class'::regclass
                    AND d.objid=obj.oid AND d.refobjsubid>0 AND d.deptype IN ('a','i')
                    AND t.relnamespace=schema_name::regnamespace AND model->'tables' ? t.relname::text);
                IF writable AND (cfg->>'write')::boolean THEN
                    EXECUTE format('GRANT USAGE,SELECT ON SEQUENCE %s TO %I,%I',qualified,app,jobs);
                END IF;
                FOREACH role_name IN ARRAY ARRAY[app,jobs] LOOP
                    IF has_sequence_privilege(role_name,obj.oid,'USAGE')<>writable
                        OR has_sequence_privilege(role_name,obj.oid,'SELECT')<>writable
                        OR has_sequence_privilege(role_name,obj.oid,'UPDATE,USAGE WITH GRANT OPTION,SELECT WITH GRANT OPTION') THEN
                        RAISE EXCEPTION 'SV_ACCESS: SEQUENCE';
                    END IF;
                END LOOP;
                CONTINUE;
            END IF;
            writable := obj.relkind='r' AND model->'tables' ? obj.relname::text;
            metadata := obj.relkind='r' AND (obj.relname='__EFMigrationsHistory'
                         OR (schema_name='learning' AND obj.relname='__MonolithActivation'));
            -- The same platform directories as SqlModule.IsGlobalDirectory resolve the tenant
            -- before request-level access is possible. All other tenant tables require RLS.
            IF writable AND (schema_name,obj.relname) NOT IN (
                    ('organization','DemoRequests'),('identity','ImpersonationAuditEntries'),
                    ('identity','Memberships'),('identity','OrganizationAuthConfigurations'),
                    ('identity','OrganizationReplicas'))
               AND EXISTS (SELECT FROM pg_attribute WHERE attrelid=obj.oid AND attname='OrganizationId'
                           AND attnum>0 AND NOT attisdropped)
               AND (NOT obj.relrowsecurity OR NOT obj.relforcerowsecurity
                    OR NOT EXISTS (SELECT FROM pg_policy WHERE polrelid=obj.oid)) THEN
                RAISE EXCEPTION 'SV_ACCESS: RLS';
            END IF;
            IF (cfg->>'write')::boolean AND (writable OR metadata) THEN
                EXECUTE format('GRANT %s ON TABLE %s TO %I,%I',
                               CASE WHEN writable THEN 'SELECT,INSERT,UPDATE,DELETE' ELSE 'SELECT' END,
                               qualified,app,jobs);
            END IF;
            FOREACH role_name IN ARRAY ARRAY[app,jobs] LOOP
                IF pg_has_role(role_name,obj.relowner,'MEMBER')
                    OR has_table_privilege(role_name,obj.oid,'SELECT')<>(writable OR metadata)
                    OR has_table_privilege(role_name,obj.oid,'UPDATE')<>writable
                    OR has_table_privilege(role_name,obj.oid,'INSERT')<>writable
                    OR has_table_privilege(role_name,obj.oid,'DELETE')<>writable
                    OR has_table_privilege(role_name,obj.oid,
                        'TRUNCATE,REFERENCES,TRIGGER,MAINTAIN,SELECT WITH GRANT OPTION,
                         INSERT WITH GRANT OPTION,UPDATE WITH GRANT OPTION,DELETE WITH GRANT OPTION')
                    OR has_any_column_privilege(role_name,obj.oid,'REFERENCES,SELECT WITH GRANT OPTION,
                         UPDATE WITH GRANT OPTION,INSERT WITH GRANT OPTION')
                    OR (NOT writable AND has_any_column_privilege(role_name,obj.oid,'INSERT,UPDATE'))
                    OR (NOT writable AND NOT metadata AND has_any_column_privilege(role_name,obj.oid,'SELECT')) THEN
                    RAISE EXCEPTION 'SV_ACCESS: TABLE_RIGHTS';
                END IF;
            END LOOP;
        END LOOP;
    END LOOP;
END
$objects$;
