-- ECR-GEN-0003: módulo de publicidad de rutas y frecuencias.
-- Aplicar UNA vez en cada ambiente antes de desplegar el código de la API.
-- No ejecutar database/EcuaRutas.sql sobre una base existente.

ALTER TABLE cooperativas
    ADD COLUMN IF NOT EXISTS cupos_publicidad SMALLINT NOT NULL DEFAULT 0
    CHECK (cupos_publicidad >= 0);

ALTER TABLE frecuencias
    ADD COLUMN IF NOT EXISTS destacada BOOLEAN NOT NULL DEFAULT FALSE;

-- Limpieza de datos: una frecuencia inactiva no puede quedar destacada
-- (evita superar los cupos al reactivarla). Es seguro ejecutarla más de una vez.
UPDATE frecuencias SET destacada = FALSE WHERE activa = FALSE AND destacada = TRUE;
