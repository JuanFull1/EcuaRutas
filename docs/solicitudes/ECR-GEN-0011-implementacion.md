# ECR-GEN-0011 - Catálogos y fotografías de buses

## Cambios de la solicitud
- Catálogo persistente de marcas CHASIS / CARROCERIA, administrado por ADMIN.
- Selección de marcas por cooperativas, validada en backend; los nombres históricos se migran.
- El formulario deja de solicitar color y capacidad manual; la capacidad y los pisos vienen de la plantilla.
- Bus nuevo y sus asientos se crean en una única operación de EF Core.
- Cambio de plantilla calcula capacidad y conserva protección de boletos vendidos.
- Carga de foto JPG/PNG/WebP, máximo 5 MB, en `/uploads/buses`, con validación de propietario.
- Se conservan las columnas de color, capacidad y foto_url para compatibilidad histórica.

## Base de datos (OBLIGATORIO antes de usar los catálogos)
1. Respaldar la base PostgreSQL actual.
2. Ejecutar con pgAdmin (Query Tool) `backend/EcuaRutas.Api/Sql/Patches/ECR-GEN-0011-catalogo-marcas.sql`.
3. Consultar `SELECT tipo,nombre,activo FROM public.catalogo_marcas_bus ORDER BY tipo,nombre;`.
4. No se eliminan columnas, buses, boletos, plantillas, ni asientos existentes.

## Pruebas manuales
1. ADMIN: abrir `/admin/marcas-buses`, crear, modificar, desactivar y reactivar marcas.
2. COOPERATIVA: no poder crear ni editar marcas; sí poder consultar las activas.
3. COOPERATIVA: seleccionar marcas de chasis/carrocera en el registro de buses.
4. Crear bus con plantilla activa: comprobar que capacidad = número de asientos activos y se copian los asientos.
5. Cambiar plantilla de un bus sin ventas: comprobar actualización de capacidad, pisos y baño.
6. Intentar cambiar plantilla de bus con venta: confirmar bloqueo sin borrar asientos.
7. Subir JPG/PNG/WebP: aparece la foto al editar y en el listado; archivo inválido >5 MB se rechaza.
8. No poder subir foto a un bus de otra cooperativa.
9. Verificar que autobuses existentes conservan su imagen y datos; no se pierde historial.

## GitFlow
Solo commits locales tras pruebas. Push único; PR y merge únicamente en Cierre de UtaFlow.
