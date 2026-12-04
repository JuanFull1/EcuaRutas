using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs.Usuarios;
using EcuaRutas.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Services;

/// <summary>
/// Administración exclusiva de OFICINISTA en la cooperativa autenticada.
/// Nunca admite RolId ni CooperativaId enviados por el navegador.
/// </summary>
public sealed class OficinistasCooperativaService
{
    private readonly EcuaRutasDbContext _context;
    private readonly IPasswordHasher<Usuario> _passwordHasher;

    public OficinistasCooperativaService(
        EcuaRutasDbContext context,
        IPasswordHasher<Usuario> passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync(
        long cooperativaId, string? busqueda, bool? activo, CancellationToken ct)
    {
        await ExigirCooperativaActivaAsync(cooperativaId, ct);
        var consulta = ConsultaPropia(cooperativaId);

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var texto = busqueda.Trim().ToLowerInvariant();
            consulta = consulta.Where(u =>
                u.Nombres.ToLower().Contains(texto) ||
                u.Apellidos.ToLower().Contains(texto) ||
                u.Correo.ToLower().Contains(texto) ||
                (u.Cedula != null && u.Cedula.Contains(texto)));
        }

        if (activo.HasValue)
            consulta = consulta.Where(u => u.Activo == activo.Value);

        return await Proyectar(consulta)
            .OrderBy(u => u.Nombres)
            .ThenBy(u => u.Apellidos)
            .ToListAsync(ct);
    }

    public async Task<UsuarioDto?> ObtenerAsync(
        long cooperativaId, long id, CancellationToken ct)
    {
        await ExigirCooperativaActivaAsync(cooperativaId, ct);
        return await Proyectar(ConsultaPropia(cooperativaId).Where(u => u.Id == id))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<UsuarioDto> CrearAsync(
        long cooperativaId, CrearOficinistaCooperativaRequest request, CancellationToken ct)
    {
        await ExigirCooperativaActivaAsync(cooperativaId, ct);
        var cedula = NormalizarCedula(request.Cedula);
        var correo = NormalizarCorreo(request.Correo);
        var nombres = NormalizarNombre(request.Nombres, "nombres");
        var apellidos = NormalizarNombre(request.Apellidos, "apellidos");
        ValidarPassword(request.Password);
        if (request.Password != request.ConfirmarPassword)
            throw new ArgumentException("Las contraseñas no coinciden.");

        await ExigirUnicidadAsync(correo, cedula, null, ct);

        var rolId = await _context.Roles
            .AsNoTracking()
            .Where(r => r.Codigo == "OFICINISTA")
            .Select(r => (long?)r.Id)
            .FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("No existe el rol OFICINISTA en la base de datos.");

        var ahora = DateTime.UtcNow;
        var nuevo = new Usuario
        {
            Cedula = cedula,
            Nombres = nombres,
            Apellidos = apellidos,
            Correo = correo,
            Telefono = NormalizarTelefono(request.Telefono),
            RolId = rolId,
            CooperativaId = cooperativaId,
            Activo = true,
            CreadoEn = ahora,
            ActualizadoEn = ahora
        };
        nuevo.PasswordHash = _passwordHasher.HashPassword(nuevo, request.Password);
        _context.Usuarios.Add(nuevo);
        await _context.SaveChangesAsync(ct);
        return (await ObtenerAsync(cooperativaId, nuevo.Id, ct))!;
    }

    public async Task<UsuarioDto?> ActualizarAsync(
        long cooperativaId, long id, ActualizarOficinistaCooperativaRequest request,
        CancellationToken ct)
    {
        await ExigirCooperativaActivaAsync(cooperativaId, ct);
        var usuario = await ConsultaPropia(cooperativaId)
            .FirstOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null) return null;

        var cedula = NormalizarCedula(request.Cedula);
        var correo = NormalizarCorreo(request.Correo);
        await ExigirUnicidadAsync(correo, cedula, id, ct);
        usuario.Cedula = cedula;
        usuario.Nombres = NormalizarNombre(request.Nombres, "nombres");
        usuario.Apellidos = NormalizarNombre(request.Apellidos, "apellidos");
        usuario.Correo = correo;
        usuario.Telefono = NormalizarTelefono(request.Telefono);
        usuario.ActualizadoEn = DateTime.UtcNow;
        // RolId y CooperativaId se conservan: no se pueden elevar permisos.
        await _context.SaveChangesAsync(ct);
        return await ObtenerAsync(cooperativaId, id, ct);
    }

    public async Task<bool> CambiarEstadoAsync(
        long cooperativaId, long id, bool activo, CancellationToken ct)
    {
        await ExigirCooperativaActivaAsync(cooperativaId, ct);
        var usuario = await ConsultaPropia(cooperativaId)
            .FirstOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null) return false;
        usuario.Activo = activo;
        usuario.ActualizadoEn = DateTime.UtcNow;
        await _context.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> RestablecerPasswordAsync(
        long cooperativaId, long id, CambiarPasswordOficinistaRequest request, CancellationToken ct)
    {
        await ExigirCooperativaActivaAsync(cooperativaId, ct);
        ValidarPassword(request.NuevaPassword);
        if (request.NuevaPassword != request.ConfirmarPassword)
            throw new ArgumentException("Las contraseñas no coinciden.");
        var usuario = await ConsultaPropia(cooperativaId)
            .FirstOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null) return false;
        usuario.PasswordHash = _passwordHasher.HashPassword(usuario, request.NuevaPassword);
        usuario.ActualizadoEn = DateTime.UtcNow;
        await _context.SaveChangesAsync(ct);
        return true;
    }

    private IQueryable<Usuario> ConsultaPropia(long cooperativaId) =>
        _context.Usuarios.Where(u => u.CooperativaId == cooperativaId &&
                                      u.Rol.Codigo == "OFICINISTA");

    private static IQueryable<UsuarioDto> Proyectar(IQueryable<Usuario> consulta) =>
        consulta.AsNoTracking().Select(u => new UsuarioDto
        {
            Id = u.Id,
            Cedula = u.Cedula,
            Nombres = u.Nombres,
            Apellidos = u.Apellidos,
            Correo = u.Correo,
            Telefono = u.Telefono,
            Activo = u.Activo,
            RolId = u.RolId,
            RolCodigo = u.Rol.Codigo,
            RolNombre = u.Rol.Nombre,
            CooperativaId = u.CooperativaId,
            CooperativaNombre = u.Cooperativa != null ? u.Cooperativa.Nombre : null,
            CreadoEn = u.CreadoEn,
            ActualizadoEn = u.ActualizadoEn
        });

    private async Task ExigirCooperativaActivaAsync(long cooperativaId, CancellationToken ct)
    {
        if (cooperativaId <= 0 ||
            !await _context.Cooperativas.AsNoTracking()
                .AnyAsync(c => c.Id == cooperativaId && c.Activa, ct))
            throw new ReglaNegocioException(403,
                "La cuenta no tiene una cooperativa activa asociada.");
    }

    private async Task ExigirUnicidadAsync(
        string correo, string cedula, long? excluirId, CancellationToken ct)
    {
        if (await _context.Usuarios.AsNoTracking().AnyAsync(u =>
            u.Correo.ToLower() == correo && (!excluirId.HasValue || u.Id != excluirId.Value), ct))
            throw new InvalidOperationException("Ya existe un usuario con ese correo.");

        if (await _context.Usuarios.AsNoTracking().AnyAsync(u =>
            u.Cedula == cedula && (!excluirId.HasValue || u.Id != excluirId.Value), ct))
            throw new InvalidOperationException("Ya existe un usuario con esa cédula.");
    }

    private static string NormalizarCedula(string valor)
    {
        var cedula = (valor ?? string.Empty).Trim();
        if (cedula.Length != 10 || !cedula.All(char.IsDigit))
            throw new ArgumentException("La cédula debe contener 10 dígitos.");
        return cedula;
    }

    private static string NormalizarCorreo(string valor)
    {
        var correo = (valor ?? string.Empty).Trim().ToLowerInvariant();
        if (correo.Length == 0 || correo.Length > 150 ||
            !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correo))
            throw new ArgumentException("Ingresa un correo electrónico válido.");
        return correo;
    }

    private static string NormalizarNombre(string valor, string campo)
    {
        var texto = (valor ?? string.Empty).Trim();
        if (texto.Length < 2 || texto.Length > 120)
            throw new ArgumentException($"El campo {campo} debe contener entre 2 y 120 caracteres.");
        return texto;
    }

    private static string? NormalizarTelefono(string? valor)
    {
        var texto = valor?.Trim();
        if (texto?.Length > 30)
            throw new ArgumentException("El teléfono no puede superar los 30 caracteres.");
        return string.IsNullOrEmpty(texto) ? null : texto;
    }

    private static void ValidarPassword(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 10 || password.Length > 100 ||
            !password.Any(char.IsUpper) || !password.Any(char.IsLower) ||
            !password.Any(char.IsDigit) || !password.Any(c => !char.IsLetterOrDigit(c)))
            throw new ArgumentException(
                "La contraseña debe tener de 10 a 100 caracteres, con mayúscula, minúscula, número y símbolo.");
    }
}
