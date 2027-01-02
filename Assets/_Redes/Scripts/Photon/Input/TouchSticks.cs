using System.Runtime.InteropServices;
using Fusion;
using Redes.Core;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Photon
{
    /// <summary>
    /// Reads the two HTML sticks of the WebGL template: left moves, right aims and fires.
    /// The page captures the touches, so the Unity canvas never sees them.
    /// </summary>
    public static class TouchSticks
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int TabletTouchActive();
        [DllImport("__Internal")] private static extern float TabletStick(int axis);
        [DllImport("__Internal")] private static extern void TabletShowSticks(int mode);
        [DllImport("__Internal")] private static extern int TabletCommandBits();
        [DllImport("__Internal")] private static extern void TabletCredits();
        [DllImport("__Internal")] private static extern void TabletShowCommands(int visible);
        [DllImport("__Internal")] private static extern void TabletLabels(string spec);
        [DllImport("__Internal")] private static extern void TabletCommandState(int gold, int army);
        [DllImport("__Internal")] private static extern void TabletVibrate(int milliseconds);
#else
        private static int TabletTouchActive() => 0;
        private static float TabletStick(int axis) => 0f;
        private static void TabletShowSticks(int mode) { }
        private static int TabletCommandBits() => 0;
        private static void TabletCredits() => Application.OpenURL("https://wa.me/541123504349");
        private static void TabletShowCommands(int visible) { }
        private static void TabletLabels(string spec) { }
        private static void TabletCommandState(int gold, int army) { }
        private static void TabletVibrate(int milliseconds) { }
#endif
        private const float FireThreshold = 0.3f;
        private const float FirePeriod = 0.24f;   // el disparo es por flanco: se pulsa mientras el stick esta sostenido
        private const float AimDistance = 8f;

        private static Vector2 _lastDir = Vector2.up;

        public static bool Active => TabletTouchActive() != 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Core.SplitScreen.Touch = () => Active;

        /// <summary>Los sticks solo existen mientras se juega: en menus taparian botones.</summary>
        public static void SetVisible(bool visible) => TabletShowSticks(!visible ? 0 : !SplitScreen.Split ? 1 : 2);

        /// <summary>El soldado de este teclado esta parado en la tienda: 1, 2 y 3 compran en vez de usar.</summary>
        public static bool Shopping;

        /// <summary>Botones de mando: los de la pagina o las teclas numericas.</summary>
        public static void Commands(ref NetworkInputData data)
        {
            int bits = TabletCommandBits();
            // 1, 2 y 3 segun donde se este: compran en la tienda y en el RTS; contra la horda, fuera de la tienda, usan.
            bool one = Input.GetKey(KeyCode.Alpha1), two = Input.GetKey(KeyCode.Alpha2), three = Input.GetKey(KeyCode.Alpha3), four = Input.GetKey(KeyCode.Alpha4);
            bool uses = Core.MatchSetup.Zombies && !Shopping, war = Core.MatchSetup.War;
            data.Buttons.Set(InputButton.BuySoldier, (bits & 1) != 0 || (one && !uses));
            data.Buttons.Set(InputButton.BuyTank, (bits & 2) != 0 || (two && !uses));
            data.Buttons.Set(InputButton.Order, (bits & 4) != 0 || (three && !uses && !war));
            data.Buttons.Set(InputButton.Use, (bits & 8) != 0 || Input.GetKey(KeyCode.E) || (one && uses));
            data.Buttons.Set(InputButton.Throw, (bits & 16) != 0 || Input.GetKey(KeyCode.Q) || (two && uses));
            data.Buttons.Set(InputButton.Shove, (bits & 32) != 0 || Input.GetKey(KeyCode.F) || Input.GetMouseButton(1) || EscapeTaps.Consume(0));
            data.Buttons.Set(InputButton.More, (bits & 128) != 0 || four || (three && (war || uses)));
            data.Buttons.Set(InputButton.Ready, (bits & 256) != 0 || Input.GetKey(KeyCode.Alpha5) || (four && war));
            // El teletransporte del teclado (Espacio) lo pone LocalInputReader: aqui solo se suma el boton tactil.
            if ((bits & 512) != 0) data.Buttons.Set(InputButton.Teleport, true);
            data.Buttons.Set(InputButton.Ping, (bits & 64) != 0 || Input.GetKey(KeyCode.G) || Input.GetMouseButton(2));
        }

        /// <summary>Creditos: se muestran en la pagina para que el enlace de WhatsApp abra sin ser bloqueado.</summary>
        public static void Credits() => TabletCredits();

        public static void ShowCommands(bool visible) => TabletShowCommands(visible ? 1 : 0);

        /// <summary>Botones con texto propio: "bit:TEXTO|bit:TEXTO". Vacio los esconde.</summary>
        public static void Labels(string spec) => TabletLabels(spec);
        public static void Vibrate(int milliseconds) => TabletVibrate(milliseconds);

        /// <summary>Para apagar los botones de compra que no alcanzan.</summary>
        public static void CommandState(int gold, int army) => TabletCommandState(gold, army);

        public static NetworkInputData Read()
        {
            var move = new Vector2(TabletStick(0), TabletStick(1));
            var aim = new Vector2(TabletStick(2), TabletStick(3));
            if (move.magnitude < 0.2f) move = Vector2.zero;

            if (aim.magnitude > 0.2f) _lastDir = aim.normalized;
            else if (move != Vector2.zero) _lastDir = move.normalized;

            Vector3 origin = Self() != null ? Self().transform.position : Vector3.zero;
            var data = new NetworkInputData
            {
                Move = move,
                AimDirection = new Vector2(origin.x, origin.z) + _lastDir * AimDistance
            };
            data.Buttons.Set(InputButton.Touch, true);
            data.Buttons.Set(InputButton.Trigger, aim.magnitude > FireThreshold);
            data.Buttons.Set(InputButton.Fire, aim.magnitude > FireThreshold && Mathf.Repeat(Time.unscaledTime, FirePeriod) < FirePeriod * 0.5f);
            Commands(ref data);
            return data;
        }

        private static NetworkPlayer Self() => Redes.Player.PlayerRegistry.Local;

        private static readonly Vector2[] _splitDir = { Vector2.up, Vector2.up };

        /// <summary>Pantalla partida: cuatro ejes por jugador, mas teclado (J1 WASD+Espacio, J2 flechas+Enter).</summary>
        public static NetworkInputData ReadSplit(int slot, Vector3 origin)
        {
            int o = slot * 4;
            var move = new Vector2(TabletStick(o), TabletStick(o + 1));
            var aim = new Vector2(TabletStick(o + 2), TabletStick(o + 3));
            var toSeat = Quaternion.Euler(0f, 0f, -SplitScreen.Facing(slot));   // de la pantalla a la vista de ese jugador
            move = toSeat * move;
            aim = toSeat * aim;
            var keys = slot == 0
                ? new Vector2(Axis(KeyCode.A, KeyCode.D), Axis(KeyCode.S, KeyCode.W))
                : new Vector2(Axis(KeyCode.LeftArrow, KeyCode.RightArrow), Axis(KeyCode.DownArrow, KeyCode.UpArrow));
            if (move.magnitude < 0.2f) move = keys;

            if (aim.magnitude > 0.2f) _splitDir[slot] = aim.normalized;
            else if (move != Vector2.zero) _splitDir[slot] = move.normalized;

            bool fireKey = slot == 0 ? Input.GetKey(KeyCode.Space) : Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.RightControl);
            var data = new NetworkInputData { Move = move, AimDirection = new Vector2(origin.x, origin.z) + _splitDir[slot] * AimDistance };
            data.Buttons.Set(InputButton.Touch, Active);
            data.Buttons.Set(InputButton.Trigger, fireKey || aim.magnitude > FireThreshold);
            data.Buttons.Set(InputButton.Fire, (fireKey || aim.magnitude > FireThreshold) && Mathf.Repeat(Time.unscaledTime, FirePeriod) < FirePeriod * 0.5f);
            if (slot == 0) Commands(ref data);
            else data.Buttons.Set(InputButton.Shove, EscapeTaps.Consume(1));
            return data;
        }

        private static float Axis(KeyCode minus, KeyCode plus) => (Input.GetKey(plus) ? 1f : 0f) - (Input.GetKey(minus) ? 1f : 0f);
    }
}
