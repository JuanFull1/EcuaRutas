-- ECR-GEN-0017: compatibilidad de estados de devolucion de comprobantes.
-- Esta migracion NO modifica filas ni comprobantes: solo amplia restricciones CHECK existentes.
-- PostgreSQL 17. Puede ejecutarse mas de una vez.
BEGIN;
SET LOCAL lock_timeout = '10s';
DO $ecr_0017$
DECLARE
    item record;
    restriccion record;
    tabla regclass;
    nombre_columna text;
    nuevo_valor text;
    numero_columna smallint;
    definicion text;
    expresion text;
    longitud_maxima integer;
BEGIN
    IF lower(current_database()) <> 'ecuarutas' THEN
        RAISE EXCEPTION 'Esta migracion es solamente para la base Ecuarutas; base actual: %', current_database();
    END IF;

    FOR item IN
        SELECT 'public.pagos'::text AS tabla, 'estado'::text AS columna,
               'DEVUELTO'::text AS permitido
        UNION ALL
        SELECT 'public.notificaciones', 'tipo', 'PAGO_DEVUELTO'
    LOOP
        tabla := to_regclass(item.tabla);
        nombre_columna := item.columna;
        nuevo_valor := item.permitido;
        IF tabla IS NULL THEN
            RAISE EXCEPTION 'No existe la tabla requerida: %', item.tabla;
        END IF;

        SELECT a.attnum, c.character_maximum_length
          INTO numero_columna, longitud_maxima
          FROM pg_attribute a
          LEFT JOIN information_schema.columns c
            ON c.table_schema = 'public'
           AND c.table_name = split_part(item.tabla, '.', 2)
           AND c.column_name = item.columna
         WHERE a.attrelid = tabla AND a.attname = nombre_columna
           AND a.attnum > 0 AND NOT a.attisdropped;
        IF numero_columna IS NULL THEN
            RAISE EXCEPTION 'La columna %.% no existe', item.tabla, nombre_columna;
        END IF;
        IF longitud_maxima IS NOT NULL AND longitud_maxima < length(nuevo_valor) THEN
            RAISE EXCEPTION 'La columna %.% es demasiado corta para %', item.tabla, nombre_columna, nuevo_valor;
        END IF;

        FOR restriccion IN
            SELECT c.conname, c.conkey, pg_get_constraintdef(c.oid) AS definicion
              FROM pg_constraint c
             WHERE c.conrelid = tabla AND c.contype = 'c'
               AND numero_columna = ANY (c.conkey)
             ORDER BY c.conname
        LOOP
            definicion := restriccion.definicion;
            IF strpos(definicion, quote_literal(nuevo_valor)) > 0 THEN
                RAISE NOTICE 'Ya admitido en %.%: %', item.tabla, nombre_columna, restriccion.conname;
                CONTINUE;
            END IF;
            -- Solamente CHECK de UNA columna, nunca reglas combinadas ni relacionadas con pagos de otros tipos.
            IF coalesce(array_length(restriccion.conkey, 1), 0) <> 1
               OR restriccion.conkey[1] <> numero_columna THEN
                RAISE EXCEPTION 'Restriccion compuesta: %.%. No se altero nada: %',
                    item.tabla, nombre_columna, restriccion.conname;
            END IF;
            IF left(definicion, 7) <> 'CHECK (' OR right(definicion, 1) <> ')' THEN
                RAISE EXCEPTION 'Formato CHECK desconocido en %.%: %',
                    item.tabla, nombre_columna, restriccion.conname;
            END IF;
            expresion := substr(definicion, 8, length(definicion) - 8);
            EXECUTE format('ALTER TABLE %s DROP CONSTRAINT %I', tabla, restriccion.conname);
            EXECUTE format('ALTER TABLE %s ADD CONSTRAINT %I CHECK ((%s) OR (%I = %L))',
                tabla, restriccion.conname, expresion, nombre_columna, nuevo_valor);
            RAISE NOTICE 'Ampliada sin cambiar datos: %.%, restriccion %',
                item.tabla, nombre_columna, restriccion.conname;
        END LOOP;
    END LOOP;
END
$ecr_0017$;
COMMIT;

SELECT c.conrelid::regclass AS tabla, c.conname AS restriccion,
       pg_get_constraintdef(c.oid) AS definicion_actual
  FROM pg_constraint c
 WHERE c.contype = 'c'
   AND c.conrelid IN ('public.pagos'::regclass, 'public.notificaciones'::regclass)
   AND (pg_get_constraintdef(c.oid) ILIKE '%DEVUELTO%')
 ORDER BY c.conrelid::regclass::text, c.conname;