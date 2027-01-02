using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Dibujos que se bajan recien cuando una pantalla los muestra (StreamingAssets/img): asi no demoran el arranque.</summary>
    public static class RemoteArt
    {
        private static readonly Dictionary<string, Texture2D> Ready = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Action<Texture2D>> Waiting = new Dictionary<string, Action<Texture2D>>();

        /// <summary>Para quien dibuja cada cuadro: null mientras llega.</summary>
        public static Texture2D Get(string path)
        {
            if (Ready.TryGetValue(path, out var texture)) return texture;
            if (!Waiting.ContainsKey(path)) Fetch(path);
            return null;
        }

        /// <summary>Para pantallas que se arman una vez: el dibujo aparece solo cuando llega.</summary>
        public static void Into(RawImage image, string path)
        {
            var texture = Get(path);
            image.texture = texture;
            image.enabled = texture != null;
            if (texture == null && Waiting.ContainsKey(path))
                Waiting[path] += loaded =>
                {
                    if (image == null) return;   // la pantalla ya se cerro
                    image.texture = loaded;
                    image.enabled = loaded != null;
                };
        }

        private static void Fetch(string path)
        {
            Waiting[path] = null;
            string url = Application.streamingAssetsPath + "/img/" + path;
            if (!url.Contains("://")) url = "file://" + url;
            var request = UnityWebRequestTexture.GetTexture(url, true);
            request.SendWebRequest().completed += _ =>
            {
                Texture2D texture = null;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    texture = DownloadHandlerTexture.GetContent(request);
                    texture.wrapMode = TextureWrapMode.Clamp;   // WebGL1: tamanos que no son potencia de dos
                    Ready[path] = texture;
                }
                else Debug.LogWarning("No bajo el dibujo " + path + ": " + request.error);
                var pending = Waiting[path];
                Waiting.Remove(path);   // si fallo, la proxima vez se vuelve a pedir
                pending?.Invoke(texture);
                request.Dispose();
            };
        }
    }
}
