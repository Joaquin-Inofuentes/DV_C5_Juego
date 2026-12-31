using System;
using System.Collections.Generic;
using Redes.Balance;
using Redes.Core;
using Redes.Models;
using Redes.Photon;
using Redes.Services;
using Redes.Views;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>
    /// Escucha el bus y arma las metricas: sesion, pantallas, modos, partidas, comandos y opciones. A donde van
    /// lo decide el <see cref="IAnalyticsSink"/>.
    /// </summary>
    public class MetricsController : MonoBehaviour
    {
        private readonly IAnalyticsSink _sink = new UnityAnalyticsSink();
        private readonly CommandTally _commands = new CommandTally();

        private float _start;
        private int _played, _won;
        private string _screen = "carga", _controls = "teclado";
        private Dictionary<string, object> _ending;

        [RuntimeInitializeOnLoadMethod]
        private static void Install()
        {
            var go = new GameObject("[Metrics]");
            DontDestroyOnLoad(go);
            go.AddComponent<MetricsController>();
        }

        private void Awake()
        {
            _start = Time.realtimeSinceStartup;
            _controls = TouchSticks.Active ? "tactil" : "teclado";
            GameBus.On<ScreenShown>(OnScreen);
            GameBus.On<ModeChosen>(OnMode);
            GameBus.On<InputSampled>(OnInput);
            GameBus.On<MatchStarted>(OnStarted);
            GameBus.On<MatchEnded>(OnEnded);
            GameBus.On<MatchLeft>(OnLeft);
            GameBus.On<LevelShown>(OnLevel);
            GameBus.On<OptionChanged>(OnOption);
            GameBus.On<ConsentChanged>(OnConsent);
            _sink.SetAllowed(ConsentModel.Allowed);
            SessionStart();
        }

        private void OnDestroy()
        {
            GameBus.Off<ScreenShown>(OnScreen);
            GameBus.Off<ModeChosen>(OnMode);
            GameBus.Off<InputSampled>(OnInput);
            GameBus.Off<MatchStarted>(OnStarted);
            GameBus.Off<MatchEnded>(OnEnded);
            GameBus.Off<MatchLeft>(OnLeft);
            GameBus.Off<LevelShown>(OnLevel);
            GameBus.Off<OptionChanged>(OnOption);
            GameBus.Off<ConsentChanged>(OnConsent);
        }

        // La pagina no avisa cuando la cierran: cada vez que se deja la pestana se manda como va la sesion.
        private void OnApplicationFocus(bool focus) { if (!focus) SessionEnd(); }
        private void OnApplicationPause(bool paused) { if (paused) SessionEnd(); }
        private void OnApplicationQuit() => SessionEnd();

        private Dictionary<string, object> Values(params (string key, object value)[] extra)
        {
            var values = new Dictionary<string, object> { { "plataforma", DeviceInfo.Current.plataforma }, { "controles", _controls } };
            foreach (var (key, value) in extra) values[key] = value;
            return values;
        }

        private void SessionStart()
        {
            var d = DeviceInfo.Current;
            bool first = PlayerPrefs.GetInt("visto", 0) == 0;
            PlayerPrefs.SetInt("visto", 1);
            _sink.Record("sesionInicio", Values(("sistema", d.sistema), ("navegador", d.navegador), ("anchoPantalla", d.ancho),
                ("altoPantalla", d.alto), ("tactil", d.tactil), ("idioma", d.idioma), ("zonaHoraria", d.zona),
                ("horaLocal", DateTime.Now.Hour), ("diaSemana", ((int)DateTime.Now.DayOfWeek + 6) % 7 + 1), ("jugadorNuevo", first)));
        }

        private void SessionEnd()
        {
            _sink.Record("sesionFin", Values(("duracionSeg", (int)(Time.realtimeSinceStartup - _start)), ("partidas", _played),
                ("victorias", _won), ("pantalla", _screen), ("horaLocal", DateTime.Now.Hour)));
            _sink.Flush();
        }

        private void OnScreen(ScreenShown e)
        {
            if (e.Screen == _screen) return;
            _screen = e.Screen;
            _sink.Record("pantallaVista", Values(("pantalla", _screen)));
        }

        private void OnMode(ModeChosen e) => _sink.Record("modoElegido", Values(("modoJuego", e.Mode.ToString()), ("conexion", e.Connection)));

        private void OnInput(InputSampled e)
        {
            _controls = e.Touch ? "tactil" : "teclado";
            if (e.Slot == 0) _commands.Sample(e.Buttons);
        }

        private Dictionary<string, object> Match(MatchNumbers n) => Values(("modoJuego", n.Mode.ToString()), ("mapa", n.Map), ("nivel", n.Level),
            ("conexion", n.Connection), ("jugadores", n.People), ("bots", n.Bots));

        private Dictionary<string, object> Summary(MatchNumbers n)
        {
            var values = Match(n);
            values["bajas"] = n.Kills;
            values["muertes"] = n.Deaths;
            values["racha"] = n.Streak;
            values["puntos"] = ScoreRules.Points(n.Kills, n.Deaths, n.Streak, false);
            values["duracionSeg"] = (int)n.Seconds;
            values["fps"] = Mathf.RoundToInt(n.Fps);
            values["disparos"] = n.Shots;
            values["recargas"] = _commands.Of((int)InputButton.Reload);
            values["cuchillazos"] = _commands.Of((int)InputButton.Shove);
            values["teletransportes"] = _commands.Of((int)InputButton.Teleport);
            values["agachadas"] = _commands.Of((int)InputButton.Crouch);
            values["lanzamientos"] = _commands.Of((int)InputButton.Throw);
            values["usosObjeto"] = _commands.Of((int)InputButton.Use);
            values["ordenes"] = _commands.Of((int)InputButton.BuySoldier) + _commands.Of((int)InputButton.BuyTank) + _commands.Of((int)InputButton.Order);
            return values;
        }

        private void OnStarted(MatchStarted e)
        {
            SendEnding();
            _commands.Clear();
            OnScreen(new ScreenShown("partida"));
            var values = Match(e.Numbers);
            values["horaLocal"] = DateTime.Now.Hour;
            _sink.Record("partidaInicio", values);
        }

        private void OnEnded(MatchEnded e)
        {
            _played++;
            if (e.Won && !e.Draw) _won++;
            _ending = Summary(e.Numbers);
            _ending["puntos"] = ScoreRules.Points(e.Numbers.Kills, e.Numbers.Deaths, e.Numbers.Streak, e.Won && !e.Draw);
            _ending["resultado"] = e.Draw ? "empata" : e.Won ? "gana" : "pierde";
            OnScreen(new ScreenShown("resultados"));
            // Espera un momento por el nivel que calcula la tabla final.
            Invoke(nameof(SendEnding), 4f);
        }

        private void OnLevel(LevelShown e)
        {
            if (_ending == null) return;
            _ending["nivelJugador"] = e.Level;
            SendEnding();
        }

        private void SendEnding()
        {
            if (_ending == null) return;
            CancelInvoke(nameof(SendEnding));
            _sink.Record("partidaFin", _ending);
            _ending = null;
        }

        private void OnLeft(MatchLeft e) => _sink.Record("partidaAbandonada", Summary(e.Numbers));

        private void OnOption(OptionChanged e) => _sink.Record("opcionCambiada", Values(("opcion", e.Option), ("valor", e.Value)));

        private void OnConsent(ConsentChanged e)
        {
            _sink.SetAllowed(e.Allowed);
            if (e.Allowed) SessionStart();
        }
    }
}
