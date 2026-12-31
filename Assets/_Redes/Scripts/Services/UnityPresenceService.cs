using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Redes.Core;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Networking;

namespace Redes.Services
{
    /// <summary>
    /// Presencia en Unity Lobby: un lobby global donde cada jugador publica sus datos. Va por HTTPS (sin sockets),
    /// consultando cada pocos segundos. Cada dato es un texto corto; "-" es vacio.
    /// </summary>
    public class UnityPresenceService
    {
        [Serializable] public class Value { public string value = "-"; public string visibility = "member"; }
        /// <summary>n nombre, s estado, b latido, m sala donde esta, a acepta invitaciones, h su sala, i sus invitaciones, y sus respuestas.</summary>
        [Serializable] public class Data { public Value n = new Value(), s = new Value(), b = new Value(), m = new Value(), a = new Value(), h = new Value(), i = new Value(), y = new Value(); }
        [Serializable] public class Member { public string id; public Data data; }
        [Serializable] public class Snapshot { public string hostId; public Member[] players; }
        [Serializable] private class Join { public string name = "presencia"; public int maxPlayers = 100; public bool isPrivate = true; public Member player; }
        [Serializable] private class Update { public Data data; }

        private const string Api = "https://lobby.services.api.unity.com/v1/";

        private readonly string _lobby;

        public UnityPresenceService(string room) => _lobby = "ad-presencia" + (string.IsNullOrEmpty(room) ? "" : "-" + room);

        public string Me => AuthenticationService.Instance.PlayerId;

        /// <summary>Entra al lobby de presencia (lo crea si no existe). Volver a entrar no duplica al jugador.</summary>
        public async Task<bool> Enter(Data data) =>
            await Send("POST", _lobby + "/createorjoin", JsonUtility.ToJson(new Join { player = new Member { id = Me, data = data } })) != null;

        public async Task<Snapshot> Read()
        {
            string json = await Send("GET", _lobby, null);
            return json == null ? null : JsonUtility.FromJson<Snapshot>(json);
        }

        public async Task<bool> Publish(Data data) =>
            await Send("POST", _lobby + "/players/" + Me, JsonUtility.ToJson(new Update { data = data })) != null;

        public Task Remove(string id) => Send("DELETE", _lobby + "/players/" + id, null);

        private static async Task<string> Send(string method, string path, string body)
        {
            using (var request = new UnityWebRequest(Api + path, method))
            {
                if (body != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Authorization", "Bearer " + AuthenticationService.Instance.AccessToken);
                request.timeout = 12;
                var done = new TaskCompletionSource<bool>();
                request.SendWebRequest().completed += _ => done.SetResult(true);
                await done.Task;
                if (request.result == UnityWebRequest.Result.Success) return request.downloadHandler.text ?? "";
                if (request.responseCode != 429) RedesLog.Warn(RedesLog.LOBBY, $"[PRESENCIA] {method} {request.responseCode}");
                return null;
            }
        }
    }
}
