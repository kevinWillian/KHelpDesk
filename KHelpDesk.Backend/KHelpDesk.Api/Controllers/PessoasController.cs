using KHelpDesk.Api.Extensions;
using KHelpDesk.Application.DTOs;
using KHelpDesk.Application.Services;
using KHelpDesk.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KHelpDesk.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class PessoasController(ChatPessoaService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<UsuarioDto>>> Listar([FromQuery] string? busca)
    {
        var ehAdmin = User.ObterPerfilLogado() == PerfilUsuario.Admin;
        var lista = await service.ListarPessoasAsync(busca, incluirDadosSeguranca: ehAdmin);
        return Ok(lista);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<UsuarioDto>> Criar([FromBody] CriarUsuarioRequest request)
    {
        var criado = await service.CriarUsuarioAsync(request);
        return Created($"/api/pessoas/{criado.Id}", criado);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/resetar-senha")]
    public async Task<ActionResult<ResetarSenhaAdminResponse>> ResetarSenha(Guid id)
    {
        var resultado = await service.ResetarSenhaUsuarioAsync(id);
        return Ok(resultado);
    }

    [HttpPatch("presenca")]
    public async Task<IActionResult> AtualizarPresenca([FromBody] AtualizarPresencaRequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        await service.AtualizarPresencaAsync(usuarioId, request.Presenca);
        return NoContent();
    }
}