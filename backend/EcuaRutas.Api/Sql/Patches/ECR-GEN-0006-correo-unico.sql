-- ECR-GEN-0006. Aplicar una sola vez después de revisar duplicados.
-- No borra ni modifica cuentas existentes. PostgreSQL 17.
BEGIN;
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM usuarios
        WHERE correo IS NOT NULL
        GROUP BY lower(btrim(correo))
        HAVING count(*) > 1
    ) THEN
        RAISE EXCEPTION 'Existen correos duplicados (ignorando mayúsculas y espacios). Resolver antes de crear el índice.';
    END IF;
END $$;
CREATE UNIQUE INDEX IF NOT EXISTS uq_usuarios_correo_normalizado
    ON usuarios (lower(btrim(correo)));
COMMIT;
