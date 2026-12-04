-- ECR-GEN-0014: ejecutar UNA vez sobre una base existente, antes de iniciar el backend nuevo.
BEGIN;

ALTER TABLE frecuencias ADD COLUMN IF NOT EXISTS grupo_bus_id BIGINT REFERENCES grupos_buses(id);

-- Asigna automáticamente solo las frecuencias cuyo historial usa buses de un único grupo.
WITH usos AS (
    SELECT v.frecuencia_id, b.grupo_bus_id
    FROM viajes v JOIN buses b ON b.id = v.bus_id
    UNION ALL
    SELECT d.frecuencia_id, b.grupo_bus_id
    FROM hoja_ruta_detalles d JOIN buses b ON b.id = d.bus_id
    WHERE d.frecuencia_id IS NOT NULL
), unicos AS (
    SELECT frecuencia_id, MIN(grupo_bus_id) AS grupo_bus_id
    FROM usos
    WHERE grupo_bus_id IS NOT NULL
    GROUP BY frecuencia_id
    HAVING COUNT(DISTINCT grupo_bus_id) = 1
)
UPDATE frecuencias f
SET grupo_bus_id = u.grupo_bus_id
FROM unicos u, grupos_buses g
WHERE f.id = u.frecuencia_id AND f.grupo_bus_id IS NULL
  AND g.id = u.grupo_bus_id AND g.cooperativa_id = f.cooperativa_id;

COMMIT;

-- Frecuencias que deben asignarse a mano desde la pantalla de Frecuencias.
SELECT id, codigo, cooperativa_id, ruta_id, hora_salida
FROM frecuencias WHERE grupo_bus_id IS NULL ORDER BY cooperativa_id, hora_salida;
