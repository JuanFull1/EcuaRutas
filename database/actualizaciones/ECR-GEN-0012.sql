-- ECR-GEN-0012: ejecutar UNA vez sobre una base existente, antes de iniciar el backend nuevo.
-- No modifica los precios de boletos ya vendidos (venta_asientos).
BEGIN;

ALTER TABLE tipos_asiento DROP CONSTRAINT IF EXISTS tipos_asiento_recargo_porcentaje_check;
ALTER TABLE tipos_asiento ADD CONSTRAINT tipos_asiento_recargo_porcentaje_check
    CHECK (recargo_porcentaje BETWEEN -100 AND 100);

CREATE TABLE IF NOT EXISTS tipos_asiento_deshabilitados (
    cooperativa_id BIGINT NOT NULL REFERENCES cooperativas(id) ON DELETE CASCADE,
    tipo_asiento_id BIGINT NOT NULL REFERENCES tipos_asiento(id) ON DELETE CASCADE,
    PRIMARY KEY (cooperativa_id, tipo_asiento_id)
);

UPDATE tipos_asiento SET recargo_porcentaje = 0 WHERE cooperativa_id IS NULL AND UPPER(nombre) = 'NORMAL';
UPDATE tipos_asiento SET recargo_porcentaje = 15 WHERE cooperativa_id IS NULL AND UPPER(nombre) = 'VIP';
UPDATE tipos_asiento SET recargo_porcentaje = -50 WHERE cooperativa_id IS NULL AND UPPER(nombre) = 'PREFERENCIAL';

COMMIT;
