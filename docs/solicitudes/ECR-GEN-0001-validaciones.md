# ECR-GEN-0001 — Validacion integral de datos

Rama oficial: `feature/ecr-gen-0001`. Base: `develop`.

## Reglas aplicadas

- **Cedula:** exactamente 10 digitos; provincia 01-24; tercer digito 0-5; algoritmo modulo 10 con coeficientes 2,1,2,1,2,1,2,1,2.
- **RUC:** 13 digitos, provincia 01-24. Persona natural: cedula valida y establecimiento no 000. Sociedad privada (tercer digito 9) / entidad publica (tercer digito 6): verificador modulo 11 y establecimiento distinto de cero.
- **Correo:** formato local@dominio.ext, sin espacios, maximo 150 caracteres; las reglas de unicidad existentes se mantienen.
- **Telefono:** opcional donde asi lo define el DTO; si se proporciona, 7-15 digitos numericos sin espacios.
- **Nacimiento:** fecha real, no futura, antiguedad maxima de 120 anos. No se impone mayoria de edad: el sistema transporta menores.
- **Contrasena nueva:** 8-100 caracteres, al menos una mayuscula, una minuscula, un numero y un simbolo, sin espacios. La politica no bloquea el login de cuentas existentes.
- **Documentos de pasajeros:** si el DTO declara `TipoDocumento`, se valida segun CEDULA, RUC o PASAPORTE. Los otros tipos no se tratan como cedula por defecto.

Se aplican DataAnnotations a DTOs de entrada compatibles (usuarios, cooperativas, clientes y pasajeros). `[ApiController]` responde 400. La API devuelve `message` y `errors` para que los formularios muestren el motivo.

## Pruebas requeridas antes de los commits

1. Cedula valida; rechazar digito verificador alterado, provincia 99 y longitud incorrecta.
2. RUC natural valido; rechazar establecimiento 000, tercer digito y verificador invalidos. Verificar RUC juridico / publico reales anonimizados si se dispone de ellos.
3. Correo valido / sin @ / sin dominio.
4. Telefono de 7, 10 y 15 digitos; rechazar letras y extensiones fuera de rango.
5. Nacimiento real, inexistente (por ejemplo 31 de febrero), futuro y mayor a 120 anos.
6. Contrasena fuerte y contrasenas sin mayuscula, sin minuscula, sin numero, sin simbolo o cortas.
7. Registro cliente, alta / edicion de usuario, alta / edicion de cooperativa, pasajero / reserva.
8. Verificar error HTTP 400 y texto visible en Angular. Verificar tambien duplicados HTTP 409.
9. Editar registros historicos sin alterar datos ajenos; revisar los que tengan identificadores preexistentes incorrectos.
10. `dotnet build` y `npm run build`; anotar limitaciones preexistentes de la suite automatica.

No modifica Models, DbContext, SQL ni filas de PostgreSQL. No crea PR ni realiza merge.