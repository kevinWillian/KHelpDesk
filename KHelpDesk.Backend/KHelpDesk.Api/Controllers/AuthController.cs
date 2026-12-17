using KHelpDesk.Api.Extensions;
using KHelpDesk.Application.DTOs;
using KHelpDesk.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KHelpDesk.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(AuthService authService) : ControllerBase
{
    [HttpPost("login")]
    [EnableRateLimiting("login-limit")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
    {
        var response = await authService.LoginAsync(request);
        return Ok(response);
    }

    [Authorize]
    [HttpPost("alterar-senha")]
    public async Task<IActionResult> AlterarSenha([FromBody] AlterarSenhaRequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        await authService.AlterarPropriaSenhaAsync(usuarioId, request);
        return NoContent();
    }

    [Authorize]
    [HttpPost("2fa/setup")]
    public async Task<ActionResult<Setup2FAResponse>> Iniciar2FA()
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        var setup = await authService.IniciarConfiguracao2FAAsync(usuarioId);
        return Ok(setup);
    }

    [Authorize]
    [HttpPost("2fa/confirmar")]
    public async Task<IActionResult> Confirmar2FA([FromBody] Confirmar2FARequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        await authService.Confirmar2FAAsync(usuarioId, request.Codigo);
        return NoContent();
    }

    [Authorize]
    [HttpPost("2fa/desativar")]
    public async Task<IActionResult> Desativar2FA([FromBody] Desativar2FARequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        await authService.Desativar2FAAsync(usuarioId, request.SenhaAtual);
        return NoContent();
    }
}