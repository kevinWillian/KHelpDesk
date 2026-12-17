using KHelpDesk.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace KHelpDesk.Api.Hubs;

[Authorize]
public class ChatHub(OnlineUsersTracker tracker) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;
        if (!string.IsNullOrEmpty(userId))
        {
            var ficouOnline = tracker.UsuarioConectou(userId, Context.ConnectionId);

            // Envia para quem acabou de abrir a página a lista de todos que estão online agora
            await Clients.Caller.SendAsync("UsuariosOnlineIniciais", tracker.ObterUsuariosOnline());

            // Avisa os demais clientes se este usuário acabou de entrar
            if (ficouOnline)
            {
                await Clients.Others.SendAsync("UsuarioFicouOnline", userId);
            }
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier;
        if (!string.IsNullOrEmpty(userId))
        {
            var ficouOffline = tracker.UsuarioDesconectou(userId, Context.ConnectionId);
            if (ficouOffline)
            {
                await Clients.Others.SendAsync("UsuarioFicouOffline", userId);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }
}