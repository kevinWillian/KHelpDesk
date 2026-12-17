using System.Collections.Concurrent;

namespace KHelpDesk.Api.Services;

public class OnlineUsersTracker
{
    // Mapeia UserId -> Conjunto de ConnectionIds ativos
    private readonly ConcurrentDictionary<string, HashSet<string>> _conexoes = new();

    public bool UsuarioConectou(string userId, string connectionId)
    {
        var ficouOnlineAgora = false;

        _conexoes.AddOrUpdate(
            userId,
            _ =>
            {
                ficouOnlineAgora = true;
                return [connectionId];
            },
            (_, set) =>
            {
                lock (set)
                {
                    if (set.Count == 0) ficouOnlineAgora = true;
                    set.Add(connectionId);
                }
                return set;
            });

        return ficouOnlineAgora;
    }

    public bool UsuarioDesconectou(string userId, string connectionId)
    {
        if (!_conexoes.TryGetValue(userId, out var set))
            return false;

        var ficouOfflineAgora = false;

        lock (set)
        {
            set.Remove(connectionId);
            if (set.Count == 0)
            {
                _conexoes.TryRemove(userId, out _);
                ficouOfflineAgora = true;
            }
        }

        return ficouOfflineAgora;
    }

    public IReadOnlyCollection<string> ObterUsuariosOnline() =>
        _conexoes.Keys.ToList();
}