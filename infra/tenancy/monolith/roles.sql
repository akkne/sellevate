DO $roles$
DECLARE
    cfg jsonb := current_setting('sellevate.access')::jsonb;
    db oid := (cfg->>'oid')::oid;
    app name := cfg->>'app';
    jobs name := cfg->>'jobs';
    role_name name;
    account pg_authid;
    marker text;
BEGIN
    FOREACH role_name IN ARRAY ARRAY[app,jobs] LOOP
        SELECT * INTO STRICT account FROM pg_authid WHERE rolname=role_name;
        marker := format('sellevate.monolith.v1/%s/%s/%s/%s/%s',
                         cfg->>'system', db, current_database(), role_name, account.oid);
        IF (cfg->>'create')::boolean THEN
            EXECUTE format('COMMENT ON ROLE %I IS %L', role_name, marker);
        END IF;
        IF shobj_description(account.oid,'pg_authid') IS DISTINCT FROM marker
            OR account.rolsuper OR account.rolcreaterole OR account.rolcreatedb OR account.rolreplication
            OR account.rolinherit OR NOT account.rolcanlogin OR account.rolbypassrls<>(role_name=jobs)
            OR account.rolpassword IS NULL OR account.rolpassword NOT LIKE 'SCRAM-SHA-256$%'
            OR EXISTS (SELECT FROM pg_auth_members WHERE roleid=account.oid OR member=account.oid)
            OR EXISTS (SELECT FROM pg_db_role_setting WHERE setrole=account.oid)
            OR EXISTS (SELECT FROM pg_shdepend WHERE refclassid='pg_authid'::regclass
                       AND refobjid=account.oid AND dbid NOT IN (0,db))
            OR EXISTS (SELECT FROM pg_database d WHERE d.oid<>db AND (
                       d.datdba=account.oid OR EXISTS (
                          SELECT FROM aclexplode(d.datacl) a WHERE a.grantee=account.oid))) THEN
            RAISE EXCEPTION 'SV_ACCESS: ROLE';
        END IF;
    END LOOP;

    IF (cfg->>'write')::boolean THEN
        EXECUTE format('REVOKE ALL ON DATABASE %I FROM PUBLIC',current_database());
        EXECUTE format('GRANT CONNECT ON DATABASE %I TO %I,%I',current_database(),app,jobs);
        REVOKE ALL ON SCHEMA public FROM PUBLIC;
        IF to_regnamespace('hangfire') IS NULL THEN
            CREATE SCHEMA hangfire;
        END IF;
        EXECUTE format('GRANT USAGE,CREATE ON SCHEMA hangfire TO %I',jobs);
        EXECUTE format('GRANT SELECT,INSERT,UPDATE,DELETE ON ALL TABLES IN SCHEMA hangfire TO %I',jobs);
        EXECUTE format('GRANT USAGE,SELECT,UPDATE ON ALL SEQUENCES IN SCHEMA hangfire TO %I',jobs);
        EXECUTE format('GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA hangfire TO %I',jobs);
    END IF;
    FOREACH role_name IN ARRAY ARRAY[app,jobs] LOOP
        IF NOT has_database_privilege(role_name,db,'CONNECT')
            OR has_database_privilege(role_name,db,'CREATE,TEMP,CONNECT WITH GRANT OPTION')
            OR has_schema_privilege(role_name,'public','CREATE')
            OR to_regnamespace('hangfire') IS NULL
            OR has_schema_privilege(role_name,'hangfire','USAGE')<>(role_name=jobs)
            OR has_schema_privilege(role_name,'hangfire','CREATE')<>(role_name=jobs) THEN
            RAISE EXCEPTION 'SV_ACCESS: DATABASE_RIGHTS';
        END IF;
    END LOOP;
    IF EXISTS (
        SELECT FROM pg_class c WHERE c.relnamespace='hangfire'::regnamespace
        AND ((c.relkind IN ('r','p') AND (
                has_table_privilege(app,c.oid,'SELECT,INSERT,UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER,MAINTAIN')
                OR NOT has_table_privilege(jobs,c.oid,'SELECT') OR NOT has_table_privilege(jobs,c.oid,'INSERT')
                OR NOT has_table_privilege(jobs,c.oid,'UPDATE') OR NOT has_table_privilege(jobs,c.oid,'DELETE')))
          OR (c.relkind='S' AND (
                has_sequence_privilege(app,c.oid,'SELECT,USAGE,UPDATE')
                OR NOT has_sequence_privilege(jobs,c.oid,'USAGE') OR NOT has_sequence_privilege(jobs,c.oid,'UPDATE')
                OR NOT has_sequence_privilege(jobs,c.oid,'SELECT'))))) THEN
        RAISE EXCEPTION 'SV_ACCESS: HANGFIRE';
    END IF;
END
$roles$;
