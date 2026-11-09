#!/usr/bin/env bash
# Runs once on first PostgreSQL container initialization (empty data volume).
# Re-run locally after password changes: scripts/database/provision-roles.ps1
set -euo pipefail

: "${POSTGRES_MIGRATE_PASSWORD:?POSTGRES_MIGRATE_PASSWORD is required}"
: "${POSTGRES_APP_PASSWORD:?POSTGRES_APP_PASSWORD is required}"

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<-EOSQL
	DO \$provision\$
	BEGIN
	  IF NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = 'eprocurement_migrate') THEN
	    EXECUTE format(
	      'CREATE ROLE eprocurement_migrate LOGIN PASSWORD %L NOINHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS',
	      '${POSTGRES_MIGRATE_PASSWORD}');
	  ELSE
	    EXECUTE format('ALTER ROLE eprocurement_migrate WITH LOGIN PASSWORD %L NOINHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS', '${POSTGRES_MIGRATE_PASSWORD}');
	  END IF;

	  IF NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = 'eprocurement_app') THEN
	    EXECUTE format(
	      'CREATE ROLE eprocurement_app LOGIN PASSWORD %L NOINHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS',
	      '${POSTGRES_APP_PASSWORD}');
	  ELSE
	    EXECUTE format('ALTER ROLE eprocurement_app WITH LOGIN PASSWORD %L NOINHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS', '${POSTGRES_APP_PASSWORD}');
	  END IF;
	END
	\$provision\$;

	REVOKE eprocurement_migrate FROM eprocurement_app;
	REVOKE eprocurement_app FROM eprocurement_migrate;

	GRANT CONNECT ON DATABASE ${POSTGRES_DB} TO eprocurement_migrate;
	GRANT CONNECT ON DATABASE ${POSTGRES_DB} TO eprocurement_app;
	GRANT USAGE, CREATE ON SCHEMA public TO eprocurement_migrate;
	REVOKE ALL ON SCHEMA public FROM eprocurement_app;
	GRANT USAGE ON SCHEMA public TO eprocurement_app;
EOSQL
