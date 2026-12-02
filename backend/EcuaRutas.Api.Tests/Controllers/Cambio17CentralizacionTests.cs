using System.Reflection;
using System.Security.Claims;
using EcuaRutas.Api.Controllers;
using EcuaRutas.Api.DTOs.ResolucionesAnt;
using EcuaRutas.Api.DTOs.Rutas;
using EcuaRutas.Api.Models;
using EcuaRutas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace EcuaRutas.Api.Tests.Controllers;

public class Cambio17CentralizacionTests
{
    [Fact]
    public void LugarPostPutYDeleteSoloPermitenAdmin()
    {
        foreach (var nombre in new[] { "Crear", "Actualizar", "DarDeBaja" })
        {
            var atributo = typeof(LugaresController).GetMethod(nombre)!
                .GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(atributo);
            Assert.Equal("ADMIN", atributo!.Roles);
        }

        var getAtributos = typeof(LugaresController).GetMethods()
            .Where(m => m.Name is "Listar" or "Obtener")
            .Select(m => m.GetCustomAttribute<AuthorizeAttribute>())
            .ToList();
        Assert.All(getAtributos, atributo =>
        {
            Assert.NotNull(atributo);
            Assert.Equal("COOPERATIVA,ADMIN", atributo!.Roles);
        });
    }

    [Fact]
    public void ResolucionPostSoloPermiteAdmin()
    {
        var metodo = typeof(ResolucionesAntController).GetMethod("Crear")!;
        var atributo = metodo.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(atributo);
        Assert.Equal("ADMIN", atributo!.Roles);
        Assert.Null(typeof(ResolucionesAntController).GetCustomAttribute<AuthorizeAttribute>());
    }

    [Fact]
    public async Task CooperativaSoloVeSusResoluciones()
    {
        var servicio = new ResolucionFiltroPruebaService();
        var controller = new ResolucionesAntController(servicio);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[]
                    {
                        new Claim(ClaimTypes.Role, "COOPERATIVA"),
                        new Claim("cooperativa_id", "5")
                    },
                    "Prueba"))
            }
        };

        var respuesta = await controller.Listar(default);
        var ok = Assert.IsType<OkObjectResult>(respuesta);
        var resoluciones = Assert.IsAssignableFrom<IEnumerable<ResolucionAntDto>>(ok.Value);
        Assert.All(resoluciones, r => Assert.Equal(5, r.CooperativaId));
    }

    [Fact]
    public void NombreRutaSeGeneraDesdeOrigenYDestino()
    {
        var origen = new Lugare { Nombre = "Quito" };
        var destino = new Lugare { Nombre = "Guayaquil" };

        Assert.Equal("Quito - Guayaquil", RutaService.GenerarNombreRuta(origen, destino));
    }

    [Fact]
    public void DtoRutaNoExigeNombre()
    {
        var propiedad = typeof(CrearRutaDto).GetProperty("Nombre")!;
        Assert.Null(propiedad.GetCustomAttribute<System.ComponentModel.DataAnnotations.RequiredAttribute>());
    }

    [Fact]
    public async Task OrigenODestinoInexistenteDevuelve400()
    {
        var controller = new RutasController(new RutaInexistentePruebaService());

        var respuesta = await controller.Crear(new CrearRutaDto
        {
            Nombre = "Nombre manual",
            OrigenLugarId = 999,
            DestinoLugarId = 1000,
            TipoViaje = "DIRECTO"
        }, default);

        var objeto = Assert.IsAssignableFrom<ObjectResult>(respuesta.Result);
        Assert.Equal(400, objeto.StatusCode);
    }

    private sealed class ResolucionFiltroPruebaService : IResolucionAntService
    {
        public Task<IReadOnlyList<ResolucionAntDto>> ListarAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ResolucionAntDto>>(new[]
            {
                new ResolucionAntDto { Id = 1, CooperativaId = 5, NumeroResolucion = "A" },
                new ResolucionAntDto { Id = 2, CooperativaId = 8, NumeroResolucion = "B" }
            });

        public Task<ResolucionAntDto?> ObtenerAsync(long id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ResolucionAntDto> CrearAsync(CrearResolucionAntDto request, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ResolucionAntDto?> ActualizarAsync(long id, ActualizarResolucionAntDto request, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> DarDeBajaAsync(long id, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class RutaInexistentePruebaService : IRutaService
    {
        public Task<IReadOnlyList<RutaDto>> ListarAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RutaDto?> ObtenerAsync(long id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RutaDto> CrearAsync(CrearRutaDto request, CancellationToken ct = default)
            => throw new ReglaNegocioException(400, "Origen o destino no válido.");
        public Task<RutaDto?> ActualizarAsync(long id, ActualizarRutaDto request, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> DarDeBajaAsync(long id, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
