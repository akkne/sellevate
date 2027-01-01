-- Run through scripts/tenancy-verify.sh as the restricted API login.
DO $guard$
BEGIN
    IF current_setting('transaction_read_only') <> 'on'
        OR current_database() !~ '^sellevate_monolith(_[a-z0-9_]{1,30})?$'
        OR current_database() IS DISTINCT FROM current_setting('sellevate.tenancy')::jsonb->>'database'
        OR NOT EXISTS (SELECT FROM pg_roles WHERE rolname = current_user AND NOT rolsuper AND NOT rolbypassrls)
    THEN
        RAISE EXCEPTION 'SV_ACCESS: TARGET';
    END IF;
END
$guard$;

-- PostgreSQL 17 deparses these predicates identically after EF replay and after pg_restore.
WITH contract AS (
    SELECT current_setting('sellevate.tenancy')::jsonb AS model
), expected AS (
    SELECT * FROM jsonb_to_recordset((SELECT model->'tables' FROM contract)) AS r(ns text, tbl text, shared boolean)
), predicates AS (
    SELECT
        $expr$(COALESCE(NULLIF(current_setting('app.platform_mode'::text, true), ''::text), 'off'::text) = 'on'::text)$expr$ AS platform,
        $expr$("OrganizationId" = (NULLIF(current_setting('app.organization_id'::text, true), ''::text))::uuid)$expr$ AS own,
        $expr$("OrganizationId" IS NULL)$expr$ AS shared
), checked AS (
    SELECT e.ns, e.tbl, e.shared, to_regclass(format('%I.%I', e.ns, e.tbl)) AS id,
        '(' || p.platform || ' OR ' || CASE WHEN e.shared THEN p.shared || ' OR ' ELSE '' END || p.own || ')' AS read_rule,
        CASE WHEN e.shared THEN '(' || p.shared || ' OR ' || p.own || ')' ELSE p.own END AS write_rule
    FROM expected e CROSS JOIN predicates p
), indexes AS (
    SELECT * FROM jsonb_to_recordset((SELECT model->'indexes' FROM contract))
        AS r(ns text, tbl text, idx text, is_unique boolean)
), retired(ns, idx) AS (
    VALUES ('ai', 'IX_DialogModes_BundleId_Key'), ('learning', 'IX_Skills_IconicName'),
        ('learning', 'IX_Topics_IconicName'), ('learning', 'IX_Techniques_Slug'),
        ('gamification', 'IX_LeagueMemberships_UserId_LeagueId'),
        ('social', 'IX_DiscussVotes_UserId_TargetType_TargetId'), ('social', 'IX_DiscussThreadTags_ThreadId_TagId')
)
SELECT 'RLS', e.ns, e.tbl
FROM checked e
LEFT JOIN pg_class c ON c.oid = e.id
LEFT JOIN pg_attribute a ON a.attrelid = e.id AND a.attname = 'OrganizationId' AND NOT a.attisdropped
LEFT JOIN pg_policies p ON p.schemaname = e.ns AND p.tablename = e.tbl
WHERE c.relrowsecurity IS NOT TRUE OR c.relforcerowsecurity IS NOT TRUE
    OR row_security_active(c.oid) IS NOT TRUE OR a.attnotnull IS DISTINCT FROM NOT e.shared
    OR p.policyname IS DISTINCT FROM e.tbl || '_tenant_isolation'
    OR p.cmd <> 'ALL' OR p.roles <> ARRAY['public']::name[] OR p.permissive <> 'PERMISSIVE'
    OR p.qual IS DISTINCT FROM e.read_rule OR p.with_check IS DISTINCT FROM e.write_rule
UNION ALL
SELECT 'INDEX', e.ns, e.idx
FROM indexes e
LEFT JOIN pg_index i ON i.indexrelid = to_regclass(format('%I.%I', e.ns, e.idx))
WHERE i.indrelid IS DISTINCT FROM to_regclass(format('%I.%I', e.ns, e.tbl))
    OR i.indisvalid IS NOT TRUE OR NOT i.indisready OR NOT i.indislive OR i.indisunique <> e.is_unique
UNION ALL
SELECT 'LEGACY_UNIQUE', ns, idx FROM retired WHERE to_regclass(format('%I.%I', ns, idx)) IS NOT NULL
ORDER BY 1, 2, 3;
