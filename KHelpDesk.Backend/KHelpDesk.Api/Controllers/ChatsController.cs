using KHelpDesk.Api.Extensions;
using KHelpDesk.Application.DTOs;
using KHelpDesk.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using KHelpDesk.Api.Hubs;
using KHelpDesk.Infrastructure.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace KHelpDesk.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ChatsController(
    ChatPessoaService service,
    IHubContext<ChatHub> hubContext,
    AppDbContext db) : ControllerBase
{
    [HttpPost("abrir")]
    public async Task<ActionResult<ConversaDto>> AbrirConversa([FromBody] AbrirChatRequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        var conversa = await service.AbrirOuObterConversaAsync(usuarioId, request.DestinatarioId);
        return Ok(conversa);
    }

    [HttpPost("{conversaId:guid}/mensagens")]
    public async Task<ActionResult<MensagemChatDto>> EnviarMensagem(Guid conversaId, [FromBody] EnviarMensagemChatRequest request)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        var msg = await service.EnviarMensagemChatAsync(conversaId, usuarioId, request.Conteudo);
        
        var conversa = await db.ConversasDiretas.AsNoTracking().FirstOrDefaultAsync(c => c.Id == conversaId);
        if (conversa is not null)
        {
            var destinatarioId = conversa.Usuario1Id == usuarioId
                ? conversa.Usuario2Id.ToString()
                : conversa.Usuario1Id.ToString();

            var payload = new
            {
                conversaId,
                mensagem = msg
            };

            await hubContext.Clients.Users(destinatarioId, usuarioId.ToString())
                .SendAsync("NovaMensagem", payload);
        }

        return Ok(msg);
    }

    [HttpDelete("{conversaId:guid}/mensagens/{mensagemId:guid}")]
    public async Task<IActionResult> ApagarMensagem(Guid conversaId, Guid mensagemId)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        await service.ApagarMensagemChatAsync(conversaId, mensagemId, usuarioId);
        
        var conversa = await db.ConversasDiretas.AsNoTracking().FirstOrDefaultAsync(c => c.Id == conversaId);
        if (conversa is not null)
        {
            await hubContext.Clients.Users(conversa.Usuario1Id.ToString(), conversa.Usuario2Id.ToString())
                .SendAsync("MensagemApagada", new { conversaId, mensagemId });
        }
        
        return NoContent();
    }

    [HttpPatch("{conversaId:guid}/lida")]
    public async Task<IActionResult> MarcarComoLida(Guid conversaId)
    {
        var usuarioId = User.ObterUsuarioLogadoId();
        await service.MarcarComoLidaAsync(conversaId, usuarioId);
        return NoContent();
    }
}