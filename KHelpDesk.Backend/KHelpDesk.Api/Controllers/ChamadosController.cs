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
public class ChamadosController(ChamadoService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ChamadoResumoDto>>> Listar([FromQuery] StatusChamado? status)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        var perfil = User.ObterPerfilLogado();
        var lista = await service.ListarAsync(status, usuarioId, perfil);
        return Ok(lista);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ChamadoDetalheDto>> Detalhar(Guid id)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        var perfil = User.ObterPerfilLogado();
        var detalhe = await service.ObterDetalheAsync(id, usuarioId, perfil);
        return Ok(detalhe);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id)
    {
        await service.ExcluirAsync(id);
        return NoContent();
    }

    [HttpPost]
    public async Task<ActionResult<ChamadoDetalheDto>> Criar([FromBody] CriarChamadoRequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        var criado = await service.CriarAsync(request, usuarioId);
        return CreatedAtAction(nameof(Detalhar), new { id = criado.Id }, criado);
    }

    [Authorize(Roles = "Tecnico,Admin")]
    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> MoverStatus(Guid id, [FromBody] MoverChamadoRequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        await service.MoverStatusAsync(id, request.NovoStatus, usuarioId);
        return NoContent();
    }

    [Authorize(Roles = "Tecnico,Admin")]
    [HttpPatch("{id:guid}/atribuir")]
    public async Task<IActionResult> AtribuirTecnico(Guid id, [FromBody] AtribuirTecnicoRequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        await service.AtribuirTecnicoAsync(id, request.TecnicoId, usuarioId);
        return NoContent();
    }

    [HttpPost("{id:guid}/interacoes")]
    public async Task<IActionResult> Responder(Guid id, [FromBody] NovaInteracaoRequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        var perfil = User.ObterPerfilLogado();
        var ehEquipeSuporte = perfil is PerfilUsuario.Tecnico or PerfilUsuario.Admin;

        await service.ResponderAsync(id, request, usuarioId, ehEquipeSuporte);
        return NoContent();
    }
}