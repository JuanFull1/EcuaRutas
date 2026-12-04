using EcuaRutas.Api.Data;
using EcuaRutas.Api.DTOs.Auth;
using EcuaRutas.Api.Models;
using EcuaRutas.Api.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EcuaRutas.Api.Services;

public class AuthService
{
    private readonly EcuaRutasDbContext _context;
    private readonly IPasswordHasher<Usuario> _passwordHasher;
    private readonly JwtService _jwtService;

    public AuthService(
        EcuaRutasDbContext context,
        IPasswordHasher<Usuario> passwordHasher,
        JwtService jwtService)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
    }

    public async Task<LoginResponse?> LoginAsync(LoginRequest request)
    {
        var correo = request.Correo
            .Trim()
            .ToLower();

        var usuario = await _context.Usuarios
            .Include(u => u.Rol)
            .FirstOrDefaultAsync(
                u => u.Correo.ToLower() == correo
                     && u.Activo
            );

        if (usuario is null)
        {
            return null;
        }

        var resultado =
            _passwordHasher.VerifyHashedPassword(
                usuario,
                usuario.PasswordHash,
                request.Password
            );

        if (resultado == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (resultado ==
            PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.PasswordHash =
                _passwordHasher.HashPassword(
                    usuario,
                    request.Password
                );

            usuario.ActualizadoEn = DateTime.UtcNow;

            await _context.SaveChangesAsync();
        }

        var jwt = _jwtService.GenerarToken(usuario);

        return new LoginResponse
        {
            Token = jwt.Token,
            ExpiraEn = jwt.ExpiraEn,

            Usuario = new UsuarioAuthDto
            {
                Id = usuario.Id,
                Nombres = usuario.Nombres,
                Apellidos = usuario.Apellidos,
                Correo = usuario.Correo,
                Rol = usuario.Rol.Codigo,
                CooperativaId = usuario.CooperativaId
            }
        };
    }

    // Registro público: el rol siempre es CLIENTE; nunca se acepta un rol del request.
    public async Task RegistrarClienteAsync(
        RegistroClienteRequest request,
        CancellationToken ct = default)
    {
        var correo = request.Correo.Trim().ToLowerInvariant();
        var cedula = request.Cedula.Trim();
        var nombres = request.Nombres.Trim();
        var apellidos = request.Apellidos.Trim();
        var telefono = string.IsNullOrWhiteSpace(request.Telefono)
            ? null
            : request.Telefono.Trim();

        if (cedula.Length != 10 || !cedula.All(char.IsDigit))
            throw new ArgumentException("Ingresa una cédula de 10 dígitos.");

        if (nombres.Length == 0 || apellidos.Length == 0)
            throw new ArgumentException("Ingresa tus nombres y apellidos.");

        if (request.Password.Length < 8 ||
            !request.Password.Any(char.IsLetter) ||
            !request.Password.Any(char.IsDigit))
            throw new ArgumentException(
                "La contraseña debe tener al menos 8 caracteres, con letras y números.");

        if (await _context.Usuarios.AnyAsync(u => u.Correo.ToLower() == correo, ct))
            throw new InvalidOperationException("Ya existe una cuenta con ese correo.");

        if (await _context.Usuarios.AnyAsync(u => u.Cedula == cedula, ct))
            throw new InvalidOperationException("Ya existe una cuenta con esa cédula.");

        var rol = await _context.Roles
            .FirstOrDefaultAsync(r => r.Codigo == "CLIENTE", ct)
            ?? throw new InvalidOperationException("El registro de clientes no está disponible.");

        var ahora = DateTime.UtcNow;

        var usuario = new Usuario
        {
            RolId = rol.Id,
            CooperativaId = null,
            Cedula = cedula,
            Nombres = nombres,
            Apellidos = apellidos,
            Correo = correo,
            Telefono = telefono,
            Activo = true,
            CreadoEn = ahora,
            ActualizadoEn = ahora
        };

        usuario.PasswordHash = _passwordHasher.HashPassword(usuario, request.Password);

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync(ct);
    }
}
