-- Read-only platform scope. An organization may reference global content, never another tenant's rows.
DO $links$
DECLARE
    fk record;
    invalid boolean;
    issues text[] := '{}';
BEGIN
    IF current_setting('transaction_read_only') <> 'on'
        OR current_database() !~ '^sellevate_monolith(_[a-z0-9_]{1,30})?$'
        OR current_database() IS DISTINCT FROM current_setting('sellevate.tenancy')::jsonb->>'database' THEN
        RAISE EXCEPTION 'SV_ACCESS: TARGET';
    END IF;
    PERFORM set_config('app.platform_mode', 'on', true);
    PERFORM set_config('app.organization_id', '', true);
    FOR fk IN
        WITH protected AS (
            SELECT to_regclass(format('%I.%I', ns, tbl)) AS id
            FROM jsonb_to_recordset(current_setting('sellevate.tenancy')::jsonb->'tables') AS r(ns text, tbl text)
        )
        SELECT c.conname, c.conrelid::regclass AS child, c.confrelid::regclass AS parent,
               string_agg(format('a.%I = b.%I', a.attname, b.attname), ' AND ') AS join_keys
        FROM pg_constraint c
        JOIN protected child ON c.conrelid = child.id
        JOIN protected parent ON c.confrelid = parent.id
        CROSS JOIN LATERAL unnest(c.conkey, c.confkey) AS k(source, target)
        JOIN pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = k.source
        JOIN pg_attribute b ON b.attrelid = c.confrelid AND b.attnum = k.target
        WHERE c.contype = 'f'
        GROUP BY c.oid
    LOOP
        EXECUTE format('SELECT EXISTS (
            SELECT FROM %s a JOIN %s b ON %s
            WHERE b."OrganizationId" IS NOT NULL AND a."OrganizationId" IS DISTINCT FROM b."OrganizationId"
        )', fk.child, fk.parent, fk.join_keys) INTO invalid;
        IF invalid THEN
            issues := array_append(issues, format('FK|%s|%I', fk.child, fk.conname));
        END IF;
    END LOOP;
    PERFORM set_config('sellevate.link_errors', array_to_string(issues, E'\n'), true);
END
$links$;
SELECT current_setting('sellevate.link_errors');
